using System;

namespace Selfcraft.Core.Audio;

/// <summary>Teil 3: Feuer, Wasser, Wetter und Höhle.</summary>
public static partial class Synth
{
    private static float[]? Nature(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.LoopFire:
            {
                // dumpfes Fauchen, darin Knistern und ab und zu ein Knacken
                var bed = Low(Noise(3.25, rng), 320);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.7 + 0.3 * System.Math.Sin(2 * System.Math.PI * 4 * i / Rate) * System.Math.Sin(2 * System.Math.PI * i / Rate));
                var x = Looped(bed, 0.25);
                Crackle(x, rng, 70, 1400, 6000, 0.55);
                Crackle(x, rng, 7, 500, 1400, 1.0);
                return x;
            }
            case Sound.LoopEmbers:
            {
                var bed = Low(High(Noise(3.25, rng), 200), 900);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.12f;
                var x = Looped(bed, 0.25);
                Crackle(x, rng, 18, 1200, 5000, 0.6);
                return x;
            }
            case Sound.LoopStream:
            {
                var bed = Band(Noise(3.25, rng), 1100, 0.6);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.55f;
                var x = Looped(bed, 0.25);
                var drops = Buf(3.0);
                Bubbles(drops, rng, 130, 0, 2.95, 320, 1500, 0.13);
                MixWrap(x, drops, 0, 1.0);
                return x;
            }
            case Sound.LoopRain:
            {
                // Fernes Rauschen, dumpf und ruhig, darüber einzelne Tropfen in der Nähe
                var bed = Low(Low(High(Noise(7.5, rng), 250), 2200), 4200);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.9f;
                var x = Looped(bed, 0.5);
                Crackle(x, rng, 520, 900, 4200, 0.3);
                return x;
            }
            case Sound.LoopWind:
            {
                // Böen: die Helligkeit des Rauschens schwankt mit; beide Schwingungen gehen in 4 s glatt auf
                var raw = Noise(4.4, rng);
                double y = 0, z = 0;
                for (int i = 0; i < raw.Length; i++)
                {
                    double t = (double)i / Rate;
                    double gust = 0.5 + 0.3 * System.Math.Sin(2 * System.Math.PI * t / 4) + 0.2 * System.Math.Sin(2 * System.Math.PI * t / 2 + 1.3);
                    double a = 1 - System.Math.Exp(-2 * System.Math.PI * (160 + 480 * gust) / Rate);
                    y += a * (raw[i] - y);
                    z += a * (y - z);
                    raw[i] = (float)(z * (0.45 + 0.55 * gust));
                }
                return Looped(raw, 0.4);
            }
            case Sound.LoopUnder:
            {
                var bed = Low(Low(Noise(3.4, rng), 220), 300);
                var x = Looped(bed, 0.4);
                var drops = Buf(3.0);
                Bubbles(drops, rng, 9, 0, 2.9, 180, 520, 0.02);
                MixWrap(x, drops, 0, 1.0);
                return x;
            }
            case Sound.Thunder:
            {
                var x = Buf(4.5);
                Mix(x, Env(Band(Noise(0.5, rng), 900 * p, 0.6), 0.004, 0.07), 0, 1.1);
                // Grollen: tiefes Rauschen, das in Wellen nachkommt
                var roll = Low(Low(Noise(4.3, rng), 170 * p), 420);
                double level = 1;
                for (int i = 0; i < roll.Length; i++)
                {
                    double t = (double)i / Rate;
                    if (i % (Rate / 7) == 0) level = 0.35 + rng.NextDouble() * 0.9;
                    roll[i] *= (float)(level * System.Math.Min(1, t / 0.08) * System.Math.Exp(-t / 1.5));
                }
                Mix(x, Low(roll, 600), 0.05, 6.0);
                return x;
            }
            case Sound.Ignite:
            {
                var x = Buf(1.1);
                var whoosh = Low(Noise(1.0, rng), 1500 * p);
                Swell(whoosh, 0.28, 0.6);
                Mix(x, whoosh, 0, 1.2);
                Grains(x, rng, 24, 0.8, 0.008, 1500, 5500, 0.35, 2);
                return x;
            }
            case Sound.FlintStrike:
            {
                var x = Buf(0.22);
                Mix(x, Env(Band(Noise(0.03, rng), 4600 * p, 1.6), 0.0005, 0.004), 0, 2.0);
                Grains(x, rng, 9, 0.16, 0.004, 4000, 9000, 0.45, 3);
                return x;
            }
            case Sound.Drip:
            {
                // ein Tropfen und sein Widerhall
                var x = Buf(0.7);
                Tone(x, 0, 1150 * p, 0.022, 0.9, 1900 * p, 0.001);
                Tone(x, 0.19, 1150 * p, 0.028, 0.28, 1850 * p, 0.003);
                Tone(x, 0.37, 1100 * p, 0.035, 0.1, 1700 * p, 0.006);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Knistern und Prasseln: viele sehr kurze Körnchen an beliebiger Stelle der Schleife, meist leise, selten laut.</summary>
    private static void Crackle(float[] into, Random rng, int count, double lowHz, double highHz, double amp)
    {
        for (int i = 0; i < count; i++)
        {
            double hz = lowHz * System.Math.Pow(highHz / lowHz, rng.NextDouble());
            var grain = Env(Band(Noise(0.015, rng), hz, 2.5), 0.0005, 0.0015 + rng.NextDouble() * 0.003);
            double loud = rng.NextDouble();
            MixWrap(into, grain, rng.NextDouble() * into.Length / Rate, amp * (0.15 + loud * loud * 1.5));
        }
    }
}
