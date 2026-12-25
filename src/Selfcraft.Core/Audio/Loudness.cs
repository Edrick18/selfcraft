namespace Selfcraft.Core.Audio;

/// <summary>
/// Lautheit, wie das Ohr sie hört (K-Bewertung nach ITU-R BS.1770): die lautesten 400 ms, in LUFS. Stereo zählt wie Mono gleicher Lautheit. Dieselbe
/// Messung wie im Werkzeug, mit dem die Dateien in <c>sounds/</c> fertig gemacht werden.
/// </summary>
public static class Loudness
{
    /// <summary>So laut ist jeder Rohklang. Wie laut er gespielt wird, sagt <see cref="Sounds.Level"/>.</summary>
    public const float Raw = -23;

    /// <summary>Leiser als alles, was ein Mensch hört: Stille.</summary>
    public const double Silence = -120;

    private const double WindowSeconds = 0.4;

    public static double ToDb(double factor) => factor <= 1e-6 ? Silence : 20 * System.Math.Log10(factor);

    public static double FromDb(double db) => System.Math.Pow(10, db / 20);

    /// <summary>Die lautesten 400 ms (Kürzeres: das Ganze). Mehrere Kanäle liegen verschränkt.</summary>
    public static double Of(ReadOnlySpan<float> x, int rate, int channels = 1)
    {
        var power = Power(x, rate, channels);
        int window = System.Math.Min(power.Length, (int)(rate * WindowSeconds));
        if (window == 0) return Silence;
        double sum = 0, most = 0;
        for (int i = 0; i < power.Length; i++)
        {
            sum += power[i];
            if (i >= window) sum -= power[i - window];
            if (i >= window - 1) most = System.Math.Max(most, sum);
        }
        return Lufs(most / window);
    }

    /// <summary>Lautheit über das Ganze und je Fenster von 400 ms (alle 100 ms eins).</summary>
    public static (double Whole, double[] Windows) Course(ReadOnlySpan<float> x, int rate, int channels = 1)
    {
        var power = Power(x, rate, channels);
        int window = (int)(rate * WindowSeconds), hop = rate / 10;
        if (power.Length < window) return (Silence, []);
        var windows = new double[(power.Length - window) / hop + 1];
        double all = 0;
        foreach (double p in power) all += p;
        for (int k = 0; k < windows.Length; k++)
        {
            double sum = 0;
            for (int i = k * hop; i < k * hop + window; i++) sum += power[i];
            windows[k] = Lufs(sum / window);
        }
        return (Lufs(all / power.Length), windows);
    }

    /// <summary>
    /// Lautheit eines Dauerklangs: was nur ein Zehntel der Zeit überschritten wird. Ein einzelner Schlag in einer halben Minute Regen macht ihn sonst
    /// vier dB leiser, als er klingt.
    /// </summary>
    public static double Lasting(ReadOnlySpan<float> x, int rate, int channels = 1)
    {
        var meter = new Meter(rate, channels);
        meter.Add(x);
        return meter.Lasting;
    }

    /// <summary>Misst einen Dauerklang Stück für Stück, ohne ihn ganz im Speicher zu haben.</summary>
    public sealed class Meter
    {
        private readonly int _channels, _hop;
        private readonly (Biquad Head, Biquad Ear)[] _filters;
        private readonly List<double> _steps = new(); // Leistung je 100 ms
        private double _sum;
        private int _count;

        public Meter(int rate, int channels)
        {
            (_channels, _hop) = (channels, rate / 10);
            _filters = new (Biquad, Biquad)[channels];
            for (int c = 0; c < channels; c++) _filters[c] = Weighting(rate);
        }

        /// <summary>Weitere Werte, die Kanäle verschränkt.</summary>
        public void Add(ReadOnlySpan<float> x)
        {
            for (int i = 0; i + _channels <= x.Length; i += _channels)
            {
                for (int c = 0; c < _channels; c++)
                {
                    ref var f = ref _filters[c];
                    double y = f.Ear.Next(f.Head.Next(x[i + c]));
                    _sum += y * y / _channels;
                }
                if (++_count < _hop) continue;
                _steps.Add(_sum / _hop);
                (_sum, _count) = (0, 0);
            }
        }

        public double Lasting
        {
            get
            {
                if (_steps.Count < 4) return _steps.Count == 0 ? Silence : Lufs(_steps.Average());
                var windows = new double[_steps.Count - 3];
                for (int i = 0; i < windows.Length; i++) windows[i] = (_steps[i] + _steps[i + 1] + _steps[i + 2] + _steps[i + 3]) / 4;
                System.Array.Sort(windows);
                return Lufs(windows[(int)(0.9 * (windows.Length - 1))]);
            }
        }
    }

    private static double Lufs(double power) => System.Math.Max(Silence, -0.691 + 10 * System.Math.Log10(power + 1e-12));

    /// <summary>Bewertete Leistung je Wert, über die Kanäle gemittelt.</summary>
    private static double[] Power(ReadOnlySpan<float> x, int rate, int channels)
    {
        var power = new double[x.Length / channels];
        for (int c = 0; c < channels; c++)
        {
            var (head, ear) = Weighting(rate);
            for (int i = 0; i < power.Length; i++)
            {
                double y = ear.Next(head.Next(x[i * channels + c]));
                power[i] += y * y / channels;
            }
        }
        return power;
    }

    /// <summary>Eine Anhebung der Höhen (Kopf), dann ein Hochpass (Ohr).</summary>
    private static (Biquad Head, Biquad Ear) Weighting(int rate)
    {
        double k = System.Math.Tan(System.Math.PI * 1681.974450955533 / rate), q = 0.7071752369554196;
        double high = System.Math.Pow(10, 3.999843853973347 / 20), band = System.Math.Pow(high, 0.4996667741545416), a = 1 + k / q + k * k;
        var head = new Biquad((high + band * k / q + k * k) / a, 2 * (k * k - high) / a, (high - band * k / q + k * k) / a, 2 * (k * k - 1) / a, (1 - k / q + k * k) / a);
        k = System.Math.Tan(System.Math.PI * 38.13547087602444 / rate);
        q = 0.5003270373238773;
        a = 1 + k / q + k * k;
        return (head, new Biquad(1, -2, 1, 2 * (k * k - 1) / a, (1 - k / q + k * k) / a));
    }

    private struct Biquad(double b0, double b1, double b2, double a1, double a2)
    {
        private double _x1, _x2, _y1, _y2;

        public double Next(double x)
        {
            double y = b0 * x + b1 * _x1 + b2 * _x2 - a1 * _y1 - a2 * _y2;
            (_x2, _x1, _y2, _y1) = (_x1, x, _y1, y);
            return y;
        }
    }
}
