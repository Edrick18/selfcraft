using System;

namespace Selfcraft.Core.Audio;

/// <summary>Bienenstöcke: Deckel und Magazin auf Holz, ein Rähmchen löst sich aus dem Kittharz, das Messer in der Wabe, die Honigschleuder, Honig im Eimer.</summary>
public static partial class Synth
{
    internal static SoundInfo HiveInfo(Sound s) => s switch
    {
        Sound.HiveLid => new(3, 0.45f, 18),
        Sound.HiveFrame => new(4, 0.34f, 12),
        Sound.CombCut => new(3, 0.34f, 10),
        Sound.LoopExtractor => new(1, 0.24f, 18, true),
        Sound.BeeSmoke => new(3, 0.4f, 12),
        _ => new(3, 0.32f, 12),
    };

    private static float[]? OfHives(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.HiveLid:
            {
                // ein Brett löst sich mit einem Knacks, schleift und setzt hohl auf
                var x = Buf(0.62);
                Mix(x, Env(Band(Noise(0.03, rng), 1700 * p, 1.6), 0.0005, 0.008), 0, 0.8);
                var slide = Band(Noise(0.26, rng), 620 * p, 0.9);
                Swell(slide, 0.05, 0.12);
                Mix(x, slide, 0.03, 0.55);
                Tone(x, 0.3, 168 * p, 0.07, 1.0, 132 * p);
                Tone(x, 0.302, 402 * p, 0.03, 0.4);
                Mix(x, Env(Low(Noise(0.09, rng), 900), 0.001, 0.02), 0.3, 1.0);
                return x;
            }
            case Sound.HiveFrame:
            {
                // Kittharz reißt in kleinen Knacksern, dann klappert Holz an Holz
                var x = Buf(0.42);
                Grains(x, rng, 9, 0.13, 0.006, 900 * p, 2600 * p, 0.42);
                Mix(x, Env(Band(Noise(0.2, rng), 1250 * p, 1.1), 0.03, 0.05), 0.05, 0.3);
                Tone(x, 0.19, 520 * p, 0.022, 0.7, 470 * p);
                Tone(x, 0.25, 610 * p, 0.018, 0.4);
                Mix(x, Env(Band(Noise(0.02, rng), 1900 * p, 1.4), 0.0005, 0.006), 0.19, 0.6);
                return x;
            }
            case Sound.CombCut:
            {
                // das Messer drückt durch weiches Wachs, die Zellen platzen leise, etwas Honig löst sich
                var x = Buf(0.6);
                var push = Low(Band(Noise(0.42, rng), 780 * p, 0.8), 1900);
                Swell(push, 0.1, 0.18);
                Mix(x, push, 0, 0.8);
                Grains(x, rng, 26, 0.4, 0.005, 1300 * p, 3400 * p, 0.24);
                Tone(x, 0.41, 300 * p, 0.05, 0.4, 190 * p, 0.01);
                return x;
            }
            case Sound.LoopExtractor:
            {
                // der Korb rauscht durch die Luft, zweimal je Umlauf wird es lauter; Kegelräder klicken, Tropfen prasseln an die Kesselwand
                const double turn = 0.5;
                var air = Low(High(Noise(2.75, rng), 160), 900);
                for (int i = 0; i < air.Length; i++) air[i] *= (float)(0.62 + 0.38 * System.Math.Sin(2 * System.Math.PI * i / Rate / (turn / 2)));
                var x = Looped(air, 0.25);
                for (int k = 0; k < 40; k++)
                {
                    var tooth = Env(Band(Noise(0.02, rng), 1500 + rng.NextDouble() * 500, 3), 0.0008, 0.005);
                    MixWrap(x, tooth, k * 0.0625, 0.22 + rng.NextDouble() * 0.1);
                }
                for (int k = 0; k < 34; k++)
                {
                    var drop = Buf(0.05);
                    Tone(drop, 0, 1900 + rng.NextDouble() * 1700, 0.006, 0.2);
                    MixWrap(x, drop, rng.NextDouble() * 2.45, 0.35 + rng.NextDouble() * 0.4);
                }
                return x;
            }
            case Sound.HoneyRun:
            {
                // zäher Faden: tiefe, langsame Blubber
                var x = Buf(0.75);
                for (int k = 0; k < 6; k++)
                {
                    double at = 0.02 + k * 0.1 + rng.NextDouble() * 0.03;
                    Tone(x, at, (190 + rng.NextDouble() * 90) * p, 0.045, 0.5, (290 + rng.NextDouble() * 80) * p, 0.012);
                }
                var run = Low(Noise(0.66, rng), 420);
                Swell(run, 0.1, 0.3);
                Mix(x, run, 0, 0.9);
                return x;
            }
            case Sound.BeeSmoke:
            {
                // zweimal gedrückt: Leder knarzt, Luft faucht durch die Tülle, das Gras knistert auf
                var x = Buf(1.0);
                for (int k = 0; k < 2; k++)
                {
                    double at = k * 0.42;
                    var puff = Band(Noise(0.34, rng), (820 + k * 90) * p, 0.7);
                    Swell(puff, 0.06, 0.2);
                    Mix(x, puff, at + 0.04, 0.9);
                    var creak = Band(Noise(0.09, rng), 420 * p, 3);
                    Swell(creak, 0.02, 0.05);
                    Mix(x, creak, at, 0.35);
                    Grains(x, rng, 7, 0.3, 0.004, 2200 * p, 5200 * p, 0.12);
                }
                return x;
            }
            default:
                return null;
        }
    }
}
