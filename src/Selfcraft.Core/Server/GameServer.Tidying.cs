using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Ordnung in Kisten und Taschen: „Alles nehmen“ und „Gleiches einlagern“, Sortieren, per Doppelklick alles Gleiche sammeln oder auf die andere Seite
/// schicken. Am Behälter nur an solchen, die nichts als gleiche Felder haben (<see cref="ContainerRules.IsStore"/>); Taschenplätze fasst nichts davon an.
/// </summary>
public sealed partial class GameServer
{
    private BlockContainer? StoreAt(PlayerSession s, SlotArea area) => WindowOf(s, area) is { } c && ContainerRules.IsStore(c.Kind) ? c : null;

    private void HandleContainerAction(PlayerSession s, ContainerActionMsg m)
    {
        if (s.Dead || StoreAt(s, m.Area) is not { } c) return;
        bool changed = m.Action == ContainerAction.TakeAll ? TakeAllFrom(s, c) : m.Action == ContainerAction.StoreSame && StoreSameInto(s, c);
        if (!changed) return;
        ContainerChanged(s, c);
        SendInventory(s);
    }

    /// <summary>Alles ins Gepäck, wie beim Umschalt-Klick: vorhandene Stapel, Taschen, Leiste. Was nicht passt, bleibt liegen.</summary>
    private static bool TakeAllFrom(PlayerSession s, BlockContainer c)
    {
        bool any = false;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            var stack = c.Slots[i];
            if (stack.IsEmpty || c.VesselLocked(i) || Content.Riding.Tacks.IsGearSlot(c.Kind, i)) continue;
            int rest = s.Inventory.AddFromStore(stack);
            if (rest == stack.Count) continue;
            c.Slots[i] = stack.WithCount(rest);
            any = true;
        }
        return any;
    }

    /// <summary>
    /// Was in den Taschen liegt und wovon der Behälter schon etwas hat, kommt hinein; die Schnellleiste bleibt am Mann. Wer keine Tasche trägt, hat nur
    /// sie, dann gilt es für die Leiste.
    /// </summary>
    private bool StoreSameInto(PlayerSession s, BlockContainer c)
    {
        if (c.Kind == ContainerKind.Carcass) return false; // aus einem Kadaver nimmt man nur
        var kinds = c.Slots.Where(x => !x.IsEmpty).Select(x => (x.Id, x.Extra, x.Hue)).ToHashSet();
        bool packs = s.Inventory.Size > Inventory.FirstContent;
        var (from, to) = packs ? (Inventory.FirstContent, s.Inventory.Size) : (0, Inventory.HotbarSize);
        bool any = false;
        for (int i = from; i < to; i++)
        {
            var stack = s.Inventory[i];
            if (stack.IsEmpty || !kinds.Contains((stack.Id, stack.Extra, stack.Hue)) || RefusesHot(s, c, stack)) continue;
            var rest = c.Insert(stack);
            if (rest == stack) continue;
            s.Inventory.SetSlot(i, rest);
            any = true;
        }
        return any;
    }

    private void HandleSort(PlayerSession s, SortMsg m)
    {
        if (s.Dead) return;
        if (m.Area == SlotArea.Inventory)
        {
            s.Inventory.SortBags();
            SendInventory(s);
        }
        else if (StoreAt(s, m.Area) is { Kind: not ContainerKind.Carcass } c && SortContainer(c)) ContainerChanged(s, c);
    }

    /// <summary>Teilstapel zusammen und geordnet nach vorn. Ein Gefäß, das im Feld bleiben muss, und gefüllte Taschen rühren sich nicht.</summary>
    private static bool SortContainer(BlockContainer c)
    {
        var before = (ItemStack[])c.Slots.Clone();
        var free = new List<int>();
        var list = new List<ItemStack>();
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.VesselLocked(i) || Bags.IsFilled(c.Slots[i]) || Content.Riding.Tacks.IsGearSlot(c.Kind, i)) continue;
            free.Add(i);
            if (c.Slots[i].IsEmpty) continue;
            list.Add(c.Slots[i]);
            c.Slots[i] = ItemStack.Empty;
        }
        foreach (var stack in Tidy.Arrange(list))
        {
            int at = free.FindIndex(i => c.Slots[i].IsEmpty && c.AcceptsHere(i, stack));
            if (at < 0)
            {
                before.CopyTo(c.Slots, 0);
                return false;
            }
            c.Slots[free[at]] = stack;
        }
        return !c.Slots.SequenceEqual(before);
    }

    // ---------------- Doppelklick ----------------

    /// <summary>
    /// Alles Gleiche aus Gepäck und offenen Behältern an den Mauszeiger, bis der Stapel voll ist: erst die Teilstapel, dann die vollen. Aus
    /// Ergebnisfeldern, angelegter Ausrüstung und aus Öfen und Maschinen wird nicht gesammelt.
    /// </summary>
    private void Collect(PlayerSession s, SlotArea area, int slot)
    {
        if (area is SlotArea.Output or SlotArea.Armor or SlotArea.OffHand or SlotArea.Outside) return;
        if (s.Cursor.IsEmpty) // der erste Klick des Doppelklicks hat abgelegt: wieder aufnehmen
        {
            if (StackAt(s, area, slot).IsEmpty) return;
            ClickArea(s, area, slot, SlotButton.Take);
        }
        if (s.Cursor.IsEmpty) return;
        int max = ItemRegistry.MaxStack(s.Cursor.Id);
        var windows = Windows(s).Where(c => ContainerRules.IsStore(c.Kind)).Distinct().ToList();
        var changed = new HashSet<BlockContainer>();
        bool Gathers(ItemStack there, int pass) => s.Cursor.Count < max && there.SameKind(s.Cursor) && there.Count >= max == (pass == 1);
        void Gather(ItemStack part) => s.Cursor = s.Cursor.WithCount(s.Cursor.Count + part.Count) with { Data = Farming.MergedData(s.Cursor, part) };
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < s.Inventory.Size; i++)
                if (!s.Inventory.IsBagSlot(i) && Gathers(s.Inventory[i], pass)) Gather(s.Inventory.Take(i, max - s.Cursor.Count));
            foreach (var c in windows)
                for (int i = 0; i < c.Slots.Length; i++)
                {
                    var there = c.Slots[i];
                    if (c.VesselLocked(i) || !Gathers(there, pass)) continue;
                    var part = there.WithCount(System.Math.Min(there.Count, max - s.Cursor.Count));
                    c.Slots[i] = there.WithCount(there.Count - part.Count);
                    Gather(part);
                    changed.Add(c);
                }
        }
        foreach (var c in changed) ContainerChanged(s, c);
    }

    /// <summary>
    /// Umschalt und Doppelklick: alles Gleiche dieser Seite auf die andere. Aus dem Gepäck in den offenen Behälter oder ins Lager, ohne beides zwischen
    /// Leiste und Taschen; aus dem Behälter ins Gepäck. Der erste Klick hat das Feld meist schon geleert, dann gilt, was darin lag.
    /// </summary>
    private void MoveAll(PlayerSession s, SlotArea area, int slot)
    {
        var kind = StackAt(s, area, slot);
        if (kind.IsEmpty && s.LastQuick.Area == area && s.LastQuick.Slot == slot) kind = s.LastQuick.Stack;
        if (kind.IsEmpty) return;
        if (area == SlotArea.Inventory)
        {
            bool windows = Windows(s).Count > 0, storage = !windows && OpenNet(s) is not null;
            bool hot = slot < Inventory.HotbarSize;
            var (from, to) = windows || storage ? (0, s.Inventory.Size) : hot ? (0, Inventory.HotbarSize) : (Inventory.FirstContent, s.Inventory.Size);
            for (int i = from; i < to; i++)
            {
                if (s.Inventory.IsBagSlot(i) || !s.Inventory[i].SameKind(kind)) continue;
                if (windows) QuickMoveIntoContainer(s, i);
                else if (storage) QuickMoveIntoStorage(s, i);
                else
                {
                    var stack = s.Inventory[i];
                    var (first, end) = hot ? (Inventory.FirstContent, s.Inventory.Size) : (0, Inventory.HotbarSize);
                    s.Inventory.SetSlot(i, stack.WithCount(s.Inventory.Add(stack, first, end, skip: i)));
                }
            }
        }
        else if (StoreAt(s, area) is { } c)
        {
            bool any = false;
            for (int i = 0; i < c.Slots.Length; i++)
            {
                var stack = c.Slots[i];
                if (c.VesselLocked(i) || !stack.SameKind(kind)) continue;
                c.Slots[i] = stack.WithCount(s.Inventory.AddFromStore(stack));
                any = true;
            }
            if (any) ContainerChanged(s, c);
        }
    }
}
