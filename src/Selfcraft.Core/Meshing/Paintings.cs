using Selfcraft.Core.Gen;
using Rgb = (double R, double G, double B);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Gemalte Bilder für den Holzrahmen (Gruppe „Schmuck“): alle Motive nebeneinander auf einem Streifen von 32 Texeln Höhe, die einfachen 48 breit,
/// dahinter die breiten mit 112. Gemalt wird mit Flächen, Ovalen und Strichen in vierfacher Auflösung, danach verkleinert.
/// </summary>
public static class Paintings
{
    public const int Height = 32, Width = 48, WideWidth = 112, Singles = 9, Wides = 2;

    /// <summary>Texel des ganzen Streifens.</summary>
    public const int Length = Singles * Width + Wides * WideWidth;

    /// <summary>Erste Spalte eines Motivs auf dem Streifen; die breiten zählen nach den einfachen weiter.</summary>
    public static int Column(int motif) => motif < Singles ? motif * Width : Singles * Width + (motif - Singles) * WideWidth;

    public static int WidthOf(int motif) => motif < Singles ? Width : WideWidth;

    private static readonly Lazy<Rgb[]>[] Done = [.. Enumerable.Range(0, Singles + Wides).Select(m => new Lazy<Rgb[]>(() => Paint(m)))];

    public static Rgb At(int column, int y)
    {
        int motif = column < Singles * Width ? column / Width : System.Math.Min(Singles + Wides - 1, Singles + (column - Singles * Width) / WideWidth);
        int x = System.Math.Min(column - Column(motif), WidthOf(motif) - 1);
        return Done[motif].Value[y * WidthOf(motif) + x];
    }

    private static Rgb[] Paint(int motif)
    {
        var c = new Canvas(WidthOf(motif), 9100 + motif);
        switch (motif)
        {
            case 0: MountainLake(c); break;
            case 1: SailingBoat(c); break;
            case 2: Aurochs(c); break;
            case 3: Poppies(c); break;
            case 4: Smith(c); break;
            case 5: Moonlight(c); break;
            case 6: BreadAndJug(c); break;
            case 7: CaveEyes(c); break;
            case 8: Mill(c); break;
            case 9: WinterVillage(c); break;
            default: EveningHerd(c); break;
        }
        return c.Finish();
    }

    /// <summary>Leinwand in vierfacher Auflösung; Maße in Texeln, y nach unten.</summary>
    internal sealed class Canvas(int width, int seed, int height = Paintings.Height)
    {
        private const int S = 4;
        private readonly int _w = width * S, _h = height * S;
        private readonly Rgb[] _px = new Rgb[width * S * height * S];
        public int Width => width;

        /// <summary>Jeden Punkt neu mischen: Stelle und bisherige Farbe hinein, neue heraus.</summary>
        public void Wash(Func<double, double, Rgb, Rgb> mix) => Wash(0, 0, width, height, mix);

        private void Wash(double x0, double y0, double x1, double y1, Func<double, double, Rgb, Rgb> mix)
        {
            int left = System.Math.Max(0, (int)(x0 * S)), right = System.Math.Min(_w, (int)(x1 * S) + 1);
            for (int y = System.Math.Max(0, (int)(y0 * S)); y < System.Math.Min(_h, (int)(y1 * S) + 1); y++)
            for (int x = left; x < right; x++) _px[y * _w + x] = mix((x + 0.5) / S, (y + 0.5) / S, _px[y * _w + x]);
        }

        /// <summary>Senkrechter Verlauf zwischen zwei Höhen.</summary>
        public void Fade(double y0, double y1, Rgb top, Rgb bottom) =>
            Wash(0, y0, width, y1, (_, y, was) => y < y0 || y >= y1 ? was : Lerp(top, bottom, (y - y0) / (y1 - y0)));

        /// <summary>Schein um eine Stelle, nach außen schwächer.</summary>
        public void Glow(double cx, double cy, double r, Rgb light, double strength) => Wash(cx - r, cy - r, cx + r, cy + r, (x, y, was) =>
        {
            double d = System.Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
            return d >= 1 ? was : Lerp(was, light, strength * (1 - d) * (1 - d));
        });

        public void Oval(Rgb c, double cx, double cy, double rx, double ry, double turn = 0)
        {
            double cos = System.Math.Cos(turn * System.Math.PI / 180), sin = System.Math.Sin(turn * System.Math.PI / 180);
            double far = System.Math.Max(rx, ry);
            Wash(cx - far, cy - far, cx + far, cy + far, (x, y, was) =>
            {
                double dx = x - cx, dy = y - cy, a = (dx * cos + dy * sin) / rx, b = (dy * cos - dx * sin) / ry;
                return a * a + b * b <= 1 ? c : was;
            });
        }

        /// <summary>Fläche aus Eckpunkten x, y, x, y …</summary>
        public void Area(Rgb c, params double[] p) => Over(p, 0, (x, y, was) => Inside(p, x, y) ? c : was);

        /// <summary>Strich durch die Punkte x, y, x, y …, mit runden Enden.</summary>
        public void Line(Rgb c, double thick, params double[] p) => Over(p, thick, (x, y, was) =>
        {
            for (int i = 0; i + 3 < p.Length; i += 2)
            {
                double dx = p[i + 2] - p[i], dy = p[i + 3] - p[i + 1], len = dx * dx + dy * dy;
                double t = len == 0 ? 0 : System.Math.Clamp(((x - p[i]) * dx + (y - p[i + 1]) * dy) / len, 0, 1);
                double ex = x - p[i] - t * dx, ey = y - p[i + 1] - t * dy;
                if (ex * ex + ey * ey <= thick * thick / 4) return c;
            }
            return was;
        });

        /// <summary>Nur dort mischen, wo die Punkte liegen, mit etwas Rand.</summary>
        private void Over(double[] p, double rim, Func<double, double, Rgb, Rgb> mix)
        {
            var (x0, y0, x1, y1) = (p[0], p[1], p[0], p[1]);
            for (int i = 2; i < p.Length; i += 2) (x0, y0, x1, y1) = (System.Math.Min(x0, p[i]), System.Math.Min(y0, p[i + 1]), System.Math.Max(x1, p[i]), System.Math.Max(y1, p[i + 1]));
            Wash(x0 - rim, y0 - rim, x1 + rim, y1 + rim, mix);
        }

        /// <summary>Zufallszahl für die Stelle <paramref name="i"/>, immer dieselbe.</summary>
        public double Dice(int i, int k = 0) => Hashing.Unit(seed, i, k, 7);

        private static bool Inside(double[] p, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
                if (p[i + 1] > y != p[j + 1] > y && x < (p[j] - p[i]) * (y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i]) inside = !inside;
            return inside;
        }

        /// <summary>Verkleinert, mit einem Hauch Pinselstrich und Leinwand.</summary>
        public Rgb[] Finish()
        {
            var done = new Rgb[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                double r = 0, g = 0, b = 0;
                for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    var q = _px[(y * S + j) * _w + x * S + i];
                    (r, g, b) = (r + q.R, g + q.G, b + q.B);
                }
                double k = (1 + (Hashing.Unit(seed, x / 2, y, 1) - 0.5) * 0.07 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 0.05) / (S * S);
                done[y * width + x] = (r * k, g * k, b * k);
            }
            return done;
        }
    }

    private static Rgb Lerp(Rgb a, Rgb b, double t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    private static Rgb Light(Rgb c, double k) => (System.Math.Min(255, c.R * k), System.Math.Min(255, c.G * k), System.Math.Min(255, c.B * k));

    /// <summary>Tanne aus drei Stufen, Spitze bei (x, y).</summary>
    private static void Fir(Canvas c, double x, double y, double h, Rgb dark, Rgb? lit = null)
    {
        double w = h * 0.26;
        c.Line((56, 40, 30), h * 0.07, x, y + h * 0.85, x, y + h);
        for (int i = 0; i < 3; i++)
        {
            double top = y + h * 0.24 * i, low = y + h * (0.42 + 0.24 * i), half = w * (0.55 + 0.25 * i);
            c.Area(dark, x, top, x + half, low, x - half, low);
            if (lit is { } l) c.Area(l, x, top, x - half * 0.15, low - h * 0.08, x - half, low);
        }
    }

    // ---------------- Motive ----------------

    /// <summary>See mit Bergen: zwei verschneite Gipfel spiegeln sich im Wasser, vorn Tannen.</summary>
    private static void MountainLake(Canvas c)
    {
        c.Fade(0, 20, (112, 156, 200), (236, 218, 190));
        c.Oval((246, 240, 228), 9, 6, 6, 1.3);
        c.Oval((246, 240, 228), 13, 5.2, 3.6, 1.2);
        c.Oval((246, 236, 222), 41, 4.4, 5, 1.1);
        c.Area((138, 158, 188), 0, 15, 5, 12, 10, 14, 16, 11, 24, 14, 30, 11, 37, 13, 43, 10, 48, 12, 48, 21, 0, 21);
        // großer und kleiner Gipfel: Licht von links
        c.Area((96, 108, 134), 5, 20, 19, 3.5, 34, 20);
        c.Area((126, 136, 154), 5, 20, 19, 3.5, 20, 9, 17, 13, 19, 20);
        c.Area((248, 248, 246), 13, 10.6, 19, 3.5, 23.6, 8.8, 21.8, 9, 20.6, 11, 19.2, 9.2, 17.6, 12, 15.8, 9.8, 14.6, 11.4);
        c.Area((196, 208, 226), 19, 3.5, 23.6, 8.8, 21.8, 9, 20.6, 11, 19.6, 9);
        c.Area((84, 98, 126), 24, 20, 35, 7.5, 47, 20);
        c.Area((114, 126, 148), 24, 20, 35, 7.5, 35.6, 12, 34, 20);
        c.Area((246, 247, 247), 30.4, 12.6, 35, 7.5, 38.8, 11.6, 37, 11.4, 36, 13, 34.6, 11.2, 33, 13.4, 32, 12);
        c.Area((194, 206, 224), 35, 7.5, 38.8, 11.6, 37, 11.4, 36, 13, 35.2, 11.4);
        // Waldsaum und See
        c.Area((58, 88, 76), 0, 18.6, 6, 18, 12, 18.8, 20, 18.2, 28, 18.9, 36, 18.1, 48, 18.7, 48, 20.4, 0, 20.4);
        c.Fade(20.2, 32, (154, 178, 200), (52, 96, 132));
        c.Area((92, 116, 146), 10, 20.2, 28, 20.2, 19, 28);
        c.Area((204, 214, 226), 16, 24.6, 22, 24.6, 19, 27.8);
        c.Area((88, 112, 142), 28, 20.2, 43, 20.2, 35, 26);
        for (int i = 0; i < 16; i++) // Wellen
        {
            double y = 21 + i * 0.62, x = c.Dice(i) * 44, w = 3 + c.Dice(i, 1) * 8;
            c.Line(i % 3 == 0 ? (212, 224, 230) : (74, 118, 152), 0.32, x, y, x + w, y);
        }
        // Ufer vorn
        c.Area((74, 104, 62), 0, 26.4, 8, 27.4, 15, 30, 20, 32, 0, 32);
        c.Area((60, 88, 54), 48, 27, 41, 28.6, 34, 31, 32, 32, 48, 32);
        Fir(c, 4, 13, 15, (28, 58, 48), (52, 88, 62));
        Fir(c, 9.4, 18, 11, (32, 64, 52), (58, 96, 66));
        Fir(c, 44.4, 15.5, 14, (26, 54, 46), (48, 84, 60));
        c.Oval((206, 72, 56), 13, 29.6, 0.5, 0.5);
        c.Oval((236, 200, 84), 16, 30.8, 0.5, 0.5);
        c.Oval((236, 226, 210), 11, 31, 0.5, 0.5);
    }

    /// <summary>Segelboot auf dem Meer: weiße Segel vor einem hohen Himmel.</summary>
    private static void SailingBoat(Canvas c)
    {
        c.Fade(0, 18, (86, 142, 186), (244, 218, 176));
        foreach (var (x, y, w) in new[] { (7.0, 8.0, 6.5), (12, 6.6, 4.2), (4, 6.8, 3.6), (42, 5.6, 6), (38, 7, 4.4), (46, 7.4, 4) }) c.Oval((250, 240, 224), x, y, w, 1.8);
        c.Oval((222, 212, 206), 8, 9.4, 7.4, 0.8);
        c.Oval((222, 212, 206), 42, 8.4, 6.4, 0.7);
        c.Area((118, 138, 160), 36, 18, 41, 15.6, 45, 16.4, 48, 15.4, 48, 18.4, 36, 18.4);
        c.Fade(18, 32, (92, 152, 172), (22, 74, 112));
        for (int i = 0; i < 26; i++)
        {
            double y = 18.8 + i * 0.5, x = c.Dice(i) * 46 - 2, w = 2 + c.Dice(i, 1) * (3 + i * 0.25);
            c.Line(i % 3 == 0 ? (226, 230, 214) : i % 3 == 1 ? (50, 112, 146) : (30, 86, 122), 0.4, x, y, x + w * 0.5, y - 0.4, x + w, y);
        }
        c.Area((206, 214, 206), 17, 27.2, 33, 27.2, 29, 29.4, 26, 28.6, 22, 30, 20, 28.4); // Spiegelbild
        c.Line((74, 50, 34), 0.7, 24.4, 3, 24.4, 24);
        c.Area((250, 244, 228), 25, 4.4, 25.2, 21.4, 36.4, 20.6, 33, 14, 29, 8);
        c.Area((222, 208, 186), 25, 4.4, 25.2, 21.4, 28.6, 21.2, 27.6, 12);
        c.Area((240, 230, 210), 23.8, 6, 23.6, 21, 13.6, 21.4, 17, 15);
        c.Area((212, 196, 174), 23.8, 6, 23.6, 21, 21, 21, 22, 13);
        c.Line((196, 160, 110), 0.35, 25.2, 16, 34.4, 15.8);
        c.Line((196, 160, 110), 0.35, 25.2, 10.4, 30.6, 10.2);
        c.Area((188, 52, 44), 24.4, 2, 29.6, 3, 24.4, 4.2);
        c.Area((106, 62, 38), 12.6, 22.6, 38, 22.2, 34.6, 26.8, 16.4, 26.8); // Rumpf
        c.Area((72, 42, 28), 14.8, 25, 36, 24.8, 34.6, 26.8, 16.4, 26.8);
        c.Line((226, 190, 122), 0.6, 12.8, 22.7, 37.8, 22.4);
        c.Line((236, 240, 232), 0.7, 13, 27.2, 19, 26.6, 26, 27.4, 34, 26.7, 41, 27.4); // Bugwelle
        foreach (var (x, y) in new[] { (9.0, 12.6), (13.4, 10.8), (40, 11.6) }) c.Line((70, 74, 88), 0.4, x - 1.5, y - 0.7, x, y, x + 1.5, y - 0.7);
    }

    /// <summary>Ein Rind von der Seite, Kopf links; Widerrist bei (x, y), eine Einheit ist ein Texel mal <paramref name="k"/>.</summary>
    private static void Bull(Canvas c, double x, double y, double k, Rgb coat, Rgb dark, Rgb horn, bool detailed)
    {
        double X(double v) => x + v * k;
        double Y(double v) => y + v * k;
        foreach (double leg in (double[])[-1.2, 11.5]) c.Area(dark, X(leg + 2.4), Y(9), X(leg + 4.8), Y(9), X(leg + 4.4), Y(17.4), X(leg + 3), Y(17.4)); // hintere Beine
        c.Oval(coat, X(1), Y(5), 6 * k, 5.4 * k);           // Schultern
        c.Oval(coat, X(8), Y(5.4), 8.4 * k, 4.5 * k);
        c.Oval(coat, X(14), Y(5), 4.2 * k, 4.5 * k);        // Keule
        c.Area(coat, X(-9), Y(3.6), X(-2), Y(-0.6), X(3), Y(0), X(2), Y(9), X(-5), Y(8.4)); // Hals
        c.Area(coat, X(-3), Y(8), X(0.4), Y(8), X(0), Y(17.6), X(-1.8), Y(17.6));
        c.Area(coat, X(13), Y(8), X(17), Y(6), X(16.4), Y(12), X(16.8), Y(17.6), X(15), Y(17.6), X(14.4), Y(12));
        c.Line(dark, 0.7 * k, X(17.6), Y(2.6), X(19), Y(6), X(18.6), Y(12));
        c.Oval(dark, X(18.5), Y(12.6), 0.8 * k, 1.6 * k);
        c.Area(coat, X(-11.4), Y(2.4), X(-7), Y(1.6), X(-6), Y(6), X(-10), Y(11), X(-12.8), Y(10.4)); // Kopf
        c.Line(coat, 1.1 * k, X(-6.6), Y(2.6), X(-4), Y(3.2));                                          // Ohr
        double[] near = [X(-9.4), Y(2), X(-12.4), Y(2), X(-14.8), Y(0.4), X(-15.6), Y(-2.2)], far = [X(-8.4), Y(1.6), X(-10.4), Y(0.2), X(-11.8), Y(-1.8), X(-11.8), Y(-4)];
        if (detailed) c.Line(dark, 2.0 * k, near);
        c.Line(detailed ? Light(horn, 0.72) : horn, 1.35 * k, far);
        c.Line(horn, 1.45 * k, near);
        if (!detailed) return;
        c.Oval(Light(coat, 1.3), X(9), Y(2.2), 7.4 * k, 1.1 * k, 2);   // heller Rückenstreif
        c.Oval(Light(coat, 1.22), X(-0.4), Y(2.6), 3.4 * k, 1.5 * k, -14);
        c.Oval(dark, X(7), Y(9), 6 * k, 0.9 * k);
        c.Line(dark, 0.6 * k, X(3), Y(3), X(3.6), Y(8.4));
        c.Line(dark, 0.6 * k, X(11.4), Y(3), X(10.8), Y(8));
        c.Oval((222, 206, 180), X(-11.7), Y(9.8), 1.5 * k, 1.2 * k, 20); // helles Maul
        c.Oval((28, 20, 18), X(-12.3), Y(9.6), 0.45 * k, 0.4 * k);
        c.Oval((18, 14, 14), X(-9.6), Y(4.6), 0.5 * k, 0.5 * k);
    }

    /// <summary>Auerochse auf der Weide im Abendlicht.</summary>
    private static void Aurochs(Canvas c)
    {
        c.Fade(0, 19, (112, 146, 168), (240, 196, 128));
        c.Oval((246, 220, 178), 38, 5, 8, 1.4);
        c.Oval((246, 220, 178), 26, 2.6, 5, 0.9);
        c.Area((146, 158, 140), 0, 16, 8, 12.4, 18, 15.4, 30, 11.6, 40, 14.4, 48, 12, 48, 21, 0, 21);
        c.Area((104, 128, 84), 0, 19.6, 12, 17.8, 26, 19.2, 38, 17.4, 48, 18.6, 48, 32, 0, 32);
        c.Fade(23, 32, (128, 136, 66), (78, 96, 48));
        c.Oval((62, 80, 42), 25, 28.2, 15, 1.6);
        Bull(c, 22, 11.4, 0.98, (92, 54, 34), (44, 28, 24), (238, 226, 194), true);
        for (int i = 0; i < 46; i++)
        {
            double x = c.Dice(i) * 48, y = 27 + c.Dice(i, 1) * 5, h = 1 + c.Dice(i, 2) * 1.8;
            c.Line(i % 3 == 0 ? (178, 176, 90) : i % 3 == 1 ? (96, 118, 56) : (62, 84, 42), 0.35, x, y, x + (c.Dice(i, 3) - 0.5) * 1.4, y - h);
        }
    }

    /// <summary>Mohnfeld bis zum Horizont, vorn die Blüten groß.</summary>
    private static void Poppies(Canvas c)
    {
        c.Fade(0, 13, (122, 172, 208), (232, 232, 214));
        foreach (var (x, y, w) in new[] { (10.0, 4.4, 6.0), (14, 3.4, 3.6), (36, 6, 7), (32, 5, 3.6) }) c.Oval((252, 250, 242), x, y, w, 1.4);
        c.Area((124, 156, 142), 0, 11.4, 10, 9.4, 22, 11.6, 34, 9, 48, 11, 48, 14, 0, 14);
        c.Area((74, 112, 74), 0, 12.8, 14, 11.8, 30, 12.8, 48, 11.8, 48, 14.6, 0, 14.6);
        foreach (var (x, h) in new[] { (37.0, 7.0), (39.4, 8), (41.8, 6.6), (6, 4) }) c.Oval((48, 84, 56), x, 13.6 - h / 2, h > 5 ? 0.95 : 2.2, h / 2);
        c.Fade(14, 32, (150, 162, 88), (72, 112, 50));
        for (int i = 0; i < 230; i++) // nach vorn werden sie größer und seltener
        {
            double t = i / 230.0, y = 14.6 + System.Math.Pow(t, 1.25) * 12, x = c.Dice(i) * 48, r = 0.34 + t * 0.75;
            c.Oval(i % 4 == 0 ? (232, 92, 60) : i % 4 == 1 ? (170, 30, 30) : (208, 46, 38), x, y, r * 1.25, r * 0.8);
        }
        foreach (var (x, y, r) in new[] { (7.0, 21.4, 3.5), (18.4, 25, 3.0), (29.0, 20.6, 3.7), (40.4, 24.4, 3.3) })
        {
            c.Line((58, 92, 42), 0.7, x, y, x + 0.8, y + 6, x + 0.2, 32);
            c.Line((78, 116, 52), 0.6, x + 0.4, y + 7.6, x + 3, y + 5.6);
            c.Oval((168, 26, 28), x, y + 0.5, r, r * 0.78);
            c.Oval((222, 52, 40), x - r * 0.42, y - 0.1, r * 0.62, r * 0.68);
            c.Oval((236, 78, 52), x + r * 0.42, y - 0.4, r * 0.56, r * 0.6);
            c.Oval((206, 40, 36), x, y + r * 0.36, r * 0.72, r * 0.46);
            c.Oval((30, 22, 28), x, y + 0.2, r * 0.27, r * 0.25);
            c.Oval((132, 140, 72), x, y + 0.1, r * 0.11, r * 0.11);
        }
    }

    /// <summary>Schmied am Amboss: Licht nur von der Esse und vom glühenden Eisen.</summary>
    private static void Smith(Canvas c)
    {
        c.Fade(0, 32, (44, 32, 32), (58, 40, 32));
        for (int i = 0; i < 9; i++) // Mauer
            for (int k = 0; k < 7; k++) c.Area(Light((66, 48, 42), 0.8 + c.Dice(i, k) * 0.4), k * 8 - i % 2 * 4 + 0.3, i * 2.7 + 0.3, k * 8 + 7.6 - i % 2 * 4, i * 2.7 + 0.3, k * 8 + 7.6 - i % 2 * 4, i * 2.7 + 2.4, k * 8 - i % 2 * 4 + 0.3, i * 2.7 + 2.4);
        c.Fade(24, 32, (70, 48, 34), (40, 28, 24));
        // Esse links mit Abzug
        c.Area((82, 68, 62), 0, 0, 7, 0, 12.6, 9.6, 0, 9.6);
        c.Area((104, 84, 72), 0, 9, 13, 9, 13, 11, 0, 11);
        c.Area((26, 16, 16), 0, 11, 11, 11, 11, 19, 0, 19);
        c.Area((92, 72, 62), 0, 19, 13.6, 19, 13.6, 28, 0, 28);
        for (int k = 0; k < 4; k++) c.Line((58, 44, 40), 0.4, 0, 21.4 + k * 2.2, 13.6, 21.4 + k * 2.2);
        c.Glow(5.5, 17, 28, (255, 138, 44), 0.75);
        c.Area((214, 74, 26), 0.6, 19, 2, 13.6, 3.6, 16.4, 5.4, 12, 7, 16, 8.6, 14, 10.4, 19);
        c.Area((252, 176, 58), 1.8, 19, 3, 16, 4.4, 17.4, 5.6, 14, 6.8, 17.6, 8.2, 16.4, 9.2, 19);
        c.Area((255, 238, 164), 3.4, 19, 5.4, 16.4, 7.4, 19);
        // Schmied rechts, der Hammer oben
        Rgb skin = (206, 132, 86), shirt = (152, 116, 82), apron = (92, 52, 32), shadow = (54, 32, 26);
        c.Area(shadow, 34, 21, 40.6, 21, 41, 31, 38, 31, 37.4, 24, 36.6, 31, 33.6, 31); // Beine
        c.Area(shirt, 32.6, 11, 39.6, 10.4, 41.4, 14, 40.8, 22, 33.6, 22);
        c.Area(Light(shirt, 0.62), 38, 10.6, 41.4, 14, 40.8, 22, 37.6, 22);
        c.Area(apron, 32.8, 14.4, 37.8, 14, 38, 27.4, 32.8, 27);
        c.Area(Light(apron, 1.5), 32.8, 14.4, 34, 14.3, 34, 27, 32.8, 27);
        c.Oval(skin, 34.8, 7, 2.6, 3);
        c.Area((58, 34, 26), 33.4, 3.8, 36.6, 3.4, 38, 6, 37.6, 9, 36.4, 6.6, 33.4, 5.2); // Haar
        c.Area((74, 42, 28), 32.4, 7.8, 35.6, 8.2, 35, 11.2, 32.8, 10.4);                   // Bart
        c.Oval((30, 20, 18), 33.4, 6.4, 0.4, 0.4);
        c.Line(skin, 2.0, 34.4, 13.4, 30.4, 18, 27.4, 19.4);                                // Arm mit der Zange
        c.Line((110, 106, 108), 0.7, 28, 19.4, 23.4, 20);
        c.Line(shirt, 2.6, 38.4, 12.4, 41.2, 9.6);
        c.Line(skin, 2.0, 41.4, 9.4, 39.4, 4.6);
        c.Line((132, 92, 54), 0.9, 41, 4.6, 32.8, 2.4);
        c.Area((150, 148, 152), 30.6, 0.4, 34, 1.2, 33.2, 5, 29.8, 4.2);                      // Hammerkopf
        // Amboss auf dem Klotz
        c.Area((104, 70, 42), 18, 26, 27, 26, 27.6, 32, 17.4, 32);
        c.Area((74, 48, 32), 23.6, 26, 27, 26, 27.6, 32, 23.8, 32);
        c.Area((104, 104, 112), 11.8, 21.2, 18, 20.4, 28.4, 20.4, 28.4, 22.6, 25, 23.2, 24.6, 24.6, 26.4, 26.2, 18.4, 26.2, 20.2, 24.6, 19.8, 23.2, 16, 22.8);
        c.Line((222, 170, 118), 0.5, 13, 21, 18, 20.6, 28.2, 20.6);
        c.Line((255, 122, 30), 1.4, 18.4, 19.8, 24.4, 19.8);
        c.Line((255, 236, 160), 0.7, 18.6, 19.7, 22.6, 19.7);
        c.Glow(20, 19.6, 9, (255, 190, 90), 0.5);
        for (int i = 0; i < 16; i++)
        {
            double a = c.Dice(i) * System.Math.PI, d = 2.6 + c.Dice(i, 1) * 6;
            c.Line(i % 2 == 0 ? (255, 226, 130) : (255, 158, 56), 0.45, 20 + System.Math.Cos(a) * d, 19.4 - System.Math.Sin(a) * d, 20 + System.Math.Cos(a) * (d + 0.9), 19.4 - System.Math.Sin(a) * (d + 0.9));
        }
    }

    /// <summary>Mond über dem Wald, im Tal liegt Nebel.</summary>
    private static void Moonlight(Canvas c)
    {
        c.Fade(0, 24, (22, 22, 58), (92, 78, 132));
        c.Glow(31, 9.4, 17, (206, 200, 226), 0.85);
        for (int i = 0; i < 34; i++) c.Oval((236, 232, 246), c.Dice(i) * 48, c.Dice(i, 1) * 15, i % 5 == 0 ? 0.42 : 0.27, i % 5 == 0 ? 0.42 : 0.27);
        c.Oval((250, 244, 220), 31, 9.4, 5.6, 5.6);
        foreach (var (x, y, r) in new[] { (29.0, 7.6, 1.3), (32.8, 10.4, 1.7), (29.4, 12, 0.9), (33.6, 6.6, 0.8), (27.6, 10, 0.6) }) c.Oval((222, 212, 194), x, y, r, r * 0.9);
        c.Oval((126, 112, 160), 22, 13.4, 8, 0.8);
        c.Oval((112, 98, 148), 40, 6.4, 6, 0.7);
        c.Area((74, 66, 118), 0, 19, 7, 15.4, 15, 18.4, 24, 14.8, 34, 18.6, 42, 15.6, 48, 18, 48, 32, 0, 32);
        for (int i = 0; i < 17; i++) Fir(c, i * 3 + c.Dice(i, 4) * 1.6 - 0.6, 15.8 + c.Dice(i, 5) * 2.4, 8, (50, 48, 92));
        c.Fade(23, 27, (128, 118, 164), (84, 80, 130));
        for (int i = 0; i < 9; i++) Fir(c, i * 6 + c.Dice(i, 6) * 2 - 1, 17.6 + c.Dice(i, 7) * 3.4, 12, (26, 28, 58), (46, 46, 86));
        c.Fade(29, 32, (36, 36, 70), (18, 18, 40));
        Fir(c, 5, 7.4, 25, (12, 14, 32), (28, 30, 60));
        Fir(c, 44, 11, 21, (12, 14, 32), (28, 30, 60));
        c.Oval((255, 206, 96), 23.4, 28.6, 0.7, 0.6); // ein Licht zwischen den Bäumen
        c.Glow(23.4, 28.6, 4, (255, 196, 96), 0.6);
    }

    /// <summary>Stillleben mit Brot und Krug.</summary>
    private static void BreadAndJug(Canvas c)
    {
        c.Wash((x, y, _) => Lerp((126, 96, 60), (44, 32, 28), System.Math.Clamp(x / 44 + y / 90, 0, 1)));
        c.Fade(22, 32, (206, 196, 172), (142, 130, 116)); // Tischtuch
        for (int i = 0; i < 6; i++) c.Line((92, 116, 152), 0.55, i * 9.6 - 3, 32, i * 7.2 + 6, 22.2);
        c.Line((92, 116, 152), 0.5, 0, 25, 48, 25);
        c.Line((92, 116, 152), 0.55, 0, 29.4, 48, 29.4);
        c.Oval((112, 100, 88), 14, 26.4, 8.6, 1.5);
        c.Oval((112, 100, 88), 32, 27.6, 12, 1.6);
        // Krug, Licht von links
        c.Line((116, 58, 36), 1.6, 18.6, 9.4, 22.6, 10.4, 22.8, 15.6, 19, 18.4);
        c.Area((164, 86, 52), 8, 6, 18.4, 6, 17.6, 10, 20.4, 15, 20.4, 21, 17.4, 26, 9.2, 26, 6, 21, 6, 15, 8.8, 10);
        c.Area((116, 58, 36), 14.6, 6, 18.4, 6, 17.6, 10, 20.4, 15, 20.4, 21, 17.4, 26, 13.6, 26, 16.6, 21, 16.4, 14.6, 14.4, 10);
        c.Area((214, 140, 96), 8.8, 13.6, 10.6, 11.4, 10, 17, 9.4, 21.4, 8, 19);
        c.Oval((62, 32, 24), 13.2, 6, 5.2, 1.1);
        c.Line((190, 112, 72), 0.6, 8, 6, 10.6, 7, 15.8, 7, 18.4, 6);
        c.Line((232, 206, 158), 0.8, 6.6, 16.4, 9, 17.4, 11.4, 16.6, 13.8, 17.6, 16.2, 16.6, 18.6, 17.4, 20.2, 16.4);
        // Brotlaib mit Schnitten, daneben eine Scheibe
        c.Oval((142, 84, 40), 33, 21, 10.6, 6.6);
        c.Oval((186, 122, 62), 32, 19.8, 9.4, 5.2);
        c.Oval((212, 154, 88), 30.6, 18.2, 7, 3.2);
        for (int i = 0; i < 4; i++)
        {
            c.Line((244, 218, 164), 1.3, 26 + i * 3.8, 21.4, 28.6 + i * 3.4, 16.2);
            c.Line((128, 74, 36), 0.4, 26.9 + i * 3.8, 21.6, 29.4 + i * 3.4, 16.6);
        }
        c.Oval((154, 94, 46), 24.4, 26.2, 4.6, 2.6, -8);
        c.Oval((240, 220, 176), 24.1, 25.9, 3.9, 2.0, -8);
        foreach (var (x, y) in new[] { (22.6, 25.8), (25, 25.2), (24.4, 26.8), (26, 26.4) }) c.Oval((212, 184, 134), x, y, 0.45, 0.3);
        // Äpfel
        foreach (var (x, y, r) in new[] { (42.6, 25.4, 3.0), (38.4, 27.4, 2.6) })
        {
            c.Oval((142, 30, 28), x, y, r, r * 0.94);
            c.Oval((202, 56, 40), x - r * 0.2, y - r * 0.14, r * 0.72, r * 0.7);
            c.Oval((246, 190, 140), x - r * 0.42, y - r * 0.42, r * 0.2, r * 0.18);
            c.Line((70, 48, 30), 0.5, x, y - r * 0.8, x + 0.6, y - r * 1.3);
        }
    }

    /// <summary>Höhle: im Dunkeln leuchten Augen.</summary>
    private static void CaveEyes(Canvas c)
    {
        c.Fade(0, 32, (92, 82, 78), (108, 86, 66));
        for (int i = 0; i < 70; i++) // Brocken in der Wand
        {
            double x = c.Dice(i) * 48, y = c.Dice(i, 1) * 32, r = 1.6 + c.Dice(i, 2) * 3.4;
            c.Oval(Light((96, 82, 74), 0.72 + c.Dice(i, 3) * 0.55), x, y, r, r * 0.6, c.Dice(i, 4) * 60 - 30);
        }
        c.Glow(3, 30, 22, (238, 150, 66), 0.55); // Fackelschein von unten links
        c.Area((48, 40, 42), 6, 27, 4.4, 17, 8, 9, 15, 4.6, 25, 3, 36, 5, 42.6, 11, 44, 20, 41, 27.6);
        c.Area((24, 20, 26), 8.4, 26, 7, 17.4, 10.4, 10.4, 17, 6.8, 26, 5.4, 34.6, 7.4, 40, 12.6, 41.4, 20, 38.8, 26);
        c.Area((9, 8, 14), 11, 25, 9.8, 18, 13.4, 12, 19.4, 9, 27, 8, 33.4, 9.8, 37.4, 14, 38.6, 20, 36.6, 25);
        foreach (var (x, w, h) in new[] { (14.0, 1.8, 8.0), (18.4, 1.2, 5), (24.6, 2.0, 7.4), (31, 1.4, 5.4), (36.4, 1.8, 7.8) }) // Tropfsteine
        {
            c.Area((70, 60, 58), x - w, 4.4, x + w, 4.4, x + 0.2, 4.4 + h, x - 0.2, 4.4 + h);
            c.Area((112, 94, 82), x - w, 4.4, x - w * 0.2, 4.4, x - 0.1, 4.4 + h * 0.9);
        }
        foreach (var (x, w, h) in new[] { (12.0, 2.2, 4.6), (35.4, 2.4, 5.4), (39, 1.6, 3.4) }) c.Area((74, 60, 54), x - w, 27.6, x + w, 27.6, x, 27.6 - h);
        c.Area((84, 66, 52), 0, 27, 9, 25.6, 20, 27, 32, 26, 48, 27.4, 48, 32, 0, 32);
        c.Area((120, 88, 58), 0, 28.6, 10, 27, 16, 28.6, 9, 30.4, 0, 31);
        foreach (var (x, y, r, gap, col) in new (double, double, double, double, Rgb)[] { (24.6, 17.6, 1.5, 3.0, (255, 214, 62)), (16.4, 21, 0.95, 1.9, (156, 232, 92)), (33.4, 20.4, 1.05, 2.1, (255, 112, 54)), (29.4, 13.4, 0.6, 1.2, (255, 214, 62)) })
        {
            c.Glow(x, y, r * 5.2, col, 0.38);
            foreach (int side in (int[])[-1, 1])
            {
                c.Oval(col, x + side * gap, y, r * 1.12, r * 0.86, side * 16);
                c.Oval(Lerp(col, (255, 255, 236), 0.6), x + side * gap, y - r * 0.2, r * 0.6, r * 0.36, side * 16);
                c.Oval((10, 8, 12), x + side * gap, y, r * 0.24, r * 0.74);
            }
        }
    }

    /// <summary>Haus mit Fachwerk oder Schnee: Wand, Dach, Fenster. Ecke unten links bei (x, y).</summary>
    private static void House(Canvas c, double x, double y, double w, double wall, double roof, Rgb plaster, Rgb tiles, Rgb window, Rgb? snow = null)
    {
        c.Area(plaster, x, y, x, y - wall, x + w, y - wall, x + w, y);
        c.Area(Light(plaster, 0.72), x + w * 0.68, y, x + w * 0.68, y - wall, x + w, y - wall, x + w, y);
        c.Area(tiles, x - w * 0.09, y - wall, x + w * 0.16, y - wall - roof, x + w * 0.88, y - wall - roof, x + w * 1.09, y - wall);
        c.Line(Light(tiles, 0.66), 0.5, x - w * 0.09, y - wall, x + w * 1.09, y - wall);
        if (snow is { } white) c.Area(white, x - w * 0.09, y - wall - roof * 0.12, x + w * 0.14, y - wall - roof - 0.7, x + w * 0.9, y - wall - roof - 0.7, x + w * 1.09, y - wall - roof * 0.12, x + w * 0.9, y - wall - roof * 0.34, x + w * 0.6, y - wall - roof * 0.16, x + w * 0.3, y - wall - roof * 0.36);
        foreach (double at in (double[])[0.16, 0.44])
            c.Area(window, x + w * at, y - wall * 0.72, x + w * (at + 0.15), y - wall * 0.72, x + w * (at + 0.15), y - wall * 0.34, x + w * at, y - wall * 0.34);
    }

    /// <summary>Mühle am Bach: Fachwerk, Schindeldach und das Wasserrad.</summary>
    private static void Mill(Canvas c)
    {
        c.Fade(0, 18, (142, 186, 208), (240, 234, 208));
        foreach (var (x, y, w) in new[] { (8.0, 4.4, 6.0), (12, 3.4, 3.4), (43, 3.8, 5) }) c.Oval((252, 250, 240), x, y, w, 1.4);
        c.Area((128, 160, 124), 0, 13, 10, 10.4, 20, 13, 34, 9.8, 48, 12.6, 48, 20, 0, 20);
        c.Fade(18, 32, (134, 164, 80), (82, 122, 56));
        foreach (var (x, y, r) in new[] { (42.0, 11.0, 6.2), (46.4, 13.4, 4.4), (38.6, 14, 4) })
        {
            c.Line((84, 58, 38), 1.2, x, y, x, y + r + 4);
            c.Oval((58, 100, 50), x, y, r, r * 0.92);
            c.Oval((92, 138, 64), x - r * 0.26, y - r * 0.26, r * 0.62, r * 0.56);
            c.Oval((124, 164, 80), x - r * 0.4, y - r * 0.42, r * 0.28, r * 0.24);
        }
        // Haus
        c.Area((232, 216, 180), 4, 23, 4, 12.4, 23, 12.4, 23, 23);
        c.Area((198, 178, 142), 18, 23, 18, 12.4, 23, 12.4, 23, 23);
        c.Area((150, 138, 124), 3.6, 25.4, 3.6, 22, 23.4, 22, 23.4, 25.4);
        foreach (double x in (double[])[4.4, 9.6, 14.8, 22.6]) c.Line((94, 60, 38), 0.9, x, 12.6, x, 22);
        c.Line((94, 60, 38), 0.9, 4, 17, 23, 17);
        c.Line((94, 60, 38), 0.7, 4.6, 21.8, 9.4, 17.2);
        c.Line((94, 60, 38), 0.7, 14.8, 21.8, 18.4, 17.2);
        c.Area((142, 70, 48), 1.6, 13, 6.4, 4.6, 20.6, 4.6, 25.6, 13);
        for (int i = 0; i < 4; i++) c.Line((104, 48, 36), 0.4, 5.6 - i * 1.1, 6.4 + i * 1.9, 21.6 + i * 1.1, 6.4 + i * 1.9);
        c.Line((176, 98, 66), 0.6, 6.4, 4.7, 20.6, 4.7);
        c.Area((112, 100, 94), 16.6, 1.6, 19, 1.6, 19, 6, 16.6, 6);
        c.Area((92, 130, 152), 10.8, 13.8, 13.6, 13.8, 13.6, 16.2, 10.8, 16.2);
        c.Area((92, 130, 152), 5.8, 13.8, 8.4, 13.8, 8.4, 16.2, 5.8, 16.2);
        c.Area((84, 54, 36), 10.6, 25.2, 10.6, 18.6, 13.8, 18.6, 13.8, 25.2);
        // Bach
        c.Area((74, 132, 160), 24, 21, 48, 18.6, 48, 21.6, 36, 23.4, 33, 26, 38, 32, 14, 32, 18, 27.6, 24, 25.2);
        c.Area((104, 164, 184), 26, 25, 33, 24, 31, 27, 34, 32, 25, 32, 25, 28);
        for (int i = 0; i < 11; i++) c.Line((222, 236, 236), 0.45, 21 + c.Dice(i) * 11, 26 + i * 0.52, 23 + c.Dice(i) * 11, 26.1 + i * 0.52);
        // Rad
        c.Oval((92, 60, 38), 27, 19, 7, 7);
        c.Oval((62, 88, 88), 27, 19, 5.6, 5.6);
        for (int i = 0; i < 8; i++)
        {
            double a = i * System.Math.PI / 4 + 0.2, dx = System.Math.Cos(a), dy = System.Math.Sin(a);
            c.Line((120, 80, 50), 0.8, 27, 19, 27 + dx * 6, 19 + dy * 6);
            c.Line((146, 102, 64), 1.3, 27 + dx * 6, 19 + dy * 6, 27 + dx * 7.8, 19 + dy * 7.8);
        }
        c.Oval((58, 38, 28), 27, 19, 1.2, 1.2);
        c.Line((234, 244, 244), 1.0, 20.6, 25.8, 24, 26.4, 29, 26.2, 33.4, 25.4);
        for (int i = 0; i < 20; i++) c.Oval(i % 3 == 0 ? (236, 206, 92) : i % 3 == 1 ? (240, 240, 226) : (108, 150, 66), 36 + c.Dice(i) * 12, 25 + c.Dice(i, 1) * 7, 0.45, 0.4);
    }

    /// <summary>Dorf im Winter: verschneite Dächer, Licht in den Fenstern, Rauch steigt auf.</summary>
    private static void WinterVillage(Canvas c)
    {
        c.Fade(0, 18, (92, 110, 148), (226, 200, 194));
        c.Area((158, 168, 194), 0, 14, 14, 8, 26, 12.6, 40, 6.6, 56, 12.4, 72, 7.4, 88, 12.8, 100, 8, 112, 12, 112, 20, 0, 20);
        c.Area((234, 236, 242), 9, 10.2, 14, 8, 18.6, 9.9, 15, 9.8, 13, 11);
        c.Area((234, 236, 242), 34, 9.1, 40, 6.6, 46.6, 9.2, 42, 9, 40, 10.6, 37, 9.2);
        c.Area((234, 236, 242), 66, 9.4, 72, 7.4, 78, 9.5, 74, 9.4, 71, 10.6);
        for (int i = 0; i < 34; i++) Fir(c, i * 3.4 + c.Dice(i, 8) * 2, 11 + c.Dice(i, 9) * 2.2, 7, (92, 108, 134), (150, 164, 186));
        c.Area((214, 220, 234), 0, 18.6, 20, 16.6, 44, 18, 70, 16.4, 92, 18, 112, 16.6, 112, 32, 0, 32);
        c.Area((236, 238, 244), 0, 22, 26, 20.4, 60, 22.4, 90, 20.6, 112, 22, 112, 32, 0, 32);
        Rgb snow = (246, 248, 252), lamp = (255, 206, 104);
        void Smoke(double x, double y)
        {
            for (int i = 0; i < 6; i++) c.Oval(Lerp((206, 196, 204), (168, 166, 188), i / 6.0), x + i * 1.1 + i * i * 0.16, y - i * 1.5, 0.8 + i * 0.32, 0.6 + i * 0.2);
        }
        foreach (var (x, y, w, wall, roof, plaster) in new (double, double, double, double, double, Rgb)[]
                 { (15, 20.4, 9, 4, 3.4, (150, 104, 74)), (33, 20, 8, 3.6, 3.4, (188, 164, 136)), (84, 20.2, 9, 4, 3.6, (164, 118, 84)), (99, 21, 8, 3.8, 3.2, (188, 164, 136)) })
        {
            c.Area((110, 88, 84), x + w * 0.66, y - wall - roof - 2, x + w * 0.8, y - wall - roof - 2, x + w * 0.8, y - wall, x + w * 0.66, y - wall);
            Smoke(x + w * 0.74, y - wall - roof - 2.8);
            House(c, x, y, w, wall, roof, plaster, (112, 74, 62), lamp, snow);
        }
        // Turm in der Mitte
        c.Area((172, 160, 158), 60, 21, 60, 9, 66, 9, 66, 21);
        c.Area((128, 118, 126), 64, 21, 64, 9, 66, 9, 66, 21);
        c.Area((98, 84, 94), 59, 9.2, 63, 1.4, 67, 9.2);
        c.Area(snow, 59, 9.2, 63, 1.4, 63.6, 5, 62, 9.2);
        c.Area(lamp, 61.6, 11.4, 63, 11.4, 63, 14, 61.6, 14);
        foreach (var (x, y, w, wall, roof, plaster) in new (double, double, double, double, double, Rgb)[]
                 { (44, 25, 13, 5.4, 5, (176, 134, 98)), (70, 25.4, 12, 5.2, 4.8, (206, 184, 154)) })
        {
            c.Area((116, 92, 86), x + w * 0.66, y - wall - roof - 2.4, x + w * 0.78, y - wall - roof - 2.4, x + w * 0.78, y - wall, x + w * 0.66, y - wall);
            Smoke(x + w * 0.72, y - wall - roof - 3.2);
            House(c, x, y, w, wall, roof, plaster, (120, 74, 58), lamp, snow);
            c.Area((78, 50, 38), x + w * 0.74, y, x + w * 0.74, y - wall * 0.6, x + w * 0.9, y - wall * 0.6, x + w * 0.9, y);
            c.Glow(x + w * 0.4, y - wall * 0.3, 8, (255, 214, 130), 0.4);
        }
        // zugefrorener Bach mit Steg
        c.Area((166, 192, 216), 24, 24, 34, 24.6, 40, 27.6, 56, 29, 66, 32, 34, 32, 26, 28);
        c.Line((216, 230, 242), 0.5, 29, 26, 36, 28.4, 48, 30.2);
        c.Line((104, 70, 50), 1.1, 27.6, 27, 38, 25.2);
        c.Line((250, 250, 253), 0.6, 27.6, 26.3, 38, 24.5);
        foreach (double t in (double[])[0, 0.33, 0.67, 1]) c.Line((84, 56, 42), 0.6, 27.8 + t * 10, 28 - t * 1.8, 27.8 + t * 10, 24.4 - t * 1.8);
        foreach (var (x, y, h) in new[] { (5.0, 11.0, 19.0), (12, 17, 13), (92, 15.4, 14.4), (107, 11.6, 19) }) Fir(c, x, y, h, (44, 70, 78), (222, 230, 240));
        for (int i = 0; i < 90; i++) c.Oval((252, 252, 255), c.Dice(i) * 112, c.Dice(i, 1) * 32, 0.32, 0.32);
    }

    /// <summary>Eine Herde zieht am Abend über die Ebene, tief steht die Sonne.</summary>
    private static void EveningHerd(Canvas c)
    {
        c.Fade(0, 12, (96, 54, 92), (214, 92, 62));
        c.Fade(12, 21, (214, 92, 62), (254, 204, 104));
        c.Glow(58, 15.6, 30, (255, 232, 150), 0.8);
        foreach (var (x, y, w) in new[] { (14.0, 5.0, 13.0), (24, 6.4, 9), (70, 4.4, 15), (82, 6, 9), (98, 9, 10), (60, 9.6, 8), (8, 10, 8) }) c.Oval((240, 132, 88), x, y, w, 0.8);
        foreach (var (x, y, w) in new[] { (18.0, 4.4, 9.0), (74, 3.8, 10), (99, 8.5, 6) }) c.Oval((146, 72, 96), x, y, w, 0.6);
        c.Oval((255, 246, 200), 58, 14.4, 6.2, 6.2);
        c.Area((166, 78, 72), 0, 18.4, 12, 15.4, 26, 18.6, 50, 19, 70, 17, 86, 14.4, 100, 17.6, 112, 15.6, 112, 22, 0, 22);
        c.Fade(20.6, 32, (190, 104, 54), (70, 38, 34));
        c.Oval((246, 176, 88), 58, 21.6, 16, 0.9);
        Rgb shape = (48, 26, 32);
        // zwei Bäume mit breiter Krone
        foreach (var (x, y, r) in new[] { (100.0, 10.0, 9.0), (8, 12.4, 6.4) })
        {
            c.Line(shape, r * 0.16, x, y + r * 1.3, x + r * 0.06, y + r * 0.4, x - r * 0.4, y);
            c.Line(shape, r * 0.12, x, y + r * 0.6, x + r * 0.5, y);
            c.Oval(shape, x, y - r * 0.1, r, r * 0.32);
            c.Oval(shape, x - r * 0.3, y - r * 0.32, r * 0.6, r * 0.26);
            c.Oval(shape, x + r * 0.36, y - r * 0.3, r * 0.5, r * 0.22);
        }
        foreach (var (x, y, k) in new[] { (96.0, 17.6, 0.34), (60, 17.2, 0.36), (69, 17.4, 0.3), (17, 16, 0.48), (84, 14.6, 0.6), (37, 13, 0.8) })
        {
            c.Oval((92, 48, 40), x + 4 * k, y + 17.6 * k, 13 * k, 0.9 * k);
            Bull(c, x, y, k, shape, shape, shape, false);
        }
        for (int i = 0; i < 90; i++)
        {
            double x = c.Dice(i) * 112, y = 28 + c.Dice(i, 1) * 4.4, h = 1.4 + c.Dice(i, 2) * 2.4;
            c.Line(i % 4 == 0 ? (148, 84, 50) : (50, 28, 30), 0.4, x, y, x + (c.Dice(i, 3) - 0.4) * 1.6, y - h);
        }
        foreach (var (x, y) in new[] { (66.0, 7.6), (70, 6.2), (73.6, 7.4), (77, 9) }) c.Line(shape, 0.45, x - 1.5, y - 0.8, x, y, x + 1.5, y - 0.8);
    }
}
