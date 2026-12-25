using System;

namespace Selfcraft.Core.Audio;

/// <summary>Glas, Eis und Schnee: Schritt und Bruch, dazu die Schaufel im Schnee.</summary>
public static partial class Synth
{
    internal static SoundInfo BrittleInfo(Sound s) => s switch
    {
        Sound.StepGlass or Sound.StepIce => new(4, 0.32f, 18),
        Sound.SnowScoop => new(4, 0.4f, 16),
        _ => new(4, 0.7f, 32), // BreakGlass, BreakIce
    };

    private static float[]? Brittle(Sound sound, Random rng)
    {
        double p = 0.9 + rng.NextDouble() * 0.2;
        switch (sound)
        {
            case Sound.StepGlass:
            {
                // die Scheibe tickt unter der Sohle und schwingt kaum nach
                var x = Buf(0.2);
                Mix(x, Env(Band(Noise(0.05, rng), 4200 * p, 1.4), 0.0006, 0.006), 0, 1.5);
                Tone(x, 0, 2350 * p, 0.024, 0.42, 0, 0.0006);
                Tone(x, 0, 3790 * p, 0.017, 0.26, 0, 0.0006);
                Tone(x, 0.001, 5480 * p, 0.01, 0.12, 0, 0.0006);
                Mix(x, Env(Low(Noise(0.12, rng), 380 * p), 0.002, 0.02), 0, 0.7);
                return x;
            }
            case Sound.BreakGlass:
            {
                // erst der Sprung, dann platzt die Scheibe, zuletzt klirren die Scherben am Boden
                var x = Buf(1.15);
                Mix(x, Env(High(Noise(0.12, rng), 2400), 0.0005, 0.016), 0, 1.3);
                Mix(x, Env(Band(Noise(0.1, rng), 1300 * p, 0.8), 0.0008, 0.014), 0, 0.9);
                for (int i = 0; i < 30; i++)
                {
                    double at = 0.004 + 0.3 * System.Math.Pow(rng.NextDouble(), 2.2);
                    Tone(x, at, (2100 + rng.NextDouble() * 5200) * p, 0.02 + rng.NextDouble() * 0.06, 0.3 * (1 - at * 2), 0, 0.0008);
                }
                for (int i = 0; i < 16; i++) // Scherben kommen auf und hüpfen einmal nach
                {
                    double at = 0.2 + rng.NextDouble() * 0.5, f = (2700 + rng.NextDouble() * 4300) * p, loud = 0.24 * (1.1 - at);
                    Tone(x, at, f, 0.03 + rng.NextDouble() * 0.03, loud, 0, 0.0008);
                    Tone(x, at + 0.06 + rng.NextDouble() * 0.05, f * 1.02, 0.02, loud * 0.45, 0, 0.0008);
                }
                Grains(x, rng, 26, 0.6, 0.01, 3000 * p, 8000 * p, 0.35, 3);
                return x;
            }
            case Sound.StepIce:
            {
                // hart und glatt, das Eis darunter antwortet hohl, manchmal knistert ein Haarriss
                var x = Buf(0.24);
                Mix(x, Env(Band(Noise(0.06, rng), 3100 * p, 1.2), 0.0008, 0.009), 0, 1.5);
                Tone(x, 0, 1250 * p, 0.022, 0.32, 760 * p, 0.0008);
                Tone(x, 0.002, 330 * p, 0.03, 0.3, 250 * p);
                Grains(x, rng, 2 + rng.Next(4), 0.13, 0.006, 2600 * p, 6200 * p, 0.35, 3);
                return x;
            }
            case Sound.BreakIce:
            {
                // ein trockener Knacks, dann Brocken: tiefer und stumpfer als Glas
                var x = Buf(0.85);
                Mix(x, Env(High(Noise(0.09, rng), 1700), 0.0005, 0.017), 0, 1.9);
                Tone(x, 0.002, 1900 * p, 0.03, 0.45, 520 * p, 0.0008);
                Tone(x, 0.004, 205 * p, 0.045, 0.24, 140 * p);
                Mix(x, Env(Low(Noise(0.3, rng), 460 * p), 0.002, 0.045), 0, 0.45);
                for (int i = 0; i < 15; i++)
                {
                    double at = 0.03 + 0.5 * System.Math.Pow(rng.NextDouble(), 1.4), f = (1150 + rng.NextDouble() * 2300) * p;
                    Tone(x, at, f, 0.012 + rng.NextDouble() * 0.02, 0.32 * (1 - at), f * 0.85, 0.0008);
                    Mix(x, Env(Band(Noise(0.03, rng), f, 1.6), 0.0006, 0.006), at, 0.5 * (1 - at));
                }
                Grains(x, rng, 34, 0.55, 0.014, 1200 * p, 5200 * p, 0.4, 1.8);
                return x;
            }
            case Sound.SnowScoop:
            {
                // das Blatt sticht knirschend ein, dann fällt der Schnee weich vom Rand
                var x = Buf(0.5);
                Grains(x, rng, 60, 0.2, 0.012, 700 * p, 3200 * p, 0.8, 1.1);
                Mix(x, Shape(Band(Noise(0.2, rng), 1700 * p, 0.7), 0.05, 0.12), 0, 0.7);
                Mix(x, Shape(High(Low(Low(Noise(0.22, rng), 480 * p), 900), 70), 0.03, 0.17), 0.24, 1.9);
                return x;
            }
            default:
                return null;
        }
    }
}
