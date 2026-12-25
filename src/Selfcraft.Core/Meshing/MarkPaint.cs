using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Zeichnet Marker und Erzproben für die Karte, in genau der Größe, in der sie zu sehen sind, wie mit Tinte und Erdfarben von Hand aufgetragen: harte Kanten,
/// wenige Töne, ein Strich, der etwas zittert. Jede Form ist gerechnet (Abstand zum Rand), darum bleibt sie in jeder Größe erkennbar. Alle haben einen Rand aus
/// Tinte und darum einen hellen Saum; so heben sie sich von Pergament, hellem Sand und dunklem Wald ab. Ergebnis: RGBA, <c>size × size</c>.
/// </summary>
public static partial class MarkPaint
{
    private const int Dark = 0x24150A, Halo = 0xF1E2BC, Gold = 0xC89C53;

    // ---------------- Abstände (innen kleiner als null), Einheiten: das Feld reicht von −1 bis 1, y zeigt nach unten ----------------

    private static double Disc(double x, double y, double cx, double cy, double r) => System.Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

    private static double Box(double x, double y, double cx, double cy, double hx, double hy, double round = 0)
    {
        double dx = System.Math.Abs(x - cx) - hx + round, dy = System.Math.Abs(y - cy) - hy + round;
        double ox = System.Math.Max(dx, 0), oy = System.Math.Max(dy, 0);
        return System.Math.Sqrt(ox * ox + oy * oy) + System.Math.Min(System.Math.Max(dx, dy), 0) - round;
    }

    private static double Line(double x, double y, double ax, double ay, double bx, double by, double r)
    {
        double dx = bx - ax, dy = by - ay, t = System.Math.Clamp(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0, 1);
        return Disc(x, y, ax + dx * t, ay + dy * t, r);
    }

    private static double Poly(double x, double y, params ReadOnlySpan<(double X, double Y)> p)
    {
        double best = double.MaxValue;
        bool inside = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
        {
            best = System.Math.Min(best, Line(x, y, p[j].X, p[j].Y, p[i].X, p[i].Y, 0));
            if (p[i].Y > y != p[j].Y > y && x < (p[j].X - p[i].X) * (y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside;
        }
        return inside ? -best : best;
    }

    private static double Min(params ReadOnlySpan<double> d)
    {
        double m = double.MaxValue;
        foreach (double v in d) m = System.Math.Min(m, v);
        return m;
    }

    private const double None = 9;

    /// <summary>Umriss, dunkle Einzelheiten darin, helle Einzelheiten.</summary>
    private static (double Shape, double Deep, double Light) Drawing(MarkIcon icon, double x, double y)
    {
        double side = System.Math.Abs(x);
        switch (icon)
        {
            case MarkIcon.Home:
                return (Min(Poly(x, y, (0, -0.88), (0.95, 0.04), (-0.95, 0.04)), Box(x, y, 0, 0.42, 0.66, 0.46), Box(x, y, 0.55, -0.5, 0.13, 0.3)),
                    Min(Box(x, y, 0, 0.58, 0.19, 0.31), Line(x, y, -0.74, 0.06, 0.74, 0.06, 0.05)), None);
            case MarkIcon.Cave:
            {
                double ground = y - 0.8;
                double hill = System.Math.Max(Min(Disc(x, y, -0.12, 0.35, 0.86), Disc(x, y, 0.5, 0.52, 0.48)), ground);
                return (hill, System.Math.Max(Min(Disc(x, y, -0.1, 0.36, 0.42), Box(x, y, -0.1, 0.62, 0.42, 0.26)), ground), None);
            }
            case MarkIcon.Ore:
                return (Poly(x, y, (-0.5, -0.66), (0.28, -0.84), (0.88, -0.2), (0.72, 0.56), (0.02, 0.84), (-0.78, 0.52), (-0.9, -0.12)),
                    Min(Line(x, y, -0.5, -0.66, -0.12, -0.16, 0.05), Line(x, y, -0.12, -0.16, 0.88, -0.2, 0.05), Line(x, y, -0.12, -0.16, 0.02, 0.84, 0.05)),
                    Min(Poly(x, y, (-0.2, -0.56), (0.24, -0.66), (0.5, -0.36), (0.06, -0.33)), Poly(x, y, (-0.7, 0), (-0.42, -0.24), (-0.3, 0.12), (-0.5, 0.3))));
            case MarkIcon.Tree:
                return (Min(Poly(x, y, (0, -0.95), (0.5, -0.28), (-0.5, -0.28)), Poly(x, y, (0, -0.6), (0.68, 0.17), (-0.68, 0.17)),
                        Poly(x, y, (0, -0.2), (0.86, 0.62), (-0.86, 0.62)), Box(x, y, 0, 0.78, 0.15, 0.2)),
                    Min(Box(x, y, 0, 0.8, 0.15, 0.17), Line(x, y, -0.36, -0.26, 0.36, -0.26, 0.045), Line(x, y, -0.5, 0.19, 0.5, 0.19, 0.045)), None);
            case MarkIcon.Water:
                return (Min(Disc(x, y, 0, 0.3, 0.6), Poly(x, y, (0, -0.92), (0.53, 0.02), (-0.53, 0.02))), None,
                    System.Math.Max(Disc(x, y, 0, 0.3, 0.42), -Disc(x, y, 0.12, 0.2, 0.44)));
            case MarkIcon.Animal:
                return (Min(Disc(x, y, 0, 0.34, 0.38), Disc(side, y, 0.27, 0.52, 0.29), Disc(side, y, 0.71, -0.06, 0.215), Disc(side, y, 0.28, -0.56, 0.245)), None, None);
            case MarkIcon.Danger:
                return (Poly(x, y, (0, -0.8), (0.86, 0.68), (-0.86, 0.68)) - 0.08, Min(Line(x, y, 0, -0.28, 0, 0.2, 0.115), Disc(x, y, 0, 0.48, 0.12)), None);
            case MarkIcon.Ruin:
                return (Min(Box(x, y, 0, 0.8, 0.92, 0.13), Box(x, y, -0.5, 0, 0.23, 0.7), Box(x, y, -0.5, -0.72, 0.36, 0.14),
                        Poly(x, y, (0.26, 0.7), (0.26, -0.02), (0.42, -0.24), (0.52, 0), (0.72, -0.14), (0.72, 0.7))),
                    Min(Line(x, y, -0.5, -0.42, -0.5, 0.52, 0.055), Line(x, y, 0.49, 0.2, 0.49, 0.52, 0.055), Line(x, y, -0.78, 0.68, 0.78, 0.68, 0.04)), None);
            case MarkIcon.Chest:
                return (Min(Box(x, y, 0, -0.3, 0.86, 0.42, 0.26), Box(x, y, 0, 0.32, 0.86, 0.44)),
                    Min(Line(x, y, -0.84, -0.02, 0.84, -0.02, 0.06), Line(side, y, 0.56, -0.7, 0.56, 0.74, 0.045), Box(x, y, 0, 0.1, 0.2, 0.24)), Box(x, y, 0, 0.1, 0.11, 0.15));
            case MarkIcon.Field:
            {
                double ear = Min(Line(x, y, 0, 0.92, 0, -0.5, 0.075), Line(x, y, 0, -0.86, 0, -0.62, 0.14), Line(x, y, 0, 0.8, 0.5, 0.42, 0.07));
                for (int k = 0; k < 3; k++) ear = System.Math.Min(ear, Line(side, y, 0.13, -0.28 + k * 0.34, 0.42, -0.56 + k * 0.34, 0.135));
                return (ear, None, None);
            }
            case MarkIcon.Death:
                return (Min(Disc(x, y, 0, -0.2, 0.7), Box(x, y, 0, 0.54, 0.4, 0.32, 0.1)),
                    Min(Disc(side, y, 0.29, -0.13, 0.2), Poly(x, y, (0, 0.1), (0.1, 0.32), (-0.1, 0.32)), Line(side, y, 0.13, 0.56, 0.13, 0.86, 0.045)), None);
            case MarkIcon.Mushroom:
                return (Min(System.Math.Max(Disc(x, y, 0, 0.06, 0.9), y - 0.14), Box(x, y, 0, 0.48, 0.27, 0.42, 0.14)), Line(x, y, -0.7, 0.14, 0.7, 0.14, 0.05),
                    Min(Disc(x, y, -0.44, -0.26, 0.15), Disc(x, y, 0.08, -0.52, 0.17), Disc(x, y, 0.5, -0.16, 0.13)));
            case MarkIcon.Flower:
            {
                double bloom = None;
                for (int k = 0; k < 6; k++)
                    bloom = System.Math.Min(bloom, Disc(x, y, 0.4 * System.Math.Sin(k * System.Math.PI / 3), -0.28 - 0.4 * System.Math.Cos(k * System.Math.PI / 3), 0.25));
                return (Min(bloom, Disc(x, y, 0, -0.28, 0.3), Line(x, y, 0, 0.2, 0, 0.9, 0.085), Line(x, y, 0.04, 0.8, 0.46, 0.56, 0.11)), Disc(x, y, 0, -0.28, 0.19), None);
            }
            case MarkIcon.Reed:
                return (Min(Line(x, y, 0, 0.9, 0, -0.5, 0.07), Line(x, y, 0, -0.72, 0, -0.26, 0.17), Line(x, y, 0.06, 0.9, 0.56, 0.02, 0.07), Line(x, y, 0.56, -0.24, 0.56, 0.1, 0.14),
                    Poly(x, y, (-0.08, 0.92), (-0.72, -0.5), (-0.3, 0.12), (0.06, 0.8))), Min(Line(x, y, 0, -0.68, 0, -0.3, 0.09), Line(x, y, 0.56, -0.2, 0.56, 0.06, 0.06)), None);
            case MarkIcon.Berry:
            {
                double a = Disc(x, y, -0.4, 0.38, 0.4), b = Disc(x, y, 0.4, 0.42, 0.4), c = Disc(x, y, 0.02, -0.18, 0.4);
                return (Min(a, b, c, Poly(x, y, (0, -0.5), (0.24, -0.94), (0.74, -0.86), (0.5, -0.46))),
                    Min(System.Math.Abs(a), System.Math.Abs(b), System.Math.Abs(c)) - 0.045, Min(Disc(x, y, -0.52, 0.24, 0.11), Disc(x, y, 0.28, 0.28, 0.11), Disc(x, y, -0.1, -0.32, 0.11)));
            }
            case MarkIcon.Ground: // ein Spaten
                return (Min(Line(x, y, -0.27, -0.82, 0.27, -0.82, 0.12), Line(x, y, 0, -0.8, 0, 0.1, 0.11), Poly(x, y, (-0.48, -0.06), (0.48, -0.06), (0.46, 0.46), (0, 0.95), (-0.46, 0.46))),
                    Line(x, y, 0, 0.06, 0, 0.5, 0.05), None);
            case MarkIcon.Hive:
                return (Min(Box(x, y, 0, -0.66, 0.34, 0.24, 0.2), Box(x, y, 0, -0.24, 0.62, 0.26, 0.2), Box(x, y, 0, 0.2, 0.84, 0.26, 0.2), Box(x, y, 0, 0.62, 0.76, 0.26, 0.16)),
                    Min(Line(x, y, -0.36, -0.46, 0.36, -0.46, 0.04), Line(x, y, -0.66, -0.03, 0.66, -0.03, 0.04), Line(x, y, -0.78, 0.4, 0.78, 0.4, 0.04), Disc(x, y, 0, 0.62, 0.2)), None);
            case MarkIcon.Boat:
                return (Min(Poly(x, y, (-0.94, 0.3), (0.94, 0.3), (0.6, 0.84), (-0.6, 0.84)), Line(x, y, 0, -0.86, 0, 0.3, 0.07), Poly(x, y, (0.1, -0.86), (0.78, 0.12), (0.1, 0.12)),
                    Poly(x, y, (-0.1, -0.6), (-0.1, 0.12), (-0.62, 0.12))), Line(x, y, -0.74, 0.5, 0.74, 0.5, 0.045), None);
            default: // Nadel
                return (Min(Disc(x, y, 0, -0.32, 0.56), Poly(x, y, (-0.5, -0.07), (0.5, -0.07), (0, 0.93))), Disc(x, y, 0, -0.32, 0.22), None);
        }
    }

    // ---------------- Farben ----------------

    private static (double R, double G, double B) Of(int rgb) => (rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255);

    private static (double R, double G, double B) Blend((double R, double G, double B) a, (double R, double G, double B) b, double k) =>
        (a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k);

    private static double Bright((double R, double G, double B) c) => (c.R * 0.3 + c.G * 0.59 + c.B * 0.11) / 255;

    /// <summary>
    /// Eine gewählte Farbe, wie sie als Erdfarbe auf dem Papier aussieht: Was leuchtet, wird matter, alles eine Spur wärmer. Gespeichert und verglichen wird immer die
    /// gewählte.
    /// </summary>
    public static int Pigment(int rgb)
    {
        var c = Of(rgb);
        double most = System.Math.Max(c.R, System.Math.Max(c.G, c.B)), least = System.Math.Min(c.R, System.Math.Min(c.G, c.B)), full = most == 0 ? 0 : (most - least) / most;
        double grey = Bright(c) * 255, keep = full <= 0.45 ? 1 : (0.45 + (full - 0.45) * 0.45) / full;
        c = Blend(Blend((grey, grey, grey), c, keep), Of(0x9A7446), 0.1);
        return (int)(c.R + 0.5) << 16 | (int)(c.G + 0.5) << 8 | (int)(c.B + 0.5);
    }

    private static void Put(byte[] rgba, int at, (double R, double G, double B) c, double alpha)
    {
        (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = ((byte)System.Math.Clamp(c.R + 0.5, 0, 255), (byte)System.Math.Clamp(c.G + 0.5, 0, 255), (byte)System.Math.Clamp(c.B + 0.5, 0, 255), (byte)(alpha * 255 + 0.5));
    }

    /// <summary>Fester Zufall je Stelle, 0 bis 1.</summary>
    private static double Noise(int x, int y, int seed)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
        h = (h ^ h >> 13) * 1274126177u;
        return ((h ^ h >> 16) & 0xffff) / 65535.0;
    }

    /// <summary>So weit (Bildpunkte) weicht der Rand an dieser Stelle ab: Die Hand zittert, immer über drei Bildpunkte gleich.</summary>
    private static double Shaky(int px, int py, int seed) => (Noise(px / 3, py / 3, seed) - 0.5) * 0.5;

    /// <summary>Pinselzüge: Die meisten Punkte behalten ihren Ton, waagerechte Stücke davon sind einen heller (1) oder dunkler (−1).</summary>
    private static int Brush(int px, int py, int seed) => Noise(px / 4 + py * 7, py, seed) switch { > 0.8 => 1, < 0.2 => -1, _ => 0 };

    private static (double R, double G, double B) Step((double R, double G, double B) c, int step) => step == 0 ? c : Blend(c, Of(step > 0 ? Halo : Dark), 0.14 * System.Math.Abs(step));

    /// <summary>Was an dieser Stelle liegt: innen die Farbe, darum <paramref name="rim"/> breit Tinte, darum einen Bildpunkt heller Saum, sonst nichts.</summary>
    private static void Ink(byte[] rgba, int at, double far, double rim, (double R, double G, double B) fill)
    {
        if (far < rim) Put(rgba, at, far < 0 ? fill : Of(Dark), 1);
        else if (far < rim + 1) Put(rgba, at, Of(Halo), 0.8);
    }

    /// <summary>Breite des dunklen Rands in Bildpunkten: auf kleinen Zeichen schmaler, damit innen Farbe bleibt.</summary>
    private static double RimOf(int size) => System.Math.Clamp(size / 13.0, 1.1, 3);

    /// <summary>Ein Marker in seiner Farbe; angeheftet trägt er oben rechts einen Knopf aus Ocker.</summary>
    public static byte[] Icon(MarkIcon icon, int rgb, int size, bool pinned = false)
    {
        var pixels = new byte[size * size * 4];
        double rim = RimOf(size), halo = 1, unit = (size / 2.0 - rim - halo) / 0.96;
        var fill = Of(Pigment(rgb));
        var deep = Bright(fill) > 0.32 ? Blend(fill, Of(Dark), 0.8) : Blend(fill, Of(Halo), 0.72); // auf dunkler Farbe helle Einzelheiten
        var light = Blend(fill, Of(Halo), 0.62);
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            double x = (px + 0.5 - size / 2.0) / unit, y = (py + 0.5 - size / 2.0) / unit, shaky = Shaky(px, py, (int)icon);
            var (shape, dark, bright) = Drawing(icon, x, y);
            var c = dark * unit + shaky < 0 ? deep : bright * unit + shaky < 0 ? light : Step(fill, Brush(px, py, (int)icon + 5) + (y < -0.25 ? 1 : y > 0.35 ? -1 : 0));
            double d = shape * unit + shaky;
            if (pinned)
            {
                double knob = Disc(x, y, 0.72, -0.72, 0.2) * unit;
                if (knob < rim * 0.8 + 0.3) c = Of(knob < 0.3 ? Gold : Dark); // sein eigener Rand liegt über dem Zeichen
                d = System.Math.Min(d, knob);
            }
            Ink(pixels, (py * size + px) * 4, d, rim, c);
        }
        return pixels;
    }

    /// <summary>Ein Farbfeld zum Auswählen: ein Klecks der Farbe, wie sie auf der Karte aussieht.</summary>
    public static byte[] Swatch(int rgb, int size)
    {
        var pixels = new byte[size * size * 4];
        double half = size / 2.0 - 1.5;
        var fill = Of(Pigment(rgb));
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            double y = (py + 0.5) / size * 2 - 1, d = Box(px + 0.5, py + 0.5, size / 2.0, size / 2.0, half, half, size * 0.24) + (Noise(px / 2, py / 2, rgb) - 0.5) * 2.2;
            if (d < 0) Put(pixels, (py * size + px) * 4, Step(fill, Brush(px, py, 3) + (y < -0.4 ? 1 : y > 0.5 ? -1 : 0)), 1);
        }
        return pixels;
    }

    // ---------------- Proben ----------------

    /// <summary>
    /// Die Erze, die an dieser Stelle am stärksten sind (Nummern in <see cref="OreScan.Kinds"/>), höchstens <see cref="MaxShares"/>; leer, wenn
    /// die Probe keine Spur fand.
    /// </summary>
    public static int[] Strongest(byte[] levels)
    {
        int best = levels.Max(l => l == OreTraces.Unknown ? 0 : l);
        return best == 0 ? [] : [.. Enumerable.Range(0, levels.Length).Where(k => levels[k] == best).Take(MaxShares)];
    }

    /// <summary>Mehr gleich starke Erze teilen sich einen Punkt nicht, sonst wären die Stücke nicht mehr zu erkennen.</summary>
    public const int MaxShares = 3;

    /// <summary>
    /// Eine Probe, wenn man alle Erze ansieht: ein Punkt in der Farbe des stärksten Erzes, so groß wie seine Stufe. Gleich starke Erze teilen
    /// sich den Punkt; ohne jede Spur bleibt ein kleiner, leerer Ring.
    /// </summary>
    public static byte[] Sample(byte[] levels, int size)
    {
        var top = Strongest(levels);
        if (top.Length == 0) return Level(0, 0, size);
        var pixels = new byte[size * size * 4];
        double rim = RimOf(size), r = (size / 2.0 - rim - 1) * LevelSize(levels[top[0]]);
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            // die Teile beginnen oben und gehen im Uhrzeigersinn; zwei liegen also rechts und links
            double turn = (System.Math.Atan2(px + 0.5 - size / 2.0, size / 2.0 - py - 0.5) / (2 * System.Math.PI) + 1) % 1;
            Ring(pixels, size, px, py, Of(Pigment(OreScan.Kinds[top[System.Math.Min((int)(turn * top.Length), top.Length - 1)]].Rgb)), r, rim);
        }
        return pixels;
    }

    /// <summary>So groß (Anteil des Felds) ist eine Probe dieser Stufe, wenn man nur ein Erz ansieht.</summary>
    private static double LevelSize(byte level) => level switch { OreTraces.Unknown => 0.26, 0 => 0.36, _ => 0.45 + 0.55 * level / OreTraces.MaxLevel };

    /// <summary>
    /// Farbe einer Stufe dieses Erzes: schwach ist dunkel, die höchste Stufe zeigt die volle Farbe. Auch helle Erze (Zinn, Salpeter) heben sich so
    /// vom Leder ab.
    /// </summary>
    public static int LevelRgb(int kind, byte level)
    {
        if (level == OreTraces.Unknown) return 0x8E8678;
        if (level == 0) return 0xE6D2A4;
        var c = Blend(Of(0x3A3230), Of(Pigment(OreScan.Kinds[kind].Rgb)), 0.16 + 0.84 * level / OreTraces.MaxLevel);
        return (int)c.R << 16 | (int)c.G << 8 | (int)c.B;
    }

    /// <summary>Eine Probe, wenn man nur das Erz <paramref name="kind"/> ansieht: Farbe und Größe nach der Stufe. Keine Spur: ein leerer Ring.</summary>
    public static byte[] Level(int kind, byte level, int size)
    {
        var pixels = new byte[size * size * 4];
        double rim = RimOf(size), r = (size / 2.0 - rim - 1) * LevelSize(level);
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++) Ring(pixels, size, px, py, Of(LevelRgb(kind, level)), r, rim);
        return pixels;
    }

    private static void Ring(byte[] pixels, int size, int px, int py, (double R, double G, double B) c, double r, double rim) =>
        Ink(pixels, (py * size + px) * 4, Disc(px + 0.5, py + 0.5, size / 2.0, size / 2.0, r), rim, c);
}
