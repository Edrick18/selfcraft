using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Canvas = Selfcraft.Core.Meshing.Paintings.Canvas;
using Rgb = (double R, double G, double B);

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Bilder der gewebten Teppiche (<see cref="Carpets"/>), je Teppich eines über alle Zellen: ringsum eine Bordüre, innen das Motiv, an den Schmalseiten
/// Fransen. Dazu die Felder von Rautenteppich und Läufer. Eine Einheit ist ein Texel, 32 je Block.
/// </summary>
public static class CarpetArt
{
    private static readonly Lazy<Rgb[]>[] Done = [.. Carpets.All.Select((d, i) => new Lazy<Rgb[]>(() => Paint(d, i)))];

    private static readonly Rgb Wool = (214, 202, 172), Night = (44, 40, 44);

    private static Rgb Mix(Rgb a, Rgb b, double t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>Ein Pixel der Kachel <paramref name="tile"/> (unter den Teppichen gezählt).</summary>
    public static (byte R, byte G, byte B, byte A) Texel(int tile, int x, int y)
    {
        int i = Carpets.All.Length - 1;
        while (Carpets.All[i].Tile > tile) i--;
        var d = Carpets.All[i];
        int cell = tile - d.Tile;
        return Knot(Done[i].Value[(cell / d.Wide * 32 + y) * d.Wide * 32 + cell % d.Wide * 32 + x], 9700 + i, cell * 32 + x, y);
    }

    /// <summary>Ein Knoten: feine Rippen, jeder Faden etwas anders gefärbt, alle paar Reihen eine neue Färbung des Garns.</summary>
    private static (byte, byte, byte, byte) Knot(Rgb yarn, int seed, int x, int y)
    {
        double k = 1 + ((x + y) % 2 == 0 ? 0.04 : -0.04) + (y % 2 == 0 ? 0.03 : -0.03) + (Hashing.Unit(seed, x, y, 5) - 0.5) * 0.13
            + (Hashing.Unit(seed, x / 2, y, 6) - 0.5) * 0.06 + (Hashing.Unit(seed, 0, y / 3, 7) - 0.5) * 0.08;
        return (B(yarn.R * k), B(yarn.G * k), B(yarn.B * k), 255);

        static byte B(double v) => (byte)System.Math.Clamp(v, 0, 255);
    }

    // ---------------- Rautenteppich und Läufer ----------------

    /// <summary>Feld des Rautenteppichs: ineinander liegende Rauten über einen ganzen Block, an den Ecken die halben der Nachbarn.</summary>
    public static (byte, byte, byte, byte) Diamond(Dye d, int x, int y)
    {
        var (ground, deep, light, second) = Tones(d);
        int dx = System.Math.Abs(2 * x - 31), dy = System.Math.Abs(2 * y - 31), r = (dx + dy) / 2; // 0 in der Mitte, 31 in den Ecken
        var yarn = r switch
        {
            <= 1 => light,
            <= 4 => second,
            <= 5 => deep,
            <= 9 => ground,
            <= 11 => light,
            <= 14 => deep,
            <= 16 => second, // die Raute stößt an die Mitte der Blockkanten
            <= 18 => deep,
            <= 21 => light,
            <= 26 => ground,
            <= 27 => deep,
            <= 30 => second,
            _ => light,
        };
        return Knot(yarn, 9760 + (int)d, x, y);
    }

    /// <summary>Läufer: die Bahn liegt längs Y und passt oben und unten an sich selbst; die Spalten 4 bis 27 sind zu sehen.</summary>
    public static (byte, byte, byte, byte) Runner(Dye d, int x, int y)
    {
        var (ground, deep, light, second) = Tones(d);
        int side = System.Math.Min(x, 31 - x) - 4; // 0 außen
        var yarn = ground;
        if (side <= 0) yarn = deep;
        else if (side == 1) yarn = light;
        else if (side <= 4) yarn = side == 3 && y % 4 < 2 ? light : (y / 2 + side) % 4 == 0 ? second : deep; // Band aus Zähnen
        else if (side == 5) yarn = light;
        else
        {
            int dx = System.Math.Abs(2 * x - 31) / 2, dy = System.Math.Abs(2 * (y % 16) - 15) / 2, r = dx + dy; // Rautenkette in der Mitte
            if (r <= 1) yarn = light;
            else if (r <= 3) yarn = second;
            else if (r == 4) yarn = deep;
            else if (r == 7) yarn = light;
        }
        return Knot(yarn, 9780 + (int)d, x, y);
    }

    private static (Rgb Ground, Rgb Deep, Rgb Light, Rgb Second) Tones(Dye d)
    {
        Rgb ground = Dyes.Rgb(d), deep = Mix(ground, Night, 0.55), light = d == Dye.White ? (120, 84, 62) : Wool;
        Rgb second = d switch
        {
            Dye.White => (150, 78, 64), Dye.Red => (196, 160, 92), Dye.Blue => (186, 148, 92), Dye.Yellow => (138, 72, 54), Dye.Green => (194, 166, 100), Dye.Orange => (74, 82, 104),
            Dye.Purple => (194, 158, 104), Dye.Brown => (186, 132, 80), Dye.Black => (152, 74, 58), _ => (84, 98, 126),
        };
        return (ground, d == Dye.White ? (132, 120, 100) : deep, light, second);
    }

    // ---------------- Bildteppiche ----------------

    /// <summary>Farben eines Teppichs: Grund, dunkle Kante, helles Garn, Muster, dritte Farbe.</summary>
    private sealed record Look(Rgb Ground, Rgb Deep, Rgb Light, Rgb Figure, Rgb Third);

    private static Look LookOf(CarpetDef d)
    {
        Rgb ground = d.Key.EndsWith("turquoise") ? (58, 122, 120) : HomeIds.ClothRgb(d.Ground), figure = HomeIds.ClothRgb(d.Figure);
        if (d.Key == "carpet_small_turquoise") figure = (36, 74, 104);
        Rgb third = d.Key switch
        {
            "carpet_small_black" => (164, 72, 58), "carpet_small_blue" => (196, 158, 92), "carpet_small_brown" => (148, 72, 60), "carpet_small_purple" => (188, 108, 128),
            "carpet_small_red" => (62, 92, 66), "carpet_small_turquoise" => (212, 176, 100), "carpet_small_green" => (196, 158, 92), "carpet_small_orange" => (120, 48, 44),
            "carpet_medium_black" => (206, 168, 96), "carpet_medium_blue" => (150, 72, 60), "carpet_medium_turquoise" => (150, 72, 60), "carpet_medium_red" => (206, 168, 96),
            "carpet_large_red" => (52, 72, 112), "carpet_large_blue" => (164, 72, 60), _ => (206, 176, 104),
        };
        return new(ground, Mix(ground, Night, 0.6), Wool, figure, third);
    }

    private static double Sin(double a) => System.Math.Sin(a);
    private static double Cos(double a) => System.Math.Cos(a);

    private static Rgb[] Paint(CarpetDef d, int no)
    {
        int w = d.Wide * 32, h = d.Deep * 32;
        var c = new Canvas(w, 9700 + no, h);
        var l = LookOf(d);
        Frame(c, w, h, l, no);
        double cx = w / 2.0, cy = h / 2.0;
        switch (d.Key)
        {
            case "carpet_small_black": // Stern aus Blättern, vier Blüten in den Ecken
                for (int i = 0; i < 8; i++) c.Oval(i % 2 == 0 ? l.Light : l.Third, cx + Cos(i * 0.785) * 4, cy + Sin(i * 0.785) * 4, 3, 1.3, i * 45);
                Flower(c, l.Third, l.Light, cx, cy, 1.6);
                foreach (var (x, y) in Corners(cx, cy, 6.6, 6.6)) Flower(c, l.Light, l.Third, x, y, 1.2);
                break;
            case "carpet_small_blue": // achteckiger Brunnen mit Wellenringen
                Ngon(c, l.Light, cx, cy, 8.4, 8, 0.39);
                Ngon(c, l.Deep, cx, cy, 7.4, 8, 0.39);
                Ngon(c, l.Ground, cx, cy, 6.2, 8, 0.39);
                Ngon(c, l.Third, cx, cy, 4.4, 8, 0.39);
                Ngon(c, l.Light, cx, cy, 3.2, 8, 0.39);
                Ngon(c, l.Deep, cx, cy, 1.8, 4);
                foreach (var (x, y) in Corners(cx, cy, 7.6, 7.6)) Lozenge(c, l.Third, x, y, 1.1);
                break;
            case "carpet_small_brown": // Tatze
                c.Oval(l.Figure, cx, cy + 2.4, 4.2, 3.4);
                foreach (var (x, y, a) in new[] { (-5.0, -1.0, -24.0), (-1.9, -3.8, -8.0), (1.9, -3.8, 8.0), (5.0, -1.0, 24.0) }) { c.Oval(l.Figure, cx + x, cy + y, 1.4, 1.9, a); c.Line(l.Light, 0.8, cx + x * 1.1, cy + y - 2.2, cx + x * 1.24, cy + y - 3.6); }
                c.Oval(l.Third, cx, cy + 2.6, 2.4, 1.8);
                break;
            case "carpet_small_purple": // vier Disteln, Spitzen nach außen
                for (int i = 0; i < 4; i++)
                {
                    double a = i * System.Math.PI / 2, x = cx + Cos(a) * 5.4, y = cy + Sin(a) * 5.4;
                    c.Line(l.Figure, 1, cx, cy, x, y);
                    for (int k = -2; k <= 2; k++) c.Line(l.Third, 0.9, x, y, x + Cos(a + k * 0.36) * 3.2, y + Sin(a + k * 0.36) * 3.2);
                    c.Oval(l.Figure, x, y, 1.7, 1.7);
                    double b = a + System.Math.PI / 4;
                    c.Oval(l.Light, cx + Cos(b) * 4.4, cy + Sin(b) * 4.4, 2.2, 0.8, b * 180 / System.Math.PI);
                }
                Lozenge(c, l.Light, cx, cy, 1.8);
                break;
            case "carpet_small_red": // Granatapfel, aufgeplatzt
                c.Oval(l.Third, cx - 6, cy + 4, 2.8, 1.1, 40); c.Oval(l.Third, cx + 6, cy + 4, 2.8, 1.1, -40);
                c.Oval(l.Third, cx - 6, cy - 3, 2.4, 1, -40); c.Oval(l.Third, cx + 6, cy - 3, 2.4, 1, 40);
                c.Oval(l.Figure, cx, cy + 0.6, 5.2, 5.4);
                c.Area(l.Figure, cx - 2.4, cy - 7.4, cx - 1, cy - 4, cx + 1, cy - 4, cx + 2.4, cy - 7.4, cx, cy - 5.8);
                c.Oval(l.Deep, cx, cy + 1, 2.7, 3.8);
                for (int i = 0; i < 9; i++) c.Oval(i % 2 == 0 ? l.Light : l.Ground, cx - 1.4 + i % 3 * 1.4, cy - 1 + i / 3 * 1.9, 0.75, 0.75);
                break;
            case "carpet_small_turquoise": // drei Wellenkämme
                for (int row = 0; row < 3; row++)
                    for (double x = 9; x < 23.5; x += 0.5)
                    {
                        double y = cy - 5 + row * 5 + Sin(x * 0.86 + row * 1.3) * 1.5;
                        c.Oval(l.Figure, x, y + 1.3, 0.8, 1.6);
                        c.Oval(l.Light, x, y, 0.7, 0.6);
                    }
                foreach (double x in (double[])[11, 16, 21]) c.Oval(l.Third, x, cy + 7.4, 0.8, 0.6);
                break;
            case "carpet_small_green": // Klee
                for (int i = 0; i < 4; i++)
                {
                    double a = i * System.Math.PI / 2 + System.Math.PI / 4, x = cx + Cos(a) * 4, y = cy + Sin(a) * 4;
                    foreach (double s in (double[])[-1, 1]) c.Oval(l.Light, x + Cos(a + s * 0.9) * 1.7, y + Sin(a + s * 0.9) * 1.7, 2.3, 2.1);
                    c.Line(l.Deep, 0.6, cx, cy, x + Cos(a) * 2.2, y + Sin(a) * 2.2);
                }
                for (int i = 0; i < 4; i++) Lozenge(c, l.Third, cx + Cos(i * 1.571) * 7.2, cy + Sin(i * 1.571) * 7.2, 1.2);
                Lozenge(c, l.Third, cx, cy, 1.4);
                break;
            case "carpet_small_orange": // Sonnenrad
                for (int i = 0; i < 12; i++)
                {
                    double a = i * System.Math.PI / 6;
                    c.Area(i % 2 == 0 ? l.Light : l.Third, cx + Cos(a) * 8.6, cy + Sin(a) * 8.6, cx + Cos(a + 0.24) * 4, cy + Sin(a + 0.24) * 4, cx + Cos(a - 0.24) * 4, cy + Sin(a - 0.24) * 4);
                }
                c.Oval(l.Deep, cx, cy, 4.6, 4.6);
                c.Oval(l.Light, cx, cy, 3.8, 3.8);
                c.Oval(l.Third, cx, cy, 2.2, 2.2);
                c.Oval(l.Light, cx, cy, 0.9, 0.9);
                break;
            case "carpet_medium_black":
                foreach (double x in (double[])[cx - 12, cx + 12])
                {
                    Star(c, l.Third, x, cy, 8.6, 5, 8, 0.39);
                    Star(c, l.Figure, x, cy, 7.2, 4.2, 8, 0.39);
                    Star(c, l.Light, x, cy, 4, 2, 8);
                    Lozenge(c, l.Deep, x, cy, 1.2);
                }
                Column(c, l, cx, cy, 7);
                foreach (double x in (double[])[cx - 22.6, cx + 22.6]) Column(c, l, x, cy, 5);
                break;
            case "carpet_medium_blue": // zwei Teiche mit Fisch
                foreach (double s in (double[])[-1, 1])
                {
                    double x = cx + s * 12.4;
                    c.Oval(l.Light, x, cy, 10, 7.4); c.Oval(l.Deep, x, cy, 9.2, 6.6); c.Oval(Mix(l.Ground, l.Light, 0.35), x, cy, 8.2, 5.7);
                    c.Oval(l.Figure, x + s * 0.6, cy, 4, 1.9);
                    c.Area(l.Figure, x - s * 2.6, cy, x - s * 6, cy - 2.2, x - s * 5, cy, x - s * 6, cy + 2.2);
                    c.Oval(l.Third, x + s * 0.6, cy, 1.4, 1.2);
                    c.Oval(l.Deep, x + s * 3.2, cy - 0.4, 0.5, 0.5);
                }
                foreach (var (x, y) in new[] { (cx, cy - 5.4), (cx, cy + 5.4) }) Flower(c, l.Third, l.Light, x, y, 1.5);
                Lozenge(c, l.Figure, cx, cy, 1.5);
                break;
            case "carpet_medium_turquoise": // Rohrkolben, von der Mitte nach beiden Seiten
                for (int i = 0; i < 9; i++)
                foreach (int s in (int[])[-1, 1])
                {
                    double x = cx - 20 + i * 5, top = cy + s * (5.4 + i % 3);
                    c.Line(l.Light, 0.8, x, cy, x + 0.8, top);
                    c.Oval(l.Third, x + 0.8, top, 0.9, 2);
                    c.Line(l.Figure, 0.7, x, cy, x + 2.6, cy + s * 4.6);
                }
                c.Line(l.Deep, 2.2, 9, cy, w - 9, cy);
                c.Line(l.Figure, 1, 9, cy, w - 9, cy);
                for (double x = 11; x < w - 9; x += 6) Lozenge(c, l.Light, x, cy, 1.2);
                break;
            case "carpet_medium_red":
                for (int i = 0; i < 5; i++)
                {
                    double x = cx - 19.2 + i * 9.6;
                    Lozenge(c, l.Light, x, cy, 7.4); Lozenge(c, i % 2 == 0 ? l.Figure : l.Third, x, cy, 6.2); Lozenge(c, l.Light, x, cy, 3.8); Lozenge(c, i % 2 == 0 ? l.Third : l.Figure, x, cy, 2.8);
                    Lozenge(c, l.Deep, x, cy, 1);
                    if (i < 4) foreach (int s in (int[])[-1, 1]) Lozenge(c, l.Figure, x + 4.8, cy + s * 6, 1.6);
                }
                break;
            case "carpet_large_red": // Mittelmedaillon mit Eckstücken
                Quarters(c, w, h, l);
                Star(c, l.Light, cx, cy, 22, 15.4, 12);
                Star(c, l.Third, cx, cy, 20.6, 14.4, 12);
                Star(c, l.Figure, cx, cy, 14.4, 10.6, 12);
                Star(c, l.Ground, cx, cy, 13, 9.4, 12);
                for (int i = 0; i < 12; i++) Flower(c, i % 2 == 0 ? l.Light : l.Figure, l.Third, cx + Cos(i * 0.5236) * 16.8, cy + Sin(i * 0.5236) * 16.8, 1.2);
                for (int i = 0; i < 8; i++) c.Oval(i % 2 == 0 ? l.Light : l.Third, cx + Cos(i * 0.785) * 6, cy + Sin(i * 0.785) * 6, 4, 1.6, i * 45);
                Flower(c, l.Figure, l.Deep, cx, cy, 2.6);
                foreach (int s in (int[])[-1, 1]) // Anhänger links und rechts
                {
                    c.Line(l.Figure, 1, cx + s * 21, cy, cx + s * 27, cy);
                    Lozenge(c, l.Light, cx + s * 29, cy, 4); Lozenge(c, l.Third, cx + s * 29, cy, 3); Lozenge(c, l.Figure, cx + s * 29, cy, 1.4);
                }
                break;
            case "carpet_large_blue": // Beete zwischen Wegen, in jedem ein Baum oder eine Blüte
                for (int ix = 0; ix < 4; ix++)
                for (int iy = 0; iy < 3; iy++)
                {
                    double x = cx - 28.5 + ix * 19, y = cy - 15.4 + iy * 15.4;
                    c.Area(l.Light, x - 8.6, y - 6.8, x + 8.6, y - 6.8, x + 8.6, y + 6.8, x - 8.6, y + 6.8);
                    c.Area((ix + iy) % 2 == 0 ? l.Deep : l.Third, x - 7.8, y - 6, x + 7.8, y - 6, x + 7.8, y + 6, x - 7.8, y + 6);
                    if ((ix + iy) % 2 == 0)
                    {
                        c.Line(l.Figure, 1, x, y + 5, x, y - 3);
                        for (int k = 0; k < 3; k++) foreach (int s in (int[])[-1, 1]) c.Oval(k == 1 ? (196, 158, 92) : l.Light, x + s * 2.6, y + 2.4 - k * 2.6, 2.4, 0.9, s * -30);
                        c.Oval((196, 158, 92), x, y - 4, 1.4, 1.4);
                    }
                    else
                    {
                        Flower(c, l.Light, (196, 158, 92), x, y, 2.6);
                        foreach (var (px, py) in Corners(x, y, 5.6, 4.2)) Lozenge(c, (196, 158, 92), px, py, 1);
                    }
                }
                break;
            default: // Waldlichtung: Eichenlaubkranz um einen Hirsch, dazu Sterne
                Quarters(c, w, h, l);
                for (int i = 0; i < 28; i++)
                {
                    double a = i * System.Math.PI / 14;
                    c.Oval(i % 2 == 0 ? l.Third : (132, 150, 84), cx + Cos(a) * 24, cy + Sin(a) * 17, 3, 1.3, a * 180 / System.Math.PI + (i % 2 == 0 ? 60 : 120));
                    if (i % 4 == 0) c.Oval(l.Figure, cx + Cos(a) * 21.4, cy + Sin(a) * 14.8, 1, 1);
                }
                Rgb coat = l.Light;
                c.Oval(coat, cx - 1, cy + 2, 8, 3.7);
                foreach (var (x, dx) in new[] { (-6.6, -1.4), (-4.4, 0.6), (3.4, -0.6), (5.4, 1.4) }) c.Line(coat, 1.3, cx + x, cy + 3, cx + x + dx, cy + 11);
                c.Line(coat, 3, cx + 5.4, cy + 0.6, cx + 9, cy - 5);
                c.Area(coat, cx + 7.4, cy - 7, cx + 14, cy - 3.4, cx + 12.6, cy - 2.4, cx + 8, cy - 3);
                c.Line(coat, 1.3, cx - 8.4, cy + 0.4, cx - 10, cy - 1.4);
                foreach (int s in (int[])[-1, 1])
                {
                    double x = cx + 9 + s * 0.8;
                    c.Line(l.Figure, 1, x, cy - 6, x + s * 4, cy - 9, x + s * 4.6, cy - 13);
                    c.Line(l.Figure, 0.8, x + s * 2.4, cy - 7.8, x + s * 1.6, cy - 12);
                }
                c.Oval(l.Deep, cx + 10, cy - 5, 0.6, 0.6);
                foreach (var (x, y) in new[] { (cx - 10, cy - 8), (cx - 3, cy - 10), (cx - 13, cy + 5) }) Star(c, l.Third, x, y, 2.4, 1.1, 6);
                break;
        }
        return c.Finish();
    }

    /// <summary>Kante, heller Faden, Band mit Ornament, heller Faden; das Band wechselt von Teppich zu Teppich.</summary>
    private static void Frame(Canvas c, int w, int h, Look l, int no)
    {
        c.Fade(0, h, l.Deep, l.Deep);
        Ring(l.Light, 1.6);
        bool strong = no % 2 == 0;
        Ring(strong ? l.Figure : l.Third, 2.4);
        double mid = 4.4, step = 4;
        for (int side = 0; side < 4; side++)
        {
            double len = side % 2 == 0 ? w : h;
            int n = (int)System.Math.Round((len - 2 * mid) / step);
            for (int i = 0; i <= n; i++)
            {
                double at = mid + (len - 2 * mid) * i / n;
                var (x, y) = side switch { 0 => (at, mid), 1 => (w - mid, at), 2 => (at, h - mid), _ => (mid, at) };
                switch (no % 3)
                {
                    case 0: Lozenge(c, i % 2 == 0 ? l.Deep : l.Light, x, y, 1.6); break;
                    case 1: c.Oval(l.Deep, x, y, 1.4, 1.4); c.Oval(l.Light, x, y, 0.7, 0.7); break;
                    default: // Zahnschnitt
                        c.Area(i % 2 == 0 ? l.Deep : l.Light, x - 1, y - 1, x + 1, y - 1, x + 1, y + 1, x - 1, y + 1);
                        break;
                }
            }
        }
        Ring(l.Light, 6.4);
        Ring(l.Ground, 7.2);

        void Ring(Rgb col, double at) => c.Area(col, at, at, w - at, at, w - at, h - at, at, h - at);
    }

    private static (double X, double Y)[] Corners(double x, double y, double dx, double dy) => [(x - dx, y - dy), (x + dx, y - dy), (x - dx, y + dy), (x + dx, y + dy)];

    private static void Lozenge(Canvas c, Rgb col, double x, double y, double r) => c.Area(col, x, y - r, x + r, y, x, y + r, x - r, y);

    private static void Flower(Canvas c, Rgb petal, Rgb heart, double x, double y, double r)
    {
        for (int i = 0; i < 6; i++) c.Oval(petal, x + Cos(i * 1.047) * r, y + Sin(i * 1.047) * r, r * 0.66, r * 0.66);
        c.Oval(heart, x, y, r * 0.6, r * 0.6);
    }

    private static void Ngon(Canvas c, Rgb col, double x, double y, double r, int n, double turn = 0) =>
        c.Area(col, [.. Enumerable.Range(0, n).SelectMany(i => new[] { x + Cos(turn + i * System.Math.Tau / n) * r, y + Sin(turn + i * System.Math.Tau / n) * r })]);

    private static void Star(Canvas c, Rgb col, double x, double y, double r, double inner, int points, double turn = 0) =>
        c.Area(col, [.. Enumerable.Range(0, points * 2).SelectMany(i => new[]
        {
            x + Cos(turn + i * System.Math.PI / points) * (i % 2 == 0 ? r : inner), y + Sin(turn + i * System.Math.PI / points) * (i % 2 == 0 ? r : inner),
        })]);

    /// <summary>Senkrechte Kette kleiner Rauten.</summary>
    private static void Column(Canvas c, Look l, double x, double y, double high)
    {
        for (double dy = -high; dy <= high + 0.01; dy += high / 2) { Lozenge(c, l.Light, x, y + dy, 1.7); Lozenge(c, l.Figure, x, y + dy, 1); }
    }

    /// <summary>Viertelrosetten in den Ecken des Felds großer Teppiche.</summary>
    private static void Quarters(Canvas c, int w, int h, Look l)
    {
        foreach (var (x, y, sx, sy) in new[] { (7.2, 7.2, 1, 1), (w - 7.2, 7.2, -1, 1), (7.2, h - 7.2, 1, -1), (w - 7.2, h - 7.2, -1, -1) })
            foreach (var (r, col) in new[] { (13.0, l.Light), (12.0, l.Third), (8.6, l.Light), (7.8, l.Figure), (4.0, l.Deep) })
                c.Area(col, [x, y, .. Enumerable.Range(0, 9).SelectMany(i => new[] { x + sx * Cos(i * System.Math.PI / 16) * r * (1 + 0.1 * (i % 2)), y + sy * Sin(i * System.Math.PI / 16) * r * (1 + 0.1 * (i % 2)) })]);
    }
}
