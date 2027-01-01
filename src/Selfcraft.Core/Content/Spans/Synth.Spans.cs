using Selfcraft.Core.Content;

namespace Selfcraft.Core.Audio;

/// <summary>Brücken, Seilbahn und Wurfhaken (Paket Spans).</summary>
public static partial class Synth
{
    internal static SoundInfo SpanInfo(Sound sound) => sound switch
    {
        Sound.SpanCreak => new(5, 14),
        Sound.SpanRope => new(3, 18),
        Sound.SpanChain => new(4, 26),
        Sound.SpanFlap => new(3, 40),
        Sound.SpanDock => new(3, 24),
        Sound.HookWhirl => new(3, 14),
        Sound.HookCatch => new(3, 26),
        Sound.TrolleyCatch => new(3, 16),
        Sound.LoopTrolley => new(1, 24, true),
        _ => new(1, 22, true),
    };

    private static float[]? OfSpans(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.SpanCreak:
            {
                // Seil spannt sich, Holz reibt: kurze Rucke, die höher werden
                var x = Buf(0.5);
                double at = 0.01, hz = (190 + rng.NextDouble() * 120) * p;
                for (int k = 0; k < 11; k++)
                {
                    Tone(x, at, hz, 0.016, 0.3 * System.Math.Sin((k + 1) / 12.0 * System.Math.PI), hz * 1.06);
                    Tone(x, at, hz * 2.63, 0.008, 0.1, hz * 2.7);
                    at += 0.024 + rng.NextDouble() * 0.018;
                    hz *= 1.018;
                }
                var rub = Band(Noise(0.45, rng), 1400 * p, 1.6);
                Swell(rub, 0.12, 0.25);
                Mix(x, rub, 0.02, 0.12);
                return x;
            }
            case Sound.SpanRope:
            {
                // Seil schurrt durch die Hand und wird mit einem Ruck festgezogen
                var x = Buf(0.75);
                var run = Band(Noise(0.5, rng), 1800 * p, 0.8);
                Beat(run, 24, 0.4);
                Swell(run, 0.08, 0.12);
                Mix(x, run, 0, 0.5);
                Tone(x, 0.5, 130 * p, 0.05, 0.6, 105 * p);
                Tone(x, 0.51, 320 * p, 0.03, 0.25, 300 * p);
                var pull = Low(Noise(0.14, rng), 700);
                Swell(pull, 0.01, 0.1);
                Mix(x, pull, 0.5, 0.7);
                return x;
            }
            case Sound.SpanChain:
            {
                // Glied um Glied läuft über die Rolle
                var x = Buf(0.62);
                for (double at = 0; at < 0.5; at += 0.052 + rng.NextDouble() * 0.016)
                {
                    double hz = (1150 + rng.NextDouble() * 900) * p, loud = 0.1 + rng.NextDouble() * 0.1;
                    Tone(x, at, hz, 0.02, loud, hz * 0.98);
                    Tone(x, at, hz * 2.41, 0.012, loud * 0.6, hz * 2.4);
                    Tone(x, at, 260 * p, 0.018, loud * 0.9, 220 * p);
                }
                var bed = Band(Noise(0.58, rng), 2600, 1.2);
                Beat(bed, 17, 0.6);
                Swell(bed, 0.05, 0.15);
                Mix(x, bed, 0, 0.1);
                return x;
            }
            case Sound.SpanFlap:
            {
                // schweres Holz setzt auf, die Ketten klirren nach
                var x = Buf(1.1);
                Tone(x, 0, 74 * p, 0.14, 1.1, 48 * p);
                Tone(x, 0.004, 168 * p, 0.07, 0.6, 140 * p);
                var thud = Low(Noise(0.25, rng), 520);
                Swell(thud, 0.003, 0.2);
                Mix(x, thud, 0, 1.6);
                for (int k = 0; k < 7; k++)
                {
                    double at = 0.06 + k * 0.05 + rng.NextDouble() * 0.03, hz = (1200 + rng.NextDouble() * 1100) * p;
                    Tone(x, at, hz, 0.05, 0.12 * (1 - k / 8.0), hz * 0.99);
                }
                return x;
            }
            case Sound.SpanDock:
            {
                // Rollen laufen auf den Puffer, der Riegel fällt ein
                var x = Buf(0.6);
                Tone(x, 0, 240 * p, 0.05, 0.6, 210 * p);
                Tone(x, 0, 870 * p, 0.09, 0.22, 860 * p);
                Tone(x, 0.13, 1480 * p, 0.05, 0.25, 1460 * p);
                Tone(x, 0.13, 410 * p, 0.04, 0.35, 390 * p);
                var knock = Low(Noise(0.1, rng), 1300);
                Swell(knock, 0.002, 0.08);
                Mix(x, knock, 0, 0.8);
                Mix(x, knock, 0.13, 0.45);
                return x;
            }
            case Sound.HookWhirl:
            {
                // zweimal kreist er am Seil, dann fliegt er, das Seil läuft nach
                var x = Buf(0.8);
                for (int k = 0; k < 2; k++)
                {
                    var whoosh = Band(Noise(0.2, rng), (620 + k * 160) * p, 1.1);
                    Swell(whoosh, 0.09, 0.1);
                    Mix(x, whoosh, k * 0.17, 0.9 + k * 0.3);
                }
                var run = Band(Noise(0.42, rng), 2100 * p, 1);
                Beat(run, 31, 0.5);
                Swell(run, 0.05, 0.3);
                Mix(x, run, 0.36, 0.4);
                return x;
            }
            case Sound.HookCatch:
            {
                // Eisen schlägt auf Stein, rutscht ein Stück und beißt
                var x = Buf(0.55);
                Tone(x, 0, 2150 * p, 0.07, 0.4, 2130 * p);
                Tone(x, 0, 3390 * p, 0.05, 0.22, 3370 * p);
                Tone(x, 0.002, 620 * p, 0.03, 0.4, 590 * p);
                var scrape = Band(Noise(0.2, rng), 3200 * p, 1.4);
                Beat(scrape, 40, 0.5);
                Swell(scrape, 0.03, 0.1);
                Mix(x, scrape, 0.06, 0.35);
                Tone(x, 0.26, 1720 * p, 0.05, 0.35, 1700 * p);
                Tone(x, 0.26, 300 * p, 0.03, 0.35, 270 * p);
                return x;
            }
            case Sound.TrolleyCatch:
            {
                // die Rolle schnappt auf das Seil, es singt kurz
                var x = Buf(0.6);
                Tone(x, 0, 980 * p, 0.03, 0.4, 950 * p);
                Tone(x, 0.03, 1900 * p, 0.03, 0.2, 1880 * p);
                Tone(x, 0.02, 176 * p, 0.2, 0.35, 190 * p);
                Tone(x, 0.02, 353 * p, 0.14, 0.16, 378 * p);
                return x;
            }
            case Sound.LoopTrolley:
            {
                // zwei kleine Rollen sausen auf dem Seil
                var x = Noise(2.3, rng);
                var hiss = Band(x, 1900, 1.4);
                Beat(hiss, 9, 0.25);
                var y = Looped(hiss, 0.3);
                for (int i = 0; i < y.Length; i++)
                {
                    double t = (double)i / Rate;
                    y[i] = (float)(y[i] * 0.7 + 0.1 * System.Math.Sin(t * System.Math.Tau * 420) * (1 + 0.4 * System.Math.Sin(t * System.Math.Tau * 8)) + 0.05 * System.Math.Sin(t * System.Math.Tau * 841));
                }
                return y;
            }
            case Sound.LoopCableway:
            {
                // schwere Rollen, das Seil brummt, alle halbe Sekunde ein Schlag vom Seilschloss
                var low = Low(Noise(2.3, rng), 300);
                Beat(low, 6, 0.3);
                var y = Looped(low, 0.3);
                for (int i = 0; i < y.Length; i++)
                {
                    double t = (double)i / Rate, tick = t % 0.5;
                    y[i] = (float)(y[i] * 1.5 + 0.12 * System.Math.Sin(t * System.Math.Tau * 92) + 0.07 * System.Math.Sin(t * System.Math.Tau * 185)
                        + 0.25 * System.Math.Exp(-tick / 0.02) * System.Math.Sin(tick * System.Math.Tau * 480));
                }
                return y;
            }
        }
        return null;
    }
}
