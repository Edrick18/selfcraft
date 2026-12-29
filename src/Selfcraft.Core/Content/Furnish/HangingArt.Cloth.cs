using Canvas = Selfcraft.Core.Meshing.Paintings.Canvas;
using Rgb = (double R, double G, double B);

namespace Selfcraft.Core.Content;

/// <summary>Die Motive der Wandteppiche: flache Farben, klare Umrisse, ringsum eine Borte.</summary>
public static partial class HangingArt
{
    private static readonly Rgb Cream = (232, 216, 178), Gold = (222, 176, 78), Crimson = (158, 44, 44), Forest = (52, 84, 54), Navy = (38, 54, 92), Umber = (92, 58, 38);

    private static void Leaf(Canvas c, Rgb col, double x, double y, double len, double turn) => c.Oval(col, x, y, len, len * 0.42, turn);

    private static void Fox(Canvas c)
    {
        Border(c, 32, 32, Forest, Crimson, Gold);
        Rgb fur = (214, 112, 46), dark = (132, 62, 34);
        c.Line((92, 122, 64), 0.8, 6, 22, 12, 21, 19, 21.6, 26, 21);
        foreach (var (x, y, a) in new[] { (8.0, 9.0, 30.0), (12, 7.6, -30), (25, 8.6, 20), (7.6, 19.6, 60), (24.6, 19.4, -60) }) Leaf(c, (116, 146, 76), x, y, 1.6, a);
        c.Area(fur, 8.4, 14.4, 14, 12, 20, 12.4, 22.6, 14.2, 20, 17.2, 12, 17); // Leib im Sprung
        c.Line(dark, 1.1, 11, 16.4, 8.6, 18.4, 6.8, 18.2); // Vorderlauf
        c.Line(dark, 1.1, 12.4, 16.8, 10.6, 19.4);
        c.Line(dark, 1.2, 20, 16.4, 23, 18.6, 25.6, 18.6);
        c.Line(fur, 2.6, 21.6, 13.8, 24.6, 11.4, 26, 9);   // Lunte
        c.Oval(Cream, 26.1, 8.6, 1.2, 1.6, 20);
        c.Area(fur, 9.6, 15, 5.6, 14.8, 8.6, 10.8, 9, 8.8, 10.4, 10.2, 12, 9, 12.4, 12); // Kopf
        c.Area(Cream, 5.6, 14.8, 8.4, 13.4, 10.2, 15.2);
        c.Oval((24, 18, 18), 5.8, 14.5, 0.5, 0.5);
        c.Oval((24, 18, 18), 9, 12.3, 0.45, 0.45);
        c.Area(Cream, 11, 16.6, 16, 16.2, 14, 17.4);
    }

    private static void Wreath(Canvas c)
    {
        Border(c, 32, 32, Crimson, Navy, Gold);
        for (int i = 0; i < 26; i++)
        {
            double a = i * System.Math.PI / 13, x = 16 + System.Math.Cos(a) * 7.4, y = 14.2 + System.Math.Sin(a) * 7;
            double turn = a * 180 / System.Math.PI + 90;
            Leaf(c, i % 2 == 0 ? Gold : (238, 204, 116), x + System.Math.Cos(a) * (i % 2 == 0 ? 1.1 : -0.9), y + System.Math.Sin(a) * (i % 2 == 0 ? 1.1 : -0.9), 1.9, turn + (i % 2 == 0 ? 24 : -24));
        }
        for (int i = 0; i < 40; i++)
        {
            double a = i * System.Math.PI / 20;
            c.Line((176, 124, 48), 0.5, 16 + System.Math.Cos(a) * 7.4, 14.2 + System.Math.Sin(a) * 7, 16 + System.Math.Cos(a + 0.16) * 7.4, 14.2 + System.Math.Sin(a + 0.16) * 7);
        }
        c.Area(Cream, 13, 20.4, 16, 21.4, 19, 20.4, 18.4, 23, 16, 21.9, 13.6, 23); // Band
        Lozenge(c, Gold, 16, 14.2, 3);
        Lozenge(c, Navy, 16, 14.2, 1.8);
        Lozenge(c, Cream, 16, 14.2, 0.8);
    }

    private static void Stag(Canvas c)
    {
        Border(c, 64, 64, Forest, Umber, Gold);
        c.Area((74, 108, 64), 5, 55, 5, 46, 18, 43, 34, 45, 48, 42.6, 59, 45, 59, 55);
        foreach (double x in (double[])[11, 53]) // zwei Eichen
        {
            c.Line(Umber, 2.6, x, 48, x, 30);
            c.Line(Umber, 1.4, x, 36, x - 3.4, 30);
            c.Line(Umber, 1.4, x, 34, x + 3.4, 28);
            foreach (var (dx, dy, r) in new[] { (-3.0, 0.0, 4.2), (3, -1, 4.2), (0, -6, 4.8), (-2.6, -10, 3.4), (2.6, -11, 3.4) }) c.Oval((122, 146, 62), x + dx, 26 + dy, r, r * 0.86);
            foreach (var (dx, dy) in new[] { (-3.6, 1.0), (2.6, -2), (-0.6, -7), (2, -11.4), (-3, -9.4), (4.4, 0.8) }) c.Oval(Gold, x + dx, 26 + dy, 0.7, 0.9);
        }
        Rgb coat = (188, 124, 64), shade = (140, 86, 48);
        foreach (double x in (double[])[26.8, 40]) c.Line(shade, 1.9, x, 36, x + 0.6, 44, x, 52);
        c.Area(coat, 22, 31, 27, 28.6, 38, 28.8, 43, 30.6, 44, 36, 38, 38.6, 28, 38.6, 23, 37);
        foreach (double x in (double[])[24.6, 42]) c.Line(coat, 2.1, x, 36, x - 0.4, 44, x, 52);
        foreach (double x in (double[])[24.6, 26.8, 40, 42]) c.Line((48, 34, 30), 1.9, x, 51.4, x, 52.4);
        c.Area(coat, 22, 34, 28, 29, 25.6, 21, 21.4, 20.6, 21, 27);
        c.Area(Cream, 21.4, 35, 23, 34.6, 22.4, 25, 21, 26);
        c.Area(coat, 26, 19.6, 21.6, 17.6, 15.4, 22, 16.6, 24, 22.6, 23.4, 26, 23);
        c.Area(coat, 25.6, 19, 29.4, 17.4, 26.4, 21);
        c.Oval((24, 18, 16), 21.4, 20, 0.6, 0.6);
        c.Oval((36, 26, 24), 16, 22.6, 0.8, 0.8);
        c.Area(Cream, 43, 30.6, 45.4, 30, 44.4, 34);
        Rgb horn = (236, 212, 150);
        foreach (double s in (double[])[-1, 1]) // Geweih
        {
            double x = 24.4 + s * 0.8;
            c.Line(horn, 1.2, x, 18, x + s * 5, 14, x + s * 6.4, 8.6);
            c.Line(horn, 0.9, x + s * 1.6, 16.6, x + s * 1.4, 12.4);
            c.Line(horn, 0.9, x + s * 4.4, 14.4, x + s * 3.2, 9.8);
            c.Line(horn, 0.9, x + s * 5.8, 11.6, x + s * 9, 9.4);
        }
        foreach (var (x, y) in new[] { (33.0, 48.0), (19, 50), (47, 50.4), (36, 52.6), (30, 53) })
        {
            for (int p = 0; p < 5; p++) c.Oval(Cream, x + System.Math.Cos(p * 1.257) * 1.1, y + System.Math.Sin(p * 1.257) * 1.1, 0.7, 0.7);
            c.Oval(Gold, x, y, 0.6, 0.6);
        }
        foreach (var (x, y) in new[] { (33.0, 12.0), (40, 17), (38, 9.4) }) Lozenge(c, Gold, x, y, 1.1);
    }

    private static void TreeOfLife(Canvas c)
    {
        Border(c, 64, 64, Navy, Forest, Gold);
        Rgb bark = (176, 128, 76);
        c.Area(bark, 29, 52, 30.4, 40, 33.6, 40, 35, 52);
        for (int s = -1; s <= 1; s += 2) // Wurzeln als Ranken
        {
            c.Line(bark, 1.8, 32 + s * 2, 50, 32 + s * 8, 53, 32 + s * 15, 50.6, 32 + s * 16, 47.6, 32 + s * 13, 47.4);
            c.Line(bark, 1.3, 32 + s * 2, 51, 32 + s * 5, 54, 32 + s * 9, 54.4);
        }
        void Arm(double side, double y0, double x1, double y1, double x2, double y2, double x3, double y3) =>
            c.Line(bark, 1.7, 32 + side * 0.6, y0, 32 + side * x1, y1, 32 + side * x2, y2, 32 + side * x3, y3);
        for (int s = -1; s <= 1; s += 2)
        {
            Arm(s, 42, 7, 37, 15, 37, 20, 32);
            Arm(s, 38, 6, 30, 13, 27, 18, 20);
            Arm(s, 34, 3, 24, 8, 18, 9, 12);
            foreach (var (x, y, a) in new[]
                     {
                         (20.0, 31.0, 40.0), (17, 34, -20), (12, 39, 10), (22, 34, 70), (15, 24, -40), (19, 19, 50), (15, 29, 30), (9.6, 25.6, -30), (10, 11, 60), (6.6, 14.4, -40), (10.6, 16, 20),
                         (5, 22, -50), (4, 30, 30), (21.6, 23, 80),
                     })
            {
                Leaf(c, (110, 158, 88), 32 + s * x, y, 2.4, s * a);
                c.Line((62, 104, 62), 0.4, 32 + s * (x - 1.4), y, 32 + s * (x + 1.4), y);
            }
            foreach (var (x, y) in new[] { (17.6, 39.0), (8, 33), (14, 21), (3.4, 18), (21, 27.6) }) { c.Oval(Crimson, 32 + s * x, y, 1.5, 1.5); c.Oval((226, 128, 96), 32 + s * x - 0.5, y - 0.5, 0.45, 0.45); }
            // Vogel, dem Stamm zugewandt
            double bx = 32 + s * 12;
            c.Oval(Gold, bx, 45, 3.2, 1.9, s * -18);
            c.Oval(Gold, bx - s * 3, 43, 1.4, 1.3);
            c.Area(Crimson, bx - s * 4.2, 42.7, bx - s * 6, 43.5, bx - s * 4.2, 43.8);
            c.Area((236, 206, 130), bx + s * 2, 44.6, bx + s * 7, 46.6, bx + s * 2.4, 46.6);
            c.Oval(Navy, bx - s * 3.2, 42.8, 0.35, 0.35);
            c.Line(Crimson, 0.6, bx, 46.6, bx, 48.4);
        }
        c.Line(bark, 1.7, 32, 40, 32, 12);
        Leaf(c, (110, 158, 88), 32, 10, 2.6, 90);
        foreach (var (x, y) in new[] { (32.0, 24.0), (32, 33) }) { c.Oval(Crimson, x, y, 1.5, 1.5); c.Oval((226, 128, 96), x - 0.5, y - 0.5, 0.45, 0.45); }
    }

    private static void SunAndMoon(Canvas c)
    {
        Border(c, 64, 64, Navy, Crimson, Gold);
        const double x0 = 32, y0 = 30;
        c.Oval(Gold, x0, y0, 21.4, 21.4);
        c.Oval((26, 38, 70), x0, y0, 20.4, 20.4);
        for (int i = 0; i < 12; i++) // Sterne auf dem Ring
        {
            double a = i * System.Math.PI / 6;
            Lozenge(c, i % 3 == 0 ? Cream : Gold, x0 + System.Math.Cos(a) * 17.4, y0 + System.Math.Sin(a) * 17.4, i % 3 == 0 ? 1.9 : 1.2);
        }
        for (int i = 0; i < 16; i++) // Strahlen
        {
            double a = i * System.Math.PI / 8, r = i % 2 == 0 ? 14 : 11.6, w = 0.17;
            c.Area(i % 2 == 0 ? (236, 142, 58) : Gold, x0 + System.Math.Cos(a) * r, y0 + System.Math.Sin(a) * r,
                x0 + System.Math.Cos(a + w) * 8, y0 + System.Math.Sin(a + w) * 8, x0 + System.Math.Cos(a - w) * 8, y0 + System.Math.Sin(a - w) * 8);
        }
        c.Oval(Gold, x0, y0, 8.4, 8.4);
        c.Oval((238, 200, 104), x0, y0, 7.4, 7.4);
        c.Oval((214, 222, 232), x0 + 1.8, y0, 6.4, 7);   // der Mond schiebt sich davor
        c.Oval((238, 200, 104), x0 - 1.4, y0, 6.2, 6.8);
        c.Line(Umber, 0.7, x0 - 5, y0 - 1.6, x0 - 3.8, y0 - 2.1, x0 - 2.6, y0 - 1.6);
        c.Line(Umber, 0.7, x0 - 0.4, y0 - 1.6, x0 + 0.8, y0 - 2.1, x0 + 2, y0 - 1.6);
        c.Line(Umber, 0.6, x0 - 1.7, y0 - 1, x0 - 2.1, y0 + 1.4, x0 - 1.2, y0 + 1.5);
        c.Line(Crimson, 0.8, x0 - 3.6, y0 + 3.2, x0 - 1.6, y0 + 4, x0 + 0.6, y0 + 3.2);
        foreach (var (x, y) in new[] { (9.0, 9.0), (55, 9), (9, 51), (55, 51) }) { Lozenge(c, Cream, x, y, 2.4); Lozenge(c, Crimson, x, y, 1.2); }
    }

    private static void Ship(Canvas c)
    {
        Border(c, 96, 64, (170, 196, 196), Navy, Cream);
        c.Glow(76, 15, 10, (250, 226, 150), 0.7);
        c.Oval(Gold, 76, 15, 5, 5);
        for (int i = 0; i < 12; i++) { double a = i * System.Math.PI / 6; c.Line(Gold, 0.8, 76 + System.Math.Cos(a) * 6, 15 + System.Math.Sin(a) * 6, 76 + System.Math.Cos(a) * 8.6, 15 + System.Math.Sin(a) * 8.6); }
        for (int s = 0; s < 8; s++) // Segel in Bahnen
        {
            double x = 30 + s * 4;
            c.Area(s % 2 == 0 ? Crimson : Cream, x, 13 + System.Math.Abs(s - 3.5) * 0.3, x + 4, 13 + System.Math.Abs(s - 2.5) * 0.3, x + 4.6 - (s - 3.5) * 0.12, 34 + (3.5 - System.Math.Abs(s - 3)) * 0.5,
                x + 0.6 - (s - 3.5) * 0.12, 34 + (3.5 - System.Math.Abs(s - 4)) * 0.5);
        }
        c.Line(Umber, 1.5, 28.4, 13, 63.6, 13);
        c.Line(Umber, 1.8, 46, 9, 46, 42);
        c.Area(Gold, 46, 7.6, 54, 9.4, 46, 11.2);
        c.Line(Umber, 0.5, 29, 13.6, 24, 38);
        c.Line(Umber, 0.5, 63, 13.6, 70, 38);
        Rgb hull = (126, 78, 44);
        c.Area(hull, 17, 36, 24, 39.6, 46, 41, 68, 39.6, 75, 35, 70, 46.6, 60, 49.6, 32, 49.6, 22, 46.6);
        c.Line((174, 120, 66), 0.8, 20, 39.4, 32, 42.6, 46, 43.4, 60, 42.6, 72.6, 38.6);
        c.Line((78, 46, 30), 0.7, 21.6, 43.4, 32, 46, 60, 46, 70.6, 42.8);
        c.Line(hull, 2.2, 18, 37, 14.6, 30, 16.4, 26, 19.4, 26.6); // Drachenkopf
        c.Area(hull, 18, 24.4, 22.6, 27, 18.4, 28.6);
        c.Oval(Gold, 18.4, 26.4, 0.6, 0.6);
        c.Line(hull, 2, 74, 36, 77.6, 30.4, 75.6, 27, 73, 28.4);
        for (int i = 0; i < 8; i++) // Schilde an der Bordwand
        {
            double x = 27 + i * 5.4, y = 40.6 + (3.5 - System.Math.Abs(i - 3.5)) * 0.35;
            c.Oval(i % 2 == 0 ? Navy : Gold, x, y, 2.3, 2.3);
            c.Oval(i % 2 == 0 ? Cream : Crimson, x, y, 1.1, 1.1);
        }
        for (int i = 0; i < 6; i++) c.Line(Umber, 0.5, 30 + i * 6, 44.6, 27 + i * 6, 52);
        for (int row = 0; row < 3; row++) // Wellen
        for (int i = -1; i < 14; i++)
        {
            double x = 6 + i * 7 + row % 2 * 3.5, y = 48.6 + row * 2.7;
            c.Oval(row switch { 0 => (76, 118, 140), 1 => (54, 92, 122), _ => Navy }, x, y + 2, 4.4, 2.6);
            c.Line(Cream, 0.5, x - 3, y + 0.4, x - 1, y - 0.5, x + 1.4, y - 0.2, x + 2.6, y + 0.9);
        }
        c.Area(Navy, 0, 56, 96, 56, 96, 61, 0, 61);
        c.Area(Navy, 0, 40, 4, 40, 4, 64, 0, 64);
        c.Area(Navy, 92, 40, 96, 40, 96, 64, 92, 64);
        for (int x = 4; x < 95; x += 4) Lozenge(c, Cream, x, 58, 1.1);
        for (int y = 42; y < 56; y += 4) { Lozenge(c, Cream, 2, y, 1.1); Lozenge(c, Cream, 94, y, 1.1); }
        foreach (var (x, y) in new[] { (14.0, 14.0), (20, 18), (84, 26) }) c.Line(Navy, 0.8, x - 2.2, y - 1, x, y, x + 2.2, y - 1);
    }

    private static void RoseVine(Canvas c)
    {
        Border(c, 32, 96, (228, 200, 130), Forest, Cream);
        Rgb stem = (74, 104, 56);
        double At(double y) => 16 + System.Math.Sin(y * 0.115) * 5;
        for (double y = 10; y < 84; y += 1.5) c.Line(stem, 1.6, At(y), y, At(y + 1.5), y + 1.5);
        for (int i = 0; i < 12; i++)
        {
            double y = 14 + i * 6, x = At(y), s = i % 2 == 0 ? 1 : -1;
            c.Line(stem, 0.7, x, y, x + s * 3.4, y - 2);
            Leaf(c, (96, 134, 66), x + s * 5, y - 2.6, 2.4, s * -24);
            c.Line((58, 88, 48), 0.4, x + s * 3.2, y - 2, x + s * 6.6, y - 3.2);
            c.Area(stem, x - s * 0.6, y + 2, x - s * 2, y + 1.4, x - s * 0.6, y + 3);
        }
        foreach (var (y, s, r) in new[] { (24.0, -1.0, 3.6), (47, 1, 4), (69, -1, 3.8), (10.6, 0, 3.4) })
        {
            double x = At(y) + s * 5.4;
            c.Line(stem, 0.9, At(y + 3), y + 3, x, y);
            for (int p = 0; p < 6; p++) c.Oval(p % 2 == 0 ? Crimson : (184, 62, 58), x + System.Math.Cos(p * 1.047) * r * 0.55, y + System.Math.Sin(p * 1.047) * r * 0.55, r * 0.56, r * 0.5);
            c.Oval((206, 92, 80), x, y, r * 0.5, r * 0.5);
            c.Line((118, 28, 34), 0.5, x - r * 0.24, y, x, y - r * 0.24, x + r * 0.24, y + 0.1, x, y + r * 0.26);
        }
    }

    private static void Cranes(Canvas c)
    {
        Border(c, 128, 32, (214, 142, 74), Navy, Cream);
        c.Oval(Crimson, 104, 14, 6.4, 6.4);
        foreach (var (x, y, w) in new[] { (22.0, 19.0, 12.0), (60, 20.6, 15), (96, 19.4, 13) }) { c.Oval((232, 178, 112), x, y, w, 1.5); c.Oval((240, 196, 136), x + 4, y - 1.4, w * 0.6, 1); }
        for (int i = 0; i < 6; i++)
        {
            double x = 14 + i * 14.6, y = 11.6 + (i % 2 == 0 ? 2.6 : -1.2) + (i == 3 ? 1.4 : 0);
            bool up = i % 2 == 0;
            c.Line(Cream, 1.2, x + 3, y, x + 7, y - 0.6);
            c.Area(Crimson, x + 6.4, y - 1.3, x + 8, y - 1, x + 6.8, y - 0.2);
            c.Line((50, 48, 56), 0.6, x + 7.6, y - 0.6, x + 10, y - 0.2); // Schnabel
            c.Oval(Cream, x, y, 3.4, 1.4);
            c.Line((50, 48, 56), 0.6, x - 3, y + 0.2, x - 7.4, y + 1); // Beine
            double t = up ? -6 : 6;
            c.Area(Cream, x + 1.6, y, x - 1.6, y, x - 5, y + t, x - 1.8, y + t * 0.9);
            c.Area((52, 52, 64), x - 3.2, y + t * 0.62, x - 1.8, y + t * 0.9, x - 5, y + t, x - 5.2, y + t * 0.72);
        }
    }

    private static void Fishes(Canvas c)
    {
        Border(c, 64, 32, (72, 124, 118), Navy, Gold);
        for (int i = 0; i < 9; i++) // Wasserpflanzen
        {
            double x = 8 + i * 6.1, h = 5 + i * 37 % 6;
            c.Line((42, 84, 66), 1, x, 23, x + 1, 23 - h * 0.5, x - 0.4, 23 - h);
            Leaf(c, (58, 104, 74), x + 1.4, 23 - h * 0.6, 1.4, 40);
        }
        foreach (var (x, y, s, body, fin) in new[] { (22.0, 11.6, 1.0, Gold, Crimson), (43.0, 16.4, -1.0, Cream, (206.0, 120.0, 60.0)) })
        {
            c.Area(fin, x - s * 6, y, x - s * 11, y - 3.6, x - s * 9.4, y, x - s * 11, y + 3.6);
            c.Area(fin, x - s * 2, y - 3, x + s * 2.4, y - 5.4, x + s * 3, y - 2.6);
            c.Oval(body, x, y, 7.4, 3.6);
            for (int i = 0; i < 4; i++) c.Line(fin, 0.5, x - s * (i * 2 - 1.6), y - 2.2, x - s * (i * 2 - 0.8), y, x - s * (i * 2 - 1.6), y + 2.2);
            c.Line(Navy, 0.5, x + s * 3.6, y - 2.6, x + s * 3, y, x + s * 3.6, y + 2.6);
            c.Oval(Navy, x + s * 5.2, y - 0.6, 0.7, 0.7);
            c.Line(Navy, 0.45, x + s * 6.4, y + 1, x + s * 7.2, y + 0.6);
        }
        foreach (var (x, y) in new[] { (32.0, 9.0), (33.6, 7), (52.6, 12), (54, 9.6), (11, 9) }) c.Oval((160, 200, 190), x, y, 0.8, 0.8);
    }
}
