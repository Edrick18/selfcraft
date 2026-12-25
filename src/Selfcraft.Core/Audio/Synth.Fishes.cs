using System;
using Selfcraft.Core.Figures;

namespace Selfcraft.Core.Audio;

/// <summary>Fische an der Oberfläche: ein Sprung mit Platscher und ein leises Schnappen, das Ringe hinterlässt.</summary>
public static partial class Synth
{
    private static float[]? FishLife(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.FishJump:
            {
                // Er bricht durch die Fläche, hängt kurz in der Luft und klatscht mit der Seite auf
                double leap = FishMotion.RiseSeconds, land = leap + FishMotion.JumpSeconds;
                var x = Buf(land + 0.55);
                Mix(x, Env(Band(Noise(0.12, rng), 1500 * p, 0.9), 0.004, 0.03), leap, 0.5);
                for (int i = 0; i < 4; i++) Tone(x, leap + 0.05 + rng.NextDouble() * 0.25, (900 + rng.NextDouble() * 900) * p, 0.012, 0.1, 1500);
                Mix(x, Env(Band(Noise(0.3, rng), 850 * p, 0.7), 0.004, 0.07), land, 1.3);
                Mix(x, Env(Low(Noise(0.2, rng), 380), 0.003, 0.05), land, 1.0);
                for (int i = 0; i < 7; i++)
                {
                    double f = (380 + rng.NextDouble() * 700) * p;
                    Tone(x, land + 0.05 + rng.NextDouble() * 0.3, f, 0.016, 0.12, f * 1.8);
                }
                return x;
            }
            case Sound.FishRing:
            {
                // Ein Maul schnappt an der Fläche: ein weicher Blubb und zwei Tropfen
                var x = Buf(0.4);
                Tone(x, 0.01, 260 * p, 0.03, 0.7, 520 * p, 0.008);
                Mix(x, Env(Band(Noise(0.08, rng), 1200 * p, 1.1), 0.006, 0.018), 0.02, 0.35);
                Tone(x, 0.12 + rng.NextDouble() * 0.05, 610 * p, 0.018, 0.25, 980 * p);
                Tone(x, 0.2 + rng.NextDouble() * 0.06, 820 * p, 0.014, 0.14, 1300 * p);
                return x;
            }
            default:
                return null;
        }
    }
}
