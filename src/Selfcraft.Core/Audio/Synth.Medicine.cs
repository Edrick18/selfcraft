using System;

namespace Selfcraft.Core.Audio;

/// <summary>Heilmittel: ein Verband wird angelegt (Stoff rascheln), eine Salbe oder ein Umschlag aufgetragen (weiches Schmieren und Tupfen).</summary>
public static partial class Synth
{
    private static float[]? Medicine(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.Bandage:
            {
                // Leinen wird abgerissen, zweimal um den Arm gezogen und festgedrückt: ein kurzes Ratschen, weiche Wicklungen, ein leises Tupfen am Ende
                var x = Buf(0.9);
                Grains(x, rng, 22, 0.16, 0.010, 2200 * p, 6200 * p, 0.55, 1.2);
                for (int k = 0; k < 2; k++)
                {
                    double at = 0.22 + k * 0.24;
                    var wrap = Band(Noise(0.3, rng), (1700 + k * 380) * p, 0.9);
                    Swell(wrap, 0.07, 0.18);
                    Mix(x, wrap, at, 0.6);
                    var fibers = Buf(0.3);
                    Grains(fibers, rng, 8, 0.22, 0.02, 1400 * p, 4200 * p, 0.35, 0.9);
                    Mix(x, fibers, at, 0.7);
                }
                Mix(x, Env(Low(Noise(0.1, rng), 380 * p), 0.004, 0.026), 0.72, 0.9);
                Tone(x, 0.72, 118 * p, 0.03, 0.22);
                return x;
            }
            case Sound.Salve:
            {
                // zweimal tupfen, dann weich verstreichen, mit ein paar feuchten Bläschen, zum Schluss noch ein Tupfen
                var x = Buf(0.95);
                for (int k = 0; k < 2; k++)
                {
                    double at = k * 0.09;
                    Mix(x, Env(Low(Noise(0.07, rng), 700 * p), 0.004, 0.014), at, 0.9);
                    Tone(x, at, (210 - k * 25) * p, 0.02, 0.35, 150 * p, 0.003);
                }
                var smear = Low(Band(Noise(0.55, rng), 1100 * p, 0.7), 2400);
                Waver(smear, 9, 0.35);
                Swell(smear, 0.18, 0.3);
                Mix(x, smear, 0.22, 0.8);
                Bubbles(x, rng, 4, 0.25, 0.7, 250, 600, 0.12);
                Mix(x, Env(Low(Noise(0.08, rng), 600 * p), 0.004, 0.016), 0.76, 0.7);
                return x;
            }
            default:
                return null;
        }
    }
}
