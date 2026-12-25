using System;

namespace Selfcraft.Core.Audio;

/// <summary>Siedepfanne: Meerwasser köchelt über dem Feuer, und Salz wird vom Boden gekratzt.</summary>
public static partial class Synth
{
    internal static SoundInfo SaltInfo(Sound s) => s == Sound.LoopSimmer ? new(1, 0.4f, 14, true) : new(3, 0.4f, 14);

    private static float[]? OfSalt(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.LoopSimmer:
            {
                // leises Zischen am heißen Rand, darin dicht an dicht kleine Blasen, die über dem Metall platzen
                var bed = Band(Noise(3.25, rng), 2400, 0.5);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.16f;
                var x = Looped(bed, 0.25);
                var pops = Buf(3.0);
                Bubbles(pops, rng, 60, 0, 2.9, 240, 720, 0.13);
                Bubbles(pops, rng, 34, 0, 2.92, 520, 1400, 0.06);
                MixWrap(x, pops, 0, 1.0);
                return x;
            }
            case Sound.SaltScrape:
            {
                // zwei Züge über das Blech, die Körner rieseln nach
                var x = Buf(0.75);
                foreach (var (at, gain) in new[] { (0.0, 1.0), (0.24, 0.8) })
                {
                    var pull = High(Band(Noise(0.2, rng), 3100 * p, 0.8), 900);
                    Swell(pull, 0.05, 0.09);
                    Mix(x, pull, at, 0.9 * gain);
                    Tone(x, at + 0.02, 620 * p, 0.09, 0.05 * gain);
                }
                Grains(x, rng, 46, 0.62, 0.006, 2600 * p, 7200 * p, 0.16);
                return x;
            }
            default:
                return null;
        }
    }
}
