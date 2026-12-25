using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    public const ushort StorageCell = CellsItemsFrom, HandTerminal = CellsItemsFrom + 1;
}

/// <summary>Gegenstände, Rezepte (1460–1499) und Kurztexte der Gruppe „Denkendes Lager“ (<see cref="Cells"/>).</summary>
public static class CellsItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.StorageCell, ItemIds.HandTerminal];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.StorageCell, "storage_cell", "Speicherzelle", Modern.IconTile(ItemIds.StorageCell), Stack: 1),
        // Eine Sekunde offenes Fenster kostet einen Punkt Ladung; der letzte bleibt stehen wie bei den Elektrowerkzeugen
        new(ItemIds.HandTerminal, "hand_terminal", "Handterminal", Modern.IconTile(ItemIds.HandTerminal), Stack: 1, Charge: Cells.TerminalSeconds + 1),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort st = ItemIds.SteelPlate, fe = ItemIds.IronPlate, wire = ItemIds.CopperWire, board = ItemIds.ControlBoard;
        // Die Zelle bleibt bezahlbar: Von ihr braucht man viele
        yield return R(1460, ItemIds.StorageCell, 1, "#/#/#", (fe, 1), (ItemIds.Chip, 2), (ItemIds.CircuitBoard, 1));
        yield return R(1461, Cells.Drive, 1, "##/##", (st, 4), (board, 1), (wire, 4), (ItemIds.Glass, 1));
        yield return R(1462, Cells.Crafter, 1, "##/##", (st, 4), (board, 1), (BlockIds.ElectricMotor, 1), (Items.Recipes.AnyGear, 2));
        yield return R(1463, ItemIds.HandTerminal, 1, "##/##", (ItemIds.Glass, 1), (board, 1), (ItemIds.Coil, 1), (Metals.Ingot(Metal.Tin), 2));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.StorageCell => $"Fasst {Cells.CellPieces} Stück in bis zu {Cells.CellKinds} Sorten und arbeitet im Laufwerk. Herausgenommen behält sie ihren Inhalt, "
            + "auch in einem anderen Laufwerk",
        ItemIds.HandTerminal => $"Öffnet das Lager per Funk, bis {Electrics.RadioRange} Blöcke um ein Funkbrett mit Strom: Rechtsklick in die Luft. "
            + $"Eine Ladung reicht für {Cells.TerminalSeconds / 60} Minuten offenes Fenster, die Ladestation füllt sie wieder auf",
        Cells.Drive => $"Teil des Lagers an der Lagerleitung: Seine {Cells.DriveSlots} Speicherzellen gehören zum Vorrat, solange Strom ankommt. "
            + $"Braucht {Cells.DriveWatts:0} W und {Cells.WattsPerCell:0} W je Zelle",
        Cells.Crafter => "Stellt an der Lagerleitung von allein her, was im Lagerfenster unter „Herstellbar“ bestellt ist: Zutaten und Werkzeug holt er aus dem Lager, "
            + $"das Fertige legt er hinein. Braucht beim Arbeiten {Cells.CrafterWatts:0} W",
        _ => "",
    };
}
