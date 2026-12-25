using System;

namespace Selfcraft.Core.Audio;

/// <summary>Garten und Hof: hacken, säen, pflücken, ernten, melken, ausnehmen; dazu Eimer, zischende Glut, Metall in der Form, Waschpfanne.</summary>
public static partial class Synth
{
    internal static SoundInfo GardenInfo(Sound s) => s switch
    {
        Sound.HoeTill => new(4, 0.45f, 20),
        Sound.Strew => new(4, 0.32f, 12),
        Sound.Pluck => new(5, 0.34f, 12),
        Sound.Reap => new(4, 0.45f, 18),
        Sound.MilkPail => new(4, 0.36f, 14),
        Sound.Carve => new(3, 0.4f, 14),
        Sound.BucketFill => new(3, 0.45f, 16),
        Sound.Quench => new(4, 0.55f, 26),
        Sound.MetalPour => new(3, 0.5f, 18),
        _ => new(3, 0.36f, 14), // PanSwirl
    };

    private static float[]? Garden(Sound sound, Random rng)
    {
        double p = 0.92 + rng.NextDouble() * 0.16;
        switch (sound)
        {
            case Sound.HoeTill:
            {
                // das Blatt schlägt in die Erde und zieht sie heran
                var x = Buf(0.5);
                Tone(x, 0, 135 * p, 0.03, 0.8, 95 * p);
                Mix(x, Env(Low(Noise(0.12, rng), 760 * p), 0.001, 0.02), 0, 1.6);
                Mix(x, Env(Band(Noise(0.05, rng), 2300 * p, 1.2), 0.0008, 0.007), 0, 0.5);
                Mix(x, Shape(Low(High(Noise(0.3, rng), 250), 950 * p), 0.08, 0.18), 0.11, 1.3);
                Grains(x, rng, 24, 0.36, 0.018, 500 * p, 2300 * p, 0.45);
                return x;
            }
            case Sound.Strew:
            {
                // Körner rieseln aus der Hand auf die Krume
                var x = Buf(0.55);
                Mix(x, Shape(Band(Noise(0.18, rng), 2600 * p, 0.8), 0.05, 0.1), 0, 0.25);
                for (int i = 0; i < 42; i++)
                {
                    double at = 0.05 + rng.NextDouble() * rng.NextDouble() * 0.42;
                    Mix(x, Env(Band(Noise(0.012, rng), (900 + rng.NextDouble() * 2600) * p, 2), 0.0006, 0.0025), at, 0.5 + rng.NextDouble() * 0.6);
                }
                return x;
            }
            case Sound.Pluck:
            {
                // der Stiel gibt nach, der Zweig federt zurück
                var x = Buf(0.26);
                Mix(x, Env(Band(Noise(0.03, rng), 2100 * p, 2.2), 0.0006, 0.004), 0, 1.7);
                Tone(x, 0, 640 * p, 0.008, 0.4, 980 * p, 0.001);
                Grains(x, rng, 10, 0.16, 0.016, 2000 * p, 6000 * p, 0.5, 1.0);
                Mix(x, Env(High(Noise(0.2, rng), 2300), 0.025, 0.035), 0.01, 0.18);
                return x;
            }
            case Sound.Reap:
            {
                // ein Büschel Halme reißt ab und fällt
                var x = Buf(0.55);
                Mix(x, Shape(Low(Low(High(Noise(0.22, rng), 1300 * p), 4000), 5000), 0.03, 0.15), 0, 1.1);
                for (int i = 0; i < 13; i++)
                    Mix(x, Env(Band(Noise(0.02, rng), (1300 + rng.NextDouble() * 1900) * p, 2), 0.0006, 0.004), 0.015 + rng.NextDouble() * 0.11, 0.9);
                Grains(x, rng, 22, 0.24, 0.022, 1900 * p, 5600 * p, 0.45, 1.0);
                Mix(x, Env(Low(High(Noise(0.2, rng), 500), 2400 * p), 0.02, 0.05), 0.27, 0.6);
                return x;
            }
            case Sound.MilkPail:
            {
                // zwei Strahlen schießen in den Eimer, das Holz klingt hohl mit
                var x = Buf(0.95);
                foreach (double at in (double[])[0, 0.44 + rng.NextDouble() * 0.04])
                {
                    var jet = Band(Noise(0.24, rng), 2300 * p, 1.1);
                    Mix(x, Shape(jet, 0.06, 0.14), at, 1.2);
                    Mix(x, Shape(Band(Noise(0.24, rng), 620 * p, 4), 0.05, 0.16), at, 1.3);
                    Bubbles(x, rng, 5, at + 0.08, at + 0.3, 420 * p, 1000 * p, 0.12);
                }
                return x;
            }
            case Sound.Carve:
            {
                // das Messer zieht durch, es schmatzt dumpf
                var x = Buf(0.7);
                Mix(x, Shape(Band(Noise(0.26, rng), 1500 * p, 0.8), 0.07, 0.16), 0, 0.7);
                Mix(x, Shape(Low(Noise(0.3, rng), 520 * p), 0.05, 0.2), 0.24, 1.3);
                Bubbles(x, rng, 9, 0.2, 0.55, 190 * p, 560 * p, 0.2);
                Grains(x, rng, 7, 0.25, 0.01, 1200 * p, 3200 * p, 0.35, 2);
                return x;
            }
            case Sound.BucketFill:
            {
                // gluckst hinein, der Ton steigt, weil immer weniger Luft im Eimer ist
                var x = Buf(1.05);
                int parts = 9;
                for (int k = 0; k < parts; k++)
                {
                    double u = k / (double)(parts - 1);
                    var gulp = Band(Noise(0.16, rng), (430 + 620 * u) * p, 2.4);
                    Mix(x, Shape(gulp, 0.05, 0.08), 0.02 + 0.095 * k, 1.1 - 0.3 * u);
                    Bubbles(x, rng, 3, 0.02 + 0.095 * k, 0.12 + 0.095 * k, (360 + 420 * u) * p, (620 + 760 * u) * p, 0.24);
                }
                Mix(x, Shape(Band(Noise(0.9, rng), 1300 * p, 0.6), 0.1, 0.4), 0, 0.35);
                return x;
            }
            case Sound.Quench:
            {
                // Wasser trifft Glut: es zischt auf, brodelt und versiegt
                var x = Buf(1.7);
                var hiss = Low(High(Noise(1.6, rng), 1900 * p), 6800);
                for (int i = 0; i < hiss.Length; i++)
                {
                    double t = (double)i / Rate;
                    hiss[i] *= (float)(System.Math.Min(1, t / 0.03) * (0.72 * System.Math.Exp(-t / 0.22) + 0.28 * System.Math.Exp(-t / 0.7)));
                }
                Mix(x, hiss, 0, 1.3);
                Mix(x, Env(Low(Noise(0.4, rng), 480 * p), 0.004, 0.08), 0, 1.2);
                Bubbles(x, rng, 16, 0.05, 0.9, 240 * p, 820 * p, 0.12);
                Grains(x, rng, 20, 1.1, 0.008, 1800, 6000, 0.35, 2.5);
                return x;
            }
            case Sound.MetalPour:
            {
                // schwer und zäh in die Form, die Hitze faucht und die Form knistert
                var x = Buf(1.35);
                Mix(x, Shape(Low(Low(Noise(1.0, rng), 330 * p), 600), 0.12, 0.45), 0, 3.0);
                Bubbles(x, rng, 12, 0.05, 0.85, 130 * p, 360 * p, 0.28);
                Mix(x, Shape(Low(High(Noise(1.25, rng), 2400), 6000), 0.2, 0.8), 0.05, 0.28);
                Grains(x, rng, 22, 1.2, 0.008, 1700, 5200, 0.35, 2.5);
                return x;
            }
            case Sound.PanSwirl:
            {
                // Wasser und Sand kreisen im Blech, ein paar Steinchen klackern am Rand
                var x = Buf(1.0);
                var swirl = Low(Low(High(Noise(0.95, rng), 600), 2200 * p), 3400);
                for (int i = 0; i < swirl.Length; i++) swirl[i] *= (float)System.Math.Pow(0.5 - 0.5 * System.Math.Cos(2 * System.Math.PI * 2.3 * i / Rate), 1.4);
                Mix(x, Shape(swirl, 0.05, 0.25), 0, 1.1);
                Bubbles(x, rng, 7, 0.1, 0.8, 380 * p, 1000 * p, 0.12);
                for (int i = 0; i < 9; i++) Tone(x, 0.1 + rng.NextDouble() * 0.7, (1900 + rng.NextDouble() * 1600) * p, 0.007, 0.22, 0, 0.0008);
                return x;
            }
            default:
                return null;
        }
    }
}
