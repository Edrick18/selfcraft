using System;

namespace Selfcraft.Core.Audio;

/// <summary>Gruppe Wiese: der Stößel im Butterfass.</summary>
public static partial class Synth
{
    internal static SoundInfo MeadowInfo(Sound s) => new(4, 14);

    private static float[]? OfMeadow(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.ChurnStroke:
            {
                // das Kreuz fährt durch die Milch, gluckst, unten stößt es dumpf auf den Boden, dann schwappt es nach
                var x = Buf(0.62);
                var slosh = Band(Noise(0.24, rng), 540 * p, 0.8);
                Swell(slosh, 0.13, 0.1);
                Mix(x, slosh, 0, 0.75);
                for (int i = 0; i < 4; i++) // Blasen steigen am Stab hoch
                    Tone(x, 0.05 + i * 0.045 + rng.NextDouble() * 0.02, (240 + rng.NextDouble() * 160) * p, 0.022, 0.34, (420 + rng.NextDouble() * 200) * p, 0.004);
                Tone(x, 0.2, 128 * p, 0.055, 1.1, 88 * p);
                Mix(x, Env(Low(Noise(0.09, rng), 620 * p), 0.001, 0.02), 0.2, 0.9);
                var back = Low(Band(Noise(0.3, rng), 760 * p, 0.7), 1500);
                Swell(back, 0.06, 0.2);
                Mix(x, back, 0.27, 0.4);
                return x;
            }
            case Sound.ElevatorStop:
            {
                // zwei Klinken fallen in die Kette, dann setzt sich das Holz
                var x = Buf(0.5);
                foreach (double at in (double[])[0, 0.085])
                {
                    Tone(x, at, 1650 * p, 0.03, 0.22, 1500 * p);
                    Tone(x, at, 930 * p, 0.045, 0.3, 880 * p);
                    Mix(x, Env(Band(Noise(0.05, rng), 2600 * p, 0.8), 0.0005, 0.008), at, 0.5);
                }
                Tone(x, 0.1, 104 * p, 0.09, 1.2, 74 * p);
                Mix(x, Env(Low(Noise(0.16, rng), 480 * p), 0.002, 0.035), 0.1, 0.9);
                return x;
            }
            default: return null;
        }
    }
}
