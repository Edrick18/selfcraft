namespace Selfcraft.Core.Audio;

/// <summary>Paket Leisure: Abschuss, Knall, Knistern und Sprühen des Feuerwerks, drei Windspiele, das Rollen der Schneekugel und das Plätschern des Springbrunnens.</summary>
public static partial class Synth
{
    public static SoundInfo LeisureInfo(Sound s) => s switch
    {
        Sound.RocketLaunch => new(3, 64),
        Sound.FireworkBang => new(4, 400),
        Sound.FireworkCrackle => new(3, 260),
        Sound.LoopSparks => new(1, 40, true),
        Sound.LoopFountain => new(1, 22, true),
        Sound.BallRoll => new(3, 18),
        _ => new(4, 22),
    };

    private static float[]? OfLeisure(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.RocketLaunch:
            {
                // Zischen, das sich entfernt: erst breit und tief, dann dünn und hoch
                var x = Buf(1.5);
                var low = Band(Noise(0.7, rng), 900 * p, 0.6);
                Swell(low, 0.02, 0.5);
                Mix(x, low, 0, 1.1);
                var high = Band(Noise(1.4, rng), 3800 * p, 0.8);
                Beat(high, 31, 0.25);
                Swell(high, 0.08, 1.1);
                Mix(x, high, 0.03, 0.7);
                Tone(x, 0.05, 1500 * p, 0.9, 0.05, 2900 * p, 0.2);
                return x;
            }
            case Sound.FireworkBang:
            {
                // harter Anfang, runder Bauch, und der Nachhall rollt noch lange
                var x = Buf(2.6);
                Tone(x, 0, 92 * p, 0.28, 1.3, 38 * p);
                Tone(x, 0, 180 * p, 0.09, 0.8, 70 * p);
                var crack = Low(Noise(0.2, rng), 3200);
                Swell(crack, 0.001, 0.18);
                Mix(x, crack, 0, 1.2);
                var roll = Low(Noise(2.4, rng), 210 * p);
                Beat(roll, 5.5, 0.35);
                Swell(roll, 0.06, 2.1);
                Mix(x, roll, 0.05, 1.7);
                var echo = Low(Noise(0.5, rng), 480 * p);
                Swell(echo, 0.02, 0.4);
                Mix(x, echo, 0.38 + rng.NextDouble() * 0.15, 0.5);
                return x;
            }
            case Sound.FireworkCrackle:
            {
                // viele kleine Knaller, die auslaufen
                var x = Buf(1.9);
                Grains(x, rng, 90, 1.5, 0.006, 1800, 6400, 0.55);
                Grains(x, rng, 26, 0.9, 0.018, 500, 1400, 0.5);
                var hiss = Band(Noise(1.8, rng), 5200, 0.7);
                Swell(hiss, 0.2, 1.3);
                Mix(x, hiss, 0, 0.16);
                return x;
            }
            case Sound.LoopSparks:
            {
                // gleichmäßiges Fauchen mit spratzenden Funken
                var x = Buf(3.2);
                var jet = Band(Noise(3.2, rng), 2600, 0.5);
                Beat(jet, 9, 0.2);
                Mix(x, jet, 0, 0.9);
                Mix(x, Low(Noise(3.2, rng), 420), 0, 0.6);
                Grains(x, rng, 120, 3.1, 0.006, 3200, 8600, 0.4);
                return Looped(x, 0.4);
            }
            case Sound.LoopFountain:
            {
                // viele Tropfen auf Wasser: kleine Glucker über feinem Rauschen
                var x = Buf(5);
                Mix(x, Band(Noise(5, rng), 2300, 0.5), 0, 0.3);
                Mix(x, Low(Noise(5, rng), 620), 0, 0.3);
                for (int i = 0; i < 150; i++)
                {
                    double hz = 480 + rng.NextDouble() * 1500;
                    Tone(x, rng.NextDouble() * 4.9, hz, 0.02 + rng.NextDouble() * 0.04, 0.05 + rng.NextDouble() * 0.11, hz * 1.35);
                }
                return Looped(x, 0.5);
            }
            case Sound.ChimeBamboo:
            {
                // hohles Holz, kurz und trocken
                var x = Buf(1.3);
                foreach (var (at, hz) in Strikes(rng, 4, 0.8, [430, 512, 574, 645, 768]))
                {
                    Tone(x, at, hz * p, 0.085, 0.55, hz * p * 0.985);
                    Tone(x, at, hz * p * 2.7, 0.03, 0.18);
                    Mix(x, Band(Noise(0.02, rng), 1800, 1), at, 0.25);
                }
                return x;
            }
            case Sound.ChimeMetal:
            {
                // gestimmte Rohre: Obertöne eines schwingenden Stabs, langer Ausklang
                var x = Buf(3.4);
                foreach (var (at, hz) in Strikes(rng, 4, 1.1, [784, 880, 1047, 1175, 1319]))
                {
                    Tone(x, at, hz * p, 1.1, 0.32);
                    Tone(x, at, hz * p * 2.76, 0.5, 0.13);
                    Tone(x, at, hz * p * 5.4, 0.18, 0.06);
                }
                return x;
            }
            case Sound.ChimeShell:
            {
                // dünne Schalen klirren aneinander
                var x = Buf(1.1);
                foreach (var (at, hz) in Strikes(rng, 8, 0.8, [2300, 2750, 3150, 3700, 4200]))
                {
                    Tone(x, at, hz * p, 0.035, 0.28);
                    Tone(x, at, hz * p * 1.62, 0.02, 0.15);
                }
                return x;
            }
            case Sound.BallRoll:
            {
                // Schnee knirscht und presst sich unter Gewicht
                var x = Buf(0.75);
                var body = Low(Noise(0.7, rng), 460 * p);
                Swell(body, 0.15, 0.35);
                Mix(x, body, 0, 1.1);
                Grains(x, rng, 70, 0.6, 0.014, 900, 3200, 0.3);
                return x;
            }
        }
        return null;
    }

    /// <summary>Anschläge eines Windspiels: unregelmäßig, nie zweimal derselbe Stab hintereinander.</summary>
    private static IEnumerable<(double At, double Hz)> Strikes(Random rng, int count, double span, double[] notes)
    {
        int last = -1;
        for (int i = 0; i < count; i++)
        {
            int n = rng.Next(notes.Length);
            if (n == last) n = (n + 1 + rng.Next(notes.Length - 1)) % notes.Length;
            last = n;
            yield return (span * (i + rng.NextDouble() * 0.7) / count, notes[n]);
        }
    }
}
