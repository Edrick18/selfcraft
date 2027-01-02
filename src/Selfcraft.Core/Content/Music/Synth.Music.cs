using Selfcraft.Core.Content;

namespace Selfcraft.Core.Audio;

/// <summary>Paket Music: Ersatz für die Aufnahmen der Instrumente und Glocken, falls die Dateien fehlen. Zu hören ist er im fertigen Spiel nie.</summary>
public static partial class Synth
{
    public static SoundInfo MusicInfo(Sound s) => s switch
    {
        Sound.TowerBell => new(3, (float)MusicRules.BellHearing),
        Sound.HandBell => new(2, 56),
        Sound.LoopRecord => new(1, 14, true),
        _ => new(4, (float)Instruments.Hearing),
    };

    private static float[]? OfMusic(Sound sound, Random rng)
    {
        double p = 0.97 + rng.NextDouble() * 0.06;
        switch (sound)
        {
            case Sound.ToneOcarina or Sound.ToneRecorder:
            {
                var x = Buf(1.4);
                double hz = (sound == Sound.ToneOcarina ? 523 : 784) * p;
                Tone(x, 0, hz, 0.7, 0.8, 0, 0.04);
                Tone(x, 0, hz * 2, 0.5, sound == Sound.ToneOcarina ? 0.04 : 0.2, 0, 0.04);
                Tone(x, 0, hz * 3, 0.4, 0.06, 0, 0.04);
                var breath = Band(Noise(0.9, rng), hz * 2, 0.8);
                Swell(breath, 0.05, 0.7);
                Mix(x, breath, 0, 0.05);
                return x;
            }
            case Sound.ToneLute or Sound.ToneHarp or Sound.TonePiano:
            {
                var x = Buf(2.2);
                double hz = (sound == Sound.ToneLute ? 220 : sound == Sound.ToneHarp ? 262 : 196) * p;
                for (int k = 1; k <= 7; k++) Tone(x, 0, hz * k * (1 + 0.0003 * k * k), 0.9 / k, 0.7 / (k * (sound == Sound.ToneHarp ? k : 1.2)));
                return x;
            }
            case Sound.ToneFrameDrum or Sound.ToneBassDrum:
            {
                var x = Buf(1.2);
                double hz = (sound == Sound.ToneFrameDrum ? 118 : 62) * p;
                Tone(x, 0, hz, 0.35, 1, hz * 0.85);
                Tone(x, 0, hz * 1.59, 0.16, 0.4);
                var skin = Low(Noise(0.1, rng), 1400);
                Swell(skin, 0.001, 0.07);
                Mix(x, skin, 0, 0.5);
                return x;
            }
            case Sound.HandBell or Sound.TowerBell:
            {
                bool big = sound == Sound.TowerBell;
                var x = Buf(big ? 6 : 1.6);
                double hz = (big ? 196 : 1099) * p, last = big ? 1.7 : 0.4;
                foreach (var (part, amp, stay) in ((double, double, double)[])[(0.5, 0.5, 1.5), (1, 0.7, 1), (1.2, 0.4, 0.8), (1.5, 0.25, 0.6), (2, 0.5, 0.5), (2.67, 0.2, 0.3)]) Tone(x, 0, hz * part, last * stay, amp);
                return x;
            }
            case Sound.LoopRecord:
            {
                var x = Buf(6);
                Grains(x, rng, 60, 5.9, 0.004, 900, 4200, 0.5);
                Mix(x, Band(Noise(6, rng), 1600, 0.5), 0, 0.05);
                return x;
            }
            default: return null;
        }
    }
}
