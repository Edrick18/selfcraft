using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Angeln: Ausholen, Schwirren der Schnur, der Schwimmer auf dem Wasser, Rute und Schnur unter Zug, der Fisch an Land, die Reuse; dazu Bremse und
/// Zahnräder der Rolle und das Glöckchen der Grundrute.
/// </summary>
public static partial class Synth
{
    /// <summary>Das Glöckchen an der Grundrute: so viele Schläge des Klöppels, hell und schnell; je länger es läutet, desto unruhiger.</summary>
    private static float[] Jingle(Random rng, double p, int strokes, double gap, double seconds)
    {
        var x = Buf(seconds);
        double at = 0;
        for (int i = 0; i < strokes; i++)
        {
            double force = (i % 2 == 0 ? 1 : 0.7) * (1 - 0.5 * i / strokes);
            // Obertöne einer kleinen Bronzeglocke, nicht ganzzahlig
            Tone(x, at, 2150 * p, 0.085, 0.6 * force, 0, 0.0008);
            Tone(x, at, 3420 * p, 0.05, 0.34 * force, 0, 0.0006);
            Tone(x, at, 5230 * p, 0.022, 0.2 * force, 0, 0.0005);
            Mix(x, Env(High(Noise(0.006, rng), 4000 * p), 0.0003, 0.0012), at, 0.35 * force);
            at += gap * (0.8 + rng.NextDouble() * 0.45);
        }
        return x;
    }

    private static float[]? Fishing(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.RodSwing:
            {
                // die Rute geht nach hinten: ein weicher, dunkler Zug durch die Luft
                var x = Buf(0.5);
                var air = Band(Noise(0.42, rng), 520 * p, 1.0);
                Swell(air, 0.24, 0.16);
                Mix(x, air, 0, 0.9);
                Grains(x, rng, 4, 0.3, 0.01, 700 * p, 1500 * p, 0.12);
                return x;
            }
            case Sound.LineWhir:
            {
                // ein heller Peitscher der Rute, dann läuft die Schnur schwirrend ab und wird langsamer
                var x = Buf(1.1);
                var whip = Band(Noise(0.2, rng), 2100 * p, 1.3);
                Swell(whip, 0.07, 0.11);
                Mix(x, whip, 0, 1.0);
                double at = 0.08, gap = 0.011;
                while (at < 1.0)
                {
                    double fade = 1 - (at - 0.08) / 0.95;
                    Mix(x, Env(Band(Noise(0.02, rng), (2900 - 1300 * (1 - fade)) * p, 3), 0.001, 0.005), at, 0.5 * fade);
                    at += gap;
                    gap *= 1.022;
                }
                return x;
            }
            case Sound.BobberPlop:
            {
                // ein kleiner Körper fällt ins Wasser: Spritzer, dann der helle Tropfton der Luftblase
                var x = Buf(0.6);
                Mix(x, Env(High(Noise(0.12, rng), 1500 * p), 0.001, 0.025), 0, 0.5);
                Tone(x, 0.02, 420 * p, 0.05, 0.9, 860 * p);
                Tone(x, 0.09, 640 * p, 0.035, 0.35, 1100 * p);
                Grains(x, rng, 9, 0.3, 0.012, 1200 * p, 3200 * p, 0.16);
                return x;
            }
            case Sound.BobberNibble:
            {
                // ein leises Tippen: der Schwimmer zuckt
                var x = Buf(0.25);
                Tone(x, 0, 760 * p, 0.025, 0.6, 1250 * p);
                Mix(x, Env(High(Noise(0.05, rng), 2200 * p), 0.001, 0.012), 0, 0.25);
                Tone(x, 0.07, 980 * p, 0.018, 0.25, 1500 * p);
                return x;
            }
            case Sound.BobberDive:
            {
                // er wird hinabgezogen: ein satter Gluckser und Blasen, die nachkommen
                var x = Buf(0.75);
                Tone(x, 0, 560 * p, 0.09, 1.0, 190 * p);
                Mix(x, Env(Low(Noise(0.2, rng), 900 * p), 0.002, 0.05), 0, 0.8);
                for (int i = 0; i < 5; i++) Tone(x, 0.16 + i * 0.075 + rng.NextDouble() * 0.03, (420 + rng.NextDouble() * 320) * p, 0.028, 0.32 - i * 0.045, 900 * p);
                return x;
            }
            case Sound.RodCreak:
            {
                // Holz unter Biegung: ruckendes Knarren, dichter werdend
                var x = Buf(0.6);
                double at = 0;
                double gap = 0.05;
                while (at < 0.5)
                {
                    Mix(x, Env(Band(Noise(0.03, rng), (340 + rng.NextDouble() * 90) * p, 5), 0.001, 0.012), at, 1.0);
                    Tone(x, at, (190 + rng.NextDouble() * 30) * p, 0.014, 0.22);
                    at += gap;
                    gap *= 0.93;
                }
                Swell(x, 0.3, 0.25);
                return x;
            }
            case Sound.LineSing:
            {
                // die straffe Schnur singt: ein dünner, schwebender Ton
                var x = Buf(0.7);
                Tone(x, 0, 940 * p, 0.3, 0.5, 0, 0.09);
                Tone(x, 0, 947 * p, 0.3, 0.4, 0, 0.12);
                Tone(x, 0, 1885 * p, 0.16, 0.16, 0, 0.09);
                var rub = Band(Noise(0.6, rng), 1900 * p, 6);
                Swell(rub, 0.2, 0.35);
                Mix(x, rub, 0, 0.35);
                return x;
            }
            case Sound.LineSnap:
            {
                // ein trockener Knall, die Schnur peitscht zurück, die Rute schwingt aus
                var x = Buf(0.9);
                Mix(x, Env(Noise(0.03, rng), 0.0005, 0.006), 0, 1.3);
                Tone(x, 0, 1500 * p, 0.05, 0.9, 380 * p);
                var lash = Band(Noise(0.25, rng), 2600 * p, 1.2);
                Swell(lash, 0.03, 0.16);
                Mix(x, lash, 0.03, 0.7);
                for (int i = 0; i < 5; i++) Tone(x, 0.12 + i * 0.085, 118 * p, 0.03, 0.42 / (1 + i));
                return x;
            }
            case Sound.FishFlap:
            {
                // nasse Schläge der Flosse und Spritzer, ungleichmäßig
                var x = Buf(0.75);
                double at = 0;
                for (int i = 0; i < 5; i++)
                {
                    double force = 1 - i * 0.12;
                    Mix(x, Env(Low(Noise(0.07, rng), (700 + rng.NextDouble() * 500) * p), 0.001, 0.018), at, 1.3 * force);
                    Tone(x, at, (150 + rng.NextDouble() * 50) * p, 0.025, 0.4 * force, 90 * p);
                    Mix(x, Env(High(Noise(0.09, rng), 2400 * p), 0.002, 0.022), at + 0.008, 0.28 * force);
                    at += 0.07 + rng.NextDouble() * 0.08;
                }
                return x;
            }
            case Sound.TrapCreak:
            {
                // Weidenruten reiben aneinander, Wasser tropft ab
                var x = Buf(0.6);
                Grains(x, rng, 34, 0.32, 0.012, 480 * p, 1500 * p, 0.5, 3);
                Mix(x, Env(Band(Noise(0.25, rng), 420 * p, 2.2), 0.04, 0.08), 0, 0.5);
                for (int i = 0; i < 3; i++) Tone(x, 0.3 + i * 0.08 + rng.NextDouble() * 0.03, (760 + rng.NextDouble() * 400) * p, 0.02, 0.3, 1400 * p);
                return x;
            }
            case Sound.ReelBrake:
            {
                // die Bremse rutscht: Die Sperrklinke rattert über die Zähne, dass es surrt, und wird zum Ende hin langsamer
                var x = Buf(0.55);
                double at = 0, gap = 0.0072;
                while (at < 0.46)
                {
                    double fade = 1 - at / 0.6;
                    Mix(x, Env(Band(Noise(0.01, rng), (2300 + 500 * fade) * p, 4), 0.0004, 0.0022), at, 0.9 * fade);
                    Tone(x, at, 1180 * p, 0.0025, 0.3 * fade, 0, 0.0004);
                    at += gap;
                    gap *= 1.011;
                }
                var hum = Band(Noise(0.5, rng), 560 * p, 3);
                Swell(hum, 0.05, 0.3);
                Mix(x, hum, 0, 0.35);
                return x;
            }
            case Sound.ReelClick:
            {
                // Zahnräder der Rolle: zwei knappe Klicks, metallisch und trocken
                var x = Buf(0.14);
                foreach (var (at, force) in ((double, double)[])[(0, 1), (0.055, 0.6)])
                {
                    Mix(x, Env(Band(Noise(0.012, rng), 3100 * p, 3), 0.0004, 0.002), at, force);
                    Tone(x, at, 1650 * p, 0.006, 0.35 * force, 0, 0.0005);
                }
                return x;
            }
            case Sound.BellSoft:
                return Jingle(rng, p, 3, 0.055, 0.6);
            case Sound.BellLoud:
                return Jingle(rng, p, 9, 0.07, 1.3);
            default:
                return null;
        }
    }
}
