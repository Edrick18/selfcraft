using System;

namespace Selfcraft.Core.Audio;

/// <summary>Rind und Halfter: ein tiefes, langes Muhen und das Knarren der Riemen mit klirrendem Ring.</summary>
public static partial class Synth
{
    internal static SoundInfo CattleInfo(Sound s) => s == Sound.CallCattle ? new(5, 0.5f, 40) : new(3, 0.4f, 14);

    private static float[]? Cattle(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.CallCattle:
            {
                // Mit geschlossenem Maul brummt es an, dann geht das Maul auf, der Ton steigt, steht und sackt am Ende ab
                double seconds = 1.45 + rng.NextDouble() * 0.75, high = 40 + rng.NextDouble() * 22, open = 0.2 + rng.NextDouble() * 0.08;
                double Hz(double u) => p * (92 + high * (u < 0.35 ? Smooth(u / 0.35) : u < 0.7 ? 1 - 0.12 * (u - 0.35) / 0.35 : 0.88 - 1.0 * Smooth((u - 0.7) / 0.3)));
                int seed = rng.Next(); // beide Stimmen schwingen genau gleich, nur das Maul steht anders
                var hum = Voice(new Random(seed), seconds, Hz, 0.02, 0.05, (190 * p, 3, 1), (420 * p, 4, 0.3));
                var moo = Voice(new Random(seed), seconds, Hz, 0.02, 0.12, (330 * p, 2.5, 1), (690 * p, 4, 0.8), (1180 * p, 5, 0.4), (2350, 7, 0.12));
                for (int i = 0; i < moo.Length; i++)
                {
                    double u = (double)i / moo.Length, wide = Smooth(u / open) * (1 - 0.75 * Smooth((u - 0.8) / 0.2)); // Maul auf, am Ende halb zu
                    moo[i] = (float)(hum[i] * 0.75 * (1 - wide) + moo[i] * wide);
                }
                Mix(moo, Shape(Band(Noise(seconds, rng), 520 * p, 1.2), 0.5, 0.4), 0, 0.12); // Atem
                return Shape(Waver(moo, 6.5 * p, 0.16), 0.12, 0.38);
            }
            case Sound.Halter:
            {
                // Leder gleitet durch den Ring, die Schnalle klirrt, der Knoten wird festgezogen
                var x = Buf(0.85);
                for (int k = 0; k < 3; k++)
                    Mix(x, Shape(Voice(rng, 0.09, u => (300 + 240 * u) * p, 0.5, 0.9, (900 * p, 3, 1), (1900 * p, 4, 0.7)), 0.02, 0.05), 0.02 + k * 0.17 + rng.NextDouble() * 0.05, 0.28);
                Grains(x, rng, 26, 0.55, 0.014, 900, 3600, 0.35, 1.4);
                foreach (double at in (double[])[0.24, 0.31, 0.52])
                {
                    Tone(x, at, 2650 * p, 0.07, 0.3);
                    Tone(x, at, 4180 * p, 0.045, 0.16);
                }
                Mix(x, Env(Low(Noise(0.12, rng), 700), 0.002, 0.03), 0.6, 1.1);
                return x;
            }
            default:
                return null;
        }

        static double Smooth(double t) => System.Math.Clamp(t, 0, 1) is var c ? c * c * (3 - 2 * c) : 0;
    }
}
