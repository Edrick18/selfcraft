using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Wurfwaffen (Content/Thrown): Schleuder und Wurfsachen beim Aufprall, Strohpuppe, Bienenvolk, Fangen der Bienen. Die Werte stehen in Throwables.cs.
public sealed partial class GameServer
{
    /// <summary>Wann das Volk mit dieser Nummer wieder sticht.</summary>
    private readonly Dictionary<int, double> _beeCool = new();

    // ---------------- Werfen ----------------

    private int SlingStone(PlayerSession s)
    {
        for (int i = 0; i < s.Inventory.Size; i++)
            if (s.Inventory[i].Id == ItemIds.StoneChunk) return i;
        return -1;
    }

    /// <summary>Beim Spannen der Schleuder: Ohne Stein geht nichts. Wahr, wenn dabei schon abgewiesen wird.</summary>
    private bool SlingWithoutStone(PlayerSession s, ItemStack held)
    {
        if (held.Id != ThrownItems.Sling || SlingStone(s) >= 0) return false;
        s.DrawItem = 0;
        s.Conn.Send(new ChatMsg(ChatKind.Reply, "Keine Steine für die Schleuder."));
        return true;
    }

    /// <summary>Die Schleuder wirft einen Stein aus dem Gepäck und nutzt sich dabei ab.</summary>
    private void ShootSling(PlayerSession s, ShootMsg m, double seconds)
    {
        int slot = SlingStone(s);
        if (slot < 0) return;
        var shot = ThrownItems.SlingShot;
        var stone = s.Inventory.Take(slot, 1);
        if (stone.IsEmpty) return;
        WearSelected(s);
        Launch(s, m, stone, shot, Hunting.Charge(seconds, shot.FullDraw), null, seconds);
        EmitSound(Sound.SpearThrow, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0), 1, 1.3f);
    }

    /// <summary>
    /// Ein Wurfgeschoss trifft ein Wesen (<paramref name="target"/>) oder eine Wand (<paramref name="block"/>). Wahr, wenn es damit erledigt ist;
    /// falsch für Pfeile, Bolzen und Speere (an der Strohpuppe richten aber auch die Schaden an).
    /// </summary>
    private bool ThrownImpact(ServerEntity e, ServerEntity? target, Vec3d at, Vec3d dir, BlockPos? block)
    {
        var shot = e.Shot!;
        _players.TryGetValue(shot.Shooter, out var shooter);
        if (target?.Kind == ThrownKinds.Dummy) HurtDummy(target, shot.Damage, by: shooter);
        else if (target?.Kind == ThrownKinds.BeeMob) HurtBees(target);
        bool sling = shot.Info == ThrownItems.SlingShot;
        if (!sling && !ThrownItems.IsThrowable(e.Item.Id)) return false;

        _entities.Remove(e);
        if (shooter is not null && target is { Def: { } def, Brain: { } brain, Removed: false })
            HurtCreature(target, def, brain, shooter, Combat.Through(shot.Damage, shot.Info.Level, GuardNow(target, def), DamageType.Blunt), dir);
        var front = at - dir * 0.4;
        ushort item = e.Item.Id;
        if (item == ThrownItems.Beenade || item == ThrownItems.SnowGrenade)
        {
            EmitSound(item == ThrownItems.Beenade ? Sound.BreakClay : Sound.StepSnow, at, 1, 0.9f);
            SpawnBeeMob(front);
        }
        else if (!sling) EmitSound(Sound.StepSnow, at, 0.8f, 1.4f);
        else
        {
            EmitSound(block is { } b ? Sounds.ShotInto(_world.GetBlock(b)) : Sound.ArrowThud, at);
            if (_rng.NextDouble() < ThrownItems.SlingStoneSurvives) SpawnDroppedItem(front, e.Item, Vec3d.Zero, 0.5);
        }
        return true;
    }

    /// <summary>Ein Schneeball trifft einen Mitspieler, wie in Vintage Story: Er zerstiebt und schubst ein wenig; mit Stein darin tut er auch etwas weh.</summary>
    private void SnowballHits(ServerEntity e, PlayerSession target, Vec3d at, Vec3d dir)
    {
        _entities.Remove(e);
        EmitSound(Sound.StepSnow, at, 0.8f, 1.4f);
        if (Untouchable(target)) return; // kreativ und beim Zuschauen schubst nichts
        if (e.Item.Id == ThrownItems.StoneSnowball && PvpOn
            && !HurtPlayer(target, e.Shot!.Damage, DamageCause.Player, target.Position - dir, DamageType.Blunt, shot: true, rival: _players.GetValueOrDefault(e.Shot.Shooter))) return;
        if (!target.Carried && target.SleepPos is null && target.Chair is null)
            target.Conn.Send(new KnockbackMsg(new Vec3d(dir.X, 0.6, dir.Z)));
    }

    // ---------------- Strohpuppe ----------------

    public void PlaceDummy(int player, BlockPos on)
    {
        if (!_players.TryGetValue(player, out var s) || s.Dead || s.SleepPos is not null) return;
        if (s.Inventory.SelectedStack.Id != ThrownItems.StrawDummy || !InReach(s, on) || !BlockRegistry.IsSolid(_world.GetBlock(on))) return;
        var foot = on.Offset(0, 1, 0);
        if (TradeForbids(s, foot) || !ClaimAllows(s, foot, Content.ClaimRight.All) || !ClaimAllows(s, foot.Offset(0, 1, 0), Content.ClaimRight.All)) return; // auch nicht auf den Tresen eines Händlers oder fremdes Land
        foreach (var p in (BlockPos[])[foot, foot.Offset(0, 1, 0)])
            if (_world.GetBlock(p) is var id && (BlockRegistry.IsSolid(id) || BlockRegistry.IsLiquid(id)))
            {
                Reply(s, "Dort ist kein Platz für die Strohpuppe.");
                return;
            }
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        SpawnDummy(new Vec3d(foot.X + 0.5, foot.Y, foot.Z + 0.5), (float)(s.Yaw + System.Math.PI), ThrownKinds.DummyHealth);
        EmitSound(Sound.PlaceLeaves, foot.Center);
    }

    private void SpawnDummy(Vec3d at, float yaw, float health)
    {
        var (half, height) = ThrownKinds.Size(ThrownKinds.Dummy)!.Value;
        _entities.SpawnOther(ThrownKinds.Dummy, at, yaw, half, height, health);
    }

    public void TakeDummy(int player, int entity)
    {
        if (!_players.TryGetValue(player, out var s) || s.Dead || s.SleepPos is not null) return;
        if (_entities.Get(entity) is not { Removed: false, Kind: ThrownKinds.Dummy } e || !ReachesThrown(s, e) || !MayHandle(s, e.Body.Position, Content.ClaimRight.Use)) return;
        _entities.Remove(e);
        GiveOrDrop(s, new ItemStack(ThrownItems.StrawDummy, 1), e.Body.Position + new Vec3d(0, 1, 0));
        EmitSound(Sound.Pickup, e.Body.Position);
    }

    private bool ReachesThrown(PlayerSession s, ServerEntity e)
    {
        var (half, height) = ThrownKinds.Size(e.Kind)!.Value;
        return Melee.Gap(s.Position, s.Position.Y + PlayerBody.EyeHeight, e.Body.Position, half, height) <= ReachDistance;
    }

    private void HurtDummy(ServerEntity e, float damage, bool byBees = false, PlayerSession? by = null)
    {
        if (e.Removed) return;
        LogStruck(by, ItemRegistry.Get(ThrownItems.StrawDummy).Name, damage, e.Health);
        e.Health -= damage;
        TellHurt(e);
        if (!byBees) EmitSound(Sound.HitBlunt, e.Body.Position + new Vec3d(0, 1.2, 0), 0.7f, 1.2f);
        if (e.Health > 0) return;
        _entities.Remove(e);
        SpawnDroppedItem(e.Body.Position + new Vec3d(0, 1, 0), new ItemStack(ThrownItems.StrawDummy, 1), RandomToss(1.5), 0.3);
    }

    /// <summary>Ein Schlag auf die Strohpuppe oder in das Bienenvolk.</summary>
    private void StrikeThrown(PlayerSession s, ServerEntity e)
    {
        var (half, height) = ThrownKinds.Size(e.Kind)!.Value;
        var held = s.Inventory.SelectedStack;
        var strike = Combat.StrikeOf(held, GunStats.Of(held, _guns));
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        if (e.Kind == ThrownKinds.Dummy && !ClaimAllows(s, e.Body.Position.ToBlockPos(), Content.ClaimRight.All)) return; // fremde Strohpuppe
        if (Melee.Gap(s.Position, eye.Y, e.Body.Position, half, height) > strike.Blow.Reach + Melee.Slack) return;
        if (!Melee.Sees(_world, eye, Hunting.Direction(s.Yaw, s.Pitch), e.Body.Position, half, height)) return;
        s.AttackCooldown = strike.Blow.Seconds - AttackSlack;
        if (e.Kind == ThrownKinds.BeeMob) HurtBees(e);
        else HurtDummy(e, ItemRegistry.Tool(held)?.Damage ?? ItemRegistry.FistDamage, by: s);
        WearSelected(s);
    }

    /// <summary>Eine Sprengung trifft auch Strohpuppen und Bienen.</summary>
    private void BlastThrown(Vec3d center, BombKind bomb)
    {
        foreach (var e in _entities.All.Where(e => ThrownKinds.Is(e.Kind)).ToList())
        {
            float hurt = BlastDamage(center, e.Body.Position + new Vec3d(0, e.Kind == ThrownKinds.Dummy ? 1 : 0.3, 0), bomb);
            if (hurt <= 0) continue;
            if (e.Kind == ThrownKinds.Dummy) HurtDummy(e, hurt);
            else HurtBees(e);
        }
    }

    // ---------------- Bienen ----------------

    private ServerEntity SpawnBeeMob(Vec3d at)
    {
        var (half, height) = ThrownKinds.Size(ThrownKinds.BeeMob)!.Value;
        var e = _entities.SpawnOther(ThrownKinds.BeeMob, at, 0, half, height, 1);
        _beeCool[e.Id] = 0.3;
        EmitSound(Sound.BeeSting, at, 1, 0.7f);
        return e;
    }

    private void HurtBees(ServerEntity e)
    {
        if (e.Removed) return;
        _entities.Remove(e);
        _beeCool.Remove(e.Id);
        _beeGrudges.Remove(e.Id);
    }

    public void TickThrown()
    {
        List<ServerEntity>? mine = null;
        foreach (var e in _entities.All)
            if (ThrownKinds.Is(e.Kind)) (mine ??= []).Add(e);
        foreach (var e in mine ?? [])
        {
            var at = e.Body.Position.ToBlockPos();
            if (e.Kind == ThrownKinds.BeeMob) TickBeeMob(e);
            else if (_world.IsLoaded(at.X, at.Y, at.Z)) SettleDummy(e);
        }
    }

    /// <summary>Die Puppe steht; nimmt man ihr den Boden, fällt sie.</summary>
    private void SettleDummy(ServerEntity e)
    {
        var b = e.Body;
        if (b.OnGround && b.Velocity.Length < 0.01 && b.Collides(_world, b.Position with { Y = b.Position.Y - 0.05 })) return;
        b.Step(_world, 0, 0, 0, false, Dt, friction: 8);
        if (b.Position.Y < -10) _entities.Remove(e);
    }

    /// <summary>Das Volk fliegt dem Nächsten nach und sticht, ein ausgeraubtes nur dem Dieb (GameServer.AngryBees.cs); im Wasser oder nach zwei Minuten ist Schluss.</summary>
    private void TickBeeMob(ServerEntity e)
    {
        e.Age += Dt;
        var pos = e.Body.Position;
        var cell = pos.ToBlockPos();
        bool loaded = _world.IsLoaded(cell.X, cell.Y, cell.Z);
        if (e.Age > ThrownKinds.BeeSeconds || loaded && Waters.Contains(_world, pos)) { HurtBees(e); return; }
        if (!loaded) return;
        _beeCool[e.Id] = _beeCool.GetValueOrDefault(e.Id) - Dt;

        PlayerSession? player = null;
        ServerEntity? animal = null;
        Vec3d goal = default;
        double nearest = ThrownKinds.BeeSeeks;
        foreach (var s in _players.Values)
        {
            if (!BeesSeek(e, s)) continue; // Tote, wer im Kreativmodus ist (Content/Modes), wer untertaucht
            var mid = s.Position + new Vec3d(0, 1.2, 0);
            if ((mid - pos).Length < nearest) (nearest, player, goal) = ((mid - pos).Length, s, mid);
        }
        foreach (var c in _entities.All)
        {
            if (c.Removed || c.Kind != ThrownKinds.Dummy && (c.Def is null || _beeGrudges.ContainsKey(e.Id))) continue; // die Strohpuppe lenkt jeden Schwarm ab
            var mid = c.Body.Position + new Vec3d(0, (c.Def?.Height ?? 1.9) * 0.7, 0);
            if ((mid - pos).Length < nearest) (nearest, player, animal, goal) = ((mid - pos).Length, null, c, mid);
        }
        if (BeesGiveUp(e, player is not null || animal is not null)) return;
        // ohne Ziel schwirrt es auf der Stelle
        var way = player is null && animal is null
            ? new Vec3d(System.Math.Sin(e.Age * 2.1 + e.Id), System.Math.Sin(e.Age * 3.3), System.Math.Cos(e.Age * 1.7 + e.Id)) * 0.3
            : (goal - pos) * (1 / System.Math.Max(0.001, nearest));
        double step = ThrownKinds.BeeSpeed * Dt;
        if (nearest > 0.4 || player is null && animal is null)
        {
            var next = pos + way * step;
            if (!BlockRegistry.IsSolid(_world.GetBlock(next.ToBlockPos()))) e.Body.Position = next;
            else if (!BlockRegistry.IsSolid(_world.GetBlock((pos + new Vec3d(0, step, 0)).ToBlockPos()))) e.Body.Position = pos + new Vec3d(0, step, 0); // darüber hinweg
        }

        if (nearest > 0.9 || _beeCool[e.Id] > 0) return;
        _beeCool[e.Id] = ThrownKinds.BeeStingEvery;
        if (animal is { Kind: ThrownKinds.Dummy }) HurtDummy(animal, ThrownKinds.BeeSting, byBees: true);
        else if (animal is not null) BruiseCreature(animal, ThrownKinds.BeeSting, pos);
        else if (player is not null)
        {
            if (_rng.NextDouble() >= Apiary.Guard(player.Armor))
            {
                EmitSound(Sound.BeeSting, player.Position + new Vec3d(0, 1.3, 0));
                HurtPlayer(player, ThrownKinds.BeeSting, DamageCause.Sting);
            }
            else SuitTakesSting(e, player);
        }
    }

    // ---------------- Bienen fangen ----------------

    /// <summary>Mit der leeren Bienengranate an einen Korb mit Volk: Die Bienen ziehen hinein, der Korb ist wieder leer.</summary>
    public bool CatchBees(int player, BlockPos pos, ushort block)
    {
        if (!_players.TryGetValue(player, out var s) || s.Inventory.SelectedStack.Id != ThrownItems.BeenadeOpen) return false;
        ushort kind = Facings.Base(block);
        if (kind == BlockIds.SkepFull) return Reply(s, "Der Korb ist voll: erst ernten, dann fangen.");
        if (kind != BlockIds.SkepBees || ContainerAt(pos) is not { Kind: ContainerKind.Skep } c) return false;
        c.Progress = 0;
        SetContainerBlock(c, BlockIds.Skep);
        s.Inventory.Take(s.Inventory.Selected, 1);
        GiveOrDrop(s, new ItemStack(ThrownItems.Beenade, 1), pos.Center);
        EmitSound(Sound.LoopBees, pos.Center);
        MaybeSting(s, pos, Bees.StingChance); // das Volk steckt im Topf: nur ein paar bleiben zurück
        return true;
    }

    // ---------------- Am Segelboot ----------------

    /// <summary>Steinanker oder Webleinen aus der Hand anbringen; <c>true</c>, wenn der Klick damit verbraucht ist.</summary>
    private bool FitThrownGear(PlayerSession s, ServerEntity e, BoatRide ride)
    {
        var held = s.Inventory.SelectedStack;
        var flag = held.Id == ThrownItems.StoneAnchor ? BoatFlags.Anchor : held.Id == ThrownItems.Ratlines ? BoatFlags.Ratlines : BoatFlags.None;
        if (held.IsEmpty || flag == BoatFlags.None || ride.Def.Kind != BoatKind.SailBoat || (ride.Flags & flag) != 0) return false;
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        ride.Parts.Add(new ItemStack(held.Id == ThrownItems.StoneAnchor ? ThrownItems.StoneAnchor : ThrownItems.Ratlines, 1)); // kommt beim Zerlegen zurück
        ride.Flags |= flag;
        ride.Still = 0;
        EmitSound(Sound.PlaceWood, e.Body.Position);
        SendToKnowing(e.Id, BoatStateOf(e));
        return true;
    }

    /// <summary>Für Tests: wie viel die Strohpuppe noch hält.</summary>
    public float? DummyHealthForTest(int entity)
    {
        float? health = null;
        RunOnTick(() => health = _entities.Get(entity) is { Removed: false, Kind: ThrownKinds.Dummy } e ? e.Health : null);
        return health;
    }

    // ---------------- Spielstand ----------------

    public JsonNode? SaveDummies()
    {
        var list = new JsonArray();
        foreach (var e in _entities.All)
            if (e is { Removed: false, Kind: ThrownKinds.Dummy })
                list.Add(new JsonObject { ["x"] = e.Body.Position.X, ["y"] = e.Body.Position.Y, ["z"] = e.Body.Position.Z, ["yaw"] = e.Yaw, ["hp"] = e.Health });
        return list.Count == 0 ? null : list;
    }

    public void LoadDummies(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Array) return;
        foreach (var d in data.EnumerateArray())
            SpawnDummy(new Vec3d(d.GetProperty("x").GetDouble(), d.GetProperty("y").GetDouble(), d.GetProperty("z").GetDouble()),
                (float)d.GetProperty("yaw").GetDouble(), (float)d.GetProperty("hp").GetDouble());
    }
}
