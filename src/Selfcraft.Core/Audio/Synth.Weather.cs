using System;

namespace Selfcraft.Core.Audio;

/// <summary>Paket Weather: Hagel, Sandsturm, Besen.</summary>
public static partial class Synth
{
    private static float[]? OfWeather(Sound sound, Random rng)
    {
        if (sound == Sound.LoopSand) return SandRush(rng);
        if (sound == Sound.Sweep) return SweepStroke(rng);
        if (sound != Sound.LoopHail) return null;
        // Viele harte Körner auf Erde, Stein und Laub: ein dichtes Prasseln, darin einzelne nahe Körner, die klacken und nachspringen; unter allem das Rauschen
        const double length = 3.0;
        var x = Looped(Band(Noise(length + 0.25, rng), 2700, 0.5), 0.25);
        for (int i = 0; i < x.Length; i++) x[i] *= 0.16f;
        MixWrap(x, Looped(Low(Noise(length + 0.25, rng), 520), 0.25), 0, 0.22);
        for (int k = 0; k < 620; k++)
            MixWrap(x, Env(Band(Noise(0.014, rng), 1500 + rng.NextDouble() * 3400, 2.4), 0.0004, 0.003), rng.NextDouble() * length, 0.12 + 0.3 * rng.NextDouble() * rng.NextDouble());
        for (int k = 0; k < 46; k++)
        {
            double at = rng.NextDouble() * length, hz = 900 + rng.NextDouble() * 1500, loud = 0.35 + 0.35 * rng.NextDouble();
            for (int hop = 0; hop < 3; hop++)
            {
                var knock = Env(Band(Noise(0.03, rng), hz * (1 + 0.12 * hop), 4), 0.0005, 0.006);
                Tone(knock, 0, hz * 0.62, 0.006, 0.3, hz * 0.5);
                MixWrap(x, knock, (at + 0.075 * hop - 0.012 * hop * hop) % length, loud * System.Math.Pow(0.42, hop));
            }
        }
        return x;
    }

    /// <summary>Sand zischt über den Boden: feines Rauschen, das in langen Stößen an- und abschwillt, darunter der dumpfe Wind.</summary>
    private static float[] SandRush(Random rng)
    {
        const double length = 6.0;
        var hiss = Looped(Band(Noise(length + 0.5, rng), 4200, 0.6), 0.5);
        var body = Looped(Band(Noise(length + 0.5, rng), 900, 0.8), 0.5);
        var low = Looped(Low(Noise(length + 0.5, rng), 260), 0.5);
        for (int i = 0; i < hiss.Length; i++)
        {
            double t = i / (double)hiss.Length * System.Math.Tau; // ganze Wellen je Runde, damit die Schleife schließt
            double gust = 0.62 + 0.24 * System.Math.Sin(2 * t + 0.6) + 0.14 * System.Math.Sin(5 * t + 2.1), fine = 0.7 + 0.3 * System.Math.Sin(13 * t + 1);
            hiss[i] = (float)(hiss[i] * 0.5 * gust * fine + body[i] * 0.3 * gust + low[i] * 0.55 * (0.7 + 0.3 * gust));
        }
        return hiss;
    }

    /// <summary>Ein Strich mit dem Reisigbesen: viele Halme setzen an, ziehen durch und heben ab.</summary>
    private static float[] SweepStroke(Random rng)
    {
        double length = 0.42 + 0.08 * rng.NextDouble();
        var x = Band(Noise(length, rng), 2100 + 500 * rng.NextDouble(), 0.7);
        for (int i = 0; i < x.Length; i++)
        {
            double k = i / (double)x.Length;
            x[i] *= (float)(System.Math.Pow(System.Math.Sin(System.Math.PI * System.Math.Pow(k, 0.7)), 1.4) * (0.75 + 0.25 * System.Math.Sin(k * 90)));
        }
        return x;
    }
}
