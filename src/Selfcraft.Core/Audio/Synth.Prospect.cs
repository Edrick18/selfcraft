using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Geologenhammer: eine Probe abschlagen, abprallen und die vier Antworten beim Abklopfen. Die unterscheiden sich in Höhe und Nachhall zugleich,
/// damit man sie auch ohne musikalisches Ohr auseinanderhält.
/// </summary>
public static partial class Synth
{
    internal static SoundInfo RockInfo(Sound s) => s switch
    {
        Sound.RockChip => new(3, 0.55f, 24),
        Sound.RockBounce => new(3, 0.3f, 14),
        _ => new(3, 0.5f, 16),
    };

    private static float[]? OnRock(Sound sound, Random rng)
    {
        double p = 0.98 + rng.NextDouble() * 0.04; // nur wenig Streuung, sonst verwechselt man die Stufen
        switch (sound)
        {
            case Sound.RockChip:
            {
                // Stahl auf Stein, es knackt, und die Splitter rieseln zu Boden
                var x = Buf(0.75);
                Mix(x, Env(Band(Noise(0.05, rng), 2600 * p, 1.1), 0.0005, 0.007), 0, 2.2);
                Tone(x, 0, 1650 * p, 0.03, 0.35);
                Tone(x, 0, 150 * p, 0.035, 0.7, 95);
                Mix(x, Env(Low(Noise(0.12, rng), 900), 0.001, 0.022), 0.012, 1.4);
                Grains(x, rng, 22, 0.55, 0.012, 1500, 5200, 0.3, 2.5);
                return x;
            }
            case Sound.RockBounce:
            {
                // kurz und hart, nichts löst sich
                var x = Buf(0.22);
                Mix(x, Env(Band(Noise(0.03, rng), 3400 * p, 2), 0.0005, 0.004), 0, 1.8);
                Tone(x, 0, 2350 * p, 0.016, 0.4);
                Tone(x, 0.075, 2500 * p, 0.012, 0.16);
                return x;
            }
            case Sound.TapDull:
            {
                // satter Fels: ein dumpfer Schlag, kein Nachhall
                var x = Buf(0.22);
                Tone(x, 0, 118 * p, 0.026, 1.0, 84);
                Mix(x, Env(Low(Noise(0.1, rng), 420), 0.001, 0.012), 0, 1.4);
                return x;
            }
            case Sound.TapFaint: return Answer(rng, 0.7, 430 * p, 0.105, 0.55);
            case Sound.TapRing: return Answer(rng, 1.2, 880 * p, 0.2, 0.75);
            case Sound.TapSing: return Answer(rng, 2.4, 1680 * p, 0.46, 1.0);
            default: return null;
        }
    }

    /// <summary>Der Schlag, und darauf antwortet das Erz im Fels: ein Ton mit zwei Obertönen; zwei fast gleiche Töne lassen ihn schweben.</summary>
    private static float[] Answer(Random rng, double seconds, double hz, double decay, double amp)
    {
        var x = Buf(seconds);
        Tone(x, 0, 130, 0.03, 0.6, 90);
        Mix(x, Env(Low(Noise(0.08, rng), 700), 0.001, 0.014), 0, 1.0);
        Tone(x, 0.004, hz, decay, amp, 0, 0.004);
        Tone(x, 0.004, hz * 1.006, decay, amp * 0.5, 0, 0.004);
        Tone(x, 0.004, hz * 2.32, decay * 0.45, amp * 0.35, 0, 0.003);
        Tone(x, 0.004, hz * 3.9, decay * 0.2, amp * 0.18, 0, 0.002);
        return x;
    }
}
