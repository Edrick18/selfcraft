namespace Selfcraft.Core.Audio;

/// <summary>Puddelofen und Konverter (Paket Steel): Rühren im zähen Eisen, das Aufkochen, das Brausen der Birne und fließendes Metall.</summary>
public static partial class Synth
{
    private static float[]? OfSteel(Sound sound, Random rng)
    {
        double p = 0.96 + rng.NextDouble() * 0.08;
        switch (sound)
        {
            case Sound.PuddleStir:
            {
                // der Haken schabt über den Herdboden und stößt am Ende an das Mauerwerk
                var x = Buf(0.7);
                var scrape = Band(Noise(0.5, rng), 900 * p, 1.1);
                Beat(scrape, 17, 0.4);
                Swell(scrape, 0.12, 0.2);
                Mix(x, scrape, 0, 0.7);
                var slurp = Low(Noise(0.45, rng), 260 * p);
                Swell(slurp, 0.1, 0.2);
                Mix(x, slurp, 0.04, 1.2);
                Tone(x, 0.5, 410 * p, 0.09, 0.32, 396 * p);
                Tone(x, 0.5, 1130 * p, 0.05, 0.16, 1100 * p);
                return x;
            }
            case Sound.PuddleBoil:
            {
                // Blasen steigen durch zähes Eisen und platzen
                var x = Buf(0.9);
                var bed = Low(Noise(0.9, rng), 320 * p);
                Swell(bed, 0.2, 0.3);
                Mix(x, bed, 0, 0.8);
                for (int k = 0; k < 9; k++)
                {
                    double at = 0.05 + rng.NextDouble() * 0.7, hz = (110 + rng.NextDouble() * 90) * p;
                    Tone(x, at, hz, 0.05, 0.4, hz * 1.7);
                }
                Grains(x, rng, 14, 0.75, 0.01, 2400, 5200, 0.14);
                return x;
            }
            case Sound.ConverterRoar:
            {
                // Luft drückt durch das Bad: tiefes Brausen, darüber faucht die Flamme und Funken prasseln
                var x = Buf(1.7);
                var deep = Low(Noise(1.7, rng), 170 * p);
                Beat(deep, 11, 0.3);
                Swell(deep, 0.35, 0.5);
                Mix(x, deep, 0, 2.2);
                var flame = Band(Noise(1.7, rng), 640 * p, 0.7);
                Beat(flame, 7, 0.35);
                Swell(flame, 0.35, 0.5);
                Mix(x, flame, 0, 0.8);
                Grains(x, rng, 30, 1.4, 0.008, 3600, 8200, 0.16);
                return x;
            }
            case Sound.SteelPour:
            {
                // schwerer Strahl fällt in die Form, dazu knistern Spritzer
                var x = Buf(1.1);
                var stream = Low(Noise(1.1, rng), 520 * p);
                Beat(stream, 13, 0.3);
                Swell(stream, 0.15, 0.4);
                Mix(x, stream, 0, 1.3);
                var hiss = Band(Noise(1.1, rng), 5200 * p, 0.8);
                Swell(hiss, 0.2, 0.5);
                Mix(x, hiss, 0, 0.22);
                Grains(x, rng, 18, 0.9, 0.01, 3000, 7000, 0.2);
                return x;
            }
        }
        return null;
    }
}
