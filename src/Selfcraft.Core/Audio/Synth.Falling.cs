using System;

namespace Selfcraft.Core.Audio;

/// <summary>Sand und Kies rutschen los und kommen unten auf: Sand zischt und rieselt, Kies prasselt und klackert.</summary>
public static partial class Synth
{
    internal static SoundInfo FallingInfo(Sound s) => s switch
    {
        Sound.SandSlide => new(4, 0.42f, 24),
        Sound.SandLand => new(4, 0.55f, 28),
        Sound.GravelSlide => new(4, 0.45f, 26),
        _ => new(4, 0.62f, 32),
    };

    private static float[]? SandAndGravel(Sound sound, Random rng)
    {
        double p = 0.9 + rng.NextDouble() * 0.2;
        switch (sound)
        {
            case Sound.SandSlide:
            {
                // ein trockenes Rieseln, das anschwillt und versiegt
                var x = Buf(0.6);
                var hiss = High(Low(Noise(0.58, rng), 4200 * p), 900 * p);
                double wobble = 11 + rng.NextDouble() * 6, phase = rng.NextDouble() * 6;
                for (int i = 0; i < hiss.Length; i++) hiss[i] *= (float)(0.75 + 0.25 * System.Math.Sin(2 * System.Math.PI * wobble * i / Rate + phase));
                Mix(x, Env(hiss, 0.09, 0.15), 0, 1.0);
                Grains(x, rng, 30, 0.45, 0.006, 2600 * p, 6500 * p, 0.12);
                return x;
            }
            case Sound.SandLand:
            {
                // ein weicher, dumpfer Schlag, dann spritzt und rieselt es auseinander
                var x = Buf(0.6);
                Mix(x, Env(Low(Low(Noise(0.3, rng), 190 * p), 420), 0.005, 0.06), 0, 4.2);
                Mix(x, Env(High(Low(Noise(0.55, rng), 3000 * p), 500), 0.012, 0.11), 0.015, 0.7);
                Grains(x, rng, 22, 0.4, 0.007, 2000 * p, 5200 * p, 0.12);
                return x;
            }
            case Sound.GravelSlide:
            {
                // einzelne Steinchen lösen sich, dann kommt der Rest nach
                var x = Buf(0.62);
                Grains(x, rng, 60, 0.5, 0.013, 1100 * p, 4600 * p, 0.7);
                Mix(x, Env(Band(Noise(0.55, rng), 1500 * p, 0.7), 0.1, 0.13), 0, 0.5);
                return x;
            }
            case Sound.GravelLand:
            {
                // ein harter Aufschlag aus vielen Steinen, danach klackert es aus
                var x = Buf(0.75);
                Mix(x, Env(Low(Noise(0.35, rng), 300 * p), 0.003, 0.05), 0, 2.2);
                Grains(x, rng, 70, 0.22, 0.02, 700 * p, 4000 * p, 0.9);
                for (int i = 0; i < 9; i++)
                {
                    double at = 0.12 + rng.NextDouble() * 0.5;
                    Tone(x, at, (1500 + rng.NextDouble() * 1900) * p, 0.007, 0.5 * (1 - at));
                }
                return x;
            }
            default:
                return null;
        }
    }
}
