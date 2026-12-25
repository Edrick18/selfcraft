using System;

namespace Selfcraft.Core.Audio;

/// <summary>Stimmen der Landschaft: sieben Vögel, die Eule, Grillen in der Nacht und Heuschrecken am warmen Tag.</summary>
public static partial class Synth
{
    internal static SoundInfo WildlifeInfo(Sound s) => s switch
    {
        Sound.BirdCuckoo => new(3, 0.5f, 110), // ruft von weit her
        Sound.BirdDove => new(3, 0.16f, 60),
        Sound.BirdThrush => new(5, 0.15f, 52),
        Sound.BirdCrow => new(4, 0.32f, 80),
        Sound.Owl => new(4, 0.42f, 100),
        Sound.Grasshopper => new(4, 0.14f, 16),
        Sound.LoopCrickets => new(1, 0.1f, 22, true),
        _ => new(5, 0.17f, 52), // Buchfink, Meise, Lerche: in der nächsten Krone leiser als ein Wolf im selben Abstand
    };

    private static float[]? Wildlife(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        switch (sound)
        {
            case Sound.BirdFinch:
            {
                // Buchfink: Der Schlag fällt in zwei Stufen ab, wird dabei schneller und endet mit einem Schnörkel
                var x = Buf(1.9);
                double at = 0;
                int high = 4 + rng.Next(3), low = 4 + rng.Next(3);
                for (int i = 0; i < high; i++)
                {
                    double f = (4700 - 800.0 * i / high) * p;
                    Whistle(x, at, 0.075, u => f * (1.14 - 0.3 * u), 0.5 + 0.3 * i / high);
                    at += 0.125 - 0.004 * i;
                }
                for (int i = 0; i < low; i++)
                {
                    double f = (3500 - 700.0 * i / low) * p;
                    Whistle(x, at, 0.066, u => f * (1.18 - 0.36 * u), 0.85);
                    at += 0.092;
                }
                Whistle(x, at, 0.075, u => (2500 + 2300 * u) * p, 0.8);
                Whistle(x, at + 0.085, 0.16, u => (4800 - 2500 * System.Math.Sqrt(u)) * p, 1.0);
                return Afar(x, rng, 0.35, 0.16);
            }
            case Sound.BirdTit:
            {
                // Kohlmeise: zwei Töne im Wechsel, wie eine kleine Säge, mal zwei-, mal dreisilbig
                var x = Buf(1.95);
                int pairs = 3 + rng.Next(3);
                bool three = rng.NextDouble() < 0.4;
                double top = (4300 + rng.NextDouble() * 500) * p, bottom = top * (0.72 + rng.NextDouble() * 0.08), at = 0;
                for (int i = 0; i < pairs; i++)
                {
                    Whistle(x, at, 0.085, u => top * (1.02 - 0.05 * u), 0.8, 0.12);
                    at += 0.105;
                    if (three)
                    {
                        Whistle(x, at, 0.06, u => top * (0.98 - 0.04 * u), 0.65, 0.12);
                        at += 0.085;
                    }
                    Whistle(x, at, 0.12, u => bottom * (1.03 - 0.05 * u), 1.0, 0.18);
                    at += 0.165;
                }
                return Afar(x, rng, 0.3, 0.14);
            }
            case Sound.BirdThrush:
            {
                // Amsel: wenige volle Flötentöne, die gleiten, dann ein leises hohes Zwitschern hinterher
                var x = Buf(2.7);
                double at = 0;
                double[] steps = [1, 1.12, 1.26, 1.34, 1.5, 1.68];
                int notes = 3 + rng.Next(3);
                for (int i = 0; i < notes; i++)
                {
                    double from = 1720 * p * steps[rng.Next(steps.Length)], to = 1720 * p * steps[rng.Next(steps.Length)];
                    double length = 0.13 + rng.NextDouble() * 0.22, shake = rng.NextDouble() < 0.3 ? 0.03 : 0.004;
                    Whistle(x, at, length, u => (from + (to - from) * u * u) * (1 + shake * System.Math.Sin(u * length * 2 * System.Math.PI * 24)), 0.75 + rng.NextDouble() * 0.25, 0.1);
                    at += length + 0.03 + rng.NextDouble() * 0.06;
                }
                int chirps = 4 + rng.Next(4);
                at += 0.03;
                for (int i = 0; i < chirps; i++)
                {
                    double f = (3900 + rng.NextDouble() * 2300) * p, slope = (rng.NextDouble() - 0.5) * 0.5;
                    Whistle(x, at, 0.045, u => f * (1 + slope * (u - 0.5)), 0.2 + rng.NextDouble() * 0.12);
                    at += 0.06 + rng.NextDouble() * 0.03;
                }
                return Afar(x, rng, 0.45, 0.2);
            }
            case Sound.BirdDove:
            {
                // Ringeltaube: fünf dumpfe Silben, die zweite und dritte lang und rollend
                var x = Buf(3.0);
                double at = 0;
                foreach (var (length, pause, hz, loud, roll) in ((double, double, double, double, double)[])
                    [(0.2, 0.09, 455, 0.6, 0.2), (0.5, 0.07, 505, 1, 0.45), (0.46, 0.16, 470, 0.9, 0.35), (0.22, 0.08, 480, 0.7, 0.15), (0.3, 0, 450, 0.65, 0.15)])
                {
                    double f = hz * p * (0.985 + rng.NextDouble() * 0.03);
                    var coo = Buf(length);
                    Whistle(coo, 0, length, u => f * (0.94 + 0.09 * System.Math.Sin(System.Math.PI * u)), 1, 0.2, 0.25, 0.4);
                    Mix(coo, Shape(Band(Noise(length, rng), f * 1.05, 5), length * 0.3, length * 0.4), 0, 0.5);
                    Mix(x, Waver(coo, 27, roll), at, loud);
                    at += length + pause;
                }
                return Afar(Low(x, 1500), rng, 0.4, 0.16);
            }
            case Sound.BirdCuckoo:
            {
                // Kuckuck: eine fallende Terz, einige Male hintereinander
                int calls = 3 + rng.Next(3);
                double beat = 1.12 + rng.NextDouble() * 0.16;
                var x = Buf(calls * beat);
                for (int i = 0; i < calls; i++)
                {
                    double top = 665 * p * (0.995 + rng.NextDouble() * 0.01), loud = 0.8 + rng.NextDouble() * 0.2;
                    Whistle(x, i * beat, 0.17, u => top * (1.01 - 0.03 * u), 0.9 * loud, 0.1, 0.2, 0.4);
                    Whistle(x, i * beat + 0.33, 0.27, u => top * 0.815 * (1.01 - 0.02 * u), loud, 0.1, 0.18, 0.45);
                }
                return Afar(x, rng, 0.6, 0.22);
            }
            case Sound.BirdLark:
            {
                // Feldlerche: ein langes, dichtes Trillern; jede Silbe wird ein paarmal wiederholt
                var x = Buf(4.6);
                double at = 0;
                while (at < 4.35)
                {
                    int again = 3 + rng.Next(6);
                    double from = (2700 + rng.NextDouble() * 2600) * p, to = from * (0.72 + rng.NextDouble() * 0.6), length = 0.028 + rng.NextDouble() * 0.045;
                    double loud = 0.45 + rng.NextDouble() * 0.5, gap = 0.012 + rng.NextDouble() * 0.02;
                    for (int i = 0; i < again && at < 4.45; i++)
                    {
                        Whistle(x, at, length, u => from + (to - from) * u, loud);
                        at += length + gap;
                    }
                    at += rng.NextDouble() * 0.03;
                }
                return Afar(Shape(x, 0.3, 0.5), rng, 0.3, 0.1);
            }
            case Sound.BirdCrow:
            {
                int calls = 2 + rng.Next(3);
                var x = Buf(calls * 0.55 + 0.1);
                for (int i = 0; i < calls; i++)
                {
                    double length = 0.27 + rng.NextDouble() * 0.1, f = (430 + rng.NextDouble() * 50) * p;
                    var caw = Voice(rng, length, u => f * (1.05 + 0.12 * System.Math.Sin(System.Math.PI * System.Math.Min(1, u * 1.6)) - 0.25 * u), 0.13, 0.3,
                        (1180 * p, 2.2, 1), (1720 * p, 3, 0.8), (2850 * p, 4, 0.3));
                    Mix(x, Waver(Shape(caw, 0.03, 0.11), 68, 0.45), i * (0.5 + rng.NextDouble() * 0.05), 0.8 + rng.NextDouble() * 0.2);
                }
                return Afar(Low(x, 3400), rng, 0.45, 0.14);
            }
            case Sound.Owl:
            {
                // Waldkauz: ein langer Ruf, lange Pause, ein kurzer Anlauf und der zitternde Schluss
                double f = 415 * p;
                var x = Buf(3.9);
                Whistle(x, 0, 0.62, u => f * (0.97 + 0.05 * System.Math.Sin(System.Math.PI * u)), 0.85, 0.14, 0.25, 0.4);
                double at = 1.45 + rng.NextDouble() * 0.45;
                Whistle(x, at, 0.12, u => f * 0.99, 0.55, 0.14, 0.3, 0.4);
                at += 0.24;
                double shake = 8 + rng.NextDouble() * 1.5, length = 1.1 + rng.NextDouble() * 0.3;
                var last = Buf(length);
                Whistle(last, 0, length, u => f * (1.03 - 0.07 * u + 0.012 * System.Math.Sin(2 * System.Math.PI * shake * u * length)), 1, 0.14, 0.12, 0.35);
                for (int i = 0; i < last.Length; i++) // das Zittern verliert sich zum Ende hin
                {
                    double u = (double)i / last.Length;
                    last[i] *= (float)(1 - 0.75 * (1 - u) * (0.5 + 0.5 * System.Math.Cos(2 * System.Math.PI * shake * i / Rate)));
                }
                Mix(x, last, at, 1);
                Mix(x, Shape(Band(Noise(0.6, rng), f * 1.6, 2), 0.2, 0.3), 0, 0.05);
                return Afar(Low(x, 1400), rng, 0.7, 0.24);
            }
            case Sound.Grasshopper:
            {
                // Heuschrecke: ein trockenes, sehr hohes Wetzen in kurzen Zügen, das anschwillt
                int strokes = 4 + rng.Next(6);
                double beat = 0.12 + rng.NextDouble() * 0.07;
                var x = Buf(strokes * beat + 0.15);
                for (int i = 0; i < strokes; i++)
                {
                    var rasp = Band(High(Noise(beat * 0.8, rng), 5200), 7600 * p, 1.2);
                    for (int k = 0; k < rasp.Length; k++) rasp[k] *= (float)System.Math.Pow(0.5 + 0.5 * System.Math.Sin(2 * System.Math.PI * 95 * k / Rate), 2);
                    Mix(x, Shape(rasp, beat * 0.4, beat * 0.25), i * beat, 0.4 + 0.6 * System.Math.Sin(System.Math.PI * (i + 1) / (strokes + 1)));
                }
                return x;
            }
            case Sound.LoopCrickets:
            {
                // Feldgrillen: eine nah, zwei fern; ein Zirpen sind drei oder vier Pulse, ab und zu setzt sie aus
                var x = Buf(6.8);
                Chirps(0.35, 4480, 1, 0.14);
                Chirps(0.41, 4150, 0.2, 0.05);
                Chirps(0.31, 4760, 0.13, 0.05);
                return x;

                void Chirps(double beat, double hz, double loud, double rest)
                {
                    int count = (int)(6.8 / beat);
                    beat = 6.8 / count;
                    for (int i = 0; i < count; i++)
                    {
                        if (rng.NextDouble() < rest) continue;
                        var chirp = Buf(0.13);
                        int pulses = 3 + rng.Next(2);
                        double f = hz * (0.995 + rng.NextDouble() * 0.01);
                        for (int k = 0; k < pulses; k++) Whistle(chirp, k * 0.029, 0.019, u => f * (1.012 - 0.03 * u), 0.55 + 0.15 * k, 0.03, 0.3, 0.5);
                        MixWrap(x, chirp, i * beat + rng.NextDouble() * 0.03, loud * (0.85 + rng.NextDouble() * 0.15));
                    }
                }
            }
            default:
                return null;
        }
    }

    /// <summary>
    /// Ein Pfiff: fast reiner Ton, dessen Höhe <paramref name="hz"/> über den Anteil 0 bis 1 der Dauer folgt.
    /// <paramref name="attack"/> und <paramref name="release"/> sind Anteile der Dauer.
    /// </summary>
    private static void Whistle(float[] into, double at, double seconds, Func<double, double> hz, double amp, double overtone = 0.06,
        double attack = 0.18, double release = 0.4)
    {
        int start = (int)(at * Rate), n = (int)(seconds * Rate);
        double phase = 0;
        for (int i = 0; i < n && start + i < into.Length; i++)
        {
            double u = (double)i / n, e = System.Math.Min(1, u / attack) * System.Math.Min(1, (1 - u) / release);
            phase += 2 * System.Math.PI * hz(u) / Rate;
            into[start + i] += (float)((System.Math.Sin(phase) + overtone * System.Math.Sin(2 * phase)) * e * e * (3 - 2 * e) * amp);
        }
    }

    /// <summary>Von weiter weg: Bäume und Hang werfen den Ruf verstreut und dumpfer zurück, <paramref name="seconds"/> lang.</summary>
    private static float[] Afar(float[] x, Random rng, double seconds, double amount)
    {
        var y = new float[x.Length + (int)(seconds * Rate)];
        Array.Copy(x, y, x.Length);
        var dull = Low(Low((float[])x.Clone(), 3600), 5200);
        for (int k = 0; k < 26; k++)
        {
            double t = 0.022 + seconds * 0.93 * System.Math.Pow(rng.NextDouble(), 1.3);
            Mix(y, dull, t, 0.5 * amount * System.Math.Exp(-t / (seconds * 0.45)) * (rng.NextDouble() < 0.5 ? -1 : 1));
        }
        return y;
    }
}
