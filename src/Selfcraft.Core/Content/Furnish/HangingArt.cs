using Selfcraft.Core.Gen;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Canvas = Selfcraft.Core.Meshing.Paintings.Canvas;
using Rgb = (double R, double G, double B);

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Motive der Gemälde und Wandteppiche (<see cref="Hangings"/>), von Hand aus Flächen, Ovalen und Strichen gemalt wie die gerahmten Bilder
/// (<see cref="Paintings"/>). Eine Einheit ist ein Texel, 32 je Block, von oben links. Teppiche haben flache Farben, eine Borte, Webstruktur und unten Fransen.
/// </summary>
public static partial class HangingArt
{
    private static readonly Lazy<Rgb[]>[] Done = [.. Hangings.All.Select((h, i) => new Lazy<Rgb[]>(() => Paint(h, i)))];

    /// <summary>Fransen am unteren Rand eines Teppichs, in Texeln.</summary>
    private const int Fringe = 3;

    /// <summary>Ein Pixel der Kachel <paramref name="tile"/> (unter den Motiven gezählt).</summary>
    public static (byte R, byte G, byte B, byte A) Texel(int tile, int x, int y)
    {
        int i = Hangings.All.Length - 1;
        while (Hangings.All[i].Tile > tile) i--;
        var h = Hangings.All[i];
        int cell = tile - h.Tile, px = cell % h.Wide * 32 + x, py = cell / h.Wide * 32 + y;
        if (h.Cloth && py >= h.High * 32 - Fringe && (px % 3 == 2 || py == h.High * 32 - 1 && px % 6 == 0)) return default; // zwischen den Fransen
        var c = Done[i].Value[py * h.Wide * 32 + px];
        return (B(c.R), B(c.G), B(c.B), 255);

        static byte B(double v) => (byte)System.Math.Clamp(v, 0, 255);
    }

    /// <summary>Grund und Muster eines Teppichs, danach richtet sich auch das Rezept.</summary>
    public static (Dye Ground, Dye Figure) Dyes(string key) => key switch
    {
        "tapestry_fox" => (Dye.Green, Dye.Orange),
        "tapestry_wheat" => (Dye.Red, Dye.Yellow),
        "tapestry_stag" => (Dye.Green, Dye.Yellow),
        "tapestry_tree" => (Dye.Blue, Dye.Green),
        "tapestry_sky" => (Dye.Blue, Dye.Yellow),
        "tapestry_ship" => (Dye.Blue, Dye.Red),
        "tapestry_vine" => (Dye.White, Dye.Red),
        "tapestry_cranes" => (Dye.Orange, Dye.White),
        "tapestry_hedgehog" => (Dye.Yellow, Dye.Brown),
        "tapestry_beehive" => (Dye.Green, Dye.Brown),
        "tapestry_butterfly" => (Dye.Black, Dye.Orange),
        "tapestry_mushrooms" => (Dye.Brown, Dye.Red),
        "tapestry_bear" => (Dye.Red, Dye.Black),
        "tapestry_hares" => (Dye.Red, Dye.Orange),
        "tapestry_hunt" => (Dye.Green, Dye.Red),
        "tapestry_village" => (Dye.Blue, Dye.White),
        "tapestry_vintage" => (Dye.White, Dye.Purple),
        "tapestry_peacock" => (Dye.Black, Dye.Blue),
        "tapestry_lion" => (Dye.Yellow, Dye.Black),
        "tapestry_mandala" => (Dye.Purple, Dye.Yellow),
        "tapestry_kelim" => (Dye.Orange, Dye.Brown),
        "tapestry_seasons" => (Dye.White, Dye.Green),
        "tapestry_swans" => (Dye.Gray, Dye.White),
        "tapestry_braid" => (Dye.Brown, Dye.White),
        _ => (Dye.Blue, Dye.Orange),
    };

    private static Rgb[] Paint(HangingDef h, int no)
    {
        var c = new Canvas(h.Wide * 32, 9300 + no, h.High * 32);
        switch (h.Key)
        {
            case "painting_lighthouse": Lighthouse(c); break;
            case "painting_owl": Owl(c); break;
            case "painting_pears": Pears(c); break;
            case "painting_harvest": Harvest(c); break;
            case "painting_harbour": Harbour(c); break;
            case "painting_horse": Horse(c); break;
            case "painting_birches": Birches(c); break;
            case "painting_sunflowers": Sunflowers(c); break;
            case "painting_valley": Valley(c); break;
            case "painting_caravan": Caravan(c); break;
            case "painting_whales": Whales(c); break;
            case "painting_waterfall": Waterfall(c); break;
            case "painting_tower": MistyTower(c); break;
            case "painting_heron": Heron(c); break;
            case "tapestry_fox": Fox(c); break;
            case "tapestry_wheat": Wreath(c); break;
            case "tapestry_stag": Stag(c); break;
            case "tapestry_tree": TreeOfLife(c); break;
            case "tapestry_sky": SunAndMoon(c); break;
            case "tapestry_ship": Ship(c); break;
            case "tapestry_vine": RoseVine(c); break;
            case "tapestry_cranes": Cranes(c); break;
            case "tapestry_fishes": Fishes(c); break;
            default: PaintMore(c, h.Key); break;
        }
        var done = c.Finish();
        if (h.Cloth) Weave(done, h.Wide * 32, h.High * 32, no);
        return done;
    }

    /// <summary>Kette und Schuss: jeder zweite Faden liegt oben, dazu leichte Farbstreifen im Garn. Fransen in der Farbe der Borte.</summary>
    private static void Weave(Rgb[] px, int w, int h, int no)
    {
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int at = y * w + x;
            if (y >= h - Fringe) px[at] = px[(h - Fringe - 1) * w + x];
            double k = ((x + y) & 1) == 0 ? 1.045 : 0.94;
            k *= 1 + (Hashing.Unit(9400 + no, y, x / 24, 1) - 0.5) * 0.10;
            if (y >= h - Fringe) k *= 0.86 + 0.1 * (x % 3);
            var c = px[at];
            px[at] = (c.R * k, c.G * k, c.B * k);
        }
    }

    // ---------------- Hilfen ----------------

    private static Rgb Mix(Rgb a, Rgb b, double t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>Weiche Wolke aus mehreren Ovalen, unten im Schatten.</summary>
    private static void Cloud(Canvas c, double x, double y, double w, Rgb light, Rgb shade)
    {
        c.Oval(shade, x, y + w * 0.08, w, w * 0.2);
        c.Oval(light, x - w * 0.35, y - w * 0.05, w * 0.42, w * 0.2);
        c.Oval(light, x + w * 0.1, y - w * 0.16, w * 0.46, w * 0.28);
        c.Oval(light, x + w * 0.5, y - w * 0.02, w * 0.36, w * 0.16);
    }

    /// <summary>Einfarbiger Grund mit doppelter Borte und Punkten darin.</summary>
    private static void Border(Canvas c, int w, int h, Rgb ground, Rgb band, Rgb dot)
    {
        c.Fade(0, h, ground, ground);
        c.Area(band, 0, 0, w, 0, w, 4, 0, 4);
        c.Area(band, 0, h - 8, w, h - 8, w, h, 0, h);
        c.Area(band, 0, 0, 4, 0, 4, h, 0, h);
        c.Area(band, w - 4, 0, w, 0, w, h, w - 4, h);
        for (int x = 4; x < w - 1; x += 4)
        {
            Lozenge(c, dot, x, 2, 1.1);
            Lozenge(c, dot, x, h - 6, 1.1);
        }
        for (int y = 6; y < h - 8; y += 4)
        {
            Lozenge(c, dot, 2, y, 1.1);
            Lozenge(c, dot, w - 2, y, 1.1);
        }
        c.Line(dot, 0.6, 4.6, 4.6, w - 4.6, 4.6, w - 4.6, h - 8.6, 4.6, h - 8.6, 4.6, 4.6);
    }

    private static void Lozenge(Canvas c, Rgb col, double x, double y, double r) => c.Area(col, x, y - r, x + r, y, x, y + r, x - r, y);

    /// <summary>Verzweigter Ast: (x, y), Winkel in Grad (0 nach oben), Länge.</summary>
    private static void Branch(Canvas c, Rgb col, double x, double y, double angle, double len, double thick, int deep, Action<double, double>? tip = null)
    {
        double a = angle * System.Math.PI / 180, ex = x + System.Math.Sin(a) * len, ey = y - System.Math.Cos(a) * len;
        c.Line(col, thick, x, y, ex, ey);
        if (deep == 0) { tip?.Invoke(ex, ey); return; }
        Branch(c, col, ex, ey, angle - 32, len * 0.72, thick * 0.66, deep - 1, tip);
        Branch(c, col, ex, ey, angle + 28, len * 0.74, thick * 0.66, deep - 1, tip);
    }

    // ---------------- Gemälde, ein Block ----------------

    private static void Lighthouse(Canvas c)
    {
        c.Fade(0, 20, (62, 70, 118), (240, 150, 96));
        Cloud(c, 8, 10, 6, (226, 140, 116), (150, 96, 118));
        Cloud(c, 27, 15, 5, (244, 178, 128), (190, 116, 112));
        c.Glow(17, 6.6, 13, (255, 232, 160), 0.75);
        c.Area((255, 236, 178), 17, 6, 0, 2.2, 0, 7.4, 17, 7.4); // Strahl nach links
        c.Fade(20, 32, (96, 96, 134), (28, 48, 84));
        for (int i = 0; i < 14; i++) c.Line(i % 3 == 0 ? (240, 170, 120) : (62, 84, 122), 0.35, c.Dice(i) * 30, 21 + i * 0.7, c.Dice(i) * 30 + 3 + c.Dice(i, 1) * 5, 21 + i * 0.7);
        c.Area((58, 54, 62), 9, 32, 11, 26, 15, 24, 22, 23.6, 27, 26, 32, 26.6, 32, 32); // Fels
        c.Area((86, 78, 84), 12, 26.6, 15, 24, 22, 23.6, 20, 26, 15, 27.4);
        c.Area((232, 226, 214), 14.4, 24.4, 15.2, 9, 19, 9, 19.8, 24.4); // Turm
        for (int i = 0; i < 3; i++) c.Area((186, 58, 48), 14.6 + i * -0.02, 21.4 - i * 4.6, 19.6, 21.4 - i * 4.6, 19.45, 18.8 - i * 4.6, 14.8, 18.8 - i * 4.6);
        c.Area((186, 178, 172), 17.9, 24.4, 17.9, 9, 19, 9, 19.8, 24.4);
        for (int i = 0; i < 3; i++) c.Area((142, 40, 38), 17.9, 21.4 - i * 4.6, 19.6, 21.4 - i * 4.6, 19.45, 18.8 - i * 4.6, 17.9, 18.8 - i * 4.6);
        c.Area((54, 50, 58), 14, 9, 20.2, 9, 20.2, 8.2, 14, 8.2);
        c.Area((255, 240, 176), 15.4, 8.2, 18.8, 8.2, 18.8, 5.4, 15.4, 5.4);
        c.Area((58, 48, 54), 14.6, 5.6, 19.6, 5.6, 17.1, 2.8);
    }

    private static void Owl(Canvas c)
    {
        c.Fade(0, 32, (22, 30, 62), (54, 74, 112));
        c.Glow(20, 11, 16, (220, 226, 220), 0.5);
        c.Oval((240, 234, 204), 20, 11, 8.6, 8.6);
        c.Oval((218, 210, 178), 23, 8.6, 1.8, 1.3);
        c.Oval((220, 212, 182), 17, 14, 1.4, 1);
        foreach (var (x, y) in new[] { (5.0, 6.0), (8.6, 12), (4.6, 18), (29, 4.6), (29.4, 20) }) c.Oval((236, 236, 220), x, y, 0.4, 0.4);
        c.Line((40, 30, 32), 1.9, 0, 26.6, 10, 25.4, 22, 26, 32, 23.4); // Ast
        c.Line((40, 30, 32), 1, 8, 25.4, 5, 20.6, 5.6, 16.4);
        c.Line((40, 30, 32), 0.7, 25, 25.2, 28, 20.4);
        foreach (var (x, y) in new[] { (5.8, 15.6), (4.2, 19.6), (28.4, 19.4), (30.6, 21.4), (7.2, 18.2) }) c.Oval((50, 72, 58), x, y, 1.6, 0.8, 30);
        c.Oval((112, 82, 58), 16.6, 18.6, 5, 7.4); // Leib
        c.Oval((196, 170, 132), 16.4, 20.6, 3.2, 5);
        for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) c.Line((124, 92, 64), 0.5, 14.5 + j * 1.9 + i % 2 * 0.6, 17.8 + i * 1.8, 14.5 + j * 1.9 + i % 2 * 0.6, 18.6 + i * 1.8);
        c.Oval((86, 62, 46), 20.4, 19.4, 1.8, 5.8, -6);
        c.Oval((86, 62, 46), 12.6, 19.4, 1.8, 5.8, 6);
        c.Oval((126, 94, 66), 16.6, 11.6, 4.9, 4.1); // Kopf
        c.Area((126, 94, 66), 12, 10, 12.2, 5.8, 15, 8.6);
        c.Area((126, 94, 66), 21.2, 10, 21, 5.8, 18.2, 8.6);
        c.Oval((206, 182, 146), 14.5, 11.8, 2.2, 2.3);
        c.Oval((206, 182, 146), 18.7, 11.8, 2.2, 2.3);
        foreach (double x in (double[])[14.6, 18.6])
        {
            c.Oval((236, 170, 50), x, 11.6, 1.5, 1.5);
            c.Oval((16, 14, 18), x, 11.6, 0.8, 0.8);
            c.Oval((250, 250, 240), x + 0.4, 11.2, 0.25, 0.25);
        }
        c.Area((64, 54, 46), 15.9, 12.8, 17.3, 12.8, 16.6, 14.8);
        c.Line((220, 160, 70), 0.6, 15, 25.4, 15, 26.8);
        c.Line((220, 160, 70), 0.6, 18, 25.4, 18, 26.8);
    }

    private static void Pears(Canvas c)
    {
        c.Fade(0, 21, (46, 36, 34), (96, 70, 54));
        c.Glow(8, 6, 18, (180, 140, 96), 0.4);
        c.Fade(20, 32, (206, 196, 176), (150, 134, 116)); // Tischtuch
        c.Line((120, 104, 92), 0.6, 0, 26, 8, 28.6, 12, 32);
        c.Line((226, 218, 200), 0.6, 4, 24.4, 12, 27, 18, 32);
        c.Line((120, 104, 92), 0.6, 22, 32, 26, 27, 32, 25);
        c.Oval((104, 88, 78), 17, 25.4, 12.4, 1.8);
        foreach (var (x, y, k, lit) in new[] { (11.0, 18.6, 1.0, (214.0, 188.0, 74.0)), (17.6, 17.4, 1.08, (196.0, 172.0, 62.0)) })
        {
            Rgb body = lit;
            c.Oval(Mix(body, (92, 76, 30), 0.55), x + 0.6, y + 1.6, 4.6 * k, 5 * k);
            c.Oval(body, x, y + 1.4, 4.2 * k, 4.7 * k);
            c.Oval(body, x + 0.3, y - 3.6 * k, 2.3 * k, 3.2 * k);
            c.Oval((236, 218, 132), x - 1.4, y + 0.2, 1.3, 2.2, 14);
            c.Oval((198, 96, 56), x + 2.4 * k, y + 2, 1.4, 2.4);
            c.Line((74, 50, 32), 0.7, x + 0.3, y - 6.4 * k, x + 1.4, y - 9 * k);
        }
        c.Oval((84, 116, 52), 20.6, 7.6, 2.8, 1.1, -24);
        for (int i = 0; i < 17; i++) // Trauben
        {
            double x = 23.4 + (i % 5) * 1.75 - i / 5 * 0.1 + (i / 5 % 2) * 0.8, y = 19 + i / 5 * 1.9;
            c.Oval((44, 28, 62), x + 0.15, y + 0.15, 1.35, 1.35);
            c.Oval((92, 54, 110), x, y, 1.1, 1.1);
            c.Oval((190, 160, 206), x - 0.4, y - 0.4, 0.32, 0.32);
        }
        c.Line((86, 62, 38), 0.7, 25, 18, 24, 15.4, 26.6, 14.4);
        c.Oval((98, 128, 58), 28, 15.4, 2.6, 1.6, 12);
        c.Line((226, 214, 196), 0.5, 3, 27.6, 9, 24.6); // Messer
        c.Line((58, 40, 32), 1.2, 2.6, 28, 4.8, 26.8);
    }

    private static void Harvest(Canvas c)
    {
        c.Fade(0, 17, (54, 66, 92), (214, 190, 138));
        Cloud(c, 9, 5, 9, (92, 98, 120), (52, 58, 80));
        Cloud(c, 25, 7, 8, (118, 118, 132), (70, 74, 96));
        for (int i = 0; i < 9; i++) c.Line((128, 134, 146), 0.3, 4 + i * 2, 8, 2 + i * 2, 15); // Regen in der Ferne
        c.Area((74, 88, 84), 0, 17.4, 8, 15.2, 16, 16.8, 24, 14.8, 32, 16.6, 32, 19, 0, 19);
        c.Fade(18, 32, (226, 184, 92), (184, 132, 54));
        for (int i = 0; i < 90; i++)
        {
            double x = c.Dice(i) * 32, y = 19 + c.Dice(i, 1) * 13;
            c.Line(i % 2 == 0 ? (244, 208, 122) : (156, 108, 44), 0.35, x, y, x + 0.4, y - 1.2);
        }
        foreach (var (x, y, k) in new[] { (23.0, 19.0, 0.55), (27.6, 20.2, 0.62), (9.0, 21.0, 1.0), (19.4, 25.0, 1.25) }) // Garben
        {
            c.Oval((128, 88, 40), x + 0.8 * k, y + 5.8 * k, 4 * k, 0.8 * k);
            for (int s = -3; s <= 3; s++)
            {
                c.Line(s < 0 ? (236, 194, 98) : (198, 148, 62), 1.1 * k, x + s * 0.95 * k, y + 6 * k, x + s * 0.28 * k, y + 1.6 * k, x + s * 1.05 * k, y - 3.2 * k);
                c.Oval((248, 216, 132), x + s * 1.1 * k, y - 3.4 * k, 0.5 * k, 1.1 * k, s * 10);
            }
            c.Line((148, 82, 44), 0.8 * k, x - 1.1 * k, y + 1.7 * k, x + 1.1 * k, y + 1.5 * k);
        }
        foreach (var (x, y) in new[] { (12.0, 11.0), (15, 9.8), (18, 11.4) }) c.Line((40, 42, 52), 0.4, x - 1.2, y - 0.6, x, y, x + 1.2, y - 0.6);
    }

    private static void Harbour(Canvas c)
    {
        c.Fade(0, 14, (138, 184, 206), (232, 226, 204));
        c.Area((122, 146, 142), 0, 13.6, 7, 9, 14, 11, 22, 8, 32, 12, 32, 16, 0, 16);
        (Rgb Wall, Rgb Roof)[] row = [((212, 106, 78), (92, 60, 58)), ((236, 206, 132), (132, 72, 56)), ((112, 148, 162), (72, 62, 70)), ((232, 226, 208), (150, 82, 62)), ((172, 84, 74), (84, 62, 62))];
        for (int i = 0; i < row.Length; i++)
        {
            double x = 1 + i * 6.1, top = 8.4 + c.Dice(i) * 2.6;
            c.Area(row[i].Wall, x, 18.6, x, top, x + 5.8, top, x + 5.8, 18.6);
            c.Area(row[i].Roof, x - 0.3, top, x + 2.9, top - 3.2, x + 6.1, top);
            foreach (double wx in (double[])[x + 1.1, x + 3.5])
            foreach (double wy in (double[])[top + 1.4, top + 4.6])
                c.Area((66, 62, 74), wx, wy, wx + 1.2, wy, wx + 1.2, wy + 1.8, wx, wy + 1.8);
        }
        c.Area((124, 108, 94), 0, 18.4, 32, 18.4, 32, 20.4, 0, 20.4); // Kai
        c.Fade(20.4, 32, (84, 132, 146), (32, 72, 96));
        for (int i = 0; i < row.Length; i++) c.Area(Mix(row[i].Wall, (70, 118, 134), 0.55), 1.4 + i * 6.1, 20.4, 6.4 + i * 6.1, 20.4, 5.8 + i * 6.1, 24.6, 2.2 + i * 6.1, 24.6);
        for (int i = 0; i < 16; i++) c.Line(i % 2 == 0 ? (150, 190, 194) : (44, 88, 108), 0.35, c.Dice(i, 4) * 30, 21.4 + i * 0.65, c.Dice(i, 4) * 30 + 2 + c.Dice(i, 5) * 4, 21.4 + i * 0.65);
        foreach (var (x, y, k, hull) in new[] { (8.0, 24.0, 1.0, (52.0, 92.0, 124.0)), (22.6, 26.6, 1.25, (178.0, 66.0, 52.0)) })
        {
            c.Line((74, 54, 42), 0.6 * k, x, y, x, y - 10 * k);
            c.Area((226, 212, 180), x + 0.5, y - 9.4 * k, x + 4.2 * k, y - 2 * k, x + 0.5, y - 1.6 * k);
            c.Line((74, 54, 42), 0.3, x, y - 9.6 * k, x - 4.4 * k, y);
            c.Area(hull, x - 5 * k, y - 0.6 * k, x + 5.2 * k, y - 0.8 * k, x + 3.8 * k, y + 2 * k, x - 3.8 * k, y + 2 * k);
            c.Line((238, 230, 212), 0.45 * k, x - 4.9 * k, y - 0.4 * k, x + 5 * k, y - 0.6 * k);
        }
    }

    private static void Horse(Canvas c)
    {
        c.Fade(0, 18, (120, 166, 204), (226, 230, 218));
        Cloud(c, 7, 5, 5, (250, 250, 246), (206, 214, 222));
        c.Area((96, 126, 92), 0, 16, 6, 13, 13, 14.6, 20, 12.4, 27, 14.4, 32, 13, 32, 19, 0, 19);
        c.Fade(18, 32, (130, 158, 76), (76, 110, 50));
        foreach (double x in (double[])[1.6, 10, 18.4, 26.8]) c.Line((112, 84, 58), 0.9, x, 21.4, x, 14.6); // Zaun
        c.Line((132, 100, 70), 0.7, 0, 16.4, 32, 16);
        c.Line((132, 100, 70), 0.7, 0, 19, 32, 18.6);
        c.Oval((62, 90, 42), 17, 28.8, 9.4, 1.1);
        Rgb coat = (236, 232, 224), shade = (178, 174, 176), mane = (150, 144, 150);
        foreach (var (x, dx) in new[] { (12.0, -0.6), (21.6, 0.8) }) c.Line(shade, 1.3, x + 1.4, 21, x + 1.4 + dx, 25, x + 1 + dx, 28.6);
        c.Oval(shade, 17, 19.4, 6.6, 3.4);
        c.Oval(coat, 16.8, 18.8, 6.4, 3.2);
        c.Oval(coat, 21.6, 18.6, 3, 3.3);
        foreach (var (x, dx) in new[] { (12.0, 0.4), (22.0, 0.2) }) c.Line(coat, 1.45, x, 20.4, x + dx, 24.6, x - 0.1 + dx, 28.6);
        foreach (double x in (double[])[12.3, 22.1]) c.Line((70, 62, 62), 1.3, x, 28, x, 28.7);
        c.Area(coat, 10.6, 19.8, 14, 15.8, 10.4, 9.6, 7.4, 11.6, 9, 16); // Hals
        c.Area(coat, 10.4, 9.2, 7.6, 9.4, 3.4, 13.2, 4.4, 14.8, 8.4, 13.2, 10.4, 12); // Kopf
        c.Area(coat, 9, 9.6, 9.6, 7.2, 10.4, 9.6);
        c.Line(mane, 1.3, 10.4, 9.2, 12.6, 12, 14.4, 15.6);
        c.Line(mane, 1.6, 24, 17.2, 26.4, 20, 25.8, 25);
        c.Oval((30, 26, 30), 7.4, 11, 0.45, 0.45);
        c.Oval((120, 112, 116), 4.2, 13.8, 0.7, 0.7);
        for (int i = 0; i < 26; i++) c.Line(i % 3 == 0 ? (182, 200, 104) : (64, 96, 42), 0.35, c.Dice(i) * 32, 31.6, c.Dice(i) * 32 + 0.4, 29 + c.Dice(i, 1) * 1.6);
    }

    private static void Birches(Canvas c)
    {
        c.Fade(0, 24, (150, 184, 200), (240, 224, 186));
        c.Area((186, 150, 96), 0, 21, 10, 19, 22, 20.6, 32, 18.6, 32, 25, 0, 25);
        c.Fade(23, 32, (196, 138, 58), (128, 80, 40));
        for (int i = 0; i < 34; i++) c.Oval(i % 3 == 0 ? (232, 176, 70) : i % 3 == 1 ? (212, 128, 48) : (160, 92, 40), c.Dice(i) * 32, 24 + c.Dice(i, 1) * 8, 0.9, 0.4, c.Dice(i, 2) * 60);
        foreach (var (x, w, lean) in new[] { (26.0, 1.5, 0.8), (13.4, 1.7, -0.7), (6.4, 2.4, 0.5), (20, 2.8, -0.6) }) // Stämme, die hinteren zuerst
        {
            c.Line((204, 200, 190), w, x, 26 + w, x + lean, 13, x + lean * 1.6, 0);
            c.Line((236, 234, 226), w * 0.55, x - w * 0.18, 26 + w, x + lean - w * 0.18, 13, x + lean * 1.6 - w * 0.18, 0);
            for (int i = 0; i < 8; i++)
            {
                double y = 3 + i * 3.1 + c.Dice(i, (int)x), at = x + lean * (26 - y) / 18;
                c.Line((62, 56, 56), 0.45, at - w * 0.42, y, at - w * 0.42 + w * (0.3 + c.Dice(i, 9) * 0.4), y + 0.2);
            }
        }
        c.Line((80, 70, 66), 0.6, 20.2, 13, 24.6, 8.4, 27, 7.6);
        c.Line((80, 70, 66), 0.5, 6.6, 12, 3, 8, 1, 7.4);
        for (int i = 0; i < 110; i++) // Laub in der Krone
        {
            double x = c.Dice(i, 3) * 33 - 0.5, y = System.Math.Pow(c.Dice(i, 4), 1.4) * 14;
            c.Oval(i % 4 == 0 ? (250, 214, 96) : i % 4 == 1 ? (236, 180, 60) : i % 4 == 2 ? (216, 144, 48) : (248, 198, 74), x, y, 1.0, 0.6, c.Dice(i, 5) * 180);
        }
        for (int i = 0; i < 9; i++) c.Oval((240, 190, 70), c.Dice(i, 6) * 32, 14 + c.Dice(i, 7) * 9, 0.55, 0.35, i * 40);
    }

    private static void Sunflowers(Canvas c)
    {
        c.Fade(0, 24, (132, 164, 168), (184, 200, 188));
        c.Fade(23, 32, (176, 124, 76), (126, 82, 50));
        c.Oval((104, 68, 44), 17, 29.4, 7.2, 1.2);
        foreach (var (x, y) in new[] { (9.0, 9.0), (16.4, 6.4), (23.4, 9.8), (12.6, 14.4), (20.4, 14.8) }) c.Line((78, 112, 52), 0.9, x, y, 16.2, 20.4);
        c.Oval((92, 128, 58), 6.6, 15.4, 3, 1.4, 34);
        c.Oval((92, 128, 58), 26, 16, 3, 1.4, -34);
        c.Area((74, 104, 138), 12.4, 19, 20.2, 19, 22.2, 24, 20.4, 29.6, 12.2, 29.6, 10.4, 24); // Krug
        c.Area((110, 142, 172), 12.4, 19, 14.6, 19, 13.4, 24, 14.2, 29.6, 12.2, 29.6, 10.4, 24);
        c.Line((222, 216, 200), 0.7, 10.8, 23.4, 16.4, 24.2, 21.8, 23.4);
        c.Oval((52, 78, 108), 16.3, 19, 3.9, 0.7);
        foreach (var (x, y, r) in new[] { (9.0, 9.0, 3.9), (23.4, 9.8, 3.8), (16.4, 6.4, 4.2), (12.6, 14.6, 3.3), (20.4, 15, 3.4) })
        {
            for (int p = 0; p < 14; p++)
            {
                double a = p * System.Math.PI / 7;
                c.Oval(p % 2 == 0 ? (246, 194, 48) : (222, 156, 36), x + System.Math.Cos(a) * r * 0.72, y + System.Math.Sin(a) * r * 0.72, r * 0.42, r * 0.17, p * 180 / 7.0);
            }
            c.Oval((92, 56, 30), x, y, r * 0.48, r * 0.48);
            c.Oval((58, 36, 24), x + 0.2, y + 0.2, r * 0.28, r * 0.28);
        }
    }

    // ---------------- Gemälde, zwei Blöcke ----------------

    private static void Valley(Canvas c)
    {
        c.Fade(0, 15, (116, 162, 204), (242, 222, 186));
        Cloud(c, 14, 5, 8, (252, 246, 236), (214, 206, 206));
        Cloud(c, 48, 7, 10, (250, 238, 220), (212, 196, 194));
        c.Area((140, 158, 182), 0, 13, 9, 7.6, 18, 11.6, 28, 6.4, 38, 11.8, 50, 7.4, 64, 12.6, 64, 18, 0, 18);
        c.Area((104, 134, 124), 0, 14.8, 12, 11.6, 24, 14.8, 36, 12.6, 50, 14.6, 64, 11.8, 64, 20, 0, 20);
        c.Area((116, 146, 84), 0, 17.6, 14, 14.6, 30, 18.4, 30, 26, 0, 26);
        c.Area((132, 160, 86), 64, 16, 50, 14.8, 36, 18.6, 34, 26, 64, 26);
        c.Fade(25, 32, (112, 142, 70), (72, 102, 48));
        c.Area((112, 142, 70), 0, 22, 30, 18.4, 36, 18.4, 64, 21, 64, 27, 0, 27);
        c.Area((158, 190, 208), 33, 17.4, 35.6, 17.4, 34.4, 19.4, 39, 21.4, 31, 24.2, 44, 32, 20, 32, 24, 24.6, 33, 21.6, 31.6, 19.4); // Fluss
        c.Line((226, 236, 236), 0.4, 33.6, 18.4, 33.2, 19.8, 35.6, 21.4);
        c.Line((226, 236, 236), 0.45, 28, 24.8, 26, 28, 30, 30.6);
        c.Line((96, 138, 168), 0.5, 32, 25, 34, 28.4, 38, 31.4);
        c.Area((190, 172, 146), 27, 24.6, 27.6, 21.6, 31, 20.2, 34.6, 21.6, 35.2, 24.6, 33.4, 24.6, 32.8, 22.8, 31, 21.9, 29.2, 22.8, 28.6, 24.6); // Brücke
        c.Area((214, 198, 170), 27, 21.9, 31, 20, 35.2, 21.9, 35, 21.2, 31, 19.4, 27.2, 21.2);
        c.Area((226, 212, 186), 46, 20.4, 46, 17.6, 51, 17.6, 51, 20.4); // Hof
        c.Area((158, 74, 52), 45.4, 17.7, 47, 15.4, 50.2, 15.4, 51.6, 17.7);
        c.Area((72, 56, 48), 48, 20.4, 48, 18.8, 49, 18.8, 49, 20.4);
        for (int i = 0; i < 26; i++)
        {
            double x = i < 13 ? 1 + c.Dice(i) * 24 : 38 + c.Dice(i) * 25, y = 17.6 + c.Dice(i, 1) * 8, r = 0.7 + (y - 17) * 0.13;
            if (x is > 44 and < 53 && y < 21) continue;
            c.Oval((60, 88, 48), x + 0.3, y + r * 0.8, r * 1.1, r * 0.4);
            c.Oval(i % 3 == 0 ? (92, 124, 60) : (74, 108, 56), x, y, r, r * 1.05);
            c.Oval((146, 170, 92), x - r * 0.3, y - r * 0.3, r * 0.45, r * 0.4);
        }
    }

    private static void Caravan(Canvas c)
    {
        c.Fade(0, 20, (238, 176, 110), (250, 224, 168));
        c.Glow(50, 8, 16, (255, 244, 200), 0.9);
        c.Oval((255, 246, 214), 50, 8, 3.4, 3.4);
        c.Area((214, 162, 110), 0, 17, 10, 13, 22, 17.6, 36, 12.4, 50, 17, 64, 13.6, 64, 24, 0, 24);
        c.Area((230, 182, 122), 0, 18.6, 10, 13, 17, 19, 8, 22, 0, 22);
        c.Area((230, 182, 122), 26, 18.6, 36, 12.4, 45, 20, 32, 23);
        c.Area((224, 172, 104), 0, 23, 18, 19.6, 40, 23.6, 64, 19.4, 64, 32, 0, 32);
        c.Area((190, 132, 78), 40, 23.6, 64, 19.4, 64, 32, 30, 32);
        for (int i = 0; i < 14; i++) c.Line((206, 150, 90), 0.35, 2 + i * 2.2, 25 + i % 5 * 1.3, 7 + i * 2.2, 24.6 + i % 5 * 1.3);
        Rgb dark = (94, 60, 44), pack = (170, 58, 48);
        for (int i = 0; i < 4; i++)
        {
            double x = 12 + i * 10.6, y = 18.4 + System.Math.Sin(i * 1.7) * 0.6;
            c.Oval((176, 122, 74), x - 3, y + 6.8, 5, 0.5); // Schatten
            foreach (double leg in (double[])[-2.4, -1.4, 1.6, 2.6]) c.Line(dark, 0.6, x + leg, y + 1, x + leg + (i + (leg > 0 ? 1 : 0)) % 2 * 0.7 - 0.3, y + 6.6);
            c.Oval(dark, x, y, 3.8, 1.7);
            c.Oval(dark, x + 0.2, y - 1.5, 1.7, 1.6); // Höcker
            c.Line(dark, 1.1, x + 3.2, y, x + 5, y - 0.4, x + 5.6, y - 3.4);
            c.Oval(dark, x + 6.3, y - 3.7, 1.3, 0.7, 10);
            c.Area(i % 2 == 0 ? pack : (64, 92, 118), x - 1.9, y - 1.4, x + 2, y - 1.4, x + 1.6, y + 1.2, x - 1.6, y + 1.2);
            c.Line((236, 200, 120), 0.4, x - 1.8, y - 0.2, x + 1.8, y - 0.2);
            if (i < 3) c.Line((120, 84, 60), 0.25, x + 7.2, y - 3.4, x + 8.4, y - 1, x + 7.6 + 0.8, y);
        }
        c.Line((70, 48, 44), 1.4, 55.4, 19.4, 55.2, 24.4); // Führer
        c.Area((232, 222, 200), 54.2, 19.4, 56.6, 19.4, 57.2, 24.6, 53.6, 24.6);
        c.Oval((104, 66, 48), 55.4, 18, 0.9, 0.9);
        c.Line((232, 222, 200), 0.9, 54.4, 17.3, 56.4, 17.3);
        c.Line((98, 66, 44), 0.4, 57.6, 17.4, 58, 25);
    }

    private static void Whales(Canvas c)
    {
        c.Fade(0, 15, (156, 186, 206), (228, 232, 226));
        c.Area((214, 228, 236), 4, 16, 7, 7, 11, 9, 14, 4.6, 19, 10, 22, 16);
        c.Area((168, 194, 212), 14, 4.6, 19, 10, 22, 16, 15, 16, 13, 10);
        c.Area((222, 234, 240), 48, 16, 51, 9, 55, 7.4, 60, 12, 62, 16);
        c.Area((176, 202, 218), 55, 7.4, 60, 12, 62, 16, 56, 16);
        c.Fade(15.6, 32, (74, 122, 144), (16, 44, 74));
        c.Area((128, 166, 182), 5, 16, 21, 16, 17, 19, 9, 19);
        c.Area((128, 166, 182), 49, 16, 61, 16, 58, 18.4, 52, 18.4);
        for (int i = 0; i < 30; i++) c.Line(i % 3 == 0 ? (148, 186, 196) : (44, 88, 116), 0.4, c.Dice(i) * 60, 17 + i * 0.5, c.Dice(i) * 60 + 2 + c.Dice(i, 1) * 6, 17 + i * 0.5);
        Rgb back = (42, 56, 72), belly = (196, 204, 204);
        c.Area(back, 20, 23.6, 24, 18, 31, 15.2, 39, 16.6, 45, 20, 48.4, 23.6); // großer Wal
        c.Area(belly, 21, 23.6, 23.4, 20.8, 29, 21.6, 33, 23.6);
        for (int i = 0; i < 4; i++) c.Line((140, 152, 158), 0.3, 22.4 + i * 1.8, 21.6 + i * 0.3, 22.8 + i * 2.2, 23.4);
        c.Line((92, 108, 122), 0.5, 25, 18.2, 31, 15.9, 38, 17.2);
        c.Oval((12, 14, 20), 26.6, 19.8, 0.45, 0.45);
        c.Area(back, 39, 17, 42, 14.8, 42.6, 18.6);
        c.Line((236, 242, 242), 0.9, 30, 15, 29.6, 10.4, 27, 7.4); // Fontäne
        c.Line((236, 242, 242), 0.9, 30, 15, 30.4, 10, 33.2, 7);
        c.Oval((240, 246, 246), 27, 7.4, 1.6, 0.9);
        c.Oval((240, 246, 246), 33, 7, 1.7, 0.9);
        c.Line((226, 238, 238), 0.8, 17, 24, 23, 23.4, 30, 24, 38, 23.4, 46, 24, 51, 23.6); // Gischt
        c.Area(back, 55, 27, 55.8, 22.6, 52.4, 20.4, 56.2, 21, 57, 21.8, 58, 20.8, 61.4, 20, 58.4, 22.6, 58.6, 27); // Fluke
        c.Line((210, 226, 230), 0.6, 52.6, 27.2, 57, 26.6, 61, 27.2);
        foreach (var (x, y) in new[] { (40.0, 6.0), (44, 8.4), (37.6, 9) }) c.Line((248, 248, 246), 0.5, x - 1.6, y - 0.7, x, y, x + 1.6, y - 0.7);
    }

    private static void Waterfall(Canvas c)
    {
        c.Fade(0, 18, (170, 204, 214), (232, 236, 214));
        c.Area((126, 150, 146), 0, 14, 8, 8, 16, 12, 24, 7, 32, 12, 32, 26, 0, 26);
        c.Area((84, 86, 84), 0, 12, 7, 14, 11, 20, 10, 40, 6, 52, 0, 54);   // linke Wand
        c.Area((112, 112, 104), 0, 12, 7, 14, 8, 22, 4, 30, 5, 44, 0, 48);
        c.Area((66, 70, 72), 32, 10, 24, 13, 21, 20, 22, 42, 27, 52, 32, 54); // rechte Wand
        c.Area((92, 94, 90), 32, 10, 26, 14, 25, 26, 28, 38, 32, 44);
        c.Area((60, 66, 70), 10, 19, 22, 19, 22.4, 46, 9.6, 46);
        c.Area((212, 228, 232), 11.4, 18, 20.6, 18, 21.4, 47, 10.4, 47); // Wasser
        for (int i = 0; i < 15; i++)
        {
            double x = 11.4 + c.Dice(i) * 9, y = 18 + c.Dice(i, 1) * 18;
            c.Line(i % 2 == 0 ? (250, 252, 252) : (156, 188, 204), 0.6, x, y, x + (x - 16) * 0.04, y + 7 + c.Dice(i, 2) * 8);
        }
        c.Fade(47, 64, (112, 164, 168), (36, 84, 98));
        c.Glow(16, 47, 11, (244, 250, 250), 0.95);
        foreach (var (x, y, r) in new[] { (9.6, 47.0, 3.0), (14, 48.4, 3.4), (19, 48, 3.4), (23, 47, 2.6) }) c.Oval((238, 246, 246), x, y, r, r * 0.5);
        for (int i = 0; i < 12; i++) c.Line((172, 208, 210), 0.45, 4 + c.Dice(i, 6) * 20, 51 + i * 0.9, 8 + c.Dice(i, 6) * 22, 51 + i * 0.9);
        foreach (var (x, y) in new[] { (2.6, 13.0), (6.4, 14.6), (29.6, 11), (25.6, 13.6), (3.4, 31), (28.6, 39) })
        {
            c.Oval((52, 84, 50), x, y, 2.6, 1.6);
            c.Oval((92, 128, 66), x - 0.6, y - 0.6, 1.7, 0.9);
        }
        for (int i = 0; i < 3; i++) c.Line((56, 44, 38), 0.8, 27.5 + i, 11, 28 + i * 1.4, 4 + i);
        for (int i = 0; i < 9; i++) c.Oval(i % 2 == 0 ? (72, 108, 58) : (108, 142, 74), 25.6 + c.Dice(i, 7) * 6, 2.6 + c.Dice(i, 8) * 4.6, 1.8, 1.1);
        c.Area((56, 60, 60), 0, 54, 7, 55, 10, 60, 8, 64, 0, 64);
        c.Area((56, 60, 60), 32, 53, 26, 56, 23, 61, 24, 64, 32, 64);
        c.Line((226, 206, 160), 0.7, 28, 55, 27.6, 52.4); // ein Wanderer am Ufer
        c.Area((176, 62, 48), 26.6, 55.4, 28.8, 55.4, 28.2, 52.6, 27.2, 52.6);
        c.Oval((206, 160, 124), 27.7, 51.8, 0.7, 0.7);
    }

    private static void MistyTower(Canvas c)
    {
        c.Fade(0, 64, (92, 112, 146), (236, 224, 212));
        c.Glow(9, 16, 18, (252, 232, 200), 0.6);
        c.Area((150, 162, 184), 0, 40, 6, 30, 11, 36, 0, 46);
        c.Area((158, 168, 188), 32, 38, 27, 28, 22, 40, 32, 46);
        c.Area((108, 108, 118), 7, 64, 9, 50, 13, 45, 22, 45, 26, 51, 28, 64); // Felsnadel
        c.Area((136, 134, 138), 7, 64, 9, 50, 13, 45, 16, 46, 13, 54, 13, 64);
        c.Area((142, 136, 132), 12.6, 46, 13, 18, 21.6, 18, 22, 46); // Turm
        c.Area((104, 100, 106), 18.6, 46, 18.6, 18, 21.6, 18, 22, 46);
        for (int i = 0; i < 22; i++) c.Line((116, 110, 110), 0.35, 13 + c.Dice(i) * 5, 20 + i * 1.15, 14.4 + c.Dice(i) * 5, 20 + i * 1.15);
        c.Area((128, 122, 120), 11.8, 18, 11.8, 15, 13.4, 15, 13.4, 16.4, 15.2, 16.4, 15.2, 15, 17, 15, 17, 16.4, 18.8, 16.4, 18.8, 15, 22.8, 15, 22.8, 18);
        c.Area((74, 58, 66), 11.4, 15, 17.2, 3.4, 23.2, 15); // Dach
        c.Area((104, 80, 82), 11.4, 15, 17.2, 3.4, 16.4, 15);
        c.Line((70, 56, 62), 0.4, 17.2, 3.6, 17.2, 1);
        c.Area((190, 62, 52), 17.2, 1, 21, 2, 17.2, 3);
        foreach (var (x, y) in new[] { (15.4, 24.0), (15.8, 33) })
        {
            c.Area((52, 44, 50), x, y + 3, x, y, x + 0.8, y - 1, x + 1.6, y, x + 1.6, y + 3);
            c.Area((250, 206, 120), x + 0.3, y + 2.8, x + 0.3, y + 0.2, x + 0.8, y - 0.4, x + 1.3, y + 0.2, x + 1.3, y + 2.8);
        }
        c.Area((58, 46, 46), 15.4, 46, 15.4, 42, 16.6, 40.8, 17.8, 42, 17.8, 46);
        foreach (var (x, y) in new[] { (10.4, 50.0), (24.4, 51), (12, 47.4) }) { c.Oval((74, 90, 74), x, y, 1.9, 1.3); c.Oval((104, 118, 90), x - 0.5, y - 0.5, 1.1, 0.7); }
        for (int i = 0; i < 9; i++) // Nebelbänke
        {
            double y = 50 + i * 1.7, x = c.Dice(i, 3) * 32;
            c.Oval(Mix((236, 230, 226), (206, 210, 222), c.Dice(i, 4)), x, y, 9 + c.Dice(i, 5) * 5, 1.6 + i * 0.12);
        }
        foreach (var (x, y) in new[] { (5.0, 24.0), (8, 21.4), (26.4, 26), (28.4, 23.4) }) c.Line((62, 64, 78), 0.45, x - 1.4, y - 0.8, x, y, x + 1.4, y - 0.8);
    }

    private static void Heron(Canvas c)
    {
        c.Fade(0, 40, (176, 200, 192), (240, 228, 194));
        c.Area((158, 180, 168), 0, 34, 10, 31, 20, 34, 32, 30, 32, 42, 0, 42);
        c.Fade(40, 64, (164, 190, 180), (76, 112, 112));
        c.Oval((220, 224, 200), 9, 46, 6, 0.8);
        Rgb grey = (126, 142, 160), pale = (222, 226, 226), dark = (54, 62, 80);
        c.Line((132, 112, 80), 0.9, 17.4, 38, 17, 47, 17.4, 55.6); // Beine
        c.Line((116, 98, 70), 0.9, 19.6, 38, 20.6, 46.4, 20, 55.6);
        c.Oval((96, 128, 124), 18.6, 56, 5.4, 0.7);
        c.Oval(grey, 19, 33, 6.4, 5.2, -28);
        c.Area(grey, 20, 30, 27.4, 38.4, 25.6, 41.4, 17, 37.4);
        c.Area(dark, 23, 36.4, 28, 39.6, 25.8, 42.4, 20.4, 38.6);
        c.Line((164, 178, 190), 0.8, 16.6, 31.6, 21.6, 34.6, 25, 38);
        c.Line(pale, 2.6, 15, 31, 12.4, 26.4, 14.6, 21.6, 16.2, 17.4, 14.6, 13); // Hals
        c.Line((150, 160, 170), 0.5, 13.6, 28.6, 12.4, 26, 14.4, 21.8);
        c.Oval(pale, 13.8, 12.4, 2.4, 1.6);
        c.Line(dark, 0.9, 13, 11.2, 16.6, 11.6, 20, 14);
        c.Area((218, 164, 72), 11.8, 11.8, 4.4, 14, 11.8, 13.6);
        c.Oval((240, 208, 80), 12.9, 12.2, 0.55, 0.55);
        c.Oval((16, 18, 24), 12.9, 12.2, 0.28, 0.28);
        for (int i = 0; i < 24; i++) // Schilf vorn
        {
            double x = i < 14 ? 22 + c.Dice(i) * 10 : c.Dice(i) * 8, h = 16 + c.Dice(i, 1) * 26;
            c.Line(i % 3 == 0 ? (150, 160, 84) : i % 3 == 1 ? (98, 122, 68) : (72, 98, 62), 0.7, x, 64, x + (c.Dice(i, 2) - 0.5) * 2, 64 - h * 0.6, x + (c.Dice(i, 2) - 0.5) * 5, 64 - h);
            if (i % 4 == 0) c.Oval((112, 74, 48), x + (c.Dice(i, 2) - 0.5) * 5, 64 - h, 0.8, 2.4);
        }
        for (int i = 0; i < 9; i++) c.Line((206, 218, 204), 0.4, 2 + c.Dice(i, 4) * 22, 48 + i * 1.7, 6 + c.Dice(i, 4) * 24, 48 + i * 1.7);
    }
}
