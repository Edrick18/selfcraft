using System;

namespace Selfcraft.Core.Audio;

/// <summary>Paket House: Hahn, Dusche, Waschmaschine, Ventilator, Uhr, Spülung.</summary>
public static partial class Synth
{
    internal static SoundInfo HouseInfo(Sound s) => s switch
    {
        Sound.LoopTap => new(1, 8, true),
        Sound.LoopShower => new(1, 11, true),
        Sound.LoopWasher => new(1, 11, true),
        Sound.LoopFan => new(1, 6, true),
        Sound.LoopClock => new(1, 5, true),
        Sound.ClockChime => new(1, 26),
        _ => new(2, 14),
    };

    private static float[]? OfHouse(Sound sound, Random rng)
    {
        switch (sound)
        {
            case Sound.LoopTap:
            {
                // ein glatter Strahl ins Becken: helles Rauschen, darunter gluckst der Abfluss
                var x = Looped(Band(Noise(2.25, rng), 2100, 0.7), 0.25);
                Beat(x, 1.5, 0.12);
                MixWrap(x, Looped(Low(Noise(2.25, rng), 420), 0.25), 0, 0.5);
                for (int k = 0; k < 22; k++)
                {
                    var drop = Buf(0.05);
                    double hz = 380 + rng.NextDouble() * 520;
                    Tone(drop, 0, hz, 0.012, 0.35 + rng.NextDouble() * 0.3, hz * 1.6);
                    MixWrap(x, drop, rng.NextDouble() * 1.95, 0.5);
                }
                return x;
            }
            case Sound.LoopShower:
            {
                // viele feine Strahlen, die auf Keramik und Glas prasseln
                var x = Looped(High(Noise(2.75, rng), 2600), 0.25);
                Beat(x, 0.8, 0.1);
                MixWrap(x, Looped(Band(Noise(2.75, rng), 900, 0.6), 0.25), 0, 0.55);
                for (int k = 0; k < 150; k++) MixWrap(x, Env(Band(Noise(0.018, rng), 1200 + rng.NextDouble() * 2600, 2.2), 0.0005, 0.004), rng.NextDouble() * 2.45, 0.25 + rng.NextDouble() * 0.5);
                return x;
            }
            case Sound.LoopWasher:
            {
                // die Trommel dreht sich, einmal je Umdrehung fällt die Wäsche und das Wasser schwappt
                var x = Looped(Low(Noise(3.25, rng), 360), 0.25);
                for (int i = 0; i < x.Length; i++) x[i] *= 0.35f;
                MixWrap(x, Hum(3.0, 50, 0.6, 0.8, 0.3, 0.18), 0, 0.5);
                foreach (double at in (double[])[0.2, 1.2, 2.2])
                {
                    var slosh = Band(Noise(0.55, rng), 620, 0.8);
                    Swell(slosh, 0.2, 0.3);
                    MixWrap(x, slosh, at, 0.8);
                    var thud = Buf(0.25);
                    Tone(thud, 0, 96, 0.05, 0.9, 70);
                    MixWrap(x, thud, at + 0.42, 0.7);
                }
                return x;
            }
            case Sound.LoopFan:
            {
                // Luft an den Flügeln, der Motor kaum zu hören
                var x = Looped(Band(Noise(2.25, rng), 480, 0.5), 0.25);
                Beat(x, 7, 0.28);
                MixWrap(x, Hum(2.0, 100, 0.5, 0.6, 0.15), 0, 0.12);
                return x;
            }
            case Sound.LoopClock:
            {
                // Tick und Tack, eine Sekunde auseinander: das Ankerrad fällt auf die Klaue, der Holzkasten gibt nach
                var x = Buf(2);
                for (int k = 0; k < 2; k++)
                {
                    double at = 0.1 + k, p = k == 0 ? 1 : 0.86;
                    Mix(x, Env(Band(Noise(0.02, rng), 2500 * p, 2.4), 0.0004, 0.003), at, 1.1);
                    Tone(x, at, 940 * p, 0.012, 0.5, 880 * p);
                    Tone(x, at + 0.012, 300 * p, 0.02, 0.35, 270 * p);
                }
                return x;
            }
            case Sound.ClockChime:
            {
                // ein Schlag auf den Gong: Grundton mit unreinen Obertönen, klingt lange nach
                var x = Buf(3.2);
                foreach (var (hz, amp, decay) in ((double, double, double)[])[(262, 0.9, 1.1), (525, 0.5, 0.8), (708, 0.3, 0.5), (1048, 0.22, 0.32), (1610, 0.12, 0.16)]) Tone(x, 0.01, hz, decay, amp, hz * 0.999, 0.004);
                Mix(x, Env(Band(Noise(0.03, rng), 1800, 1.4), 0.0005, 0.006), 0.005, 0.35);
                Swell(x, 0.002, 0.4);
                return x;
            }
            case Sound.ToiletFlush:
            {
                // die Klappe fällt, das Wasser stürzt nach, gurgelt weg, dann füllt sich der Kasten
                double p = 0.95 + rng.NextDouble() * 0.1;
                var x = Buf(3.4);
                Mix(x, Env(Band(Noise(0.05, rng), 1300 * p, 1.4), 0.001, 0.012), 0, 0.6);
                var rush = Band(Noise(1.7, rng), 820 * p, 0.45);
                Swell(rush, 0.12, 1.1);
                Mix(x, rush, 0.05, 1.3);
                Bubbles(x, rng, 26, 0.9, 2.1, 150 * p, 420 * p, 0.4);
                var fill = High(Noise(2.0, rng), 3000);
                Swell(fill, 0.6, 1);
                Mix(x, fill, 1.4, 0.18);
                return x;
            }
            default: return null;
        }
    }
}
