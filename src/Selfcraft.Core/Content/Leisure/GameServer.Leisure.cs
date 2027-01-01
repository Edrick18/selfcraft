using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Leisure: Setzen, Abbauen, Rechtsklick und Takt, dazu Springbrunnen und Vogelbad. Das Glasbecken steht in GameServer.Leisure.Tank.cs, Schnee und Eis in
/// GameServer.Leisure.Snow.cs, das Feuerwerk in GameServer.Leisure.Fireworks.cs.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen und Abbauen ----------------

    /// <summary>Wasserspeier und Feuerrad an die Wand, das Windspiel unter Decke, Balken oder Ast.</summary>
    private ushort? LeisurePlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        if (LeisureIds.IsChime(item))
        {
            refusal = "Ein Windspiel hängt: unter einer Decke, einem Balken oder Laub.";
            return LeisureHolds(pos, item) ? item : null;
        }
        int look = Doors.FacingFromYaw(s.Yaw);
        refusal = LeisureIds.IsWheel(item) ? "Ein Feuerrad braucht eine Wand oder einen Pfosten dahinter." : "Ein Wasserspeier braucht eine Wand, eine Säule oder ein Rohr dahinter.";
        foreach (int turn in (ReadOnlySpan<int>)[0, 1, 3, 2])
        {
            ushort id = (ushort)(item + (look + turn & 3));
            if (LeisureHolds(pos, id)) return id;
        }
        return null;
    }

    /// <summary>Hat das Stück hier noch Halt?</summary>
    private bool LeisureHolds(BlockPos pos, ushort id)
    {
        if (LeisureIds.IsChime(id)) return _world.GetBlock(pos.Offset(0, 1, 0)) is var above && (BlockRegistry.IsSolid(above) || Bulk.Has(above) || BlockRegistry.Get(above).Material == BlockMaterial.Leaves) && !LeisureIds.IsChime(above);
        int facing = LeisureIds.Facing(id);
        var wall = Behind(pos, facing);
        ushort behind = _world.GetBlock(wall);
        return HoldsFlat(wall, facing) || BlockRegistry.IsSolid(behind) && !BlockRegistry.IsLiquid(behind) || Fences.Is(behind) || LeisureIds.IsSpout(id) && (LeisureIds.IsColumn(behind) || behind == BlockIds.WaterPipe);
    }

    /// <summary>Der Block steht; was dazugehört, kommt dazu.</summary>
    private void LeisurePlaced(BlockPos pos, ushort id)
    {
        if (LeisureIds.IsTank(id)) ShareTank(pos);
    }

    /// <summary>Nach dem Abbau: der Schneemann geht ganz, was an Wand und Decke hing, fällt, und im Becken sinkt das Wasser.</summary>
    private void RemoveLeisurePartner(BlockPos pos, ushort removed)
    {
        if (LeisureIds.IsSnowman(removed))
        {
            bool top = LeisureIds.IsSnowmanTop(removed);
            var other = pos.Offset(0, top ? -1 : 1, 0);
            ushort there = _world.GetBlock(other);
            if (!LeisureIds.IsSnowman(there) || LeisureIds.IsSnowmanTop(there) == top) return;
            if (top) DropContainerContents(other);
            SetSteel(other, BlockIds.Air);
        }
        if (LeisureIds.IsTank(removed))
            foreach (var (x, y, z) in AllAround)
                if (_world.GetBlock(pos.Offset(x, y, z)) == removed) ShareTank(pos.Offset(x, y, z));
    }

    /// <summary>Der Halt ist fort: Speier, Feuerrad und Windspiel daneben fallen.</summary>
    private void DropLeisureAround(BlockPos gone)
    {
        foreach (var (x, y, z) in AllAround)
        {
            var p = gone.Offset(x, y, z);
            ushort id = _world.GetBlock(p);
            if (!LeisureIds.PlacesItself(id) || LeisureHolds(p, id)) continue;
            SetSteel(p, BlockIds.Air);
            _sparks.Remove(p);
            if (BlockRegistry.Get(id).Drop is var drop and not 0) DropFromBlock(p, new ItemStack(drop, 1));
        }
    }

    /// <summary>Flüssiges und Schnee, die keine Gegenstände sind: Der Schneemann zerfällt in Schneebälle.</summary>
    private void DropLeisure(BlockContainer c)
    {
        if (c.Kind != LeisureIds.SnowmanKind) return;
        var (low, middle, head) = Snowmen.Unpack(c.Setting);
        int balls = (low < 0 ? 0 : Snowmen.Snowballs(low)) + (middle < 0 ? 0 : Snowmen.Snowballs(middle)) + (head < 0 ? 0 : Snowmen.Snowballs(head));
        balls = (int)(balls * (1 - c.Progress) * 0.7);
        for (; balls > 0; balls -= 8) DropFromBlock(c.Pos, new ItemStack(Content.Thrown.ThrownItems.Snowball, System.Math.Min(8, balls)));
        c.Setting = 0;
    }

    // ---------------- Rechtsklick ----------------

    /// <summary>Aus <see cref="LeisurePack.UseBlock"/>.</summary>
    internal bool LeisureUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        var held = s.Inventory.SelectedStack;
        ushort hand = held.IsEmpty ? (ushort)0 : held.Id;
        if (LeisureIds.IsLive(hand) && !LeisureIds.IsTank(block) && !sneak) return Release(s, pos, hand);
        if (hand == Content.Thrown.ThrownItems.Snowball && sneak && (SnowLayers.Is(block) || block == SnowLayers.SnowBlock)) return StartBall(s, pos, block);
        if (!LeisureIds.Is(block)) return false;
        if (LeisureIds.IsBall(block)) return UseBall(s, pos, block, hand, sneak);
        if (LeisureIds.IsSnowman(block)) return UseSnowman(s, pos, hand, sneak);
        if (LeisureIds.IsTank(block)) return UseTankBlock(s, pos, hand, sneak);
        if (LeisureIds.IsFountain(block)) return UseFountain(s, pos, block, hand, sneak);
        if (LeisureIds.IsBirdbath(block)) return UseBirdbath(s, pos, block, hand);
        if (sneak || hand != 0 && BlockRegistry.Exists(hand)) return false;
        if (LeisureIds.IsSundial(block))
        {
            bool open = Weather.UnderSky(_world, pos.X, pos.Y, pos.Z);
            return Reply(s, open ? LeisureRules.SundialReads(_calendar.HourOfDay, WeatherAt(pos.X, pos.Y, pos.Z).Precipitation <= 0) : "Hier fällt kein Sonnenlicht auf sie.");
        }
        if (!LeisureIds.IsChime(block)) return false;
        EmitSound(ChimeSound(block), pos.Center, 0.9f);
        return true;
    }

    public static Sound ChimeSound(ushort chime) => (ChimeKind)(chime - LeisureIds.Chime) switch { ChimeKind.Bamboo => Sound.ChimeBamboo, ChimeKind.Copper => Sound.ChimeMetal, _ => Sound.ChimeShell };

    // ---------------- Kleintiere fangen und freilassen ----------------

    /// <summary>Mit dem Kescher nach Frosch, Flusskrebs oder Strandkrabbe geschlagen: Sie landen lebend im Gepäck. Falsch, wenn es ein gewöhnlicher Schlag ist.</summary>
    private bool CatchSmall(PlayerSession s, ServerEntity e)
    {
        if (e.Removed || s.Inventory.SelectedStack.Id != ItemIds.ButterflyNet) return false;
        ushort caught = e.Kind switch { EntityKind.Frog => LeisureIds.LiveFrog, EntityKind.Crayfish => LeisureIds.LiveCrayfish, EntityKind.ShoreCrab => LeisureIds.LiveCrab, _ => 0 };
        if (caught == 0) return false;
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        if ((e.Body.Position - eye).Length > Butterflies.NetReach + Melee.Slack) return true;
        s.AttackCooldown = Butterflies.NetPause - AttackSlack;
        var at = e.Body.Position;
        _entities.Remove(e);
        EmitSound(Sound.PlaceCloth, at);
        WearSelected(s);
        GiveOrDrop(s, caught, 1, at);
        return true;
    }

    private bool Release(PlayerSession s, BlockPos pos, ushort held)
    {
        var at = pos;
        for (int i = 0; i < 2 && BlockRegistry.IsSolid(_world.GetBlock(at)); i++) at = at.Offset(0, 1, 0);
        if (BlockRegistry.IsSolid(_world.GetBlock(at))) return false;
        var kind = held == LeisureIds.LiveFrog ? EntityKind.Frog : held == LeisureIds.LiveCrayfish ? EntityKind.Crayfish : EntityKind.ShoreCrab;
        _entities.SpawnCreature(Creatures.Get(kind), new Vec3d(at.X + 0.5, at.Y + 0.05, at.Z + 0.5), s.Yaw);
        if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        EmitSound(Sound.PlaceLeaves, at.Center, 0.6f, 1.3f);
        return true;
    }

    // ---------------- Takt ----------------

    /// <summary>Jeden Takt (<see cref="LeisurePack.Tick"/>).</summary>
    internal void LeisureTick()
    {
        TickFireworks();
        if (_catchingUp) return;
        if (_tickCount % (TicksPerSecond / 2) == 7 % (TicksPerSecond / 2)) TickFountains();
        if (_tickCount % (TicksPerSecond * 5) == 13) TickSnowmen();
        if (_tickCount % (TicksPerSecond * 5) == 27) TickTanks();
    }

    // ---------------- Springbrunnen ----------------

    /// <summary>Der Zusammenhang eines Beckens: Becken, Säulen und Düsen nebeneinander auf einer Höhe.</summary>
    private List<BlockPos> PoolAt(BlockPos pos)
    {
        static bool In(ushort id) => LeisureIds.IsBasin(id) || LeisureIds.IsColumn(id) || LeisureIds.IsNozzle(id);
        var found = new List<BlockPos> { pos };
        var seen = new HashSet<BlockPos> { pos };
        for (int i = 0; i < found.Count; i++)
            foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                var p = found[i].Offset(x, 0, z);
                if (found.Count >= LeisureRules.PoolMost || seen.Contains(p)) continue;
                ushort here = _world.GetBlock(found[i]), there = _world.GetBlock(p);
                if (!In(there) || !LeisureIds.IsBasin(here) && !LeisureIds.IsBasin(there)) continue; // zwei Säulen allein sind kein Becken
                seen.Add(p);
                found.Add(p);
            }
        return found;
    }

    /// <summary>Zweimal je Sekunde: Läuft Wasser, steht es nur, friert es? Ein Becken hat überall denselben Stand.</summary>
    private void TickFountains()
    {
        List<BlockPos>? parts = null, baths = null;
        foreach (var p in _active)
        {
            ushort id = _world.GetBlock(p);
            if (LeisureIds.IsFountain(id)) (parts ??= []).Add(p);
            else if (LeisureIds.IsBirdbath(id)) (baths ??= []).Add(p);
        }
        foreach (var p in baths ?? []) TickBirdbath(p);
        if (parts is null) return;
        // Was läuft von selbst? Dann, worin es landet
        var runs = new HashSet<BlockPos>(parts.Where(p => _wet.Contains(p) && AirTemperature(p.X, p.Y, p.Z) >= LeisureRules.FreezeAt));
        var filled = new HashSet<BlockPos>();
        foreach (var p in runs)
        {
            ushort id = _world.GetBlock(p);
            if (LeisureIds.IsSpout(id))
            {
                var (dx, dz) = Facings.Dir(LeisureIds.Facing(id) + 2);
                FallsInto(p.Offset(dx, 0, dz), filled);
            }
            else if (LeisureIds.IsBowl(id))
                foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)]) FallsInto(p.Offset(x, 0, z), filled);
        }
        var done = new HashSet<BlockPos>();
        foreach (var start in parts)
        {
            ushort id = _world.GetBlock(start);
            if (!done.Add(start)) continue;
            if (!LeisureIds.IsBasin(id))
            {
                if (LeisureIds.IsSpout(id) || LeisureIds.IsBowl(id)) SetFountain(start, runs.Contains(start) || filled.Contains(start), LeisureIds.IsBowl(id));
                continue;
            }
            var pool = PoolAt(start);
            bool flows = pool.Any(p => runs.Contains(p) || filled.Contains(p)), held = pool.Any(p => LeisureIds.IsBasin(_world.GetBlock(p)) && LeisureIds.StateOf(_world.GetBlock(p)) != FountainState.Dry);
            bool cold = AirTemperature(start.X, start.Y, start.Z) < LeisureRules.FreezeAt;
            var want = !flows && !held ? FountainState.Dry : cold ? FountainState.Frozen : flows ? FountainState.Running : FountainState.Filled;
            foreach (var p in pool)
            {
                done.Add(p);
                ushort there = _world.GetBlock(p);
                // Säule und Düse zeigen selbst, ob aus ihnen Wasser kommt; gefroren sind sie mit dem Becken
                var state = LeisureIds.IsBasin(there) || want is FountainState.Dry or FountainState.Frozen ? want : runs.Contains(p) ? FountainState.Running : FountainState.Filled;
                SetLeisure(p, LeisureIds.With(there, state));
            }
        }
        foreach (var p in parts) // Säulen und Düsen ohne Becken
            if (_world.GetBlock(p) is var id && (LeisureIds.IsColumn(id) || LeisureIds.IsNozzle(id)) && !PoolAt(p).Any(q => LeisureIds.IsBasin(_world.GetBlock(q)))) SetFountain(p, runs.Contains(p), false);
    }

    /// <summary>Wasser fällt von hier: in die Schale oder das Becken darunter, bis zu sechs Blöcke tief.</summary>
    private void FallsInto(BlockPos from, HashSet<BlockPos> filled)
    {
        for (int d = 0; d <= 6; d++)
        {
            var p = from.Offset(0, -d, 0);
            ushort id = _world.GetBlock(p);
            if (LeisureIds.IsBasin(id) || LeisureIds.IsBowl(id))
            {
                filled.Add(p);
                return;
            }
            if (BlockRegistry.IsSolid(id)) return;
        }
    }

    private void SetFountain(BlockPos pos, bool runs, bool keeps)
    {
        ushort id = _world.GetBlock(pos);
        var now = LeisureIds.StateOf(id);
        bool cold = AirTemperature(pos.X, pos.Y, pos.Z) < LeisureRules.FreezeAt, water = now != FountainState.Dry;
        var want = cold ? water || _wet.Contains(pos) ? FountainState.Frozen : FountainState.Dry : runs ? FountainState.Running : keeps && water ? FountainState.Filled : FountainState.Dry;
        SetLeisure(pos, LeisureIds.With(id, want));
    }

    private void SetLeisure(BlockPos pos, ushort id)
    {
        if (_world.GetBlock(pos) == id) return;
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    private bool UseFountain(PlayerSession s, BlockPos pos, ushort block, ushort hand, bool sneak)
    {
        var state = LeisureIds.StateOf(block);
        if (hand is ItemIds.Bucket or ItemIds.BucketWater)
        {
            if (!LeisureIds.IsBasin(block) && !LeisureIds.IsBowl(block)) return true;
            if (state == FountainState.Frozen) return Reply(s, "Das Wasser ist gefroren.");
            var pool = LeisureIds.IsBasin(block) ? PoolAt(pos).Where(p => LeisureIds.IsBasin(_world.GetBlock(p))).ToList() : [pos];
            if (hand == ItemIds.BucketWater)
            {
                if (state != FountainState.Dry) return Reply(s, "Das Becken ist schon voll.");
                var bucket = s.Inventory.SelectedStack;
                int pour = Barrels.LitersIn(bucket);
                if (pour < Barrels.BucketLiters) return Reply(s, "Dafür braucht es einen vollen Eimer.");
                SwapOneHeld(s, Barrels.Left(bucket, 0));
                foreach (var p in pool) SetLeisure(p, LeisureIds.With(_world.GetBlock(p), FountainState.Filled));
                EmitSound(Sound.Pour, pos.Center);
            }
            else
            {
                if (state == FountainState.Dry) return Reply(s, "Das Becken ist leer.");
                SwapOneHeld(s, Barrels.Bucket(ItemIds.WaterLiquid, Barrels.BucketLiters));
                if (state == FountainState.Filled) foreach (var p in pool) SetLeisure(p, LeisureIds.With(_world.GetBlock(p), FountainState.Dry)); // stehendes Wasser ist danach fort
                EmitSound(Sound.BucketFill, pos.Center);
            }
            SendInventory(s);
            return true;
        }
        if (!LeisureIds.IsNozzle(block) || sneak || hand != 0 && BlockRegistry.Exists(hand)) return false;
        var next = (JetShape)(((int)LeisureIds.JetOf(block) + 1) % LeisureIds.Jets);
        SetLeisure(pos, LeisureIds.With(block, next));
        EmitSound(Sound.ItemMetal, pos.Center, 0.7f, 1.3f);
        return Reply(s, next switch { JetShape.Spear => "Ein hoher Strahl.", JetShape.Crown => "Ein Kranz aus acht Strahlen.", _ => "Eine Wasserglocke." });
    }

    // ---------------- Vogelbad ----------------

    private void SetBath(BlockPos pos, int state)
    {
        ushort id = _world.GetBlock(pos);
        SetLeisure(pos, (ushort)(id + state - LeisureIds.BathState(id)));
    }

    private void TickBirdbath(BlockPos pos)
    {
        int state = LeisureIds.BathState(_world.GetBlock(pos));
        double t = AirTemperature(pos.X, pos.Y, pos.Z);
        if (state == 1 && t < LeisureRules.FreezeAt) SetBath(pos, 2);
        else if (state == 2 && t > 0.5) SetBath(pos, 1);
        else if (state == 0 && t > 0 && Wet(pos)) SetBath(pos, 1); // der Regen füllt es
    }

    private bool UseBirdbath(PlayerSession s, BlockPos pos, ushort block, ushort hand)
    {
        int state = LeisureIds.BathState(block);
        if (hand == ItemIds.BucketWater && state == 0)
        {
            var bucket = s.Inventory.SelectedStack;
            SwapOneHeld(s, Barrels.Left(bucket, Barrels.LitersIn(bucket) - 1));
            SetBath(pos, 1);
            EmitSound(Sound.Pour, pos.Center, 0.8f, 1.2f);
            SendInventory(s);
            return true;
        }
        if (hand == ItemIds.Bucket && state == 1)
        {
            SwapOneHeld(s, Barrels.Bucket(ItemIds.WaterLiquid, 1));
            SetBath(pos, 0);
            EmitSound(Sound.BucketFill, pos.Center, 0.7f, 1.3f);
            SendInventory(s);
            return true;
        }
        return hand is ItemIds.Bucket or ItemIds.BucketWater && Reply(s, state switch { 0 => "Das Vogelbad ist leer.", 1 => "Das Vogelbad ist voll.", _ => "Das Wasser ist gefroren." });
    }

    // ---------------- Anzeige ----------------

    private ItemStack[] LeisureDisplay(BlockContainer c) => c.Kind == LeisureIds.SnowmanKind
        ? Snowmen.Show(c.Slots, c.Setting, c.Progress)
        : c.IsEmpty && c.Setting == 0 ? [] : LeisureRules.Show(c.Slots, c.Setting, c.Progress, c.Timer > GameHours);

    /// <summary>Meldet gleich, was sich geändert hat.</summary>
    private void ShowLeisure(BlockContainer c)
    {
        if (_catchingUp) return;
        var items = LeisureDisplay(c);
        bool had = _shown.TryGetValue(c.Pos, out var old);
        if (items.Length == 0 && !had || had && SameDisplay(old!, items)) return;
        if (items.Length == 0) _shown.Remove(c.Pos);
        else _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }

    // ---------------- Für Tests und Probelauf ----------------

    /// <summary>Für Tests und den Probelauf: Stand eines Glasbeckens oder Schneemanns.</summary>
    public (ItemStack[] Slots, int Setting, double Progress, double Timer)? LeisureForTest(BlockPos pos)
    {
        (ItemStack[], int, double, double)? found = null;
        RunOnTick(() => found = ContainerAt(pos) is { } c && LeisureIds.IsKind(c.Kind) ? ([.. c.Slots], c.Setting, c.Progress, c.Timer) : null);
        return found;
    }

    /// <summary>Für Tests und den Probelauf: setzt Inhalt und Stand. Was null ist, bleibt.</summary>
    public void SetLeisureForTest(BlockPos pos, ItemStack[]? slots = null, int? setting = null, double? progress = null, double? timer = null) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c || !LeisureIds.IsKind(c.Kind)) return;
        for (int i = 0; slots is not null && i < System.Math.Min(slots.Length, c.Slots.Length); i++) c.Slots[i] = slots[i];
        (c.Setting, c.Progress, c.Timer) = (setting ?? c.Setting, progress ?? c.Progress, timer ?? c.Timer);
        ShowLeisure(c);
    });
}
