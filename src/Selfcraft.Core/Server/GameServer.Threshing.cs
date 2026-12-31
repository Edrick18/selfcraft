using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Dreschmaschine (<see cref="FieldMachines"/>): Garben auflegen, drehen (Kurbel oder Welle), Korn, Samen, Fasern und Stroh herausnehmen.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf Dreschmaschine und Feldwinde, vom Paket Wasser gerufen.</summary>
    internal bool UseFieldMachine(int player, BlockPos pos, ushort id)
    {
        if (!FieldMachines.HasShaft(id) || PlayerById(player) is not { } s || ContainerAt(pos) is not { } c) return false;
        return FieldMachines.IsThresher(id) ? UseThresher(s, c) : UseWinch(s, c);
    }

    private bool UseThresher(PlayerSession s, BlockContainer c)
    {
        var held = s.Inventory.SelectedStack;
        if (FieldItems.IsSheaf(held.Id))
        {
            var rest = FeedThresher(c, held);
            if (rest.Count == held.Count) return Reply(s, c.Slots[FieldMachines.SheafSlot].Id == held.Id ? "Mehr Garben passen nicht hinein." : "Erst muss die andere Sorte durch sein.");
            s.Inventory.SetSlot(s.Inventory.Selected, rest);
            SendInventory(s);
            EmitSound(Sound.Reap, c.Pos.Center + new Vec3d(0, 0.4, 0), 0.7f, 0.85f);
            return true;
        }
        if (!held.IsEmpty) return true;
        // Korn zuerst, dann Stroh; liegt nichts im Kasten, kommt eine angefangene Ladung Garben zurück
        int slot = Enumerable.Range(FieldMachines.FirstOut, FieldMachines.ThresherSlots - 1).Append(FieldMachines.SheafSlot).FirstOrDefault(i => !c.Slots[i].IsEmpty, -1);
        if (slot < 0) return true;
        s.Inventory.SetSlot(s.Inventory.Selected, c.Slots[slot].WithCount(System.Math.Min(c.Slots[slot].Count, ItemRegistry.MaxStack(c.Slots[slot].Id))));
        c.Slots[slot] = c.Slots[slot].WithCount(c.Slots[slot].Count - s.Inventory.SelectedStack.Count);
        SendInventory(s);
        EmitSound(Sound.Strew, c.Pos.Center, 0.7f);
        ShowThresher(c);
        return true;
    }

    /// <summary>Garben auf den Einwurf, eine Sorte zur Zeit. Gibt zurück, was nicht passt.</summary>
    private ItemStack FeedThresher(BlockContainer c, ItemStack stack)
    {
        ref var sheaves = ref c.Slots[FieldMachines.SheafSlot];
        if (!FieldItems.IsSheaf(stack.Id) || !sheaves.IsEmpty && sheaves.Id != stack.Id) return stack;
        int have = sheaves.IsEmpty ? 0 : sheaves.Count, n = System.Math.Min(stack.Count, FieldMachines.SheavesIn - have);
        if (n <= 0) return stack;
        sheaves = stack.WithCount(have + n);
        ShowThresher(c);
        return stack.WithCount(stack.Count - n);
    }

    /// <summary>Im Takt der Maschinen; <paramref name="dt"/>: Sekunden mal Leistung.</summary>
    private void TickThresher(BlockContainer c, double dt)
    {
        if (dt > 0 && FieldMachines.Threshes(c.Slots))
        {
            c.Progress += dt / FieldMachines.ThreshSeconds;
            while (c.Progress >= 1 && FieldMachines.Threshes(c.Slots))
            {
                c.Progress -= 1;
                var crop = FieldItems.CropOf(c.Slots[FieldMachines.SheafSlot].Id)!;
                c.Slots[FieldMachines.SheafSlot] = c.Slots[FieldMachines.SheafSlot].WithCount(c.Slots[FieldMachines.SheafSlot].Count - 1);
                foreach (var drop in ThreshedOut(crop))
                    if (IntoThresher(c, drop) is { IsEmpty: false } rest) DropFromBlock(c.Pos, rest);
            }
        }
        else if (!FieldMachines.Threshes(c.Slots)) c.Progress = 0;
        ShowThresher(c);
    }

    /// <summary>Eine Garbe gibt so viel wie die Pflanze von Hand (<see cref="BlockDrops.Roll"/>), dazu Stroh.</summary>
    private List<ItemStack> ThreshedOut(CropDef crop)
    {
        var drops = BlockDrops.Roll(crop.RipeStage, null, _rng);
        if (FieldMachines.StrawOf(crop) is > 0 and var straw) drops.Add(new ItemStack(ItemIds.DryGrass, straw));
        return drops;
    }

    private static ItemStack IntoThresher(BlockContainer c, ItemStack drop)
    {
        foreach (bool empty in (bool[])[false, true])
            for (int i = FieldMachines.FirstOut; i < FieldMachines.ThresherSlots && !drop.IsEmpty; i++)
            {
                var s = c.Slots[i];
                if (s.IsEmpty != empty || !empty && !s.SameKind(drop)) continue;
                int have = empty ? 0 : s.Count, n = System.Math.Min(drop.Count, ItemRegistry.MaxStack(drop.Id) - have);
                if (n <= 0) continue;
                c.Slots[i] = drop.WithCount(have + n) with { Data = empty ? drop.Data : Farming.MergedData(s, drop.WithCount(n)) };
                drop = drop.WithCount(drop.Count - n);
            }
        return drop;
    }

    private void ShowThresher(BlockContainer c) => ShowNow(c, FieldDisplay(c));

    /// <summary>Dreschmaschine und Feldwinde im Bild, für den Takt der Anzeigen.</summary>
    private ItemStack[] FieldDisplay(BlockContainer c) => c.Kind == ContainerKind.Thresher ? FieldMachines.ThresherMarker(c.Slots, HandTurned(c.Pos)) : WinchDisplay(c);

    /// <summary>Für Tests: die Dreschmaschine so viele Sekunden bei voller Kraft drehen; gibt zurück, was darin ist.</summary>
    public ItemStack[] ThreshForTest(BlockPos pos, double seconds)
    {
        ItemStack[] slots = [];
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is not { Kind: ContainerKind.Thresher } c) return;
            TickThresher(c, seconds);
            slots = [.. c.Slots];
        });
        return slots;
    }
}
