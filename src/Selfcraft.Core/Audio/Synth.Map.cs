using System;

namespace Selfcraft.Core.Audio;

/// <summary>Karte: Eine Nadel sticht durch Leder ins Brett (Marker), und Holzkohle kratzt eine Erzprobe auf die Karte.</summary>
public static partial class Synth
{
    private static float[]? Mapping(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.MarkSet:
            {
                // ein kurzer Stich, das Brett darunter klopft trocken nach
                var x = Buf(0.28);
                Mix(x, Env(Band(Noise(0.03, rng), 3400 * p, 1.1), 0.0006, 0.004), 0, 0.7);
                Mix(x, Env(Low(Noise(0.09, rng), 900 * p), 0.001, 0.014), 0.006, 0.9);
                Tone(x, 0.006, 262 * p, 0.036, 0.75, 226 * p, 0.0015);
                Tone(x, 0.006, 611 * p, 0.018, 0.28);
                return x;
            }
            case Sound.MapScribble:
            {
                // ein Bogen, dann zwei kurze Striche: rauer Stift auf Leder
                var x = Buf(0.85);
                double at = 0;
                foreach (double length in (double[])[0.3, 0.11, 0.13])
                {
                    var stroke = Band(Noise(length, rng), (1900 + rng.NextDouble() * 700) * p, 0.8);
                    Swell(stroke, length * 0.25, length * 0.35);
                    Mix(x, stroke, at, 0.8);
                    var rough = Buf(length);
                    Grains(rough, rng, (int)(length * 60), length * 0.9, 0.008, 1500 * p, 4800 * p, 0.35, 1.1);
                    Mix(x, rough, at, 0.7);
                    Mix(x, Env(Low(Noise(0.05, rng), 420 * p), 0.002, 0.012), at, 0.35); // der Stift setzt auf
                    at += length + 0.05 + rng.NextDouble() * 0.04;
                }
                return x;
            }
            default:
                return null;
        }
    }
}
