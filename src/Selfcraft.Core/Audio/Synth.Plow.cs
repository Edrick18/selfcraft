using System;

namespace Selfcraft.Core.Audio;

/// <summary>Hakenpflug: Die Schar reißt den Boden auf, und beim Anhängen klappt Holz an Holz und das Geschirr zieht sich fest.</summary>
public static partial class Synth
{
    internal static SoundInfo PlowInfo(Sound s) => s == Sound.PlowFurrow ? new(5, 0.42f, 24) : new(3, 0.5f, 20);

    private static float[]? Plowing(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.PlowFurrow:
            {
                // ein halber Schritt Furche: dumpf schiebt sich die Erde, Wurzeln reißen, Krumen kollern zur Seite, der Baum knarrt leise
                var x = Buf(0.66);
                var earth = Low(High(Noise(0.62, rng), 70), 430 * p);
                double wobble = 7 + rng.NextDouble() * 4, phase = rng.NextDouble() * 6;
                for (int i = 0; i < earth.Length; i++) earth[i] *= (float)(0.7 + 0.3 * System.Math.Sin(2 * System.Math.PI * wobble * i / Rate + phase));
                Swell(earth, 0.12, 0.26);
                Mix(x, earth, 0, 1.6);
                Grains(x, rng, 22, 0.56, 0.016, 240 * p, 900 * p, 0.34);
                Grains(x, rng, 7, 0.4, 0.006, 1500 * p, 3600 * p, 0.14); // Wurzeln
                if (rng.Next(2) == 0) Creak(x, rng, 0.08, 0.3, 120 * p, 150 * p, 0.09);
                return x;
            }
            case Sound.PlowHitch:
            {
                // Holz an Holz, dann Leder und Seil, die sich spannen
                var x = Buf(0.62);
                Tone(x, 0.0, 205 * p, 0.05, 0.7, 150 * p);
                Mix(x, Env(Band(Noise(0.05, rng), 900 * p, 1.2), 0.001, 0.014), 0, 1.1);
                Tone(x, 0.11, 160 * p, 0.06, 0.45, 120 * p);
                Mix(x, Env(Low(Noise(0.06, rng), 600), 0.002, 0.02), 0.11, 0.7);
                Creak(x, rng, 0.2, 0.3, 330 * p, 430 * p, 0.2);
                Grains(x, rng, 9, 0.5, 0.01, 1200 * p, 3000 * p, 0.09);
                return x;
            }
            default:
                return null;
        }
    }
}
