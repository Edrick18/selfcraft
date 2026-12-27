namespace Selfcraft.Core.Items;

public static partial class Workpieces
{
    /// <summary>
    /// Die Gießkanne (eigene Form): ein bauchiger Körper mit eingezogenem Hals, vorn die schräge Tülle mit der Brause, hinten der Henkel, der oben
    /// über die Schulter greift.
    /// </summary>
    private static bool WateringCan(int x, int y, int l)
    {
        bool body = l switch
        {
            0 => Blunt(x, y, 1, 4, 7, 7),
            1 => Frame(x, y, 0, 3, 9, 9) && Blunt(x, y, 0, 3, 9, 9),
            >= 2 and <= 4 => Frame(x, y, 0, 3, 9, 9),
            5 => Frame(x, y, 1, 4, 7, 7),
            6 => Frame(x, y, 2, 5, 5, 5),
            _ => false,
        };
        bool spout = x == 4 && (y == 12 && l is >= 1 and <= 3 || y == 13 && l is 3 or 4) || y is 13 or 14 && x is >= 3 and <= 5 && l == 5;
        bool handle = x == 4 && (y == 0 && l is >= 2 and <= 7 || y is 1 or 2 && l == 2 || y is >= 1 and <= 5 && l == 7);
        return body || spout || handle;
    }
}
