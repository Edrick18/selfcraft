using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Boote: Riemen und Paddel im Wasser, Holz, das arbeitet und anstößt, Segeltuch, und was am Rumpf und an den Antrieben rauscht. Wann was klingt,
/// steht in <see cref="BoatNoise"/>.
/// </summary>
public static partial class Synth
{
    /// <summary>Spielarten, Lautstärke und Hörweite der Bootsklänge (für <see cref="Sounds.Info"/>).</summary>
    internal static SoundInfo BoatInfo(Sound sound) => sound switch
    {
        Sound.OarStroke => new(4, 0.34f, 26),
        Sound.PaddleStroke => new(4, 0.28f, 20),
        Sound.HullKnock => new(3, 0.6f, 30),
        Sound.HullCreak => new(4, 0.2f, 12), // leise: man hört es, wenn man darin sitzt
        Sound.SailSet => new(2, 0.5f, 30),
        Sound.SailFlap => new(4, 0.36f, 26),
        Sound.BoatHammer => new(3, 0.6f, 32),
        Sound.NetWinch => new(3, 0.5f, 34),
        Sound.NetSplash => new(2, 0.6f, 34),
        Sound.NetCatch => new(3, 0.55f, 26),
        Sound.LoopHull => new(1, 0.3f, 22, true),
        Sound.LoopBoatSteam => new(1, 0.42f, 56, true),
        Sound.LoopBoatMotor => new(1, 0.13f, 18, true),
        _ => new(1, 0.3f, 40, true), // Tragflügel
    };

    private static float[]? Boating(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.OarStroke:
            {
                // die Dolle knarrt, das Blatt taucht ein, gurgelt durchs Wasser und kommt tropfend heraus
                var x = Buf(1.15);
                Creak(x, rng, 0, 0.34, 150 * p, 112 * p, 0.12);
                Mix(x, Env(Band(Noise(0.3, rng), 760 * p, 0.7), 0.018, 0.06), 0.02, 1.0);
                Mix(x, Env(Low(Noise(0.3, rng), 320), 0.02, 0.08), 0.02, 1.1);
                Bubbles(x, rng, 14, 0.1, 0.58, 240 * p, 820 * p, 0.09);
                Mix(x, Env(Band(Noise(0.25, rng), 1700 * p, 0.8), 0.03, 0.05), 0.6, 0.45);
                for (int k = 0; k < 6; k++)
                {
                    double f = (900 + rng.NextDouble() * 900) * p;
                    Tone(x, 0.72 + rng.NextDouble() * 0.34, f, 0.014, 0.06, f * 1.5);
                }
                return x;
            }
            case Sound.PaddleStroke:
            {
                // ein Blatt, von Hand geführt: weicher Platsch, kurzes Gurgeln, ein paar Tropfen
                var x = Buf(0.85);
                Mix(x, Env(Band(Noise(0.25, rng), 900 * p, 0.7), 0.012, 0.045), 0, 0.9);
                Mix(x, Env(Low(Noise(0.25, rng), 380), 0.015, 0.06), 0, 0.8);
                Bubbles(x, rng, 9, 0.07, 0.42, 300 * p, 1000 * p, 0.09);
                for (int k = 0; k < 5; k++)
                {
                    double f = (1000 + rng.NextDouble() * 900) * p;
                    Tone(x, 0.46 + rng.NextDouble() * 0.3, f, 0.012, 0.07, f * 1.5);
                }
                return x;
            }
            case Sound.HullKnock:
            {
                // dumpfer Stoß durch den ganzen Rumpf, das Holz ächzt, Wasser schwappt nach
                var x = Buf(0.95);
                Tone(x, 0, 96 * p, 0.09, 1.0, 62 * p);
                Tone(x, 0, 214 * p, 0.035, 0.45, 180 * p);
                Mix(x, Env(Band(Noise(0.12, rng), 460 * p, 0.9), 0.001, 0.025), 0, 1.2);
                Creak(x, rng, 0.08, 0.3, 135 * p, 100 * p, 0.1);
                Mix(x, Env(Band(Noise(0.6, rng), 620, 0.6), 0.12, 0.13), 0.12, 0.35);
                return x;
            }
            case Sound.HullCreak:
            {
                // zwei Planken schieben sich gegeneinander
                var x = Buf(0.9);
                double hz = (88 + rng.NextDouble() * 40) * p;
                Creak(x, rng, 0, 0.45, hz, hz * 1.3, 0.5);
                Creak(x, rng, 0.42, 0.36, hz * 1.22, hz * 0.95, 0.35);
                Grains(x, rng, 10, 0.7, 0.03, 260 * p, 800 * p, 0.14);
                return x;
            }
            case Sound.SailSet:
            {
                // das Tau läuft durch den Block, das Tuch rauscht herab, schlägt einmal und füllt sich
                var x = Buf(1.5);
                for (int k = 0; k < 9; k++) Mix(x, Env(Band(Noise(0.03, rng), (1300 + rng.NextDouble() * 500) * p, 2.5), 0.001, 0.007), 0.02 + k * 0.065, 0.35);
                var cloth = Low(High(Noise(0.75, rng), 260), 1500 * p);
                Swell(cloth, 0.3, 0.3);
                Mix(x, cloth, 0.05, 0.9);
                Mix(x, Slap(rng, p), 0.68, 1.1);
                Mix(x, Env(Low(Noise(0.5, rng), 230 * p), 0.03, 0.12), 0.86, 2.6);
                return x;
            }
            case Sound.SailFlap:
                return Slap(rng, p);
            case Sound.BoatHammer:
            {
                // zwei Schläge mit dem Holzhammer auf eine Planke, der Rumpf klingt hohl mit
                var x = Buf(0.6);
                for (int k = 0; k < 2; k++)
                {
                    double at = k * 0.25, hard = 1 - k * 0.2;
                    Tone(x, at, 232 * p, 0.045, 0.8 * hard, 205 * p);
                    Tone(x, at, 118 * p, 0.07, 0.6 * hard, 96 * p);
                    Mix(x, Env(Band(Noise(0.06, rng), 1050 * p, 1.2), 0.0006, 0.01), at, 1.5 * hard);
                }
                return x;
            }
            case Sound.NetWinch:
            {
                // die Klinke fällt Zahn um Zahn ins Rad, die Trommel ächzt in den Böcken, nasses Seil knirscht darauf; aneinandergereiht läuft sie durch
                var x = Buf(1.1);
                for (int k = 0; k < 8; k++)
                {
                    double at = k * 0.125 + rng.NextDouble() * 0.008, hard = k % 2 == 0 ? 1 : 0.75;
                    Mix(x, Env(Band(Noise(0.04, rng), (1150 + rng.NextDouble() * 160) * p, 3), 0.0008, 0.009), at, 1.3 * hard);
                    Tone(x, at, 268 * p, 0.022, 0.45 * hard, 236 * p);
                    Tone(x, at, 104 * p, 0.04, 0.4 * hard, 92 * p);
                }
                Creak(x, rng, 0.02, 0.5, 96 * p, 124 * p, 0.1);
                Creak(x, rng, 0.5, 0.52, 118 * p, 90 * p, 0.1);
                var rope = Band(Noise(1.05, rng), 640 * p, 1.4);
                Swell(rope, 0.12, 0.12);
                Mix(x, rope, 0, 0.3);
                return x;
            }
            case Sound.NetSplash:
            {
                // erst klatschen die Bretter auf, dann rauscht das Netz hinterher und zieht Luft mit hinunter
                var x = Buf(1.9);
                foreach (var (at, hard) in new[] { (0.0, 1.0), (0.17, 0.8) })
                {
                    Mix(x, Env(Low(Noise(0.4, rng), 420 * p), 0.004, 0.09), at, 1.7 * hard);
                    Mix(x, Env(Band(Noise(0.4, rng), 1250 * p, 0.6), 0.006, 0.07), at, 1.0 * hard);
                }
                for (int k = 0; k < 7; k++) Tone(x, 0.04 + k * 0.075 + rng.NextDouble() * 0.02, (520 + rng.NextDouble() * 240) * p, 0.014, 0.16); // Korken schlagen aneinander
                var mesh = Band(Noise(1.1, rng), 1700 * p, 0.6);
                Swell(mesh, 0.25, 0.75);
                Mix(x, mesh, 0.2, 0.5);
                Bubbles(x, rng, 40, 0.3, 1.7, 230 * p, 900 * p, 0.09);
                return x;
            }
            case Sound.NetCatch:
            {
                // der Knoten geht auf: ein nasser Schwall, viele Fische klatschen auf die Planken und schlagen noch ein wenig
                var x = Buf(1.7);
                Mix(x, Env(Low(Noise(0.5, rng), 520 * p), 0.02, 0.13), 0, 1.3);
                for (double t = 0.03; t < 1.45; t += 0.025 + rng.NextDouble() * (0.04 + t * 0.11))
                {
                    double force = System.Math.Exp(-t * 1.3) * (0.7 + rng.NextDouble() * 0.5);
                    Mix(x, Env(Low(Noise(0.07, rng), (650 + rng.NextDouble() * 700) * p), 0.001, 0.016), t, 1.3 * force);
                    Tone(x, t, (128 + rng.NextDouble() * 70) * p, 0.024, 0.5 * force, 84 * p);
                    Mix(x, Env(High(Noise(0.06, rng), 2300 * p), 0.002, 0.014), t + 0.006, 0.22 * force);
                }
                Bubbles(x, rng, 12, 0.1, 1.3, 500 * p, 1300 * p, 0.05);
                return x;
            }
            case Sound.LoopHull:
            {
                // Wasser streicht an den Planken entlang und gluckst am Bug
                var bed = Band(Noise(3.25, rng), 820, 0.5);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.4 + 0.1 * System.Math.Sin(2 * System.Math.PI * i / Rate) + 0.06 * System.Math.Sin(2 * System.Math.PI * 3 * i / Rate + 1));
                var x = Looped(bed, 0.25);
                var drops = Buf(3.0);
                Bubbles(drops, rng, 55, 0, 2.95, 260, 1050, 0.1);
                MixWrap(x, drops, 0, 1.0);
                return x;
            }
            case Sound.LoopBoatSteam:
            {
                // vier Hübe in zwei Sekunden: ein tiefer Stampfer, darüber der Abdampf; dazwischen schlagen die Schaufeln aufs Wasser
                var bed = Low(High(Noise(2.25, rng), 200), 900);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.14f;
                var x = Looped(bed, 0.25);
                for (int k = 0; k < 4; k++)
                {
                    var thump = Buf(0.4);
                    Tone(thump, 0, 74, 0.07, 1.0, 50, 0.006);
                    Mix(thump, Env(Low(High(Noise(0.4, rng), 220), 1300), 0.02, k % 2 == 0 ? 0.08 : 0.055), 0.02, 0.7);
                    MixWrap(x, thump, k * 0.5, k % 2 == 0 ? 1.0 : 0.8);
                }
                for (int k = 0; k < 8; k++) MixWrap(x, Env(Band(Noise(0.16, rng), 640 + rng.NextDouble() * 260, 0.8), 0.015, 0.035), 0.12 + k * 0.25, 0.45);
                return x;
            }
            case Sound.LoopBoatMotor:
            {
                // ein ruhiger Ton mit Obertönen, darunter quirlt die Schraube
                var x = Looped(Band(Noise(2.25, rng), 520, 0.7), 0.25);
                for (int i = 0; i < x.Length; i++) x[i] *= 0.28f;
                Beat(x, 7, 0.5);
                var tone = Hum(2.0, 132, 0.6, 1, 0.35, 0.3, 0.12, 0.08);
                Beat(tone, 1.5, 0.1);
                MixWrap(x, tone, 0, 0.8);
                return x;
            }
            case Sound.LoopFoils:
            {
                // die Stelzen schneiden durchs Wasser: ein helles, gleichmäßiges Rauschen über tiefem Sog
                var x = Looped(Low(High(Noise(2.25, rng), 1500), 5200), 0.25);
                Beat(x, 1, 0.18);
                MixWrap(x, Looped(Low(Noise(2.25, rng), 260), 0.25), 0, 1.3);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Schweres Tuch schlägt einmal.</summary>
    private static float[] Slap(Random rng, double p)
    {
        var x = Buf(0.34);
        Mix(x, Env(Band(Noise(0.2, rng), 980 * p, 0.7), 0.004, 0.028), 0, 1.0);
        Mix(x, Env(Low(Noise(0.25, rng), 260 * p), 0.006, 0.045), 0, 1.6);
        Mix(x, Env(High(Noise(0.12, rng), 2400), 0.01, 0.02), 0.03, 0.22);
        return x;
    }
}
