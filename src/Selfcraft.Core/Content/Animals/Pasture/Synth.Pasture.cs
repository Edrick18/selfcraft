namespace Selfcraft.Core.Audio;

/// <summary>Weidezaun (Content/Animals/Pasture), selbst gerechnet: das leise Ticken des Geräts und das Knacken beim Schlag.</summary>
public static partial class Synth
{
    public static SoundInfo PastureInfo(Sound s) => s == Sound.FenceTick ? new(3, 9) : new(3, 22);

    private static float[]? OfPasture(Sound sound, Random rng)
    {
        double p = 0.96 + rng.NextDouble() * 0.08;
        switch (sound)
        {
            case Sound.FenceTick:
            {
                // ein kleines Relais im Kunststoffgehäuse: zwei kurze Anschläge dicht hintereinander
                var x = Buf(0.09);
                Click(x, 0.002, 2600 * p, 0.0016, 1, rng);
                Click(x, 0.0135, 1750 * p, 0.0032, 0.55, rng);
                Click(x, 0.0145, 420 * p, 0.011, 0.35, rng); // das Gehäuse
                return x;
            }
            case Sound.FenceShock:
            {
                // der Funke: ein harter Knacks, ein paar kleinere hinterher, dazu das Schnarren der Litze
                var x = Buf(0.28);
                Click(x, 0.003, 3400 * p, 0.0022, 1, rng);
                Click(x, 0.004, 1150 * p, 0.006, 0.8, rng);
                double at = 0.016;
                for (int k = 0; k < 5; k++)
                {
                    at += 0.007 + rng.NextDouble() * 0.02;
                    Click(x, at, (2800 + rng.NextDouble() * 2400) * p, 0.0012, 0.5 * System.Math.Pow(0.72, k), rng);
                }
                for (int i = 0; i < x.Length; i++)
                {
                    double t = i / (double)Rate;
                    x[i] += (float)(0.16 * System.Math.Exp(-t / 0.055) * System.Math.Sin(2 * System.Math.PI * 196 * p * t + 1.4 * System.Math.Sin(2 * System.Math.PI * 392 * p * t)));
                }
                return Shape(x, 0.0005, 0.06);
            }
            default:
                return null;
        }
    }

    /// <summary>Ein Anschlag: ein Ton, der in <paramref name="decay"/> Sekunden auf ein Drittel fällt, mit etwas Rauschen vorn.</summary>
    private static void Click(float[] x, double at, double hz, double decay, double gain, Random rng)
    {
        int from = (int)(at * Rate), count = System.Math.Min(x.Length - from, (int)(decay * 7 * Rate));
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)Rate, fade = System.Math.Exp(-t / decay);
            x[from + i] += (float)(gain * fade * (0.75 * System.Math.Sin(2 * System.Math.PI * hz * t) + 0.5 * (rng.NextDouble() * 2 - 1) * fade));
        }
    }
}
