using System;

namespace Selfcraft.Core.Audio;

/// <summary>Holzstampfer auf Erde: ein dumpfer, satter Stoß, danach rieseln Krümel. Ist die Erde fest, klingt derselbe Schlag kürzer, heller und hohl.</summary>
public static partial class Synth
{
    private static float[]? OnEarth(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.EarthRam:
            {
                var x = Buf(0.55);
                Tone(x, 0, 92 * p, 0.055, 1.1, 48 * p); // der Stoß im Boden
                Mix(x, Env(Low(Noise(0.2, rng), 340 * p), 0.002, 0.04), 0, 1.9); // lose Erde gibt nach
                Mix(x, Env(Band(Noise(0.06, rng), 620 * p, 1.2), 0.001, 0.012), 0.002, 0.7); // Holz
                Grains(x, rng, 16, 0.32, 0.03, 700, 2600, 0.1, 2);
                return x;
            }
            case Sound.EarthSet:
            {
                var x = Buf(0.5);
                Tone(x, 0, 128 * p, 0.05, 1.1, 70 * p);
                Mix(x, Env(Low(Noise(0.14, rng), 520 * p), 0.001, 0.024), 0, 1.6);
                Tone(x, 0.001, 310 * p, 0.035, 0.42, 270 * p); // der Klotz prallt ab
                Mix(x, Env(Band(Noise(0.04, rng), 980 * p, 1.4), 0.0008, 0.008), 0, 0.8);
                Grains(x, rng, 7, 0.24, 0.04, 900, 2800, 0.07, 2);
                return x;
            }
            default: return null;
        }
    }
}
