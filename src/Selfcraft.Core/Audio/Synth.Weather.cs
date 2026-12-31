using System;

namespace Selfcraft.Core.Audio;

/// <summary>Paket Weather: Hagel.</summary>
public static partial class Synth
{
    private static float[]? OfWeather(Sound sound, Random rng)
    {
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
}
