using System;

namespace Selfcraft.Core.Audio;

/// <summary>Dauerklänge der Landschaft: Brandung, Schnelle und Wasserfall, Wind in Laub und Nadeln, Regen auf dem Dach und im Laub.</summary>
public static partial class Synth
{
    internal static SoundInfo LandscapeInfo(Sound s) => s switch
    {
        Sound.LoopSurf => new(1, 0.24f, 56, true),
        Sound.LoopRapids => new(1, 0.24f, 26, true),
        Sound.LoopFall => new(1, 0.34f, 44, true),
        Sound.LoopFoliage => new(1, 0.24f, 16, true),
        Sound.LoopNeedles => new(1, 0.26f, 16, true),
        Sound.LoopRoof => new(1, 0.19f, 16, true),
        _ => new(1, 0.2f, 16, true), // LoopCanopy
    };

    private static float[]? Landscape(Sound sound, Random rng)
    {
        switch (sound)
        {
            case Sound.LoopSurf:
            {
                // Eine Welle in 7,5 s: Sie rollt dumpf an, bricht, der Schaum zischt den Strand hinauf und nimmt beim Ablaufen den Kies mit
                const double seconds = 7.5, crest = 0.3;
                var raw = Noise(seconds + 0.4, rng);
                var foam = High(Noise(seconds + 0.4, rng), 2600);
                var deep = High(Low(Low(Noise(seconds + 0.4, rng), 130), 200), 45);
                double y = 0, z = 0;
                for (int i = 0; i < raw.Length; i++)
                {
                    double u = (double)i / Rate / seconds % 1;
                    double wave = u < crest ? System.Math.Pow(u / crest, 2.4) : System.Math.Exp(-(u - crest) / 0.17);
                    double hiss = u < crest - 0.03 ? 0 : (1 - System.Math.Exp(-(u - crest + 0.03) / 0.035)) * System.Math.Exp(-(u - crest) / 0.2);
                    double a = 1 - System.Math.Exp(-2 * System.Math.PI * (230 + 2300 * wave) / Rate);
                    y += a * (raw[i] - y);
                    z += a * (y - z);
                    raw[i] = (float)(z * (0.14 + 0.95 * wave) + foam[i] * (0.012 + 0.2 * hiss) + deep[i] * 2.2 * wave);
                }
                var x = Looped(raw, 0.4);
                var pebbles = Buf(2.2);
                Grains(pebbles, rng, 90, 2.1, 0.012, 1300, 4200, 0.09, 2);
                MixWrap(x, Shape(pebbles, 0.5, 0.6), seconds * 0.6, 1);
                return x;
            }
            case Sound.LoopRapids:
            {
                // Schnelle: heller und dichter als der Bach, darunter ein Grollen über den Steinen
                var bed = Band(Noise(4.3, rng), 1500, 0.45);
                Mix(bed, Low(Noise(4.3, rng), 260), 0, 0.8);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.85 + 0.1 * System.Math.Sin(2 * System.Math.PI * i / Rate / 2) + 0.05 * System.Math.Sin(2 * System.Math.PI * i / Rate * 1.75 + 1));
                var x = Looped(bed, 0.3);
                var drops = Buf(4.0);
                Bubbles(drops, rng, 260, 0, 3.95, 380, 2100, 0.13);
                MixWrap(x, drops, 0, 1);
                return x;
            }
            case Sound.LoopFall:
            {
                // Wasserfall: ein breites Rauschen ohne Glucksen, unten schlägt es tief auf
                var bed = Low(Low(Noise(5.4, rng), 2200), 4200);
                Mix(bed, High(Low(Low(Noise(5.4, rng), 170), 260), 45), 0, 3.2);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)(0.9 + 0.06 * System.Math.Sin(2 * System.Math.PI * i / Rate / 2.5) + 0.04 * System.Math.Sin(2 * System.Math.PI * i / Rate * 1.4));
                var x = Looped(bed, 0.4);
                Crackle(x, rng, 160, 700, 3000, 0.22);
                return x;
            }
            case Sound.LoopFoliage:
            {
                // Laub: tausend Blätter reiben aneinander, die Bö geht hindurch
                const double seconds = 7;
                var bed = Low(Low(Low(High(Noise(seconds + 0.4, rng), 1100), 3000), 3600), 4800);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)Gust((double)i / Rate / seconds, 0.3);
                var x = Looped(bed, 0.4);
                var leaves = Buf(seconds);
                Crackle(leaves, rng, 520, 1900, 5200, 0.22);
                for (int i = 0; i < leaves.Length; i++) leaves[i] *= (float)Gust((double)i / Rate / seconds, 0.05);
                MixWrap(x, leaves, 0, 1);
                return x;
            }
            case Sound.LoopNeedles:
            {
                // Nadeln rascheln nicht: ein tiefes, gleichmäßiges Sausen
                const double seconds = 7.4;
                var bed = Band(Noise(seconds + 0.5, rng), 620, 0.8);
                Mix(bed, Band(Noise(seconds + 0.5, rng), 1350, 1.4), 0, 0.35);
                for (int i = 0; i < bed.Length; i++) bed[i] *= (float)Gust((double)i / Rate / seconds, 0.4);
                return Looped(bed, 0.5);
            }
            case Sound.LoopRoof:
            {
                // Regen auf dem Dach, von drinnen: dumpfes Trommeln, das Zischen bleibt draußen
                var bed = Low(Low(High(Noise(4.3, rng), 160), 700), 1200);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.55f;
                var x = Looped(bed, 0.3);
                Crackle(x, rng, 420, 420, 1500, 0.5);
                return Low(x, 2600);
            }
            case Sound.LoopCanopy:
            {
                // Regen im Laub: einzelne Tropfen auf Blättern, von Zeit zu Zeit fällt ein dicker
                var bed = Low(Low(High(Noise(4.3, rng), 1100), 3200), 4200);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.22f;
                var x = Looped(bed, 0.3);
                Crackle(x, rng, 300, 1300, 4600, 0.4);
                Crackle(x, rng, 26, 600, 1300, 0.9);
                return x;
            }
            default:
                return null;
        }

        // Böen über einen Umlauf der Schleife: gehen am Ende glatt in den Anfang über, nie ganz still
        static double Gust(double u, double least)
        {
            double g = 0.5 + 0.3 * System.Math.Sin(2 * System.Math.PI * u) + 0.2 * System.Math.Sin(2 * System.Math.PI * 3 * u + 1.7);
            return least + (1 - least) * g * g * (3 - 2 * g);
        }
    }
}
