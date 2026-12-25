using System;

namespace Selfcraft.Core.Audio;

/// <summary>Wasserwelt: Quaken von Frosch und Ente, ein Frosch springt ins Wasser.</summary>
public static partial class Synth
{
    internal static SoundInfo WaterCreatureInfo(Sound s) => s switch
    {
        Sound.CallFrog => new(5, 0.26f, 34),
        Sound.CallDuck => new(4, 0.3f, 34),
        _ => new(3, 0.32f, 20),
    };

    private static float[]? AtTheWater(Sound sound, Random rng)
    {
        double p = 0.92 + rng.NextDouble() * 0.16;
        switch (sound)
        {
            case Sound.CallFrog:
            {
                // Schnarrendes Quaken: ein tiefer Ton in schnellen Stößen, der ansteigt; ein bis drei hintereinander
                var x = Buf(1.35);
                double t = 0;
                for (int k = 1 + rng.Next(3); k > 0; k--)
                {
                    double length = 0.26 + rng.NextDouble() * 0.08;
                    var croak = Voice(rng, length, u => (150 + 55 * u) * p, 0.05, 0.16, (620 * p, 4, 1), (1500 * p, 5, 0.75), (2600 * p, 6, 0.25));
                    double rate = (34 + rng.NextDouble() * 6) * p;
                    for (int i = 0; i < croak.Length; i++)
                    {
                        double beat = i * rate / Rate % 1; // Stöße der Schallblase
                        croak[i] *= (float)(0.12 + 0.88 * System.Math.Exp(-beat * 3.4));
                    }
                    Mix(x, Shape(croak, 0.03, 0.07), t, k % 2 == 0 ? 0.85 : 1);
                    t += length + 0.09 + rng.NextDouble() * 0.05;
                }
                return x;
            }
            case Sound.CallDuck:
            {
                // Rufreihe: das erste Quak am lautesten, die folgenden kürzer und leiser
                var x = Buf(1.4);
                double t = 0;
                int count = 2 + rng.Next(4);
                for (int k = 0; k < count && t < 1.1; k++)
                {
                    double fade = 1 - 0.14 * k, length = 0.2 - 0.02 * k;
                    var quack = Voice(rng, length, u => (285 - 70 * u) * p, 0.09, 0.32, (1050 * p, 4, 1), (1900 * p, 5, 0.85), (2900 * p, 6, 0.3));
                    Mix(x, Shape(quack, 0.012, 0.09), t, fade);
                    t += length + 0.05 + rng.NextDouble() * 0.04;
                }
                return x;
            }
            case Sound.FrogPlop:
            {
                // Kleiner Körper taucht ein: dumpfer Plumps, der nach oben gluckst, und ein paar Tropfen
                var x = Buf(0.6);
                Mix(x, Env(Band(Noise(0.16, rng), 900 * p, 0.8), 0.003, 0.03), 0, 0.7);
                Tone(x, 0.015, 170 * p, 0.05, 0.9, 420 * p, 0.006);
                for (int i = 0; i < 4; i++) Tone(x, 0.09 + rng.NextDouble() * 0.25, (520 + rng.NextDouble() * 600) * p, 0.014, 0.14, 1300 * p);
                return x;
            }
            default:
                return null;
        }
    }
}
