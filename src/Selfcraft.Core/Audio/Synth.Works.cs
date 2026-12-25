using System;

namespace Selfcraft.Core.Audio;

/// <summary>Pochwerk und Schöpfrad: ein Stempel fällt auf Erz oder in den leeren Trog, ein Topf gießt aus.</summary>
public static partial class Synth
{
    internal static SoundInfo WorksInfo(Sound s) => s switch
    {
        Sound.StampCrush => new(4, 0.7f, 44),
        Sound.StampDrop => new(3, 0.42f, 30),
        _ => new(4, 0.3f, 22),
    };

    private static float[]? Works(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.StampCrush:
            {
                // schwerer Balken mit Bronzeschuh auf Stein: dumpfer Schlag, kurzes Klirren des Schuhs, Erz bricht und rieselt nach
                var x = Buf(0.7);
                Tone(x, 0, 84 * p, 0.09, 1.0, 54 * p);
                Tone(x, 0, 196 * p, 0.04, 0.45);
                Mix(x, Env(Low(Noise(0.16, rng), 620), 0.001, 0.03), 0, 1.3);
                Mix(x, Env(Band(Noise(0.05, rng), 2300 * p, 1.1), 0.0005, 0.007), 0, 0.9);
                Bell(x, 760 * p, 0.09, 0.14);
                Grains(x, rng, 16, 0.12, 0.01, 1300 * p, 4600 * p, 0.5, 3);
                Grains(x, rng, 12, 0.5, 0.008, 1800 * p, 5200 * p, 0.14);
                return x;
            }
            case Sound.StampDrop:
            {
                // leer: der Schuh trifft den nackten Trog, der Stiel klappert in seiner Führung
                var x = Buf(0.45);
                Tone(x, 0, 118 * p, 0.05, 0.8, 88 * p);
                Mix(x, Env(Low(Noise(0.1, rng), 900), 0.001, 0.02), 0, 0.9);
                Bell(x, 690 * p, 0.12, 0.2);
                Tone(x, 0.055, 330 * p, 0.02, 0.3);
                Tone(x, 0.1, 290 * p, 0.016, 0.16);
                return x;
            }
            case Sound.ScoopPour:
            {
                // ein Krug gluckert aus und plätschert auf Holz
                var x = Buf(0.85);
                var splash = Band(Noise(0.75, rng), 1250 * p, 0.8);
                Swell(splash, 0.16, 0.45);
                Mix(x, splash, 0, 0.8);
                Bubbles(x, rng, 7, 0.02, 0.5, 260 * p, 620 * p, 0.35);
                Grains(x, rng, 14, 0.7, 0.012, 1500 * p, 3800 * p, 0.12);
                return x;
            }
            default:
                return null;
        }
    }
}
