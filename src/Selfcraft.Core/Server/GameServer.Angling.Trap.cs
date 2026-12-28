using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Die Reuse: ein Behälter ohne Fenster, der im Wasser auf dem Grund steht. Mit Köder bestückt, fängt sie über Stunden kleine Fische, wenn dort
/// welche leben, dazwischen Krebse. <see cref="BlockContainer.Timer"/> ist der Spieltag der letzten Prüfung, <see cref="BlockContainer.Progress"/> der Weg zum
/// nächsten Fisch; gezählt wird nach dem Kalender, also auch, während niemand in der Nähe war (wie beim Bienenkorb).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft (in Sekunden) sieht eine Reuse nach, ob einer hineingeschwommen ist.</summary>
    private const int TrapCheckSeconds = 2;

    private bool PlaceTrap(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (!Angling.IsTrap(item)) return false;
        id = BlockRegistry.IsStillWater(_world.GetBlock(pos)) ? Angling.WithFill(Facings.Make(BlockIds.FishTrap, look), TrapFill.Empty) : null;
        refusal = "Die Reuse gehört ins Wasser.";
        return true;
    }

    private void TrapPlaced(BlockPos pos, ushort id)
    {
        if (Angling.IsTrap(id) && ContainerAt(pos) is { } c) c.Timer = _calendar.TotalDays;
    }

    private void TickTraps()
    {
        if (_tickCount % (TicksPerSecond * TrapCheckSeconds) != 0 || _containers.Count == 0) return;
        foreach (var c in _containers.Values.Where(c => c.Kind == ContainerKind.FishTrap).ToList())
        {
            if (!_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) continue; // die Zeit läuft weiter, gezählt wird beim nächsten Mal
            if (Angling.IsTrap(_world.GetBlock(c.Pos))) TickTrap(c);
            else _containers.Remove(c.Pos);
        }
    }

    private void TickTrap(BlockContainer c)
    {
        double now = _calendar.TotalDays;
        double hours = c.Timer <= 0 ? 0 : System.Math.Max(0, (now - c.Timer) * 24);
        c.Timer = now;
        if (hours <= 0) return;
        bool caught = false;
        while (!c.Slots[Angling.TrapBaitSlot].IsEmpty && Array.FindIndex(c.Slots, Angling.TrapBaitSlot + 1, x => x.IsEmpty) is > 0 and var free)
        {
            var kind = Angling.BaitOf(c.Slots[Angling.TrapBaitSlot].Id);
            if (!Angling.FitsTrap(c.Slots[Angling.TrapBaitSlot].Id)) break;
            var living = TrapFish(c.Pos);
            double all = living.Sum(f => f.Share), eager = living.Sum(f => TrapShare(f, kind));
            if (eager <= 0) break;
            double need = (1 - c.Progress) * Angling.TrapHours * all / eager;
            if (hours < need)
            {
                c.Progress += hours * eager / (Angling.TrapHours * all);
                break;
            }
            hours -= need;
            c.Progress = _rng.NextDouble() * 0.8 - 0.4; // mal kommt der nächste früher, mal später
            if (kind is BaitKind.Meat or BaitKind.StinkMeat || _rng.NextDouble() < 0.5) // Krebse kommen vor allem zu Fleisch
                if (_rng.NextDouble() < Angling.TrapCrab && CrabsAt(c.Pos))
                {
                    c.Slots[free] = new ItemStack(ItemIds.RawCrab, 1);
                    c.Slots[Angling.TrapBaitSlot] = c.Slots[Angling.TrapBaitSlot].WithCount(c.Slots[Angling.TrapBaitSlot].Count - 1);
                    caught = true;
                    continue;
                }
            double at = _rng.NextDouble() * eager;
            var def = living[^1];
            foreach (var f in living)
                if ((at -= TrapShare(f, kind)) < 0) { def = f; break; }
            double size = System.Math.Min(FishSize(), Angling.TrapFishLength / def.Length); // größer passt nicht durch die Öffnung
            c.Slots[free] = FishItems.Caught(def, size);
            FishedOut(c.Pos.Center, BoatNet.Weight(def, size));
            c.Slots[Angling.TrapBaitSlot] = c.Slots[Angling.TrapBaitSlot].WithCount(c.Slots[Angling.TrapBaitSlot].Count - 1);
            caught = true;
        }
        if (caught) ShowTrap(c);
    }

    /// <summary>Leben in diesem Wasser Flusskrebse oder Strandkrabben (<see cref="WaterCreatures.Homes"/>)?</summary>
    private bool CrabsAt(BlockPos pos)
    {
        int top = pos.Y;
        while (top < pos.Y + 24 && BlockRegistry.IsLiquid(_world.GetBlock(pos.X, top + 1, pos.Z))) top++;
        double mean = _climate.MeanTemperature(pos.X, pos.Z);
        var water = WaterCreatures.HabitatAt(_world.Generator, _world, pos.X, top, pos.Z, mean);
        int depth = System.Math.Max(1, FishHabitat.DepthBelow(_world, pos.X, top, pos.Z));
        return WaterCreatures.Suits(WaterCreatures.Home(EntityKind.Crayfish), water, depth, mean) || WaterCreatures.Suits(WaterCreatures.Home(EntityKind.ShoreCrab), water, depth, mean);
    }

    private static double TrapShare(FishDef fish, BaitKind bait) =>
        fish.Share * (!Angling.Likes(fish, bait) ? Angling.TrapDislike : Angling.IsStink(bait) ? Angling.StinkPull : 1);

    /// <summary>Kleine Fische, die im Wasser um diese Reuse leben können; keine in Pfützen, Gräben und unter Eis.</summary>
    private List<FishDef> TrapFish(BlockPos pos)
    {
        int top = pos.Y;
        while (top < pos.Y + 24 && BlockRegistry.IsLiquid(_world.GetBlock(pos.X, top + 1, pos.Z))) top++;
        // Am Ufer ist es oft nur einen Block tief: Es zählt das tiefere Wasser nebenan
        int area = 0, depth = 0;
        foreach (var (dx, dz) in TrapLooks)
        {
            int x = pos.X + dx, z = pos.Z + dz;
            if (!BlockRegistry.IsStillWater(_world.GetBlock(x, top, z))) continue;
            int here = FishHabitat.Area(_world, x, top, z);
            if (here < area) continue;
            (area, depth) = (here, System.Math.Max(depth, FishHabitat.DepthBelow(_world, x, top, z)));
        }
        if (area < Angling.TrapWater) return [];
        var water = FishHabitat.WaterAt(_world.Generator, _world, pos.X, top, pos.Z);
        double air = AirTemperature(pos.X, top, pos.Z);
        return Fishes.All.Where(f => f.Length <= Angling.TrapFishLength && FishHabitat.Suits(f, water, air, depth, area)).ToList();
    }

    private static readonly (int X, int Z)[] TrapLooks = [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (2, 0), (-2, 0), (0, 2), (0, -2)];

    /// <summary>
    /// Rechtsklick: Köder aus der Hand hineinlegen (mit Umschalt so viele, wie passen); sonst den Fang herausnehmen, und ist keiner da, mit leerer Hand
    /// den Köder.
    /// </summary>
    private bool UseTrap(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Angling.IsTrap(id)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        TickTrap(c);
        var held = s.Inventory.SelectedStack;
        var bait = c.Slots[Angling.TrapBaitSlot];
        if (!held.IsEmpty && Angling.FitsTrap(held.Id) && (bait.IsEmpty || bait.SameKind(held) && bait.Count < Angling.TrapBait))
        {
            int have = bait.IsEmpty ? 0 : bait.Count, put = System.Math.Min(sneak ? held.Count : 1, Angling.TrapBait - have);
            c.Slots[Angling.TrapBaitSlot] = held.WithCount(have + put) with { Data = bait.IsEmpty ? held.Data : Farming.MergedData(bait, held.WithCount(put)) };
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - put));
            if (bait.IsEmpty) c.Timer = _calendar.TotalDays;
        }
        else if (c.Slots.Skip(1).Any(x => !x.IsEmpty))
        {
            for (int i = 1; i < c.Slots.Length; i++)
            {
                if (c.Slots[i].IsEmpty) continue;
                GiveOrDrop(s, c.Slots[i], s.Position + new Vec3d(0, 1, 0), send: false);
                c.Slots[i] = ItemStack.Empty;
            }
        }
        else if (held.IsEmpty && !bait.IsEmpty)
        {
            GiveOrDrop(s, bait, s.Position + new Vec3d(0, 1, 0), send: false);
            c.Slots[Angling.TrapBaitSlot] = ItemStack.Empty;
        }
        else return true;
        SendInventory(s);
        EmitSound(Sound.TrapCreak, pos.Center);
        ShowTrap(c);
        return true;
    }

    /// <summary>Was darin ist, sieht man der Reuse an: Köder, erste Fische, voll.</summary>
    private void ShowTrap(BlockContainer c)
    {
        ushort now = _world.GetBlock(c.Pos);
        if (!Angling.IsTrap(now)) return;
        ushort want = Angling.WithFill(now, Angling.FillFor(c.Slots));
        if (want == now) return;
        _world.SetByPlayer(c.Pos, want);
        BroadcastBlock(c.Pos, want);
    }

    /// <summary>Für Tests: was in der Reuse steckt (zuerst der Köder), leer, wenn dort keine steht.</summary>
    public ItemStack[] TrapForTest(BlockPos pos)
    {
        ItemStack[] result = [];
        RunOnTick(() => result = _containers.TryGetValue(pos, out var c) && c.Kind == ContainerKind.FishTrap ? [.. c.Slots] : []);
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Spielzeit vergehen lassen, als wäre inzwischen niemand hier gewesen.</summary>
    public void AgeTrapForTest(BlockPos pos, double hours) => RunOnTick(() =>
    {
        if (!_containers.TryGetValue(pos, out var c) || c.Kind != ContainerKind.FishTrap) return;
        c.Timer -= hours / 24;
        TickTrap(c);
    });
}
