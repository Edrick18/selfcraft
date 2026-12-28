using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Paket Erze: die Flächen zum Bienenkorbofen. Die Mauern stehen in denselben Lagen wie die Feuerziegelmauer, die Ofentür hat eigene, verrußte
/// Ziegel unter ihrem Eisen.
/// </summary>
public static partial class TextureAtlas
{
    // Wie die Feuerziegelmauer (eigene Felder, damit die Reihenfolge der Anfangswerte über die Teildateien hinweg keine Rolle spielt)
    private static readonly int[] KilnRows = [0, 5, 11, 16, 21, 27];
    private static readonly int[][] KilnJoints = [[3, 14, 24], [8, 19, 30]];

    /// <summary>Lagen je Farbton (Reihenfolge wie <see cref="Content.OreIds.ColoredBricks"/>): Stein, zweiter Ton, Fuge.</summary>
    private static readonly Coursing[] KilnWalls =
    [
        new(KilnRows, KilnJoints, (214, 196, 154), (190, 170, 130), (164, 152, 132), Spread: 0.6),
        new(KilnRows, KilnJoints, (140, 137, 130), (114, 112, 108), (158, 150, 138), Spread: 0.7),
        new(KilnRows, KilnJoints, (74, 67, 66), (54, 49, 51), (122, 112, 100), Spread: 0.8),
        new(KilnRows, KilnJoints, (112, 64, 66), (80, 48, 56), (136, 124, 110), Spread: 0.7),
        new(KilnRows, KilnJoints, (188, 146, 106), (162, 122, 90), (152, 138, 118), Spread: 0.6),
        new(KilnRows, KilnJoints, (196, 116, 64), (166, 94, 54), (154, 136, 116), Spread: 0.6),
        new(KilnRows, KilnJoints, (130, 84, 58), (104, 68, 50), (138, 122, 104), Spread: 0.7),
    ];

    private static readonly Coursing KilnDoorCourses = new(KilnRows, KilnJoints, (180, 142, 104), (140, 108, 82), (96, 82, 70), Spread: 0.75, Wear: 0.6);

    /// <summary>Die Mauer aus Ziegeln eines Farbtons; Klinker hat bläuliche Sinterflecken.</summary>
    internal static (byte R, byte G, byte B, byte A) KilnBrickWall(int color, int x, int y)
    {
        var c = Course(9700 + color, x, y, KilnWalls[color]);
        if (color == 3 && Value(9710, x + 0.5, y + 0.5, 4) > 0.62 && c.R > c.G + 8) return Rgb(c.R * 0.86, c.G * 0.96, c.B * 1.2);
        return c;
    }

    /// <summary>
    /// Gebrannter Lehm eines einzelnen Ziegels: fleckig vom Feuer, mit Brennschatten an einer Seite, wenigen dunklen Poren und hellen Sandkörnern;
    /// <paramref name="glaze"/>: Klinker mit Sinterhaut.
    /// </summary>
    internal static (byte R, byte G, byte B, byte A) KilnBrickFace((int R, int G, int B) body, int seed, int px, int py, bool glaze)
    {
        double x = px + 0.5, y = py + 0.5;
        double light = Fbm(seed, x, y, 16) * 20 + Fbm(seed + 4, x, y, 8) * 10 + (Hashing.Unit(seed, px, py, 1) - 0.5) * 13;
        double fire = Value(seed + 9, x, y, 16) - 0.25 - (y - 16) / 60;
        if (fire > 0) light -= System.Math.Min(fire * 34, 20);
        double u = Hashing.Unit(seed, px, py, 2);
        if (u < 0.022) light -= 26;
        else if (u > 0.985) light += 22;
        double k = 1 + light / 130;
        var c = Rgb(body.R * k, body.G * k, body.B * k);
        return glaze && Value(seed + 11, x, y, 4) > 0.42 ? Rgb(c.R * 0.84, c.G * 0.98, c.B * 1.28) : c;
    }

    /// <summary>Die Ziegelfüllung der Ofentür: oben vom Rauch geschwärzt, unten von Asche und Glut.</summary>
    internal static (byte R, byte G, byte B, byte A) KilnDoorBricks(bool upper, int x, int y)
    {
        var c = Course(9720 + (upper ? 1 : 0), x, y, KilnDoorCourses);
        double cloud = Fbm(9730 + (upper ? 1 : 0), x + 0.5, y + 0.5, 8) * 0.35;
        double soot = upper
            ? System.Math.Max(0, 1 - (y + System.Math.Abs(x - 16) * 0.7) / 22) * 0.75 + cloud * 0.6
            : System.Math.Max(0, (y - 20) / 12.0) * 0.55 + cloud * 0.4;
        return Sooty(c, System.Math.Max(0, soot));
    }
}
