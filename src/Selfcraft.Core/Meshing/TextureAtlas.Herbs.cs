using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);
using Tone3 = (int R, int G, int B);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Pflanzenkacheln der Kräuter (<see cref="Herbs"/>), 32 × 32 von oben, der Boden ist die unterste Zeile. Gemalt mit den Bausteinen der Wildblumen
/// (<c>TextureAtlas.WildFlowers.cs</c>), jede Art nach dem Wuchs der echten Pflanze.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> HerbTiles = new();

    private static Texel HerbPlantTexel(int index, int x, int y) =>
        x < 0 || y < 0 || x >= TileSize || y >= TileSize ? default : HerbTiles.GetOrAdd(index, DrawHerb)[y * TileSize + x];

    private static Texel[] DrawHerb(int index)
    {
        var c = new HerbCanvas();
        switch (Herbs.All[index].Form)
        {
            case FlowerForm.Basil: HbBasil(c); break;
            case FlowerForm.Chamomile: HbChamomile(c); break;
            case FlowerForm.Cilantro: HbCilantro(c); break;
            case FlowerForm.Marjoram: HbMarjoram(c); break;
            case FlowerForm.Mint: HbMint(c); break;
            case FlowerForm.Saffron: HbSaffron(c); break;
            case FlowerForm.Sage: HbSage(c); break;
            case FlowerForm.Thyme: HbThyme(c); break;
            case FlowerForm.Angelica: HbAngelica(c); break;
            case FlowerForm.Arnica: HbArnica(c); break;
            case FlowerForm.Chicory: HbChicory(c); break;
            case FlowerForm.Coltsfoot: HbColtsfoot(c); break;
            case FlowerForm.Foxglove: HbFoxglove(c); break;
            case FlowerForm.Horehound: HbHorehound(c); break;
            case FlowerForm.Marigold: HbMarigold(c); break;
            case FlowerForm.Rockrose: HbRockrose(c); break;
            case FlowerForm.Rosemary: HbRosemary(c); break;
            case FlowerForm.Borage: HbBorage(c); break;
            default: HbBellflower(c); break;
        }
        return c.Px;
    }

    /// <summary>Strahlenblüte von schräg oben: schmale Zungen um eine runde Mitte.</summary>
    private static void HbDaisy(HerbCanvas c, double x, double y, double r, int rays, double width, Tone3 ray, Tone3 heart, double core, double dome = 0)
    {
        WfRosette(c, x, y, rays, r, width, ray, 0.3, 0.78);
        WfDot(c, x, y - dome, core, core * 0.85 + dome * 0.6, heart);
        WfDot(c, x + core * 0.3, y + core * 0.35, core * 0.45, core * 0.3, (heart.R - 40, heart.G - 44, heart.B - 14));
    }

    /// <summary>Blattpaare am Stängel, abwechselnd breit und schmal (kreuzständig).</summary>
    private static void HbPairs(HerbCanvas c, Func<double, (double X, double Y)> at, double from, double to, int pairs, double len, double width, Tone3 leaf, double lift = 0.4)
    {
        for (int i = 0; i < pairs; i++)
        {
            double t = from + (to - from) * i / System.Math.Max(1, pairs - 1), l = len * (1 - 0.45 * i / pairs) * (i % 2 == 0 ? 1 : 0.72);
            var p = at(t);
            WfLeafShape(c, p, (p.X - l, p.Y - l * lift), width, leaf);
            WfLeafShape(c, p, (p.X + l, p.Y - l * lift), width, WfShade(leaf, 10));
        }
    }

    private static Tone3 WfShade(Tone3 t, int add) => (t.R + add, t.G + add, t.B + add);

    private static void HbBasil(HerbCanvas c)
    {
        Tone3 stem = (124, 158, 84), leaf = (92, 158, 58), light = (122, 184, 76), white = (240, 240, 226);
        foreach (var (bx, tx, ty) in ((double, double, double)[])[(13, 7, 15), (19, 25.5, 16), (16, 16, 9)])
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 24), (tx, ty), 1.4, stem);
            foreach (var (t, len) in ((double, double)[])[(0.3, 6), (0.55, 5.4), (0.8, 4.2)])
            {
                var p = at(t);
                foreach (int s in (int[])[-1, 1]) // breite, nach oben gewölbte Blätter
                {
                    WfDot(c, p.X + s * len * 0.55, p.Y - 0.8, len * 0.52, 2.0, s < 0 ? leaf : light, s * -0.35);
                    c.Line(p.X + s * 1.0, p.Y - 0.4, p.X + s * len * 0.9, p.Y - 1.6, 0.6, WfTone(leaf, 38));
                }
            }
            var top = at(1);
            foreach (double dy in (double[])[0, 1.8, 3.4]) // kurze Ähre weißer Lippenblüten
            {
                WfDot(c, top.X - 1.1, top.Y - dy, 0.8, 0.7, white);
                WfDot(c, top.X + 1.1, top.Y - dy - 0.5, 0.8, 0.7, white);
            }
            WfDot(c, top.X, top.Y - 4.4, 0.7, 0.9, light);
        }
    }

    private static void HbChamomile(HerbCanvas c)
    {
        Tone3 stem = (112, 150, 74), leaf = (98, 144, 70), white = (244, 244, 238), heart = (244, 200, 44);
        for (int i = 0; i < 26; i++) // haarfeines Fiederlaub
        {
            double x = 4 + Hashing.Unit(9601, i, 0, 0) * 24, y = 18 + Hashing.Unit(9601, i, 1, 0) * 11;
            c.Line(x, y, x + (Hashing.Unit(9601, i, 2, 0) - 0.5) * 6, y - 2.6, 0.7, WfTone(leaf, i % 3 * 10 - 8));
        }
        foreach (var (x, y, r) in ((double, double, double)[])[(7, 14, 3.7), (25, 12, 3.7), (16, 6, 4.0), (11.5, 21, 3.2), (21, 20.5, 3.2)])
        {
            WfStem(c, (16 + (x - 16) * 0.3, 32), (x, y + 8), (x, y + 1), 0.9, stem);
            HbDaisy(c, x, y + 0.6, r, 9, 1.7, white, heart, 1.35, 0.7);
        }
    }

    private static void HbCilantro(HerbCanvas c)
    {
        Tone3 stem = (120, 160, 78), leaf = (86, 152, 62), bloom = (240, 222, 228);
        foreach (var (x, y, r) in ((double, double, double)[])[(6, 25, 3.0), (26, 24.5, 3.0), (10.5, 19.5, 2.8), (21.5, 20, 2.8), (16, 25.5, 2.8)])
        {
            WfStem(c, (16, 32), ((16 + x) / 2, y + 2), (x, y + 1), 0.9, stem);
            foreach (var (dx, dy) in ((double, double)[])[(-1, 0), (1, 0), (0, -1.1), (-0.65, -0.8), (0.65, -0.8)]) // Fächer aus runden Lappen
                WfDot(c, x + dx * r * 0.72, y + dy * r * 0.62, r * 0.42, r * 0.4, dy < -0.9 ? WfShade(leaf, 16) : leaf);
        }
        foreach (var (x, y) in ((double, double)[])[(7.5, 11), (24.5, 10), (16, 5.5)])
        {
            var (jx, jy) = (16 + (x - 16) * 0.45, y + 6);
            WfStem(c, (16, 30), (jx, jy + 5), (jx, jy), 1, stem);
            for (int k = -2; k <= 2; k++)
            {
                double ex = x + k * 2.2, ey = y + System.Math.Abs(k) * 0.7;
                c.Line(jx, jy, ex, ey, 0.6, WfTone(stem, 10));
                WfDot(c, ex, ey, 1.05, 0.8, bloom);
                WfDot(c, ex - 0.4, ey - 0.8, 0.55, 0.5, (226, 176, 200));
            }
        }
    }

    private static void HbMarjoram(HerbCanvas c)
    {
        Tone3 stem = (146, 104, 84), leaf = (124, 152, 106), bud = (150, 172, 124), bloom = (232, 190, 208);
        foreach (var (bx, tx, ty) in ((double, double, double)[])[(12, 4.5, 17), (14.5, 11, 11), (18, 21, 12), (20, 27.5, 17)])
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 24), (tx, ty), 1, stem);
            for (int i = 0; i < 5; i++) // kleine runde Blätter dicht am Stängel
            {
                var p = at(0.2 + i * 0.15);
                WfDot(c, p.X - 1.7, p.Y - 0.3, 1.25, 0.95, leaf, 0.3);
                WfDot(c, p.X + 1.7, p.Y - 0.7, 1.25, 0.95, WfShade(leaf, 14), -0.3);
            }
            var top = at(1);
            foreach (var (dx, dy) in ((double, double)[])[(-1.9, 0.4), (1.9, 0), (0, -1.6)]) // knotige Köpfchen
            {
                WfDot(c, top.X + dx, top.Y + dy, 1.4, 1.3, bud);
                WfDot(c, top.X + dx - 0.4, top.Y + dy - 0.8, 0.7, 0.6, bloom);
                WfDot(c, top.X + dx + 0.7, top.Y + dy - 0.2, 0.55, 0.5, bloom);
            }
        }
    }

    private static void HbMint(HerbCanvas c)
    {
        Tone3 stem = (110, 120, 84), leaf = (60, 134, 66), bloom = (190, 160, 218);
        foreach (var (bx, tx, ty) in ((double, double, double)[])[(8, 6, 12), (13.5, 12.5, 7), (19, 20, 9.5), (24.5, 26, 14)])
        {
            var at = WfStem(c, (bx, 32), (bx, 22), (tx, ty), 1.1, stem);
            for (int i = 0; i < 5; i++)
            {
                double len = i % 2 == 0 ? 4.2 - i * 0.4 : 2.6 - i * 0.2;
                var p = at(0.14 + i * 0.15);
                foreach (int s in (int[])[-1, 1])
                {
                    WfLeafShape(c, p, (p.X + s * len, p.Y - 1.4), 2.4, s < 0 ? leaf : WfShade(leaf, 14));
                    WfDot(c, p.X + s * len * 0.55, p.Y + 0.5, 0.5, 0.45, leaf); // gesägter Rand
                }
            }
            for (int i = 0; i < 4; i++) // schlanke Ähre
            {
                var p = at(0.84 + i * 0.055);
                double w = 1.3 - i * 0.25;
                WfDot(c, p.X, p.Y, w, 0.7, i % 2 == 0 ? bloom : WfShade(bloom, -22));
            }
        }
    }

    private static void HbSaffron(HerbCanvas c)
    {
        Tone3 leaf = (74, 122, 62), violet = (158, 104, 206), dark = (122, 72, 172), red = (214, 52, 24);
        for (int i = 0; i < 13; i++) // grasartige Blätter mit hellem Mittelstreif
        {
            double lean = (i - 6) * 1.9, h = 9 + Hashing.Unit(9606, i, 0, 0) * 5;
            WfStem(c, (16 + lean * 0.25, 32), (16 + lean * 0.6, 32 - h), (16 + lean * 1.7, 32 - h * 0.62), 0.9, i % 3 == 0 ? WfShade(leaf, 28) : leaf);
        }
        foreach (var (x, y, s) in ((double, double, double)[])[(9, 23, 0.85), (22.5, 21.5, 0.95), (15.5, 16.5, 1.1)])
        {
            c.Line(x, 32, x, y + 2 * s, 1.5, WfTone((206, 196, 222), 0)); // bleiche Röhre
            WfLeafShape(c, (x, y + 4 * s), (x - 5.4 * s, y - 4 * s), 4.2 * s, dark);
            WfLeafShape(c, (x, y + 4 * s), (x + 5.4 * s, y - 4 * s), 4.2 * s, dark);
            WfLeafShape(c, (x, y + 4 * s), (x - 2.2 * s, y - 6 * s), 4.0 * s, violet);
            WfLeafShape(c, (x, y + 4 * s), (x + 2.2 * s, y - 6 * s), 4.0 * s, violet);
            foreach (int k in (int[])[-1, 0, 1]) c.Line(x, y + 1 * s, x + k * 2.6 * s, y - (k == 0 ? 6.6 : 3) * s, 0.8, WfTone(red, k * 12)); // die drei Narben
            WfDot(c, x + 0.9 * s, y - 1.4 * s, 0.6, 0.9, (246, 206, 60));
        }
    }

    private static void HbSage(HerbCanvas c)
    {
        Tone3 stem = (126, 130, 108), leaf = (140, 160, 134), light = (166, 182, 158), bloom = (108, 92, 204);
        foreach (var (x, y) in ((double, double)[])[(3, 22), (29, 21), (6.5, 26.5), (26, 27), (10, 18.5), (22, 18)])
            WfLeafShape(c, (16 + (x - 16) * 0.12, 31.5), (x, y), 3.2, x < 16 ? leaf : light);
        foreach (var (bx, tx, ty) in ((double, double, double)[])[(14, 9, 7), (18.5, 24, 8.5), (16, 16.5, 2.5)])
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 18), (tx, ty), 1.2, stem);
            HbPairs(c, at, 0.25, 0.42, 2, 4.6, 2.2, leaf);
            foreach (double t in (double[])[0.58, 0.71, 0.84, 0.95]) // Quirle mit Lücken
            {
                var p = at(t);
                double w = 2.1 - (t - 0.58) * 2.4;
                foreach (int s in (int[])[-1, 1])
                {
                    WfDot(c, p.X + s * w, p.Y - 0.3, 1.25, 0.85, bloom, s * -0.5);
                    WfDot(c, p.X + s * (w + 0.8), p.Y + 0.3, 0.5, 0.45, WfShade(bloom, 46));
                }
                WfDot(c, p.X, p.Y + 0.4, 0.8, 0.6, (112, 84, 112));
            }
        }
    }

    private static void HbThyme(HerbCanvas c)
    {
        Tone3 stem = (124, 92, 66), leaf = (86, 118, 74), bloom = (222, 148, 194);
        for (int i = 0; i < 15; i++)
        {
            double lean = (i - 7) * 2.0, h = 7.5 + Hashing.Unit(9608, i, 0, 0) * 5 - System.Math.Abs(lean) * 0.22;
            var at = WfStem(c, (16 + lean * 0.5, 32), (16 + lean * 0.9, 32 - h * 0.6), (16 + lean * 1.05, 32 - h), 0.8, stem);
            for (int k = 0; k < 4; k++)
            {
                var p = at(0.2 + k * 0.2);
                WfDot(c, p.X - 0.9, p.Y, 0.7, 0.5, WfShade(leaf, k * 6));
                WfDot(c, p.X + 0.9, p.Y - 0.3, 0.7, 0.5, WfShade(leaf, 12 + k * 6));
            }
            if (i % 2 != 0) continue;
            var top = at(1);
            WfDot(c, top.X, top.Y, 1.6, 1.15, bloom);
            WfDot(c, top.X - 0.7, top.Y - 0.6, 0.6, 0.5, WfShade(bloom, 24));
            WfDot(c, top.X + 0.8, top.Y + 0.3, 0.5, 0.5, WfShade(bloom, -34));
        }
    }

    private static void HbAngelica(HerbCanvas c)
    {
        Tone3 stem = (150, 104, 118), leaf = (88, 138, 64), ball = (214, 226, 178);
        WfStem(c, (16, 32), (15.4, 20), (16, 8), 2.6, stem);
        c.Line(16, 20, 7.5, 13.5, 1.5, WfTone(stem, 0));
        c.Line(16, 18, 25, 11.5, 1.5, WfTone(stem, 6));
        foreach (var (x, y) in ((double, double)[])[(4, 26), (28, 25), (6, 20.5), (26.5, 19)]) // gefiederte Blätter auf bauchigen Scheiden
        {
            double jx = 16, jy = y + 3;
            WfDot(c, 16 + (x - 16) * 0.12, jy, 1.7, 1.5, (172, 160, 116));
            c.Line(jx, jy, x, y, 0.9, WfTone(leaf, 10));
            foreach (double t in (double[])[0.5, 0.75, 1])
            {
                double px = jx + (x - jx) * t, py = jy + (y - jy) * t;
                WfLeafShape(c, (px, py), (px + (x < 16 ? -1.8 : 1.8), py - 2.8), 2.0, leaf);
                WfLeafShape(c, (px, py), (px + (x < 16 ? -1.8 : 1.8), py + 1.8), 2.0, WfShade(leaf, -12));
            }
        }
        foreach (var (x, y, r) in ((double, double, double)[])[(7, 9.5, 3.7), (25.5, 8, 3.7), (16, 4.8, 4.4)]) // kugelige Dolden aus vielen Knäueln
            for (int i = 0; i < 26; i++)
            {
                double a = i * 2.39996, d = System.Math.Sqrt((i + 0.5) / 26) * r;
                WfDot(c, x + System.Math.Cos(a) * d, y + System.Math.Sin(a) * d * 0.88, 0.8, 0.7, i % 4 == 0 ? (166, 184, 118) : ball);
            }
    }

    private static void HbArnica(HerbCanvas c)
    {
        Tone3 stem = (124, 150, 82), leaf = (104, 148, 66), gold = (250, 178, 24);
        foreach (var (x, y) in ((double, double)[])[(3, 28), (29, 28), (7, 25), (25, 25), (12, 25.5), (20, 25.5)]) WfLeafShape(c, (16, 31.5), (x, y), 3.6, leaf);
        foreach (var (bx, x, y, r) in ((double, double, double, double)[])[(13, 8, 13, 4.6), (19, 24.5, 15.5, 4.2), (16, 16.5, 6.5, 5.4)])
        {
            var at = WfStem(c, (bx, 31), ((bx + x) / 2, y + 9), (x, y), 1.1, stem);
            var p = at(0.45); // ein Paar kleiner Blätter mitten am Stängel
            WfLeafShape(c, p, (p.X - 3, p.Y - 1.8), 1.5, leaf);
            WfLeafShape(c, p, (p.X + 3, p.Y - 1.8), 1.5, leaf);
            for (int i = 0; i < 13; i++) // zerzauste, verschieden lange Zungen
            {
                double a = i * System.Math.PI * 2 / 13, l = r * (0.72 + 0.34 * Hashing.Unit(9610, i, (int)x, 0));
                WfLeafShape(c, (x, y), (x + System.Math.Cos(a) * l, y + System.Math.Sin(a) * l * 0.8 + 0.5), 1.35, i % 3 == 0 ? WfShade(gold, -24) : gold);
            }
            WfDot(c, x, y, r * 0.36, r * 0.32, (214, 124, 14));
            WfDot(c, x - 0.4, y - 0.4, r * 0.18, r * 0.15, (240, 168, 40));
        }
    }

    private static void HbChicory(HerbCanvas c)
    {
        Tone3 stem = (106, 126, 78), leaf = (88, 128, 66), blue = (118, 158, 240);
        foreach (var (x, y) in ((double, double)[])[(5, 27), (27, 27.5), (9, 25), (23, 25)]) WfLeafShape(c, (16, 32), (x, y), 2.6, leaf);
        var main = WfStem(c, (16, 32), (14, 18), (17, 4), 1.4, stem);
        (double T, double X, double Y)[] twigs = [(0.3, 25.5, 19), (0.45, 6, 15.5), (0.6, 25, 10), (0.75, 9, 6.5)];
        foreach (var (t, x, y) in twigs)
        {
            var p = main(t);
            WfStem(c, p, ((p.X + x) / 2, p.Y - 1), (x, y), 0.9, stem);
            WfLeafShape(c, p, (p.X + (x > 16 ? -2.4 : 2.4), p.Y - 2), 1.2, leaf);
        }
        foreach (var (x, y, r) in ((double, double, double)[])[(25.5, 18.5, 3.5), (6, 15, 3.7), (25, 9.5, 3.7), (9, 6, 3.4), (17, 4, 3.6), (11.5, 20.5, 3)])
        {
            WfRosette(c, x, y, 11, r, 1.5, blue, 0.15, 0.85); // zungenförmig, vorn gestutzt
            for (int i = 0; i < 11; i++)
            {
                double a = 0.15 + i * System.Math.PI * 2 / 11;
                WfDot(c, x + System.Math.Cos(a) * r * 0.85, y + System.Math.Sin(a) * r * 0.72, 0.55, 0.5, WfShade(blue, 16));
            }
            WfDot(c, x, y, 0.75, 0.7, (58, 74, 168));
        }
    }

    private static void HbColtsfoot(HerbCanvas c)
    {
        Tone3 stem = (176, 134, 108), leaf = (92, 146, 78), yellow = (250, 214, 40);
        foreach (var (x, y, r) in ((double, double, double)[])[(5.5, 27, 4.7), (26.5, 26.5, 4.9), (16, 28.5, 4.2)]) // hufförmig, gezähnt, mit weißlichen Adern
        {
            WfDot(c, x, y, r, r * 0.72, leaf);
            foreach (int k in (int[])[-2, -1, 0, 1, 2])
            {
                double a = -System.Math.PI / 2 + k * 0.62;
                WfDot(c, x + System.Math.Cos(a) * r, y + System.Math.Sin(a) * r * 0.74, 0.8, 0.7, leaf);
                c.Line(x, y + r * 0.5, x + System.Math.Cos(a) * r * 0.8, y + System.Math.Sin(a) * r * 0.58, 0.55, WfTone((166, 190, 144), 0));
            }
        }
        foreach (var (x, y, h) in ((double, double, double)[])[(8.5, 13.5, 1), (23, 15, 1), (15.5, 8.5, 1.1)])
        {
            WfStem(c, (16 + (x - 16) * 0.5, 31), (x, y + 9), (x, y + 1), 1.7, stem);
            for (double sy = y + 4; sy < 28; sy += 3.2) // Schuppen am Stängel
                WfDot(c, x + (16 - x) * (sy - y) / 40 + ((int)sy % 2 == 0 ? -0.8 : 0.8), sy, 0.6, 1.1, (146, 92, 86));
            WfRosette(c, x, y, 17, 4.3 * h, 0.95, yellow, 0.1, 0.72); // sehr feine Strahlen
            WfDot(c, x, y, 1.5, 1.2, (232, 164, 20));
        }
    }

    private static void HbFoxglove(HerbCanvas c)
    {
        Tone3 stem = (116, 146, 88), leaf = (98, 142, 82), pink = (208, 84, 156), pale = (240, 206, 224);
        foreach (var (x, y) in ((double, double)[])[(3.5, 24), (28.5, 24.5), (7, 28), (25, 28.5), (10, 21)]) WfLeafShape(c, (16, 31.5), (x, y), 4.2, leaf);
        foreach (var (bx, tx, top, side, n) in ((double, double, double, int, int)[])[(14.5, 11, 1.5, -1, 7), (19, 22.5, 8, 1, 5)])
        {
            var at = WfStem(c, (bx, 32), (bx, 16), (tx, top), 1.3, stem);
            for (int i = 0; i < n; i++) // Glocken hängen alle nach einer Seite, unten die größten
            {
                double t = 0.4 + i * (0.52 / n), s = 1 - i * 0.62 / n;
                var p = at(t);
                foreach (int k in (int[])[1, -1])
                {
                    double w = k == 1 ? side * 3.0 * s : -side * 1.4 * s;
                    WfDot(c, p.X + w * 0.75, p.Y + 0.6, 1.9 * s, 1.35 * s, pink, k * side * 0.5);
                    WfDot(c, p.X + w * 1.35, p.Y + 1.7 * s, 1.15 * s, 0.95 * s, pale);
                    if (k == 1 && s > 0.6) WfDot(c, p.X + w * 1.35, p.Y + 1.8 * s, 0.4, 0.4, (150, 32, 84)); // Tupfen im Schlund
                }
            }
            for (int i = 0; i < 3; i++) WfDot(c, at(0.94 + i * 0.03).X, at(0.94 + i * 0.03).Y, 0.9 - i * 0.2, 0.8, (164, 184, 118)); // grüne Knospen
        }
    }

    private static void HbHorehound(HerbCanvas c)
    {
        Tone3 stem = (206, 210, 192), leaf = (138, 158, 118), white = (244, 244, 234);
        foreach (var (bx, tx, ty) in ((double, double, double)[])[(12, 6, 12), (20, 26, 13), (16, 16, 6)])
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 22), (tx, ty), 1.9, stem);
            foreach (double t in (double[])[0.22, 0.42, 0.62, 0.82, 0.99])
            {
                var p = at(t);
                double s = 1.1 - t * 0.5;
                foreach (int k in (int[])[-1, 1])
                {
                    WfDot(c, p.X + k * 3.3 * s, p.Y + 0.5, 2.3 * s, 1.7 * s, k < 0 ? leaf : WfShade(leaf, 14)); // runzliges rundes Blatt
                    WfDot(c, p.X + k * 3.0 * s, p.Y + 0.1, 0.9 * s, 0.5 * s, WfShade(leaf, 40));
                    WfDot(c, p.X + k * 4.1 * s, p.Y + 1.1, 0.6 * s, 0.4 * s, WfShade(leaf, -28));
                }
                if (t < 0.35) continue;
                foreach (double dx in (double[])[-1.3, 0, 1.3]) WfDot(c, p.X + dx, p.Y - 0.6 - (dx == 0 ? 0.4 : 0), 0.85, 0.75, white); // der dichte Quirl
            }
        }
    }

    private static void HbMarigold(HerbCanvas c)
    {
        Tone3 stem = (128, 164, 80), leaf = (126, 172, 80), orange = (246, 138, 24), deep = (222, 98, 14);
        foreach (var (x, y) in ((double, double)[])[(3.5, 23), (28.5, 22.5), (7, 28), (25, 28), (11, 19.5), (21.5, 19.5)]) WfLeafShape(c, (16, 31), (x, y), 2.8, leaf);
        foreach (var (x, y, r) in ((double, double, double)[])[(8, 14.5, 4.3), (24.5, 13, 4.3), (16, 7, 4.9)])
        {
            WfStem(c, (16 + (x - 16) * 0.25, 32), (x, y + 9), (x, y), 1.5, stem);
            WfRosette(c, x, y, 14, r, 1.6, deep, 0, 0.8); // zwei Kränze: dicht gefüllt
            WfRosette(c, x, y - 0.2, 12, r * 0.76, 1.5, orange, 0.26, 0.8);
            WfDot(c, x, y - 0.1, r * 0.3, r * 0.26, (150, 74, 22));
            WfDot(c, x, y - 0.4, r * 0.16, r * 0.13, (206, 126, 34));
        }
    }

    private static void HbRockrose(HerbCanvas c)
    {
        Tone3 wood = (118, 88, 66), leaf = (82, 114, 74), pink = (232, 138, 184), yellow = (250, 208, 56);
        foreach (var (bx, tx, ty) in ((double, double, double)[])[(15, 5, 18), (15.5, 11, 12), (16.5, 21, 11), (17, 27, 18), (16, 16, 17)])
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 25), (tx, ty), 1.3, wood);
            HbPairs(c, at, 0.35, 0.92, 4, 4.2, 1.7, leaf, 0.6);
        }
        foreach (var (x, y, r) in ((double, double, double)[])[(5.5, 17, 3.6), (11.5, 9.5, 4), (22, 9, 4), (27, 17.5, 3.4), (16.5, 18.5, 3.4)])
        {
            for (int i = 0; i < 5; i++) // fünf breite, knittrige Blätter
            {
                double a = -System.Math.PI / 2 + i * System.Math.PI * 2 / 5, px = x + System.Math.Cos(a) * r * 0.62, py = y + System.Math.Sin(a) * r * 0.54;
                WfDot(c, px, py, r * 0.52, r * 0.46, pink, a);
                c.Line(x, y, px + System.Math.Cos(a) * r * 0.3, py + System.Math.Sin(a) * r * 0.26, 0.5, WfTone(pink, -26));
            }
            WfDot(c, x, y, r * 0.34, r * 0.3, yellow);
            WfDot(c, x + 0.2, y + 0.3, 0.45, 0.4, (222, 142, 28));
        }
    }

    private static void HbRosemary(HerbCanvas c)
    {
        Tone3 wood = (112, 92, 72), needle = (78, 112, 88), pale = (118, 148, 120), bloom = (164, 186, 238);
        int n = 0;
        foreach (var (bx, tx, ty) in ((double, double, double)[])[(12, 3.5, 15), (13.5, 9, 8), (16, 15.5, 4), (18.5, 22, 7), (20, 28.5, 14)])
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 23), (tx, ty), 1.2, wood);
            for (int i = 0; i < 12; i++, n++) // Nadelblätter schräg nach oben, ringsum
            {
                var p = at(0.16 + i * 0.075);
                double l = 2.9 - i * 0.1;
                c.Line(p.X, p.Y, p.X - l, p.Y - l * 0.8, 0.8, WfTone(needle, i % 2 * 10));
                c.Line(p.X, p.Y, p.X + l, p.Y - l * 0.8, 0.8, WfTone(i % 3 == 0 ? pale : needle, 6));
                if (i is < 4 or > 9 || (i + n) % 2 == 0) continue;
                WfDot(c, p.X + (i % 4 < 2 ? -1.3 : 1.3), p.Y - 0.8, 0.9, 0.75, bloom);
            }
            c.Line(tx, ty, tx, ty - 1.8, 0.9, WfTone(pale, 0));
        }
    }

    private static void HbBorage(HerbCanvas c)
    {
        Tone3 stem = (146, 156, 118), leaf = (104, 144, 94), blue = (62, 98, 226), sepal = (122, 82, 96);
        foreach (var (x, y) in ((double, double)[])[(3.5, 25), (28.5, 25), (8, 21), (24.5, 20.5), (16, 24)]) WfLeafShape(c, (16, 32), (x, y), 5.0, leaf);
        foreach (var (bx, mx, tx, ty) in ((double, double, double, double)[])[(15, 9, 5, 13), (17, 23, 27, 11.5), (16, 14, 17, 5)])
        {
            var at = WfStem(c, (bx, 30), (mx, ty + 2), (tx, ty), 1.3, stem);
            for (int i = 0; i < 9; i++) // Borsten
            {
                var p = at(i / 9.0);
                c.Line(p.X - 1.3, p.Y, p.X + 1.3, p.Y, 0.4, WfTone((206, 214, 192), 0));
            }
        }
        foreach (var (x, y, r) in ((double, double, double)[])[(5, 14.5, 3.5), (27, 13, 3.5), (17, 6.5, 3.9), (10.5, 10, 3.1), (22, 17, 3)])
        {
            WfRosette(c, x, y, 5, r * 0.8, 0.9, sepal, 0.94, 0.95); // Kelchzipfel zwischen den Blütenblättern
            WfRosette(c, x, y, 5, r, 2.4, blue, 0.31, 0.95); // der fünfzackige Stern
            WfDot(c, x, y, 1.0, 0.95, (238, 240, 250));
            WfDot(c, x, y + 0.1, 0.5, 0.5, (32, 26, 50)); // schwarzer Kegel der Staubbeutel
        }
        WfDot(c, 13, 5, 0.8, 1.1, (214, 120, 176)); // Knospen sind erst rosa
        WfDot(c, 24, 9.5, 0.8, 1.1, (214, 120, 176));
    }

    private static void HbBellflower(HerbCanvas c)
    {
        Tone3 stem = (104, 142, 76), leaf = (92, 140, 70), bell = (116, 104, 220), pale = (166, 158, 240);
        for (int i = 0; i < 8; i++) WfLeafShape(c, (16, 32), (4 + i * 3.4, 26 + System.Math.Abs(i - 3.5) * 0.9), 1.6, leaf);
        foreach (var (bx, tx, ty, n) in ((double, double, double, int)[])[(14, 8, 8, 4), (18.5, 25, 10, 3), (16, 16.5, 2.5, 5)])
        {
            var at = WfStem(c, (bx, 32), ((bx + tx) / 2, 18), (tx, ty), 1, stem);
            var low = at(0.3);
            WfLeafShape(c, low, (low.X - 3.8, low.Y - 2), 1.2, leaf);
            WfLeafShape(c, low, (low.X + 3.8, low.Y - 3), 1.2, leaf);
            for (int i = 0; i < n; i++)
            {
                int side = (i & 1) == 0 ? 1 : -1;
                var p = at(1 - i * 0.14);
                double x = i == 0 ? p.X : p.X + side * 2.9, y = i == 0 ? p.Y : p.Y - 0.6;
                if (i > 0) c.Line(p.X, p.Y + 1.2, x, y + 1.6, 0.7, WfTone(stem, 6));
                // aufrechte, weit offene Glocke: Becher, fünf Zipfel, helles Inneres
                WfDot(c, x, y + 0.7, 1.75, 1.7, bell);
                foreach (int k in (int[])[-1, 0, 1]) WfLeafShape(c, (x + k * 1.0, y + 0.4), (x + k * 2.6, y - 2.0 + System.Math.Abs(k) * 0.4), 1.6, bell);
                WfDot(c, x, y - 0.7, 1.4, 0.65, pale);
                WfDot(c, x, y - 0.9, 0.4, 0.6, (244, 240, 214));
            }
        }
    }
}
