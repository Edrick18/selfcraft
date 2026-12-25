using System;

namespace Selfcraft.Core.Audio;

/// <summary>Göpel: Der lange Zugbaum knarrt in seinen Verbindungen, und das Tier setzt Huf vor Huf auf den festgetretenen Boden.</summary>
public static partial class Synth
{
    internal static SoundInfo GinInfo(Sound s) => s == Sound.GinCreak ? new(4, 0.4f, 28) : new(5, 0.34f, 20);

    private static float[]? Gin(Sound sound, Random rng)
    {
        double p = 0.92 + rng.NextDouble() * 0.16;
        switch (sound)
        {
            case Sound.GinCreak:
            {
                // zwei Balken reiben tief aneinander, dann gibt die Bindung ein Stück nach: ein leises Knacken, das Seil zieht sich fest
                var x = Buf(1.15);
                double first = 0.42 + rng.NextDouble() * 0.2;
                Creak(x, rng, 0.02, first, 88 * p, 126 * p, 0.42);
                Creak(x, rng, first + 0.06, 0.34, 150 * p, 104 * p, 0.26);
                var rub = Low(High(Noise(0.95, rng), 160), 620 * p);
                Swell(rub, 0.3, 0.5);
                Mix(x, rub, 0, 0.22);
                Tone(x, first + 0.02, 210 * p, 0.02, 0.14);
                Grains(x, rng, 7, 0.8, 0.01, 700 * p, 1700 * p, 0.1);
                return x;
            }
            case Sound.Hoof:
            {
                // dumpfer Tritt, gleich darauf kippt die Klaue nach vorn ab und schiebt etwas Erde
                var x = Buf(0.34);
                Tone(x, 0, 96 * p, 0.045, 0.75, 58 * p);
                Mix(x, Env(Low(Noise(0.09, rng), 520 * p), 0.001, 0.022), 0, 1.25);
                Mix(x, Env(Band(Noise(0.05, rng), 1150 * p, 1.2), 0.0008, 0.008), 0.004, 0.5);
                Grains(x, rng, 9, 0.16, 0.01, 500 * p, 1900 * p, 0.12);
                return x;
            }
            default:
                return null;
        }
    }
}
