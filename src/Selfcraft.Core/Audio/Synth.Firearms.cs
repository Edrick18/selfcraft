using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Waffen mit Patronen: Schüsse in fünf Größen und ein gedämpfter; Trommel, Hebel, Kammerstängel, Vorderschaft und Magazin; eine leere Hülse, die auf den
/// Boden klimpert; umschalten und der leere Klick.
/// </summary>
public static partial class Synth
{
    internal static SoundInfo FirearmInfo(Sound s) => s switch
    {
        Sound.ShotRevolver => new(3, 0.92f, 150),
        Sound.ShotPistol => new(4, 0.85f, 140),
        Sound.ShotRapid => new(5, 0.8f, 150),
        Sound.ShotRifle => new(3, 1f, 190),
        Sound.ShotShell => new(3, 1f, 170),
        Sound.ShotMuffled => new(4, 0.5f, 34),
        Sound.CaseFall => new(5, 0.3f, 12),
        Sound.CylinderTurn or Sound.GunSelect or Sound.GunEmpty => new(2, 0.35f, 12),
        _ => new(3, 0.45f, 16),
    };

    private static float[]? Firearms(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.ShotRevolver: return Boom(rng, 1.2, 104 * p, 3000 * p, 0.85);
            case Sound.ShotPistol: return Crack(rng, 0.8, 138 * p, 3900 * p, 0.6, 0.55);
            case Sound.ShotRapid: return Crack(rng, 0.45, 126 * p, 3500 * p, 0.62, 0.3);
            case Sound.ShotRifle: return Crack(rng, 1.7, 88 * p, 4300 * p, 1.05, 0.9);
            case Sound.ShotShell: return Boom(rng, 1.5, 70 * p, 2100 * p, 1.2);
            case Sound.ShotMuffled:
            {
                // vom Knall bleibt ein Pusten, dahinter schlägt nur noch der Verschluss
                var x = Buf(0.42);
                var puff = Low(Noise(0.2, rng), 1500 * p);
                Swell(puff, 0.004, 0.13);
                Mix(x, puff, 0, 1.5);
                Tone(x, 0, 170 * p, 0.03, 0.7, 90 * p);
                Clack(x, rng, 0.05, 2300 * p, 0.7);
                return x;
            }
            case Sound.CylinderOpen:
            {
                // ein Riegel, die Trommel schwenkt, dann klimpern die Hülsen heraus
                var x = Buf(0.6);
                Clack(x, rng, 0, 2100 * p, 1);
                Clack(x, rng, 0.12, 1300 * p, 0.8);
                for (int i = 0; i < 4; i++) Clink(x, rng, 0.2 + i * 0.05 + rng.NextDouble() * 0.03, (3300 + rng.NextDouble() * 1400) * p, 0.25);
                return x;
            }
            case Sound.CylinderTurn:
            {
                var x = Buf(0.16);
                Clack(x, rng, 0, 2700 * p, 0.6);
                Clack(x, rng, 0.06, 1900 * p, 0.9);
                return x;
            }
            case Sound.RoundIn:
            {
                // Messing gleitet über Stahl und sitzt mit einem satten Klick
                var x = Buf(0.3);
                var slide = Band(Noise(0.12, rng), 2600 * p, 3);
                Swell(slide, 0.08, 0.04);
                Mix(x, slide, 0, 0.45);
                Clink(x, rng, 0.02, 3600 * p, 0.16);
                Clack(x, rng, 0.13, 1500 * p, 1);
                return x;
            }
            case Sound.LeverWork: return Action(rng, 0.5, 0.2, 1500 * p, 1150 * p);
            case Sound.BoltWork: return Action(rng, 0.62, 0.3, 1900 * p, 1400 * p);
            case Sound.PumpWork: return Action(rng, 0.5, 0.18, 1050 * p, 850 * p);
            case Sound.MagazineOut:
            {
                var x = Buf(0.32);
                Clack(x, rng, 0, 2400 * p, 0.8);
                var slide = Band(Noise(0.2, rng), 1700 * p, 2.4);
                Swell(slide, 0.05, 0.14);
                Mix(x, slide, 0.03, 0.6);
                return x;
            }
            case Sound.MagazineIn:
            {
                var x = Buf(0.4);
                var slide = Band(Noise(0.14, rng), 1500 * p, 2.4);
                Swell(slide, 0.1, 0.04);
                Mix(x, slide, 0, 0.6);
                Clack(x, rng, 0.14, 1250 * p, 1.3);
                Clack(x, rng, 0.24, 2300 * p, 0.8);
                return x;
            }
            case Sound.CaseFall:
            {
                // zwei, drei helle Hüpfer
                var x = Buf(0.55);
                double at = 0, pitch = (3800 + rng.NextDouble() * 1200) * p, gain = 0.7;
                for (int i = 0; i < 4; i++)
                {
                    Clink(x, rng, at, pitch * (1 + 0.04 * i), gain);
                    at += (0.15 - 0.032 * i) * (0.85 + rng.NextDouble() * 0.3);
                    gain *= 0.55;
                }
                return x;
            }
            case Sound.GunSelect:
            {
                var x = Buf(0.1);
                Clack(x, rng, 0, 3000 * p, 0.9);
                return x;
            }
            case Sound.GunEmpty:
            {
                // der Hahn schlägt auf nichts
                var x = Buf(0.18);
                Clack(x, rng, 0, 2000 * p, 1);
                Tone(x, 0, 420 * p, 0.02, 0.4);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Der härtere, kürzere Knall der Waffen mit Feinpulver: heller Schlag, wenig Druck, der Nachhall nach <paramref name="roll"/>.</summary>
    private static float[] Crack(Random rng, double seconds, double low, double crack, double body, double roll)
    {
        var x = Buf(seconds);
        Mix(x, Env(Band(Noise(0.05, rng), crack, 0.8), 0.0002, 0.009), 0, 3.2);
        Mix(x, Env(Low(Noise(0.18, rng), 1900), 0.0004, 0.028), 0, 2.4);
        Tone(x, 0, low * 2.4, 0.05, 1.1 * body, low);
        Tone(x, 0.003, low, 0.09, 1.2 * body, low * 0.7);
        var tail = Low(Noise(seconds * 0.9, rng), 620);
        Swell(tail, 0.03, seconds * 0.7);
        Mix(x, tail, 0.03, 0.7 * roll);
        Mix(x, Env(Low(Noise(System.Math.Min(0.35, seconds * 0.6), rng), 1000), 0.002, 0.06), System.Math.Min(0.16, seconds * 0.35), 0.45 * roll);
        return x;
    }

    /// <summary>Stahl schnappt auf Stahl.</summary>
    private static void Clack(float[] x, Random rng, double at, double pitch, double gain)
    {
        Mix(x, Env(Band(Noise(0.025, rng), pitch, 2.6), 0.0004, 0.006), at, 1.3 * gain);
        Tone(x, at, pitch * 0.35, 0.018, 0.5 * gain, pitch * 0.28);
    }

    /// <summary>Dünnes Messing klingt kurz nach.</summary>
    private static void Clink(float[] x, Random rng, double at, double pitch, double gain)
    {
        Tone(x, at, pitch, 0.045, 0.5 * gain);
        Tone(x, at, pitch * 1.53, 0.03, 0.28 * gain);
        Mix(x, Env(Band(Noise(0.01, rng), pitch * 1.1, 2), 0.0003, 0.003), at, 0.6 * gain);
    }

    /// <summary>Hin und zurück: aufreißen, gleiten, zuschlagen.</summary>
    private static float[] Action(Random rng, double seconds, double back, double open, double close)
    {
        var x = Buf(seconds);
        Clack(x, rng, 0, open, 0.9);
        var slide = Band(Noise(back, rng), open * 1.2, 2);
        Swell(slide, back * 0.6, back * 0.3);
        Mix(x, slide, 0.02, 0.5);
        Clack(x, rng, back, close * 1.2, 0.7);
        Clack(x, rng, System.Math.Min(seconds - 0.1, back + 0.14), close, 1.3);
        return x;
    }
}
