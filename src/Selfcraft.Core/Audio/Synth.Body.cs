using System;

namespace Selfcraft.Core.Audio;

/// <summary>Der eigene Körper (Luft holen, schwimmen, frieren, Hunger) und was sonst den falschen Klang borgte: Baumfall, Pfeile, Eisentür, Deckel.</summary>
public static partial class Synth
{
    internal static SoundInfo BodyInfo(Sound s) => s switch
    {
        Sound.Gasp => new(3, 0.42f, 14),
        Sound.SwimStroke => new(5, 0.3f, 16),
        Sound.Shiver => new(3, 0.28f, 8),
        Sound.Stomach => new(3, 0.3f, 6),
        Sound.TreeFall => new(4, 0.85f, 60),
        Sound.ArrowClink or Sound.ArrowThud => new(4, 0.55f, 30),
        Sound.IronDoorOpen or Sound.IronDoorClose => new(3, 0.6f, 28),
        Sound.PotLid => new(3, 0.4f, 14),
        Sound.OvenDoor => new(3, 0.4f, 16),
        _ => new(3, 0.45f, 16), // LidClose
    };

    private static float[]? Body(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.Gasp:
            {
                // aufgetaucht: Luft reißt hinein, dann ein langer Atem hinaus
                var x = Buf(1.25);
                var pull = Noise(0.42, rng);
                double y = 0, z = 0;
                for (int i = 0; i < pull.Length; i++) // die Kehle wird enger, das Rauschen steigt
                {
                    double u = (double)i / pull.Length, a = 1 - System.Math.Exp(-2 * System.Math.PI * (700 + 1900 * u) * p / Rate);
                    y += a * (pull[i] - y);
                    z += 0.06 * (y - z);
                    pull[i] = (float)((y - z) * System.Math.Pow(System.Math.Sin(System.Math.PI * System.Math.Min(1, u * 1.02)), 0.8));
                }
                Mix(x, pull, 0, 1.3);
                Mix(x, Shape(Band(Noise(0.65, rng), 620 * p, 0.8), 0.15, 0.45), 0.52, 1.0);
                Bubbles(x, rng, 4, 0, 0.12, 500, 1100, 0.1);
                return x;
            }
            case Sound.SwimStroke:
            {
                // die Arme schieben Wasser, ohne zu platschen
                var x = Buf(0.75);
                Mix(x, Shape(Low(High(Noise(0.7, rng), 160), 820 * p), 0.2, 0.4), 0, 1.5);
                Bubbles(x, rng, 9, 0.12, 0.6, 260 * p, 780 * p, 0.17);
                return x;
            }
            case Sound.Shiver:
            {
                // zitternder Atem, die Zähne schlagen aufeinander
                var x = Buf(1.05);
                Mix(x, Waver(Shape(Band(Noise(0.95, rng), 900 * p, 0.8), 0.2, 0.4), 10.5, 0.85), 0, 1.0);
                double at = 0.1;
                while (at < 0.8)
                {
                    Mix(x, Env(Band(Noise(0.02, rng), (2300 + rng.NextDouble() * 500) * p, 2.6), 0.0006, 0.003), at, 0.55 + rng.NextDouble() * 0.4);
                    at += 0.082 + rng.NextDouble() * 0.028;
                }
                return x;
            }
            case Sound.Stomach:
            {
                // es knurrt und gluckert, die Höhe wandert
                double length = 0.95 + rng.NextDouble() * 0.35;
                var x = Buf(length + 0.1);
                double turn = rng.NextDouble() * 3;
                var growl = Voice(rng, length, u => (92 + 34 * System.Math.Sin(2 * System.Math.PI * (1.3 * u + turn)) + 22 * u) * p, 0.2, 0.25, (210 * p, 2, 1), (430 * p, 2.5, 0.5));
                Mix(x, Waver(Shape(growl, 0.25, 0.4), 17, 0.7), 0, 1.0);
                Bubbles(x, rng, 9, 0.1, length * 0.85, 130 * p, 380 * p, 0.22);
                return Low(x, 900);
            }
            case Sound.TreeFall:
            {
                // letzte Fasern reißen, die Krone rauscht durch die Luft, der Stamm schlägt auf
                var x = Buf(2.6);
                for (int i = 0; i < 9; i++)
                {
                    double at = 0.36 * System.Math.Sqrt(rng.NextDouble());
                    Mix(x, Env(Band(Noise(0.05, rng), (900 + rng.NextDouble() * 1500) * p, 1.6), 0.0008, 0.009), at, 0.9 + rng.NextDouble() * 0.6);
                }
                Creak(x, rng, 0, 0.55, 130 * p, 75 * p, 0.35);
                double hit = 0.7 + rng.NextDouble() * 0.1;
                var rush = Low(High(Noise(hit, rng), 700), 4200);
                for (int i = 0; i < rush.Length; i++) rush[i] *= (float)System.Math.Pow((double)i / rush.Length, 2.2);
                Mix(x, Shape(rush, 0.01, 0.05), 0, 0.7);
                Tone(x, hit, 74 * p, 0.13, 1.3, 46 * p);
                Mix(x, Env(Low(Noise(0.6, rng), 300 * p), 0.002, 0.1), hit, 2.6);
                Mix(x, Env(Band(Noise(0.2, rng), 1100 * p, 0.7), 0.001, 0.03), hit, 0.9);
                var crown = Buf(1.4);
                Grains(crown, rng, 95, 1.1, 0.026, 1400 * p, 6000 * p, 0.5, 1.0);
                Mix(x, crown, hit + 0.02, 0.9);
                return x;
            }
            case Sound.ArrowClink:
            {
                // die Spitze prallt hell ab, der Schaft klappert nach
                var x = Buf(0.5);
                Mix(x, Env(Band(Noise(0.04, rng), 3700 * p, 1.4), 0.0005, 0.005), 0, 1.7);
                Tone(x, 0, 2650 * p, 0.03, 0.4, 0, 0.0006);
                Tone(x, 0, 4180 * p, 0.02, 0.22, 0, 0.0006);
                Grains(x, rng, 7, 0.12, 0.008, 1500 * p, 5000 * p, 0.4, 2);
                foreach (double at in (double[])[0.13 + rng.NextDouble() * 0.03, 0.23 + rng.NextDouble() * 0.04])
                {
                    Tone(x, at, 720 * p, 0.012, 0.36 - at, 0, 0.001);
                    Mix(x, Env(Band(Noise(0.03, rng), 1500 * p, 1.5), 0.0008, 0.005), at, 0.7 - at * 1.6);
                }
                return x;
            }
            case Sound.ArrowThud:
            {
                // weicher Grund oder Fell: ein dumpfer Einstich
                var x = Buf(0.3);
                Tone(x, 0, 150 * p, 0.03, 0.9, 105 * p);
                Mix(x, Env(Low(Noise(0.16, rng), 640 * p), 0.001, 0.02), 0, 1.5);
                Mix(x, Env(Band(Noise(0.05, rng), 1500 * p, 1.0), 0.0008, 0.008), 0, 0.5);
                Grains(x, rng, 7, 0.14, 0.014, 600 * p, 2200 * p, 0.3);
                return x;
            }
            case Sound.IronDoorOpen:
            {
                // der Riegel schnappt, die schwere Angel ächzt
                var x = Buf(0.95);
                Mix(x, Env(Band(Noise(0.04, rng), 1900 * p, 1.4), 0.0008, 0.008), 0, 1.6);
                Tone(x, 0, 620 * p, 0.04, 0.4);
                Tone(x, 0, 1540 * p, 0.03, 0.22);
                Creak(x, rng, 0.08, 0.72, 105 * p, 168 * p, 0.4);
                Mix(x, Shape(Band(Noise(0.7, rng), 1180 * p, 6), 0.2, 0.35), 0.1, 0.45);
                return x;
            }
            case Sound.IronDoorClose:
            {
                var x = Buf(1.15);
                Creak(x, rng, 0, 0.26, 165 * p, 120 * p, 0.25);
                double at = 0.25;
                Tone(x, at, 88 * p, 0.12, 1.0, 66 * p);
                Tone(x, at, 271 * p, 0.16, 0.45);
                Tone(x, at, 508 * p, 0.12, 0.3);
                Tone(x, at, 1130 * p, 0.07, 0.16);
                Mix(x, Env(Low(Noise(0.2, rng), 800 * p), 0.001, 0.03), at, 1.6);
                Mix(x, Env(Band(Noise(0.03, rng), 2100 * p, 2), 0.0008, 0.006), at + 0.11, 1.0); // der Riegel
                return x;
            }
            case Sound.PotLid:
            {
                // Ton schleift kurz auf Ton, der Deckel klingt hohl
                var x = Buf(0.36);
                Mix(x, Shape(Band(Noise(0.13, rng), 2000 * p, 1.2), 0.03, 0.06), 0, 0.7);
                Tone(x, 0.11, 610 * p, 0.035, 0.7);
                Tone(x, 0.11, 1390 * p, 0.022, 0.35);
                Tone(x, 0.11, 2240 * p, 0.014, 0.15);
                Mix(x, Env(Band(Noise(0.04, rng), 1500 * p, 1.2), 0.0008, 0.007), 0.11, 0.8);
                return x;
            }
            case Sound.OvenDoor:
            {
                var x = Buf(0.5);
                Creak(x, rng, 0, 0.24, 210 * p, 290 * p, 0.22);
                double at = 0.22;
                Tone(x, at, 385 * p, 0.045, 0.55);
                Tone(x, at, 1010 * p, 0.035, 0.3);
                Tone(x, at, 1870 * p, 0.022, 0.14);
                Mix(x, Env(Band(Noise(0.05, rng), 1500 * p, 1.0), 0.0008, 0.01), at, 1.1);
                Mix(x, Env(Low(Noise(0.1, rng), 420), 0.001, 0.02), at, 0.9);
                return x;
            }
            case Sound.LidClose:
            {
                // der Deckel fällt zu, die Luft drückt heraus
                var x = Buf(0.32);
                Tone(x, 0.03, 165 * p, 0.045, 0.9, 135 * p);
                Tone(x, 0.03, 390 * p, 0.026, 0.4);
                Mix(x, Env(Low(Noise(0.14, rng), 900 * p), 0.001, 0.022), 0.03, 1.5);
                Mix(x, Shape(Low(Noise(0.1, rng), 700), 0.03, 0.05), 0, 0.4);
                return x;
            }
            default:
                return null;
        }
    }
}
