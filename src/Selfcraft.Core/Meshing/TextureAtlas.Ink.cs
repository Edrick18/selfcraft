using System.Globalization;

namespace Selfcraft.Core.Meshing;

public static partial class TextureAtlas
{
    /// <summary>
    /// Malfläche über mehrere Kacheln, für Zeichnungen und Reliefs (<c>TextureAtlas.Overlays.cs</c>): Striche, Flächen und Kreise in Pixeln, Punkte als "x,y x,y". Gemalt wird
    /// Deckkraft 0–1; ist <see cref="Level"/> gesetzt, stattdessen die Höhe einer Relieffläche.
    /// </summary>
    private sealed class Ink(int wide, int high)
    {
        public readonly int W = wide * TileSize, H = high * TileSize;
        private readonly double[] _a = new double[wide * TileSize * high * TileSize];

        /// <summary>Höhe 0–3, die jetzt aufgetragen wird; −1 malt Deckkraft.</summary>
        public int Level = -1;

        /// <summary>Wegnehmen statt auftragen.</summary>
        public bool Cut;

        public double Strength = 1;

        public double this[int x, int y]
        {
            get => x < 0 || y < 0 || x >= W || y >= H ? 0 : _a[y * W + x];
            set => _a[y * W + x] = value;
        }

        private void Put(int x, int y, double cover)
        {
            if (cover <= 0 || x < 0 || y < 0 || x >= W || y >= H) return;
            ref double a = ref _a[y * W + x];
            cover = System.Math.Min(1, cover);
            if (Level >= 0)
            {
                if (cover >= 0.5) a = Level;
            }
            else a = Cut ? a * (1 - cover) : System.Math.Max(a, cover * Strength);
        }

        private static (double X, double Y)[] Points(string s) =>
            [.. s.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(',')).Select(p => (double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture)))];

        /// <summary>Weiche Linie durch alle Punkte (Catmull-Rom).</summary>
        private static (double X, double Y)[] Smooth((double X, double Y)[] p, bool closed)
        {
            if (p.Length < 3) return p;
            var line = new List<(double, double)>();
            int n = p.Length;
            (double X, double Y) At(int i) => closed ? p[(i % n + n) % n] : p[System.Math.Clamp(i, 0, n - 1)];
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                var (a, b, c, d) = (At(i - 1), At(i), At(i + 1), At(i + 2));
                for (int k = 0; k < 8; k++)
                {
                    double t = k / 8.0, t2 = t * t, t3 = t2 * t;
                    double Mix(double q, double r, double s, double u) => 0.5 * (2 * r + (s - q) * t + (2 * q - 5 * r + 4 * s - u) * t2 + (3 * r - q - 3 * s + u) * t3);
                    line.Add((Mix(a.X, b.X, c.X, d.X), Mix(a.Y, b.Y, c.Y, d.Y)));
                }
            }
            if (!closed) line.Add(p[^1]);
            return [.. line];
        }

        /// <summary>Gefüllte Fläche mit weichem Umriss; <paramref name="edge"/> &gt; 0 zieht den Umriss nach.</summary>
        public Ink Blob(string points, double fill = 1, double edge = 0) => Fill(Smooth(Points(points), true), fill, edge);

        /// <summary>Gefüllte Fläche mit Ecken.</summary>
        public Ink Poly(string points, double fill = 1, double edge = 0) => Fill(Points(points), fill, edge);

        public Ink Fill((double X, double Y)[] p, double fill, double edge)
        {
            double was = Strength;
            if (fill > 0)
            {
                Strength = was * fill;
                int x0 = (int)p.Min(q => q.X), x1 = (int)p.Max(q => q.X) + 1, y0 = (int)p.Min(q => q.Y), y1 = (int)p.Max(q => q.Y) + 1;
                for (int y = System.Math.Max(0, y0); y <= System.Math.Min(H - 1, y1); y++)
                for (int x = System.Math.Max(0, x0); x <= System.Math.Min(W - 1, x1); x++)
                {
                    int hit = 0;
                    for (int s = 0; s < 16; s++)
                        if (Inside(p, x + (s % 4 + 0.5) / 4, y + (s / 4 + 0.5) / 4)) hit++;
                    Put(x, y, hit / 16.0);
                }
                Strength = was;
            }
            if (edge > 0) Stroke([.. p, p[0]], edge, edge);
            return this;
        }

        private static bool Inside((double X, double Y)[] p, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if (p[i].Y > y != p[j].Y > y && x < (p[j].X - p[i].X) * (y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside;
            return inside;
        }

        /// <summary>Gerade Striche von Punkt zu Punkt; <paramref name="end"/>: Breite am Ende, sonst gleich.</summary>
        public Ink Line(string points, double width, double end = -1) => Stroke(Points(points), width, end < 0 ? width : end);

        /// <summary>Geschwungener Strich durch die Punkte.</summary>
        public Ink Curve(string points, double width, double end = -1) => Stroke(Smooth(Points(points), false), width, end < 0 ? width : end);

        public Ink Stroke((double X, double Y)[] p, double width, double end)
        {
            double pad = System.Math.Max(width, end) / 2 + 1;
            int x0 = System.Math.Max(0, (int)(p.Min(q => q.X) - pad)), x1 = System.Math.Min(W - 1, (int)(p.Max(q => q.X) + pad));
            int y0 = System.Math.Max(0, (int)(p.Min(q => q.Y) - pad)), y1 = System.Math.Min(H - 1, (int)(p.Max(q => q.Y) + pad));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                double best = -1;
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    double dx = p[i + 1].X - p[i].X, dy = p[i + 1].Y - p[i].Y, len = dx * dx + dy * dy;
                    double t = len == 0 ? 0 : System.Math.Clamp(((x + 0.5 - p[i].X) * dx + (y + 0.5 - p[i].Y) * dy) / len, 0, 1);
                    double ex = p[i].X + dx * t - x - 0.5, ey = p[i].Y + dy * t - y - 0.5;
                    double half = (width + (end - width) * (i + t) / (p.Length - 1)) / 2;
                    best = System.Math.Max(best, half - System.Math.Sqrt(ex * ex + ey * ey));
                }
                Put(x, y, best + 0.5);
            }
            return this;
        }

        public Ink Disc(double cx, double cy, double rx, double ry = -1)
        {
            if (ry < 0) ry = rx;
            for (int y = (int)(cy - ry - 1); y <= cy + ry + 1; y++)
            for (int x = (int)(cx - rx - 1); x <= cx + rx + 1; x++)
            {
                double ex = (x + 0.5 - cx) / rx, ey = (y + 0.5 - cy) / ry;
                Put(x, y, (1 - System.Math.Sqrt(ex * ex + ey * ey)) * System.Math.Min(rx, ry) + 0.5);
            }
            return this;
        }

        public Ink Ring(double cx, double cy, double r, double width)
        {
            for (int y = (int)(cy - r - width); y <= cy + r + width; y++)
            for (int x = (int)(cx - r - width); x <= cx + r + width; x++)
                Put(x, y, width / 2 - System.Math.Abs(System.Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy)) - r) + 0.5);
            return this;
        }

        public Ink Box(double x0, double y0, double x1, double y1) => Fill([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], 1, 0);

        /// <summary>Spirale von innen nach außen.</summary>
        public Ink Spiral(double cx, double cy, double from, double to, double turns, double width, double start = 0)
        {
            int n = (int)(turns * 24);
            var p = new (double, double)[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double r = from + (to - from) * i / n, a = start + i * System.Math.PI / 12;
                p[i] = (cx + System.Math.Cos(a) * r, cy + System.Math.Sin(a) * r);
            }
            return Stroke(p, width, width);
        }

        /// <summary>Danach mit dieser Höhe weiter.</summary>
        public Ink At(int level) { Level = level; return this; }

        /// <summary>Alles Folgende nimmt weg.</summary>
        public Ink Off() { Cut = true; return this; }

        public Ink On() { Cut = false; return this; }
    }
}
