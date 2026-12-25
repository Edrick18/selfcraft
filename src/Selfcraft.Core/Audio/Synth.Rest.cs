using System;

namespace Selfcraft.Core.Audio;

/// <summary>Teil 5: Ruhe und Schlaf: sich hinlegen, ein ruhiger Atemzug im Schlaf und das Aufstehen mit Gähnen.</summary>
public static partial class Synth
{
    private static float[]? Rest(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.Lie:
            {
                // Stroh und Stoff rascheln, das Gewicht sinkt tief hinein, dann noch einmal kurz zurechtrücken
                var x = Buf(1.0);
                Grains(x, rng, 32, 0.42, 0.03, 1500 * p, 5200 * p, 0.7, 0.9);
                Mix(x, Env(Low(Noise(0.3, rng), 260 * p), 0.04, 0.09), 0.02, 1.5);
                var settle = Buf(0.3);
                Grains(settle, rng, 12, 0.2, 0.025, 1200 * p, 4000 * p, 0.7, 0.9);
                Mix(x, settle, 0.5 + rng.NextDouble() * 0.1, 0.45);
                return x;
            }
            case Sound.Slumber:
            {
                // ein ruhiger Atemzug: langsam ein, kurze Pause, länger aus, dazu ein Hauch Brummen in der Kehle
                double inhale = 1.2 + rng.NextDouble() * 0.3, exhale = 1.5 + rng.NextDouble() * 0.3, gap = 0.25;
                var x = Buf(inhale + gap + exhale + 0.3);
                var air = Band(Noise(inhale, rng), 560 * p, 0.8);
                Swell(air, inhale * 0.6, inhale * 0.4);
                Mix(x, air, 0, 1.0);
                var breath = Band(Noise(exhale, rng), 400 * p, 0.7);
                Swell(breath, exhale * 0.3, exhale * 0.7);
                Mix(x, breath, inhale + gap, 1.2);
                var hum = Buf(inhale * 0.85);
                double phase = 0;
                for (int i = 0; i < hum.Length; i++)
                {
                    phase += 2 * System.Math.PI * (84 * p + 6 * System.Math.Sin(2 * System.Math.PI * 3.1 * i / Rate)) / Rate;
                    hum[i] = (float)(System.Math.Sin(phase) + 0.5 * System.Math.Sin(2 * phase));
                }
                Swell(hum, inhale * 0.5, inhale * 0.35);
                Mix(x, Low(hum, 400), 0.1, 0.12);
                return x;
            }
            case Sound.Cough:
            {
                // zwei, drei Stöße: ein harter Knacks in der Kehle, dahinter viel Luft und ein kurzer, rauer Ton
                int bursts = 2 + rng.Next(2);
                var x = Buf(0.45 * bursts + 0.35);
                for (int i = 0; i < bursts; i++)
                {
                    double at = i * (0.34 + rng.NextDouble() * 0.06), gain = 1 - 0.18 * i;
                    Mix(x, Env(Band(Noise(0.06, rng), 1500 * p, 1.2), 0.002, 0.018), at, 1.3 * gain);
                    var air = Band(Noise(0.3, rng), 780 * p, 0.8);
                    Swell(air, 0.02, 0.24);
                    Mix(x, air, at + 0.015, 1.1 * gain);
                    double down = 175 - 14 * i;
                    var voice = Voice(rng, 0.17, u => (down - 60 * u) * p, 0.2, 0.7, (620 * p, 3, 1), (1150 * p, 4, 0.5), (2400, 5, 0.2));
                    Shape(voice, 0.015, 0.12);
                    Mix(x, voice, at + 0.01, 0.8 * gain);
                }
                return x;
            }
            case Sound.Yawn:
            {
                // Stroh raschelt, dann ein langes, sinkendes „Aah“ mit viel Luft, am Ende ein Seufzer
                var x = Buf(1.7);
                Grains(x, rng, 14, 0.25, 0.025, 1400 * p, 4500 * p, 0.45, 0.9);
                var voice = Voice(rng, 1.1, u => (230 + 80 * System.Math.Sin(System.Math.PI * u) - 70 * u) * p, 0.05, 0.4,
                    (700 * p, 3, 1), (1250 * p, 4, 0.55), (2600, 5, 0.18));
                Shape(voice, 0.3, 0.45);
                Mix(x, voice, 0.2, 1);
                var sigh = Band(Noise(0.5, rng), 450 * p, 0.7);
                Swell(sigh, 0.12, 0.35);
                Mix(x, sigh, 1.15, 0.5);
                return x;
            }
            default:
                return null;
        }
    }
}
