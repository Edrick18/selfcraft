using System;

namespace Selfcraft.Core.Audio;

/// <summary>Walzwerk: die Walzen laufen, das glühende Stück geht hindurch, kaltes Metall prallt ab, das Handrad rastet weiter.</summary>
public static partial class Synth
{
    internal static SoundInfo RollingInfo(Sound s) => s switch
    {
        Sound.LoopRolls => new(1, 0.26f, 26, true),
        Sound.RollPass => new(4, 0.62f, 40),
        Sound.RollCold => new(3, 0.5f, 20),
        _ => new(3, 0.4f, 16),
    };

    private static float[]? RollingMetal(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.LoopRolls:
            {
                // schwere Zapfen in Messinglagern: tiefes Mahlen, darüber greifen die Zähne ineinander, einmal je Umlauf schlägt die Kupplung an
                var bed = Low(Low(Noise(2.75, rng), 240), 520);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.8 + 0.2 * System.Math.Sin(2 * System.Math.PI * 0.8 * i / Rate));
                var x = Looped(bed, 0.25);
                for (int k = 0; k < 20; k++)
                {
                    var tooth = Env(Band(Noise(0.05, rng), 420 + rng.NextDouble() * 260, 2.6), 0.002, 0.012);
                    MixWrap(x, tooth, k * 0.125, 0.34 + rng.NextDouble() * 0.16);
                }
                var knock = Buf(0.3);
                Tone(knock, 0, 92, 0.05, 0.5, 70);
                Tone(knock, 0.004, 310, 0.03, 0.12);
                MixWrap(x, knock, 0.31, 0.45);
                MixWrap(x, knock, 1.56, 0.4);
                return x;
            }
            case Sound.RollPass:
            {
                // die Walzen fassen mit einem Schlag, das Metall ächzt hindurch, Zunder prasselt ab
                var x = Buf(1.25);
                Tone(x, 0, 74 * p, 0.12, 1.0, 50 * p);
                Mix(x, Env(Low(Noise(0.2, rng), 480), 0.002, 0.04), 0, 1.3);
                Bell(x, 540 * p, 0.05, 0.09);
                var groan = Low(Band(Noise(1.05, rng), 170 * p, 1.6), 600);
                Swell(groan, 0.12, 0.35);
                Mix(x, groan, 0.03, 2.2);
                var hiss = High(Low(Noise(1.0, rng), 5200), 1700);
                Swell(hiss, 0.08, 0.6);
                Mix(x, hiss, 0.05, 0.16);
                Grains(x, rng, 34, 1.0, 0.007, 1900 * p, 6200 * p, 0.17);
                return x;
            }
            case Sound.RollCold:
            {
                // ein kalter Barren schlägt gegen die stählernen Walzen und rutscht ab
                var x = Buf(0.55);
                Bell(x, 430 * p, 0.1, 0.5);
                Tone(x, 0, 150 * p, 0.05, 0.6, 110 * p);
                Mix(x, Env(Band(Noise(0.05, rng), 2600 * p, 1), 0.0005, 0.008), 0, 0.7);
                Bell(x, 610 * p, 0.04, 0.06);
                Mix(x, Env(Band(Noise(0.22, rng), 1500 * p, 1.2), 0.05, 0.06), 0.09, 0.3);
                Tone(x, 0.2, 380 * p, 0.05, 0.22);
                return x;
            }
            case Sound.RollCrank:
            {
                // Handrad: die Spindeln quietschen leise im Fett, die Klinke rastet dreimal, zuletzt fest
                var x = Buf(0.6);
                for (int k = 0; k < 4; k++)
                {
                    double at = 0.02 + k * 0.13;
                    Mix(x, Env(Band(Noise(0.03, rng), (k == 3 ? 900 : 1500) * p, 2.2), 0.0005, 0.007), at, k == 3 ? 1.3 : 0.8);
                    Tone(x, at, (k == 3 ? 240 : 330) * p, 0.018, k == 3 ? 0.6 : 0.3);
                }
                Creak(x, rng, 0.04, 0.4, 210 * p, 260 * p, 0.07);
                return x;
            }
            default:
                return null;
        }
    }
}
