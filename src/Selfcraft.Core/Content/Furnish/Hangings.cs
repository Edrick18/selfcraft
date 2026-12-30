using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Ein Bild für die Wand über ein oder mehrere Blöcke: ein Gemälde im Holzrahmen oder ein Wandteppich an der Stange. <see cref="First"/> ist die Kennung der
/// Zelle oben links nach Norden, zugleich der Gegenstand; die Zellen folgen zeilenweise, je vier Richtungen.
/// </summary>
public sealed record HangingDef(string Key, string Name, int Wide, int High, bool Cloth, string Shows)
{
    public ushort First { get; init; }

    /// <summary>Erste Kachel unter den Motiven (je Zelle eine, zeilenweise).</summary>
    public int Tile { get; init; }

    public int Cells => Wide * High;
}

/// <summary>
/// Gemälde und Wandteppiche mit eigenen Motiven (gemalt in Meshing/HangingArt.cs). Größen wie in Vintage Story: Gemälde 1×1, 2×1 und 1×2, Teppiche von 1×1 bis
/// 4×1, 2×2, 3×2 und 1×3. Die Reihenfolge bestimmt die Kennungen: neue nur hinten.
/// </summary>
public static class Hangings
{
    public static readonly HangingDef[] Old = Number(
    [
        new("painting_lighthouse", "Gemälde „Leuchtturm“", 1, 1, false, "ein Leuchtturm im Abendlicht"),
        new("painting_owl", "Gemälde „Nachteule“", 1, 1, false, "eine Eule vor dem Vollmond"),
        new("painting_pears", "Gemälde „Birnen“", 1, 1, false, "Birnen und Trauben auf einem Tuch"),
        new("painting_harvest", "Gemälde „Kornfeld“", 1, 1, false, "Garben auf dem Feld vor einem Gewitter"),
        new("painting_harbour", "Gemälde „Fischerhafen“", 1, 1, false, "Boote vor bunten Häusern"),
        new("painting_horse", "Gemälde „Schimmel“", 1, 1, false, "ein weißes Pferd auf der Koppel"),
        new("painting_birches", "Gemälde „Birken im Herbst“", 1, 1, false, "Birken mit gelbem Laub"),
        new("painting_sunflowers", "Gemälde „Sonnenblumen“", 1, 1, false, "Sonnenblumen in einem Krug"),
        new("painting_valley", "Gemälde „Flusstal“", 2, 1, false, "ein Fluss zwischen Hügeln"),
        new("painting_caravan", "Gemälde „Karawane“", 2, 1, false, "Reisende mit Lasttieren in den Dünen"),
        new("painting_whales", "Gemälde „Wale“", 2, 1, false, "ein Wal taucht zwischen Eisbergen auf"),
        new("painting_waterfall", "Gemälde „Wasserfall“", 1, 2, false, "ein Wasserfall in der Schlucht"),
        new("painting_tower", "Gemälde „Turm im Nebel“", 1, 2, false, "ein alter Turm über den Wolken"),
        new("painting_heron", "Gemälde „Reiher“", 1, 2, false, "ein Reiher im Schilf"),
        new("tapestry_fox", "Wandteppich „Fuchs“", 1, 1, true, "ein springender Fuchs"),
        new("tapestry_wheat", "Wandteppich „Ährenkranz“", 1, 1, true, "ein Kranz aus Ähren"),
        new("tapestry_stag", "Wandteppich „Hirsch“", 2, 2, true, "ein Hirsch zwischen Eichen"),
        new("tapestry_tree", "Wandteppich „Lebensbaum“", 2, 2, true, "ein Baum voller Vögel und Früchte"),
        new("tapestry_sky", "Wandteppich „Sonne und Mond“", 2, 2, true, "Sonne, Mond und Sterne im Kreis"),
        new("tapestry_ship", "Wandteppich „Das Schiff“", 3, 2, true, "ein Schiff mit gestreiftem Segel auf den Wellen"),
        new("tapestry_vine", "Wandteppich „Rosenranke“", 1, 3, true, "eine Rose, die sich nach oben windet"),
        new("tapestry_cranes", "Wandteppich „Kranichzug“", 4, 1, true, "Kraniche auf dem Weg nach Süden"),
        new("tapestry_fishes", "Wandteppich „Fische“", 2, 1, true, "zwei Fische zwischen Wasserpflanzen"),
    ], FurnishIds.Hanging, 0);

    /// <summary>So viele Kacheln haben die Motive des Pakets Furnish zusammen.</summary>
    public static readonly int Tiles = Old.Sum(h => h.Cells);

    /// <summary>Die Wandteppiche des Pakets Homeware: eigene Kennungen und Kacheln, sonst alles wie bei den anderen.</summary>
    public static readonly HangingDef[] More = Number(
    [
        new("tapestry_hedgehog", "Wandteppich „Igel“", 1, 1, true, "ein Igel mit einem Apfel auf dem Rücken"),
        new("tapestry_beehive", "Wandteppich „Bienenkorb“", 1, 1, true, "ein Strohkorb, um den Bienen fliegen"),
        new("tapestry_butterfly", "Wandteppich „Schmetterling“", 1, 1, true, "ein Falter mit ausgebreiteten Flügeln"),
        new("tapestry_mushrooms", "Wandteppich „Fliegenpilze“", 1, 1, true, "drei Fliegenpilze im Moos"),
        new("tapestry_bear", "Wandteppich „Bär“", 2, 2, true, "ein Bär, der sich zwischen Tannen aufrichtet"),
        new("tapestry_hares", "Wandteppich „Hasen im Blumengarten“", 2, 2, true, "zwei Hasen zwischen lauter Blumen"),
        new("tapestry_hunt", "Wandteppich „Jagdzug“", 4, 2, true, "zwei Reiter und ihre Hunde hinter einem Hirsch"),
        new("tapestry_village", "Wandteppich „Bergdorf“", 3, 2, true, "ein Dorf mit Kirchturm vor verschneiten Bergen"),
        new("tapestry_vintage", "Wandteppich „Weinlese“", 1, 2, true, "ein Weinstock am Spalier, darunter der volle Korb"),
        new("tapestry_peacock", "Wandteppich „Pfau“", 2, 2, true, "ein Pfau, der sein Rad schlägt"),
        new("tapestry_lion", "Wandteppich „Löwenwappen“", 1, 2, true, "ein steigender Löwe unter einer Krone"),
        new("tapestry_mandala", "Wandteppich „Sternrose“", 2, 2, true, "ein Stern aus vielen Sternen"),
        new("tapestry_kelim", "Wandteppich „Stufenrauten“", 2, 1, true, "drei gestufte Rauten in fünf Farben"),
        new("tapestry_seasons", "Wandteppich „Vier Jahreszeiten“", 4, 1, true, "derselbe Baum im Frühling, Sommer, Herbst und Winter"),
        new("tapestry_swans", "Wandteppich „Schwäne“", 2, 1, true, "zwei Schwäne auf dem Teich"),
        new("tapestry_braid", "Wandteppich „Flechtband“", 1, 3, true, "drei Bänder, die sich zu einem Zopf flechten"),
    ], HomeIds.Hanging, Tiles);

    /// <summary>So viele Kacheln haben die Motive des Pakets Homeware zusammen.</summary>
    public static readonly int MoreTiles = More.Sum(h => h.Cells);

    /// <summary>Alle Bilder, nach Kennung und nach Kachel geordnet.</summary>
    public static readonly HangingDef[] All = [.. Old, .. More];

    /// <summary>Hinter der letzten belegten Kennung beider Bereiche.</summary>
    private static readonly ushort OldEnd = EndOf(Old), MoreEnd = EndOf(More);

    private static ushort EndOf(HangingDef[] all) => (ushort)(all[^1].First + all[^1].Cells * 4);

    /// <summary>Die Kachel einer Zelle im Atlas.</summary>
    public static int TileOf(HangingDef h, int cell) => h.Tile < Tiles ? FurnishPack.Tile(h.Tile + cell) : HomePack.Tile(h.Tile - Tiles + cell);

    private static HangingDef[] Number(HangingDef[] all, ushort first, int tiles)
    {
        ushort at = first;
        int tile = tiles;
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = all[i] with { First = at, Tile = tile };
            at += (ushort)(all[i].Cells * 4);
            tile += all[i].Cells;
        }
        return all;
    }

    public static bool Is(ushort id) => id >= FurnishIds.Hanging && id < OldEnd || id >= HomeIds.Hanging && id < MoreEnd;

    public static HangingDef Of(ushort id)
    {
        int i = All.Length - 1;
        while (All[i].First > id) i--;
        return All[i];
    }

    public static int FacingOf(ushort id) => (id - FurnishIds.Hanging) & 3;

    public static ushort ItemOf(ushort id) => Of(id).First;

    /// <summary>Spalte (von links) und Zeile (von oben) der Zelle, vom Betrachter aus.</summary>
    public static (int Col, int Row) CellOf(ushort id)
    {
        var def = Of(id);
        int cell = (id - def.First) / 4;
        return (cell % def.Wide, cell / def.Wide);
    }

    public static ushort Make(HangingDef def, int col, int row, int facing) => (ushort)(def.First + (row * def.Wide + col) * 4 + (facing & 3));

    /// <summary>Alle Blöcke des Bildes, zu dem die Zelle <paramref name="id"/> an <paramref name="pos"/> gehört, mit ihren Kennungen.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> Group(BlockPos pos, ushort id)
    {
        var def = Of(id);
        int facing = FacingOf(id);
        var (col, row) = CellOf(id);
        var (rx, rz) = Facings.Dir(facing + 1);
        for (int r = 0; r < def.High; r++)
        for (int c = 0; c < def.Wide; c++)
            yield return (pos.Offset(rx * (c - col), row - r, rz * (c - col)), Make(def, c, r, facing));
    }
}
