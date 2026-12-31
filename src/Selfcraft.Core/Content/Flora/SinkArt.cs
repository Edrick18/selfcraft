using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln der Pflanzen aus den Einsturztrichtern (<see cref="World.SinkPlants"/>), 32 × 32: die beiden Pflanzen im Ganzen (Fuß in der untersten Zeile), dahinter für Hand und Topf
/// ein Wedel des Farns und ein Blatt der Mondviole (Stiel in Zeile 16, Spitze in Zeile 30, Spalten 11 bis 21).
/// </summary>
internal static class SinkArt
{
    public const int Count = 4;

    private static readonly (double X, double Y, double Turn, double Size, int Shade)[] Leaflets = [.. FernLeaflets()];

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => index switch { 0 => Fern(x, y), 1 => Honesty(x, y), 2 => FernLeaf(x, y), _ => HeartLeaf(x, y) };

    private static (byte, byte, byte, byte) Tone(double r, double g, double b) => ((byte)System.Math.Clamp(r, 0, 255), (byte)System.Math.Clamp(g, 0, 255), (byte)System.Math.Clamp(b, 0, 255), 255);

    private static double Grain(int seed, int x, int y, double much) => (Hashing.Unit(seed, x, 0, y) - 0.5) * much;

    // ---------------- Frauenhaarfarn: haarfeine schwarze Stiele, daran lauter kleine Fächer ----------------

    private const int Stalks = 6;

    /// <summary>Punkt auf dem Stiel <paramref name="k"/>, vom Fuß (0) bis zur überhängenden Spitze (1).</summary>
    private static (double X, double Y) OnStalk(int k, double t)
    {
        double spread = (k - (Stalks - 1) / 2.0) / ((Stalks - 1) / 2.0), high = 27 - System.Math.Abs(spread) * 11 + (Hashing.Unit(9743, k, 0, 0) - 0.5) * 4;
        return (16 + spread * (0.5 + 14.3 * t), 31.5 - high * (1.25 * t - 0.25 * t * t * t * (1 + System.Math.Abs(spread))));
    }

    private static IEnumerable<(double, double, double, double, int)> FernLeaflets()
    {
        for (int k = 0; k < Stalks; k++)
        for (int i = 0; i < 7; i++)
        {
            double t = 0.38 + i * 0.103;
            var (x, y) = OnStalk(k, t);
            double side = i == 6 ? 0 : (i & 1) == 0 ? -1 : 1;
            yield return (x + side * 1.7, y - 0.3 + Hashing.Unit(9743, k, i, 1) * 0.8, side, 1.15 + Hashing.Unit(9743, k, i, 2) * 0.4, (int)(Hashing.Unit(9743, k, i, 3) * 3));
        }
    }

    private static (byte, byte, byte, byte) Fern(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, n = Grain(9744, x, y, 12);
        for (int i = Leaflets.Length - 1; i >= 0; i--)
        {
            var (cx, cy, side, size, shade) = Leaflets[i];
            // ein Fächer: schmal am Stiel, außen breit mit gekerbtem Rand
            double dx = (px - cx) * (side == 0 ? 1 : side), dy = py - cy, r = System.Math.Sqrt(dx * dx + dy * dy);
            if (r > size || side != 0 && dx < -size * 0.5 && System.Math.Abs(dy) > 0.6) continue;
            double light = shade * 13 - 12 + (dy < 0 ? 12 : -8) + (r > size - 0.7 ? 8 : 0) + n;
            return Tone(100 + light * 0.8, 136 + light * 0.9, 80 + light * 0.6);
        }
        for (int k = 0; k < Stalks; k++)
            for (double t = 0; t <= 1; t += 0.02)
            {
                var (sx, sy) = OnStalk(k, t);
                if (System.Math.Abs(px - sx) < 0.5 && System.Math.Abs(py - sy) < 0.6) return Tone(70 + n, 58 + n, 44 + n * 0.5);
            }
        return default;
    }

    private static (byte, byte, byte, byte) FernLeaf(int x, int y)
    {
        if (y is < 16 or > 30 || x is < 11 or > 21) return default;
        int row = y - 16, d = System.Math.Abs(x - 16);
        double n = Grain(9745, x, y, 14);
        if (d == 0 && row < 13) return Tone(54 + n, 42 + n, 36);
        // versetzte kleine Fächer links und rechts, dazwischen Lücken
        int r = row + (x < 16 ? 0 : 2), lobe = r % 4;
        double wide = row < 3 ? 0 : row > 11 ? 2.2 : 4.4;
        if (d > wide || lobe == 3 || lobe != 1 && d is 1 || lobe != 1 && d > wide - 1) return row >= 13 && d <= 1 ? Tone(112 + n, 170 + n, 84) : default;
        return Tone(100 + n + d * 4, 158 + n + (lobe == 0 ? 12 : -4), 74 + n * 0.5);
    }

    // ---------------- Mondviole: herzförmige gezähnte Blätter, oben lockere Trauben blasser Blüten mit vier Blättern ----------------

    private static readonly (double X, double Top, double Lean)[] Stems = [(15.6, 5, -0.03), (12.2, 10, -0.22), (19.8, 8.5, 0.2)];

    private static (byte, byte, byte, byte) Honesty(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, n = Grain(9746, x, y, 14);
        for (int s = 0; s < Stems.Length; s++)
        {
            var (sx, top, lean) = Stems[s];
            for (int k = 0; k < 7; k++)
            {
                double a = k * 2.4 + s, away = k == 0 ? 0 : 1.6 + (k & 1) * 1.9, fx = sx + lean * (31 - top) + System.Math.Cos(a) * away * 1.25, fy = top + 0.5 + System.Math.Sin(a) * away * 0.85;
                double dx = px - fx, dy = py - fy, far = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)), near = System.Math.Min(System.Math.Abs(dx), System.Math.Abs(dy));
                if (far > 1.75 || near > 0.95) continue;
                if (far < 0.55) return Tone(206 + n * 0.4, 190 + n * 0.4, 120);
                double light = (k % 3) * 8 - 8 + (dy < 0 ? 8 : -6) + n * 0.6;
                return Tone(204 + light, 182 + light, 226 + light * 0.6);
            }
        }
        for (int s = 0; s < Stems.Length; s++)
        {
            var (sx, top, lean) = Stems[s];
            for (int k = 0; k < 5; k++)
            {
                double fy = 28.5 - k * 3.7 - s, up = 31 - fy, side = (k + s & 1) == 0 ? 1 : -1, size = 4.3 - k * 0.42;
                if (fy < top + 5) break;
                double dx = (px - sx - lean * up) * side - 0.8, dy = py - fy + dx * 0.28; // das Blatt hängt nach außen etwas über
                if (dx < -0.3 || dx > size * 1.5) continue;
                double t = dx / (size * 1.5), half = size * 0.62 * System.Math.Pow(1 - t, 0.75) * System.Math.Min(1, 0.55 + t * 4) + ((int)(dx * 1.4) & 1) * 0.35;
                if (System.Math.Abs(dy) > half) continue;
                double light = (dy < 0 ? 12 : -10) + (System.Math.Abs(dy) < 0.5 ? 18 : 0) + s * 5 - k * 2 + n;
                return Tone(62 + light * 0.8, 116 + light, 60 + light * 0.6);
            }
        }
        foreach (var (sx, top, lean) in Stems)
            if (py > top && System.Math.Abs(px - sx - lean * (31 - py)) < 0.62) return Tone(94 + n, 118 + n, 72 + n * 0.5);
        return default;
    }

    private static (byte, byte, byte, byte) HeartLeaf(int x, int y)
    {
        if (y is < 16 or > 30 || x is < 11 or > 21) return default;
        int row = y - 16;
        ReadOnlySpan<double> half = [0.6, 0.6, 3.6, 4.9, 5.3, 5.3, 5.1, 4.7, 4.2, 3.6, 3, 2.4, 1.8, 1.2, 0.6];
        double side = System.Math.Abs(x - 16), n = Grain(9747, x, y, 12);
        if (side > half[row] + (row % 2 == 0 && row > 3 ? 0.4 : 0)) return default;
        if (side < 0.6) return Tone(112 + n, 146 + n, 88);
        double light = (x < 16 ? 10 : -10) + ((row + (int)side) % 4 == 0 ? 14 : 0) + (side > half[row] - 1 ? -14 : 0) + n;
        return Tone(62 + light * 0.8, 116 + light, 60 + light * 0.6);
    }
}
