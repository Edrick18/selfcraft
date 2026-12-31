using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Paket Herdbook: Jede Bärenart hat ihre eigene Stimme. Der Braunbär behält die Aufnahmen, die übrigen vier drohen und rufen mit eigenen, gerechneten Klängen:
/// Der Schwarzbär bläst und klappert mit den Zähnen, der Eisbär faucht tief und lang, der Panda bellt und blökt wie ein Lamm, der Sonnenbär bellt heiser.
/// </summary>
public static class BearVoices
{
    /// <summary>So droht er.</summary>
    public static Sound Growl(byte breed) => breed switch
    {
        Breeds.Black => Sound.BlackBearHuff,
        Breeds.Polar => Sound.PolarBearRoar,
        Breeds.Panda => Sound.PandaBark,
        Breeds.SunBear => Sound.SunBearRoar,
        _ => Sound.BearGrowl,
    };

    /// <summary>So meldet er sich, wenn er in Ruhe ist.</summary>
    public static Sound Call(byte breed) => breed switch
    {
        Breeds.Black => Sound.BlackBearGrunt,
        Breeds.Polar => Sound.PolarBearChuff,
        Breeds.Panda => Sound.PandaBleat,
        Breeds.SunBear => Sound.SunBearHum,
        _ => Sound.CallBear,
    };

    /// <summary>Gebrüll beim Sterben: große Bären tiefer, kleine höher, in den Grenzen echter Tiere.</summary>
    public static float DyingPitch(byte breed) => breed switch
    {
        Breeds.Black => 1.05f,
        Breeds.Polar => 0.92f,
        Breeds.Panda => 1.1f,
        Breeds.SunBear => 1.15f,
        _ => 1,
    };

    public static bool IsThreat(Sound s) => s is Sound.BearGrowl or Sound.BlackBearHuff or Sound.PolarBearRoar or Sound.PandaBark or Sound.SunBearRoar;

    public static bool IsCall(Sound s) => s is Sound.CallBear or Sound.BlackBearGrunt or Sound.PolarBearChuff or Sound.PandaBleat or Sound.SunBearHum;

    internal static SoundInfo Info(Sound s) => IsThreat(s) ? new(3, 60) : new(3, 32);
}

public static partial class Synth
{
    private static float[]? BearCalls(Sound sound, Random rng)
    {
        double p = 0.95 + rng.NextDouble() * 0.1;
        switch (sound)
        {
            case Sound.BlackBearHuff:
            {
                // zwei kräftige Atemstöße, dann klappern die Zähne, darunter ein kurzes Stöhnen
                var x = Buf(1.9);
                double t = 0.02;
                for (int k = 0; k < 2; k++)
                {
                    var puff = Noise(0.3, rng);
                    var chest = Voice(rng, 0.3, u => (92 - 24 * u) * p, 0.25, 0.8, (300 * p, 2.5, 1), (760 * p, 3, 0.6));
                    Mix(x, Shape(Band(puff, 780 * p, 0.9), 0.025, 0.2), t, 1.1);
                    Mix(x, Shape(chest, 0.03, 0.18), t, 0.8);
                    t += 0.4 + rng.NextDouble() * 0.06;
                }
                for (int k = 0; k < 5; k++)
                {
                    Mix(x, Env(Band(Noise(0.05, rng), (1500 + rng.NextDouble() * 500) * p, 4), 0.0008, 0.008), t, 2.4);
                    Mix(x, Env(Band(Noise(0.05, rng), 520 * p, 3), 0.001, 0.012), t, 1.6);
                    t += 0.085 + rng.NextDouble() * 0.04;
                }
                var moan = Voice(rng, 0.5, u => (118 - 34 * u) * p, 0.16, 0.25, (360 * p, 3, 1), (820 * p, 4, 0.5));
                Mix(x, Shape(moan, 0.08, 0.3), t, 0.55);
                return x;
            }
            case Sound.BlackBearGrunt:
            {
                // drei, vier kurze Grunzer, am Ende mit der Zunge geschnalzt
                var x = Buf(1.3);
                double t = 0.02;
                for (int k = 3 + rng.Next(2); k > 0; k--)
                {
                    var grunt = Voice(rng, 0.17, u => (126 - 30 * u) * p, 0.2, 0.35, (420 * p, 3, 1), (980 * p, 4, 0.5));
                    Mix(x, Shape(grunt, 0.02, 0.1), t, 0.7 + 0.3 * rng.NextDouble());
                    t += 0.24 + rng.NextDouble() * 0.06;
                }
                Mix(x, Env(Band(Noise(0.04, rng), 1700 * p, 5), 0.0008, 0.007), t, 1.6);
                return x;
            }
            case Sound.PolarBearRoar:
            {
                // ein langes, tiefes Fauchen: viel Luft über einer sehr tiefen Stimme, zum Schluss abgerissen
                var x = Buf(2.5);
                var roar = Voice(rng, 2.3, u => (50 + 30 * System.Math.Sin(System.Math.PI * System.Math.Min(1, u * 1.3))) * p, 0.34, 0.7,
                    (190 * p, 2.5, 1), (440 * p, 3, 0.9), (1050 * p, 3, 0.4));
                Mix(x, Shape(Waver(roar, 19 * p, 0.4), 0.3, 0.6), 0, 1);
                var air = High(Low(Noise(2.1, rng), 2600), 500);
                Mix(x, Shape(Waver(air, 19 * p, 0.3), 0.45, 0.8), 0.08, 0.42);
                return x;
            }
            case Sound.PolarBearChuff:
            {
                // schnauben: tiefe Atemstöße dicht hintereinander
                var x = Buf(1.6);
                double t = 0.02;
                for (int k = 4 + rng.Next(2); k > 0; k--)
                {
                    var chest = Voice(rng, 0.2, u => (62 - 12 * u) * p, 0.3, 1.1, (230 * p, 2, 1), (560 * p, 2.5, 0.6));
                    Mix(x, Shape(chest, 0.03, 0.12), t, 1);
                    Mix(x, Shape(Band(Noise(0.18, rng), 900 * p, 0.8), 0.02, 0.13), t, 0.55);
                    t += 0.25 + rng.NextDouble() * 0.05;
                }
                return x;
            }
            case Sound.PandaBark:
            {
                // zwei, drei kurze Beller, dann ein gepresstes Quäken
                var x = Buf(1.7);
                double t = 0.02;
                for (int k = 2 + rng.Next(2); k > 0; k--)
                {
                    var bark = Voice(rng, 0.17, u => (300 - 110 * u) * p, 0.16, 0.45, (640 * p, 3, 1), (1500 * p, 4, 0.6));
                    Mix(x, Shape(bark, 0.01, 0.09), t, 1);
                    t += 0.27 + rng.NextDouble() * 0.05;
                }
                var honk = Voice(rng, 0.55, u => (210 + 50 * System.Math.Sin(System.Math.PI * u)) * p, 0.08, 0.2, (560 * p, 4, 1), (1250 * p, 4, 0.7));
                Mix(x, Shape(Waver(honk, 26 * p, 0.4), 0.06, 0.25), t, 0.75);
                return x;
            }
            case Sound.PandaBleat:
            {
                // blökt fast wie ein Lamm, nur tiefer und weicher
                var x = Voice(rng, 0.95, u => (285 + 40 * System.Math.Sin(System.Math.PI * u) - 45 * u) * p, 0.03, 0.12, (520 * p, 3, 1), (1080 * p, 4, 0.55), (2300, 5, 0.15));
                return Shape(Waver(x, 9.5 * p, 0.6), 0.08, 0.35);
            }
            case Sound.SunBearRoar:
            {
                // heiseres Gebell, das in ein kurzes, hohes Brüllen kippt
                var x = Buf(1.75);
                double t = 0.02;
                for (int k = 0; k < 2; k++)
                {
                    var bark = Voice(rng, 0.22, u => (205 - 60 * u) * p, 0.34, 0.75, (520 * p, 3, 1), (1300 * p, 3, 0.7));
                    Mix(x, Shape(bark, 0.012, 0.11), t, 0.9);
                    t += 0.3 + rng.NextDouble() * 0.04;
                }
                var roar = Voice(rng, 0.95, u => (150 + 75 * System.Math.Sin(System.Math.PI * u)) * p, 0.36, 0.6, (470 * p, 3, 1), (1180 * p, 3, 0.8), (2400, 4, 0.3));
                Mix(x, Shape(Waver(roar, 34 * p, 0.5), 0.07, 0.4), t, 1);
                return x;
            }
            case Sound.SunBearHum:
            {
                // beim Fressen summt er vor sich hin
                var x = Voice(rng, 1.3, u => (158 + 12 * System.Math.Sin(2 * System.Math.PI * 2 * u)) * p, 0.09, 0.15, (330 * p, 3, 1), (760 * p, 4, 0.35));
                return Shape(Waver(x, 15 * p, 0.55), 0.2, 0.45);
            }
            default:
                return null;
        }
    }
}
