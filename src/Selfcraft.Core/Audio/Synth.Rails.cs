using System;

namespace Selfcraft.Core.Audio;

/// <summary>Gleise: Der Hebel der Weiche fällt herum, die Stange zieht an, die Zungen schlagen an die Schienen.</summary>
public static partial class Synth
{
    internal static readonly SoundInfo RailInfo = new(4, 0.6f, 32);

    private static float[]? Rail(Sound sound, Random rng)
    {
        if (sound != Sound.RailSwitch) return null;
        double p = 0.94 + rng.NextDouble() * 0.12;
        var x = Buf(0.8);
        // der Hebel quietscht im Lager
        Creak(x, rng, 0, 0.16, 520 * p, 760 * p, 0.14);
        Mix(x, Env(Band(Noise(0.05, rng), 1500 * p, 1.4), 0.001, 0.012), 0.02, 0.5);
        // die Zungen rutschen über die Gleitplatten
        var slide = Band(Noise(0.2, rng), 1900 * p, 0.9);
        Swell(slide, 0.05, 0.08);
        Mix(x, slide, 0.12, 0.35);
        // Eisen auf Eisen: erst die eine Zunge, gleich darauf das Gewicht am Hebel
        double hit = 0.27 + rng.NextDouble() * 0.03;
        Mix(x, Env(Band(Noise(0.05, rng), 2600 * p, 1.2), 0.0005, 0.008), hit, 1.1);
        foreach (var (hz, decay, amp) in new[] { (640.0, 0.11, 0.34), (1370.0, 0.07, 0.2), (2210.0, 0.04, 0.12) }) Tone(x, hit, hz * p, decay, amp);
        Tone(x, hit, 150 * p, 0.05, 0.6, 96 * p);
        Mix(x, Env(Low(Noise(0.1, rng), 700), 0.001, 0.02), hit + 0.07, 0.9);
        Tone(x, hit + 0.07, 420 * p, 0.06, 0.22);
        return x;
    }
}
