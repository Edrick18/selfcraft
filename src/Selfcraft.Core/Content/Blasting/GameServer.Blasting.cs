using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Sprengen (Content/Blasting): brennende Lunten und was beim Knall passiert. Die Regeln (Radien, Schaden, Ausbeute) stehen in Bombs.
// Was eine Sprengung trifft, wird abgebaut wie von Hand (TakeBlock in GameServer.cs): Behälter, Maschinen, Türen, Betten und Werkstücke gehen wie in
// Vintage Story mit, und was darin lag, fällt immer heraus. Stehen bleiben Unzerstörbares, Wasser und die Händlerlager. Gebautes gibt immer sich selbst,
// Fels, Erde und Pflanzen nur manchmal.
public sealed partial class GameServer
{
    private sealed class Fuse(double left)
    {
        public double Left = left, Spark, Hiss;

        /// <summary>Wer gezündet hat; null: niemand. Zählt für beanspruchtes Land (Content/Protection).</summary>
        public string? Lighter;
    }

    private readonly Dictionary<BlockPos, Fuse> _fuses = new();

    private const double FuseSeen = 48, BoomSeen = 96;

    /// <summary>So weit reicht eine Sprengung höchstens (Blöcke).</summary>
    private const int BlastReach = (int)(Bombs.Radius + Bombs.Jitter);

    /// <summary>So viele Bomben knallen höchstens im selben Takt; was sonst noch fällig ist, folgt in den nächsten. So hält auch ein ganzes Lager voller Bomben den Server nicht an.</summary>
    private const int BlastsPerTick = 3;

    /// <summary>Zündet die Bombe dort (oder kürzt die Lunte einer brennenden). Falsch, wenn dort keine steht.</summary>
    public bool LightBomb(BlockPos pos, double seconds = Bombs.FuseSeconds, string? lighter = null)
    {
        if (!_world.IsLoaded(pos.X, pos.Y, pos.Z) || TradeProtects(pos)) return false;
        ushort id = _world.GetBlock(pos);
        if (Bombs.IsLit(id))
        {
            if (_fuses.TryGetValue(pos, out var burning)) burning.Left = System.Math.Min(burning.Left, seconds);
            else _fuses[pos] = new Fuse(seconds) { Lighter = lighter };
            return true;
        }
        if (Bombs.Unlit(id) is not { } kind) return false;
        SetPlain(pos, Bombs.Lit(kind));
        _fuses[pos] = new Fuse(seconds) { Lighter = lighter };
        EmitSound(Sound.HissLong, pos.Center, 0.7f, 1.2f);
        return true;
    }

    /// <summary>Jeden Takt: Lunten brennen herunter.</summary>
    public void TickBombs()
    {
        if (_fuses.Count == 0) return;
        List<BlockPos>? due = null, gone = null;
        foreach (var (pos, fuse) in _fuses)
        {
            if (!_world.IsLoaded(pos.X, pos.Y, pos.Z)) continue; // wartet, bis jemand in der Nähe ist
            if (!Bombs.IsLit(_world.GetBlock(pos))) { (gone ??= []).Add(pos); continue; }
            fuse.Left -= Dt;
            fuse.Spark -= Dt;
            fuse.Hiss -= Dt;
            if (fuse.Left <= 0) { (due ??= []).Add(pos); continue; }
            if (fuse.Spark <= 0)
            {
                fuse.Spark = 0.2;
                SendNear(pos.Center, FuseSeen, new FuseMsg(pos));
            }
            if (fuse.Hiss <= 0)
            {
                fuse.Hiss = 1.1;
                EmitSound(Sound.HissShort, pos.Center, 0.6f, 1.3f);
            }
        }
        foreach (var pos in gone ?? []) _fuses.Remove(pos);
        int blasts = 0;
        foreach (var pos in due ?? [])
        {
            if (blasts == BlastsPerTick) break;
            if (!BlastAreaLoaded(pos) || !_fuses.Remove(pos, out var lit)) continue;
            Explode(pos, lit.Lighter);
            blasts++;
        }
    }

    /// <summary>
    /// Ist ringsum alles geladen? Sonst wartet die Bombe: Von einem zweiteiligen Stück an der Grenze bliebe eine Hälfte stehen, und die gäbe es ein zweites Mal.
    /// </summary>
    private bool BlastAreaLoaded(BlockPos at)
    {
        const int m = BlastReach + 3; // eine Maschine ragt bis zu drei Blöcke über den getroffenen Teil hinaus
        for (int x = -m; x <= m; x += m)
        for (int y = -m; y <= m; y += m)
        for (int z = -m; z <= m; z += m)
            if (!_world.IsLoaded(at.X + x, at.Y + y, at.Z + z)) return false;
        return true;
    }

    private void SendNear(Vec3d at, double range, ContentMsg msg)
    {
        foreach (var s in _players.Values)
            if ((s.Position - at).Length <= range) s.Conn.Send(msg);
    }

    private void Explode(BlockPos at, string? lighter)
    {
        if (Bombs.Of(_world.GetBlock(at)) is not { } kind) return;
        var center = at.Center;
        if (!MayBlast(at, lighter, BlastReach))
        {
            SetPlain(at, Bombs.Block(kind)); // reicht ins Land eines anderen: Die Lunte geht aus (Vintage Story)
            EmitSound(Sound.HissShort, center, 0.6f, 0.6f);
            return;
        }
        SetPlain(at, BlockIds.Air);
        DropStanding(at, Bombs.Lit(kind));

        const int reach = BlastReach;
        var cells = new List<(BlockPos Pos, double Distance)>();
        for (int dy = reach; dy >= -reach; dy--) // von oben nach unten
        for (int dz = -reach; dz <= reach; dz++)
        for (int dx = -reach; dx <= reach; dx++)
        {
            double d = System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (d > 0 && d <= reach) cells.Add((at.Offset(dx, dy, dz), d));
        }
        // Bomben in der Nähe gehen gleich mit
        foreach (var (p, _) in cells)
            if (_world.IsLoaded(p.X, p.Y, p.Z) && Bombs.Of(_world.GetBlock(p)) is not null) LightBomb(p, Bombs.ChainSeconds + _rng.NextDouble() * 0.3, lighter);
        if (kind != BombKind.Scrap)
            foreach (var (p, d) in cells) BlastBlock(p, kind, d);

        BlastHurt(center, kind, lighter);
        EmitSound(Sound.GunShotDeep, center, 1.8f, 0.5f);
        EmitSound(Sound.Thunder, center, 0.6f, 1.5f);
        SendNear(center, BoomSeen, new BoomMsg(at, kind));
    }

    /// <summary>Was eine Sprengung nimmt: alles außer Wasser, Unzerstörbarem, anderen Bomben, Flammen und dem, was zu einem Händlerlager gehört.</summary>
    private bool Blastable(BlockPos pos, ushort id)
    {
        if (id == BlockIds.Air || BlockRegistry.IsLiquid(id) || Waterlife.Is(id) || Bombs.Of(id) is not null || Blazes.Is(id)) return false;
        return BlockRegistry.Get(id).Breakable && !TradeProtects(pos);
    }

    private static bool IsBlastOre(ushort id) =>
        Minerals.IsOre(id) || id is Glazing.QuartzVein or Glazing.GoldVein or BlockIds.FlintVein or Larder.RockSalt;

    /// <summary>Was in der Welt gewachsen ist und darum nur manchmal etwas hergibt; Gebautes fällt immer ganz an.</summary>
    private static bool IsBlastNatural(ushort id)
    {
        if (System.Array.IndexOf(Rocks.All, id) >= 0 || MoreRocks.IndexOf(id) >= 0 || Rocks.IsRubble(id) || Rocks.IsErratic(id) || BlockRegistry.IsLoose(id)) return true;
        if (MoreSands.IsSand(id) || MoreSands.IsGravel(id) || id is BlockIds.Dirt or BlockIds.Clay or BlockIds.RedClay or MoreEarth.FireClay or BlockIds.Firn || SnowLayers.Is(id) || Soil.IsGrass(id)) return true;
        return BlockRegistry.Get(id).Material is BlockMaterial.Plant or BlockMaterial.Leaves;
    }

    /// <summary>Als schlüge das passende Werkzeug zu, damit Fels und Erz überhaupt etwas hergeben.</summary>
    private static ToolInfo? BlastTool(BlockDef def) =>
        def.Material is BlockMaterial.Stone or BlockMaterial.Wood or BlockMaterial.Soil ? new ToolInfo(BlockDrops.BestTool(def.Material), 1, 1, 1, Tier: 99) : null;

    private void BlastBlock(BlockPos pos, BombKind bomb, double distance)
    {
        if (!WorldConstants.IsInsideHeight(pos.Y) || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) return;
        ushort was = _world.GetBlock(pos);
        if (!Blastable(pos, was) || ProtectionBlast(pos)) return; // Verstärktes verliert nur zwei Punkte
        bool ore = IsBlastOre(was), crystal = BlockIds.IsCrystal(was);
        double radius = bomb == BombKind.Ore && !ore && !crystal ? Bombs.OreBombRockRadius : Bombs.Radius;
        if (distance > radius + (_rng.NextDouble() * 2 - 1) * Bombs.Jitter) return;
        double chance = ore ? bomb == BombKind.Ore ? Bombs.OreDrop : Bombs.StoneBombOreDrop
            : crystal ? bomb == BombKind.Ore ? Bombs.CrystalDrop : 0
            : IsBlastNatural(was) ? Bombs.RockDrop : 1;

        bool gives = _rng.NextDouble() < chance || BigGates.Is(was); // ein großes Tor geht ganz und kommt genau einmal zurück
        if (StorageParts.Is(was)) // das Teil an der Leitung fällt ab, dann trifft es die Leitung selbst
        {
            DropContainerContents(pos);
            DropFromBlock(pos, new ItemStack(StorageParts.ItemOf(was), 1));
            was = BlockIds.StoragePipe;
        }
        ushort left = TakeBlock(pos, was, BlastTool(BlockRegistry.Get(was)), gives);
        if (left == BlockIds.Construct) return; // der Rahmen trägt weiter
        if (Trees.IsAnyLog(was)) { QueueLeafDecay(pos); DropHives(pos); }
        if (was == BlockIds.Vine) DropVinesBelow(pos);
        DropStanding(pos, was);
    }

    /// <summary>Schaden an einer Stelle; was hinter etwas Festem steht, bleibt verschont.</summary>
    private float BlastDamage(Vec3d center, Vec3d at, BombKind kind)
    {
        var way = at - center;
        double d = way.Length;
        if (d > Bombs.HurtRadius(kind)) return 0;
        if (d > 0.7 && VoxelRaycast.Cast(_world, center, way * (1 / d), d - 0.3, BlockRegistry.IsSolid) is not null) return 0;
        return Bombs.DamageAt(kind, d);
    }

    private void BlastHurt(Vec3d center, BombKind kind, string? lighter)
    {
        foreach (var s in _players.Values.ToList())
        {
            // Bei /pvp aus trifft die Bombe eines Mitspielers nur ihn selbst (Vintage Story); wer nicht bekannt ist, trifft jeden
            if (s.Dead || !PvpOn && lighter is not null && !lighter.Equals(s.Name, StringComparison.OrdinalIgnoreCase)) continue;
            float hurt = BlastDamage(center, s.Position + new Vec3d(0, 0.9, 0), kind);
            if (hurt <= 0) continue;
            if (s.Armor.Any(a => !a.IsEmpty)) hurt = Combat.Through(hurt, 1, StrikeArmor(s, DamageType.Blunt));
            if (hurt > 0) HurtPlayer(s, hurt, DamageCause.Explosion);
        }
        foreach (var e in _entities.All.ToList())
        {
            if (e.Removed || e.Def is not { } def) continue;
            float hurt = BlastDamage(center, e.Body.Position + new Vec3d(0, def.Height / 2, 0), kind);
            if (hurt > 0) BruiseCreature(e, hurt, center);
        }
        BlastThrown(center, kind); // Strohpuppen und Bienen (Content/Thrown)
    }

    // ---------------- Spielstand ----------------

    public JsonNode? SaveBombs()
    {
        if (_fuses.Count == 0) return null;
        var list = new JsonArray();
        foreach (var (pos, fuse) in _fuses) list.Add(new JsonObject { ["x"] = pos.X, ["y"] = pos.Y, ["z"] = pos.Z, ["t"] = fuse.Left, ["by"] = fuse.Lighter });
        return list;
    }

    public void LoadBombs(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Array) return;
        foreach (var f in data.EnumerateArray())
            _fuses[new BlockPos(f.GetProperty("x").GetInt32(), f.GetProperty("y").GetInt32(), f.GetProperty("z").GetInt32())] = new Fuse(f.GetProperty("t").GetDouble())
            {
                Lighter = f.TryGetProperty("by", out var by) ? by.GetString() : null,
            };
    }

    public void LightBombForTest(BlockPos pos, double seconds = Bombs.FuseSeconds, string? lighter = null) => RunOnTick(() => LightBomb(pos, seconds, lighter));

    /// <summary>Für Tests und den Probelauf: wie viele Lunten brennen.</summary>
    public int BurningFusesForTest
    {
        get
        {
            int n = 0;
            RunOnTick(() => n = _fuses.Count);
            return n;
        }
    }
}
