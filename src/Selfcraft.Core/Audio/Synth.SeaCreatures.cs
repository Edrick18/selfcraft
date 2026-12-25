using System;

namespace Selfcraft.Core.Audio;

/// <summary>Tiere am und im Meer: Delfin, Robbe, Möwe, Reiher und Wal, dazu Blas, Atemzug und Tintenstoß.</summary>
public static partial class Synth
{
    internal static SoundInfo SeaCreatureInfo(Sound s) => s switch
    {
        Sound.CallGull => new(5, 0.26f, 48),
        Sound.CallDolphin => new(5, 0.08f, 30),
        Sound.CallSeal => new(4, 0.15f, 36),
        Sound.CallHeron => new(3, 0.33f, 36),
        Sound.CallWhale => new(4, 0.17f, 64),
        Sound.WhaleBlow => new(3, 0.75f, 64),
        Sound.SeaBreath => new(4, 0.25f, 20),
        _ => new(3, 0.3f, 16),
    };

    private static float[]? AtSea(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.CallGull:
            {
                // langer Klageruf, der hochschnellt und abfällt, danach kürzere, schnellere Rufe
                var x = Buf(2.1);
                double t = 0;
                int count = 2 + rng.Next(4);
                for (int k = 0; k < count && t < 1.6; k++)
                {
                    double length = k == 0 ? 0.42 + rng.NextDouble() * 0.16 : 0.2 + rng.NextDouble() * 0.05, high = k == 0 ? 1 : 0.94;
                    var cry = Voice(rng, length, u => (760 + 520 * System.Math.Sin(System.Math.PI * System.Math.Pow(u, 0.6)) - 160 * u) * p * high, 0.02, 0.1, (1700 * p, 4, 1), (2900 * p, 5, 0.7), (4300 * p, 6, 0.3));
                    Mix(x, Shape(cry, 0.02, 0.1), t, k == 0 ? 1 : 0.8 - 0.08 * k);
                    t += length + 0.07 + rng.NextDouble() * 0.05;
                }
                return x;
            }
            case Sound.CallDolphin:
            {
                // ein Pfiff, der auf und ab gleitet, dahinter eine Reihe schneller Klicks
                var x = Buf(1.3);
                double length = 0.4 + rng.NextDouble() * 0.25, from = (4200 + rng.NextDouble() * 1800) * p, bend = 1500 + rng.NextDouble() * 1800, turns = 1 + rng.Next(2), phase = 0;
                int n = (int)(length * Rate);
                for (int i = 0; i < n; i++)
                {
                    double u = i / (double)n, hz = from + bend * System.Math.Sin(System.Math.PI * turns * u);
                    phase += 2 * System.Math.PI * hz / Rate;
                    double loud = System.Math.Min(1, System.Math.Min(u, 1 - u) * 9);
                    x[i] += (float)((System.Math.Sin(phase) + 0.25 * System.Math.Sin(phase * 2)) * loud * 0.5);
                }
                double t = length + 0.05, gap = 0.045;
                for (int k = 6 + rng.Next(9); k > 0 && t < 1.2; k--)
                {
                    Mix(x, Env(Band(Noise(0.014, rng), 5200 * p, 3), 0.0004, 0.003), t, 0.9);
                    t += gap;
                    gap = System.Math.Max(0.016, gap * 0.9);
                }
                return x;
            }
            case Sound.CallSeal:
            {
                // rauhes Bellen aus tiefer Kehle, ein bis drei Stöße
                var x = Buf(1.7);
                double t = 0;
                for (int k = 1 + rng.Next(3); k > 0; k--)
                {
                    double length = 0.34 + rng.NextDouble() * 0.12;
                    var bark = Voice(rng, length, u => (165 + 75 * System.Math.Sin(System.Math.PI * u)) * p, 0.16, 0.35, (430 * p, 3, 1), (980 * p, 4, 0.75), (2100 * p, 5, 0.3));
                    Mix(x, Shape(bark, 0.03, 0.12), t, 1);
                    t += length + 0.1 + rng.NextDouble() * 0.06;
                }
                return x;
            }
            case Sound.CallHeron:
            {
                // ein einzelnes heiseres Krächzen, kratzig und kurz, manchmal ein zweites
                var x = Buf(1.1);
                double t = 0;
                for (int k = 0; k <= rng.Next(2); k++)
                {
                    double length = 0.28 + rng.NextDouble() * 0.08;
                    var croak = Voice(rng, length, u => (330 - 110 * u) * p, 0.3, 0.7, (900 * p, 3, 1), (1700 * p, 4, 0.9), (3000 * p, 5, 0.4));
                    Mix(x, Shape(croak, 0.015, 0.1), t, k == 0 ? 1 : 0.7);
                    t += length + 0.16;
                }
                return x;
            }
            case Sound.CallWhale:
            {
                // Gesang: lange gleitende Klagetöne, weich, mit einem zweiten leisen Ton darüber
                var x = Buf(5.2);
                double t = 0;
                for (int k = 2 + rng.Next(2); k > 0 && t < 3.6; k--)
                {
                    double length = 1.1 + rng.NextDouble() * 0.8, from = (150 + rng.NextDouble() * 170) * p, to = from * (rng.Next(2) == 0 ? 1.7 : 0.62), phase = 0;
                    int n = (int)(length * Rate), start = (int)(t * Rate);
                    for (int i = 0; i < n && start + i < x.Length; i++)
                    {
                        double u = i / (double)n, bow = 0.5 - 0.5 * System.Math.Cos(System.Math.PI * u), hz = from + (to - from) * bow + 5 * System.Math.Sin(2 * System.Math.PI * 4.5 * u * length);
                        phase += 2 * System.Math.PI * hz / Rate;
                        double loud = System.Math.Min(1, System.Math.Min(u * 5, (1 - u) * 4));
                        x[start + i] += (float)((System.Math.Sin(phase) + 0.35 * System.Math.Sin(phase * 2 + 0.4) + 0.14 * System.Math.Sin(phase * 3)) * loud * 0.6);
                    }
                    t += length + 0.12 + rng.NextDouble() * 0.2;
                }
                return Low(x, 1600);
            }
            case Sound.WhaleBlow:
            {
                // der Blas: ein gewaltiger Stoß Luft, dumpf im Leib, oben zischend, dann Tropfen, die herabprasseln, und das Einatmen
                var x = Buf(2.9);
                Mix(x, Env(Band(Noise(1.4, rng), 420 * p, 0.6), 0.03, 0.34), 0, 1.6);
                Mix(x, Env(High(Noise(1.2, rng), 1800), 0.05, 0.26), 0.01, 0.6);
                Tone(x, 0, 62 * p, 0.3, 0.8, 48 * p, 0.03);
                for (int i = 0; i < 40; i++) Mix(x, Env(Band(Noise(0.03, rng), (1400 + rng.NextDouble() * 2600) * p, 2.5), 0.001, 0.006), 0.55 + rng.NextDouble() * 1.1, 0.25 * rng.NextDouble());
                Mix(x, Shape(Band(Noise(0.75, rng), 700 * p, 1.4), 0.4, 0.2), 1.95, 0.5);
                return x;
            }
            case Sound.SeaBreath:
            {
                // kurzes Schnauben an der Fläche: aus, ein
                var x = Buf(0.95);
                Mix(x, Env(Band(Noise(0.3, rng), 1500 * p, 0.7), 0.012, 0.07), 0, 1.1);
                Mix(x, Shape(Band(Noise(0.3, rng), 900 * p, 1.2), 0.12, 0.1), 0.38 + rng.NextDouble() * 0.08, 0.5);
                for (int i = 0; i < 3; i++) Tone(x, 0.1 + rng.NextDouble() * 0.5, (500 + rng.NextDouble() * 700) * p, 0.012, 0.12, 1200 * p);
                return x;
            }
            case Sound.InkPuff:
            {
                // dumpfer Stoß unter Wasser, ein paar Blasen steigen
                var x = Buf(0.8);
                Mix(x, Env(Low(Noise(0.4, rng), 520 * p), 0.01, 0.09), 0, 1.8);
                Tone(x, 0, 120 * p, 0.06, 0.7, 70 * p, 0.005);
                for (int i = 0; i < 7; i++) Tone(x, 0.1 + rng.NextDouble() * 0.5, (260 + rng.NextDouble() * 380) * p, 0.02, 0.16, 760 * p, 0.004);
                return x;
            }
            default:
                return null;
        }
    }
}
