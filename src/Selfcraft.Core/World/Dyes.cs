namespace Selfcraft.Core.World;

/// <summary>Farben zum Färben von Leinen, Putz und Bezügen. Nur hinten anfügen: die Reihenfolge legt Kennungen fest.</summary>
public enum Dye : byte
{
    White,
    Red,
    Blue,
    Yellow,
    Green,
    Orange,
    Purple,
    Brown,
    Black,
    Gray,
}

/// <summary>Bauen und Einrichten, Gruppe „Farben“: Namen und Farbtöne je <see cref="Dye"/>. Gegenstände stehen in <see cref="Items.DyeItems"/>.</summary>
public static class Dyes
{
    public const int Count = 10;

    public static readonly Dye[] All = System.Enum.GetValues<Dye>();

    /// <summary>Schlüssel für Kennungen im Text („red“).</summary>
    public static string Key(Dye d) => (int)d < Count ? d.ToString().ToLowerInvariant() : Content.Shades.Key(d);

    /// <summary>Eigenschaftswort ohne Endung: „Rot“ + „es Leinen“.</summary>
    public static string Adjective(Dye d) => d switch
    {
        Dye.White => "Weiß",
        Dye.Red => "Rot",
        Dye.Blue => "Blau",
        Dye.Yellow => "Gelb",
        Dye.Green => "Grün",
        Dye.Orange => "Orangefarben",
        Dye.Purple => "Violett",
        Dye.Brown => "Braun",
        Dye.Black => "Schwarz",
        Dye.Gray => "Grau",
        _ => Content.Shades.Adjective(d),
    };

    /// <summary>Hauptwort: „in Rot“, „in Orange“.</summary>
    public static string Noun(Dye d) => d == Dye.Orange ? "Orange" : d == Content.Shades.Pink ? "Rosa" : Adjective(d);

    // Kacheln der Gruppe: je Farbe Tuch, Saum, angerührte Farbe, Färbebad; dahinter der Ton des Schälchens
    public const int TileCloth0 = 0, TileHem0 = 10, TilePaint0 = 20, TileBath0 = 30, TileBowl = 40;

    public static int TileOf(int first, Dye d = 0) => Modern.Tile(ModernGroup.Dyes, first + (int)d);

    /// <summary>Farbton gefärbter Stoffe: Pflanzenfarben auf Leinen (Krapp, Waid, Reseda, Walnuss), gedeckt, vorläufig von Claude.</summary>
    public static (byte R, byte G, byte B) Rgb(Dye d) => d switch
    {
        Dye.White => (218, 211, 194),
        Dye.Red => (148, 72, 60),
        Dye.Blue => (72, 95, 130),
        Dye.Yellow => (190, 156, 86),
        Dye.Green => (94, 112, 68),
        Dye.Orange => (182, 114, 66),
        Dye.Purple => (114, 78, 114),
        Dye.Brown => (102, 79, 60),
        Dye.Black => (50, 47, 48),
        Dye.Gray => (128, 125, 120),
        _ => Content.Shades.Rgb(d),
    };
}
