using System;

namespace Selfcraft.Core.Audio;

/// <summary>Heißes Metall: kurzes und langes Zischen, eine Verbrennung, und der Riss im zu heiß abgeschreckten Stahl.</summary>
public static partial class Synth
{
    private static float[]? Quenching(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.HissShort:
            {
                // ein Tropfen auf heißem Metall: hell, sofort da, schnell weg, dahinter ein paar tanzende Perlen
                var x = Buf(0.42);
                Mix(x, Env(High(Noise(0.36, rng), 2600 * p), 0.004, 0.07), 0, 1);
                Grains(x, rng, 14, 0.24, 0.012, 3000 * p, 6500 * p, 0.5, 1.2);
                return x;
            }
            case Sound.HissLong:
            {
                // eintauchen: ein dumpfer Schlag ins Wasser, dann brodelt und faucht es, der Dampf wird heller und dünner, zuletzt Blasen
                double length = 1.7 + rng.NextDouble() * 0.3;
                var x = Buf(length + 0.1);
                Mix(x, Env(Low(Noise(0.25, rng), 300 * p), 0.005, 0.06), 0, 1.6);
                var roar = Band(Noise(length, rng), 1500 * p, 0.6);
                Swell(roar, 0.03, length * 0.92);
                Mix(x, roar, 0.01, 1.1);
                var steam = High(Noise(length, rng), 3200 * p);
                Swell(steam, 0.12, length * 0.7);
                Mix(x, steam, 0.03, 0.55);
                Flutter(x, rng, 0.35);
                Bubbles(x, rng, 46, 0.1, length * 0.85, 260 * p, 900 * p, 0.32);
                return x;
            }
            case Sound.Scorch:
            {
                // Haut am Metall: ein kurzes, fettes Brutzeln
                var x = Buf(0.6);
                var fry = Band(Noise(0.5, rng), 2100 * p, 0.8);
                Swell(fry, 0.02, 0.42);
                Mix(x, fry, 0, 0.8);
                Grains(x, rng, 40, 0.42, 0.007, 1600 * p, 5200 * p, 1.1, 1.6);
                return x;
            }
            case Sound.QuenchCrack:
            {
                // der Stahl reißt: ein harter Knacks, das Stück klirrt verstimmt nach, ein zweiter, feinerer Sprung hinterher
                var x = Buf(0.7);
                Mix(x, Env(High(Noise(0.05, rng), 1800), 0.0005, 0.008), 0, 1.5);
                Bell(x, 1480 * p, 0.08, 0.5);
                Bell(x, 1570 * p, 0.05, 0.35);
                double again = 0.09 + rng.NextDouble() * 0.06;
                Mix(x, Env(High(Noise(0.03, rng), 3000), 0.0005, 0.005), again, 0.8);
                Tone(x, again, 2700 * p, 0.03, 0.3);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Unruhe im Zischen: die Lautstärke flackert in kurzen, zufälligen Stößen um <paramref name="depth"/>.</summary>
    private static void Flutter(float[] x, Random rng, double depth)
    {
        int step = Rate / 45;
        double from = 1, to = 1;
        for (int i = 0; i < x.Length; i++)
        {
            if (i % step == 0) (from, to) = (to, 1 - depth * rng.NextDouble());
            double u = (double)(i % step) / step;
            x[i] *= (float)(from + (to - from) * u);
        }
    }
}
