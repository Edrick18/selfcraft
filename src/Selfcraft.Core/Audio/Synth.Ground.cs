using System;

namespace Selfcraft.Core.Audio;

/// <summary>Teil 1: Schritte, zerbrechende Blöcke, Türen, Wasserplatscher und Aufsammeln.</summary>
public static partial class Synth
{
    private static float[]? Ground(Sound sound, Random rng)
    {
        // jede Spielart ein wenig höher oder tiefer
        double p = 0.88 + rng.NextDouble() * 0.24;
        switch (sound)
        {
            case Sound.StepStone:
            {
                var x = Buf(0.13);
                Mix(x, Env(Band(Noise(0.09, rng), 2700 * p, 1.1), 0.001, 0.016), 0, 2.2);
                Mix(x, Env(Low(Noise(0.12, rng), 420 * p), 0.002, 0.022), 0, 0.55);
                Tone(x, 0, 190 * p, 0.018, 0.12);
                return x;
            }
            case Sound.StepDirt:
            {
                var x = Buf(0.18);
                Mix(x, Env(Low(Low(Noise(0.17, rng), 520 * p), 900), 0.004, 0.038), 0, 1.0);
                Grains(x, rng, 5, 0.08, 0.02, 300 * p, 900 * p, 0.12);
                return x;
            }
            case Sound.StepGrass:
            {
                var x = Buf(0.2);
                Mix(x, Env(Low(High(Noise(0.19, rng), 1600 * p), 6500), 0.022, 0.045), 0, 0.8);
                Mix(x, Env(Low(Noise(0.14, rng), 320 * p), 0.004, 0.03), 0, 0.9);
                Grains(x, rng, 6, 0.1, 0.012, 2500 * p, 5500 * p, 0.3);
                return x;
            }
            case Sound.StepGravel:
            {
                var x = Buf(0.22);
                Grains(x, rng, 24, 0.15, 0.016, 900 * p, 4500 * p, 1.0);
                Mix(x, Env(Low(Noise(0.14, rng), 380 * p), 0.003, 0.03), 0, 0.5);
                return x;
            }
            case Sound.StepSand:
            {
                var x = Buf(0.22);
                Mix(x, Env(High(Low(Noise(0.21, rng), 2800 * p), 450), 0.03, 0.055), 0, 1.0);
                return x;
            }
            case Sound.StepWood:
            {
                var x = Buf(0.18);
                Tone(x, 0, 175 * p, 0.035, 0.8);
                Tone(x, 0, 410 * p, 0.022, 0.35);
                Mix(x, Env(Band(Noise(0.05, rng), 1100 * p, 2.0), 0.001, 0.008), 0, 1.4);
                return x;
            }
            case Sound.StepLeaves:
            {
                var x = Buf(0.24);
                Grains(x, rng, 16, 0.17, 0.02, 2200 * p, 7000 * p, 0.8, 1.0);
                Mix(x, Env(High(Noise(0.2, rng), 2500), 0.03, 0.05), 0, 0.25);
                return x;
            }
            case Sound.StepCloth: // dumpf und weich, kaum ein Rascheln
            {
                var x = Buf(0.17);
                Mix(x, Env(Low(Low(Noise(0.16, rng), 340 * p), 700), 0.007, 0.036), 0, 1.0);
                Mix(x, Env(Band(Noise(0.12, rng), 1500 * p, 0.8), 0.018, 0.03), 0, 0.14);
                return x;
            }
            case Sound.StepSnow:
            {
                var x = Buf(0.24);
                Grains(x, rng, 34, 0.17, 0.011, 600 * p, 2400 * p, 0.8, 1.1);
                Mix(x, Env(Low(Noise(0.22, rng), 900 * p), 0.02, 0.06), 0, 0.6);
                return x;
            }
            case Sound.StepMetal:
            {
                var x = Buf(0.35);
                Tone(x, 0, 520 * p, 0.07, 0.35);
                Tone(x, 0, 1340 * p, 0.045, 0.3);
                Tone(x, 0, 2230 * p, 0.03, 0.18);
                Mix(x, Env(Band(Noise(0.05, rng), 3200, 1.2), 0.001, 0.007), 0, 1.0);
                Mix(x, Env(Low(Noise(0.1, rng), 300), 0.002, 0.02), 0, 0.6);
                return x;
            }
            case Sound.Wade:
            {
                var x = Buf(0.34);
                Mix(x, Env(Band(Noise(0.32, rng), 900 * p, 0.8), 0.04, 0.07), 0, 1.0);
                for (int i = 0; i < 5; i++)
                {
                    double f = (380 + rng.NextDouble() * 500) * p;
                    Tone(x, 0.03 + rng.NextDouble() * 0.18, f, 0.018, 0.18, f * 1.7);
                }
                return x;
            }

            case Sound.BreakStone:
            {
                var x = Buf(0.55);
                Mix(x, Env(Band(Noise(0.08, rng), 1900 * p, 0.9), 0.001, 0.014), 0, 1.6);
                Mix(x, Env(Low(Noise(0.45, rng), 260 * p), 0.004, 0.09), 0, 1.4);
                Grains(x, rng, 22, 0.3, 0.028, 500 * p, 3000 * p, 0.7);
                return x;
            }
            case Sound.BreakDirt:
            {
                var x = Buf(0.42);
                Mix(x, Env(Low(Noise(0.4, rng), 420 * p), 0.004, 0.08), 0, 1.3);
                Grains(x, rng, 20, 0.22, 0.022, 500 * p, 2000 * p, 0.45);
                return x;
            }
            case Sound.BreakGravel:
            {
                var x = Buf(0.5);
                Grains(x, rng, 55, 0.36, 0.02, 700 * p, 4200 * p, 0.8);
                Mix(x, Env(Low(Noise(0.3, rng), 340 * p), 0.004, 0.07), 0, 0.8);
                return x;
            }
            case Sound.BreakSand:
            {
                var x = Buf(0.45);
                Mix(x, Env(High(Low(Noise(0.44, rng), 3000 * p), 350), 0.03, 0.11), 0, 1.0);
                Mix(x, Env(Low(Noise(0.3, rng), 280), 0.01, 0.06), 0, 0.7);
                return x;
            }
            case Sound.BreakWood:
            {
                var x = Buf(0.5);
                Mix(x, Env(Band(Noise(0.1, rng), 1400 * p, 0.8), 0.001, 0.016), 0, 1.8);
                Tone(x, 0, 155 * p, 0.08, 0.6);
                Tone(x, 0, 335 * p, 0.055, 0.35);
                Tone(x, 0.012, 610 * p, 0.035, 0.2);
                Grains(x, rng, 12, 0.24, 0.018, 900 * p, 3600 * p, 0.55, 2.5);
                return x;
            }
            case Sound.BreakLeaves:
            {
                var x = Buf(0.5);
                Grains(x, rng, 46, 0.36, 0.024, 2000 * p, 7500 * p, 0.7, 1.0);
                Mix(x, Env(High(Noise(0.4, rng), 2200), 0.03, 0.1), 0, 0.3);
                return x;
            }
            case Sound.BreakSnow:
            {
                var x = Buf(0.45);
                Grains(x, rng, 70, 0.32, 0.012, 500 * p, 2600 * p, 0.6, 1.1);
                Mix(x, Env(Low(Noise(0.4, rng), 800 * p), 0.02, 0.11), 0, 0.8);
                return x;
            }
            case Sound.BreakMetal:
            {
                var x = Buf(1.0);
                Tone(x, 0, 310 * p, 0.2, 0.4);
                Tone(x, 0, 842 * p, 0.14, 0.35);
                Tone(x, 0, 1497 * p, 0.11, 0.25);
                Tone(x, 0, 2411 * p, 0.07, 0.15);
                Mix(x, Env(Band(Noise(0.1, rng), 2000, 0.8), 0.001, 0.015), 0, 1.4);
                return x;
            }

            case Sound.DoorOpen:
            {
                // Klinke, dann knarrt die Angel aufwärts
                var x = Buf(0.55);
                Mix(x, Env(Band(Noise(0.03, rng), 2400 * p, 3), 0.001, 0.006), 0, 1.2);
                Creak(x, rng, 0.04, 0.42, 190 * p, 330 * p, 0.5);
                return x;
            }
            case Sound.DoorClose:
            {
                var x = Buf(0.55);
                Creak(x, rng, 0, 0.2, 300 * p, 210 * p, 0.3);
                Tone(x, 0.2, 120 * p, 0.06, 0.8);
                Tone(x, 0.2, 265 * p, 0.04, 0.35);
                Mix(x, Env(Low(Noise(0.12, rng), 900), 0.001, 0.022), 0.2, 1.2);
                Mix(x, Env(Band(Noise(0.03, rng), 2600 * p, 3), 0.001, 0.005), 0.245, 0.9);
                return x;
            }
            case Sound.Splash:
            {
                var x = Buf(0.8);
                Mix(x, Env(Band(Noise(0.6, rng), 1100 * p, 0.6), 0.012, 0.13), 0, 1.4);
                Mix(x, Env(Low(Noise(0.3, rng), 450), 0.008, 0.07), 0, 1.0);
                for (int i = 0; i < 14; i++)
                {
                    double f = (320 + rng.NextDouble() * 900) * p;
                    Tone(x, 0.06 + rng.NextDouble() * 0.5, f, 0.02, 0.14, f * 1.8);
                }
                return x;
            }
            case Sound.Pickup:
            {
                var x = Buf(0.14);
                Tone(x, 0, 520 * p, 0.028, 0.8, 1150 * p, 0.006);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Knarren: eine raue Schwingung, deren Höhe wandert, durch ein enges Band.</summary>
    private static void Creak(float[] into, Random rng, double at, double seconds, double fromHz, double toHz, double amp)
    {
        var x = Buf(seconds);
        double phase = 0, wobble = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double k = (double)i / x.Length;
            wobble += (rng.NextDouble() - 0.5) * 0.02;
            wobble *= 0.995;
            phase += (fromHz + (toHz - fromHz) * k) * (1 + wobble) / Rate;
            double saw = 2 * (phase - System.Math.Floor(phase)) - 1;
            x[i] = (float)(saw * System.Math.Sin(System.Math.PI * k));
        }
        Mix(into, Band(x, (fromHz + toHz) * 2.2, 2.5), at, amp * 3);
    }
}
