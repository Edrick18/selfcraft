using Godot;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Ordnung im Fenster: am Behälter „Alles nehmen“, „Gleiches einlagern“ und „Sortieren“, an den Taschen „Sortieren“ (auch mit der mittleren Maustaste über
/// einem Feld), Doppelklick sammelt, Umschalt und Doppelklick schickt alles Gleiche auf die andere Seite. Gerechnet wird am Server (GameServer.Tidying.cs).
/// </summary>
public partial class InventoryScreen
{
    private sealed record StoreRow(Control Box, Button Store, Button Sort);

    private StoreRow _storeRow = null!;

    /// <summary>Die Knöpfe zum Behälter dieses Bereichs; schmal in zwei Reihen, damit ein Nebenfenster nicht breiter wird als seine Felder.</summary>
    private StoreRow BuildStoreRow(SlotArea area, bool narrow)
    {
        var take = SmallButton("Alles nehmen", () => _client.ContainerAction(area, ContainerAction.TakeAll));
        var store = SmallButton("Gleiches einlagern", () => _client.ContainerAction(area, ContainerAction.StoreSame));
        var sort = SmallButton("Sortieren", () => _client.Sort(area));
        var first = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        first.AddThemeConstantOverride("separation", 4);
        first.AddChild(take);
        if (!narrow) first.AddChild(store);
        first.AddChild(sort);
        if (!narrow) return new StoreRow(first, store, sort);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        box.AddChild(first);
        store.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        box.AddChild(store);
        return new StoreRow(box, store, sort);
    }

    /// <summary>Nur an Behältern, die nichts als gleiche Felder haben; aus einem Kadaver nimmt man nur.</summary>
    private static void ShowStoreRow(StoreRow row, ContainerKind kind)
    {
        row.Box.Visible = ContainerRules.IsStore(kind);
        row.Store.Visible = row.Sort.Visible = kind != ContainerKind.Carcass;
    }

    /// <summary>Die Taste zum Sortieren über einem Feld: den Behälter darunter oder die Taschen sortieren.</summary>
    private void SortAt(SlotView view)
    {
        if (view.Area is SlotArea.Inventory or SlotArea.Container || SideWindows.Of(view.Area) >= 0) _client.Sort(view.Area);
    }

    /// <summary>Zweiter Klick eines Doppelklicks. Falsch, wenn er auf diesem Feld ein gewöhnlicher Klick bleibt (Ergebnis, Ausrüstung, Taschenplatz).</summary>
    private bool DoubleClickOn(SlotView view, bool shift)
    {
        if (view.Area is SlotArea.Output or SlotArea.Armor or SlotArea.OffHand || view.Area == SlotArea.Inventory && _client.Inventory.IsBagSlot(view.Index)) return false;
        _client.ClickSlot(view.Area, view.Index, shift ? SlotButton.MoveAll : SlotButton.Collect);
        return true;
    }
}
