using System;

namespace Selfcraft.Core.Audio;

/// <summary>Dampfnetz: der schwere Schlag des Dampfhammers und sein Auspuff, der brodelnde Kessel, das Sicherheitsventil, der tickende Heizkörper.</summary>
public static partial class Synth
{
    internal static SoundInfo SteamWorksInfo(Sound s) => s switch
    {
        Sound.SteamStrike => new(3, 1f, 64),
        Sound.SteamExhaust => new(3, 0.42f, 28),
        Sound.LoopBoiler => new(1, 0.3f, 18, true),
        Sound.LoopValve => new(1, 0.62f, 48, true),
        _ => new(1, 0.1f, 7, true),
    };

    private static float[]? SteamWorks(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.SteamStrike:
            {
                // Ein Klotz von einer Tonne: Der Boden bebt lange nach, das Eisen klingt nur kurz und tief, dann rappelt das Gestell
                var x = Buf(1.7);
                Tone(x, 0, 58 * p, 0.3, 1.25, 31 * p);
                Tone(x, 0, 112 * p, 0.09, 0.8, 70 * p);
                Mix(x, Env(Low(Noise(0.5, rng), 260), 0.001, 0.09), 0, 2.2);
                Mix(x, Env(Band(Noise(0.06, rng), 1900 * p, 0.9), 0.0005, 0.009), 0, 0.9);
                Bell(x, 262 * p, 0.2, 0.2);
                var frame = Buf(0.5);
                for (int k = 0; k < 5; k++) Tone(frame, 0.05 + k * 0.055, (410 + rng.NextDouble() * 160) * p, 0.018, 0.2 / (k + 1));
                Mix(x, frame, 0.04, 0.8);
                Mix(x, Env(Low(Noise(1.2, rng), 90), 0.02, 0.35), 0.02, 2.0);
                return x;
            }
            case Sound.SteamExhaust:
            {
                // ein kurzer, voller Stoß, der pfeifend ausläuft
                var x = Buf(0.75);
                Mix(x, Env(Low(High(Noise(0.7, rng), 320), 2600 * p), 0.012, 0.1), 0, 1.2);
                Mix(x, Env(High(Noise(0.7, rng), 3400), 0.02, 0.17), 0.01, 0.28);
                Tone(x, 0, 96 * p, 0.05, 0.4, 70 * p);
                return x;
            }
            case Sound.LoopBoiler:
            {
                // es brodelt dumpf hinter Blech, an den Hähnen zischt es fein
                var x = Looped(Low(Noise(3.25, rng), 170), 0.25);
                var hiss = High(Noise(3.25, rng), 4200);
                for (int i = 0; i < hiss.Length; i++) hiss[i] *= (float)(0.05 + 0.02 * System.Math.Sin(2 * System.Math.PI * i / Rate / 1.5));
                MixWrap(x, Looped(hiss, 0.25), 0, 1);
                var boil = Buf(3.0);
                Bubbles(boil, rng, 46, 0, 2.9, 90, 330, 0.16);
                MixWrap(x, boil, 0, 1);
                return x;
            }
            case Sound.LoopValve:
            {
                // unter vollem Druck: ein rauer, heller Strahl, der flattert
                var jet = Band(Noise(2.25, rng), 1700, 0.6);
                var bright = High(Noise(2.25, rng), 3600);
                for (int i = 0; i < jet.Length; i++)
                {
                    double t = (double)i / Rate, flutter = 0.86 + 0.09 * System.Math.Sin(2 * System.Math.PI * 14 * t) + 0.05 * System.Math.Sin(2 * System.Math.PI * 23 * t);
                    jet[i] = (float)((jet[i] * 1.3 + bright[i] * 0.45) * flutter);
                }
                return Looped(jet, 0.25);
            }
            case Sound.LoopRadiator:
            {
                // Guss dehnt sich: ab und zu ein leises Ticken, dazu ein Hauch am Entlüftungsventil
                var bed = High(Noise(5.25, rng), 3800);
                for (int i = 0; i < bed.Length; i++) bed[i] *= 0.05f;
                var x = Looped(bed, 0.25);
                foreach (double at in (double[])[0.35, 1.2, 1.42, 2.75, 3.9, 4.3])
                {
                    var tick = Buf(0.2);
                    double hz = 1500 + rng.NextDouble() * 900, loud = 0.45 + rng.NextDouble() * 0.5;
                    Tone(tick, 0, hz, 0.012, loud);
                    Tone(tick, 0, hz * 2.7, 0.006, loud * 0.5);
                    MixWrap(x, tick, at, 1);
                }
                return x;
            }
            default:
                return null;
        }
    }
}
