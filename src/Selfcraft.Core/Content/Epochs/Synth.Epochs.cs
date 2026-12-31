namespace Selfcraft.Core.Audio;

/// <summary>Die Akkugeräte (Paket Epochs). Bürstenlose Motoren singen höher und glatter als Bohrhammer und Kettensäge; darüber liegt, was das Werkzeug mit dem Block macht.</summary>
public static partial class Synth
{
    private static float[]? OfCordless(Sound sound, Random rng)
    {
        double p = 0.96 + rng.NextDouble() * 0.08;
        switch (sound)
        {
            case Sound.SpadeBuzz:
            {
                // das Blatt rüttelt sich in den Boden: tiefer Motor, dumpfe Stöße, ein wenig rieselnde Erde
                var x = Buf(0.38);
                var motor = Hum(0.38, 128 * p, 1, 0.5, 0.35, 0.2, 0.12);
                Swell(motor, 0.03, 0.08);
                Mix(x, motor, 0, 0.3);
                for (int k = 0; k < 7; k++)
                {
                    double at = 0.012 + k * 0.046;
                    Mix(x, Env(Band(Noise(0.05, rng), (420 + rng.NextDouble() * 160) * p, 0.9), 0.002, 0.014), at, 1.5);
                    Tone(x, at, 92 * p, 0.02, 0.5, 62 * p);
                }
                Grains(x, rng, 10, 0.3, 0.02, 700, 2200, 0.2);
                return x;
            }
            case Sound.BladeWhir:
            {
                // Messer laufen schnell und leicht, das Grün rauscht daran vorbei
                var x = Buf(0.4);
                var motor = Hum(0.4, 262 * p, 0.7, 0.9, 0.35, 0.3, 0.15);
                Swell(motor, 0.04, 0.1);
                Mix(x, motor, 0, 0.22);
                var cut = Band(Noise(0.4, rng), 3600 * p, 0.7);
                Beat(cut, 32, 0.45);
                Swell(cut, 0.03, 0.12);
                Mix(x, cut, 0, 0.7);
                Grains(x, rng, 12, 0.32, 0.012, 2600, 6400, 0.3);
                return x;
            }
            case Sound.DiscCut:
            {
                // die Scheibe kreischt am Stein, Funken knistern; der Ton sackt unter dem Druck leicht ab
                var x = Buf(0.42);
                var motor = Hum(0.42, 310 * p, 0.8, 0.5, 0.5, 0.25, 0.2);
                Swell(motor, 0.04, 0.09);
                Mix(x, motor, 0, 0.2);
                var bite = Band(Noise(0.42, rng), 4300 * p, 1.6);
                Beat(bite, 21, 0.25);
                Swell(bite, 0.05, 0.1);
                Mix(x, bite, 0, 1.1);
                Tone(x, 0.03, 1850 * p, 0.2, 0.12, 1690 * p, 0.03);
                Grains(x, rng, 16, 0.34, 0.006, 5200, 9000, 0.28);
                return x;
            }
            case Sound.DriverWhir:
            {
                // die Schraube dreht sich heraus, dann rastet die Kupplung dreimal
                var x = Buf(0.36);
                var motor = Hum(0.26, 230 * p, 1, 0.6, 0.3, 0.2);
                Swell(motor, 0.05, 0.06);
                Mix(x, motor, 0, 0.32);
                for (int k = 0; k < 3; k++)
                {
                    Mix(x, Env(Band(Noise(0.02, rng), 2300 * p, 2), 0.0005, 0.004), 0.25 + k * 0.03, 0.9);
                    Tone(x, 0.25 + k * 0.03, 540 * p, 0.008, 0.3, 420 * p);
                }
                return x;
            }
            case Sound.StunZap:
            {
                // ein harter Knall, dann knattern die Funken mit der Frequenz des Zündtrafos und reißen ab
                var x = Buf(0.5);
                Mix(x, Env(Band(Noise(0.05, rng), 3200 * p, 0.8), 0.0005, 0.012), 0, 1.6);
                for (int k = 0; k < 19; k++)
                {
                    double at = 0.01 + k * 0.0215 + rng.NextDouble() * 0.004;
                    Mix(x, Env(Band(Noise(0.016, rng), (2600 + rng.NextDouble() * 3800) * p, 1.4), 0.0004, 0.0045), at, 1.3 * (1 - k * 0.035));
                }
                var arc = Hum(0.4, 96 * p, 1, 0.9, 0.7, 0.5, 0.4);
                Swell(arc, 0.004, 0.16);
                Mix(x, arc, 0, 0.22);
                return x;
            }
            case Sound.CoreGrind:
            {
                // die Krone mahlt gleichmäßig, ohne Schläge; Schlamm gurgelt in der Rille
                var x = Buf(0.42);
                var motor = Hum(0.42, 116 * p, 1, 0.8, 0.45, 0.3, 0.2);
                Swell(motor, 0.04, 0.09);
                Mix(x, motor, 0, 0.32);
                var grind = Band(Noise(0.42, rng), 1350 * p, 0.9);
                Beat(grind, 14, 0.3);
                Swell(grind, 0.04, 0.1);
                Mix(x, grind, 0, 1.2);
                var mud = Band(Noise(0.42, rng), 380 * p, 1.5);
                Beat(mud, 9, 0.6);
                Swell(mud, 0.05, 0.1);
                Mix(x, mud, 0, 0.6);
                return x;
            }
            default: return null;
        }
    }
}
