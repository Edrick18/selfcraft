using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kohle im Flöz: fast nur Kohle, das Gestein bleibt in dünnen, liegenden Zwischenlagen. Der Flächenbau dreht und spiegelt sie nicht, er wechselt nur zwischen
/// Abwandlungen (<see cref="Minerals.SeamCover"/>). Alle Abwandlungen haben denselben Rand, darum läuft jede in jede andere weiter, auch um die Ecke und nach
/// oben: Ein Flöz wirkt wie eine Lage, nicht wie Blöcke. Jede Kohle hat ihren Glanz: Steinkohle blinkt in kurzen Strichen, Anthrazit spiegelt, Braunkohle
/// bleibt matt und faserig.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Liegt das Erz in Lagen (die Kohlen und das Chromerz, TextureAtlas.Chromite.cs)?</summary>
    private static bool IsSeam(int kind) => kind is LookCoal or LookLignite or LookAnthracite or LookChromite;

    /// <summary>Zufallszahl an einem Gitterpunkt: am Rand der Kachel in allen Abwandlungen dieselbe, innen je Abwandlung eine andere.</summary>
    private static double SeamUnit(int seed, int variant, int ix, int iy, int nx, int ny, int edge, int salt)
    {
        int wx = Wrap(ix, nx), wy = Wrap(iy, ny);
        bool rim = wx == 0 || wy == 0 || edge > 0 && (wx == nx - 1 || wy == ny - 1);
        return Hashing.Unit(seed + (rim ? 0 : variant * 7919), wx, wy, salt);
    }

    /// <summary>Wertrauschen −1..1 wie <see cref="Value"/>, die Zellen aber <paramref name="w"/> breit und <paramref name="h"/> hoch (Teiler von 32) und mit gemeinsamem Rand.</summary>
    private static double SeamValue(int seed, int variant, double x, double y, int w, int h)
    {
        double fx = x / w, fy = y / h;
        int ix = (int)System.Math.Floor(fx), iy = (int)System.Math.Floor(fy), nx = TileSize / w, ny = TileSize / h;
        double tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double At(int dx, int dy) => SeamUnit(seed, variant, ix + dx, iy + dy, nx, ny, 0, w * 64 + h) * 2 - 1;
        double a = At(0, 0), b = At(1, 0), c = At(0, 1), d = At(1, 1);
        return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
    }

    /// <summary>
    /// Zellen wie <see cref="Cells"/>, <paramref name="w"/> breit und <paramref name="h"/> hoch, mit gemeinsamem Rand. Abstände in Bildpunkten der Höhe;
    /// <c>Face</c> ist eine Zufallszahl je Zelle.
    /// </summary>
    private static (double D1, double D2, double Face, double Dx, double Dy) SeamCells(int seed, int variant, double x, double y, int w, int h)
    {
        int nx = TileSize / w, ny = TileSize / h, ix = (int)System.Math.Floor(x / w), iy = (int)System.Math.Floor(y / h);
        double d1 = 1e9, d2 = 1e9, bx = 0, by = 0, face = 0;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int cx = ix + dx, cy = iy + dy;
            double px = (cx + 0.15 + SeamUnit(seed, variant, cx, cy, nx, ny, 1, 11) * 0.7) * w - x;
            double py = (cy + 0.15 + SeamUnit(seed, variant, cx, cy, nx, ny, 1, 12) * 0.7) * h - y;
            double sx = px * h / w, d = System.Math.Sqrt(sx * sx + py * py);
            if (d < d1) { d2 = d1; d1 = d; (bx, by) = (px, py); face = SeamUnit(seed, variant, cx, cy, nx, ny, 1, 13); }
            else if (d < d2) d2 = d;
        }
        return (d1, d2, face, bx, by);
    }

    /// <summary>
    /// Wie tief eine Stelle in der Kohle liegt (Bildpunkte, unter 0: Zwischenlage aus Gestein). Eine Zwischenlage läuft durch das ganze Flöz, mal dünner, mal
    /// dicker; die zweite keilt vor dem Blockrand aus und liegt in jeder Abwandlung anders. Von oben (<paramref name="flat"/>) liegt nur Kohle: Ein Rest Gestein
    /// käme dort in jedem Block an derselben Stelle wieder.
    /// </summary>
    private static double SeamDepth(int kind, int variant, bool flat, double x, double y)
    {
        if (kind == LookChromite) return ChromiteDepth(variant, flat, x, y);
        if (flat) return 3;
        int seed = OreSeed(kind) + 600;
        double ragged = SeamValue(seed + 1, variant, x, y, 4, 4) * 0.35 + SeamValue(seed + 2, variant, x, y, 2, 2) * 0.25;

        double Along(int salt, int w) => SeamValue(seed + salt, variant, x, 0.5 * TileSize, w, TileSize / 2);
        double through = 9.5 + Along(5, 8) * 1.1 + Along(6, 16) * 1.6, thick = 0.75 + Along(7, 8) * 0.9 + Along(10, 4) * 0.4;
        double depth = Gap(y - through) - thick;
        double t = x / TileSize, bow = System.Math.Sin(t * System.Math.PI); // 0 am Rand, 1 in der Mitte
        double lens = 24 + (variant - 1) * 3.4 + Along(8, 8) * 1.2, swell = bow * (2 + Along(9, 8) * 1.1) - 0.8;
        return System.Math.Min(depth, Gap(y - lens) - swell) + ragged;

        static double Gap(double d) => System.Math.Abs(d - TileSize * System.Math.Round(d / TileSize)); // Abstand über den oberen und unteren Rand hinweg
    }

    /// <summary>Die Kohle selbst, <paramref name="depth"/> Bildpunkte von der nächsten Zwischenlage entfernt.</summary>
    private static Texel SeamTexel(int kind, int variant, bool flat, double depth, int px, int py, double light)
    {
        if (kind == LookChromite) return ChromiteTexel(variant, px, py, light);
        int seed = OreSeed(kind) + 700;
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 8) - 0.5;
        double bed = y + SeamValue(seed + 1, variant, x, y, 8, 8) * 1.3; // die Lagen sind leicht gewellt
        light = light * 0.5 - (depth < 0.6 ? 7 : 0);
        switch (kind)
        {
            case LookLignite:
            {
                // Holz, das schon halb Kohle ist: lange Fasern, Trockenrisse längs, kein Glanz
                double fibre = SeamValue(seed + 2, variant, x, bed, 16, 2) * 0.6 + SeamValue(seed + 3, variant, x, bed, 8, 2) * 0.4;
                double split = SeamValue(seed + 4, variant, x, bed, 16, 4) + SeamValue(seed + 5, variant, x, bed, 8, 4) * 0.3;
                light += grit * 10 + fibre * 13 + SeamValue(seed + 6, variant, x, bed, 16, 8) * 7;
                if (!flat && System.Math.Abs(split) < 0.07) return Rgb(38 + light * 0.4, 28 + light * 0.4, 22 + light * 0.4);
                return fibre > 0.42 ? Rgb(100 + light, 76 + light, 55 + light) : Rgb(74 + light, 55 + light, 42 + light);
            }
            case LookAnthracite:
            {
                // glasig und tiefschwarz: gestreckte Bruchflächen, die in schmalen, kühlen Bögen spiegeln
                var (d1, d2, face, _, dy) = SeamCells(seed + 22, variant, x, bed, flat ? 4 : 8, 4);
                light = light * 0.6 + grit * 4 + (face - 0.5) * 12 + System.Math.Clamp(dy * 4, -6, 9);
                if (d2 - d1 < 0.35) return Rgb(15 + light * 0.3, 15 + light * 0.3, 18 + light * 0.3);
                if (face > (flat ? 0.78 : 0.6) && dy > 0.5 && System.Math.Abs(d1 - 0.9 - face * 0.6) < 0.36) return Rgb(156 + light, 163 + light, 177 + light);
                return Rgb(31 + light, 31 + light, 37 + light);
            }
            default:
            {
                // Steinkohle: matte und blanke Streifen im Wechsel, von feinen Rissen in Würfel geteilt; die blanken blinken in kurzen Strichen
                // Von oben sind die Flecken klein und kaum heller: Große kämen in jedem Block wieder und bildeten ein Muster.
                double band = flat ? SeamValue(seed + 3, variant, x, y, 4, 4) : SeamValue(seed + 3, variant, x, bed, 16, 4) * 0.7 + SeamValue(seed + 4, variant, x, bed, 8, 2) * 0.4;
                var (d1, d2, face, _, dy) = SeamCells(seed + 2, variant, x, bed, 4, 4);
                light += grit * 9 + (face - 0.5) * 10;
                if (d2 - d1 < 0.42) light -= 11;
                else if (band > 0.08 && face > (flat ? 0.75 : 0.55) && dy is > 0.5 and < 1.5) return Rgb(132 + light, 135 + light, 143 + light);
                if (band > 0.08) return Rgb(41 + light, 40 + light, 43 + light);
                return flat ? Rgb(46 + light, 44 + light, 46 + light) : Rgb(56 + light, 53 + light, 53 + light);
            }
        }
    }
}
