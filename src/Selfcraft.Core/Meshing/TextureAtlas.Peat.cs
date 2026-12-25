using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Torf (<see cref="Peat"/>): dunkelbraune, faserige Erde aus halb verrotteten Pflanzen. Von der Seite liegen die Fasern in waagerechten Lagen, die in jedem Block gleich
/// hoch verlaufen; von oben ein Filz aus kurzen Halmen und Wurzeln, bei bewachsenem Torf darüber schütteres, gelbgrünes Gras.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly (int R, int G, int B) PeatBrown = (80, 60, 45), PeatFiber = (124, 98, 69);

    private static Texel PeatTexel(int k, int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        return k switch
        {
            Peat.TileTop => PeatTopHi(12800, px, py),
            Peat.TileSparseTop => SparsePeatHi(12800, px, py),
            Peat.TileSparseSide => SparsePeatSide(px, py),
            Peat.TilePiece => PeatPieceHi(x, y),
            _ => PeatCut(12840, px, py),
        };
    }

    /// <summary>Wie der Flächenbau die Kacheln wenden darf (<see cref="Orientation"/>): oben drehen und spiegeln, Seiten nur spiegeln.</summary>
    private static int PeatOrientation(int k) => k is Peat.TileTop or Peat.TileSparseTop ? 2 : k == Peat.TilePiece ? 0 : 1;

    /// <summary>
    /// Fasern: kurze Striche über ein Raster aus Feldern, jeder mit eigener Richtung und Länge. Ergebnis 0 bis 1 (Mitte des Halms hell), negativ im Schatten rechts unten daneben.
    /// <paramref name="flat"/> drückt sie in die Waagerechte.
    /// </summary>
    private static double Fibers(int seed, double x, double y, double share, double longest, double flat)
    {
        const int cell = 4, p = TileSize / cell;
        int ix = (int)System.Math.Floor(x / cell), iy = (int)System.Math.Floor(y / cell);
        double lit = 0, shade = 0;
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -2; dx <= 2; dx++)
        for (int n = 0; n < 2; n++)
        {
            int cx = ix + dx, cy = iy + dy, wx = Wrap(cx, p), wy = Wrap(cy, p) * 2 + n;
            if (Hashing.Unit(seed, wx, wy, 1) >= share) continue;
            double ox = (cx + Hashing.Unit(seed, wx, wy, 2)) * cell, oy = (cy + Hashing.Unit(seed, wx, wy, 3)) * cell;
            double angle = (Hashing.Unit(seed, wx, wy, 4) - 0.5) * System.Math.PI * (1 - flat), len = 2 + Hashing.Unit(seed, wx, wy, 5) * (longest - 2);
            double vx = System.Math.Cos(angle) * len, vy = System.Math.Sin(angle) * len;
            double t = System.Math.Clamp(((x - ox) * vx + (y - oy) * vy) / (len * len), 0, 1);
            double qx = ox + vx * t - x, qy = oy + vy * t - y, d = qx * qx + qy * qy;
            if (d < 0.3) lit = System.Math.Max(lit, 0.45 + 0.55 * Hashing.Unit(seed, wx, wy, 6));
            else if (System.Math.Abs(qx + 0.5) + System.Math.Abs(qy + 0.8) < 0.7) shade = -1;
        }
        return lit > 0 ? lit : shade;
    }

    private static Texel PeatMix(double fiber, double light)
    {
        double f = System.Math.Max(0, fiber) * 0.75;
        if (fiber < 0) light -= 15;
        double k = 1 + light / 90; // im Verhältnis, damit dunkler Torf braun bleibt
        return Rgb((PeatBrown.R + (PeatFiber.R - PeatBrown.R) * f) * k, (PeatBrown.G + (PeatFiber.G - PeatBrown.G) * f) * k, (PeatBrown.B + (PeatFiber.B - PeatBrown.B) * f) * k);
    }

    /// <summary>Von oben: ein Filz aus Wurzeln und Halmen, dazwischen nasse, fast schwarze Stellen.</summary>
    private static Texel PeatTopHi(int seed, double x, double y)
    {
        double wet = Fbm(seed + 1, x, y, 16), light = wet * 15 + Fbm(seed + 5, x, y, 8) * 9 + (Hashing.Unit(seed, (int)x, (int)y, 7) - 0.5) * 17;
        if (Hashing.Unit(seed, (int)x, (int)y, 8) < 0.05) light -= 17;
        return PeatMix(Fibers(seed + 11, x, y, 0.5, 6, 0), light);
    }

    /// <summary>
    /// Schnittwand: Lagen, mal dunkel und dicht, mal heller und faserig, die Fasern fast waagerecht. Die Höhe der Lagen ist überall dieselbe und schwankt nur wenig, darum laufen
    /// sie von Block zu Block weiter.
    /// </summary>
    private static Texel PeatCut(int seed, double x, double y)
    {
        double at = Wrap2(y + Value(seed + 1, x, y, 16) * 1.3 + Value(seed + 2, x, y, 8) * 0.8);
        // Oberkante der Lagen und ihr Ton
        ReadOnlySpan<double> tops = [0, 6, 11, 18, 23], tones = [3, -9, 5, -11, 6];
        int lift = tops.Length - 1;
        while (lift > 0 && tops[lift] > at) lift--;
        double light = tones[lift] * 0.8 + Fbm(seed + 3, x, y, 16) * 13 + Fbm(seed + 4, x, y, 4) * 8 + (Hashing.Unit(seed, (int)x, (int)y, 7) - 0.5) * 17;
        if (at - tops[lift] < 0.9 && Value(seed + 6, x, y, 8) > 0.1) light -= 13; // Fuge zwischen zwei Lagen, meist verwischt
        if (Hashing.Unit(seed, (int)x, (int)y, 8) < 0.05) light -= 18;
        return PeatMix(Fibers(seed + 11, x, y, tones[lift] > 0 ? 0.34 : 0.2, 6, 0.72), light);

        static double Wrap2(double v) => (v % TileSize + TileSize) % TileSize;
    }

    /// <summary>Schütter bewachsen: einzelne Halme, gelbgrün bis strohig, mal dichter, mal lockerer; überall scheint der Torf dazwischen durch.</summary>
    private static Texel SparsePeatHi(int seed, double x, double y)
    {
        double thick = Fbm(seed + 21, x, y, 16), low = Fibers(seed + 31, x, y, 0.62, 5, 0), high = Fibers(seed + 47, x, y, 0.4 + thick * 0.25, 5.5, 0);
        double grit = (Hashing.Unit(seed, (int)x, (int)y, 33) - 0.5) * 12 + thick * 8;
        if (high > 0) return high > 0.93 ? Rgb(146 + grit, 130 + grit, 84 + grit * 0.7) : Rgb(96 + high * 26 + grit, 110 + high * 24 + grit, 58 + high * 12 + grit * 0.6);
        if (low > 0) return Rgb(76 + low * 22 + grit, 88 + low * 22 + grit, 46 + low * 10 + grit * 0.6);
        var peat = PeatTopHi(seed, x, y);
        return high < 0 || low < 0 ? Rgb(peat.R * 0.78, peat.G * 0.8, peat.B * 0.76) : Rgb(peat.R * 0.94, peat.G * 1.0, peat.B * 0.92);
    }

    /// <summary>Seite des bewachsenen Torfs: eine dünne, lückige Narbe, darunter die Schnittwand, von der Narbe hängen Wurzeln hinein.</summary>
    private static Texel SparsePeatSide(double x, double y)
    {
        const int seed = 12880;
        int px = (int)x, py = (int)y;
        double edge = 3.2 + Value(seed, x, 0, 4) * 1.1 + (Hashing.Unit(seed, px, 0, 2) - 0.5) * 3.4;
        var peat = PeatCut(12840, x, y);
        if (y < edge)
        {
            var c = SparsePeatHi(12800, x, y);
            double k = 0.98 - y / edge * 0.2;
            return Rgb(c.R * k, c.G * k, c.B * k);
        }
        if (Hashing.Unit(seed, px, 0, 5) < 0.28 && y < edge + 1 + Hashing.Unit(seed, px, 0, 6) * 7 && Hashing.Unit(seed, px, py, 7) < 0.7) return Rgb(110, 87, 62); // Wurzel
        double shadow = y - edge < 1.5 ? 0.68 : 1;
        return Rgb(peat.R * shadow, peat.G * shadow, peat.B * shadow);
    }

    /// <summary>Gestochenes Stück: angetrocknet und rissig, die Fasern liegen darin kreuz und quer, sonst sähe es wie Holz aus; ein paar Striche vom Spaten.</summary>
    private static Texel PeatPieceHi(int px, int py)
    {
        const int seed = 12920;
        double x = px + 0.5, y = py + 0.5, light = Fbm(seed + 1, x, y, 16) * 12 + (Hashing.Unit(seed, px, py, 7) - 0.5) * 16 + System.Math.Sin((y + Value(seed + 2, x, y, 16) * 2) * System.Math.PI / 4) * 5;
        var (d1, d2, _, _, _) = Cells(seed + 4, x * 0.5 + Value(seed + 5, x, y, 8), y, 8);
        if (d2 - d1 < 0.55 && Value(seed + 6, x, y, 16) > 0) light -= 24; // Trockenriss
        var c = PeatMix(Fibers(seed + 11, x, y, 0.36, 5, 0.25), light);
        return Rgb(c.R * 0.94, c.G * 0.93, c.B * 0.92);
    }
}
