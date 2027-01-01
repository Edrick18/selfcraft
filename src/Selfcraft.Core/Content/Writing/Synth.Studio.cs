namespace Selfcraft.Core.Audio;

/// <summary>Kamera, Dunkelkammer und Presse (Paket Writing): Verschluss, ausgeworfenes Bild, Papier, Wasser in der Schale, Spindel, Farbwalze.</summary>
public static partial class Synth
{
    internal static SoundInfo StudioInfo(Sound s) => s switch
    {
        Sound.ShutterClick => new(3, 18),
        Sound.PressTurn => new(4, 24),
        _ => new(3, 14),
    };

    private static float[]? OfStudio(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.ShutterClick:
            {
                // die Lamelle springt auf und fällt zu, dazwischen surrt das Federwerk
                var x = Buf(0.34);
                Mix(x, Env(Band(Noise(0.02, rng), 3200 * p, 1.6), 0.0005, 0.004), 0, 1.5);
                Tone(x, 0, 1250 * p, 0.01, 0.4, 900 * p, 0.0006);
                Grains(x, rng, 12, 0.1, 0.01, 2600 * p, 5200 * p, 0.25, 0.03);
                Mix(x, Env(Band(Noise(0.03, rng), 2200 * p, 1.4), 0.0005, 0.006), 0.15, 1.3);
                Tone(x, 0.15, 820 * p, 0.014, 0.45, 560 * p, 0.0006);
                return x;
            }
            case Sound.PhotoEject:
            {
                // ein kleiner Motor schiebt das Bild heraus
                var x = Buf(0.9);
                var whir = Band(Noise(0.7, rng), 740 * p, 3.5);
                Beat(whir, 46, 0.5);
                Swell(whir, 0.06, 0.12);
                Mix(x, whir, 0, 1.5);
                Tone(x, 0.02, 190 * p, 0.3, 0.22, 215 * p);
                Mix(x, Shape(High(Noise(0.4, rng), 2600), 0.1, 0.2), 0.25, 0.3);
                Mix(x, Env(Band(Noise(0.02, rng), 1700 * p, 1.5), 0.0006, 0.005), 0.72, 1);
                return x;
            }
            case Sound.PaperPin:
            {
                var x = Buf(0.5);
                Mix(x, Shape(High(Noise(0.24, rng), 1900 * p), 0.04, 0.12), 0, 0.7);
                Grains(x, rng, 20, 0.26, 0.014, 2200 * p, 6400 * p, 0.35);
                Mix(x, Env(Band(Noise(0.03, rng), 980 * p, 1.5), 0.0006, 0.008), 0.3, 1);
                return x;
            }
            case Sound.TrayRinse:
            {
                // Entwickler schwappt in der flachen Schale
                var x = Buf(0.9);
                for (int k = 0; k < 2; k++)
                {
                    var wave = Band(Noise(0.4, rng), (620 + k * 160) * p, 0.9);
                    Swell(wave, 0.12, 0.2);
                    Mix(x, wave, k * 0.38, 0.8);
                }
                for (int k = 0; k < 9; k++)
                {
                    double at = 0.05 + rng.NextDouble() * 0.7, hz = (620 + rng.NextDouble() * 900) * p;
                    Tone(x, at, hz, 0.02, 0.18, hz * 1.5);
                }
                return x;
            }
            case Sound.PressTurn:
            {
                // die Spindel knarrt im Holz, dann sitzt der Tiegel auf
                var x = Buf(0.95);
                var creak = Band(Noise(0.6, rng), 430 * p, 5);
                Beat(creak, 23, 0.7);
                Swell(creak, 0.1, 0.25);
                Mix(x, creak, 0, 2.4);
                var wood = Band(Noise(0.5, rng), 1050 * p, 6);
                Beat(wood, 31, 0.8);
                Swell(wood, 0.15, 0.2);
                Mix(x, wood, 0.06, 1);
                Tone(x, 0.62, 118 * p, 0.07, 0.7, 92 * p);
                Mix(x, Env(Low(Noise(0.1, rng), 700 * p), 0.001, 0.02), 0.62, 1.1);
                return x;
            }
            case Sound.InkRoll:
            {
                // zähe Farbe schmatzt leise unter der Walze
                var x = Buf(0.6);
                var tack = Band(Noise(0.5, rng), 1500 * p, 1.2);
                Beat(tack, 34, 0.6);
                Swell(tack, 0.1, 0.18);
                Mix(x, tack, 0, 0.9);
                Grains(x, rng, 26, 0.45, 0.01, 1200 * p, 3600 * p, 0.3);
                return x;
            }
            default: return null;
        }
    }
}
