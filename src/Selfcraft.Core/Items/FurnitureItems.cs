using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Bauen und Einrichten, Gruppe „Möbel“ (<see cref="Furniture"/>): Gegenstände (3160–3199), Rezepte und Kurztexte. Rezeptnummern 2400–2449.</summary>
public static class FurnitureItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [];

    public static IEnumerable<ItemDef> Defs() => [];

    /// <summary>Jede Epoche bringt ein Sitzmöbel, dazu Tische. Mengen vorläufig (von Claude): meist zwei auf einmal, damit eine Stube nicht zu teuer wird.</summary>
    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort log = Items.Recipes.AnyLog, boards = Items.Recipes.AnyBoard, stick = ItemIds.Stick, stone = ItemIds.StoneChunk;
        // Steinzeit
        yield return new(2400, new ItemStack(Furniture.Stump, 4), [log, log], ToolKind.Axe) { Shape = "#T/#_" }; // ein Stamm mit dem Beil daneben gibt Holzschindeln
        yield return R(2401, Furniture.StoneTable, 1, "###/#_#", (stone, 2), (stone, 2), (stone, 2), (log, 1), (log, 1));
        // Kupfer: mit der Säge gibt es Bretter
        yield return R(2402, Furniture.Tripod, 2, "#/#", (boards, 2), (stick, 6));
        yield return R(2403, Furniture.WoodTable, 2, "###/#_#", (boards, 5), (boards, 4), (boards, 5), (stick, 2), (stick, 2));
        // Bronze
        yield return R(2404, Furniture.Bench, 3, "###", (boards, 6), (stick, 3), (Nails.Of(Metal.Bronze), 1));
        yield return R(2405, Furniture.SideTable, 2, "#/#/#", (boards, 4), (stick, 4), (Nails.Of(Metal.Bronze), 1));
        // Eisen
        yield return R(2406, Furniture.Chair, 2, "#_/##/#_", (stick, 4), (boards, 8), (ItemIds.Linen, 2), (stick, 4)); // verzapft, ohne Metall
        yield return R(2407, Furniture.Desk, 1, "###/#_#", (boards, 4), (ItemIds.Leather, 1), (boards, 4), (boards, 2), (Nails.Of(Metal.Iron), 1));
        // Stahl und Dampf
        yield return R(2408, Furniture.Armchair, 1, "#_#/###", (ItemIds.Leather, 2), (ItemIds.Leather, 2), (boards, 4), (ItemIds.Linen, 2), (ItemIds.SteelPlate, 1));
        // Strom: Stahlrohr
        yield return R(2409, Furniture.TubeChair, 2, "#_/##/##", (ItemIds.SteelPlate, 1), (ItemIds.SteelPlate, 1), (ItemIds.ReedStalk, 6), (ItemIds.CopperWire, 1), (boards, 2));
        yield return R(2410, Furniture.SteelTable, 2, "###/#_#", (ItemIds.SteelPlate, 1), (ItemIds.SteelPlate, 1), (ItemIds.SteelPlate, 1), (stick, 1), (stick, 1));
        yield return R(2411, Furniture.OfficeChair, 1, "#/#/#", (ItemIds.Linen, 2), (ItemIds.SteelPlate, 2), (Items.Recipes.AnyGear, 2));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        Furniture.Stump => "Ein Stück Stamm zum Sitzen: Rechtsklick setzt dich hin. Mit Rohfell in der Hand legst du ein Fell darüber",
        Furniture.Tripod => "Leichter Hocker auf drei Beinen, er wackelt auf keinem Boden. Rechtsklick setzt dich hin",
        Furniture.Bench => "Bänke hintereinander wachsen zu einer langen Bank zusammen. Neben einem Tisch stellt sie sich längs davor",
        Furniture.Chair => "Stuhl mit Lehne und Kissen. Er schaut zu dir oder zum Tisch daneben. Gefärbtes Leinen auf dem Kissen wechselt die Farbe",
        Furniture.Armchair => "Tiefer Sessel mit gehefteter Lehne und Armlehnen. Darin erholt man sich am schnellsten",
        Furniture.TubeChair => "Stuhl aus gebogenem Stahlrohr, Sitz und Lehne aus Geflecht. Er federt und braucht keine Hinterbeine",
        Furniture.OfficeChair => "Stuhl auf Rollen mit Gasfeder und Netzlehne. Er schaut zu dir oder zum Tisch daneben",
        Furniture.StoneTable => "Eine Steinplatte auf zwei Klötzen. Darauf steht alles, was festen Grund braucht",
        Furniture.WoodTable => "Tische nebeneinander wachsen zu einer langen Tafel zusammen, Beine stehen nur an den Ecken",
        Furniture.SideTable => "Kleiner Tisch auf einer gedrechselten Säule, für eine Lampe neben dem Stuhl",
        Furniture.SteelTable => "Gebürsteter Stahl auf Vierkantrohr. Tische nebeneinander wachsen zusammen, Beine stehen nur an den Ecken",
        Furniture.Desk => $"Schreibtisch mit vier Schubladen: Rechtsklick öffnet sie, darin sind {Furniture.DeskSlots} Fächer. Auf der Platte steht alles, was festen Grund braucht",
        _ => "",
    };
}
