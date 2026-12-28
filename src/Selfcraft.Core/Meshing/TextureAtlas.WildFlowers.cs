using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Pflanzenkacheln der Wildblumen (<see cref="WildFlowers"/>), 32 × 32 von oben, der Boden ist die unterste Zeile. Jede Art hat ihren eigenen Wuchs;
/// gemalt wird auf der Leinwand der Heilkräuter, ohne Umriss wie bei den übrigen Blumen.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> WildFlowerTiles = new();

    /// <summary>Bildpunkt (x, y) der Pflanzenkachel der Art <paramref name="index"/> (Stelle in <see cref="WildFlowers.All"/>).</summary>
    internal static Texel WildFlowerTexel(int index, int x, int y) =>
        x < 0 || y < 0 || x >= TileSize || y >= TileSize ? default : WildFlowerTiles.GetOrAdd(index, DrawWildFlower)[y * TileSize + x];

    private static Texel[] DrawWildFlower(int index)
    {
        var c = new HerbCanvas();
        var id = WildFlowers.All[index].Id;
        switch (WildFlowers.All[index].Form)
        {
            case FlowerForm.Catmint: WfCatmint(c); break;
            case FlowerForm.Forgetmenot: WfForgetmenot(c); break;
            case FlowerForm.Edelweiss: WfEdelweiss(c); break;
            case FlowerForm.Horsetail: WfHorsetail(c); break;
            case FlowerForm.Mallow: WfMallow(c); break;
            case FlowerForm.Chervil: WfChervil(c); break;
            case FlowerForm.Poppy: WfGoldPoppy(c); break;
            case FlowerForm.Lily: WfLily(c); break;
            case FlowerForm.Woad: WfWoad(c); break;
            case FlowerForm.Grass: WfRedtop(c); break;
            case FlowerForm.Bluebell: WfBluebell(c); break;
            case FlowerForm.Pipe:
                if (id == WildFlowers.PinkGhostPipe) WfPipes(c, (236, 184, 192), [(8, 9, -1), (16.5, 5, 1), (23.5, 13, 1), (13, 19, -1)], 1.3); // wenige hohe mit großen Köpfen
                else if (id == WildFlowers.RedGhostPipe) // viele kurze dicht beisammen
                    WfPipes(c, (190, 78, 74), [(6, 24, -1), (10.5, 19, -1), (15, 22, 1), (19, 17, 1), (23.5, 23, 1), (26, 26, 1), (12.5, 27, -1)], 0.85);
                else WfPipes(c, (228, 234, 228), [(8, 19, -1), (13.5, 14, -1), (19, 17, 1), (24.5, 22, 1), (16, 23, 1)], 1);
                break;
            case FlowerForm.Daffodil: WfDaffodil(c); break;
            case FlowerForm.Mugwort: WfMugwort(c); break;
            default:
                if (id == WildFlowers.OrangeLupine) WfLupine(c, (238, 132, 34), [(10.5, 4, 3.1, 2.3), (22.5, 10, 3.0, 2.3)]); // zwei dicke Kerzen
                else if (id == WildFlowers.PurpleLupine) WfLupine(c, (142, 74, 196), [(5.5, 12, 1.5, 1.9), (12.5, 2, 1.7, 1.9), (20, 7, 1.7, 1.9), (27, 14, 1.4, 1.9)]); // vier schlanke
                else if (id == WildFlowers.RedLupine) WfLupine(c, (206, 44, 58), [(16, 1.5, 3.5, 2.1), (7, 17, 1.6, 2.1), (25, 15.5, 1.6, 2.1)]); // eine große mit zwei Seitentrieben
                else if (id == WildFlowers.WhiteLupine) WfLupine(c, (236, 236, 226), [(7, 6, 2.2, 3.2), (17, 11, 2.4, 3.2), (26, 3, 2.0, 3.2)]); // lockere Stufen
                else WfLupine(c, (70, 104, 216), [(9, 9, 2.4, 2.1), (23.5, 7, 2.4, 2.1), (16, 1.5, 2.4, 2.1)]);
                break;
        }
        return c.Px;
    }

    // ---------------- Bausteine ----------------

    private static Texel WfTone((int R, int G, int B) c, double add) => Rgb(c.R + add, c.G + add, c.B + add);

    /// <summary>Ein gebogener Stängel über drei Punkte; gibt die Punkte längs zurück (0 Fuß, 1 Spitze).</summary>
    private static Func<double, (double X, double Y)> WfStem(HerbCanvas c, (double X, double Y) a, (double X, double Y) b, (double X, double Y) end, double width,
        (int R, int G, int B) color)
    {
        (double X, double Y) At(double t) => ((1 - t) * (1 - t) * a.X + 2 * (1 - t) * t * b.X + t * t * end.X,
            (1 - t) * (1 - t) * a.Y + 2 * (1 - t) * t * b.Y + t * t * end.Y);
        for (int i = 0; i < 10; i++)
        {
            var p = At(i / 10.0);
            var q = At((i + 1) / 10.0);
            c.Line(p.X, p.Y, q.X, q.Y, width, (_, side, _, _) => WfTone(color, -side * 14));
        }
        return At;
    }

    /// <summary>Ein spitzes Blatt von <paramref name="a"/> nach <paramref name="b"/>, in der Mitte <paramref name="width"/> breit, mit heller Mittelrippe.</summary>
    private static void WfLeafShape(HerbCanvas c, (double X, double Y) a, (double X, double Y) b, double width, (int R, int G, int B) color)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, len = System.Math.Sqrt(dx * dx + dy * dy);
        if (len <= 0) return;
        c.Paint(System.Math.Min(a.X, b.X) - width, System.Math.Min(a.Y, b.Y) - width, System.Math.Max(a.X, b.X) + width, System.Math.Max(a.Y, b.Y) + width, (px, py, _, _) =>
        {
            double t = ((px - a.X) * dx + (py - a.Y) * dy) / (len * len);
            if (t is < 0 or > 1) return null;
            double side = ((px - a.X) * -dy + (py - a.Y) * dx) / len;
            double half = width / 2 * System.Math.Sin(System.Math.PI * System.Math.Clamp(0.12 + t * 0.88, 0, 1));
            if (System.Math.Abs(side) > half) return null;
            return WfTone(color, System.Math.Abs(side) < 0.45 ? 22 : side < 0 ? 6 : -14);
        });
    }

    /// <summary>Eine gedrehte Ellipse (Blütenblatt, Knospe, Glocke), oben heller.</summary>
    private static void WfDot(HerbCanvas c, double cx, double cy, double rx, double ry, (int R, int G, int B) color, double turn = 0)
    {
        double cos = System.Math.Cos(turn), sin = System.Math.Sin(turn), r = System.Math.Max(rx, ry) + 1;
        c.Paint(cx - r, cy - r, cx + r, cy + r, (px, py, _, _) =>
        {
            double ox = px - cx, oy = py - cy, u = ox * cos + oy * sin, v = -ox * sin + oy * cos;
            if (u * u / (rx * rx) + v * v / (ry * ry) > 1) return null;
            return WfTone(color, oy < -ry * 0.25 ? 16 : oy > ry * 0.35 ? -20 : 0);
        });
    }

    /// <summary>Blütenblätter rund um eine Mitte, nach oben und unten auf <paramref name="squash"/> gestaucht.</summary>
    private static void WfRosette(HerbCanvas c, double cx, double cy, int n, double len, double width, (int R, int G, int B) color, double turn = 0, double squash = 1)
    {
        for (int i = 0; i < n; i++)
        {
            double a = turn + i * System.Math.PI * 2 / n, x = System.Math.Cos(a), y = System.Math.Sin(a) * squash;
            WfLeafShape(c, (cx, cy), (cx + x * len, cy + y * len), width, color);
        }
    }

    private static void WfBlades(HerbCanvas c, int count, double low, double high, (int R, int G, int B) color, int salt)
    {
        for (int i = 0; i < count; i++)
        {
            double bx = 10 + Hashing.Unit(salt, i, 0, 1) * 12, h = low + Hashing.Unit(salt, i, 1, 1) * (high - low), lean = (Hashing.Unit(salt, i, 2, 1) - 0.5) * 14;
            WfStem(c, (bx, 32), (bx + lean * 0.3, 32 - h * 0.7), (bx + lean, 32 - h), 1.1, color);
        }
    }

    // ---------------- Arten ----------------

    private static void WfCatmint(HerbCanvas c)
    {
        (int, int, int) stem = (104, 132, 88), leaf = (120, 148, 102), light = (146, 170, 124), bloom = (176, 140, 220), deep = (132, 98, 180);
        WfBlades(c, 3, 3, 5, (92, 128, 70), 8801);
        (double Bx, double Tx, double Ty)[] stems = [(12.5, 6, 9), (19.5, 26, 11), (16, 16, 2.5)];
        int k = 0;
        foreach (var (bx, tx, ty) in stems)
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 22), (tx, ty), 1.3, stem);
            // wenige herzförmige, gezähnte Blätter, schräg nach oben und mit Luft dazwischen
            double t0 = tx < 16 ? 0.16 : tx > 16 ? 0.3 : 0.4;
            var p = at(t0);
            foreach (int side in (int[])[-1, 1])
            {
                WfDot(c, p.X + side * 1.7, p.Y - 1.0, 1.6, 1.4, leaf);
                WfLeafShape(c, (p.X + side * 0.8, p.Y - 0.4), (p.X + side * 5, p.Y - 3.6), 3.4, side < 0 ? light : leaf);
                WfDot(c, p.X + side * 3.4, p.Y - 1.4, 0.7, 0.7, leaf); // Zahn am Rand
            }
            // die Blütenähre: Quirle übereinander, nach oben enger
            foreach (double t in (double[])[0.6, 0.72, 0.84, 0.94])
            {
                var q = at(t);
                double wide = t > 0.9 ? 0.7 : 1.7 - (t - 0.6) * 1.5;
                WfDot(c, q.X - wide, q.Y + ((k & 1) == 0 ? 0 : 0.6), 1.2, 1.05, bloom);
                WfDot(c, q.X + wide, q.Y, 1.2, 1.05, bloom);
                WfDot(c, q.X, q.Y + 0.5, 0.6, 0.6, deep);
                k++;
            }
            var top = at(1);
            WfDot(c, top.X, top.Y, 0.9, 1.1, bloom);
        }
    }

    private static void WfForgetmenot(HerbCanvas c)
    {
        for (int i = 0; i < 9; i++)
        {
            double x = 5 + i * 2.7, h = 6 + Hashing.Unit(8802, i, 0, 0) * 4;
            WfLeafShape(c, (16, 32), (x, 32 - h), 3, (84, 136, 66));
        }
        (double X, double Y)[] heads = [(7, 23), (11, 19), (15.5, 22), (20, 18), (24.5, 22), (13, 26), (19, 25.5), (23, 27), (8.5, 28), (16, 16.5)];
        foreach (var (x, y) in heads)
        {
            WfStem(c, (16, 32), (x, y + 4), (x, y), 1, (94, 138, 70));
            for (int p = 0; p < 5; p++)
            {
                double a = p * System.Math.PI * 2 / 5 - System.Math.PI / 2;
                WfDot(c, x + System.Math.Cos(a) * 1.5, y + System.Math.Sin(a) * 1.35, 1.05, 1.05, (112, 172, 246));
            }
            WfDot(c, x, y, 0.75, 0.75, (250, 218, 74));
        }
    }

    private static void WfEdelweiss(HerbCanvas c)
    {
        (int, int, int) wool = (236, 238, 228), shade = (190, 200, 184), grey = (146, 162, 132), silver = (172, 186, 162);
        for (int i = 0; i < 8; i++) WfLeafShape(c, (16, 32), (3 + i * 3.7, 24.5 + System.Math.Abs(i - 3.5) * 1.3), 2.4, i % 2 == 0 ? grey : silver);
        (double X, double Y, double R)[] stars = [(7, 20, 5.6), (25.5, 21.5, 5.0), (16.5, 10, 9.4)];
        foreach (var (x, y, r) in stars)
        {
            var at = WfStem(c, (16 + (x - 16) * 0.35, 32), ((16 + x) / 2, y + 7), (x, y), 1.7, grey);
            var p = at(0.45);
            WfLeafShape(c, p, (p.X - 3.8, p.Y - 2.4), 1.8, silver);
            WfLeafShape(c, p, (p.X + 3.8, p.Y - 3.2), 1.8, silver);
            // der Stern: unten kurze Hochblätter im Schatten, darüber lange und kurze spitze im Wechsel, alle wollig weiß
            for (int i = 0; i < 7; i++)
            {
                double a = 0.45 + i * System.Math.PI * 2 / 7;
                WfLeafShape(c, (x, y), (x + System.Math.Cos(a) * r * 0.72, y + System.Math.Sin(a) * r * 0.56), r * 0.3, shade);
            }
            double[] reach = [1, 0.66, 0.94, 0.6, 1, 0.72, 0.86, 0.64];
            for (int i = 0; i < reach.Length; i++)
            {
                double a = -1.45 + i * System.Math.PI / 4;
                WfLeafShape(c, (x, y), (x + System.Math.Cos(a) * r * reach[i], y + System.Math.Sin(a) * r * reach[i] * 0.74), r * 0.27, wool);
            }
            // in der Mitte das Knäuel kleiner Blütenköpfe
            double k = r / 9;
            foreach (var (dx, dy) in ((double, double)[])[(0, 0), (-1.9, 0.2), (1.9, 0.1), (-0.9, -1.4), (1.0, -1.3), (-0.8, 1.3), (1.0, 1.4)])
            {
                WfDot(c, x + dx * k, y + dy * k, 1.05, 0.95, (146, 136, 72));
                WfDot(c, x + dx * k, y + dy * k - 0.25, 0.6, 0.55, (224, 208, 96));
            }
        }
    }

    private static void WfHorsetail(HerbCanvas c)
    {
        (int, int, int) green = (94, 146, 72), node = (52, 68, 34), twig = (118, 162, 84);
        (double X, double Top)[] stalks = [(7, 14), (12, 5), (18, 9), (25, 12), (21.5, 19)];
        foreach (var (x, top) in stalks)
        {
            for (double y = 27; y > top + 2; y -= 4.5)
                foreach (int s in (int[])[-1, 1])
                {
                    double reach = 2.2 + (y - top) * 0.14;
                    c.Line(x, y, x + s * reach, y - reach * 0.9, 0.9, WfTone(twig, 0));
                }
            c.Line(x, 32, x, top, 1.9, (_, side, _, _) => WfTone(green, -side * 16));
            for (double y = 29.5; y > top + 1; y -= 4.5) c.Line(x - 0.9, y, x + 0.9, y, 1.1, WfTone(node, 0));
            WfDot(c, x, top, 1.1, 2.0, (146, 118, 68));
        }
    }

    private static void WfMallow(HerbCanvas c)
    {
        (int, int, int) stem = (112, 138, 92), leaf = (108, 140, 86), bloom = (234, 114, 38), heart = (252, 204, 92);
        (double Bx, double Tx, double Ty)[] stems = [(14, 8, 9), (18, 25, 11), (16, 16, 4)];
        foreach (var (bx, tx, ty) in stems)
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 20), (tx, ty), 1.3, stem);
            var low = at(0.25);
            WfDot(c, low.X - 2.4, low.Y, 2.6, 2.0, leaf, 0.4);
            WfDot(c, low.X + 2.4, low.Y - 2, 2.4, 1.8, leaf, -0.4);
            foreach (var (t, side) in ((double, double)[])[(0.55, -1.8), (0.72, 1.8), (0.88, -1.0), (1.0, 0)])
            {
                var p = at(t);
                WfDot(c, p.X + side, p.Y, 2.4, 2.1, bloom);
                WfDot(c, p.X + side, p.Y - 0.2, 0.9, 0.8, heart);
            }
        }
    }

    private static void WfChervil(HerbCanvas c)
    {
        (int, int, int) stem = (110, 146, 80), leaf = (90, 138, 64), white = (240, 242, 232);
        for (int i = 0; i < 6; i++)
        {
            double x = 5 + i * 4.4, y = 23 + System.Math.Abs(i - 2.5) * 1.6;
            var at = WfStem(c, (16, 32), ((16 + x) / 2, y - 1), (x, y), 0.9, leaf);
            foreach (double t in (double[])[0.45, 0.7, 0.95])
            {
                var p = at(t);
                WfLeafShape(c, (p.X, p.Y), (p.X - 2, p.Y - 2.2), 1.6, leaf);
                WfLeafShape(c, (p.X, p.Y), (p.X + 2, p.Y - 2.2), 1.6, leaf);
            }
        }
        WfStem(c, (16, 32), (15, 20), (16, 12), 1.5, stem);
        (double X, double Y)[] umbels = [(6.5, 10), (25.5, 9), (16, 4.5), (11, 16), (22, 15)];
        foreach (var (x, y) in umbels)
        {
            var (jx, jy) = (16 + (x - 16) * 0.25, y + 8);
            WfStem(c, (16, 22), (jx, jy + 2), (jx, jy), 1.0, stem);
            for (int r = -2; r <= 2; r++)
            {
                double ex = x + r * 2.1, ey = y + System.Math.Abs(r) * 0.6;
                c.Line(jx, jy, ex, ey, 0.6, WfTone(stem, 14));
                WfDot(c, ex - 0.6, ey, 0.75, 0.7, white);
                WfDot(c, ex + 0.6, ey - 0.5, 0.75, 0.7, white);
            }
        }
    }

    private static void WfGoldPoppy(HerbCanvas c)
    {
        (int, int, int) leaf = (112, 152, 130), gold = (248, 162, 22), pale = (255, 204, 54);
        for (int i = 0; i < 22; i++)
        {
            double x = 4 + Hashing.Unit(8806, i, 0, 0) * 24, y = 21 + Hashing.Unit(8806, i, 1, 0) * 8;
            c.Line(16 + (x - 16) * 0.25, 31.5, x, y, 0.9, WfTone(leaf, i % 3 * 8 - 8));
        }
        (double X, double Y)[] cups = [(8, 19), (23.5, 17), (15.5, 12), (19, 24)];
        foreach (var (x, y) in cups)
        {
            WfStem(c, (16 + (x - 16) * 0.3, 31), (x, y + 6), (x, y + 1), 1, (120, 156, 96));
            // Schale: vier Blätter nach oben offen
            WfLeafShape(c, (x, y + 2), (x - 4.2, y - 2.6), 4.2, gold);
            WfLeafShape(c, (x, y + 2), (x + 4.2, y - 2.6), 4.2, gold);
            WfLeafShape(c, (x, y + 2), (x - 1.4, y - 3.8), 3.6, pale);
            WfLeafShape(c, (x, y + 2), (x + 1.6, y - 3.4), 3.6, pale);
            WfDot(c, x, y - 0.4, 0.8, 0.8, (214, 96, 12));
        }
    }

    private static void WfLily(HerbCanvas c)
    {
        (int, int, int) leaf = (64, 130, 58), stem = (112, 154, 76), white = (246, 246, 236), inside = (156, 170, 140);
        WfLeafShape(c, (14, 32), (2.5, 14), 7.6, leaf);
        WfLeafShape(c, (18, 32), (27.5, 21), 7, (78, 142, 64));
        var at = WfStem(c, (13, 32), (8, -1), (30, 12), 1.2, stem);
        int i = 0;
        // einzelne runde Glöckchen an kurzen und langen Stielen, mit Luft dazwischen
        foreach (var (t, hang) in ((double, double)[])[(0.36, 2.6), (0.52, 7), (0.67, 2.4), (0.82, 7.4), (0.96, 3)])
        {
            var p = at(t);
            double size = 2.0 - i++ * 0.13;
            c.Line(p.X, p.Y, p.X + 0.3, p.Y + hang, 0.7, WfTone(stem, 8));
            WfDot(c, p.X + 0.3, p.Y + hang + size * 0.8, size, size * 0.92, white);
            foreach (int side in (int[])[-1, 0, 1]) // der gezackte, umgebogene Saum
                WfDot(c, p.X + 0.3 + side * size * 0.85, p.Y + hang + size * 1.75, 0.55, 0.55, white);
            WfDot(c, p.X + 0.3, p.Y + hang + size * 1.5, size * 0.4, 0.4, inside);
        }
    }

    private static void WfWoad(HerbCanvas c)
    {
        (int, int, int) stem = (118, 144, 92), leaf = (108, 142, 122), yellow = (238, 214, 52);
        WfStem(c, (16, 32), (15.4, 20), (16, 9), 1.6, stem);
        foreach (var (y, x) in ((double, double)[])[(30, 4), (29, 28), (25, 7), (22, 25), (19, 9), (16, 23)])
            WfLeafShape(c, (16, y - 1), (x, y - 7), 3.4, leaf);
        (double X, double Y)[] tops = [(8, 9), (12, 5), (16, 3.5), (21, 5.5), (25, 10), (13, 11), (19.5, 10.5)];
        int n = 0;
        foreach (var (x, y) in tops)
        {
            WfStem(c, (16, 17), ((16 + x) / 2, y + 4), (x, y), 0.8, stem);
            for (int i = 0; i < 9; i++)
                WfDot(c, x + (Hashing.Unit(8809, n, i, 0) - 0.5) * 6, y + (Hashing.Unit(8809, n, i, 1) - 0.5) * 4, 0.7, 0.7, yellow);
            n++;
        }
    }

    private static void WfRedtop(HerbCanvas c)
    {
        WfBlades(c, 14, 7, 15, (108, 138, 68), 8810);
        for (int i = 0; i < 9; i++)
        {
            double bx = 9 + i * 1.75, tx = 3 + i * 3.25, ty = 9 + Hashing.Unit(8811, i, 0, 0) * 9;
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, (32 + ty) / 2 - 2), (tx, ty), 0.8, (140, 128, 82));
            foreach (double t in (double[])[0.7, 0.8, 0.9, 1.0])
            {
                var p = at(t);
                double wide = (1.05 - t) * 8 + 0.8;
                WfDot(c, p.X - wide, p.Y - 1, 0.7, 0.9, (172, 86, 76));
                WfDot(c, p.X + wide, p.Y - 1.8, 0.7, 0.9, (188, 106, 86));
                WfDot(c, p.X, p.Y - 2, 0.6, 0.8, (156, 72, 70));
            }
        }
    }

    private static void WfBluebell(HerbCanvas c)
    {
        (int, int, int) leaf = (72, 128, 60), stem = (90, 128, 90), bell = (86, 88, 206), lip = (146, 142, 236);
        foreach (var (x, y, bend) in ((double, double, double)[])[(3, 26, -3), (29, 24, 3), (8, 23, -2), (26, 28, 2)])
            WfStem(c, (16, 32), (16 + bend * 2.4, y - 5), (x, y), 1.8, leaf);
        // zwei Bögen nach beiden Seiten, die schmalen Glocken hängen einzeln darunter
        foreach (var (from, ctrl, tip, ts) in (((double, double), (double, double), (double, double), double[])[])
            [((11, 32), (7, -2), (29, 11), [0.4, 0.63, 0.82, 0.99]), ((19, 32), (18, 15), (3.5, 20), [0.62, 0.81, 0.99])])
        {
            var at = WfStem(c, from, ctrl, tip, 1.1, stem);
            foreach (double t in ts)
            {
                var p = at(t);
                c.Line(p.X, p.Y, p.X, p.Y + 1.6, 0.7, WfTone(stem, 6));
                WfDot(c, p.X, p.Y + 3.3, 1.25, 2.3, bell);
                WfDot(c, p.X - 1.45, p.Y + 5.4, 0.75, 0.7, lip);
                WfDot(c, p.X + 1.45, p.Y + 5.4, 0.75, 0.7, lip);
            }
        }
    }

    private static void WfPipes(HerbCanvas c, (int R, int G, int B) body, (double X, double Top, int Nod)[] pipes, double head)
    {
        (int R, int G, int B) stem = (body.R - 16, body.G - 16, body.B - 16);
        foreach (var (x, top, nod) in pipes)
        {
            var at = WfStem(c, (16 + (x - 16) * 0.5, 32), (x, top + 5), (x, top), 2.0, stem);
            foreach (double t in (double[])[0.25, 0.5, 0.72])
            {
                var p = at(t);
                WfDot(c, p.X + (t > 0.4 ? -nod : nod) * 1.1, p.Y, 0.8, 1.5, body);
            }
            c.Line(x, top, x + nod * 2.2, top - 1.2, 2.0, WfTone(body, 0));
            WfDot(c, x + nod * 2.6, top + 0.9 * head, 1.9 * head, 2.7 * head, body, nod * -0.35);
            WfDot(c, x + nod * 3.0, top + 3.0 * head, 0.9 * head, 0.7 * head, (body.R - 60, body.G - 70, body.B - 80));
        }
    }

    private static void WfDaffodil(HerbCanvas c)
    {
        (int, int, int) leaf = (78, 138, 90), stem = (100, 148, 74), yellow = (250, 222, 58), trumpet = (244, 138, 26);
        foreach (var (x, y) in ((double, double)[])[(5, 14), (9, 11), (23, 10), (28, 16), (16, 15)])
            WfStem(c, (16, 32), (16 + (x - 16) * 0.35, 20), (x, y), 2.0, leaf);
        (double X, double Y, double R)[] heads = [(9, 9, 5.2), (23.5, 13, 4.8), (17, 5.8, 5.4)];
        foreach (var (x, y, r) in heads)
        {
            WfStem(c, (16 + (x - 16) * 0.2, 32), (x, y + 9), (x, y + 1), 1.3, stem);
            WfRosette(c, x, y, 6, r, r * 0.66, yellow, -1.57);
            WfDot(c, x, y + 0.4, r * 0.42, r * 0.42, trumpet);
            WfDot(c, x, y + 0.2, r * 0.19, r * 0.19, (190, 86, 10));
        }
    }

    private static void WfMugwort(HerbCanvas c)
    {
        (int, int, int) stem = (128, 112, 90), leaf = (134, 160, 126), under = (168, 186, 158), bud = (176, 150, 80);
        (double Tx, double Ty)[] branches = [(5, 14), (27, 12), (10, 6), (22, 5), (16, 2.5)];
        int n = 0;
        foreach (var (tx, ty) in branches)
        {
            var at = WfStem(c, (16, 32), (16 + (tx - 16) * 0.2, 18), (tx, ty), 1.1, stem);
            foreach (double t in (double[])[0.28, 0.44, 0.6])
            {
                var p = at(t);
                var tone = (n + (int)(t * 10)) % 2 == 0 ? leaf : under;
                WfLeafShape(c, p, (p.X - 4.4, p.Y - 1.6), 2.2, tone);
                WfLeafShape(c, p, (p.X + 4.4, p.Y - 2.4), 2.2, tone);
                WfLeafShape(c, (p.X - 2, p.Y - 0.8), (p.X - 3.2, p.Y - 3.8), 1.4, tone);
                WfLeafShape(c, (p.X + 2, p.Y - 1.2), (p.X + 3.2, p.Y - 4.2), 1.4, tone);
            }
            for (int i = 0; i < 9; i++)
            {
                var p = at(0.7 + i * 0.037);
                WfDot(c, p.X + (i % 2 == 0 ? -1.2 : 1.2) * (1 - i * 0.08), p.Y, 0.75, 0.75, bud);
            }
            n++;
        }
    }

    /// <summary>Kerzen einer Lupine: Stelle, Spitze, größte halbe Breite und Abstand der Blütenstufen; jede Farbe hat ihren eigenen Wuchs.</summary>
    private static void WfLupine(HerbCanvas c, (int R, int G, int B) petal, (double X, double Top, double Wide, double Step)[] spikes)
    {
        (int, int, int) leaf = (80, 136, 72), stem = (102, 140, 80);
        (double X, double Y)[] hands = [(7, 26), (25, 25), (12, 29), (21, 29.5)];
        foreach (var (x, y) in hands)
        {
            WfStem(c, (16, 32), ((16 + x) / 2, y), (x, y), 0.9, stem);
            WfRosette(c, x, y, 7, 5.4, 2.0, leaf, 0.2, 0.55);
        }
        foreach (var (x, top, most, step) in spikes)
        {
            WfStem(c, (16 + (x - 16) * 0.3, 31), (x, 24), (x, top), 1.3, stem);
            int tier = 0;
            for (double y = 21.5; y > top + 0.5; y -= step)
            {
                double wide = most * (0.25 + 0.75 * System.Math.Min(1, (y - top) / 12.0)), add = y - top < 4 ? 34 : (tier % 2) * 12 - 6;
                (int, int, int) tone = ((int)System.Math.Clamp(petal.R + add, 0, 255), (int)System.Math.Clamp(petal.G + add, 0, 255), (int)System.Math.Clamp(petal.B + add, 0, 255));
                WfDot(c, x - wide, y + (tier % 2) * 0.5, 1.35, 1.15, tone, 0.5);
                WfDot(c, x + wide, y - (tier % 2) * 0.5, 1.35, 1.15, tone, -0.5);
                if (wide > 1.6) WfDot(c, x, y - 1, 0.9, 0.9, (System.Math.Min(255, petal.R + 70), System.Math.Min(255, petal.G + 70), System.Math.Min(255, petal.B + 70)));
                tier++;
            }
            WfDot(c, x, top, 0.8, 1.4, (150, 170, 110));
        }
    }
}
