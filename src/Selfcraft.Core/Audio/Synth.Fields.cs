using System;

namespace Selfcraft.Core.Audio;

/// <summary>Feldmaschinen: Körner rieseln durch die Säschare, das Messer der Mähmaschine, die laufende Dreschmaschine und das Klinkenrad der Feldwinde.</summary>
public static partial class Synth
{
    internal static SoundInfo FieldInfo(Sound s) => s == Sound.LoopThresher ? new(1, 26, true) : new(4, 22);

    private static float[]? OfFields(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.SeedRun:
            {
                // Eisen gleitet durch lockere Erde, sechs Säwalzen ticken, dazwischen prasseln Körner in die Rohre
                var x = Buf(0.75);
                var earth = Low(Band(Noise(0.68, rng), 340 * p, 0.6), 1100);
                Swell(earth, 0.14, 0.3);
                Mix(x, earth, 0, 0.7);
                Grains(x, rng, 46, 0.62, 0.004, 2100 * p, 4600 * p, 0.2);
                for (int i = 0; i < 5; i++)
                {
                    double at = 0.05 + i * 0.12 + rng.NextDouble() * 0.015;
                    Tone(x, at, (760 + rng.NextDouble() * 120) * p, 0.014, 0.24, 610 * p);
                    Mix(x, Env(Band(Noise(0.02, rng), 1700 * p, 1.2), 0.0006, 0.005), at, 0.3);
                }
                return x;
            }
            case Sound.ReaperCut:
            {
                // das Messer rattert zwischen den Fingern, trockene Halme knicken und fallen auf die Bretter
                var x = Buf(0.72);
                for (int i = 0; i < 11; i++)
                {
                    double at = 0.012 + i * 0.056 + rng.NextDouble() * 0.006;
                    Mix(x, Env(Band(Noise(0.03, rng), (3000 + (i & 1) * 700) * p, 1.6), 0.0006, 0.009), at, 0.5);
                    Tone(x, at, (1450 + (i & 1) * 260) * p, 0.012, 0.16, 1250 * p);
                }
                var straw = High(Band(Noise(0.6, rng), 2500 * p, 0.6), 900);
                Swell(straw, 0.12, 0.3);
                Mix(x, straw, 0.04, 0.55);
                Grains(x, rng, 30, 0.6, 0.007, 900 * p, 2600 * p, 0.3);
                Tone(x, 0.46, 170 * p, 0.05, 0.5, 120 * p);
                Mix(x, Env(Low(Noise(0.1, rng), 700 * p), 0.002, 0.03), 0.46, 0.6);
                return x;
            }
            case Sound.WinchRattle:
            {
                // Klinken fallen ins Zahnrad, das Seil knarrt auf der Trommel
                var x = Buf(0.55);
                for (int i = 0; i < 6; i++)
                {
                    double at = i * 0.083 + rng.NextDouble() * 0.006;
                    Tone(x, at, 1240 * p, 0.022, 0.26, 1120 * p);
                    Tone(x, at, 690 * p, 0.03, 0.3, 640 * p);
                    Mix(x, Env(Band(Noise(0.03, rng), 2300 * p, 1), 0.0005, 0.007), at, 0.45);
                }
                var creak = Band(Noise(0.5, rng), 420 * p, 5);
                Swell(creak, 0.1, 0.3);
                Mix(x, creak, 0, 0.8);
                return x;
            }
            case Sound.LoopThresher:
            {
                // die Trommel brummt, ihre Stifte schlagen durch Stroh, das Sieb schüttelt zweimal je Umlauf, Körner prasseln auf Holz
                const double span = 2.4, turn = 0.6;
                var x = Looped(Low(Band(Noise(span + 0.3, rng), 150, 0.8), 420), 0.3);
                int whole = x.Length;
                for (int i = 0; i < whole; i++) x[i] *= 1.4f;
                int beats = (int)System.Math.Round(span / turn * 6);
                for (int k = 0; k < beats; k++)
                {
                    var peg = Env(Band(Noise(0.05, rng), 700 + rng.NextDouble() * 500, 1.1), 0.002, 0.016);
                    MixWrap(x, peg, k * span / beats, 0.35 + rng.NextDouble() * 0.2);
                }
                for (int k = 0; k < (int)System.Math.Round(span / turn * 2); k++)
                {
                    var shake = Buf(0.09);
                    Tone(shake, 0, 205, 0.03, 0.7, 150);
                    Mix(shake, Env(Low(Noise(0.07, rng), 900), 0.001, 0.02), 0, 0.5);
                    MixWrap(x, shake, k * turn / 2, 0.4);
                }
                for (int k = 0; k < 110; k++)
                {
                    var grain = Env(Band(Noise(0.012, rng), 2400 + rng.NextDouble() * 2200, 2), 0.0004, 0.003);
                    MixWrap(x, grain, rng.NextDouble() * (span - 0.02), 0.16 + rng.NextDouble() * 0.2);
                }
                return x;
            }
            default: return null;
        }
    }
}
