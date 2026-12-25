using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Bedienung und Handgriffe: statt Klicktönen Holz, Stoff, Leder und Papier. Alles kurz, leise und ohne Nachklang, damit auch schnelles
/// Umräumen nicht stört. Dazu Anziehen, Herstellen im Raster und zerbrechendes Werkzeug.
/// </summary>
public static partial class Synth
{
    internal static SoundInfo HandlingInfo(Sound s) => s switch
    {
        Sound.WoodTap => new(4, 0.16f, 6),
        Sound.BagOpen or Sound.BagClose => new(3, 0.17f, 6),
        Sound.PageTurn => new(5, 0.2f, 6),
        >= Sound.ItemSoft and <= Sound.ItemClay => new(5, 0.17f, 8),
        Sound.CraftWork => new(5, 0.28f, 14),
        Sound.WearCloth => new(3, 0.3f, 10),
        Sound.WearMetal => new(3, 0.32f, 14),
        _ => new(3, 0.6f, 22), // ToolBreak
    };

    private static float[]? Handling(Sound sound, Random rng)
    {
        double p = 0.92 + rng.NextDouble() * 0.16;
        switch (sound)
        {
            case Sound.WoodTap:
            {
                // ein Fingerknöchel auf einem Brettchen
                var x = Buf(0.09);
                Tone(x, 0, 560 * p, 0.011, 0.8, 0, 0.0012);
                Tone(x, 0, 1310 * p, 0.006, 0.28, 0, 0.0012);
                Mix(x, Env(Low(Noise(0.05, rng), 1500 * p), 0.001, 0.007), 0, 0.9);
                return x;
            }
            case Sound.BagOpen:
            {
                // Leder knautscht, die Klappe fällt zurück
                var x = Buf(0.34);
                Mix(x, Shape(Band(Noise(0.24, rng), 1250 * p, 0.7), 0.08, 0.14), 0, 1.0);
                Grains(x, rng, 11, 0.2, 0.014, 900 * p, 3200 * p, 0.4, 1.6);
                Mix(x, Env(Low(Noise(0.1, rng), 420 * p), 0.004, 0.022), 0.19, 1.1);
                return x;
            }
            case Sound.BagClose:
            {
                var x = Buf(0.28);
                Mix(x, Shape(Band(Noise(0.17, rng), 950 * p, 0.7), 0.04, 0.11), 0, 0.9);
                Mix(x, Env(Low(Noise(0.13, rng), 340 * p), 0.004, 0.028), 0.12, 1.7);
                Tone(x, 0.125, 1080 * p, 0.006, 0.22, 0, 0.001); // der Knebel
                return x;
            }
            case Sound.PageTurn:
            {
                // das Blatt löst sich, schwingt herum und legt sich
                double length = 0.24 + rng.NextDouble() * 0.1;
                var x = Buf(length + 0.08);
                var sweep = Low(Low(High(Noise(length, rng), 1500 * p), 4200), 5000);
                for (int i = 0; i < sweep.Length; i++)
                {
                    double u = (double)i / sweep.Length;
                    sweep[i] *= (float)(System.Math.Pow(System.Math.Sin(System.Math.PI * u), 1.5) * (0.6 + 0.4 * System.Math.Sin(2 * System.Math.PI * (2.5 * u + 0.1))));
                }
                Mix(x, sweep, 0, 1.0);
                Grains(x, rng, 9, 0.12, 0.01, 2500 * p, 6500 * p, 0.5, 1.6);
                Mix(x, Env(Low(Noise(0.07, rng), 800 * p), 0.003, 0.014), length - 0.03, 0.55);
                return x;
            }
            case Sound.ItemSoft:
            {
                var x = Buf(0.13);
                Mix(x, Env(High(Low(Low(Noise(0.12, rng), 620 * p), 1000), 80), 0.005, 0.024), 0, 1.4);
                Mix(x, Env(Band(Noise(0.1, rng), 2300 * p, 0.8), 0.01, 0.02), 0, 0.2);
                return x;
            }
            case Sound.ItemWood:
            {
                var x = Buf(0.12);
                Tone(x, 0, 395 * p, 0.016, 0.8, 0, 0.001);
                Tone(x, 0, 930 * p, 0.009, 0.4, 0, 0.001);
                Mix(x, Env(Band(Noise(0.04, rng), 1500 * p, 1.4), 0.0008, 0.006), 0, 0.9);
                return x;
            }
            case Sound.ItemStone:
            {
                var x = Buf(0.12);
                Mix(x, Env(Band(Noise(0.05, rng), 2100 * p, 1.6), 0.0006, 0.007), 0, 1.6);
                Tone(x, 0, 740 * p, 0.009, 0.35, 0, 0.001);
                Mix(x, Env(Low(Noise(0.08, rng), 420 * p), 0.001, 0.012), 0, 0.8);
                return x;
            }
            case Sound.ItemMetal:
            {
                // zwei Stücke berühren sich, die Hand dämpft den Klang gleich wieder
                var x = Buf(0.2);
                Tone(x, 0, 1730 * p, 0.03, 0.42, 0, 0.0008);
                Tone(x, 0, 2870 * p, 0.022, 0.3, 0, 0.0008);
                Tone(x, 0.003, 4460 * p, 0.013, 0.14, 0, 0.0008);
                Mix(x, Env(Band(Noise(0.04, rng), 1200 * p, 1.0), 0.0008, 0.007), 0, 1.0);
                return x;
            }
            case Sound.ItemClay:
            {
                // Ton und Glas: hohl und hell, ohne zu klirren
                var x = Buf(0.16);
                Tone(x, 0, 1020 * p, 0.02, 0.6, 0, 0.0009);
                Tone(x, 0, 1790 * p, 0.013, 0.35, 0, 0.0009);
                Tone(x, 0, 2950 * p, 0.008, 0.14, 0, 0.0009);
                Mix(x, Env(Band(Noise(0.04, rng), 1900 * p, 1.2), 0.0008, 0.005), 0, 0.7);
                return x;
            }
            case Sound.CraftWork:
            {
                // einmal schaben, dann fügen sich die Teile mit einem Klopfen
                var x = Buf(0.42);
                var rub = Band(Noise(0.19, rng), 1700 * p, 0.8);
                for (int i = 0; i < rub.Length; i++) rub[i] *= (float)(0.55 + 0.45 * System.Math.Sin(2 * System.Math.PI * 34 * i / Rate));
                Mix(x, Shape(rub, 0.05, 0.08), 0, 0.8);
                double at = 0.21 + rng.NextDouble() * 0.03;
                Tone(x, at, 330 * p, 0.022, 0.75, 0, 0.001);
                Tone(x, at, 810 * p, 0.012, 0.35, 0, 0.001);
                Mix(x, Env(Band(Noise(0.05, rng), 1500 * p, 1.3), 0.0008, 0.008), at, 0.9);
                if (rng.NextDouble() < 0.6)
                {
                    Tone(x, at + 0.09, 360 * p, 0.018, 0.45, 0, 0.001);
                    Mix(x, Env(Band(Noise(0.04, rng), 1600 * p, 1.3), 0.0008, 0.006), at + 0.09, 0.5);
                }
                return x;
            }
            case Sound.WearCloth:
            {
                var x = Buf(0.62);
                Mix(x, Shape(Band(Noise(0.26, rng), 1500 * p, 0.6), 0.09, 0.14), 0, 1.0);
                Mix(x, Shape(Band(Noise(0.24, rng), 1100 * p, 0.6), 0.07, 0.15), 0.28 + rng.NextDouble() * 0.04, 1.1);
                Grains(x, rng, 12, 0.45, 0.018, 1800 * p, 4800 * p, 0.3, 1.1);
                Mix(x, Env(Low(Noise(0.1, rng), 380), 0.006, 0.026), 0.42, 0.9);
                return x;
            }
            case Sound.WearMetal:
            {
                // Riemen ziehen, Platten klappern gegeneinander, die Schnalle sitzt
                var x = Buf(0.72);
                Mix(x, Shape(Band(Noise(0.3, rng), 1000 * p, 0.7), 0.1, 0.15), 0, 0.8);
                foreach (double at in (double[])[0.05, 0.17 + rng.NextDouble() * 0.04, 0.27, 0.46])
                {
                    double f = (1150 + rng.NextDouble() * 500) * p;
                    Tone(x, at, f, 0.035, 0.3, 0, 0.0008);
                    Tone(x, at, f * 1.71, 0.026, 0.2, 0, 0.0008);
                    Tone(x, at, f * 2.63, 0.016, 0.1, 0, 0.0008);
                    Mix(x, Env(Band(Noise(0.04, rng), 2100 * p, 1.0), 0.0008, 0.007), at, 0.6);
                }
                Mix(x, Env(Low(Noise(0.1, rng), 420), 0.002, 0.024), 0.46, 1.1);
                return x;
            }
            case Sound.ToolBreak:
            {
                // der Stiel splittert, der Kopf schlägt auf
                var x = Buf(0.8);
                Mix(x, Env(Band(Noise(0.09, rng), 1650 * p, 0.8), 0.0006, 0.013), 0, 2.0);
                Tone(x, 0, 410 * p, 0.03, 0.6);
                Grains(x, rng, 18, 0.2, 0.014, 1000 * p, 4200 * p, 0.7, 2.4);
                double at = 0.3 + rng.NextDouble() * 0.05;
                Tone(x, at, 245 * p, 0.035, 0.6);
                Tone(x, at, 1240 * p, 0.03, 0.22);
                Tone(x, at, 1990 * p, 0.02, 0.12);
                Mix(x, Env(Low(Noise(0.12, rng), 620 * p), 0.001, 0.022), at, 1.1);
                Mix(x, Env(Band(Noise(0.05, rng), 900 * p, 1.2), 0.001, 0.01), at + 0.13, 0.55);
                return x;
            }
            default:
                return null;
        }
    }
}
