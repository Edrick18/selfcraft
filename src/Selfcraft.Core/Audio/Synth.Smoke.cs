using System;

namespace Selfcraft.Core.Audio;

/// <summary>Räuchern: ein Stück am Haken und das leise Schwelen der Pfanne.</summary>
public static partial class Synth
{
    internal static SoundInfo SmokeInfo(Sound s) => s == Sound.LoopSmolder ? new(1, 0.2f, 9, true) : new(4, 0.32f, 12);

    private static float[]? Smoking(Sound sound, Random rng)
    {
        double p = 0.92 + rng.NextDouble() * 0.16;
        switch (sound)
        {
            case Sound.SmokeHook:
            {
                // die Bronze klingt kurz an, die Schnur ruckt, dann pendelt das Stück und die Stange knarrt
                var x = Buf(0.5);
                Bell(x, 1480 * p, 0.05, 0.2);
                Mix(x, Env(Band(Noise(0.03, rng), 3200 * p, 1.2), 0.0005, 0.005), 0, 0.5);
                Mix(x, Env(Low(Noise(0.09, rng), 520 * p), 0.004, 0.025), 0.03, 0.9);
                Creak(x, rng, 0.12, 0.26, 260 * p, 330 * p, 0.16);
                return x;
            }
            case Sound.LoopSmolder:
            {
                // kaum mehr als ein Atmen, darin ab und zu ein leises Knistern
                var bed = Low(High(Noise(4.25, rng), 160), 620);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.1f;
                var x = Looped(bed, 0.25);
                Crackle(x, rng, 9, 1000, 3600, 0.5);
                Crackle(x, rng, 2, 500, 1200, 0.7);
                return x;
            }
            default:
                return null;
        }
    }
}
