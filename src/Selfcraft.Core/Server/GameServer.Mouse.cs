using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Handgriffe im offenen Fenster wie im Vorbild Vintage Story: Das Rad schiebt einzelne Stücke, eine Zahlentaste tauscht das Feld unter der Maus mit der
/// Schnellleiste, Q wirft daraus weg, und ein Klick neben die Fenster wirft weg, was am Mauszeiger hängt. Alles baut auf den gewöhnlichen Klicks auf
/// (<see cref="ClickArea"/>), damit jede Regel eines Felds nur an einer Stelle steht. Taschenplätze ändert davon nichts.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Alle Tasten ab <see cref="SlotButton.WheelOut"/>. Wahr, wenn dabei etwas hergestellt wurde.</summary>
    private bool ExtraClick(PlayerSession s, SlotArea area, int slot, int button)
    {
        if (area == SlotArea.Inventory && (slot >= s.Inventory.Size || s.Inventory.IsBagSlot(slot) && button is not (SlotButton.DropOne or SlotButton.DropAll))) return false;
        switch (button)
        {
            case SlotButton.WheelOut or SlotButton.WheelIn: return Wheel(s, area, slot, button == SlotButton.WheelOut);
            case SlotButton.DropOne or SlotButton.DropAll:
                ThrowFrom(s, area, slot, button == SlotButton.DropAll);
                return false;
            case SlotButton.SwapOffhand:
                SwapWithOffHand(s, area, slot);
                return false;
            case SlotButton.Collect:
                Collect(s, area, slot); // GameServer.Tidying.cs
                return false;
            case SlotButton.MoveAll:
                MoveAll(s, area, slot);
                return false;
            case >= SlotButton.Number and < SlotButton.Number + Inventory.HotbarSize: return SwapWithHotbar(s, area, slot, button - SlotButton.Number);
            default: return false;
        }
    }

    /// <summary>Was in diesem Feld liegt; leer, wenn es das Feld nicht gibt.</summary>
    private ItemStack StackAt(PlayerSession s, SlotArea area, int slot) => area switch
    {
        SlotArea.Inventory when slot < s.Inventory.Size => s.Inventory[slot],
        SlotArea.Grid when slot < Recipes.GridSize => s.Grid[slot],
        SlotArea.OffHand => s.OffHand,
        SlotArea.Armor when slot < s.Armor.Length => s.Armor[slot],
        _ => WindowOf(s, area) is { } c && slot < c.Slots.Length ? c.Slots[slot] : ItemStack.Empty,
    };

    /// <summary>
    /// Mit diesem Stapel am Mauszeiger klicken; was danach am Zeiger hängt, kommt zurück. Was wirklich am Mauszeiger ist, bleibt davon unberührt.
    /// </summary>
    private ItemStack ClickWith(PlayerSession s, ItemStack hand, SlotArea area, int slot, bool right, out bool made)
    {
        var cursor = s.Cursor;
        s.Cursor = hand;
        made = ClickArea(s, area, slot, right ? SlotButton.Half : SlotButton.Take);
        (hand, s.Cursor) = (s.Cursor, cursor);
        return hand;
    }

    // ---------------- Rad ----------------

    private bool Wheel(PlayerSession s, SlotArea area, int slot, bool away)
    {
        if (area == SlotArea.Armor) return false;
        if (area == SlotArea.Output) return away && s.Cursor.IsEmpty && CraftInto(s, toInventory: true);
        var there = StackAt(s, area, slot);
        if (!s.Cursor.IsEmpty)
        {
            // Mit etwas am Mauszeiger: eins ablegen, eins aufnehmen
            if (!away && (there.IsEmpty || there.SameKind(s.Cursor))) ClickArea(s, area, slot, SlotButton.Half);
            else if (away && there.SameKind(s.Cursor) && s.Cursor.Count < ItemRegistry.MaxStack(there.Id) && TakeOneAt(s, area, slot) is { IsEmpty: false } one)
                s.Cursor = s.Cursor.WithCount(s.Cursor.Count + 1) with { Data = Farming.MergedData(s.Cursor, one) };
        }
        else if (there.IsEmpty) { }
        else if (away) SendOneAway(s, area, slot);
        else FetchOne(s, area, slot, there);
        return false;
    }

    /// <summary>
    /// Ein Stück aus diesem Feld nehmen; leer, wenn es nicht herausgeht. Aus einem Behälter mit dem gewöhnlichen Rechtsklick, der die Hälfte nimmt, damit
    /// alle Regeln des Felds gelten; was davon zu viel ist, geht zurück.
    /// </summary>
    private ItemStack TakeOneAt(PlayerSession s, SlotArea area, int slot)
    {
        var there = StackAt(s, area, slot);
        if (there.IsEmpty || Barrels.IsLiquid(there.Id) || area == SlotArea.Armor) return ItemStack.Empty;
        if (area == SlotArea.Inventory) return s.Inventory.Take(slot, 1);
        var taken = ClickWith(s, ItemStack.Empty, area, slot, right: true, out _);
        if (taken.Count <= 1) return taken;
        var rest = StackAt(s, area, slot);
        rest = taken.WithCount(taken.Count - 1 + (rest.IsEmpty ? 0 : rest.Count));
        if (area == SlotArea.Grid) s.Grid[slot] = rest;
        else if (area == SlotArea.OffHand) s.OffHand = rest;
        else if (WindowOf(s, area) is { } c)
        {
            c.Slots[slot] = rest;
            ContainerChanged(s, c);
        }
        return taken.WithCount(1);
    }

    /// <summary>
    /// Was von einem Stück übrig ist, das aus diesem Feld des Gepäcks kam: dorthin zurück, sonst ins Gepäck oder vor die Füße. Es kann auch etwas anderes
    /// sein als das, was hineinging.
    /// </summary>
    private void PutBack(PlayerSession s, int slot, ItemStack back)
    {
        if (back.IsEmpty) return;
        var here = s.Inventory[slot];
        if (here.IsEmpty && !Bags.IsFilled(back) && s.Inventory.Accepts(slot, back)) s.Inventory.SetSlot(slot, back);
        else if (here.SameKind(back) && here.Count + back.Count <= ItemRegistry.MaxStack(back.Id))
            s.Inventory.SetSlot(slot, here.WithCount(here.Count + back.Count) with { Data = Farming.MergedData(here, back) });
        else GiveOrDrop(s, back, s.Position + new Vec3d(0, 1, 0), send: false);
    }

    /// <summary>Rad nach oben: aus dem Gepäck ins offene Fenster oder Lager, sonst zwischen Schnellleiste und Taschen; aus allem anderen ins Gepäck.</summary>
    private void SendOneAway(PlayerSession s, SlotArea area, int slot)
    {
        if (area != SlotArea.Inventory)
        {
            if (s.Inventory.CanFit(StackAt(s, area, slot).WithCount(1)) && TakeOneAt(s, area, slot) is { IsEmpty: false } taken)
                GiveOrDrop(s, taken, s.Position + new Vec3d(0, 1, 0), send: false);
            return;
        }
        // Erst heraus, dann hinein: So gibt es das Stück nie zweimal, was immer das Ziel zurückgibt
        var one = s.Inventory.Take(slot, 1);
        var windows = Windows(s);
        foreach (var c in windows)
        {
            if (c.Kind is ContainerKind.Carcass or ContainerKind.ArmorStand or ContainerKind.Crafter || RefusesHot(s, c, one)) continue;
            var rest = c.Insert(one);
            if (rest == one) continue;
            ContainerChanged(s, c);
            one = rest;
            break;
        }
        if (windows.Count == 0 && OpenNet(s) is { } net)
        {
            one = StoreInto(net, one);
            SendTerminal(s, force: true);
        }
        else if (windows.Count == 0)
        {
            var (from, to) = slot < Inventory.HotbarSize ? (Inventory.FirstContent, s.Inventory.Size) : (0, Inventory.HotbarSize);
            one = one.WithCount(s.Inventory.Add(one, from, to, skip: slot));
        }
        PutBack(s, slot, one);
    }

    /// <summary>Rad nach unten: noch eins von derselben Sorte hierher holen, auf dem umgekehrten Weg.</summary>
    private void FetchOne(PlayerSession s, SlotArea area, int slot, ItemStack there)
    {
        if (area != SlotArea.Inventory)
        {
            for (int i = s.Inventory.Size - 1; i >= 0; i--) // zuerst aus den Taschen
            {
                if (s.Inventory.IsBagSlot(i) || !s.Inventory[i].SameKind(there)) continue;
                PutBack(s, i, ClickWith(s, s.Inventory.Take(i, 1), area, slot, right: true, out _));
                return;
            }
            return;
        }
        if (there.Count >= ItemRegistry.MaxStack(there.Id)) return;
        var windows = Windows(s);
        ItemStack got = ItemStack.Empty;
        if (windows.Count > 0)
        {
            foreach (var w in Enumerable.Range(0, SideWindows.Max).Select(SideWindows.Area).Prepend(SlotArea.Container))
                for (int i = 0; got.IsEmpty && i < (WindowOf(s, w)?.Slots.Length ?? 0); i++)
                    if (WindowOf(s, w) is { } c && ContainerRules.IsPlain(c.Kind) && c.Slots[i].SameKind(there)) got = TakeOneAt(s, w, i);
        }
        else if (OpenNet(s) is { } net)
        {
            got = TakeFrom(net, there.Id, there.Data, 1, there.Extra, there.Hue);
            SendTerminal(s, force: true);
        }
        else
        {
            var (from, to) = slot < Inventory.HotbarSize ? (Inventory.FirstContent, s.Inventory.Size) : (0, Inventory.HotbarSize);
            for (int i = from; got.IsEmpty && i < to; i++) if (i != slot && s.Inventory[i].SameKind(there)) got = s.Inventory.Take(i, 1);
        }
        if (got.IsEmpty) return;
        ref var here = ref s.Inventory.SlotRef(slot);
        if (here.SameKind(got)) here = here.WithCount(here.Count + 1) with { Data = Farming.MergedData(here, got) };
        else GiveOrDrop(s, got, s.Position + new Vec3d(0, 1, 0), send: false);
    }

    // ---------------- Zahlentaste ----------------

    /// <summary>Wie ein Linksklick mit dem, was in diesem Feld der Schnellleiste liegt; was zurückkommt, liegt danach dort.</summary>
    private bool SwapWithHotbar(PlayerSession s, SlotArea area, int slot, int hotbar)
    {
        if (area == SlotArea.Inventory && slot == hotbar) return false;
        var mine = s.Inventory[hotbar];
        s.Inventory.SetSlot(hotbar, ItemStack.Empty);
        var back = ClickWith(s, mine, area, slot, right: false, out bool made);
        if (back.IsEmpty) return made;
        if (s.Inventory[hotbar].IsEmpty && !Bags.IsFilled(back)) s.Inventory.SetSlot(hotbar, back);
        else GiveOrDrop(s, back, s.Position + new Vec3d(0, 1, 0), send: false); // beim Herstellen kam ein Rest dazwischen
        return made;
    }

    // ---------------- Nebenhand ----------------

    /// <summary>Taste X über einem Feld: mit der Nebenhand tauschen. Am Behälter wie ein Linksklick mit dem aus der Nebenhand, damit alle Regeln des Felds gelten.</summary>
    private void SwapWithOffHand(PlayerSession s, SlotArea area, int slot)
    {
        if (area is SlotArea.Armor or SlotArea.Output or SlotArea.OffHand or SlotArea.Outside) return;
        if (area == SlotArea.Inventory && s.Inventory.IsBagSlot(slot)) return; // eine Tasche trägt man nicht in der Nebenhand (dort zeigt das Feld nur ihr Abbild)
        var there = StackAt(s, area, slot);
        var off = s.OffHand;
        if (there.IsEmpty && off.IsEmpty) return;
        if (area == SlotArea.Inventory)
        {
            if (!off.IsEmpty && !s.Inventory.Accepts(slot, off)) return;
            s.Inventory.SetSlot(slot, off);
            s.OffHand = there;
        }
        else if (area == SlotArea.Grid && slot < Recipes.GridSize)
        {
            if (Bags.IsFilled(off)) return;
            (s.Grid[slot], s.OffHand) = (off, there);
        }
        else if (!there.SameKind(off) && WindowOf(s, area) is { Kind: not ContainerKind.ArmorStand })
        {
            s.OffHand = ItemStack.Empty; // sonst gäbe es das während des Klicks zweimal
            s.OffHand = ClickWith(s, off, area, slot, right: false, out _);
        }
    }

    // ---------------- Wegwerfen ----------------

    /// <summary>Wirft einen Stapel in Blickrichtung vor den Spieler.</summary>
    private void Toss(PlayerSession s, ItemStack stack)
    {
        if (stack.IsEmpty) return;
        double yaw = s.Yaw, pitch = s.Pitch;
        var look = new Vec3d(-System.Math.Sin(yaw) * System.Math.Cos(pitch), System.Math.Sin(pitch), -System.Math.Cos(yaw) * System.Math.Cos(pitch));
        var from = s.Position + new Vec3d(0, PlayerBody.EyeHeight - 0.3, 0);
        SpawnDroppedItem(from, stack, look * 4.5 + new Vec3d(0, 1.5, 0), 1.5);
        EmitPut(stack.Id, from);
    }

    /// <summary>Klick neben alle Fenster: links alles, rechts ein Stück vom Mauszeiger. Eine gefüllte Tasche ist ein Stück und fällt mit ihrem Inhalt.</summary>
    private void ThrowCursor(PlayerSession s, bool one)
    {
        var stack = one ? s.Cursor.WithCount(System.Math.Min(1, s.Cursor.Count)) : s.Cursor;
        s.Cursor = s.Cursor.WithCount(s.Cursor.Count - stack.Count);
        Toss(s, stack);
    }

    /// <summary>Q über einem Feld: ein Stück oder alles daraus fällt vor den Spieler.</summary>
    private void ThrowFrom(PlayerSession s, SlotArea area, int slot, bool all)
    {
        var there = StackAt(s, area, slot);
        if (there.IsEmpty || Barrels.IsLiquid(there.Id)) return;
        if (area == SlotArea.Inventory) Toss(s, s.Inventory.Take(slot, all ? int.MaxValue : 1));
        else Toss(s, all || there.Count == 1 ? ClickWith(s, ItemStack.Empty, area, slot, right: false, out _) : TakeOneAt(s, area, slot));
    }
}
