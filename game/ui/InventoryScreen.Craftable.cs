using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Umschalter „Nur Herstellbares“ an der Gegenstandsliste: Sie zeigt dann nur, wofür Zutaten und Werkzeug für das Raster da sind. Neu gefiltert wird
/// erst, wenn sich am Vorrat die Sorten oder Mengen ändern.
/// </summary>
public partial class InventoryScreen
{
    private Button _craftable = null!;
    private long _craftableStock;

    private Button BuildCraftableToggle()
    {
        _craftable = SmallButton("Nur Herstellbares", () => { });
        _craftable.ToggleMode = true;
        _craftable.Toggled += _ => { _search.ReleaseFocus(); _page = 0; Filter(); };
        return _craftable;
    }

    private IEnumerable<ItemDef> OnlyCraftable(IEnumerable<ItemDef> listed)
    {
        if (!_craftable.ButtonPressed) return listed;
        var have = Stock();
        _craftableStock = Fingerprint(have);
        var kinds = have.Snapshot().Where(s => !s.IsEmpty).Select(s => s.Id).ToHashSet();
        var can = new HashSet<ushort>();
        foreach (var r in Recipes.All)
            if (!can.Contains(ItemCatalog.EntryOf(r.Output.Id)) && _client.MayCraft(r) && MightUse(r, kinds) && Recipes.CanMake(r, have)) can.Add(ItemCatalog.EntryOf(r.Output.Id));
        return listed.Where(d => can.Contains(ItemCatalog.EntryOf(d.Id)));
    }

    /// <summary>Vorprüfung, damit nicht jedes Rezept den ganzen Vorrat durchzählt: Zu jeder Zutat muss überhaupt etwas Passendes da sein.</summary>
    private static bool MightUse(Recipe r, HashSet<ushort> kinds) => Enumerable.Range(0, r.Inputs.Length).All(i => kinds.Any(k => r.Takes(i, k)));

    private static long Fingerprint(Inventory have)
    {
        var hash = new HashCode();
        foreach (var s in have.Snapshot())
            if (!s.IsEmpty)
            {
                hash.Add(s.Id);
                hash.Add(s.Count);
            }
        return hash.ToHashCode();
    }

    private void RefreshCraftable()
    {
        if (_craftable.ButtonPressed && Fingerprint(Stock()) != _craftableStock) Filter();
    }

    /// <summary>Für den Probelauf: den Umschalter stellen.</summary>
    public void CraftableForProbe(bool on) => _craftable.ButtonPressed = on;

    /// <summary>Für den Probelauf: wo das Suchfeld liegt und was darin steht.</summary>
    public Vector2 SearchCenterForProbe => _search.GetGlobalRect().GetCenter();

    public string SearchTextForProbe => _search.Text;

    /// <summary>Für den Probelauf: so viele Millisekunden kostet einmal Filtern.</summary>
    public double FilterTimeForProbe(int times)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < times; i++) Filter();
        return watch.Elapsed.TotalMilliseconds / times;
    }
}
