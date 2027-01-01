namespace Selfcraft.Core.Audio;

/// <summary>
/// Haustiere (Content/Animals/Pets). Der Hund klingt aus Aufnahmen (sounds/DogBark, DogGrowl, DogWhine); was hier für ihn steht, kommt nur ohne die Dateien. Von einer Katze
/// gibt es keine freie Aufnahme im Projekt: Miauen, Schnurren und Fauchen sind gerechnet, ebenso die Hundepfeife.
/// </summary>
public static partial class Synth
{
    public static SoundInfo PetInfo(Sound s) => s switch
    {
        Sound.DogBark => new(4, 56), // sein Melden soll man auch am anderen Ende des Hofs hören
        Sound.DogGrowl => new(3, 28),
        Sound.DogWhine => new(3, 18),
        Sound.CatMeow => new(4, 20),
        Sound.CatPurr => new(2, 7),
        Sound.CatHiss => new(3, 18),
        _ => new(2, 72),
    };

    private static float[]? OfPets(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.DogBark:
            {
                var x = Buf(0.9);
                for (int k = 0; k < 2; k++)
                {
                    var bark = Voice(rng, 0.17, u => (430 - 190 * u) * p, 0.2, 0.45, (700 * p, 2.5, 1), (1500 * p, 3, 0.7));
                    Mix(x, Shape(bark, 0.008, 0.09), 0.02 + k * (0.36 + rng.NextDouble() * 0.06), 1 - 0.15 * k);
                }
                return x;
            }
            case Sound.DogGrowl:
                return Shape(Voice(rng, 1.3, _ => 78 * p, 0.35, 0.4, (380 * p, 2, 1), (900 * p, 3, 0.4)), 0.12, 0.4);
            case Sound.DogWhine:
                return Shape(Voice(rng, 0.7, u => (820 - 260 * u) * p, 0.02, 0.12, (1100 * p, 3, 1), (2300 * p, 4, 0.4)), 0.08, 0.25);
            case Sound.CatMeow:
                return Meow(rng, p);
            case Sound.CatPurr:
                return Purr(rng, p);
            case Sound.CatHiss:
            {
                // Luft zwischen den Zähnen: kommt schnell, hält, verebbt
                var air = Buf(0.9);
                for (int i = 0; i < air.Length; i++) air[i] = (float)(rng.NextDouble() * 2 - 1);
                var body = Band(air, 3400 * p, 0.9);
                Mix(body, Band(air, 6200 * p, 1.4), 0, 0.5);
                return Shape(body, 0.05, 0.5);
            }
            case Sound.PetWhistle:
            {
                // zwei kurze Pfiffe und ein langer, der hochzieht
                var x = Buf(1.15);
                Whistle(x, 0.0, 0.14, _ => 2350 * p, 0.7, 0.08, 0.08, 0.25);
                Whistle(x, 0.2, 0.14, _ => 2350 * p, 0.75, 0.08, 0.08, 0.25);
                Whistle(x, 0.42, 0.6, u => (2150 + 750 * System.Math.Min(1, u * 1.7)) * p, 1, 0.08, 0.06, 0.35);
                var air = Buf(1.05);
                for (int i = 0; i < air.Length; i++) air[i] = (float)(rng.NextDouble() * 2 - 1);
                Mix(x, Shape(High(air, 2500), 0.03, 0.4), 0, 0.05);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>
    /// Ein Miauen aus Obertönen, deren Stärke dem Mund folgt: fast geschlossen (i), weit offen (a), wieder zu (u). Jeder Ton zittert ein wenig, sonst klänge es nach Orgel.
    /// </summary>
    private static float[] Meow(Random rng, double p)
    {
        double seconds = 0.55 + rng.NextDouble() * 0.3, top = (610 + rng.NextDouble() * 90) * p, peak = 0.3 + rng.NextDouble() * 0.12;
        var x = Buf(seconds);
        var breath = Buf(seconds);
        for (int i = 0; i < breath.Length; i++) breath[i] = (float)(rng.NextDouble() * 2 - 1);
        breath = Band(breath, 2600 * p, 1.2);
        double phase = 0, drift = 0;
        var wobble = new double[18];
        for (int i = 0; i < x.Length; i++)
        {
            double u = (double)i / x.Length;
            drift += (rng.NextDouble() - 0.5) * 0.004 - drift * 0.0008;
            double rise = u < peak ? 0.78 + 0.22 * System.Math.Sin(System.Math.PI / 2 * u / peak) : 1 - 0.3 * System.Math.Pow((u - peak) / (1 - peak), 1.4);
            double hz = top * rise * (1 + drift * 0.25 + 0.006 * System.Math.Sin(2 * System.Math.PI * 6.5 * u * seconds));
            phase += hz / Rate;
            double open = System.Math.Sin(System.Math.PI * System.Math.Pow(u, 0.75)); // wie weit der Mund offen steht
            double f1 = (420 + 720 * open) * p, f2 = (2500 - 900 * open - 700 * System.Math.Max(0, u - 0.5) * 2) * p, f3 = 3500 * p;
            double sum = 0;
            for (int h = 1; h <= wobble.Length && hz * h < 9000; h++)
            {
                if (i % 64 == 0) wobble[h - 1] += (rng.NextDouble() - 0.5) * 0.12 - wobble[h - 1] * 0.08;
                double f = hz * h;
                double Near(double at, double wide) => 1 / (1 + (f - at) * (f - at) / (wide * wide));
                double gain = Near(f1, 260) + 0.55 * Near(f2, 320) + 0.3 * Near(f3, 420) + 0.03;
                sum += gain / System.Math.Pow(h, 0.55) * (1 + wobble[h - 1]) * System.Math.Sin(2 * System.Math.PI * phase * h);
            }
            x[i] = (float)(sum * (0.35 + 0.65 * open) + breath[i] * 0.1 * (0.4 + 0.6 * open));
        }
        return Shape(x, 0.05, 0.16);
    }

    /// <summary>Schnurren: 25 weiche Stöße je Sekunde, ein Atemzug aus, einer ein; beim Einatmen etwas höher und leiser.</summary>
    private static float[] Purr(Random rng, double p)
    {
        const double seconds = 2.8;
        var x = Buf(seconds);
        double t = 0;
        while (t < seconds - 0.08)
        {
            bool inhale = t > 1.5;
            double env = inhale ? System.Math.Sin(System.Math.PI * (t - 1.5) / 1.3) : System.Math.Sin(System.Math.PI * System.Math.Min(1, t / 1.5));
            var puff = Buf(0.05);
            for (int i = 0; i < puff.Length; i++) puff[i] = (float)((rng.NextDouble() * 2 - 1) * System.Math.Exp(-i / (0.011 * Rate)));
            var body = Band(puff, (inhale ? 240 : 170) * p, 1.1);
            Mix(body, Band(puff, (inhale ? 620 : 480) * p, 1.6), 0, 0.45);
            Mix(x, Shape(Low(body, 1500), 0.004, 0.02), t, System.Math.Max(0, env) * (inhale ? 0.65 : 1) * (0.85 + 0.3 * rng.NextDouble()));
            t += (inhale ? 0.037 : 0.041) * (0.96 + 0.08 * rng.NextDouble());
        }
        return x;
    }
}
