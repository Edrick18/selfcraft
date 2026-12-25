namespace Selfcraft.Core.World;

/// <summary>
/// Oberflächen der Boote, gezählt ab der ersten Kachel ihrer Gruppe (<see cref="ModernGroup.Boats"/>, höchstens 40; dahinter liegen Symbole).
/// Holz ist waagerecht gemasert; Bretter und Balken legen die Kachel mit <see cref="Meshing.ModelBox.Grain"/> der Länge nach.
/// </summary>
public static class BoatTiles
{
    // Floß und Ruderboot
    public const int Bark = 0, LogEnd = 1, Cord = 2, Mat = 3, Clinker = 4, Floor = 5, Frame = 6, Pitch = 7, Ash = 8, Blade = 9, Leather = 10, Green = 11;
    // Lastkahn
    public const int Tarred = 12, Deck = 13, Crate = 14, Barrel = 15;
    // Segelboot und Fischkutter
    public const int Cream = 16, Bottom = 17, Canvas = 18, Tanned = 19, Blue = 20, Cabin = 21, Net = 22, Cork = 23;
    // Dampfboot
    public const int Riveted = 24, RivetedRed = 25, Teak = 26, Brass = 27, Funnel = 28, Lagging = 29, Ember = 30;
    // Elektroboot und Tragflügelboot
    public const int White = 31, Turquoise = 32, Cushion = 33, Carbon = 34, Orange = 35, Display = 36, LampOff = 37, LampOn = 38, Rubber = 39;

    public const int Count = 40;

    /// <summary>Bretter in <see cref="Clinker"/>, <see cref="Tarred"/>, <see cref="Cream"/> und <see cref="Blue"/> sind so viele Pixel hoch gemalt, die Nieten unten.</summary>
    public const int BoardPixels = 4;

    public static int Of(int k) => Modern.Tile(ModernGroup.Boats, k);

    /// <summary>Kacheln, die selbst leuchten: Glut im Kessel, Anzeige am Steuerstand, Scheinwerfer.</summary>
    public static bool Glows(int tile) => tile == Of(Ember) || tile == Of(Display) || tile == Of(LampOn);
}
