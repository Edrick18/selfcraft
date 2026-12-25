using System;

namespace Selfcraft.Core.Audio;

/// <summary>Teil 2: Handwerk (Amboss, Klopfen, Formen, Meißeln, Pressen, Gießen) und die Maschinen samt ihren Dauerklängen.</summary>
public static partial class Synth
{
    private static float[]? Craft(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.AnvilHit:
            {
                // Schlag, dann singt das Eisen: Obertöne eines Stabs
                var x = Buf(1.1);
                Bell(x, 760 * p, 0.3, 0.55);
                Mix(x, Env(Band(Noise(0.04, rng), 4200, 1.2), 0.0005, 0.005), 0, 1.6);
                Tone(x, 0, 135 * p, 0.035, 0.5);
                return x;
            }
            case Sound.HammerStrike:
            {
                var x = Buf(1.3);
                Bell(x, 470 * p, 0.38, 0.4);
                Tone(x, 0, 78 * p, 0.11, 1.0, 52 * p);
                Mix(x, Env(Low(Noise(0.2, rng), 500), 0.001, 0.035), 0, 1.3);
                Mix(x, Env(Band(Noise(0.04, rng), 3000, 1.0), 0.0005, 0.006), 0, 1.0);
                return x;
            }
            case Sound.Knap:
            {
                // harter Klick, ein paar Splitter fallen nach
                var x = Buf(0.28);
                Mix(x, Env(Band(Noise(0.04, rng), 3600 * p, 2.2), 0.0005, 0.005), 0, 2.0);
                Tone(x, 0, 2150 * p, 0.012, 0.35);
                Grains(x, rng, 4, 0.18, 0.006, 3500 * p, 7000 * p, 0.25, 4);
                return x;
            }
            case Sound.ClayPat:
            {
                var x = Buf(0.18);
                Mix(x, Env(Low(Noise(0.12, rng), 650 * p), 0.003, 0.022), 0, 1.4);
                Mix(x, Env(Band(Noise(0.15, rng), 1300 * p, 1.0), 0.012, 0.03), 0, 0.5);
                Tone(x, 0, 115 * p, 0.025, 0.4);
                return x;
            }
            case Sound.Chisel:
            {
                var x = Buf(0.35);
                Tone(x, 0, 3150 * p, 0.028, 0.3);
                Tone(x, 0, 4720 * p, 0.018, 0.18);
                Mix(x, Env(Band(Noise(0.05, rng), 2400 * p, 1.2), 0.0005, 0.008), 0, 1.6);
                Grains(x, rng, 7, 0.2, 0.012, 900 * p, 3200 * p, 0.3);
                return x;
            }
            case Sound.Lid:
            {
                var x = Buf(0.4);
                Creak(x, rng, 0, 0.18, 260 * p, 360 * p, 0.25);
                Tone(x, 0.17, 205 * p, 0.04, 0.7);
                Tone(x, 0.17, 435 * p, 0.025, 0.3);
                Mix(x, Env(Band(Noise(0.05, rng), 1200, 1.5), 0.001, 0.01), 0.17, 1.2);
                return x;
            }
            case Sound.Pour:
            {
                var x = Buf(0.75);
                var stream = Band(Noise(0.7, rng), 950 * p, 1.1);
                Swell(stream, 0.08, 0.35);
                Mix(x, stream, 0, 1.4);
                Bubbles(x, rng, 20, 0.04, 0.62, 420 * p, 1300 * p, 0.16);
                return x;
            }
            case Sound.PressCreak:
            {
                var x = Buf(0.8);
                Creak(x, rng, 0, 0.55, 85 * p, 135 * p, 0.55);
                Grains(x, rng, 24, 0.6, 0.03, 300 * p, 1100 * p, 0.35);
                return x;
            }
            case Sound.Grind:
            {
                // Stein auf Stein, leicht pulsierend
                var x = Buf(0.32);
                var rumble = Low(High(Noise(0.3, rng), 140), 900 * p);
                for (int i = 0; i < rumble.Length; i++) rumble[i] *= (float)(0.65 + 0.35 * System.Math.Sin(2 * System.Math.PI * 19 * i / Rate));
                Swell(rumble, 0.06, 0.12);
                Mix(x, rumble, 0, 1.2);
                Grains(x, rng, 9, 0.22, 0.012, 1100 * p, 2800 * p, 0.18);
                return x;
            }
            case Sound.Paddle:
            {
                var x = Buf(0.5);
                var splash = Band(Noise(0.45, rng), 850 * p, 0.7);
                Swell(splash, 0.05, 0.3);
                Mix(x, splash, 0, 1.3);
                Bubbles(x, rng, 6, 0.08, 0.35, 350 * p, 900 * p, 0.2);
                return x;
            }
            case Sound.Breath:
            {
                var x = Buf(0.8);
                var air = Low(High(Noise(0.75, rng), 220), 1100 * p);
                Swell(air, 0.28, 0.4);
                Mix(x, air, 0, 1.0);
                Creak(x, rng, 0.05, 0.2, 150 * p, 190 * p, 0.08);
                return x;
            }

            case Sound.LoopSaw:
            {
                // die Säge zieht 7-mal in 2 s durch
                var bed = Band(Noise(2.25, rng), 2400, 0.9);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.35 + 0.65 * System.Math.Pow(System.Math.Abs(System.Math.Sin(System.Math.PI * 3.5 * i / Rate)), 1.5));
                var x = Looped(bed, 0.25);
                var hum = Buf(2.0);
                for (int i = 0; i < hum.Length; i++) hum[i] = (float)(System.Math.Sin(2 * System.Math.PI * 110 * i / Rate) + 0.4 * System.Math.Sin(2 * System.Math.PI * 220 * i / Rate));
                MixWrap(x, hum, 0, 0.08);
                return x;
            }
            case Sound.LoopCreak:
            {
                // Flügel rauschen, das Gebälk knarrt
                var bed = Low(High(Noise(2.75, rng), 90), 420);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.6 + 0.4 * System.Math.Sin(2 * System.Math.PI * i / Rate / 1.25));
                var x = Looped(bed, 0.25);
                var one = Buf(0.5);
                Creak(one, rng, 0, 0.45, 120, 165, 0.3);
                MixWrap(x, one, 0.35, 0.5);
                MixWrap(x, one, 1.6, 0.35);
                return x;
            }
            case Sound.LoopWheel:
            {
                var bed = Low(Noise(2.25, rng), 650);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.75 + 0.25 * System.Math.Sin(2 * System.Math.PI * 2 * i / Rate));
                var x = Looped(bed, 0.25);
                var drops = Buf(2.0);
                Bubbles(drops, rng, 30, 0, 1.95, 300, 950, 0.18);
                Tone(drops, 0.2, 140, 0.04, 0.3);
                Tone(drops, 1.2, 128, 0.04, 0.25);
                MixWrap(x, drops, 0, 1.0);
                return x;
            }
            case Sound.LoopPump:
            {
                var x = Looped(Low(Noise(2.25, rng), 260), 0.25);
                var stroke = Buf(0.9);
                var water = Band(Noise(0.8, rng), 700, 1.0);
                Swell(water, 0.2, 0.45);
                Mix(stroke, water, 0, 1.6);
                Tone(stroke, 0, 180, 0.03, 0.5);
                MixWrap(x, stroke, 0.05, 1.0);
                MixWrap(x, stroke, 1.05, 0.8);
                return x;
            }
            case Sound.LoopSteam:
            {
                var bed = High(Noise(2.25, rng), 3000);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.12f;
                var x = Looped(bed, 0.25);
                for (int k = 0; k < 4; k++)
                {
                    var chuff = Env(Low(High(Noise(0.45, rng), 250), 1800), 0.02, k % 2 == 0 ? 0.09 : 0.06);
                    MixWrap(x, chuff, k * 0.5, k % 2 == 0 ? 1.0 : 0.7);
                }
                return x;
            }
            case Sound.LoopGears:
            {
                var x = Buf(2.0);
                for (int k = 0; k < 18; k++)
                {
                    var click = Env(Band(Noise(0.03, rng), 900 + rng.NextDouble() * 700, 3), 0.001, 0.006);
                    MixWrap(x, click, k / 9.0, 0.7 + rng.NextDouble() * 0.3);
                }
                MixWrap(x, Looped(Low(Noise(2.25, rng), 180), 0.25), 0, 0.35);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Klingendes Metall: die Obertöne eines Stabs, die höheren verklingen schneller.</summary>
    private static void Bell(float[] into, double hz, double decay, double amp)
    {
        Tone(into, 0, hz, decay, amp);
        Tone(into, 0, hz * 1.004, decay * 0.9, amp * 0.5);
        Tone(into, 0, hz * 2.76, decay * 0.6, amp * 0.55);
        Tone(into, 0, hz * 5.4, decay * 0.3, amp * 0.3);
        Tone(into, 0, hz * 8.9, decay * 0.15, amp * 0.15);
    }

    /// <summary>Weich anschwellen und wieder abklingen: <paramref name="attack"/> und <paramref name="release"/> in Sekunden.</summary>
    private static void Swell(float[] x, double attack, double release)
    {
        for (int i = 0; i < x.Length; i++)
        {
            double t = (double)i / Rate, left = (double)(x.Length - i) / Rate;
            x[i] *= (float)(System.Math.Min(1, t / attack) * System.Math.Min(1, left / release));
        }
    }

    /// <summary>Blubbern: kurze Töne, die nach oben gleiten.</summary>
    private static void Bubbles(float[] into, Random rng, int count, double from, double to, double lowHz, double highHz, double amp)
    {
        for (int i = 0; i < count; i++)
        {
            double hz = lowHz + rng.NextDouble() * (highHz - lowHz);
            Tone(into, from + rng.NextDouble() * (to - from), hz, 0.014, amp * (0.5 + rng.NextDouble() * 0.5), hz * 1.7);
        }
    }

    /// <summary>Aus einem Rauschen einen Klang ohne Naht machen: das Ende läuft in den Anfang über, er wird um <paramref name="fade"/> kürzer.</summary>
    private static float[] Looped(float[] x, double fade)
    {
        int f = (int)(fade * Rate), n = x.Length - f;
        var y = new float[n];
        Array.Copy(x, y, n);
        for (int i = 0; i < f; i++)
        {
            double t = (double)i / f;
            y[i] = (float)(x[i] * t + x[n + i] * (1 - t));
        }
        return y;
    }

    /// <summary>Wie <see cref="Mix"/>, was hinten übersteht, kommt vorn wieder herein (für Dauerklänge).</summary>
    private static void MixWrap(float[] into, float[] part, double at, double gain)
    {
        int start = (int)(at * Rate);
        for (int i = 0; i < part.Length && i < into.Length; i++) into[(start + i) % into.Length] += (float)(part[i] * gain);
    }
}
