using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Bauen und Einrichten, Gruppe „Ablagen“ (<see cref="Shelves"/>): Gegenstände (3200–3239), Rezepte und Kurztexte. Rezeptnummern 2450–2499.
/// Alle Preise vorläufig (Entwurf von Claude).
/// </summary>
public static class ShelfItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [];

    public static IEnumerable<ItemDef> Defs() => [];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, ToolKind tool, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        const ushort boards = Items.Recipes.AnyBoard, stick = ItemIds.Stick, cord = ItemIds.Cordage, glass = ItemIds.Glass;
        yield return R(2450, Shelves.Branch, 2, "###", ToolKind.None, (stick, 4), (cord, 2), (stick, 3)); // geht ohne Säge
        yield return R(2451, Shelves.Board, 2, "T#/##", ToolKind.Chisel, (boards, 4), (boards, 4), (stick, 2)); // die Zapfen stemmt der Meißel
        yield return R(2452, Shelves.ToolWall, 1, "#_#/###", ToolKind.None, (stick, 3), (stick, 3), (boards, 1), (boards, 1), (boards, 1));
        yield return R(2453, Shelves.Cupboard, 1, "#T#/###", ToolKind.Chisel, (boards, 3), (boards, 3), (boards, 3), (Nails.Of(Metal.Iron), 1), (boards, 3)); // Bänder aus Eisen
        yield return R(2454, Shelves.Showcase, 1, "###/##_/#T#", ToolKind.Chisel, (glass, 1), (glass, 1), (glass, 1), (Nails.Of(Metal.Bronze), 1), (ItemIds.Linen, 1), (boards, 1), (boards, 1));
        yield return R(2455, Shelves.Sign, 2, "##/_#", ToolKind.None, (boards, 2), (boards, 2), (stick, 2));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        Shelves.Branch => $"Zwei Böden mit {Shelves.ShelfPlaces} Plätzen, aus Ästen und Schnur gebunden. Was darauf steht, sieht man im Raum. Hängt an der Wand oder steht am Boden",
        Shelves.Board => $"Zwei Böden mit {Shelves.ShelfPlaces} Plätzen zwischen gestemmten Wangen. Gleiche Regale nebeneinander und übereinander werden zu einem großen",
        Shelves.ToolWall => $"Ein Brett mit Holzhaken für {Shelves.ToolPlaces} Werkzeuge, Waffen oder Schilde. Mit einem Werkzeug in der Hand tauschst du",
        Shelves.Cupboard => $"Zwei Türen und {Shelves.CupboardSlots} Fächer. Die Türen stehen offen, solange jemand hineinschaut. Zwei übereinander werden ein hoher Schrank",
        Shelves.Showcase => $"Zeigt bis zu {Shelves.ShowPlaces} Stücke unter Glas auf rotem Stoff. Ein einzelnes steht groß in der Mitte",
        Shelves.Sign => $"Ein Brett für bis zu {Signs.Lines} kurze Zeilen, an der Wand oder auf einem Pfosten. Den Text brennst du beim Aufstellen ein, Rechtsklick ändert ihn",
        _ => "",
    };
}
