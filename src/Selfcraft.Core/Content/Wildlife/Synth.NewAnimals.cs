namespace Selfcraft.Core.Audio;

/// <summary>Paket Wildlife: die Stimmen von Fuchs und Hyäne und das Röhren des Wapitibullen.</summary>
public static partial class Synth
{
    private static float[]? NewAnimalCalls(Sound sound, Random rng)
    {
        double p = 0.93 + rng.NextDouble() * 0.14;
        switch (sound)
        {
            case Sound.FoxBark:
            {
                // kurz, hell, rau, meist zweimal hintereinander
                var x = Buf(0.8);
                double t = 0;
                for (int k = rng.Next(1, 3); k >= 0; k--)
                {
                    var yip = Voice(rng, 0.14, u => (660 - 230 * u) * p, 0.12, 0.35, (1000 * p, 3, 1), (2300 * p, 4, 0.6));
                    Mix(x, Shape(yip, 0.008, 0.07), t, k == 0 ? 0.8 : 1);
                    t += 0.2 + rng.NextDouble() * 0.08;
                }
                return x;
            }
            case Sound.HyenaLaugh:
            {
                // ein Kichern aus kurzen Stößen, erst steigend, dann fallend
                var x = Buf(2.0);
                double t = 0.05;
                int notes = 7 + rng.Next(3);
                for (int k = 0; k < notes; k++)
                {
                    double high = System.Math.Sin(System.Math.PI * (k + 0.5) / notes);
                    double hz = (480 + 260 * high) * p;
                    var note = Voice(rng, 0.11, u => hz * (1 + 0.14 * System.Math.Sin(System.Math.PI * u)), 0.05, 0.2, (900 * p, 3, 1), (1800 * p, 4, 0.55));
                    Mix(x, Shape(note, 0.012, 0.05), t, 0.6 + 0.4 * high);
                    t += 0.13 + rng.NextDouble() * 0.05;
                }
                return x;
            }
            case Sound.WapitiBugle:
            {
                // ein Pfiff, der hochzieht, hält und abfällt, danach tiefe Grunzer
                var x = Buf(3.2);
                var whistle = Buf(1.9);
                double phase = 0;
                for (int i = 0; i < whistle.Length; i++)
                {
                    double u = (double)i / whistle.Length;
                    double hz = p * (u < 0.3 ? 420 + 900 * u / 0.3 : u < 0.75 ? 1320 + 25 * System.Math.Sin(2 * System.Math.PI * 7 * u * 1.9) : 1320 - 620 * (u - 0.75) / 0.25);
                    phase += hz / Rate;
                    whistle[i] = (float)(System.Math.Sin(2 * System.Math.PI * phase) + 0.35 * System.Math.Sin(4 * System.Math.PI * phase) + 0.08 * (rng.NextDouble() * 2 - 1));
                }
                Mix(x, Shape(whistle, 0.2, 0.3), 0, 1);
                double t = 2.05;
                for (int k = 0; k < 3; k++)
                {
                    var grunt = Voice(rng, 0.2, u => (120 - 25 * u) * p, 0.18, 0.3, (420 * p, 3, 1), (950 * p, 4, 0.6));
                    Mix(x, Shape(grunt, 0.02, 0.09), t, 0.75 - 0.15 * k);
                    t += 0.33;
                }
                return x;
            }
            case Sound.FluteCall:
            {
                // Knochenflöte (Content/Riding): zwei Töne nach oben, dann ein langer, mit etwas Atem darin
                var x = Buf(1.5);
                double q = p; // je Spielart ein wenig höher oder tiefer
                Whistle(x, 0.0, 0.22, u => 1180 * q, 0.7, 0.12, 0.1, 0.25);
                Whistle(x, 0.24, 0.22, u => 1570 * q, 0.8, 0.1, 0.1, 0.25);
                Whistle(x, 0.5, 0.85, u => (1760 + 18 * System.Math.Sin(2 * System.Math.PI * 6 * u)) * q, 1, 0.1, 0.08, 0.35);
                var air = Buf(1.35);
                for (int i = 0; i < air.Length; i++) air[i] = (float)(rng.NextDouble() * 2 - 1);
                Mix(x, Shape(Low(air, 4200), 0.05, 0.4), 0, 0.07);
                return x;
            }
            default:
                return null;
        }
    }
}
