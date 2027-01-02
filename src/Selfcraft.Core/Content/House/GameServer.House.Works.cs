using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket House am Server: Wasser aus dem Rohr, Wanne, Dusche, Toilette, Waschmaschine, Strom und Behaglichkeit. Alle Zahlen vorläufig (Claude).</summary>
public sealed partial class GameServer
{
    /// <summary>So lange läuft die Wanne je Stufe voll (drei Stufen), und so lange rauscht die Spülung (Sekunden).</summary>
    public const double TubSeconds = 8, FlushSeconds = 3;

    /// <summary>So warm fühlt man sich in der Wanne und unter der Dusche mindestens (°C), und so viel kühler ist es vor einem Ventilator, wenn es warm ist.</summary>
    public const double BathWarmth = 26, ShowerWarmth = 23, FanCooling = 4;

    /// <summary>Ab dieser gefühlten Temperatur tut der Ventilator gut, und so weit weht er (Blöcke).</summary>
    public const double FanFrom = 24;
    public const int FanReach = 4;

    private const string NoWater = "Kein Wasser: Rohr mit laufender Pumpe von hinten oder unten anschließen.";

    /// <summary>Wie weit Wanne und Spülung sind (Sekunden), solange Wasser läuft.</summary>
    private readonly Dictionary<BlockPos, double> _houseRuns = [];

    /// <summary>Wasser steht an, auch wenn der Hahn zu ist.</summary>
    private bool HasTapWater(BlockPos pos) => _wet.Contains(pos);

    // ---------------- Hahn ----------------

    private bool UseTap(PlayerSession s, BlockPos pos, ushort block, ItemStack held, bool sneak)
    {
        var spot = HouseIds.Of(block);
        var foot = HouseIds.Group(pos, block).First().Pos; // dort sitzt der Anschluss
        bool tub = spot.Kind.Part == HousePart.Tub;
        int level = tub ? HouseIds.TubLevel(block) : 0;
        if (sneak)
        {
            if (!tub || !held.IsEmpty) return false;
            if (level == 0) return Reply(s, "Die Wanne ist leer.");
            SetHousePhase(pos, block, 0); // den Stöpsel ziehen
            EmitSound(Sound.HoneyRun, pos.Center, 0.8f, 0.7f);
            return true;
        }
        if (!held.IsEmpty && FillAtTap(s, pos, foot, block, held) is { } done) return done;
        if (tub && spot.Half == 1 && HouseIds.IsBath(block)) return Sit(s, pos, block);
        if (HouseIds.Runs(block)) SetHousePhase(pos, block, level);
        else if (!HasTapWater(foot)) return Reply(s, NoWater);
        else if (tub && level == HouseIds.TubFull) return Reply(s, "Die Wanne ist voll. Mit Umschalt und leerer Hand ziehst du den Stöpsel.");
        else SetHousePhase(pos, block, tub ? HouseIds.TubLevels + level : 1);
        _houseRuns.Remove(foot);
        EmitSound(Sound.SwitchClick, pos.Center, 0.4f, 0.8f);
        return true;
    }

    /// <summary>
    /// Eimer, Krug, Gießkanne und Becher am Hahn oder in der Wanne. Aus dem Becher trinkt man gleich: Wasser macht etwas nüchterner. Ein voller Eimer füllt die Wanne um eine Stufe,
    /// anderswo läuft er in den Abfluss. Null: Damit geschieht hier nichts Besonderes.
    /// </summary>
    private bool? FillAtTap(PlayerSession s, BlockPos pos, BlockPos foot, ushort block, ItemStack held)
    {
        bool tub = HouseIds.PartOf(block) == HousePart.Tub, jug = Stowage.IsJug(held.Id), bottle = Bottles.Is(held.Id) && Scoops.Is(held);
        int level = tub ? HouseIds.TubLevel(block) : 0;
        var bucket = jug || bottle ? Scoops.AsBucket(held) : held;
        bool isCup = TinCups.IsEmptyCup(held.Id), can = WaterCans.Holds(held.Id);
        if (!Barrels.IsBucket(bucket.Id) && !isCup && !can) return null;
        if (bucket.Id == ItemIds.BucketWater)
        {
            if (tub && level == HouseIds.TubFull) return Reply(s, "Die Wanne ist voll.");
            if (tub && !bottle) SetHousePhase(pos, block, (HouseIds.Runs(block) ? HouseIds.TubLevels : 0) + level + 1);
            var empty = Barrels.Bucket(0, 0);
            SwapOneHeld(s, jug || bottle ? Scoops.Back(held, empty) : empty);
            EmitSound(Sound.Pour, pos.Center, 0.8f);
            SendInventory(s);
            return true;
        }
        if (!isCup && !can && bucket.Id != ItemIds.Bucket) return Reply(s, "Das ist kein Wasser.");
        if (!HasTapWater(foot))
        {
            if (level == 0) return Reply(s, NoWater);
            if (!isCup && !can && !bottle) SetHousePhase(pos, block, level - 1); // aus der Wanne geschöpft
        }
        if (isCup)
        {
            s.Vitals.Drunk = System.Math.Max(0, s.Vitals.Drunk - 0.1f);
            EmitSound(Sound.Drink, s.Position + new Vec3d(0, 1.4, 0));
            SendStats(s);
            return Reply(s, "Du trinkst einen Becher Wasser.");
        }
        if (can) s.Inventory.SetSlot(s.Inventory.Selected, WaterCans.Filled(held));
        else
        {
            var full = Barrels.Bucket(ItemIds.WaterLiquid, bottle || s.UseMany ? 1 : jug ? Stowage.JugLiters : Barrels.BucketLiters);
            SwapOneHeld(s, jug || bottle ? Scoops.Back(held, full) : full);
        }
        EmitSound(Sound.BucketFill, pos.Center);
        SendInventory(s);
        return true;
    }

    private bool Flush(PlayerSession s, BlockPos pos, ushort block)
    {
        if (!s.Inventory.SelectedStack.IsEmpty) return false;
        if (HouseIds.Runs(block)) return true;
        if (!HasTapWater(pos)) return Reply(s, NoWater);
        _houseRuns[pos] = 0;
        SetHousePhase(pos, block, 1);
        EmitSound(Sound.ToiletFlush, pos.Center);
        return true;
    }

    // ---------------- Takt ----------------

    /// <summary>Aus <see cref="HousePack.Tick"/>, zweimal je Sekunde: laufendes Wasser.</summary>
    internal void HouseTick()
    {
        const int every = TicksPerSecond / 2;
        if (_tickCount % every != 0 || _catchingUp) return;
        const double dt = (double)every / TicksPerSecond;
        foreach (var pos in _active.Where(p => HouseIds.Runs(_world.GetBlock(p))).ToArray())
        {
            ushort id = _world.GetBlock(pos);
            if (!HouseIds.Runs(id) || !HouseIds.HasWater(id)) continue;
            var part = HouseIds.PartOf(id);
            if (part == HousePart.Washer) continue; // läuft mit dem Strom (ServeHouse)
            int level = part == HousePart.Tub ? HouseIds.TubLevel(id) : 0;
            double ran = _houseRuns[pos] = _houseRuns.GetValueOrDefault(pos) + dt;
            if (!HasTapWater(pos) && ran > 1) Stop(level); // versiegt: Pumpe steht, oder andere waren vorher dran
            else if (part == HousePart.Toilet && ran >= FlushSeconds) Stop(0);
            else if (part == HousePart.Tub && ran >= TubSeconds)
            {
                if (level + 1 >= HouseIds.TubFull) Stop(HouseIds.TubFull); // der Überlauf schließt den Hahn
                else SetHousePhase(pos, id, HouseIds.TubLevels + level + 1);
                _houseRuns.Remove(pos);
            }
            void Stop(int phase)
            {
                SetHousePhase(pos, id, phase);
                _houseRuns.Remove(pos);
            }
        }
        foreach (var s in _players.Values)
            if (!s.Dead && Bathing(s) is var how and > 0)
            {
                s.Vitals.Wetness = (float)System.Math.Min(1, s.Vitals.Wetness + (how == 2 ? 1 : 0.5) * dt);
                if (s.Vitals.Drunk > 0) s.Vitals.Drunk = (float)System.Math.Max(0, s.Vitals.Drunk - 0.01 * dt); // eine kalte Dusche ernüchtert
            }
    }

    /// <summary>2 in der gefüllten Wanne, 1 unter der laufenden Dusche, sonst 0.</summary>
    private int Bathing(PlayerSession s)
    {
        if (s.Chair is { } chair && HouseIds.IsBath(_world.GetBlock(chair.At))) return 2;
        var feet = s.Position.ToBlockPos();
        return _world.GetBlock(feet) is var here && HouseIds.Is(here, HousePart.Shower) && HouseIds.Runs(here) ? 1 : 0;
    }

    /// <summary>Block gesetzt oder ersetzt (<see cref="BroadcastBlock"/>).</summary>
    private void HouseBlockChanged(BlockPos pos, ushort id)
    {
        if (_houseRuns.Count > 0 && !HouseIds.Is(id)) _houseRuns.Remove(pos);
    }

    /// <summary>Was man fühlt: warmes Wasser wärmt, ein Ventilator kühlt, wenn es zu warm ist.</summary>
    private double HouseFelt(PlayerSession s, double felt)
    {
        int bath = Bathing(s);
        if (bath > 0) return System.Math.Max(felt, bath == 2 ? BathWarmth : ShowerWarmth);
        if (felt <= FanFrom) return felt;
        var feet = s.Position.ToBlockPos();
        for (int dy = -1; dy <= 3; dy++)
        for (int dz = -FanReach; dz <= FanReach; dz++)
        for (int dx = -FanReach; dx <= FanReach; dx++)
            if (_world.GetBlock(feet.Offset(dx, dy, dz)) is var id && HouseIds.Is(id) && HouseIds.PartOf(id) is HousePart.CeilingFan or HousePart.StandFan && HouseIds.Of(id).Phase == HouseIds.On)
                return System.Math.Max(FanFrom, felt - FanCooling);
        return felt;
    }

    // ---------------- Strom ----------------

    /// <summary>So viel Watt will das Gerät gerade: von Hand aus nichts, die Waschmaschine nur mit Farbe darin und Wasser am Anschluss.</summary>
    private double HouseWatts(BlockPos p, ushort id)
    {
        var s = HouseIds.Of(id);
        if (s.Kind.Part == HousePart.Washer) return HasTapWater(p) && _containers.TryGetValue(p, out var c) && c.Slots.Any(Laundry.IsDyed) ? s.Kind.Watts : 0;
        return s.Phase == HouseIds.Off ? 0 : s.Kind.Watts;
    }

    private void ServeHouse(BlockPos p, ushort id, GridShare share, double dt)
    {
        var s = HouseIds.Of(id);
        bool on = share.Want > 0 && share.Enough;
        if (s.Kind.Part == HousePart.Washer)
        {
            RunWasher(p, id, on, dt);
            return;
        }
        if (s.Phase == HouseIds.Off) return;
        if ((s.Phase == HouseIds.On) != on) SetHousePhase(p, id, on ? HouseIds.On : HouseIds.Waiting);
    }

    /// <summary>Ein Waschgang für alles, was darin liegt; ohne Strom oder Wasser bleibt er stehen, wo er war.</summary>
    private void RunWasher(BlockPos p, ushort id, bool on, double dt)
    {
        if (HouseIds.Runs(id) != on) SetHousePhase(p, id, on ? 1 : 0);
        if (!on || !_containers.TryGetValue(p, out var c)) return;
        c.Progress += dt / Laundry.Seconds;
        if (c.Progress >= 1)
        {
            c.Progress = 0;
            for (int i = 0; i < c.Slots.Length; i++) c.Slots[i] = Laundry.Washed(c.Slots[i]);
            EmitSound(Sound.ToolDone, p.Center, 0.6f, 1.2f);
        }
        if (_tickCount % 5 == 0 || c.Progress == 0) UpdateViewers(c);
    }
}
