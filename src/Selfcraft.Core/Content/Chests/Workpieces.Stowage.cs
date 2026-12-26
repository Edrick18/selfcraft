namespace Selfcraft.Core.Items;

public static partial class Workpieces
{
    /// <summary>
    /// Krug (Paket Chests), 8 × 7 und neun hoch: Fuß, runder Bauch, Schulter, enger Hals, breiter Ausguss und an der Seite ein Henkel.
    /// Rund 180 Würfel, also acht Klumpen Ton (Vintage Story: etwa ebenso viele).
    /// </summary>
    private static bool StowageJug(int x, int y, int l) =>
        y == 3 && (x == 7 && l is >= 3 and <= 6 || x is 5 or 6 && l == 6) || l switch
        {
            0 => Plate(x, y, 1, 1, 5, 5),
            1 => Frame(x, y, 0, 0, 7, 7) && Blunt(x, y, 0, 0, 7, 7),
            < 5 => Frame(x, y, 0, 0, 7, 7),
            5 => Frame(x, y, 1, 1, 5, 5),
            6 or 7 => Frame(x, y, 2, 2, 3, 3),
            8 => Frame(x, y, 1, 1, 5, 5, 2),
            _ => false,
        };
}
