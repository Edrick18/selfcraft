using System;

namespace Selfcraft.Core.Audio;

/// <summary>Echolot: ein leiser, reiner Ton aus dem Gerät und, fast nicht zu hören, was vom Grund zurückkommt.</summary>
public static partial class Synth
{
    internal static SoundInfo SounderInfo => new(1, 0.13f, 9);

    private static float[]? Sounding(Sound sound, Random rng)
    {
        if (sound != Sound.SounderPing) return null;
        var x = Buf(0.9);
        Mix(x, Env(High(Noise(0.01, rng), 3000), 0.0004, 0.002), 0, 0.15); // die Membran springt an
        Tone(x, 0, 1420, 0.07, 0.9, 0, 0.004);
        Tone(x, 0, 2840, 0.025, 0.16, 0, 0.004);
        Tone(x, 0.26, 1405, 0.09, 0.16, 0, 0.02);
        Tone(x, 0.46, 1396, 0.1, 0.06, 0, 0.03);
        return x;
    }
}
