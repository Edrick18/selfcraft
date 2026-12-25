using System;

namespace Selfcraft.Core.Audio;

/// <summary>Lorenbahn: Räder auf Schienen und an ihren Stößen, Puffer, Kupplung und Fahrhebel, Auspuffschläge und Pfiff der Grubenlok. Wann was klingt, steht in <see cref="WagonNoise"/>.</summary>
public static partial class Synth
{
    internal static SoundInfo WagonInfo(Sound sound) => sound switch
    {
        Sound.WagonBump => new(3, 0.6f, 34),
        Sound.WagonCouple => new(3, 0.5f, 24),
        Sound.WagonLever => new(2, 0.4f, 18),
        Sound.RailJoint => new(4, 0.24f, 26),
        Sound.LocoChuff => new(4, 0.4f, 48),
        Sound.LocoWhistle => new(2, 0.7f, 80),
        _ => new(1, 0.34f, 30, true), // Rollen auf Schienen
    };

    private static float[]? OnRails(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.WagonBump:
            {
                // Eisen auf Eisen, die leere Wanne dröhnt nach, die Kette am Haken klirrt
                var x = Buf(0.95);
                Tone(x, 0, 88 * p, 0.08, 1.1, 60 * p);
                foreach (var (hz, amp, ring) in new[] { (236.0, 0.55, 0.16), (397.0, 0.34, 0.12), (655.0, 0.2, 0.09), (1130.0, 0.12, 0.05) }) Tone(x, 0.002, hz * p, ring, amp, hz * p * 0.985);
                Mix(x, Env(Band(Noise(0.12, rng), 1500 * p, 1), 0.0006, 0.012), 0, 1.4);
                Mix(x, Env(Low(Noise(0.3, rng), 260), 0.002, 0.05), 0, 1.2);
                for (int k = 0; k < 4; k++) Tone(x, 0.09 + k * 0.05 + rng.NextDouble() * 0.03, (1900 + rng.NextDouble() * 900) * p, 0.02, 0.1 - k * 0.018);
                return x;
            }
            case Sound.WagonCouple:
            {
                // Kettenglieder laufen über den Haken, dann fällt er ein
                var x = Buf(0.8);
                for (int k = 0; k < 6; k++)
                {
                    double at = k * 0.055 + rng.NextDouble() * 0.015, hz = (1500 + rng.NextDouble() * 1300) * p;
                    Tone(x, at, hz, 0.022, 0.2);
                    Tone(x, at, hz * 1.52, 0.014, 0.12);
                    Mix(x, Env(Band(Noise(0.03, rng), 2600 * p, 2), 0.0008, 0.006), at, 0.35);
                }
                Tone(x, 0.4, 310 * p, 0.05, 0.7, 285 * p);
                Tone(x, 0.4, 742 * p, 0.07, 0.4);
                Tone(x, 0.4, 118 * p, 0.05, 0.7, 90 * p);
                Mix(x, Env(Band(Noise(0.08, rng), 1300 * p, 1), 0.0006, 0.012), 0.4, 1.3);
                return x;
            }
            case Sound.WagonLever:
            {
                // die Klinke rattert über drei Zähne und rastet
                var x = Buf(0.42);
                for (int k = 0; k < 4; k++)
                {
                    double at = k * 0.06 + (k == 3 ? 0.03 : 0), hard = k == 3 ? 1 : 0.55;
                    Mix(x, Env(Band(Noise(0.03, rng), 1900 * p, 2.4), 0.0006, 0.006), at, 1.4 * hard);
                    Tone(x, at, 520 * p, 0.02, 0.45 * hard, 480 * p);
                    Tone(x, at, 190 * p, 0.03, 0.4 * hard, 160 * p);
                }
                return x;
            }
            case Sound.RailJoint:
            {
                // die beiden Achsen rumpeln nacheinander über die Lücke zwischen zwei Schienen
                var x = Buf(0.34);
                foreach (var (at, hard) in new[] { (0.0, 1.0), (0.085, 0.72) })
                {
                    Tone(x, at, 132 * p, 0.03, 0.9 * hard, 100 * p);
                    Tone(x, at, 470 * p, 0.018, 0.4 * hard, 440 * p);
                    Tone(x, at, 1240 * p, 0.03, 0.14 * hard);
                    Mix(x, Env(Band(Noise(0.04, rng), 980 * p, 1.1), 0.0008, 0.009), at, 1.3 * hard);
                }
                return x;
            }
            case Sound.LocoChuff:
            {
                // ein Stoß Abdampf durch den engen Schornstein: kurz, trocken, mit hohlem Nachhall
                var x = Buf(0.3);
                Mix(x, Env(Low(High(Noise(0.3, rng), 260), 1700 * p), 0.008, 0.042), 0, 1.5);
                Mix(x, Env(Band(Noise(0.3, rng), 410 * p, 1.6), 0.006, 0.05), 0, 1.6);
                Tone(x, 0, 82 * p, 0.03, 0.5, 62 * p, 0.005);
                return x;
            }
            case Sound.LocoWhistle:
            {
                // zwei Töne, eine kleine Terz auseinander, die erst Luft holen, dann stehen und absacken
                double length = 0.95 + rng.NextDouble() * 0.25;
                var x = Buf(length + 0.25);
                double a = 1180 * p, phaseA = 0, phaseB = 0;
                for (int i = 0; i < x.Length; i++)
                {
                    double t = (double)i / Rate, rise = System.Math.Min(1, t / 0.07), fall = t < length ? 1 : System.Math.Exp(-(t - length) / 0.05);
                    double bend = 0.93 + 0.07 * rise - 0.05 * System.Math.Max(0, t - length) / 0.25 + 0.004 * System.Math.Sin(2 * System.Math.PI * 6.5 * t);
                    phaseA += 2 * System.Math.PI * a * bend / Rate;
                    phaseB += 2 * System.Math.PI * a * 1.19 * bend / Rate;
                    double v = System.Math.Sin(phaseA) + 0.25 * System.Math.Sin(2 * phaseA) + 0.8 * System.Math.Sin(phaseB) + 0.15 * System.Math.Sin(3 * phaseB);
                    x[i] = (float)(v * 0.4 * rise * fall);
                }
                var air = Band(Noise(length + 0.2, rng), 2600 * p, 0.7);
                Swell(air, 0.04, 0.12);
                Mix(x, air, 0, 0.55);
                return x;
            }
            case Sound.LoopRail:
            {
                // tiefes Grollen im Schotter, darüber singt das Eisen; ein leichtes Eiern der Räder
                var x = Looped(Low(Noise(3.25, rng), 210), 0.25);
                for (int i = 0; i < x.Length; i++) x[i] *= 2.4f;
                MixWrap(x, Looped(Band(Noise(3.25, rng), 640, 1.3), 0.25), 0, 0.55);
                MixWrap(x, Looped(Band(Noise(3.25, rng), 2150, 9), 0.25), 0, 0.5);
                Beat(x, 5, 0.22);
                Beat(x, 2, 0.15);
                return x;
            }
            default:
                return null;
        }
    }
}
