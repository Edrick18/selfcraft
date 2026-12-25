using System;

namespace Selfcraft.Core.Audio;

/// <summary>Teil 4: Stimmen der Tiere und Wesen, Treffer, Essen, Trinken und das Summen der Bienen.</summary>
public static partial class Synth
{
    private static float[]? Life(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.CallChicken:
            {
                // zwei, drei kurze Gluckser, manchmal mit einem längeren hinterher
                var x = Buf(0.95);
                double t = 0;
                for (int k = 1 + rng.Next(3); k >= 0 && t < 0.55; k--)
                {
                    var cluck = Voice(rng, 0.09, u => (520 - 200 * u) * p, 0.03, 0.08, (1100 * p, 3, 1), (2600 * p, 4, 0.6));
                    Mix(x, Shape(cluck, 0.006, 0.045), t, 1);
                    t += 0.13 + rng.NextDouble() * 0.08;
                }
                if (rng.NextDouble() < 0.5)
                {
                    var long1 = Voice(rng, 0.28, u => (430 + 190 * System.Math.Sin(System.Math.PI * u)) * p, 0.03, 0.08, (1150 * p, 3, 1), (2500 * p, 4, 0.5));
                    Mix(x, Shape(long1, 0.03, 0.12), t, 0.9);
                }
                return x;
            }
            case Sound.CallPig:
            {
                var x = Buf(0.6);
                for (int k = 0; k < 2; k++)
                {
                    var grunt = Voice(rng, 0.17, u => (105 + 40 * System.Math.Sin(System.Math.PI * u)) * p, 0.14, 0.3,
                        (350 * p, 3, 1), (900 * p, 4, 0.7), (2200, 5, 0.25));
                    Mix(x, Shape(grunt, 0.02, 0.08), k * 0.23 + rng.NextDouble() * 0.04, k == 0 ? 1 : 0.7);
                }
                return x;
            }
            case Sound.CallSheep:
            {
                var x = Voice(rng, 0.95, u => (235 + 22 * System.Math.Sin(System.Math.PI * u) - 28 * u) * p, 0.02, 0.1,
                    (750 * p, 4, 1), (1350 * p, 6, 0.65), (2600, 8, 0.25));
                return Shape(Waver(x, 9 * p, 0.6), 0.06, 0.3);
            }
            case Sound.CallGoat:
            {
                var x = Voice(rng, 0.55, u => (390 + 30 * System.Math.Sin(System.Math.PI * u) - 40 * u) * p, 0.03, 0.08,
                    (1000 * p, 4, 1), (1900 * p, 6, 0.7), (3100, 8, 0.3));
                return Shape(Waver(x, 13 * p, 0.7), 0.03, 0.14);
            }
            case Sound.CallDeer:
            {
                // ein kurzes, raues Schrecken
                var x = Buf(0.75);
                var bark = Voice(rng, 0.3, u => (240 - 90 * u) * p, 0.1, 0.45, (620 * p, 3, 1), (1450 * p, 4, 0.6));
                Mix(x, Shape(bark, 0.012, 0.2), 0, 1);
                if (rng.NextDouble() < 0.6) Mix(x, Shape((float[])bark.Clone(), 0.012, 0.2), 0.38, 0.55);
                return x;
            }
            case Sound.CallWolf:
            {
                var x = Voice(rng, 1.15, u => (85 + 14 * System.Math.Sin(2 * System.Math.PI * u)) * p, 0.28, 0.3,
                    (320 * p, 3, 1), (720 * p, 3, 0.75), (1500, 4, 0.3));
                return Shape(Waver(x, 27 * p, 0.55), 0.18, 0.4);
            }
            case Sound.Howl:
            {
                var voice = Voice(rng, 2.6, u => p * (u < 0.25 ? 300 + 260 * u / 0.25
                    : u < 0.68 ? 560 + 14 * System.Math.Sin(2 * System.Math.PI * 13 * u)
                    : 560 - 190 * (u - 0.68) / 0.32), 0.008, 0.04, (560 * p, 2, 1), (1150 * p, 3, 0.28));
                Shape(voice, 0.35, 0.8);
                var x = Buf(3.3);
                Mix(x, voice, 0, 1);
                Mix(x, voice, 0.37, 0.24); // der Widerhall vom Waldrand
                Mix(x, voice, 0.71, 0.1);
                return x;
            }
            case Sound.CallBear:
            {
                var x = Voice(rng, 1.3, u => (68 + 24 * System.Math.Sin(System.Math.PI * u)) * p, 0.32, 0.5,
                    (270 * p, 3, 1), (650 * p, 3, 0.75), (1600, 4, 0.25));
                return Shape(Waver(x, 23 * p, 0.45), 0.2, 0.5);
            }
            case Sound.CallMud:
            {
                // nasses Stöhnen mit Blasen
                var x = Voice(rng, 1.2, u => (62 + 28 * System.Math.Sin(2 * System.Math.PI * u)) * p, 0.18, 0.2,
                    (230 * p, 4, 1), (520 * p, 5, 0.7));
                Shape(x, 0.25, 0.5);
                Bubbles(x, rng, 16, 0.08, 0.95, 140, 520, 0.16);
                return x;
            }
            case Sound.CallCrawler:
            {
                // trockenes Klicken über einem Zischen
                var x = Buf(0.8);
                var hiss = High(Noise(0.75, rng), 3500);
                Swell(hiss, 0.3, 0.35);
                Mix(x, hiss, 0, 0.16);
                double t = 0.02;
                for (int i = 0; i < 18 && t < 0.72; i++)
                {
                    Mix(x, Env(Band(Noise(0.012, rng), (1900 + rng.NextDouble() * 2600) * p, 5), 0.0005, 0.0022), t, 1.4);
                    t += 0.018 + rng.NextDouble() * (i % 5 == 4 ? 0.1 : 0.03);
                }
                return x;
            }
            case Sound.Squeak:
            {
                var x = Buf(0.3);
                Tone(x, 0, 1700 * p, 0.04, 0.9, 2500 * p, 0.004);
                Tone(x, 0.09, 2100 * p, 0.035, 0.6, 1500 * p, 0.004);
                return x;
            }
            case Sound.Hit:
            {
                var x = Buf(0.22);
                Mix(x, Env(Low(Noise(0.12, rng), 520 * p), 0.001, 0.025), 0, 2.2);
                Tone(x, 0, 135 * p, 0.03, 0.8, 70);
                Mix(x, Env(Band(Noise(0.04, rng), 1900 * p, 1), 0.001, 0.008), 0, 0.5);
                return x;
            }
            case Sound.PlayerHurt:
            {
                var x = Voice(rng, 0.28, u => (180 - 60 * u) * p, 0.05, 0.25, (620 * p, 4, 1), (1100 * p, 5, 0.7), (2500, 8, 0.2));
                return Shape(x, 0.015, 0.15);
            }
            case Sound.Eat:
            {
                // dreimal Kauen
                var x = Buf(0.8);
                for (int k = 0; k < 3; k++)
                {
                    var chew = Buf(0.17);
                    Grains(chew, rng, 16, 0.09, 0.012, 700, 4200, 0.8, 1.6);
                    Mix(chew, Env(Low(Noise(0.1, rng), 480), 0.01, 0.03), 0, 0.8);
                    Mix(x, chew, k * 0.24 + rng.NextDouble() * 0.03, 1 - k * 0.18);
                }
                return x;
            }
            case Sound.Drink:
            {
                // drei Schlucke
                var x = Buf(0.8);
                for (int k = 0; k < 3; k++)
                {
                    double at = k * 0.23 + rng.NextDouble() * 0.02;
                    Tone(x, at, 250 * p, 0.035, 0.9, 540 * p, 0.015);
                    Mix(x, Env(Low(Noise(0.08, rng), 900), 0.012, 0.022), at, 0.8);
                }
                return x;
            }
            case Sound.LoopBees:
            {
                var x = Buf(3.4);
                for (int bee = 0; bee < 7; bee++)
                {
                    double hz = 190 + rng.NextDouble() * 90, phase = rng.NextDouble(), start = rng.NextDouble() * 6;
                    double near = 1 + rng.Next(3), wander = 2 + rng.Next(5);
                    for (int i = 0; i < x.Length; i++)
                    {
                        double t = (double)i / Rate;
                        phase += hz * (1 + 0.035 * System.Math.Sin(2 * System.Math.PI * wander * t / 3 + start)) / Rate;
                        double loud = 0.55 + 0.45 * System.Math.Sin(2 * System.Math.PI * near * t / 3 + start * 2);
                        x[i] += (float)((2 * (phase - System.Math.Floor(phase)) - 1) * loud);
                    }
                }
                return Looped(Low(High(x, 180), 1900), 0.4);
            }
            default:
                return null;
        }
    }

    /// <summary>
    /// Eine Stimme: eine schnarrende Grundschwingung (Höhe nach <paramref name="hz"/> über den Anteil 0 bis 1 der Dauer) durch
    /// Resonanzen; <paramref name="rough"/> raut die Höhe auf, <paramref name="breath"/> mischt Hauch dazu.
    /// </summary>
    private static float[] Voice(Random rng, double seconds, Func<double, double> hz, double rough, double breath,
        params (double Hz, double Q, double Amp)[] formants)
    {
        var source = Buf(seconds);
        double phase = 0, jitter = 0;
        for (int i = 0; i < source.Length; i++)
        {
            jitter += 0.04 * (rng.NextDouble() * 2 - 1 - jitter);
            phase += hz((double)i / source.Length) * (1 + rough * jitter * 5) / Rate;
            source[i] = (float)(2 * (phase - System.Math.Floor(phase)) - 1 + breath * (rng.NextDouble() * 2 - 1));
        }
        var x = Buf(seconds);
        foreach (var (at, q, amp) in formants) Mix(x, Band((float[])source.Clone(), at, q), 0, amp);
        return x;
    }

    /// <summary>Anschwellen und Abklingen am Ende, dazwischen voll.</summary>
    private static float[] Shape(float[] x, double attack, double release)
    {
        for (int i = 0; i < x.Length; i++)
        {
            double t = (double)i / Rate, left = (double)(x.Length - i) / Rate;
            x[i] *= (float)(System.Math.Min(1, t / attack) * System.Math.Min(1, left / release));
        }
        return x;
    }

    /// <summary>Zittern der Lautstärke: das Meckern, das Rollen im Knurren.</summary>
    private static float[] Waver(float[] x, double hz, double depth)
    {
        for (int i = 0; i < x.Length; i++)
            x[i] *= (float)(1 - depth * (0.5 + 0.5 * System.Math.Sin(2 * System.Math.PI * hz * i / Rate)));
        return x;
    }
}
