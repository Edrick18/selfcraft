using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Vorderlader und Waffenbank: Pulver rieselt, die Kugel klackt in die Mündung, der Ladestock schabt, der Hahn rastet; Zündpulver zischt, dann der Schuss in
/// drei Größen; Absage bei Nässe; Einschlag; Schnitzen, Bohren und Feilen.
/// </summary>
public static partial class Synth
{
    internal static SoundInfo GunInfo(Sound s) => s switch
    {
        Sound.PowderPour => new(3, 0.35f, 12),
        Sound.BallSeat => new(3, 0.4f, 12),
        Sound.Ramrod => new(3, 0.45f, 16),
        Sound.GunCock => new(2, 0.5f, 16),
        Sound.PanHiss => new(3, 0.45f, 24),
        Sound.GunShot => new(3, 1f, 180),
        Sound.GunShotLight => new(3, 0.9f, 140),
        Sound.GunShotDeep => new(3, 1f, 160),
        Sound.GunFizzle => new(2, 0.45f, 16),
        Sound.BulletHit => new(4, 0.6f, 40),
        Sound.BenchCarve => new(4, 0.45f, 18),
        Sound.BenchBore => new(3, 0.45f, 18),
        _ => new(4, 0.4f, 20),
    };

    private static float[]? Guns(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.PowderPour:
            {
                // feine Körner rieseln in ein Rohr, zum Schluss ein paar einzelne
                var x = Buf(0.9);
                Grains(x, rng, 70, 0.6, 0.006, 2600 * p, 6200 * p, 0.4, 0.8);
                var stream = Band(Noise(0.65, rng), 1500 * p, 1.6);
                Swell(stream, 0.1, 0.35);
                Mix(x, stream, 0.02, 0.35);
                Grains(x, rng, 6, 0.8, 0.008, 2000 * p, 4000 * p, 0.35);
                return x;
            }
            case Sound.BallSeat:
            {
                // Blei auf Eisen: zwei kurze, weiche Klacker, dann rutscht sie hinein
                var x = Buf(0.5);
                Tone(x, 0, 720 * p, 0.03, 0.6, 560 * p);
                Mix(x, Env(Band(Noise(0.03, rng), 1900 * p, 2), 0.001, 0.007), 0, 0.9);
                Tone(x, 0.11, 640 * p, 0.022, 0.35, 520 * p);
                var slide = Band(Noise(0.22, rng), 900 * p, 2.2);
                Swell(slide, 0.08, 0.12);
                Mix(x, slide, 0.16, 0.35);
                return x;
            }
            case Sound.Ramrod:
            {
                // der Stock schabt hinunter und stößt zweimal auf
                var x = Buf(1.1);
                foreach (double at in (double[])[0, 0.52])
                {
                    var scrape = Band(Noise(0.32, rng), (1300 + at * 500) * p, 2.4);
                    Swell(scrape, 0.2, 0.1);
                    Mix(x, scrape, at, 0.55);
                    Tone(x, at + 0.33, 190 * p, 0.045, 0.9, 130 * p);
                    Mix(x, Env(Low(Noise(0.08, rng), 1100 * p), 0.001, 0.014), at + 0.33, 1.1);
                    Tone(x, at + 0.33, 1450 * p, 0.05, 0.18);
                }
                return x;
            }
            case Sound.GunCock:
            {
                // zwei Rasten: erst leise, dann satt
                var x = Buf(0.32);
                Mix(x, Env(Band(Noise(0.02, rng), 2600 * p, 3), 0.0005, 0.005), 0, 0.8);
                Tone(x, 0, 900 * p, 0.012, 0.35);
                Mix(x, Env(Band(Noise(0.03, rng), 1800 * p, 2.5), 0.0005, 0.009), 0.13, 1.2);
                Tone(x, 0.13, 480 * p, 0.028, 0.7, 400 * p);
                return x;
            }
            case Sound.PanHiss:
            {
                // das offene Pulver faucht kurz auf
                var x = Buf(0.55);
                var hiss = Band(Noise(0.45, rng), 3800 * p, 0.8);
                Swell(hiss, 0.05, 0.36);
                Mix(x, hiss, 0, 1.0);
                var puff = Low(Noise(0.2, rng), 700 * p);
                Swell(puff, 0.03, 0.15);
                Mix(x, puff, 0.01, 0.8);
                Grains(x, rng, 14, 0.4, 0.006, 3000 * p, 7000 * p, 0.4);
                return x;
            }
            case Sound.GunShot: return Boom(rng, 1.7, 82 * p, 2600 * p, 1.0);
            case Sound.GunShotLight: return Boom(rng, 1.1, 118 * p, 3400 * p, 0.7);
            case Sound.GunShotDeep: return Boom(rng, 1.9, 60 * p, 1700 * p, 1.25);
            case Sound.GunFizzle:
            {
                // ein Klick, dann verpufft nur ein nasser Rest
                var x = Buf(0.5);
                Mix(x, Env(Band(Noise(0.02, rng), 2400 * p, 3), 0.0005, 0.006), 0, 1.1);
                Tone(x, 0, 520 * p, 0.02, 0.5);
                var wet = Band(Noise(0.3, rng), 1300 * p, 1.4);
                Swell(wet, 0.04, 0.22);
                Mix(x, wet, 0.09, 0.45);
                Grains(x, rng, 8, 0.35, 0.012, 700 * p, 1800 * p, 0.4);
                return x;
            }
            case Sound.BulletHit:
            {
                // harter Einschlag, Splitter spritzen
                var x = Buf(0.45);
                Mix(x, Env(Band(Noise(0.05, rng), 1900 * p, 0.9), 0.0004, 0.008), 0, 2.0);
                Tone(x, 0, 210 * p, 0.03, 0.8, 120 * p);
                Mix(x, Env(Low(Noise(0.1, rng), 700 * p), 0.001, 0.02), 0, 1.3);
                Grains(x, rng, 14, 0.3, 0.01, 1400 * p, 4600 * p, 0.4, 2);
                return x;
            }
            case Sound.BenchCarve:
            {
                // die Klinge zieht einen Span ab
                var x = Buf(0.42);
                var cut = Band(Noise(0.3, rng), 1700 * p, 1.8);
                Swell(cut, 0.18, 0.1);
                Mix(x, cut, 0, 0.9);
                var wood = Band(Noise(0.28, rng), 520 * p, 2.5);
                Swell(wood, 0.16, 0.1);
                Mix(x, wood, 0.01, 0.7);
                Mix(x, Env(Band(Noise(0.02, rng), 2300 * p, 2), 0.001, 0.006), 0.29, 0.7);
                return x;
            }
            case Sound.BenchBore:
            {
                // der Bohrer frisst sich mit jeder halben Drehung weiter
                var x = Buf(0.62);
                foreach (double at in (double[])[0, 0.28])
                {
                    var bite = Band(Noise(0.26, rng), (760 + at * 300) * p, 3);
                    Swell(bite, 0.12, 0.13);
                    Mix(x, bite, at, 0.9);
                    var squeal = Band(Noise(0.2, rng), 2100 * p, 7);
                    Swell(squeal, 0.1, 0.1);
                    Mix(x, squeal, at + 0.02, 0.35);
                }
                return x;
            }
            case Sound.BenchFile:
            {
                // ein Strich hin, ein leiserer zurück
                var x = Buf(0.5);
                var push = Band(Noise(0.22, rng), 3100 * p, 2.2);
                Swell(push, 0.12, 0.08);
                Mix(x, push, 0, 1.0);
                Grains(x, rng, 24, 0.2, 0.004, 2600 * p, 5200 * p, 0.35);
                var pull = Band(Noise(0.18, rng), 2500 * p, 2.2);
                Swell(pull, 0.09, 0.08);
                Mix(x, pull, 0.27, 0.4);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Ein Schuss: harter Knall, tiefer Druck, rollender Nachhall. <paramref name="body"/> hebt den Druck gegen den Knall.</summary>
    private static float[] Boom(Random rng, double seconds, double low, double crack, double body)
    {
        var x = Buf(seconds);
        Mix(x, Env(Band(Noise(0.09, rng), crack, 0.7), 0.0003, 0.016), 0, 2.6);
        Mix(x, Env(Low(Noise(0.3, rng), 1300), 0.0005, 0.05), 0, 2.4);
        Tone(x, 0, low * 2.1, 0.07, 1.2 * body, low);
        Tone(x, 0.004, low, 0.16, 1.4 * body, low * 0.6);
        var roll = Low(Noise(seconds * 0.9, rng), 420);
        Swell(roll, 0.06, seconds * 0.75);
        Mix(x, roll, 0.05, 0.9 * body);
        Mix(x, Env(Low(Noise(0.4, rng), 800), 0.002, 0.09), 0.19, 0.5); // kommt vom nächsten Hang zurück
        return x;
    }
}
