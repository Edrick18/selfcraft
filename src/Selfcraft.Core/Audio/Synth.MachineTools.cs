using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Werkzeugmaschinen: Der Meißel schält einen Span vom drehenden Stück, der Fräser schnarrt durch den Block, die Presse setzt mit Wucht auf, eine Spindel
/// läuft an, ein fertiges Stück fällt in die Ablage. Die beiden Dauerklänge bleiben tief und gleichmäßig, damit man neben der Werkstatt leben kann.
/// </summary>
public static partial class Synth
{
    internal static SoundInfo MachineToolInfo(Sound s) => s switch
    {
        Sound.LoopTurning => new(1, 0.3f, 24, true),
        Sound.LoopMilling => new(1, 0.28f, 26, true),
        Sound.PressHit => new(3, 0.62f, 40),
        Sound.SpindleUp => new(2, 0.34f, 22),
        Sound.ToolDone => new(3, 0.42f, 20),
        _ => new(3, 0.4f, 14),
    };

    private static float[]? OnMachineTools(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.LoopTurning:
            {
                // Riemen und Spindel brummen, darüber zieht der Meißel: ein feines, singendes Schaben, das mit jeder Umdrehung ein wenig schwankt
                var x = Looped(Low(Low(Noise(2.25, rng), 260), 420), 0.25);
                for (int i = 0; i < x.Length; i++) x[i] *= 0.5f;
                MixWrap(x, Hum(2.0, 74, 1, 0.5, 0.2, 0.12), 0, 0.34);
                var cut = Looped(Band(Noise(2.25, rng), 2300, 2.4), 0.25);
                Beat(cut, 5, 0.32);
                Beat(cut, 1, 0.18);
                MixWrap(x, cut, 0, 0.42);
                for (int k = 0; k < 9; k++) MixWrap(x, Env(Band(Noise(0.03, rng), 3600 + rng.NextDouble() * 1600, 3), 0.0008, 0.006), rng.NextDouble() * 1.95, 0.3); // Späne springen ab
                return x;
            }
            case Sound.LoopMilling:
            {
                // jeder Zahn des Fräsers hackt: ein schnelles Schnarren über dem Motor
                var x = Looped(Low(Noise(2.25, rng), 600), 0.25);
                for (int i = 0; i < x.Length; i++) x[i] *= 0.16f;
                MixWrap(x, Hum(2.0, 100, 0.8, 0.9, 0.4, 0.3, 0.12), 0, 0.5);
                var teeth = Looped(Band(Noise(2.25, rng), 1500, 1.5), 0.25);
                Beat(teeth, 32, 0.75);
                Beat(teeth, 2, 0.2);
                MixWrap(x, teeth, 0, 0.62);
                var ring = Looped(Band(Noise(2.25, rng), 3400, 5), 0.25);
                Beat(ring, 16, 0.4);
                MixWrap(x, ring, 0, 0.2);
                return x;
            }
            case Sound.PressHit:
            {
                // der Stößel setzt auf, das Blech gibt mit einem dumpfen Seufzer nach, dann löst sich die Matrize
                var x = Buf(0.8);
                Tone(x, 0, 64 * p, 0.13, 1.1, 44 * p);
                Mix(x, Env(Low(Noise(0.16, rng), 420), 0.002, 0.035), 0, 1.4);
                Mix(x, Env(Band(Noise(0.04, rng), 1900 * p, 1.2), 0.0005, 0.008), 0.004, 0.5);
                Bell(x, 480 * p, 0.05, 0.07);
                var draw = Low(Band(Noise(0.3, rng), 310 * p, 1.8), 900);
                Swell(draw, 0.04, 0.18);
                Mix(x, draw, 0.03, 1.1);
                Mix(x, Env(Band(Noise(0.05, rng), 1200 * p, 2), 0.001, 0.012), 0.42, 0.55);
                Tone(x, 0.42, 210 * p, 0.03, 0.3);
                return x;
            }
            case Sound.SpindleUp:
            {
                // der Riemen fasst, die Spindel läuft in einer Sekunde hoch
                var x = Buf(1.1);
                double phase = 0;
                for (int i = 0; i < x.Length; i++)
                {
                    double t = i / (double)Rate, up = 1 - System.Math.Exp(-t * 3.4);
                    phase += 2 * System.Math.PI * (34 + 72 * up) * p / Rate;
                    x[i] = (float)((System.Math.Sin(phase) * 0.5 + System.Math.Sin(phase * 2) * 0.28 + System.Math.Sin(phase * 5) * 0.07 * up) * System.Math.Min(1, t * 12) * System.Math.Clamp((1.1 - t) * 3, 0, 1));
                }
                var belt = Band(Noise(1.0, rng), 900 * p, 1.4);
                Swell(belt, 0.08, 0.7);
                Mix(x, belt, 0, 0.35);
                Mix(x, Env(Band(Noise(0.04, rng), 1400 * p, 1.8), 0.0005, 0.008), 0.01, 0.8);
                return x;
            }
            case Sound.ToolDone:
            {
                // das Futter springt auf, das Teil klingelt in die Schale und rollt aus
                var x = Buf(0.9);
                Mix(x, Env(Band(Noise(0.03, rng), 1700 * p, 2), 0.0005, 0.007), 0, 0.9);
                Bell(x, 1180 * p, 0.09, 0.1);
                Bell(x, 1420 * p, 0.05, 0.22);
                Bell(x, 1330 * p, 0.03, 0.31);
                Mix(x, Env(Band(Noise(0.18, rng), 2100 * p, 1.4), 0.03, 0.06), 0.34, 0.16);
                return x;
            }
            case Sound.ToolLoad:
            {
                // Metall schiebt sich in die Aufnahme, der Schlüssel zieht an
                var x = Buf(0.5);
                Mix(x, Env(Band(Noise(0.14, rng), 1300 * p, 1.3), 0.03, 0.05), 0, 0.5);
                Tone(x, 0.12, 260 * p, 0.03, 0.5, 210 * p);
                Mix(x, Env(Band(Noise(0.04, rng), 2100 * p, 1.6), 0.0005, 0.008), 0.12, 0.9);
                for (int k = 0; k < 3; k++) Mix(x, Env(Band(Noise(0.02, rng), 2700 * p, 3), 0.0005, 0.004), 0.24 + k * 0.06, 0.55);
                return x;
            }
            default:
                return null;
        }
    }
}
