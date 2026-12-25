using System;

namespace Selfcraft.Core.Audio;

/// <summary>Eis brechen: erst läuft ein Sprung durch die Decke und singt, dann bricht die Platte unter dem Bug und die Schollen reiben sich am Rumpf.</summary>
public static partial class Synth
{
    internal static SoundInfo IceInfo(Sound sound) => sound == Sound.IceCrack ? new(4, 0.4f, 60) : new(4, 0.55f, 44);

    private static float[]? BreakingIce(Sound sound, Random rng)
    {
        double p = 0.92 + rng.NextDouble() * 0.16;
        switch (sound)
        {
            case Sound.IceCrack:
            {
                // Ein Schnalzen, das im Eis weiterläuft: hohe Töne kommen vor den tiefen an, darum fällt es wie ein Pfeifen ab
                var x = Buf(1.1);
                Mix(x, Env(High(Noise(0.05, rng), 2200), 0.0004, 0.008), 0, 1.1);
                Tone(x, 0.004, 2600 * p, 0.035, 0.5, 620 * p, 0.001);
                Tone(x, 0.012, 1500 * p, 0.09, 0.45, 260 * p, 0.002);
                Tone(x, 0.03, 210 * p, 0.12, 0.55, 120 * p);
                // Verästelungen des Sprungs
                for (int k = 0; k < 5; k++)
                {
                    double at = 0.05 + System.Math.Pow(rng.NextDouble(), 1.4) * 0.5, hard = 0.6 - at * 0.7;
                    Mix(x, Env(Band(Noise(0.03, rng), (1700 + rng.NextDouble() * 2200) * p, 1.6), 0.0004, 0.006), at, hard);
                    Tone(x, at, (900 + rng.NextDouble() * 700) * p, 0.02, 0.22 * hard, 320 * p, 0.001);
                }
                Mix(x, Env(Low(Noise(0.8, rng), 240 * p), 0.02, 0.16), 0.02, 1.4); // es grollt übers Eis
                return x;
            }
            case Sound.IceCrush:
            {
                // der Bug sackt durch: dumpfer Bruch, Splittern, Knirschen am Rumpf, die Schollen kippen ins Wasser
                var x = Buf(1.7);
                Tone(x, 0, 88 * p, 0.14, 1.0, 52 * p);
                Mix(x, Env(Low(Noise(0.5, rng), 420 * p), 0.002, 0.07), 0, 2.4);
                Mix(x, Env(Band(Noise(0.12, rng), 1500 * p, 0.8), 0.0006, 0.02), 0, 1.3);
                Grains(x, rng, 46, 0.75, 0.03, 900 * p, 4600 * p, 0.55);
                Grains(x, rng, 22, 1.1, 0.07, 320 * p, 1100 * p, 0.6);
                var rub = Band(Noise(0.9, rng), 540 * p, 0.8);
                for (int i = 0; i < rub.Length; i++) rub[i] *= (float)(0.5 + 0.5 * System.Math.Sin(i * 2 * System.Math.PI * (13 + 5.0 * i / rub.Length) / Rate));
                Mix(x, Env(rub, 0.12, 0.25), 0.18, 0.8);
                Mix(x, Env(Band(Noise(0.4, rng), 780 * p, 0.7), 0.03, 0.09), 0.62, 0.7);
                Bubbles(x, rng, 12, 0.6, 0.8, 220 * p, 760 * p, 0.1);
                return x;
            }
            default: return null;
        }
    }
}
