namespace Selfcraft.Core.Audio;

/// <summary>Paket Preserves: Bügel schnappt zu, Unterdruck löst sich, Dosenblech reißt, der Falz wird gerollt.</summary>
public static partial class Synth
{
    public static SoundInfo PreservesInfo(Sound s) => s switch
    {
        Sound.JarPop => new(4, 16),
        _ => new(4, 20),
    };

    private static float[]? OfPreserves(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.JarClip:
            {
                // Draht federt über den Knauf, Glas klingt kurz an
                var x = Buf(0.5);
                Mix(x, Band(Noise(0.03, rng), 2600 * p, 1.2), 0, 0.6);
                Tone(x, 0.005, 1850 * p, 0.05, 0.3, 1700 * p);
                Mix(x, Band(Noise(0.025, rng), 3400 * p, 1.4), 0.09, 0.9);
                Tone(x, 0.092, 3150 * p, 0.09, 0.22);
                Tone(x, 0.092, 4720 * p, 0.06, 0.12);
                Tone(x, 0.095, 820 * p, 0.03, 0.3, 700 * p);
                return x;
            }
            case Sound.JarPop:
            {
                // dumpfer Plopp mit einem kleinen Zischen davor
                var x = Buf(0.4);
                var hiss = Band(Noise(0.07, rng), 4200 * p, 0.8);
                Swell(hiss, 0.03, 0.04);
                Mix(x, hiss, 0, 0.18);
                Tone(x, 0.06, 420 * p, 0.045, 0.9, 190 * p);
                Tone(x, 0.06, 980 * p, 0.02, 0.3, 560 * p);
                Mix(x, Low(Noise(0.03, rng), 1400), 0.06, 0.4);
                return x;
            }
            case Sound.CanTear:
            {
                // Blech knarzt ruckweise auf
                var x = Buf(0.55);
                for (int i = 0; i < 9; i++)
                {
                    double at = 0.02 + i * 0.045 + rng.NextDouble() * 0.012, hz = (1500 + i * 90 + rng.NextDouble() * 300) * p;
                    Mix(x, Band(Noise(0.03, rng), hz * 1.5, 1.6), at, 0.7);
                    Tone(x, at, hz, 0.022, 0.24, hz * 0.9);
                }
                var scrape = Band(Noise(0.45, rng), 3600 * p, 0.9);
                Beat(scrape, 21, 0.5);
                Swell(scrape, 0.05, 0.3);
                Mix(x, scrape, 0.02, 0.3);
                return x;
            }
            case Sound.CanSeam:
            {
                // Schlag auf dünnes Blech, die leere Dose scheppert nach
                var x = Buf(0.5);
                Mix(x, Band(Noise(0.02, rng), 2400 * p, 0.8), 0, 1);
                foreach (var (hz, decay, loud) in ((double, double, double)[])[(612, 0.11, 0.5), (1130, 0.08, 0.36), (1740, 0.06, 0.26), (2690, 0.04, 0.16)])
                    Tone(x, 0.002, hz * p, decay, loud, hz * p * 0.985);
                Tone(x, 0, 190 * p, 0.05, 0.5, 120 * p);
                return x;
            }
        }
        return null;
    }
}
