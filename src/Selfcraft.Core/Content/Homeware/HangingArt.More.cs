using Canvas = Selfcraft.Core.Meshing.Paintings.Canvas;
using Rgb = (double R, double G, double B);

namespace Selfcraft.Core.Content;

/// <summary>Weitere Motive für Wandteppiche (<see cref="Hangings.More"/>), im Stil von HangingArt.Cloth.cs.</summary>
public static partial class HangingArt
{
    private static readonly Rgb Ink = (40, 34, 38), Sage = (112, 142, 84), Rust = (188, 96, 46), Rose = (206, 128, 128), Plum = (92, 52, 92), Slate = (92, 100, 116);

    private static double Sin(double a) => System.Math.Sin(a);
    private static double Cos(double a) => System.Math.Cos(a);

    private static void PaintMore(Canvas c, string key)
    {
        switch (key)
        {
            case "tapestry_hedgehog": Hedgehog(c); break;
            case "tapestry_beehive": Beehive(c); break;
            case "tapestry_butterfly": Butterfly(c); break;
            case "tapestry_mushrooms": ToadstoolRing(c); break;
            case "tapestry_bear": Bear(c); break;
            case "tapestry_hares": Hares(c); break;
            case "tapestry_hunt": Hunt(c); break;
            case "tapestry_village": MountainVillage(c); break;
            case "tapestry_vintage": Vintage(c); break;
            case "tapestry_peacock": Peacock(c); break;
            case "tapestry_lion": LionArms(c); break;
            case "tapestry_mandala": Mandala(c); break;
            case "tapestry_kelim": Kelim(c); break;
            case "tapestry_seasons": Seasons(c); break;
            case "tapestry_swans": Swans(c); break;
            default: Braid(c); break;
        }
    }

    // ---------------- Hilfen ----------------

    /// <summary>Kleine Blüte aus Blättchen um eine Mitte.</summary>
    private static void Bloom(Canvas c, Rgb petal, Rgb heart, double x, double y, double r, int petals = 5, double turn = 0)
    {
        for (int p = 0; p < petals; p++)
        {
            double a = turn + p * 2 * System.Math.PI / petals;
            c.Oval(petal, x + Cos(a) * r, y + Sin(a) * r, r * 0.72, r * 0.6, a * 180 / System.Math.PI);
        }
        c.Oval(heart, x, y, r * 0.55, r * 0.55);
    }

    /// <summary>Blümchen mit Stiel und zwei Blättern, wie sie auf alten Teppichen den Grund füllen.</summary>
    private static void Sprig(Canvas c, Rgb petal, double x, double y, double tall = 4)
    {
        c.Line(Sage, 0.6, x, y, x + 0.3, y - tall);
        Leaf(c, Sage, x - 1, y - tall * 0.35, 1.2, 30);
        Leaf(c, Sage, x + 1.3, y - tall * 0.5, 1.2, -30);
        Bloom(c, petal, Gold, x + 0.3, y - tall - 0.4, 0.95);
    }

    private static void Hill(Canvas c, Rgb col, double x0, double x1, double foot, double top) =>
        c.Area(col, [x0, foot, .. Enumerable.Range(0, 13).SelectMany(i => new[] { x0 + (x1 - x0) * i / 12, foot - (foot - top) * Sin(System.Math.PI * i / 12) }), x1, foot]);

    // ---------------- Ein Block ----------------

    private static void Hedgehog(Canvas c)
    {
        Border(c, 32, 32, (206, 164, 84), Umber, Cream);
        c.Area((150, 108, 54), 5, 23, 5, 19.6, 14, 18.6, 27, 19.4, 27, 23);
        for (int i = 0; i < 13; i++) // Stacheln als Strahlenkranz
        {
            double a = System.Math.PI * (1.02 + i * 0.076);
            c.Area(i % 2 == 0 ? Umber : (64, 42, 32), 17.6 + Cos(a) * 9.6, 18.6 + Sin(a) * 9.4, 17.6 + Cos(a + 0.16) * 5, 18.6 + Sin(a + 0.16) * 5, 17.6 + Cos(a - 0.16) * 5, 18.6 + Sin(a - 0.16) * 5);
        }
        c.Oval(Umber, 17.8, 16, 7.4, 5.4);
        for (int i = 0; i < 14; i++) c.Line(i % 3 == 0 ? Cream : (150, 104, 66), 0.45, 13 + i * 5 % 11, 12.6 + i % 4 * 1.8, 14 + i * 5 % 11, 11.4 + i % 4 * 1.8);
        c.Area((214, 176, 128), 12.6, 13.4, 6, 18.6, 8, 20.2, 13.6, 20.4, 14.4, 16);
        c.Oval(Ink, 6.2, 18.7, 0.8, 0.7);
        c.Oval(Ink, 9.8, 16.8, 0.55, 0.6);
        c.Oval((214, 176, 128), 12.6, 14.2, 1.1, 1.3, 20);
        foreach (double x in (double[])[12.4, 16.4, 20.4]) c.Oval((170, 128, 88), x, 20.8, 1.2, 0.7);
        c.Oval(Crimson, 19.4, 9.4, 1.9, 1.7);  // ein Apfel auf dem Rücken
        c.Oval((206, 96, 74), 18.8, 8.8, 0.5, 0.5);
        c.Line(Umber, 0.4, 19.4, 8, 19.9, 6.8);
        Leaf(c, Sage, 21, 7.2, 1.2, -20);
        Leaf(c, Rust, 7.6, 21.9, 1.5, 12);
        Leaf(c, Crimson, 24.4, 21.8, 1.5, -18);
        Leaf(c, Gold, 14.6, 22.4, 1.3, 40);
    }

    private static void Beehive(Canvas c)
    {
        Border(c, 32, 32, Forest, Umber, Gold);
        c.Area((92, 62, 40), 8, 23, 8, 21, 24, 21, 24, 23); // Bank
        foreach (var (y, w) in new[] { (20.0, 6.6), (17.6, 6.8), (15.2, 6.3), (12.8, 5.2), (10.6, 3.6), (8.8, 1.8) }) // Strohwülste
        {
            c.Oval((166, 118, 52), 16, y + 0.4, w, 1.7);
            c.Oval((228, 186, 92), 16, y - 0.1, w - 0.2, 1.3);
            for (double x = 16 - w + 1; x < 16 + w - 0.6; x += 1.7) c.Line((178, 130, 60), 0.35, x, y - 0.9, x + 0.6, y + 0.8);
        }
        c.Area(Ink, 14.6, 21, 14.8, 18.8, 16, 18, 17.2, 18.8, 17.4, 21);
        foreach (var (x, y, a) in new[] { (8.0, 10.0, 20.0), (24.4, 12.6, -24), (23, 7.8, 10), (10.2, 15.6, -10) }) // Bienen
        {
            c.Oval(Cream, x - 0.6, y - 1.1, 1.3, 0.6, a - 40);
            c.Oval(Cream, x + 0.8, y - 1.1, 1.3, 0.6, a + 40);
            c.Oval(Gold, x, y, 1.6, 0.95, a);
            c.Line(Ink, 0.45, x - 0.3, y - 0.8, x - 0.3, y + 0.8);
            c.Line(Ink, 0.45, x + 0.6, y - 0.7, x + 0.6, y + 0.7);
        }
        Sprig(c, Rose, 6.8, 22.6, 3.6);
        Sprig(c, Cream, 25.4, 22.6, 4.4);
    }

    private static void Butterfly(Canvas c)
    {
        Border(c, 32, 32, Ink, Rust, Cream);
        foreach (int s in (int[])[-1, 1])
        {
            c.Oval(Rust, 16 + s * 5.4, 10.8, 5.4, 4, s * -34);
            c.Oval(Gold, 16 + s * 5.4, 10.8, 3.8, 2.6, s * -34);
            c.Oval(Rust, 16 + s * 4.2, 17.8, 4, 3.2, s * 40);
            c.Oval((236, 200, 120), 16 + s * 4.2, 17.8, 2.7, 1.9, s * 40);
            c.Line(Ink, 0.5, 16 + s * 1, 13.4, 16 + s * 9, 8);
            c.Line(Ink, 0.4, 16 + s * 1, 13.6, 16 + s * 9.6, 11.4);
            c.Line(Ink, 0.4, 16 + s * 1, 15, 16 + s * 7, 19.8);
            c.Oval(Crimson, 16 + s * 7.4, 9.6, 1.3, 1.3);
            c.Oval(Cream, 16 + s * 7.4, 9.6, 0.6, 0.6);
            c.Oval(Navy, 16 + s * 5.4, 18.8, 1, 1);
            for (int i = 0; i < 4; i++) c.Oval(Cream, 16 + s * (10.2 - i * 0.6), 9.4 + i * 1.5, 0.4, 0.4);
            c.Line(Cream, 0.45, 16, 9.6, 16 + s * 1.8, 7, 16 + s * 3, 6.4);
        }
        c.Oval(Cream, 16, 14.4, 0.9, 5.2);
        for (int i = 0; i < 5; i++) c.Line(Umber, 0.5, 15.2, 13 + i * 1.3, 16.8, 13 + i * 1.3);
        c.Oval(Cream, 16, 9.8, 1.1, 1.1);
        foreach (var (x, y) in new[] { (7.4, 21.4), (24.6, 21.4), (16, 21.8) }) Lozenge(c, Gold, x, y, 1);
    }

    private static void ToadstoolRing(Canvas c)
    {
        Border(c, 32, 32, (92, 64, 46), Forest, Cream);
        c.Area((66, 88, 52), 5, 23, 5, 20, 12, 18.6, 20, 19, 27, 20, 27, 23);
        foreach (var (x, y, r, tall) in new[] { (10.6, 13.6, 4.2, 7.0), (22.0, 15.4, 3.4, 5.4), (16.6, 9.8, 5.0, 10.6) })
        {
            c.Area(Cream, x - r * 0.24, y, x + r * 0.24, y, x + r * 0.36, y + tall, x - r * 0.36, y + tall);
            c.Area((206, 184, 140), x + r * 0.06, y, x + r * 0.24, y, x + r * 0.36, y + tall, x + r * 0.1, y + tall);
            c.Oval((206, 184, 140), x, y + tall * 0.34, r * 0.46, 0.6);
            c.Area(Crimson, [x - r, y + 0.6, .. Enumerable.Range(0, 11).SelectMany(i => new[] { x - r * Cos(System.Math.PI * i / 10), y - r * 0.92 * Sin(System.Math.PI * i / 10) }), x + r, y + 0.6]);
            c.Oval((206, 184, 140), x, y + 0.7, r * 0.96, 0.7);
            foreach (var (dx, dy, d) in new[] { (-0.5, -0.3, 0.16), (0.1, -0.62, 0.17), (0.56, -0.26, 0.14), (-0.08, -0.2, 0.12) }) c.Oval(Cream, x + dx * r, y + dy * r, d * r, d * r * 0.8);
        }
        foreach (var (x, y) in new[] { (6.6, 20.8), (26, 21), (14, 21.6), (19.6, 21.8) }) { c.Line(Sage, 0.5, x, y + 1, x - 0.8, y - 1.6); c.Line(Sage, 0.5, x, y + 1, x + 0.9, y - 1.4); }
        c.Oval(Gold, 7.4, 8, 0.7, 0.7);
        c.Oval(Gold, 25, 9, 0.7, 0.7);
    }

    // ---------------- Zwei mal zwei ----------------

    private static void Bear(Canvas c)
    {
        Border(c, 64, 64, Crimson, Umber, Gold);
        c.Area(Forest, 5, 55, 5, 47, 20, 44, 40, 45, 59, 47, 59, 55);
        foreach (var (x, h) in new[] { (9.0, 30.0), (55.0, 28.0), (49.0, 34.0), (15.0, 36.0) }) // Tannen
            for (int i = 0; i < 4; i++) c.Area(i % 2 == 0 ? (52, 84, 54) : (74, 108, 64), x - 2 - i * 1.3, h + 4 + i * 4, x, h - 2 + i * 3.4, x + 2 + i * 1.3, h + 4 + i * 4);
        Rgb fur = (122, 78, 48), dark = (84, 52, 36), nose = (194, 148, 98);
        c.Oval(dark, 25.4, 49, 4.4, 5.6);  // Hinterläufe
        c.Oval(dark, 40.6, 49, 4.4, 5.6);
        c.Oval(fur, 33, 38, 10.4, 13.4);   // aufgerichteter Leib
        c.Oval((158, 108, 68), 33, 40.6, 6, 8.6);
        c.Line(fur, 5, 25, 31, 18.6, 27, 16.4, 21); // Tatzen erhoben
        c.Line(fur, 5, 41, 31, 47.4, 27, 49.6, 21);
        foreach (double x in (double[])[16.2, 49.8])
        {
            c.Oval(dark, x, 19.6, 2.8, 2.6);
            for (int i = -1; i <= 1; i++) c.Area(Cream, x + i * 1.7 - 0.5, 17.6, x + i * 1.7 + 0.5, 17.6, x + i * 2, 14.6);
        }
        foreach (int s in (int[])[-1, 1]) { c.Oval(dark, 33 + s * 6, 13, 2.6, 2.6); c.Oval(nose, 33 + s * 6, 13.2, 1.4, 1.4); }
        c.Oval(fur, 33, 18.4, 7.8, 7);
        c.Oval(nose, 33, 21.4, 3.8, 3);
        c.Area(Ink, 31, 19.4, 35, 19.4, 33, 21.6);
        c.Line(Ink, 0.6, 33, 21.4, 33, 23, 31.2, 23.8);
        c.Line(Ink, 0.6, 33, 23, 34.8, 23.8);
        foreach (int s in (int[])[-1, 1]) { c.Oval(Ink, 33 + s * 3.4, 16.6, 0.9, 0.9); c.Oval(Cream, 33 + s * 3.2, 16.3, 0.3, 0.3); }
        for (int i = 0; i < 9; i++) c.Line(dark, 0.6, 25.6 + i * 1.9, 30 + i % 2 * 1.4, 25.4 + i * 1.9, 32 + i % 2 * 1.4);
        foreach (var (x, y) in new[] { (11.0, 52.0), (20, 53.4), (45, 53.4), (54, 52) }) Sprig(c, Gold, x, y);
        foreach (var (x, y) in new[] { (9.0, 9.0), (55, 9), (24, 8.6), (42, 8.6) }) Lozenge(c, Gold, x, y, 1.4);
    }

    private static void Hares(Canvas c)
    {
        Border(c, 64, 64, (138, 40, 44), Navy, Gold);
        foreach (var (x, y, k) in new[] // Tausend Blumen auf rotem Grund
                 {
                     (9.0, 16.0, 0), (17, 12, 1), (27, 15, 2), (38, 11, 0), (48, 15, 1), (56, 12, 2), (8, 28, 1), (57, 27, 0), (31, 24, 1), (9, 41, 2), (56, 41, 1),
                     (19, 53, 0), (32, 54, 2), (45, 53.4, 1), (9, 53, 1), (56, 54, 0), (33, 41, 0), (21, 22, 0), (45, 23, 2),
                 })
            Sprig(c, k == 0 ? Cream : k == 1 ? (222, 176, 78) : (146, 172, 196), x, y, 3.8);
        Hill(c, (62, 92, 56), 6, 34, 50, 45);
        Hill(c, (62, 92, 56), 30, 59, 50, 45.6);
        foreach (var (x, s, coat) in new[] { (20.0, 1.0, Cream), (45.0, -1.0, (196.0, 160.0, 112.0)) }) // zwei sitzende Hasen, einander zugewandt
        {
            Rgb shade = Mix(coat, Umber, 0.35);
            c.Oval(coat, x - s * 2, 41, 6.6, 6.4);
            c.Oval(shade, x - s * 3, 43.6, 4, 3.4);
            c.Oval(coat, x - s * 2.6, 43, 3.6, 3);
            c.Oval(Cream, x - s * 8.6, 43.6, 1.8, 1.7);
            c.Area(coat, x + s * 1, 36, x + s * 6, 32, x + s * 5.6, 46, x + s * 2, 47);
            c.Line(shade, 1, x + s * 4.4, 40, x + s * 4.8, 47);
            c.Oval(coat, x + s * 5.2, 47.2, 2.4, 1);
            c.Oval(shade, x - s * 1.4, 47.2, 3.4, 1.1);
            c.Oval(coat, x + s * 5.6, 31, 4, 3.4, s * 14);
            c.Line(coat, 2.4, x + s * 4, 29, x + s * 1.6, 21.4);
            c.Line(coat, 2.4, x + s * 5.8, 28.6, x + s * 6, 20.6);
            c.Line(Rose, 0.9, x + s * 3.8, 27.8, x + s * 1.9, 22);
            c.Line(Rose, 0.9, x + s * 5.8, 27.4, x + s * 6, 21.6);
            c.Oval(Ink, x + s * 6.4, 30.4, 0.8, 0.8);
            c.Oval(Rose, x + s * 9.4, 31.6, 0.6, 0.6);
        }
    }

    private static void Peacock(Canvas c)
    {
        Border(c, 64, 64, (36, 36, 48), Forest, Gold);
        for (int ring = 0; ring < 3; ring++) // Rad aus Augenfedern, außen beginnend
        {
            double r = 23 - ring * 5.4;
            int n = 13 - ring * 2;
            for (int i = 0; i < n; i++)
            {
                double a = System.Math.PI * (1.0 + i / (n - 1.0)), x = 32 + Cos(a) * r, y = 37 + Sin(a) * r;
                if (ring == 0) c.Line((60, 104, 84), 0.8, 32, 40, x, y);
                double deg = a * 180 / System.Math.PI;
                c.Oval((58, 112, 92), x, y, 3.6, 2.6, deg);
                c.Oval(Gold, x, y, 2.5, 1.9, deg);
                c.Oval((52, 92, 150), x, y, 1.7, 1.4, deg);
                c.Oval((24, 34, 74), x + Cos(a) * 0.3, y + Sin(a) * 0.3, 0.8, 0.7, deg);
            }
        }
        Rgb blue = (54, 92, 158);
        c.Oval(blue, 32, 42, 5, 7.4);
        c.Oval((86, 130, 186), 31, 40, 2.6, 4.4);
        c.Line(blue, 3.2, 32, 38, 31.6, 30, 32.6, 26);
        c.Oval(blue, 32.8, 24.6, 2.6, 2.2);
        c.Area(Gold, 35, 24, 38, 25.2, 35, 25.8);
        c.Oval(Cream, 33.6, 24.2, 0.8, 0.6);
        c.Oval(Ink, 33.8, 24.2, 0.4, 0.4);
        for (int i = -1; i <= 1; i++) { c.Line(Gold, 0.4, 32.4, 22.8, 32.2 + i * 1.6, 19.4); c.Oval((86, 130, 186), 32.2 + i * 1.6, 19, 0.7, 0.7); }
        c.Line(Gold, 0.8, 30.4, 48.6, 30, 53); c.Line(Gold, 0.8, 33.8, 48.6, 34.4, 53);
        c.Area((74, 60, 44), 5, 55, 5, 53, 59, 53, 59, 55);
        foreach (var (x, p) in new[] { (10.0, Rose), (18, Cream), (46, Cream), (54, Rose) }) Sprig(c, p, x, 53.4, 4.6);
    }

    private static void Mandala(Canvas c)
    {
        Border(c, 64, 64, Plum, Navy, Gold);
        const double x0 = 32, y0 = 30;
        void Star(Rgb col, double r, double inner, int points, double turn = 0) => c.Area(col,
            [.. Enumerable.Range(0, points * 2).SelectMany(i => new[] { x0 + Cos(turn + i * System.Math.PI / points) * (i % 2 == 0 ? r : inner), y0 + Sin(turn + i * System.Math.PI / points) * (i % 2 == 0 ? r : inner) })]);
        c.Oval((70, 38, 72), x0, y0, 22, 22);
        Star(Gold, 22, 14, 16);
        Star(Navy, 20, 13, 16);
        for (int i = 0; i < 16; i++) c.Oval(Cream, x0 + Cos((i + 0.5) * System.Math.PI / 8) * 19.6, y0 + Sin((i + 0.5) * System.Math.PI / 8) * 19.6, 0.8, 0.8);
        Star(Cream, 15.4, 9, 8, System.Math.PI / 8);
        Star(Crimson, 14, 8.4, 8, System.Math.PI / 8);
        Star(Gold, 11.4, 6.4, 8);
        Star(Plum, 10, 5.8, 8);
        for (int i = 0; i < 8; i++) Leaf(c, Cream, x0 + Cos(i * System.Math.PI / 4) * 5, y0 + Sin(i * System.Math.PI / 4) * 5, 2.4, i * 45);
        c.Oval(Gold, x0, y0, 2.8, 2.8);
        c.Oval(Crimson, x0, y0, 1.5, 1.5);
        foreach (var (x, y) in new[] { (9.4, 9.4), (54.6, 9.4), (9.4, 50.6), (54.6, 50.6) }) { Lozenge(c, Gold, x, y, 3.4); Lozenge(c, Navy, x, y, 2.3); Lozenge(c, Cream, x, y, 1); }
    }

    // ---------------- Hoch ----------------

    private static void Vintage(Canvas c)
    {
        Border(c, 32, 64, (222, 206, 170), Plum, Gold);
        c.Line(Umber, 1.2, 9, 55, 9, 9); // Spalier
        c.Line(Umber, 1.2, 23, 55, 23, 9);
        foreach (double y in (double[])[13, 25, 37]) c.Line(Umber, 0.8, 6, y, 26, y);
        double At(double y) => 16 + Sin(y * 0.2) * 5.6;
        for (double y = 9; y < 54; y += 1.4) c.Line((104, 74, 46), 1.5, At(y), y, At(y + 1.4), y + 1.4);
        foreach (var (x, y) in new[] { (10.6, 20.0), (22, 28.4), (10.8, 39.6), (21.6, 14.6) }) // Trauben
            for (int r = 0; r < 4; r++)
            for (int i = 0; i < 4 - r; i++)
            {
                double gx = x + (i - (3 - r) / 2.0) * 2, gy = y + r * 1.7;
                c.Oval((92, 50, 96), gx, gy, 1.15, 1.1);
                c.Oval((152, 104, 156), gx - 0.35, gy - 0.35, 0.35, 0.35);
            }
        foreach (var (x, y, a) in new[] { (14.0, 11.6, 20.0), (9, 16, -30), (24, 23.6, 30), (18, 33, -20), (9, 34.6, 20), (23.4, 39.4, -40), (14, 45.6, 10) }) // Weinblätter
        {
            c.Oval((96, 128, 62), x, y, 2.4, 1.8, a);
            c.Oval((96, 128, 62), x - 1.2, y - 1, 1.4, 1.2);
            c.Oval((96, 128, 62), x + 1.2, y - 1, 1.4, 1.2);
            c.Line((62, 92, 48), 0.4, x, y + 1.8, x, y - 1.6);
        }
        c.Area((150, 102, 58), 10.4, 55, 9, 48.4, 23, 48.4, 21.6, 55); // Korb
        for (int i = 0; i < 3; i++) c.Line(Umber, 0.5, 9.4 + i * 0.3, 50 + i * 1.7, 22.6 - i * 0.3, 50 + i * 1.7);
        for (int i = 0; i < 6; i++) c.Oval(i % 2 == 0 ? (92, 50, 96) : (122, 72, 124), 10.8 + i * 2.1, 47.6 - i % 2 * 0.7, 1.4, 1.3);
    }

    private static void LionArms(Canvas c)
    {
        Border(c, 32, 64, (212, 168, 74), Ink, Cream);
        c.Area(Ink, 7, 12, 25, 12, 25, 34, 22, 41, 16, 46, 10, 41, 7, 34); // Schild
        c.Area(Crimson, 8.4, 13.4, 23.6, 13.4, 23.6, 33.6, 21, 40, 16, 44.2, 11, 40, 8.4, 33.6);
        Rgb gold = (236, 194, 94), deep = (178, 122, 44);
        c.Line(gold, 1.3, 20.6, 34, 23, 28, 21.6, 23, 22.8, 20); // Schweif
        c.Oval(gold, 22.6, 19.2, 1.2, 1.6);
        c.Area(gold, 12, 22, 18.4, 21.4, 20.8, 32, 18.4, 36, 13.6, 33); // steigender Leib
        c.Line(gold, 2.2, 13, 24, 9.8, 22, 9.6, 19.4);
        c.Line(gold, 2.2, 13, 27.4, 9.8, 28.6, 9.4, 26.4);
        c.Line(gold, 2.6, 18.4, 34, 20.6, 38, 18.4, 40);
        c.Line(gold, 2.4, 15, 33, 13, 37, 14, 40.6);
        foreach (var (x, y) in new[] { (9.4, 18.6), (9.2, 25.8), (17.8, 40.6), (13.8, 41.4) }) c.Oval(Cream, x, y, 0.9, 0.7);
        for (int i = 0; i < 10; i++) c.Oval(i % 2 == 0 ? deep : gold, 14.6 + Cos(i * 0.628) * 3.4, 18.6 + Sin(i * 0.628) * 3.4, 1.7, 1.7); // Mähne
        c.Oval(gold, 14, 18.6, 2.6, 2.5);
        c.Oval(Ink, 13, 18, 0.5, 0.5);
        c.Area(Ink, 11.4, 19, 12.4, 18.8, 12, 19.8);
        c.Line(Ink, 0.4, 12, 20.4, 13.6, 20.6);
        c.Area(gold, 11.4, 11, 11, 6.6, 13.4, 8.8, 16, 5.8, 18.6, 8.8, 21, 6.6, 20.6, 11); // Krone
        c.Line(Crimson, 0.7, 11.6, 10, 20.4, 10);
        foreach (double x in (double[])[11, 16, 21]) c.Oval(Cream, x, x == 16 ? 5.8 : 6.6, 0.7, 0.7);
        c.Area(Cream, 6, 49, 10, 47.6, 16, 50, 22, 47.6, 26, 49, 24.6, 52.6, 22, 51.4, 16, 53.6, 10, 51.4, 7.4, 52.6); // Spruchband
        c.Line(Ink, 0.4, 10, 49.4, 16, 51.6, 22, 49.4);
    }

    private static void Braid(Canvas c)
    {
        Border(c, 32, 96, Umber, (212, 168, 74), Crimson);
        // drei Bänder; auf jeder Viertelwelle liegt ein Band abwechselnd unten und oben, erst die unteren, dann die oberen
        const double turn = 0.17, from = 6.5, to = 86.5, quarter = System.Math.PI / 2;
        foreach (bool over in (bool[])[false, true])
            for (int strand = 0; strand < 3; strand++)
            {
                double phase = strand * 2.0944;
                for (int q = 0; q * quarter < to * turn + phase; q++)
                {
                    if (q % 2 == 0 != over) continue;
                    double y0 = System.Math.Max(from, (q * quarter - phase) / turn), y1 = System.Math.Min(to, ((q + 1) * quarter - phase) / turn);
                    if (y1 <= y0) continue;
                    Rgb col = strand == 0 ? Cream : strand == 1 ? (206, 92, 46) : (74, 132, 146);
                    double gap = over ? 1.6 : 0; // der dunkle Rand endet vorher, sonst schnitte er das eigene Band durch
                    Band(strand, Ink, 5.4, y0 + gap, y1 - gap);
                    Band(strand, col, 3.8, y0 - 0.3, y1 + 0.3);
                    Band(strand, Mix(col, Ink, 0.4), 0.7, y0, y1);
                }
            }
        for (int i = 0; i < 6; i++)
        {
            Lozenge(c, Gold, 7.4, 14 + i * 13.4, 1.3);
            Lozenge(c, Gold, 24.6, 14 + i * 13.4, 1.3);
        }

        void Band(int strand, Rgb col, double wide, double y0, double y1)
        {
            for (double y = y0; y < y1; y += 0.5)
            {
                double next = System.Math.Min(y1, y + 0.5);
                c.Line(col, wide, X(y), y, X(next), next);
            }
            double X(double y) => 16 + Sin(y * turn + strand * 2.0944) * 5.6;
        }
    }

    // ---------------- Breit ----------------

    private static void Swans(Canvas c)
    {
        Border(c, 64, 32, (92, 108, 124), Navy, Cream);
        c.Area((58, 82, 108), 5, 23, 5, 17, 59, 17, 59, 23);
        for (int i = 0; i < 10; i++) c.Line((140, 168, 184), 0.5, 7 + i * 5.2, 19 + i % 3 * 1.4, 10 + i * 5.2, 19 + i % 3 * 1.4);
        foreach (int s in (int[])[-1, 1]) // die Hälse bilden ein Herz
        {
            double x = 32 + s * 13;
            c.Oval(Cream, x, 17, 7.4, 3.4);
            c.Area(Cream, x + s * 5, 17, x + s * 10.4, 12.4, x + s * 7, 19);
            c.Oval((206, 206, 206), x + s * 1.4, 16.2, 5, 2, s * -10);
            c.Line((168, 172, 180), 0.5, x - s * 1, 16.8, x + s * 5, 15);
            c.Line((168, 172, 180), 0.5, x, 18, x + s * 5.6, 16.6);
            c.Line(Cream, 2, x - s * 5.4, 16.4, x - s * 8.6, 13.4, x - s * 7.6, 9.4, x - s * 9.8, 7.4, x - s * 11.4, 8.8);
            c.Oval(Cream, x - s * 11.2, 9.2, 1.5, 1.3);
            c.Area(Rust, x - s * 12, 9, x - s * 12.9, 11.4, x - s * 11, 10.4);
            c.Oval(Ink, x - s * 11.6, 8.9, 0.4, 0.4);
        }
        foreach (int s in (int[])[-1, 1]) // Rohrkolben am Rand
            for (int i = 0; i < 3; i++)
            {
                double x = 32 + s * (24.6 - i * 2);
                c.Line(Sage, 0.6, x, 22, x + s * 0.6, 8 + i * 2);
                c.Oval(Umber, x + s * 0.6, 8.6 + i * 2, 0.7, 1.9);
            }
        c.Oval(Rose, 32, 21, 1.6, 0.9); // Seerose
        c.Oval(Cream, 32, 20.6, 0.8, 0.6);
    }

    private static void Kelim(Canvas c)
    {
        Border(c, 64, 32, Crimson, Navy, Cream);
        Rgb[] tones = [Navy, Cream, Rust, (92, 128, 132), Gold];
        for (int k = 0; k < 3; k++) // Stufenrauten
        {
            double cx = 14 + k * 18;
            for (int ring = 0; ring < 5; ring++)
                for (int row = -8; row <= 8; row++)
                {
                    double half = 8.4 - ring * 1.8 - System.Math.Abs(row) / 2 * 2 * 0.95;
                    if (half <= 0) continue;
                    c.Area(tones[(ring + k) % 5], cx - half, 14 + row - 0.5, cx + half, 14 + row - 0.5, cx + half, 14 + row + 0.5, cx - half, 14 + row + 0.5);
                }
        }
        for (int k = 0; k < 4; k++) // Widderhörner in den Zwickeln
        foreach (int s in (int[])[-1, 1])
        {
            double cx = 5 + k * 18, y = 14 + s * 7;
            c.Area(Gold, cx - 1.4, y - 1, cx + 1.4, y - 1, cx + 1.4, y + 1, cx - 1.4, y + 1);
            c.Area(Cream, cx - 0.6, y - 0.6, cx + 0.6, y - 0.6, cx + 0.6, y + 0.6, cx - 0.6, y + 0.6);
        }
        for (double x = 0; x <= 60; x += 4) { Lozenge(c, Cream, x, 26, 1.1); Lozenge(c, Cream, x, 2, 1.1); }
    }

    private static void Seasons(Canvas c)
    {
        Border(c, 128, 32, (214, 200, 160), Forest, Gold);
        Rgb[] back = [(176, 198, 160), (222, 196, 112), (196, 128, 72), (150, 170, 190)], ground = [(104, 142, 76), (122, 146, 62), (150, 96, 48), (228, 228, 222)];
        for (int k = 0; k < 4; k++) // Frühling, Sommer, Herbst, Winter: derselbe Baum
        {
            double x0 = 5 + k * 29.5, x1 = x0 + 29.5, x = (x0 + x1) / 2;
            c.Area(back[k], x0, 5, x1, 5, x1, 23, x0, 23);
            c.Area(ground[k], [x0, 23, x0, 19, .. Enumerable.Range(0, 7).SelectMany(i => new[] { x0 + i * 29.5 / 6, 19 - Sin(System.Math.PI * i / 6) * 1.8 }), x1, 23]);
            c.Line(Umber, 1.6, x, 19, x, 12);
            Branch(c, Umber, x, 13.4, -30, 3.6, 0.9, 1);
            Branch(c, Umber, x, 13.4, 30, 3.6, 0.9, 1);
            if (k < 3)
            {
                Rgb crown = k == 0 ? (222, 168, 174) : k == 1 ? (74, 112, 58) : (206, 110, 44), light = k == 0 ? (242, 210, 208) : k == 1 ? (112, 148, 76) : (230, 164, 66);
                foreach (var (dx, dy, r) in new[] { (-3.6, -4.0, 3.2), (3.6, -4, 3.2), (0, -6, 3.6), (0, -2.8, 2.6) }) c.Oval(crown, x + dx, 13 + dy, r, r * 0.86);
                for (int i = 0; i < 9; i++) c.Oval(light, x - 5 + c.Dice(k * 20 + i) * 10, 5.8 + c.Dice(k * 20 + i, 1) * 6, 0.7, 0.6);
            }
            else
            {
                foreach (var (dx, dy) in new[] { (-3.6, -4.6), (3.4, -4.4), (0.2, -3), (-1.8, -3.4), (2, -3) }) c.Oval(Cream, x + dx, 13 + dy, 1.3, 0.6);
                for (int i = 0; i < 12; i++) c.Oval(Cream, x0 + 1.4 + c.Dice(90 + i) * 26, 6 + c.Dice(90 + i, 1) * 11, 0.45, 0.45);
            }
            if (k == 0) foreach (double dx in (double[])[-9, -5.6, 6, 10]) Sprig(c, dx < 0 ? Gold : Cream, x + dx, 21.6, 2.4);
            if (k == 1) { c.Oval(Gold, x + 10, 8.4, 2.2, 2.2); foreach (double dx in (double[])[-10, -8, -6, 7, 9, 11]) { c.Line(Gold, 0.6, x + dx, 22, x + dx, 17.4); c.Oval((238, 204, 116), x + dx, 17, 0.6, 1.4); } }
            if (k == 2) { foreach (double dx in (double[])[-9, -6.4, 5, 8.6]) Leaf(c, Crimson, x + dx, 20.6 + dx % 2 * 0.4, 1.1, dx * 20); c.Oval(Rust, x + 9.6, 19, 2, 1.6); c.Line(Forest, 0.6, x + 9.6, 17.6, x + 10, 16.4); }
            if (k == 3) { c.Oval(Cream, x + 9, 19, 2, 1.8); c.Oval(Cream, x + 9, 16, 1.4, 1.3); c.Oval(Ink, x + 8.6, 15.8, 0.3, 0.3); c.Oval(Ink, x + 9.5, 15.8, 0.3, 0.3); c.Line(Rust, 0.4, x + 9, 16.3, x + 8, 16.5); }
            if (k > 0) { c.Line(Forest, 1.6, x0, 5, x0, 23); c.Line(Gold, 0.5, x0, 5, x0, 23); }
        }
    }

    private static void MountainVillage(Canvas c)
    {
        Border(c, 96, 64, (150, 180, 196), Navy, Cream);
        c.Oval(Cream, 74, 14, 4, 4);
        foreach (var (x, top, w, col) in new[] { (22.0, 12.0, 20.0, Slate), (70.0, 18.0, 22.0, (110.0, 118.0, 134.0)), (45.0, 9.0, 24.0, (78.0, 88.0, 106.0)) }) // Berge mit Schnee
        {
            double l = System.Math.Max(5, x - w), r = System.Math.Min(91, x + w);
            c.Area(col, l, 40 - (l - (x - w)) * 0.9, x, top, r, 40 - ((x + w) - r) * 0.9, r, 42, l, 42);
            c.Area(Cream, x - 6, top + 8, x, top, x + 6, top + 8, x + 3, top + 6.6, x + 1, top + 10, x - 1.6, top + 6.8, x - 3.6, top + 9.6);
            c.Area(Mix(col, Ink, 0.25), x, top + 9, x + 6, top + 9, x + w * 0.7, 40, x + 2, 40);
        }
        Hill(c, (74, 108, 64), 5, 60, 50, 36);
        Hill(c, (92, 128, 70), 40, 91, 52, 38);
        c.Area((112, 146, 76), 5, 55, 5, 47, 30, 43.6, 60, 46.6, 91, 45, 91, 55);
        for (int i = 0; i < 9; i++) // Tannen am Hang
        {
            double x = 8 + i * 10.3 + c.Dice(i) * 3, y = 41 + c.Dice(i, 1) * 3;
            for (int j = 0; j < 3; j++) c.Area((44, 74, 54), x - 1 - j * 0.8, y - 3 + j * 1.7, x, y - 6.4 + j * 1.7, x + 1 + j * 0.8, y - 3 + j * 1.7);
        }
        foreach (var (x, y, w, roof) in new[] { (20.0, 48.0, 8.0, Crimson), (34.0, 50.4, 7.0, Rust), (62.0, 49.0, 8.0, Rust), (76.0, 51.0, 8.6, Crimson) }) // Häuser
        {
            c.Area(Cream, x - w / 2, y, x + w / 2, y, x + w / 2, y - 5, x - w / 2, y - 5);
            c.Area(roof, x - w / 2 - 1, y - 4.6, x, y - 10, x + w / 2 + 1, y - 4.6);
            c.Line(Umber, 0.6, x - w / 2, y, x - w / 2, y - 4.6, x + w / 2, y - 4.6, x + w / 2, y);
            c.Line(Umber, 0.5, x - w / 2, y - 4.4, x, y, x + w / 2, y - 4.4);
            c.Area(Gold, x - 2.6, y - 1.6, x - 1.2, y - 1.6, x - 1.2, y - 3.2, x - 2.6, y - 3.2);
            c.Area(Umber, x + 0.8, y, x + 2.4, y, x + 2.4, y - 3, x + 0.8, y - 3);
        }
        c.Area(Cream, 45, 50, 51.4, 50, 51.4, 36, 45, 36); // Kirchturm
        c.Area(Mix(Cream, Umber, 0.25), 49.4, 50, 51.4, 50, 51.4, 36, 49.4, 36);
        c.Area(Navy, 44, 36.4, 48.2, 25.6, 52.4, 36.4);
        c.Oval(Gold, 48.2, 40, 1.4, 1.4);
        c.Area(Umber, 47, 50, 49.4, 50, 49.4, 46, 47, 46);
        c.Line(Gold, 0.5, 48.2, 25.6, 48.2, 22.6);
        c.Area((196, 170, 120), 40, 55, 48, 50.6, 50, 50.6, 56, 55); // Weg
        foreach (var (x, y) in new[] { (12.0, 53.6), (28, 54), (68, 54.4), (86, 53.6) }) Sprig(c, x % 4 == 0 ? Gold : Cream, x, y, 2.6);
        foreach (var (x, y) in new[] { (60.0, 14.0), (64, 16.6), (30, 9.6) }) c.Line(Navy, 0.7, x - 1.8, y - 0.8, x, y, x + 1.8, y - 0.8);
    }

    private static void Hunt(Canvas c)
    {
        Border(c, 128, 64, Forest, (138, 44, 40), Gold);
        c.Area((82, 118, 66), 5, 55, 5, 45, 30, 42.6, 64, 44.6, 98, 42, 123, 45, 123, 55);
        foreach (var (x, y, r) in new[] { (12.0, 24.0, 7.0), (46.0, 18.0, 6.6), (82.0, 20.0, 7.4), (117.0, 22.0, 6.4) }) // Bäume im Hintergrund
        {
            c.Line(Umber, 2, x, 45, x, y);
            for (int i = 0; i < 6; i++) c.Oval(i % 2 == 0 ? (96, 128, 58) : (122, 146, 66), x + Cos(i * 1.047) * r * 0.55, y + Sin(i * 1.047) * r * 0.5, r * 0.62, r * 0.54);
            for (int i = 0; i < 5; i++) c.Oval(Rust, x + Cos(i * 1.4 + 1) * r * 0.6, y + Sin(i * 1.4 + 1) * r * 0.5, 0.7, 0.8);
        }
        Rider(26, 37, (150, 96, 58), Crimson);
        Rider(58, 38, Cream, Navy);
        Hound(78, 46);
        Hound(90, 47.6);
        // der Hirsch im Sprung
        Rgb coat = (196, 134, 72), shade = (142, 90, 52), horn = (236, 212, 150);
        c.Line(shade, 1.4, 101, 40, 96.6, 45, 94, 44);
        c.Line(coat, 1.5, 102, 39.6, 98, 46.4);
        c.Line(coat, 1.5, 113, 38, 118, 42.4, 120.4, 40.6);
        c.Line(shade, 1.4, 112, 38.6, 116, 44);
        c.Area(coat, 100, 35, 105, 32.6, 112, 32.6, 115, 34, 113.6, 39.6, 103, 41);
        c.Area(coat, 111, 34, 114, 26.6, 117, 27, 115.6, 36);
        c.Area(coat, 113.4, 28.4, 114.6, 25, 118, 24.8, 121.6, 28, 117, 29);
        c.Oval(Ink, 117, 26.6, 0.5, 0.5);
        c.Area(Cream, 100, 35, 98.4, 33.6, 100.6, 37);
        c.Line(horn, 0.9, 115, 25, 112.4, 20, 113, 15); c.Line(horn, 0.7, 113, 21.6, 110, 18.8); c.Line(horn, 0.7, 112.6, 18.4, 115, 16);
        c.Line(horn, 0.9, 116.6, 24.8, 118.6, 20, 118, 15.4); c.Line(horn, 0.7, 118, 21.4, 120.6, 19);
        foreach (var (x, p) in new[] { (9.0, Cream), (18, Gold), (40, Rose), (46, Cream), (70, Gold), (84, Rose), (100, Cream), (110, Gold), (119, Rose) }) Sprig(c, p, x, 54, 3.6);

        void Rider(double x, double y, Rgb horse, Rgb coatOf)
        {
            Rgb deep = Mix(horse, Ink, 0.35);
            c.Line(deep, 1.6, x - 7, y + 2, x - 11, y + 8, x - 14, y + 8); // Läufe gestreckt
            c.Line(horse, 1.7, x - 6, y + 2, x - 9, y + 10);
            c.Line(horse, 1.7, x + 6, y + 2, x + 11, y + 6, x + 13.6, y + 9);
            c.Line(deep, 1.6, x + 5, y + 2, x + 9, y + 10);
            c.Line(deep, 1.8, x - 8, y - 1, x - 13, y - 1, x - 14.6, y + 3); // Schweif
            c.Oval(horse, x, y, 8.8, 4);
            c.Area(horse, x + 5, y + 1, x + 9, y - 9, x + 12, y - 8.6, x + 9, y + 1.6);
            c.Area(horse, x + 8.6, y - 8.4, x + 10.6, y - 11.4, x + 16, y - 6.6, x + 14, y - 5);
            c.Line(deep, 1.2, x + 8, y - 8.6, x + 5.6, y - 2.6);
            c.Oval(Ink, x + 12, y - 8.4, 0.5, 0.5);
            c.Line(Crimson, 0.6, x + 14.4, y - 6.4, x + 3.4, y - 6);
            c.Area(Gold, x - 4, y - 3.4, x + 2.6, y - 3.8, x + 2, y + 1.6, x - 3.6, y + 1.6); // Decke
            c.Line(Umber, 1.7, x, y - 4, x + 2.4, y + 1, x + 1.6, y + 4.4);
            c.Area(coatOf, x - 2.6, y - 3.4, x + 2.2, y - 3.4, x + 2, y - 10, x - 1.4, y - 10);
            c.Line(coatOf, 1.4, x + 1, y - 9, x + 4, y - 6.4);
            c.Oval((222, 180, 144), x + 0.6, y - 12, 1.8, 1.9);
            c.Area(coatOf == Navy ? Rust : Forest, x - 1.8, y - 12.4, x + 3.4, y - 12.6, x + 0.6, y - 15.4);
            c.Line(Cream, 0.6, x - 0.4, y - 14, x - 3.6, y - 15.6);
            c.Line(Umber, 0.7, x - 5, y - 7, x + 13, y - 15); // Speer
            c.Area(Cream, x + 13, y - 15.8, x + 16.4, y - 16.6, x + 13.4, y - 14.2);
        }

        void Hound(double x, double y)
        {
            c.Line(Cream, 0.9, x - 4, y, x - 7.4, y + 3.4); c.Line(Cream, 0.9, x + 3, y, x + 6.6, y + 2.6);
            c.Line((196, 180, 150), 0.9, x - 3, y, x - 5, y + 4); c.Line((196, 180, 150), 0.9, x + 2, y, x + 4, y + 3.6);
            c.Oval(Cream, x, y - 0.8, 4.8, 1.7);
            c.Oval(Rust, x - 1, y - 1.4, 1.8, 0.9);
            c.Line(Cream, 0.7, x - 4.4, y - 1.4, x - 7.4, y - 3.6);
            c.Oval(Cream, x + 5.4, y - 2.8, 1.9, 1.2, 20);
            c.Oval(Rust, x + 4.4, y - 2.8, 0.7, 1.3, 20);
            c.Oval(Ink, x + 7.2, y - 2.5, 0.4, 0.4);
        }
    }
}
