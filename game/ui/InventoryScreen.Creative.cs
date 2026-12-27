using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Kreativinventar wie in Vintage Story: die Gegenstandsliste mit allem, was es gibt, und derselben Suche, statt Raster und Tascheninhalt;
/// Taschenplätze und Schnellleiste sind die des Überlebens. Linksklick nimmt einen vollen Stapel, Rechtsklick ein Stück, Umschalt und
/// Linksklick legt ihn gleich ins Inventar. Wer etwas anderes in der Hand hält und in ein Feld der Liste klickt, wirft es weg.
/// </summary>
public partial class InventoryScreen
{
    private bool _listCreative;

    /// <summary>Was die Liste zeigt. Im Kreativmodus alles, jeden Baustoff einzeln, ohne „Nur Herstellbares“.</summary>
    private IEnumerable<ItemDef> ListedItems()
    {
        _craftable.Visible = !_client.Creative;
        return _client.Creative ? CreativeItems.Find(_search.Text) : OnlyCraftable(ItemCatalog.Find(_search.Text));
    }

    /// <summary>Ohne offenen Behälter oder Lager zeigt das Fenster im Kreativmodus weder Herstellraster noch den Inhalt der Taschen.</summary>
    private void HideForCreative(ContainerKind kind)
    {
        if (_client.Creative && kind == ContainerKind.None && _client.Terminal is null) _craftSection.Visible = _packRow.Visible = false;
    }

    /// <summary>Probe: Sind Tascheninhalt und Herstellraster zu sehen?</summary>
    public (bool Pack, bool Craft) ShownForProbe => (_packRow.IsVisibleInTree(), _craftSection.IsVisibleInTree());

    private void ClickCreative(ItemDef? item, InputEventMouseButton mb)
    {
        _search.ReleaseFocus();
        if (item is null)
        {
            if (!_client.Cursor.IsEmpty) _client.CreativeClick(CreativeAct.Trash);
            return;
        }
        if (PickForControl(item.Id)) return; // Steuerkasten: der Gegenstand kommt in den Satz
        var act = mb.ButtonIndex == MouseButton.Right ? CreativeAct.One : mb.ShiftPressed ? CreativeAct.Stow : CreativeAct.Take;
        _client.CreativeClick(act, item.Id);
    }

    /// <summary>Für den Probelauf: die Stelle des <paramref name="i"/>-ten sichtbaren Eintrags der Liste auf dem Bildschirm.</summary>
    public Vector2? ListCellForProbe(ushort id)
    {
        foreach (var (cell, item) in _listHover)
            if (item == id) return cell.GetGlobalRect().GetCenter();
        return null;
    }
}
