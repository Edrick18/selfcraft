using System;

namespace Selfcraft.Core.Audio;

/// <summary>Dornspucker, Huscher und Erzrücken: ihre Stimmen, der Schuss des Dorns und das Beben unter dem Erzrücken.</summary>
public static partial class Synth
{
    internal static SoundInfo MonsterInfo(Sound s) => s switch
    {
        Sound.CallSpitter => new(3, 0.42f, 24),
        Sound.CallScurrier => new(4, 0.38f, 20),
        Sound.CallHulk => new(3, 0.7f, 34),
        Sound.ThornSpit => new(4, 0.55f, 26),
        _ => new(3, 0.9f, 40),
    };

    private static float[]? Monsters(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.CallSpitter:
            {
                // trockenes Holz knarrt, Blätter rascheln, dazwischen zieht es Luft ein
                var x = Buf(1.5);
                Mix(x, Shape(Voice(rng, 1.0, u => (74 + 40 * u * u) * p, 0.6, 0.5, (480 * p, 5, 1), (1250 * p, 6, 0.5)), 0.2, 0.3), 0.05, 0.7);
                Grains(x, rng, 46, 1.3, 0.02, 2400, 6200, 0.22, 1.2);
                Mix(x, Shape(Band(Noise(0.6, rng), 1500 * p, 1.6), 0.45, 0.08), 0.8, 0.5);
                return x;
            }
            case Sound.ThornSpit:
            {
                // die Blase platzt: ein dumpfer Stoß, dann zischt der Dorn weg
                var x = Buf(0.5);
                Tone(x, 0, 210 * p, 0.05, 1.0, 80);
                Mix(x, Env(Low(Noise(0.12, rng), 900 * p), 0.001, 0.025), 0, 1.6);
                Mix(x, Env(Band(Noise(0.4, rng), 2900 * p, 1.3), 0.004, 0.09), 0.02, 0.9);
                Mix(x, Env(High(Noise(0.2, rng), 5200), 0.002, 0.035), 0.015, 0.35);
                return x;
            }
            case Sound.CallScurrier:
            {
                // schnelles Keckern, mal steigend, mal fallend, mit Krallen auf Stein
                var x = Buf(0.95);
                int n = 5 + rng.Next(4);
                double at = 0.02, rise = rng.NextDouble() < 0.5 ? 1.05 : 0.95, hz = 980 * p;
                for (int i = 0; i < n && at < 0.8; i++)
                {
                    Mix(x, Shape(Voice(rng, 0.055, u => hz * (1.15 - 0.4 * u), 0.35, 0.45, (1900 * p, 3, 1), (3400 * p, 4, 0.6)), 0.1, 0.4), at, 0.9 - 0.06 * i);
                    hz *= rise;
                    at += 0.062 + rng.NextDouble() * 0.045;
                }
                Grains(x, rng, 9, 0.85, 0.006, 3200, 7000, 0.2, 2);
                return x;
            }
            case Sound.CallHulk:
            {
                // Fels reibt auf Fels, tief darunter ein langer Atem
                var x = Voice(rng, 2.1, u => (40 + 13 * System.Math.Sin(System.Math.PI * u)) * p, 0.45, 0.35, (120 * p, 3, 1), (260 * p, 4, 0.5));
                Shape(Waver(x, 11 * p, 0.5), 0.3, 0.45);
                Grains(x, rng, 60, 1.8, 0.035, 140, 620, 0.3, 1.1);
                return x;
            }
            case Sound.HulkQuake:
            {
                // der Aufschlag, das Grollen im Boden und Steine, die nachrieseln
                var x = Buf(1.7);
                Tone(x, 0, 78 * p, 0.2, 1.3, 34);
                Mix(x, Env(Low(Noise(0.4, rng), 420 * p), 0.001, 0.07), 0, 2.4);
                Mix(x, Env(Low(Noise(1.4, rng), 130), 0.02, 0.38), 0.02, 2.6);
                var gravel = Buf(1.6);
                Grains(gravel, rng, 44, 1.1, 0.018, 700, 3000, 0.5, 1.3);
                Mix(x, Shape(gravel, 0.02, 0.7), 0.1, 0.6);
                return x;
            }
            default:
                return null;
        }
    }
}
