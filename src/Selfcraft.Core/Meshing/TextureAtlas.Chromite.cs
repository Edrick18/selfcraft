using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Chromerz: schwarze, matt metallische Körner in dichten, dünnen Bändern, dazwischen blassgrün verwittertes Gestein und einzelne Körner. Die Bänder laufen
/// wie die Lagen im Kohlenflöz (TextureAtlas.Seams.cs) von Block zu Block durch: Alle Abwandlungen haben denselben Rand. Magnetit streut seine blanken Körner
/// ohne Ordnung, Kohle füllt fast die ganze Fläche; daran unterscheidet man die drei. Der helle Saum hebt die Bänder auch aus dunklem Basalt heraus.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Die Bänder von oben nach unten: Mitte und halbe Dicke in Bildpunkten, ungleich verteilt wie in einer Lagenfolge.</summary>
    private static readonly (double Mid, double Half)[] ChromiteBands = [(3.6, 1.5), (8.6, 0.8), (15.2, 2.1), (20.4, 0.9), (27.0, 1.6)];

    /// <summary>Kachel <paramref name="k"/> des Chromerzes: je <see cref="Minerals.ChromiteSides"/> für die Seiten und für oben und unten, zuletzt die Bruchfläche.</summary>
    private static Texel ChromiteTile(int k, int px, int py)
    {
        const int n = Minerals.ChromiteSides;
        if (k >= 2 * n) return ChromiteTexel(0, px, py, 0);
        var (r, g, b, a) = OreCover(LookChromite, OreGrade.Medium, px, py, k % n, k >= n);
        return (Clamp(r), Clamp(g), Clamp(b), Clamp(a * 255));
    }

    /// <summary>Wie tief eine Stelle im Band liegt (Bildpunkte, unter 0: Gestein). Von oben (<paramref name="flat"/>) sieht man auf ein Band: Flecken dicht liegender Körner.</summary>
    private static double ChromiteDepth(int variant, bool flat, double x, double y)
    {
        int seed = OreSeed(LookChromite) + 600;
        var (d1, d2, face, _, _) = SeamCells(seed + 1, variant, x, y, 2, 2);
        double grain = System.Math.Min(d2 - d1, 0.8) * 0.5 + (face - 0.5) * 0.9; // der Rand besteht aus einzelnen Körnern
        if (flat) return (SeamValue(seed + 12, variant, x, y, 8, 8) * 0.35 + SeamValue(seed + 13, variant, x, y, 4, 4) * 0.8 + 0.08) * 3.4 + grain;

        double Along(int salt, int w) => SeamValue(seed + salt, variant, x, 0.5 * TileSize, w, TileSize / 2);
        double sway = Along(5, 16) * 1.5 + Along(6, 8) * 0.5, depth = -9; // alle Bänder wiegen sich miteinander
        for (int i = 0; i < ChromiteBands.Length; i++)
        {
            var (mid, half) = ChromiteBands[i];
            double off = y - mid - sway - Along(20 + i, 8) * 0.5;
            off = System.Math.Abs(off - TileSize * System.Math.Round(off / TileSize));
            depth = System.Math.Max(depth, half + Along(30 + i, 8) * 0.7 + Along(40 + i, 4) * 0.3 - off);
        }
        // einzelne Körner zwischen den Bändern
        var (lone, _, pick, _, _) = SeamCells(seed + 4, variant, x, y, 4, 4);
        return System.Math.Max(depth + grain, pick > 0.72 ? 1.15 - lone : -9);
    }

    /// <summary>Die Körner: schwarz mit einem Stich ins Braune, matt; nur einzelne Flächen schimmern stumpf wie altes Eisen.</summary>
    private static Texel ChromiteTexel(int variant, int px, int py, double light)
    {
        int seed = OreSeed(LookChromite) + 600;
        var (d1, d2, face, dx, dy) = SeamCells(seed + 1, variant, px + 0.5, py + 0.5, 2, 2);
        double grit = Hashing.Unit(seed, px, py, 8) - 0.5, tilt = dx + dy;
        light = light * 0.5 + grit * 8 + (face - 0.5) * 12;
        if (d2 - d1 < 0.25) return Rgb(24 + light * 0.4, 23 + light * 0.4, 24 + light * 0.4);
        if (face > 0.7 && tilt > 0) return Rgb(98 + light, 97 + light, 101 + light);
        return face < 0.18 ? Rgb(56 + light, 45 + light, 40 + light) : Rgb(43 + light, 41 + light, 42 + light);
    }
}
