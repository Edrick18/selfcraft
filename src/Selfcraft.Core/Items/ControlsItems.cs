using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Gegenstände, Rezepte (1380–1419) und Kurztexte der Gruppe „Steuerungen“ (<see cref="Controls"/>).</summary>
public static class ControlsItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [];

    public static IEnumerable<ItemDef> Defs() =>
    [
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        // Mengen vorläufig; jedes Gerät der Moderne braucht genau eine Steuerplatine
        yield return R(1380, BlockIds.ControlBox, 1, "##/##", (ItemIds.IronPlate, 2), (ItemIds.Glass, 1), (ItemIds.CopperWire, 2), (ItemIds.ControlBoard, 1));
        yield return R(1381, BlockIds.Sprinkler, 1, "##/##", (ItemIds.BronzePlate, 2), (ItemIds.Coil, 1), (ItemIds.CastIronPipe, 1), (ItemIds.ControlBoard, 1));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.ControlBox => "Schaltet die Leitung hinter sich nach einer Regel, die du im Fenster zusammenstellst: Licht, Feuchte, Temperatur, Vorrat, Uhrzeit oder Bewegung",
        BlockIds.Sprinkler => $"Macht mit Wasser aus dem Rohr und {Controls.SprinklerWatts:0} W Strom alle Äcker im Umkreis von {Controls.SprinklerRadius} Blöcken feucht",
        _ => "",
    };
}
