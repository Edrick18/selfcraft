using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Das Bild des Echolots: Jede Messung wird eine Spalte, die neueste steht rechts. Die Spalten liegen im Kreis in <see cref="Pixels"/>, geschrieben wird
/// immer nur eine; erst wenn der Grund aus dem Bild rutscht oder viel zu weit oben liegt, wechselt der Maßstab, und alle werden neu gezeichnet.
/// </summary>
public sealed class SounderScreen
{
    public const int Columns = 96, Rows = 64;

    /// <summary>Maßstäbe: so viele Blöcke Wasser passen ins Bild.</summary>
    public static readonly double[] Scales = [6, 9, 14, Sounder.Range];

    /// <summary>Alle so viele Blöcke eine Linie, die fünfte heller.</summary>
    public const int LineEvery = 2;

    /// <summary>Die obersten Zeilen: das Rauschen gleich unter dem Rumpf.</summary>
    private const int Clutter = 2;

    private readonly Sounding?[] _past = new Sounding?[Columns];
    private long _count;

    /// <summary>Rot, Grün, Blau; Zeile für Zeile von oben, in jeder Zeile <see cref="Columns"/> Punkte.</summary>
    public byte[] Pixels { get; } = new byte[Columns * Rows * 3];

    /// <summary>Die älteste Spalte: Sie steht links und wird als nächste überschrieben.</summary>
    public int Oldest => (int)(_count % Columns);

    public double Scale { get; private set; } = Scales[0];

    public SounderScreen() => Clear();

    /// <summary>Leeres Bild, wie nach dem Einschalten.</summary>
    public void Clear()
    {
        Array.Clear(_past);
        (_count, Scale) = (0, Scales[0]);
        for (int c = 0; c < Columns; c++) Draw(c, c);
    }

    /// <summary>Eine Messung anfügen; <c>true</c>, wenn sich dabei der Maßstab geändert hat und alles neu gezeichnet wurde.</summary>
    public bool Add(Sounding? s)
    {
        int column = Oldest;
        _past[column] = s;
        _count++;
        double deepest = 0; // von allem, was noch zu sehen ist: Sonst schnitte eine flache Stelle dem tiefen Grund links den Boden ab
        foreach (var p in _past)
            if (p is not null) deepest = System.Math.Max(deepest, p.Ground ?? Sounder.Range);
        double scale = deepest == 0 ? Scale : Fit(deepest, Scale);
        if (scale == Scale)
        {
            Draw(column, _count - 1);
            return false;
        }
        Scale = scale;
        for (int back = 0; back < Columns; back++) Draw(Wrap(_count - 1 - back), _count - 1 - back);
        return true;
    }

    private static int Wrap(long n) => (int)((n % Columns + Columns) % Columns);

    /// <summary>
    /// Maßstab für diese Tiefe. Größer wird er, bevor der Grund unten hinausläuft, kleiner erst, wenn reichlich Platz ist: An der Grenze springt das Bild
    /// nicht hin und her.
    /// </summary>
    public static double Fit(double ground, double scale)
    {
        const double full = 0.88, roomy = 0.68;
        if (ground > scale * full)
        {
            foreach (double s in Scales)
                if (ground <= s * full) return s;
            return Scales[^1];
        }
        foreach (double s in Scales)
            if (s < scale && ground < s * roomy) return s;
        return scale;
    }

    /// <summary>Zeile (auch gebrochen), in der diese Tiefe steht.</summary>
    public static double RowOf(double depth, double scale) => Clutter + depth / scale * (Rows - Clutter);

    private void Draw(int column, long tick)
    {
        Span<Dot> dots = stackalloc Dot[Rows];
        Paint(_past[column], Scale, tick, dots);
        for (int r = 0; r < Rows; r++)
        {
            int at = (r * Columns + column) * 3;
            (Pixels[at], Pixels[at + 1], Pixels[at + 2]) = (dots[r].R, dots[r].G, dots[r].B);
        }
    }

    public readonly record struct Dot(byte R, byte G, byte B);

    // ---------------- Malen ----------------

    private static readonly Dot Water = new(6, 18, 40), Line = new(26, 58, 88), LineFive = new(58, 104, 134), Noise = new(96, 132, 138);
    private static readonly Dot Weed = new(58, 158, 84), WeedDark = new(30, 96, 62), CloudThin = new(34, 122, 138), CloudThick = new(118, 220, 204);
    private static readonly Dot Faint = new(84, 178, 108), Middle = new(250, 206, 70), Strong = new(250, 92, 44);
    private static readonly Dot Crest = new(255, 238, 176), Rock = new(240, 142, 52), Mud = new(170, 128, 70), Below = new(58, 36, 32), Deep = new(28, 20, 26);

    /// <summary>Eine Spalte von oben nach unten. <paramref name="tick"/> gibt dem Rauschen in Wolke und Bewuchs seine Körnung; sie bleibt, solange die Spalte zu sehen ist.</summary>
    public static void Paint(Sounding? s, double scale, long tick, Span<Dot> dots)
    {
        double perRow = scale / (Rows - Clutter);
        for (int r = 0; r < Rows; r++)
        {
            double depth = (r + 0.5 - Clutter) * perRow;
            int lines = (int)System.Math.Floor(depth / LineEvery);
            var dot = depth > 0 && lines != (int)System.Math.Floor((depth - perRow) / LineEvery) && lines > 0 ? lines % 5 == 0 ? LineFive : Line : Water;
            if (s is not null)
            {
                double grain = Hashing.Unit(7711, (int)(tick & 0xFFFFF), r, 0);
                if (r < Clutter) dot = grain < (r == 0 ? 0.9 : 0.5) ? Noise : dot;
                if (s.Ground is { } ground && depth + perRow / 2 >= ground) dot = Bottom(depth - ground, perRow, s.Hard, grain);
                else
                {
                    dot = Weeds(s, depth, tick, grain, dot);
                    dot = Cloud(s, depth, grain, dot);
                    dot = Sickle(s, depth, perRow, dot);
                }
            }
            dots[r] = dot;
        }
    }

    /// <summary>Der Grund: Fels ein breites, grelles Band, Schlamm nur ein dünner Strich, der sich gleich verliert.</summary>
    private static Dot Bottom(double under, double perRow, float hard, double grain)
    {
        if (under < perRow * (hard > 0.6f ? 1.5 : 0.5)) return hard > 0.3f ? Crest : Blend(Mud, Crest, 0.35 + hard);
        double band = 0.12 + 1.1 * hard, into = under / band;
        if (into < 1) return Blend(hard > 0.3f ? Rock : Mud, Below, into * into);
        return Blend(Below, Deep, System.Math.Clamp((under - band) / 2 + (grain - 0.5) * 0.3, 0, 1));
    }

    /// <summary>Stängel vom Grund fast bis zur Fläche, jeder verschieden hoch.</summary>
    private static Dot Weeds(Sounding s, double depth, long tick, double grain, Dot under)
    {
        if (s.Weeds <= 0 || s.Ground is not { } ground) return under;
        double high = (0.45 + 0.5 * Hashing.Unit(7712, (int)(tick & 0xFFFFF), 0, 0)) * ground;
        if (ground - depth > high || Hashing.Unit(7713, (int)(tick & 0xFFFFF), 0, 0) > s.Weeds * 0.75) return under;
        return grain < 0.2 ? under : grain < 0.6 ? WeedDark : Weed;
    }

    private static Dot Cloud(Sounding s, double depth, double grain, Dot under)
    {
        double thick = 0;
        foreach (var f in s.Fish)
            if (f.Shoal) thick += f.Strength * System.Math.Max(0, 1 - System.Math.Abs(depth - f.Depth) / (0.4 + f.Length));
        return grain >= System.Math.Min(0.92, thick * 1.3) ? under : thick > 0.8 && grain < thick * 0.45 ? CloudThick : CloudThin;
    }

    /// <summary>Ein einzelner Fisch: je größer und je genauer unter dem Boot, desto dicker und röter.</summary>
    private static Dot Sickle(Sounding s, double depth, double perRow, Dot under)
    {
        double best = 0;
        foreach (var f in s.Fish)
        {
            if (f.Shoal) continue;
            double half = System.Math.Max(perRow * 0.5, (0.08 + 0.34 * f.Length) * (0.4 + 0.6 * f.Strength)), off = System.Math.Abs(depth - f.Depth);
            if (off <= half) best = System.Math.Max(best, (0.3 + 0.7 * f.Strength) * (1 - 0.45 * off / half) * (0.72 + 0.4 * f.Length));
        }
        return best <= 0 ? under : best < 0.42 ? Faint : best < 0.72 ? Middle : Strong;
    }

    private static Dot Blend(Dot a, Dot b, double t)
    {
        t = System.Math.Clamp(t, 0, 1);
        return new((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }
}
