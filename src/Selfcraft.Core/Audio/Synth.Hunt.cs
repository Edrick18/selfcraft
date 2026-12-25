using System;

namespace Selfcraft.Core.Audio;

/// <summary>Jagd: Bogen spannen, Armbrust laden und schießen, Schuss der Sehne, Speerwurf und Einschlag.</summary>
public static partial class Synth
{
    private static float[]? Hunt(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.BowDraw:
            {
                // Holz knarrt leise und die Sehne spannt sich: kurze, dichter werdende Knackser
                var x = Buf(0.75);
                Grains(x, rng, 26, 0.55, 0.012, 600 * p, 1900 * p, 0.55, 2.5);
                var stretch = Band(Noise(0.6, rng), 320 * p, 3);
                Swell(stretch, 0.4, 0.15);
                Mix(x, stretch, 0.05, 0.6);
                return x;
            }
            case Sound.BowShot:
            {
                // die Sehne schnalzt, der Bügel federt nach, der Pfeil zischt davon
                var x = Buf(0.55);
                Tone(x, 0, 165 * p, 0.07, 0.9, 110 * p);
                Tone(x, 0.005, 340 * p, 0.035, 0.45);
                Mix(x, Env(Band(Noise(0.08, rng), 2400 * p, 1.2), 0.001, 0.015), 0, 0.8);
                var hiss = Band(Noise(0.3, rng), 3200 * p, 0.9);
                Swell(hiss, 0.04, 0.22);
                Mix(x, hiss, 0.05, 0.45);
                return x;
            }
            case Sound.SpearThrow:
            {
                // ein Schwung durch die Luft, erst hell, dann dunkler
                var x = Buf(0.55);
                var high = Band(Noise(0.35, rng), 1500 * p, 1.1);
                Swell(high, 0.14, 0.18);
                Mix(x, high, 0, 0.8);
                var low = Band(Noise(0.4, rng), 560 * p, 0.9);
                Swell(low, 0.2, 0.18);
                Mix(x, low, 0.08, 1.0);
                return x;
            }
            case Sound.ArrowHit:
            {
                // dumpfer Einschlag mit kurzem Knacken, die Spitze bleibt stecken
                var x = Buf(0.4);
                Mix(x, Env(Low(Noise(0.15, rng), 420 * p), 0.001, 0.03), 0, 1.6);
                Tone(x, 0, 130 * p, 0.045, 0.7, 80 * p);
                Grains(x, rng, 7, 0.05, 0.02, 900 * p, 3200 * p, 0.6);
                Tone(x, 0.04, 70 * p, 0.09, 0.18);
                return x;
            }
            case Sound.CrossbowCrank:
            {
                // die Sperrklinke rattert, während die Sehne nach hinten wandert
                var x = Buf(1.1);
                for (int i = 0; i < 9; i++)
                {
                    double at = 0.06 + i * 0.105;
                    Mix(x, Env(Band(Noise(0.03, rng), (1500 + i * 70) * p, 4), 0.001, 0.007), at, 0.9);
                    Tone(x, at, (320 + i * 14) * p, 0.012, 0.25);
                }
                var creak = Band(Noise(0.9, rng), 380 * p, 3);
                Swell(creak, 0.6, 0.2);
                Mix(x, creak, 0.05, 0.4);
                return x;
            }
            case Sound.CrossbowLoaded:
            {
                // die Nuss rastet ein, der Bolzen klackt in die Rinne
                var x = Buf(0.35);
                Mix(x, Env(Band(Noise(0.03, rng), 2100 * p, 2.5), 0.001, 0.008), 0, 1.1);
                Tone(x, 0, 540 * p, 0.02, 0.5, 420 * p);
                Mix(x, Env(Band(Noise(0.04, rng), 900 * p, 2), 0.001, 0.012), 0.11, 1.0);
                Tone(x, 0.11, 210 * p, 0.03, 0.4);
                return x;
            }
            case Sound.CrossbowShot:
            {
                // härter und tiefer als der Bogen: der Abzug klickt, die Arme schlagen nach vorn
                var x = Buf(0.55);
                Mix(x, Env(Band(Noise(0.02, rng), 3000 * p, 2), 0.001, 0.004), 0, 0.7);
                Tone(x, 0.012, 105 * p, 0.08, 1.0, 62 * p);
                Tone(x, 0.012, 260 * p, 0.03, 0.55, 180 * p);
                Mix(x, Env(Low(Noise(0.12, rng), 900 * p), 0.001, 0.025), 0.012, 1.3);
                var hiss = Band(Noise(0.25, rng), 3600 * p, 1);
                Swell(hiss, 0.03, 0.18);
                Mix(x, hiss, 0.05, 0.4);
                return x;
            }
            default:
                return null;
        }
    }
}
