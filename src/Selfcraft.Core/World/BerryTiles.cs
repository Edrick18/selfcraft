namespace Selfcraft.Core.World;

/// <summary>Was auf einer Zweigkachel zu sehen ist: kahle Zweige, dazu Laub, dazu Blüten, unreife oder reife Früchte.</summary>
public enum BushCoat : byte { Bare, Leaves, Blossom, Unripe, Ripe }

/// <summary>
/// Kacheln der Beerensträucher ab <see cref="BlockRegistry.TileBushes0"/>, gemalt in <c>TextureAtlas.Berries.cs</c>. Jede Art hat je nach Größe zwei bis vier Zeichnungen
/// (<see cref="Drawings"/>), jede davon einmal je <see cref="BushCoat"/> mit denselben Zweigen und Blättern. Dazu je Art eine Kachel für Steckling und Jungstrauch und eine
/// gemeinsame mit den Farben der Gegenstände.
/// </summary>
public static class BerryTiles
{
    public const int Kinds = 10, Coats = 5;

    /// <summary>Zeichnungen einer Art. Mittlere: zwei aufrechte Büsche und eine Kachel mit zwei niedrigen Zweigen. Große: dazu eine überhängende Ranke. Niedrige: zwei Kacheln mit je zwei niedrigen Zweigen.</summary>
    public static int Drawings(BushSize size) => size switch { BushSize.Low => 2, BushSize.Medium => 3, _ => 4 };

    private static readonly int[] First = FirstSheets();

    /// <summary>Kacheln mit Zweigen aller Arten zusammen; dahinter je Art eine kleine und zuletzt die Farbkachel.</summary>
    public static readonly int Sheets = First[Kinds], Skins = Sheets + Kinds, Count = Skins + 1;

    private static int[] FirstSheets()
    {
        var first = new int[Kinds + 1];
        for (int k = 0; k < Kinds; k++) first[k + 1] = first[k] + Drawings(BerryBushes.Kinds[k].Size) * Coats;
        return first;
    }

    public static int Sheet(BerryKind kind, int drawing, BushCoat coat) => BlockRegistry.TileBushes0 + First[kind.Index] + drawing * Coats + (int)coat;

    /// <summary>Art, Zeichnung und Kleid der Kachel mit dieser Nummer in der Gruppe (unter <see cref="Sheets"/>).</summary>
    public static (int Kind, int Drawing, BushCoat Coat) Read(int sheet)
    {
        int kind = 0;
        while (First[kind + 1] <= sheet) kind++;
        return (kind, (sheet - First[kind]) / Coats, (BushCoat)((sheet - First[kind]) % Coats));
    }

    /// <summary>Kleine Kachel: oben der Jungstrauch (<see cref="YoungRows"/> Reihen), darunter zwei Stecklinge nebeneinander.</summary>
    public static int Small(BerryKind kind) => BlockRegistry.TileBushes0 + Sheets + kind.Index;

    public const int YoungRows = 19;

    /// <summary>Kachel, die für die ganze Art steht: ein Zweig mit Laub.</summary>
    public static int Leaf(BerryKind kind) => Sheet(kind, 0, BushCoat.Leaves);

    public static int Shared(int tile) => BlockRegistry.TileBushes0 + tile;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileBushes0 && tile < BlockRegistry.TileBushes0 + Count;

    /// <summary>
    /// Die Farbkachel hat vier mal vier Felder zu je acht Bildpunkten: die zehn Früchte in der Reihenfolge der Arten, dann Blatt, Kelchblatt, Zweig, Schnittfläche und Kaktusfeige.
    /// </summary>
    public const int SkinLeaf = 10, SkinDark = 11, SkinTwig = 12, SkinCut = 13, SkinFig = 14;
}
