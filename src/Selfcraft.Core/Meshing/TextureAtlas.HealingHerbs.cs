using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Symbole der Heilkräuter, Kacheln 0 bis 9 hinter <see cref="World.BlockRegistry.TileHeal0"/>. Die Pflanzen sind in voller Feinheit
/// (32 × 32) gemalt: 0 Schafgarbe (flache weiße Dolden aus winzigen Blüten an grünen Stielen, dazu die fein gefiederten Blätter), 1 Lavendel
/// (graugrüne Stiele und schmale Blätter, oben dichte violette Ähren aus Blütenquirlen), 2 Kräuterumschlag (ein Bündel Kräuter in einem
/// großen grünen Blatt, mit zwei Bändern aus hellem Bast gebunden, vorn schauen weiße Doldenblüten heraus, hinten die abgeschnittenen
/// Stiele). Sie haben einen dunklen Umriss, damit sie sich auf jedem Untergrund abheben. Die Töpferware ist dagegen wie ihre Geschwister
/// gezeichnet (<c>TextureAtlas.HealingVessels.cs</c>): 3 Heilkräutertee (der Tonbecher der Getränke mit gelbgrünem Tee, darüber Dampf),
/// 4 der Kochtopf mit Heilkräutertee (der Topf der Eintöpfe, oben Tee und Dampf), 5 die Teeoberfläche für das Modell des Topfes.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> HerbIcons = new();

    /// <summary>Bildpunkt (x, y) von 0 bis <c>TileSize</c> der Kachel <paramref name="k"/> (0 bis 9) dieses Teils; <c>null</c>, wenn nichts gemalt ist.</summary>
    private static Texel? HerbTexel(int k, int x, int y)
    {
        if (k is < 0 or > 5 || x < 0 || y < 0 || x >= TileSize || y >= TileSize) return null;
        if (k <= 2) return HerbIcons.GetOrAdd(k, DrawHerbIcon)[y * TileSize + x];
        int tile = BlockRegistry.TileHeal0 + k;
        return k switch
        {
            3 => HealDoubled(tile, x, y, (gx, gy, n, _) => HealCup(gx, gy, n, LiquidTea)),
            4 => HealDoubled(tile, x, y, HealTeaPot),
            _ => HealDoubled(tile, x, y, (gx, gy, n, n2) => HealTop(gx, gy, n, n2, LiquidTea)),
        };
    }

    private static Texel[] DrawHerbIcon(int k)
    {
        var c = new HerbCanvas();
        switch (k)
        {
            case 0: PaintYarrow(c); c.ShiftUp(1); break; // die Pflanzen wachsen vom unteren Rand: eine Zeile hoch, damit unten Platz für den Umriss bleibt
            case 1: PaintLavender(c); c.ShiftUp(1); break;
            case 2: PaintPoultice(c); break;
        }
        c.Outline();
        return c.Px;
    }

    // ---------------- Leinwand ----------------

    /// <summary>Eine kleine Leinwand zum Malen von hinten nach vorn: jede Form übermalt, was schon da ist.</summary>
    private sealed class HerbCanvas
    {
        public readonly Texel[] Px = new Texel[TileSize * TileSize];

        /// <summary>Malt in dem Rechteck jeden Bildpunkt, für den <paramref name="shader"/> (Mitte x, Mitte y, Spalte, Zeile) eine Farbe gibt.</summary>
        public void Paint(double x0, double y0, double x1, double y1, Func<double, double, int, int, Texel?> shader)
        {
            int ya = System.Math.Max(0, (int)System.Math.Floor(y0)), yb = System.Math.Min(TileSize - 1, (int)System.Math.Ceiling(y1));
            int xa = System.Math.Max(0, (int)System.Math.Floor(x0)), xb = System.Math.Min(TileSize - 1, (int)System.Math.Ceiling(x1));
            for (int y = ya; y <= yb; y++)
            for (int x = xa; x <= xb; x++)
                if (shader(x + 0.5, y + 0.5, x, y) is { } t) Px[y * TileSize + x] = t;
        }

        /// <summary>
        /// Eine Strecke von (<paramref name="x0"/>, <paramref name="y0"/>) nach (<paramref name="x1"/>, <paramref name="y1"/>) mit der Breite
        /// <paramref name="width"/>; <paramref name="color"/> bekommt die Lage längs (0 bis 1), quer (−1 bis 1) und den Bildpunkt.
        /// </summary>
        public void Line(double x0, double y0, double x1, double y1, double width, Func<double, double, int, int, Texel> color)
        {
            double r = width / 2;
            Paint(System.Math.Min(x0, x1) - r - 1, System.Math.Min(y0, y1) - r - 1, System.Math.Max(x0, x1) + r + 1, System.Math.Max(y0, y1) + r + 1, (px, py, ix, iy) =>
            {
                double d = HerbSegment(px, py, x0, y0, x1, y1, out double t, out double side);
                return d <= r ? color(t, side / r, ix, iy) : null;
            });
        }

        public void Line(double x0, double y0, double x1, double y1, double width, Texel color) => Line(x0, y0, x1, y1, width, (_, _, _, _) => color);

        /// <summary>Schiebt das ganze Bild um <paramref name="rows"/> Zeilen nach oben (was oben herausfällt, geht verloren).</summary>
        public void ShiftUp(int rows)
        {
            Array.Copy(Px, rows * TileSize, Px, 0, Px.Length - rows * TileSize);
            Array.Clear(Px, Px.Length - rows * TileSize, rows * TileSize);
        }

        /// <summary>
        /// Weicher, dunklerer Umriss: jeder leere Bildpunkt neben einem gemalten wird zu einer abgedunkelten Farbe des Nachbarn (oben links etwas
        /// heller, als fiele das Licht von dort). Er ist nicht schwarz, denn die übrigen Speisen und Kräuter des Spiels haben kaum Umriss: etwa
        /// halb so hell wie das Gemalte, damit das Symbol auf dunklem Grund steht, aber nicht aus der Reihe fällt.
        /// </summary>
        public void Outline()
        {
            var copy = (Texel[])Px.Clone();
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                if (copy[y * TileSize + x].A != 0) continue;
                int r = 0, g = 0, b = 0, n = 0;
                foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= TileSize || ny >= TileSize) continue;
                    var t = copy[ny * TileSize + nx];
                    if (t.A == 0) continue;
                    r += t.R; g += t.G; b += t.B; n++;
                }
                if (n == 0) continue;
                double k = x + y < 22 ? 0.60 : 0.50;
                Px[y * TileSize + x] = ((byte)(r / n * k), (byte)(g / n * k), (byte)(b / n * k), 255);
            }
        }
    }

    /// <summary>Abstand eines Punkts von einer Strecke; <paramref name="t"/> ist die Lage des nächsten Punkts (0 bis 1), <paramref name="side"/> der Abstand mit Vorzeichen quer dazu.</summary>
    private static double HerbSegment(double px, double py, double x0, double y0, double x1, double y1, out double t, out double side)
    {
        double dx = x1 - x0, dy = y1 - y0, len2 = dx * dx + dy * dy;
        t = len2 <= 0 ? 0 : System.Math.Clamp(((px - x0) * dx + (py - y0) * dy) / len2, 0, 1);
        double cx = x0 + t * dx, cy = y0 + t * dy;
        double d = System.Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        side = len2 <= 0 ? d : ((px - x0) * dy - (py - y0) * dx) / System.Math.Sqrt(len2);
        return d;
    }

    private static double HerbNoise(int seed, int x, int y) => Hashing.Unit(7300 + seed, x, y, 3) * 2 - 1;

    /// <summary>Ein Punkt der Bézierkurve von <paramref name="p0"/> über <paramref name="c"/> nach <paramref name="p1"/> bei <paramref name="t"/>, mit Richtung.</summary>
    private static (double X, double Y, double Dx, double Dy) HerbCurve((double X, double Y) p0, (double X, double Y) c, (double X, double Y) p1, double t)
    {
        double u = 1 - t;
        double x = u * u * p0.X + 2 * u * t * c.X + t * t * p1.X, y = u * u * p0.Y + 2 * u * t * c.Y + t * t * p1.Y;
        double dx = 2 * u * (c.X - p0.X) + 2 * t * (p1.X - c.X), dy = 2 * u * (c.Y - p0.Y) + 2 * t * (p1.Y - c.Y);
        double l = System.Math.Sqrt(dx * dx + dy * dy);
        return (x, y, dx / l, dy / l);
    }

    /// <summary>
    /// Ein gefiederter Wedel (Schafgarbenblatt): eine Rippe von <paramref name="p0"/> nach <paramref name="p1"/> und an ihr Paare von
    /// Fiedern, die nach vorn weisen und zur Spitze hin kürzer werden. <paramref name="tone"/> hellt oder dunkelt das Grün ab.
    /// </summary>
    private static void HerbFrond(HerbCanvas c, (double X, double Y) p0, (double X, double Y) bend, (double X, double Y) p1, int pairs, double length, double tone, int seed)
    {
        var rib = (R: 66 + tone, G: 112 + tone, B: 52 + tone);
        for (int i = 0; i < 9; i++)
        {
            var a = HerbCurve(p0, bend, p1, i / 9.0);
            var b = HerbCurve(p0, bend, p1, (i + 1) / 9.0);
            c.Line(a.X, a.Y, b.X, b.Y, 1.2, Rgb(rib.R, rib.G, rib.B));
        }
        for (int i = 0; i < pairs; i++)
        {
            double t = (i + 0.6) / (pairs + 0.3);
            var p = HerbCurve(p0, bend, p1, t);
            double len = length * (1 - 0.62 * t) * (0.85 + 0.3 * (Hashing.Unit(7400 + seed, i, 0, 1)));
            foreach (int side in new[] { -1, 1 })
            {
                double ang = side * (1.1 - 0.3 * t) + (Hashing.Unit(7400 + seed, i, side, 2) - 0.5) * 0.25;
                double cos = System.Math.Cos(ang), sin = System.Math.Sin(ang);
                double ex = p.X + (p.Dx * cos - p.Dy * sin) * len, ey = p.Y + (p.Dx * sin + p.Dy * cos) * len;
                c.Line(p.X, p.Y, ex, ey, 1.0, (along, _, ix, iy) =>
                    Rgb(54 + tone + along * 46 + HerbNoise(seed, ix, iy) * 6, 100 + tone + along * 48 + HerbNoise(seed, ix, iy) * 7, 44 + tone + along * 30));
            }
        }
    }

    /// <summary>
    /// Eine flache Dolde aus vielen winzigen weißen Blüten: Scheibchen auf einem verschobenen Sechsecknetz im Umriss der Ellipse, die
    /// unteren vor den oberen, jedes oben links hell und unten rechts grau, einige mit cremefarbenem Herz. Dazwischen schimmert das
    /// dunkle Grün der Dolde durch.
    /// </summary>
    private static void HerbUmbel(HerbCanvas c, double cx, double cy, double rx, double ry, int seed)
    {
        // das Grün unter den Blüten
        c.Paint(cx - rx, cy - ry, cx + rx, cy + ry, (px, py, ix, iy) =>
        {
            double dx = (px - cx) / (rx * 0.86), dy = (py - cy) / (ry * 0.8);
            return dx * dx + dy * dy <= 1 ? Rgb(86 + dy * 10, 124 + dy * 10, 70) : null;
        });
        var florets = new List<(double X, double Y, int Id)>();
        const double step = 2.55;
        for (int row = -6; row <= 6; row++)
        for (int col = -6; col <= 6; col++)
        {
            double fx = cx + (col + (row % 2 == 0 ? 0 : 0.5)) * step + (Hashing.Unit(7600 + seed, col, row, 4) - 0.5) * 1.1;
            double fy = cy + row * step * 0.86 * (ry / rx * 1.45) + (Hashing.Unit(7600 + seed, col, row, 5) - 0.5) * 0.9;
            double dx = (fx - cx) / rx, dy = (fy - cy) / ry, d = dx * dx + dy * dy;
            if (d > 0.9 || d > 0.55 && Hashing.Unit(7650 + seed, col, row, 6) < (d - 0.55) * 1.7) continue;
            florets.Add((fx, fy, row * 101 + col));
        }
        foreach (var (fx, fy, id) in florets.OrderBy(f => f.Y))
        {
            double own = (Hashing.Unit(7700 + seed, id, 0, 6) - 0.5) * 10;
            bool heart = Hashing.Unit(7700 + seed, id, 1, 7) < 0.4;
            double lower = System.Math.Clamp((fy - cy) / ry, -1, 1);
            c.Paint(fx - 2, fy - 2, fx + 2, fy + 2, (px, py, ix, iy) =>
            {
                double ddx = px - fx, ddy = py - fy, dd = ddx * ddx + ddy * ddy;
                if (dd > 1.22 * 1.22) return null;
                double light = (-ddx - ddy) * 17 - 8 - lower * 12 + own;
                if (heart && dd < 0.45) return Rgb(234 + light * 0.3, 216 + light * 0.3, 150 + light * 0.5);
                return Rgb(246 + light, 247 + light, 238 + light * 1.1);
            });
        }
    }

    // ---------------- Schafgarbe ----------------

    private static void PaintYarrow(HerbCanvas c)
    {
        // Grundblätter: zwei lange Wedel am Fuß, links und rechts über den Boden, dazu zwei kurze aufrechte
        HerbFrond(c, (15, 31.5), (8.5, 30.5), (3.2, 25.2), 7, 4.5, -2, 1);
        HerbFrond(c, (17, 31.5), (23.5, 30.5), (28.8, 25.8), 7, 4.5, -4, 2);
        HerbFrond(c, (15.2, 31.5), (11.8, 28.5), (10.6, 22.8), 5, 3.6, 8, 3);
        HerbFrond(c, (16.8, 31.5), (20.6, 28.8), (21.4, 23.2), 5, 3.6, 6, 4);

        // Stängel
        (double X, double Y)[][] stems =
        [
            [(14.6, 31.5), (12.2, 22), (8.6, 14.6)],
            [(17.4, 31.5), (19.8, 22), (24.4, 13)],
            [(16, 31.5), (15.6, 19), (16, 9.5)],
        ];
        foreach (var s in stems)
            for (int i = 0; i < 8; i++)
            {
                var a = HerbCurve(s[0], s[1], s[2], i / 8.0);
                var b = HerbCurve(s[0], s[1], s[2], (i + 1) / 8.0);
                c.Line(a.X, a.Y, b.X, b.Y, 1.5, (_, side, _, _) => Rgb(84 - side * 14, 142 - side * 16, 64 - side * 8));
            }
        // Stängelblätter, klein
        HerbFrond(c, (15.8, 26), (12.8, 25.5), (10.2, 22.8), 3, 2.8, 12, 5);
        HerbFrond(c, (16.2, 24), (19.2, 23.5), (21.8, 20.6), 3, 2.8, 10, 6);

        // Dolden: die seitlichen hinten, die mittlere vorn und am größten
        HerbUmbel(c, 8.2, 13.8, 5.8, 2.9, 11);
        HerbUmbel(c, 24.6, 12.2, 5.8, 2.9, 12);
        HerbUmbel(c, 16, 7.8, 7.8, 3.7, 13);
    }

    // ---------------- Lavendel ----------------

    private static void PaintLavender(HerbCanvas c)
    {
        // schmale, graugrüne Blätter am Fuß, fächerförmig
        (double X, double Y, double Tone)[] blades = [(5.5, 22, 0), (9.5, 19.5, 8), (23.5, 19, 4), (27, 22.5, -4), (3.5, 27, -6), (29, 27.5, -8)];
        foreach (var (bx, by, tone) in blades)
            c.Line(16, 31.5, bx, by, 1.4, (along, _, ix, iy) => Rgb(104 + tone + along * 34 + HerbNoise(21, ix, iy) * 5, 132 + tone + along * 30 + HerbNoise(21, ix, iy) * 5, 94 + tone + along * 26));

        // Stiele und Ähren; die schrägen kurzen hinten
        (double X, double Y)[][] stalks =
        [
            [(14, 31.5), (7.5, 23), (4.2, 16.5)],
            [(18, 31.5), (24.5, 24), (27.8, 17.5)],
            [(13.5, 31.5), (10.8, 19), (8.8, 8.4)],
            [(18.2, 31.5), (20.6, 18), (23.2, 7.2)],
            [(15.8, 31.5), (15, 16.5), (15.4, 3.4)],
        ];
        double[] lengths = [8.2, 8.2, 12, 12, 13.5];
        for (int s = 0; s < stalks.Length; s++)
        {
            var st = stalks[s];
            for (int i = 0; i < 8; i++)
            {
                var a = HerbCurve(st[0], st[1], st[2], i / 8.0);
                var b = HerbCurve(st[0], st[1], st[2], (i + 1) / 8.0);
                c.Line(a.X, a.Y, b.X, b.Y, 1.3, (_, side, _, _) => Rgb(110 - side * 10, 140 - side * 10, 94 - side * 8));
            }
            // Ähre: Quirle von je drei Blütchen entlang der letzten Strecke bis zur Spitze
            var tip = st[2];
            var knee = st[1];
            double dx = tip.X - knee.X, dy = tip.Y - knee.Y, l = System.Math.Sqrt(dx * dx + dy * dy);
            double ux = dx / l, uy = dy / l, nx = -uy, ny = ux;
            double len = lengths[s];
            int whorls = (int)(len / 1.7);
            for (int w = 0; w < whorls; w++)
            {
                double f = (w + 0.5) / whorls;           // 0 unten, 1 an der Spitze
                double along = (1 - f) * len;            // Abstand von der Spitze
                double bx = tip.X - ux * along, by = tip.Y - uy * along;
                double half = f > 0.9 ? 0.45 : 0.8 + 0.45 * System.Math.Sin(System.Math.PI * System.Math.Min(1, f * 1.1));
                for (int slot = -1; slot <= 1; slot++)
                {
                    double off = slot * half * 0.95 + (Hashing.Unit(7800, s * 31 + w, slot, 8) - 0.5) * 0.3;
                    double cx = bx + nx * off, cy = by + ny * off + (slot == 0 ? 0.5 : 0) + (w % 2 == 0 ? 0.25 : -0.2);
                    if (f > 0.9 && slot != 0) continue;
                    double r = slot == 0 ? 1.2 : 1.05;
                    double pick = Hashing.Unit(7810, s * 31 + w, slot, 9);
                    (int R, int G, int B) col = pick < 0.2 ? (88, 52, 144) : pick < 0.56 ? (120, 80, 184) : pick < 0.86 ? (148, 108, 208) : (182, 152, 230);
                    c.Paint(cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1, (px, py, ix, iy) =>
                    {
                        double ddx = px - cx, ddy = py - cy, dd = ddx * ddx + ddy * ddy;
                        if (dd > r * r) return null;
                        double light = (-ddx - ddy) * 11 + HerbNoise(22, ix, iy) * 5;
                        return Rgb(col.R + light, col.G + light * 0.9, col.B + light * 0.7);
                    });
                }
            }
        }
    }

    // ---------------- Kräuterumschlag ----------------

    private static void PaintPoultice(HerbCanvas c)
    {
        // Das Bündel liegt schräg, von links unten nach rechts oben: Achse (u) und Quer (v)
        const double cx = 15.2, cy = 17.4, half = 8.6, wid = 6.3;
        double ang = -0.7, ux = System.Math.Cos(ang), uy = System.Math.Sin(ang);
        double vx = -uy, vy = ux;
        (double U, double V) Local(double px, double py) => ((px - cx) * ux + (py - cy) * uy, (px - cx) * vx + (py - cy) * vy);
        (double X, double Y) World(double u, double v) => (cx + u * ux + v * vx, cy + u * uy + v * vy);

        // hinten: abgeschnittene Stiele (hell, saftig), drei im leichten Fächer
        foreach (var (v, bend) in new[] { (-2.8, -0.2), (0.2, 0.0), (3.0, 0.22) })
        {
            var a = World(-half + 2.5, v);
            var b = World(-half - 3.4, v * 1.3 + bend * 6);
            c.Line(a.X, a.Y, b.X, b.Y, 1.6, (along, side, ix, iy) => along > 0.8
                ? Rgb(214 + HerbNoise(31, ix, iy) * 5, 228, 162) // Schnittfläche
                : Rgb(118 - side * 10 + along * 40, 158 - side * 10 + along * 36, 84 + along * 20));
        }
        // vorn: Kräuter schauen heraus: zwei grüne Wedel und eine weiße Dolde
        HerbFrond(c, World(half - 3.5, -2.2), World(half + 0.2, -6.6), World(half + 3.0, -6.2), 3, 2.8, 6, 7);
        HerbFrond(c, World(half - 3.5, 2.4), World(half + 1.6, 6.0), World(half + 3.8, 5.6), 3, 2.8, 4, 8);
        var umbel = World(half + 1.8, -0.2);
        HerbUmbel(c, umbel.X, umbel.Y, 4.6, 3.0, 14);

        // das Blatt: eine Kapsel, quer von hellem Grün (oben links) zu dunklem Grün (unten rechts)
        c.Paint(cx - half - wid, cy - half - wid, cx + half + wid, cy + half + wid, (px, py, ix, iy) =>
        {
            var (u, v) = Local(px, py);
            double ue = System.Math.Clamp(u, -(half - wid * 0.8), half - wid * 0.8);
            double dist = System.Math.Sqrt((u - ue) * (u - ue) + v * v * 1.0);
            if (dist > wid) return null;
            double n = HerbNoise(32, ix, iy);
            double tone = -v * 3.4 + (dist > wid - 1.1 ? -12 : 0) + n * 6;
            // Adern: Mittelrippe leicht seitlich, Seitenadern schräg nach vorn
            double rib = System.Math.Abs(v - 0.9);
            bool vein = rib < 0.55 && u > -half + 2.2 && u < half - 1.8
                        || v < 0.9 && v > -wid + 1.2 && System.Math.Abs(((u + v * -1.15) % 3.4 + 3.4) % 3.4 - 1.7) < 0.5 && u > -half + 3 && u < half - 2.5
                        || v > 0.9 && v < wid - 1.2 && System.Math.Abs(((u + v * 1.15) % 3.4 + 3.4) % 3.4 - 1.7) < 0.5 && u > -half + 3 && u < half - 2.5;
            if (vein) return Rgb(126 + tone * 0.6, 172 + tone * 0.6, 92 + tone * 0.4);
            // die Falte, wo das Blatt übereinanderliegt
            if (System.Math.Abs(v - 3.2 + 0.04 * (u * u) / half) < 0.5 && u > -half + 2 && u < half - 2) return Rgb(52 + tone * 0.4, 88 + tone * 0.4, 40);
            return Rgb(84 + tone, 132 + tone * 1.05, 58 + tone * 0.6);
        });

        // zwei Bänder aus hellem Bast
        foreach (double bu in new[] { -3.8, 3.4 })
            c.Paint(cx - half - wid, cy - half - wid, cx + half + wid, cy + half + wid, (px, py, ix, iy) =>
            {
                var (u, v) = Local(px, py);
                double ue = System.Math.Clamp(u, -(half - wid * 0.8), half - wid * 0.8);
                double dist = System.Math.Sqrt((u - ue) * (u - ue) + v * v);
                if (dist > wid + 0.5 || System.Math.Abs(u - bu) > 1.3) return null;
                double edge = System.Math.Abs(u - bu) > 0.85 ? -34 : 0;
                double fiber = ((v * 2.3 + u * 0.3) % 1.0 + 1.0) % 1.0 < 0.3 ? -14 : 6;
                return Rgb(214 + edge + fiber + HerbNoise(33, ix, iy) * 5, 188 + edge + fiber + HerbNoise(33, ix, iy) * 5, 124 + edge * 0.9 + fiber * 0.8);
            });
        // der Knoten an der unteren Kante des vorderen Bandes und zwei hängende Enden
        var knot = World(3.4, wid + 0.1);
        c.Paint(knot.X - 2, knot.Y - 2, knot.X + 2, knot.Y + 2, (px, py, ix, iy) =>
        {
            double dx = px - knot.X, dy = py - knot.Y;
            return dx * dx + dy * dy <= 1.4 * 1.4 ? Rgb(204 - dx * 10, 176 - dy * 10, 110) : null;
        });
        var e1 = World(2.4, wid + 3.4);
        var e2 = World(4.9, wid + 2.9);
        c.Line(knot.X, knot.Y, e1.X, e1.Y, 1.1, Rgb(198, 170, 106));
        c.Line(knot.X, knot.Y, e2.X, e2.Y, 1.1, Rgb(186, 158, 98));
    }
}
