using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Taschen im Inventarfenster: vier Taschenplätze neben der Überschrift (am Lager neben dem Raster) und darunter alle Plätze der getragenen Taschen
/// hintereinander. Plätze, in die nur eine Sorte passt, haben ihre eigene Farbe. Ohne Tasche ist das Raster leer.
/// </summary>
public partial class InventoryScreen
{
    private const int PackColumns = Inventory.HotbarSize;

    private HBoxContainer _bagRow = null!;
    private Control _packRow = null!;
    private GridContainer _bagSlots = null!;

    /// <summary>Überschrift, rechts daneben die vier Taschenplätze.</summary>
    private Control BuildBagRow()
    {
        _bagRow = new HBoxContainer();
        _packHeading = Heading("Taschen");
        _packHeading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _packHeading.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        _bagRow.AddChild(_packHeading);
        var sort = SmallButton("Sortieren", () => _client.Sort(SlotArea.Inventory));
        sort.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        _bagRow.AddChild(sort);
        _bagSlots = new GridContainer { Columns = Inventory.BagSlots };
        _bagSlots.AddThemeConstantOverride("h_separation", 4);
        _bagSlots.AddThemeConstantOverride("v_separation", 4);
        _bagRow.AddChild(_bagSlots);
        for (int i = 0; i < Inventory.BagSlots; i++) _inv.Add(MakeSlot(_bagSlots, SlotArea.Inventory, Inventory.FirstBag + i));
        return _bagRow;
    }

    /// <summary>Die Felder für den Inhalt: so viele, wie vier der größten Taschen haben; zu sehen sind nur die, die es gerade gibt.</summary>
    private void BuildPackSlots(GridContainer pack)
    {
        for (int i = 0; i < Inventory.BagSlots * Bags.MostSlots; i++)
        {
            var view = MakeSlot(pack, SlotArea.Inventory, Inventory.FirstContent + i);
            view.Panel.Visible = false;
            _inv.Add(view);
        }
    }

    /// <summary>Am Lager zählt jede Zeile: Dort stehen die Taschenplätze zu zweit unter dem Knopf neben dem Raster.</summary>
    private void PlaceBagSlots(bool terminal)
    {
        _bagSlots.GetParent().RemoveChild(_bagSlots);
        _bagSlots.Columns = terminal ? 2 : Inventory.BagSlots;
        _bagSlots.SizeFlagsHorizontal = terminal ? Control.SizeFlags.ShrinkCenter : Control.SizeFlags.Fill;
        ((Control)(terminal ? _packSide : _bagRow)).AddChild(_bagSlots);
        _bagRow.Visible = !terminal;
    }

    private void RefreshBags()
    {
        var inv = _client.Inventory;
        foreach (var v in _inv)
        {
            if (v.Index >= Inventory.FirstContent)
            {
                v.Panel.Visible = v.Index < inv.Size;
                Dye(v, v.Panel.Visible ? inv.BagAt(v.Index)?.Use ?? BagUse.Any : BagUse.Any);
            }
            Show(v, At(v.Index));
            if (v.Index is < Inventory.FirstBag or >= Inventory.FirstContent || !inv[v.Index].IsEmpty) continue;
            v.Icon.ShowIcon(BlockMaterials.Icon(ItemIds.Basket));
            v.Icon.Modulate = BagBar.Ghost;
        }
    }

    /// <summary>Was in diesem Feld liegt; leer, wenn es das Feld gerade nicht gibt.</summary>
    private ItemStack At(int slot) => slot < _client.Inventory.Size ? _client.Inventory[slot] : ItemStack.Empty;

    /// <summary>Den Grund eines Felds nach dem färben, was hineinpasst.</summary>
    private void Dye(SlotView v, BagUse use)
    {
        var style = use switch
        {
            BagUse.Ore => UiTheme.SlotOre,
            BagUse.Ammo => UiTheme.SlotAmmo,
            BagUse.Tools => UiTheme.SlotTools,
            BagUse.Herbs => UiTheme.SlotHerbs,
            _ => SlotStyle,
        };
        if (v.Base == style) return;
        v.Base = style;
        if (!_drag.Contains(v)) v.Panel.AddThemeStyleboxOverride("panel", style);
    }

    /// <summary>Eine abgestellte Tasche: nur so viele Felder, wie sie hat, in ihrer Farbe.</summary>
    private void RefreshStandingBag(ContainerMsg c)
    {
        if (!Bags.Is(c.Kind)) return;
        for (int i = 0; i < _containerCells.Count; i++)
        {
            _containerCells[i].Visible = i < c.Slots.Length;
            Dye(_containerSlots[i], Bags.All.First(b => b.Container == c.Kind).Use);
        }
    }

    /// <summary>Was man hat, ohne die getragenen Taschen selbst: Sie steckt niemand von allein in ein Rezept.</summary>
    private IEnumerable<ItemStack> Loose() => _client.Inventory.Snapshot().Where((_, i) => !_client.Inventory.IsBagSlot(i));

    /// <summary>Für den Probelauf: wie viele Plätze der Taschen gerade zu sehen sind.</summary>
    public int BagSlotsShown => _inv.Count(v => v.Index >= Inventory.FirstContent && v.Panel.IsVisibleInTree());
}
