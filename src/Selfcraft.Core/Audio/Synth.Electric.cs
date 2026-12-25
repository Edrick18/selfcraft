using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Strom: der Schalter klackt, der Dynamo surrt, Generator, Motor und Elektroofen summen, Bohrhammer und Kettensäge arbeiten. Die
/// Dauerklänge sind leise und ruhig (tiefe Töne, kaum Rauschen): Sie laufen den ganzen Tag neben einem her.
/// </summary>
public static partial class Synth
{
    private static float[]? Electric(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.SwitchClick:
            {
                // die Feder schnappt, gleich darauf schlägt der Hebel an
                var x = Buf(0.12);
                Mix(x, Env(Band(Noise(0.02, rng), 3100 * p, 2.2), 0.0005, 0.002), 0, 0.7);
                Mix(x, Env(Band(Noise(0.04, rng), 1500 * p, 1.6), 0.0005, 0.005), 0.022, 1.4);
                Tone(x, 0.022, 420 * p, 0.012, 0.5, 300 * p);
                return x;
            }
            case Sound.LoopDynamo:
            {
                // Läufer und Riemen: ein Grundton mit Obertönen, der sechsmal in zwei Sekunden leicht an- und abschwillt, darüber Bürsten
                var x = Looped(Band(Noise(2.25, rng), 2600, 1.1), 0.25);
                for (int i = 0; i < x.Length; i++) x[i] *= 0.10f;
                MixWrap(x, Hum(2.0, 88, 1, 0.55, 0.3, 0.16, 0.1), 0, 1);
                Beat(x, 3, 0.18);
                return x;
            }
            case Sound.LoopHum:
            {
                // Netzbrummen: fast nur Töne, ganz wenig Rauschen
                var x = Looped(Low(Noise(2.25, rng), 500), 0.25);
                for (int i = 0; i < x.Length; i++) x[i] *= 0.05f;
                MixWrap(x, Hum(2.0, 100, 0.7, 1, 0.25, 0.3, 0.06), 0, 1);
                Beat(x, 0.5, 0.08);
                return x;
            }
            case Sound.LoopSpray:
            {
                // Beregner: feines Zischen, das mit den beiden Düsen leise an- und abschwillt, darunter prasseln Tropfen auf den Boden
                var x = Looped(High(Noise(2.25, rng), 4200), 0.25);
                Beat(x, 1, 0.3);
                for (int k = 0; k < 70; k++) MixWrap(x, Env(Band(Noise(0.02, rng), 1800 + rng.NextDouble() * 2600, 2.5), 0.0005, 0.004), rng.NextDouble() * 1.97, 0.3 + rng.NextDouble() * 0.5);
                return x;
            }
            case Sound.DrillDig:
            {
                // neun Schläge in einer Drittelsekunde über dem Motor, dazu bröckelt Gestein; lang genug, dass es beim Halten durchläuft
                var x = Buf(0.36);
                var motor = Hum(0.36, 150 * p, 1, 0.6, 0.5, 0.35, 0.3);
                Swell(motor, 0.03, 0.07);
                Mix(x, motor, 0, 0.3);
                for (int k = 0; k < 9; k++)
                {
                    double at = 0.01 + k * 0.034;
                    Mix(x, Env(Band(Noise(0.03, rng), (1300 + rng.NextDouble() * 500) * p, 1.2), 0.0008, 0.006), at, 1.3);
                    Tone(x, at, 170 * p, 0.012, 0.55, 110 * p);
                }
                Grains(x, rng, 7, 0.3, 0.02, 1500, 5200, 0.25);
                return x;
            }
            case Sound.SawDig:
            {
                // der Motor singt, die Kette rasselt durchs Holz
                var x = Buf(0.4);
                var motor = Hum(0.4, 196 * p, 0.8, 1, 0.6, 0.45, 0.35);
                Swell(motor, 0.05, 0.1);
                Mix(x, motor, 0, 0.3);
                var chain = Band(Noise(0.4, rng), 2300 * p, 0.8);
                Beat(chain, 45, 0.5);
                Swell(chain, 0.04, 0.1);
                Mix(x, chain, 0, 1.2);
                return x;
            }
            case Sound.Solder:
            {
                // die heiße Spitze trifft auf Zinn: ein kurzes Zischen, das ausläuft, darin ein paar Knisterer
                var x = Buf(0.45);
                Mix(x, Env(Band(Noise(0.4, rng), 5200 * p, 0.9), 0.012, 0.09), 0, 0.7);
                Mix(x, Env(Band(Noise(0.3, rng), 2600 * p, 1.4), 0.004, 0.035), 0, 0.5);
                Grains(x, rng, 9, 0.28, 0.006, 3000, 7000, 0.35);
                return x;
            }
            case Sound.GateRattle:
            {
                // eine Reihe des Hubtors: vier Glieder schlagen nacheinander an, darunter schleift es in der Schiene
                var x = Buf(0.24);
                var rail = Env(Band(Noise(0.2, rng), 900 * p, 1.1), 0.02, 0.06);
                Mix(x, rail, 0, 0.35);
                for (int k = 0; k < 4; k++)
                {
                    double at = 0.004 + k * 0.038 + rng.NextDouble() * 0.008;
                    Mix(x, Env(Band(Noise(0.03, rng), (2100 + rng.NextDouble() * 900) * p, 2.4), 0.0006, 0.007), at, 1.1 - k * 0.12);
                    Tone(x, at, (520 + rng.NextDouble() * 160) * p, 0.016, 0.4, 430 * p);
                }
                return x;
            }
            case Sound.ScanPing:
            {
                // ein weicher Ton mit Nachhall, darunter sein Echo aus dem Fels
                var x = Buf(1.1);
                Tone(x, 0, 880, 0.16, 0.8, 0, 0.006);
                Tone(x, 0, 1760, 0.07, 0.2, 0, 0.006);
                Tone(x, 0.32, 660, 0.2, 0.28, 0, 0.03);
                Tone(x, 0.55, 587, 0.24, 0.13, 0, 0.05);
                return x;
            }
            case Sound.AirShot:
            {
                // das Ventil schlägt auf, die Druckluft faucht hinaus
                var x = Buf(0.6);
                Tone(x, 0, 190 * p, 0.03, 0.8, 90 * p);
                Mix(x, Env(Band(Noise(0.05, rng), 1800 * p, 1.4), 0.0005, 0.008), 0, 1.1);
                var air = High(Noise(0.42, rng), 1500 * p);
                Mix(x, Env(air, 0.004, 0.09), 0.004, 0.75);
                Mix(x, Env(Band(Noise(0.3, rng), 3600 * p, 0.8), 0.03, 0.12), 0.05, 0.4);
                return x;
            }
            case Sound.AlarmBell:
            {
                // drei freundliche Glockentöne, zweimal
                var x = Buf(2.6);
                double[] notes = [659, 784, 988];
                for (int round = 0; round < 2; round++)
                    for (int k = 0; k < notes.Length; k++)
                    {
                        double at = round * 1.05 + k * 0.2;
                        Tone(x, at, notes[k], 0.28, 0.5, 0, 0.004);
                        Tone(x, at, notes[k] * 2.76, 0.08, 0.12, 0, 0.002);
                    }
                return x;
            }
            case Sound.Spray:
            {
                // die Dose zischt, am Anfang klackt der Kopf
                var x = Buf(0.8);
                Mix(x, Env(Band(Noise(0.03, rng), 1900 * p, 2), 0.0005, 0.005), 0, 0.8);
                var mist = High(Noise(0.65, rng), 2800 * p);
                Swell(mist, 0.05, 0.3);
                Mix(x, mist, 0.03, 0.5);
                return x;
            }
            default:
                return null;
        }
    }

    /// <summary>Ein Grundton mit Obertönen in den Stärken <paramref name="parts"/>; geht <paramref name="hz"/> in der Länge auf, hat er keine Naht.</summary>
    private static float[] Hum(double seconds, double hz, params double[] parts)
    {
        var x = Buf(seconds);
        for (int k = 0; k < parts.Length; k++)
            for (int i = 0; i < x.Length; i++) x[i] += (float)(parts[k] * System.Math.Sin(2 * System.Math.PI * hz * (k + 1) * i / Rate + k * 0.7));
        return x;
    }

    /// <summary>Lauter und leiser im Takt von <paramref name="hz"/>, um den Anteil <paramref name="depth"/>.</summary>
    private static void Beat(float[] x, double hz, double depth)
    {
        for (int i = 0; i < x.Length; i++) x[i] *= (float)(1 - depth * (0.5 - 0.5 * System.Math.Cos(2 * System.Math.PI * hz * i / Rate)));
    }
}
