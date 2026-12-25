using System;

namespace Selfcraft.Core.Audio;

/// <summary>Bogenbau: das Messer nimmt einen Span vom Holz, und eine Sehne wird eingehängt.</summary>
public static partial class Synth
{
    internal static SoundInfo BowyerInfo(Sound sound) => sound == Sound.Whittle ? new(5, 0.4f, 14) : new(3, 0.45f, 16);

    private static float[]? BowMaking(Sound sound, Random rng)
    {
        double p = 0.92 + rng.NextDouble() * 0.16;
        switch (sound)
        {
            case Sound.Whittle:
            {
                // die Klinge fährt mit der Faser durchs Holz (rau, wird höher), am Ende springt der Span ab
                double length = 0.13 + rng.NextDouble() * 0.06;
                var x = Buf(length + 0.12);
                Grains(x, rng, 26, length, 0.012, 1500 * p, 4200 * p, 0.8, 0.9);
                var shave = Band(Noise(length, rng), 1900 * p, 0.9);
                Swell(shave, length * 0.7, length * 0.3);
                Mix(x, shave, 0, 0.9);
                Mix(x, Env(Band(Noise(0.05, rng), 950 * p, 2.2), 0.001, 0.012), length * 0.95, 1.4);
                return x;
            }
            case Sound.Stringing:
            {
                // das Holz ächzt beim Biegen, dann schnappt die Schlaufe in die Nocke und die Sehne summt kurz nach
                var x = Buf(0.95);
                var groan = Voice(rng, 0.42, u => (150 + 60 * u) * p, 0.35, 0.8, (420 * p, 3, 1), (980 * p, 5, 0.4));
                Shape(groan, 0.12, 0.12);
                Mix(x, groan, 0, 0.55);
                Mix(x, Env(Band(Noise(0.05, rng), 1500 * p, 1.6), 0.001, 0.01), 0.44, 1.5);
                var hum = Buf(0.42);
                double f = 196 * p;
                for (int i = 0; i < hum.Length; i++)
                {
                    double t = (double)i / Rate;
                    hum[i] = (float)(System.Math.Exp(-t * 11) * (System.Math.Sin(2 * System.Math.PI * f * t) + 0.45 * System.Math.Sin(2 * System.Math.PI * 2.01 * f * t)));
                }
                Mix(x, hum, 0.445, 0.6);
                return x;
            }
            default:
                return null;
        }
    }
}
