using System;

namespace Selfcraft.Core.Audio;

/// <summary>Handbohrer: Eisen dreht sich im Fels, und die Stange schlägt auf, wenn sie in einen Hohlraum sackt.</summary>
public static partial class Synth
{
    internal static SoundInfo CoreDrillInfo(Sound s) => s == Sound.DrillTurn ? new(4, 0.4f, 24) : new(3, 0.65f, 28);

    private static float[]? CoreDrill(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.DrillTurn:
            {
                // ein Stück Drehung: die Krone mahlt tief im Loch, der Griff knarrt in seiner Klemme, ein paar Splitter
                var x = Buf(0.62);
                var bite = Low(High(Noise(0.6, rng), 110), 720 * p);
                for (int i = 0; i < bite.Length; i++) bite[i] *= (float)(0.55 + 0.45 * System.Math.Sin(2 * System.Math.PI * 13 * i / Rate));
                Swell(bite, 0.14, 0.22);
                Mix(x, bite, 0, 1.25);
                Creak(x, rng, 0.06, 0.34, 210 * p, 280 * p, 0.12);
                Grains(x, rng, 14, 0.5, 0.012, 900 * p, 2600 * p, 0.2);
                Tone(x, 0.02, 176 * p, 0.12, 0.12);
                return x;
            }
            case Sound.DrillDrop:
            {
                // die Stange fällt durch: ein kurzer Ruck, dann schlägt die Muffe auf den Ring und klingt nach
                var x = Buf(0.9);
                Mix(x, Env(Low(Noise(0.12, rng), 420), 0.002, 0.03), 0, 1.4);
                Tone(x, 0.05, 92 * p, 0.09, 0.8, 66 * p);
                Bell(x, 540 * p, 0.2, 0.3);
                Mix(x, Env(Band(Noise(0.04, rng), 2600, 1.1), 0.0005, 0.006), 0.05, 0.9);
                Grains(x, rng, 8, 0.6, 0.02, 500 * p, 1800 * p, 0.16);
                return x;
            }
            default:
                return null;
        }
    }
}
