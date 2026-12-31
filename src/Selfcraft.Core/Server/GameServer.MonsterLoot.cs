using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Was die Geräte aus Monsterbeute (<see cref="MonsterLoot"/>) tun, und was Dornenstreu und Lockurne in der Welt bewirken.</summary>
public sealed partial class GameServer
{
    private const double MudSense = MonsterLoot.MudSense;

    /// <summary>Bis wann (<see cref="Clock"/>) der Schlick hält, der Kiemenbeutel Luft gibt und das Gerät in der Hand Pause braucht, je Spieler.</summary>
    private readonly Dictionary<int, double> _mudUntil = [], _gillsUntil = [], _lootReady = [];

    /// <summary>Lockurnen und wie viele Schläge sie noch aushalten; Dornenstreu und wie oft sie schon gestochen hat; Eis vom Reifstein.</summary>
    private readonly Dictionary<BlockPos, int> _lures = [], _pricked = [];

    private readonly Dictionary<BlockPos, (ushort Water, double Until)> _briefIce = [];

    /// <summary>Schläge gegen eine Lockurne, die gleich ankommen.</summary>
    private readonly List<(double At, BlockPos Urn)> _lureHits = [];

    /// <summary>Trägt er Schlicktarnung?</summary>
    private bool Muddy(PlayerSession s) => _mudUntil.TryGetValue(s.Id, out double until) && until > Clock;

    internal void TickWildlife()
    {
        TickButterflies();
        for (int i = _lureHits.Count - 1; i >= 0; i--)
        {
            if (_lureHits[i].At > Clock) continue;
            var urn = _lureHits[i].Urn;
            _lureHits.RemoveAt(i);
            HitLure(urn);
        }
        foreach (var s in _players.Values)
            if (_gillsUntil.TryGetValue(s.Id, out double until))
            {
                if (until <= Clock) _gillsUntil.Remove(s.Id);
                else s.Vitals.Air = System.Math.Max(s.Vitals.Air, s.Vitals.MaxAir);
            }
        if (_tickCount % TicksPerSecond != 0) return;
        foreach (var s in _players.Values)
        {
            if (Muddy(s) && BlockRegistry.IsLiquid(_world.GetBlock((s.Position + new Vec3d(0, 0.9, 0)).ToBlockPos())))
            {
                _mudUntil.Remove(s.Id);
                Reply(s, "Das Wasser wäscht den Schlick ab.");
            }
            if (!s.Dead && !Spectating(s) && !s.Sneaking && InCaltrops(s.Position)) HurtPlayer(s, MonsterLoot.CaltropDamage, DamageCause.Thorns);
        }
        PrickCreatures();
        Thaw();
    }

    // ---------------- Dornenstreu ----------------

    private bool InCaltrops(Vec3d feet) => _world.GetBlock((feet + new Vec3d(0, 0.1, 0)).ToBlockPos()) == MonsterLoot.Caltrops;

    /// <summary>Tempo eines Tiers oder Monsters: In Dornenstreu kommt es kaum voran.</summary>
    private double CaltropPace(ServerEntity e) => e.Body.OnGround && InCaltrops(e.Body.Position) ? MonsterLoot.CaltropPace : 1;

    /// <summary>
    /// Einmal je Sekunde sticht sie, was darin steht. Sie schwächt nur und tötet nicht: Eine Falle, die von allein Beute macht, soll sie nicht sein. Nach
    /// <see cref="MonsterLoot.CaltropPricks"/> Stichen ist sie platt getreten.
    /// </summary>
    private void PrickCreatures()
    {
        foreach (var e in _entities.All.ToList())
        {
            if (e.Removed || e.Def is not { } def || !InCaltrops(e.Body.Position)) continue;
            var at = (e.Body.Position + new Vec3d(0, 0.1, 0)).ToBlockPos();
            if (e.Health > MonsterLoot.CaltropDamage)
            {
                e.Health -= MonsterLoot.CaltropDamage;
                TellHurt(e);
                EmitSound(Sound.HitBlunt, e.Body.Position, 0.5f, 1.2f);
            }
            int pricks = _pricked.GetValueOrDefault(at) + 1;
            if (pricks < MonsterLoot.CaltropPricks) _pricked[at] = pricks;
            else
            {
                _pricked.Remove(at);
                SetSteamBlock(at, BlockIds.Air);
                EmitSound(Sound.BreakLeaves, at.Center);
            }
        }
    }

    // ---------------- Lockurne ----------------

    /// <summary>Ein Block wurde gesetzt: Lockurnen merkt sich der Server, sonst müsste jedes Monster nach ihnen suchen.</summary>
    private void LootPlaced(BlockPos pos, ushort id)
    {
        if (id == MonsterLoot.LureUrn) _lures[pos] = MonsterLoot.LureBlows;
        _pricked.Remove(pos);
    }

    /// <summary>Die nächste Lockurne, zu der dieses Monster lieber läuft als zu seinem Ziel. Wer es gerade getroffen hat, den verfolgt es trotzdem.</summary>
    private BlockPos? LuredTo(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession? foe)
    {
        if (_lures.Count == 0 || foe is not null || b.WindUp > 0 || b.Swing > 0) return null;
        BlockPos? best = null;
        double nearest = MonsterLoot.LureReach;
        foreach (var urn in _lures.Keys)
        {
            double far = (urn.Center - e.Body.Position).Length;
            if (far >= nearest || !_world.IsLoaded(urn.X, urn.Y, urn.Z)) continue;
            if (_world.GetBlock(urn) != MonsterLoot.LureUrn) continue;
            (nearest, best) = (far, urn);
        }
        return best;
    }

    /// <summary>Hinlaufen und darauf einschlagen, jedes mit seiner eigenen Bewegung.</summary>
    private double BreakLure(ServerEntity e, CreatureDef def, CreatureBrain b, BlockPos urn, ref double wishX, ref double wishZ)
    {
        var (x, z, dist) = Towards(e, urn.Center);
        e.Yaw = (float)System.Math.Atan2(-x, -z);
        if (NewMonsters.Is(def.Kind))
        {
            var q = b.Quirk!;
            if (q.Stuck > 0) return 0;
            q.Hidden = false;
            ShowQuirk(e, def, b, q);
        }
        if (dist < def.HalfWidth + 1.1 && System.Math.Abs(urn.Y - e.Body.Position.Y) < 2)
        {
            if (b.AttackCooldown > 0) return 0;
            b.AttackCooldown = def.StrikePause;
            ShowStrike(e, b);
            _lureHits.Add((Clock + def.StrikeLead, urn));
            return 0;
        }
        (wishX, wishZ) = (x, z);
        return b.SinceStrike < def.StrikeLead + 0.3 ? 0 : def.RunSpeed;
    }

    private void HitLure(BlockPos urn)
    {
        if (!_lures.TryGetValue(urn, out int left)) return;
        if (_world.GetBlock(urn) != MonsterLoot.LureUrn) { _lures.Remove(urn); return; } // jemand hat sie abgebaut
        if (--left > 0)
        {
            _lures[urn] = left;
            EmitSound(Sound.UrnCrack, urn.Center, 0.7f, 1.06f);
            return;
        }
        _lures.Remove(urn);
        SetSteamBlock(urn, BlockIds.Air);
        EmitSound(Sound.UrnCrack, urn.Center, 1, 0.95f);
    }

    // ---------------- Geräte ----------------

    /// <summary>Der Spieler hat mit einem Beutegerät in der Hand rechts geklickt.</summary>
    internal void UseLoot(int player, UseLootMsg use)
    {
        if (PlayerById(player) is not { } s || s.Dead || s.SleepPos is not null || Spectating(s) || IsVisitor(s)) return;
        ushort id = s.Inventory.SelectedStack.Id;
        if (!MonsterLoot.IsUsed(id) || _lootReady.GetValueOrDefault(s.Id) > Clock) return;
        _lootReady[s.Id] = Clock + 0.4;
        bool done = id switch
        {
            MonsterLoot.MudCoat => CoatInMud(s),
            MonsterLoot.TapClaw => TapWall(s, use),
            MonsterLoot.EarTrumpet => ListenAround(s),
            MonsterLoot.QuakeStone => ShakeGround(s),
            MonsterLoot.TongueHook => PullItems(s),
            MonsterLoot.RimeStone => FreezeWater(s),
            MonsterLoot.GrowthBrew => ForceGrowth(s, use),
            MonsterLoot.GillBag => TakeGills(s),
            _ => false,
        };
        if (!done) return;
        if (ItemRegistry.Get(id).Durability > 0) WearSlot(s, s.Inventory.Selected);
        else
        {
            s.Inventory.Take(s.Inventory.Selected, 1);
            if (id is MonsterLoot.MudCoat or MonsterLoot.GrowthBrew) GiveOrDrop(s, new ItemStack(ItemIds.Bowl, 1), s.Position, send: false); // die Schale bleibt übrig
        }
        SendInventory(s);
    }

    private bool CoatInMud(PlayerSession s)
    {
        _mudUntil[s.Id] = Clock + MonsterLoot.MudSeconds;
        EmitSound(Sound.PlaceDirt, s.Position + new Vec3d(0, 1, 0), 0.8f, 0.92f);
        return Reply(s, "Du riechst nach Schlick. Monster bemerken dich erst aus der Nähe.");
    }

    private bool TakeGills(PlayerSession s)
    {
        _gillsUntil[s.Id] = Clock + MonsterLoot.GillSeconds;
        EmitSound(Sound.Gasp, s.Position + new Vec3d(0, 1.5, 0), 0.8f);
        return Reply(s, "Der Beutel saugt sich fest. Unter Wasser geht dir jetzt eine Weile die Luft nicht aus.");
    }

    /// <summary>Ein Schlag gegen den Fels: Er klingt voll oder hohl, und wer genau hinhört, weiß, wie tief es hohl ist.</summary>
    private bool TapWall(PlayerSession s, UseLootMsg use)
    {
        if (use.Face > 5 || !InReach(s, use.At)) return false;
        if (BlockRegistry.Get(_world.GetBlock(use.At)) is not { Solid: true, Material: BlockMaterial.Stone }) return !Reply(s, "Nur Stein klingt.");
        var (dx, dy, dz) = use.Face switch { 0 => (-1, 0, 0), 1 => (1, 0, 0), 2 => (0, -1, 0), 3 => (0, 1, 0), 4 => (0, 0, -1), _ => (0, 0, 1) };
        int depth = 0;
        for (int k = 1; k <= MonsterLoot.TapDepth && depth == 0; k++)
        {
            var p = use.At.Offset(dx * k, dy * k, dz * k);
            if (!_world.IsLoaded(p.X, p.Y, p.Z)) break;
            if (!BlockRegistry.IsSolid(_world.GetBlock(p))) depth = k;
        }
        EmitSound(depth > 0 ? Sound.HollowKnock : Sound.TapDull, use.At.Center, depth > 0 ? 1 - 0.04f * depth : 1, depth > 0 ? 1.06f - 0.01f * depth : 1);
        return Reply(s, depth == 0 ? "Voller Klang: massiver Fels." : depth == 1 ? "Hohl, gleich hinter diesem Block." : $"Hohl, etwa {depth} Blöcke tief.");
    }

    private bool ListenAround(PlayerSession s)
    {
        ServerEntity? nearest = null;
        double best = MonsterLoot.EarReach;
        int count = 0;
        foreach (var e in _entities.All)
        {
            if (e.Removed || e.Def is not { Category: CreatureCategory.Monster }) continue;
            double far = (e.Body.Position - s.Position).Length;
            if (far > MonsterLoot.EarReach) continue;
            count++;
            if (far <= best) (best, nearest) = (far, e);
        }
        EmitSound(Sound.PotLid, s.Position + new Vec3d(0, 1.5, 0), 0.5f, only: s);
        if (nearest is null) return Reply(s, "Nichts zu hören.");
        var way = nearest.Body.Position - s.Position;
        string side = WritingIds.DirectionNames[(int)System.Math.Round(System.Math.Atan2(way.X, -way.Z) / (System.Math.PI / 4) + 8) % 8];
        int blocks = (int)System.Math.Round(best);
        if (System.Math.Abs(way.Y) > System.Math.Max(4, System.Math.Sqrt(way.X * way.X + way.Z * way.Z)))
            return Reply(s, way.Y > 0 ? $"{count} Monster, das nächste {blocks} Blöcke entfernt, über dir." : $"{count} Monster, das nächste {blocks} Blöcke entfernt, unter dir.");
        return Reply(s, $"{count} Monster, das nächste {blocks} Blöcke entfernt, Richtung {side}.");
    }

    /// <summary>Der Stoß wirft Monster zurück und lässt sie taumeln; er verletzt nicht.</summary>
    private bool ShakeGround(PlayerSession s)
    {
        if (!Grounded(s)) return false;
        _lootReady[s.Id] = Clock + MonsterLoot.QuakePause;
        foreach (var e in _entities.All.ToList())
        {
            if (e.Removed || e.Brain is not { } b || e.Def is not { Category: CreatureCategory.Monster } def) continue;
            var (x, z, dist) = Towards(e, s.Position);
            if (dist > MonsterLoot.QuakeReach || System.Math.Abs(e.Body.Position.Y - s.Position.Y) > 2.5) continue;
            double push = MonsterLoot.QuakePush * (def.Knock < 1 ? 0.4 : 1) * (1.15 - 0.5 * dist / MonsterLoot.QuakeReach);
            e.Body.Velocity = new Vec3d(-x * push, 5, -z * push);
            b.Stun = MonsterLoot.QuakeStun;
            b.WindUp = 0;
            b.Swing = 0;
        }
        EmitSound(Sound.HulkQuake, s.Position, 0.8f, 1.08f);
        return true;
    }

    private bool Grounded(PlayerSession s)
    {
        for (int k = 0; k < 4; k++)
            if (BlockRegistry.IsSolid(_world.GetBlock((s.Position + new Vec3d(k % 2 * 0.5 - 0.25, -0.2, k / 2 * 0.5 - 0.25)).ToBlockPos()))) return true;
        return false;
    }

    /// <summary>Die Zunge schnellt vor und bringt mit, was in Blickrichtung liegt.</summary>
    private bool PullItems(PlayerSession s)
    {
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var look = Hunting.Direction(s.Yaw, s.Pitch);
        bool any = false;
        foreach (var e in _entities.All.ToList())
        {
            if (e.Kind != EntityKind.Item || e.Removed) continue;
            var way = e.Body.Position + new Vec3d(0, 0.1, 0) - eye;
            double far = way.Length, along = way.X * look.X + way.Y * look.Y + way.Z * look.Z;
            if (far > MonsterLoot.HookReach || far < 0.5 || along <= 0 || System.Math.Sqrt(System.Math.Max(0, far * far - along * along)) > 1.2) continue;
            if (VoxelRaycast.Cast(_world, eye, way * (1 / far), far - 0.3, BlockRegistry.IsSolid) is not null) continue;
            var (x, z, dist) = Towards(e, s.Position);
            if (dist < 1) continue;
            // im Bogen bis vor die Füße, auch über einen Graben: Der Boden bremst den ersten Schritt, die Luft den Rest (EntityManager.TickItems)
            double rise = 6 + System.Math.Max(0, s.Position.Y - e.Body.Position.Y) * 2.5, air = 2 * rise / EntityBody.Gravity;
            double pull = dist * 1.2 / (1 - System.Math.Exp(-1.2 * air)) / (e.Body.OnGround || e.Body.InWater ? 1 - 6 * Dt : 1);
            e.Body.Position += new Vec3d(0, 0.1, 0);
            e.Body.Velocity = new Vec3d(x * pull, rise, z * pull);
            any = true;
        }
        EmitSound(any ? Sound.TongueLash : Sound.Swing, eye, 0.7f, 1.05f);
        return any;
    }

    /// <summary>Die Wasserfläche, auf die er blickt, gefriert ringsum für kurze Zeit.</summary>
    private bool FreezeWater(PlayerSession s)
    {
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var look = Hunting.Direction(s.Yaw, s.Pitch);
        BlockPos? found = null;
        for (double d = 0; d < 6 && found is null; d += 0.2)
        {
            var p = (eye + look * d).ToBlockPos();
            ushort id = _world.GetBlock(p);
            if (Freezes(id)) found = p;
            else if (BlockRegistry.IsSolid(id)) return false;
        }
        if (found is not { } hit) return false;
        while (Freezes(_world.GetBlock(hit.Offset(0, 1, 0)))) hit = hit.Offset(0, 1, 0);
        int reach = (int)MonsterLoot.FreezeReach, frozen = 0;
        for (int dx = -reach; dx <= reach; dx++)
        for (int dz = -reach; dz <= reach; dz++)
        {
            if (dx * dx + dz * dz > MonsterLoot.FreezeReach * MonsterLoot.FreezeReach) continue;
            var p = hit.Offset(dx, 0, dz);
            ushort water = _world.GetBlock(p);
            if (!Freezes(water) || BlockRegistry.IsSolid(_world.GetBlock(p.Offset(0, 1, 0))) || Freezes(_world.GetBlock(p.Offset(0, 1, 0)))) continue;
            if (!ClaimAllows(s, p, ClaimRight.All) || TradeForbids(s, p) || _players.Values.Any(o => !Spectating(o) && PlayerBody.Intersects(o.Position, p))) continue;
            _briefIce[p] = (water, Clock + MonsterLoot.FreezeSeconds + _rng.NextDouble() * 6);
            SetSteamBlock(p, BlockIds.Ice);
            frozen++;
        }
        if (frozen == 0) return false;
        EmitSound(Sound.IceCrack, hit.Center, 0.8f, 1.05f);
        return true;
    }

    /// <summary>Nur stehendes, offenes Wasser: Was darin wächst oder treibt, bleibt, wie es ist.</summary>
    private static bool Freezes(ushort id) => id == BlockIds.Water;

    /// <summary>Das Eis vom Reifstein taut wieder, sobald seine Zeit um ist; gebrochenes ist schon Wasser.</summary>
    private void Thaw()
    {
        if (_briefIce.Count == 0) return;
        foreach (var (p, (water, until)) in _briefIce.ToList())
        {
            if (until > Clock || !_world.IsLoaded(p.X, p.Y, p.Z)) continue;
            _briefIce.Remove(p);
            if (_world.GetBlock(p) == BlockIds.Ice) SetSteamBlock(p, water);
        }
    }

    private bool ForceGrowth(PlayerSession s, UseLootMsg use)
    {
        if (!InReach(s, use.At) || !TreeSeeds.IsSapling(_world.GetBlock(use.At))) return false;
        if (!GrowTree(use.At)) return !Reply(s, "Hier hat ein Baum keinen Platz.");
        EmitSound(Sound.BreakLeaves, use.At.Center, 1, 0.92f);
        return true;
    }

    // ---------------- Spielstand ----------------

    /// <summary>Wer geht oder stirbt, verliert Schlick und Kiemen; beim Gehen steht der Rest schon im Spielstand.</summary>
    internal void LootPlayerLeaves(int player)
    {
        _mudUntil.Remove(player);
        _gillsUntil.Remove(player);
        _lootReady.Remove(player);
    }

    internal JsonNode? SaveLootPlayer(int player)
    {
        double mud = _mudUntil.GetValueOrDefault(player) - Clock, gills = _gillsUntil.GetValueOrDefault(player) - Clock;
        return mud <= 0 && gills <= 0 ? null : new JsonObject { ["mud_coat"] = System.Math.Max(0, mud), ["gill_air"] = System.Math.Max(0, gills) };
    }

    internal void LoadLootPlayer(int player, JsonElement data)
    {
        if (Seconds("mud_coat") is > 0 and var mud) _mudUntil[player] = Clock + System.Math.Min(mud, MonsterLoot.MudSeconds);
        if (Seconds("gill_air") is > 0 and var gills) _gillsUntil[player] = Clock + System.Math.Min(gills, MonsterLoot.GillSeconds);

        double Seconds(string name) => data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out var v) && v.TryGetDouble(out double d) ? d : 0;
    }

    internal JsonNode? SaveLoot()
    {
        if (_lures.Count == 0 && _briefIce.Count == 0) return null;
        var root = new JsonObject();
        if (_lures.Count > 0) root["lures"] = new JsonArray([.. _lures.Select(l => (JsonNode)new JsonArray(l.Key.X, l.Key.Y, l.Key.Z, l.Value))]);
        if (_briefIce.Count > 0) root["ice"] = new JsonArray([.. _briefIce.Select(i => (JsonNode)new JsonArray(i.Key.X, i.Key.Y, i.Key.Z, (int)i.Value.Water))]);
        return root;
    }

    internal void LoadLoot(JsonElement data)
    {
        foreach (var row in Rows("lures")) _lures[new BlockPos(row[0], row[1], row[2])] = System.Math.Clamp(row[3], 1, MonsterLoot.LureBlows);
        foreach (var row in Rows("ice")) _briefIce[new BlockPos(row[0], row[1], row[2])] = (BlockIds.Water, 0); // taut, sobald jemand in der Nähe ist

        List<int[]> Rows(string name)
        {
            var rows = new List<int[]>();
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(name, out var list) || list.ValueKind != JsonValueKind.Array) return rows;
            foreach (var row in list.EnumerateArray())
                if (row.ValueKind == JsonValueKind.Array && row.GetArrayLength() == 4 && row.EnumerateArray().All(v => v.TryGetInt32(out _))) rows.Add([.. row.EnumerateArray().Select(v => v.GetInt32())]);
            return rows;
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: Schlicktarnung, Kiemen, Schläge, die eine Lockurne noch aushält (null: da ist keine).</summary>
    public (bool Muddy, bool Gills, int? Urn) LootForTest(string name, BlockPos urn = default)
    {
        (bool, bool, int?) result = default;
        RunOnTick(() =>
        {
            if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s)
                result = (Muddy(s), _gillsUntil.GetValueOrDefault(s.Id) > Clock, _lures.TryGetValue(urn, out int left) ? left : null);
        });
        return result;
    }

    /// <summary>Für Tests: das Eis vom Reifstein sofort tauen.</summary>
    public void ThawForTest() => RunOnTick(() =>
    {
        foreach (var p in _briefIce.Keys.ToList()) _briefIce[p] = _briefIce[p] with { Until = 0 };
        Thaw();
    });
}
