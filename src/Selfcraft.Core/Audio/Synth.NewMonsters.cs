using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Die Monster der Gegenden: ihre Stimmen, ihre Schläge (der Aufprall kommt <see cref="Figures.AnimalMotion.StrikeLead"/> nach dem Beginn), das Graben im Sand, der
/// springende Ton und das hohle Klopfen am Fels.
/// </summary>
public static partial class Synth
{
    internal static SoundInfo NewMonsterInfo(Sound s) => s switch
    {
        >= Sound.CallBogmaw and <= Sound.CallUrnback => new(3, 26),
        >= Sound.TongueLash and <= Sound.ClawSnip => new(3, 26),
        Sound.SandDig => new(3, 20),
        Sound.UrnCrack => new(4, 30),
        _ => new(3, 18),
    };

    private static float[]? NewMonsters(Sound sound, Random rng)
    {
        double p = 0.94 + rng.NextDouble() * 0.12;
        const double hit = Figures.AnimalMotion.StrikeLead;
        switch (sound)
        {
            case Sound.CallBogmaw:
            {
                // ein tiefes Rülpsen im Schlamm, danach steigen Blasen auf
                var x = Buf(1.7);
                Mix(x, Shape(Waver(Voice(rng, 0.8, u => (62 + 34 * u) * p, 0.5, 0.25, (230 * p, 4, 1), (620 * p, 5, 0.4)), 17 * p, 0.6), 0.06, 0.2), 0, 1);
                double t = 0.75;
                for (int k = 0; k < 5; k++)
                {
                    double hz = (170 + rng.NextDouble() * 160) * p;
                    Tone(x, t, hz, 0.05, 0.45 - 0.05 * k, hz * 1.9, 0.006);
                    t += 0.08 + rng.NextDouble() * 0.13;
                }
                return x;
            }
            case Sound.CallDuneplow:
            {
                // Platten schaben aneinander, darunter ein trockenes Schnauben
                var x = Buf(1.4);
                Grains(x, rng, 70, 0.9, 0.03, 900, 2600, 0.35, 1.8);
                Mix(x, Shape(Voice(rng, 0.45, u => (96 - 30 * u) * p, 0.6, 0.8, (380 * p, 3, 1), (900 * p, 3, 0.7)), 0.03, 0.25), 0.8, 1);
                Mix(x, Env(Low(Noise(0.25, rng), 260), 0.004, 0.06), 0.78, 0.9);
                return x;
            }
            case Sound.CallRimestilt:
            {
                // dünnes Eis singt: zwei Töne, die sich reiben, und ein Knacken
                var x = Buf(1.9);
                double hz = 640 * p;
                foreach (var (mul, amp) in new[] { (1.0, 0.5), (1.34, 0.4), (2.71, 0.16) })
                    Tone(x, 0.05 + rng.NextDouble() * 0.12, hz * mul, 0.55, amp, hz * mul * 0.93, 0.18);
                Mix(x, Env(High(Noise(0.05, rng), 2800), 0.0005, 0.006), 0.95, 0.9);
                Mix(x, Env(Band(Noise(0.09, rng), 1700 * p, 4), 0.0005, 0.014), 1.12, 1);
                Grains(x, rng, 12, 0.6, 0.004, 3000, 7000, 0.18, 3);
                return x;
            }
            case Sound.CallStumpling:
            {
                // ein alter Baum ächzt, dann fällt lose Rinde
                var x = Buf(1.9);
                Mix(x, Shape(Voice(rng, 1.2, u => (58 + 26 * System.Math.Sin(u * 5)) * p, 0.75, 0.2, (300 * p, 7, 1), (820 * p, 8, 0.6), (1500 * p, 8, 0.25)), 0.25, 0.3), 0, 1);
                Grains(x, rng, 16, 0.6, 0.016, 500, 1800, 0.3, 3);
                return x;
            }
            case Sound.CallPalegill:
            {
                // Klicken, mit dem er den Gang abtastet, dazwischen nasser Atem
                var x = Buf(1.3);
                double t = 0.02, gap = 0.16;
                for (int k = 0; k < 9; k++)
                {
                    Mix(x, Env(Band(Noise(0.03, rng), (1500 + 90 * k) * p, 5), 0.0004, 0.005), t, 1.2);
                    Tone(x, t, 900 * p, 0.012, 0.35, 620 * p);
                    t += gap;
                    gap *= 0.82;
                }
                Mix(x, Shape(Band(Noise(0.45, rng), 760 * p, 1.4), 0.16, 0.2), 0.78, 0.5);
                return x;
            }
            case Sound.CallUrnback:
            {
                // Scheren und Beine kratzen innen am Ton: hohl und trocken
                var x = Buf(1.1);
                double t = 0.02;
                for (int k = 0; k < 6; k++)
                {
                    double hz = (520 + rng.Next(3) * 90) * p;
                    Tone(x, t, hz, 0.035, 0.6, hz * 0.97);
                    Tone(x, t, hz * 2.4, 0.016, 0.28);
                    Mix(x, Env(Band(Noise(0.05, rng), 1900 * p, 2), 0.001, 0.012), t, 0.7);
                    t += 0.07 + rng.NextDouble() * 0.12;
                }
                Mix(x, Shape(Band(Noise(0.35, rng), 1100 * p, 3), 0.1, 0.15), 0.6, 0.4);
                return x;
            }
            case Sound.TongueLash:
            {
                // das Maul klappt auf, die Zunge schnellt vor und klatscht
                var x = Buf(0.7);
                Mix(x, Shape(Band(Noise(0.2, rng), 700 * p, 1.2), 0.12, 0.05), 0.04, 0.5);
                Mix(x, Env(Low(Noise(0.12, rng), 1300 * p), 0.001, 0.028), hit, 1.9);
                Tone(x, hit, 190 * p, 0.05, 0.8, 95);
                Mix(x, Shape(Band(Noise(0.22, rng), 480 * p, 2), 0.02, 0.15), hit + 0.05, 0.55);
                return x;
            }
            case Sound.PlowHeave:
            {
                // Sand rauscht hoch, die Schar schlägt auf, Körner rieseln nach
                var x = Buf(1.1);
                Mix(x, Shape(Band(Noise(0.26, rng), 1500 * p, 0.8), 0.2, 0.05), 0, 0.7);
                Tone(x, hit, 105 * p, 0.11, 1.3, 48);
                Mix(x, Env(Low(Noise(0.25, rng), 620 * p), 0.001, 0.05), hit, 2);
                Grains(x, rng, 60, 0.8, 0.008, 2200, 6000, 0.24, 1.2);
                return x;
            }
            case Sound.LanceStab:
            {
                // ein Pfeifen, dann fährt das Bein in den Boden: Eis auf Stein
                var x = Buf(0.9);
                Mix(x, Shape(Band(Noise(0.24, rng), 2400 * p, 5), 0.18, 0.03), 0.01, 0.7);
                Mix(x, Env(High(Noise(0.05, rng), 1800), 0.0005, 0.01), hit, 1.6);
                Tone(x, hit, 150 * p, 0.05, 1, 70);
                foreach (double mul in new[] { 1.0, 1.52, 2.37 }) Tone(x, hit, 980 * p * mul, 0.12 / mul, 0.42 / mul);
                return x;
            }
            case Sound.BranchFlail:
            {
                // Äste pfeifen durch die Luft, dann kracht Holz
                var x = Buf(0.8);
                Mix(x, Shape(Band(Noise(0.24, rng), 850 * p, 1.4), 0.17, 0.05), 0.01, 0.8);
                Tone(x, hit, 165 * p, 0.06, 1.1, 90);
                Mix(x, Env(Band(Noise(0.12, rng), 760 * p, 2), 0.0008, 0.024), hit, 2.2);
                for (int k = 0; k < 4; k++) Mix(x, Env(Band(Noise(0.04, rng), (1100 + rng.Next(900)) * p, 3), 0.0005, 0.008), hit + 0.02 + 0.035 * k, 0.9 - 0.18 * k);
                return x;
            }
            case Sound.GillGulp:
            {
                // ein nasses Schnappen, die Zähne klicken aufeinander
                var x = Buf(0.6);
                Mix(x, Shape(Band(Noise(0.2, rng), 520 * p, 1.6), 0.14, 0.04), 0.05, 0.6);
                Mix(x, Env(Low(Noise(0.1, rng), 1500 * p), 0.001, 0.022), hit, 1.6);
                for (int k = 0; k < 3; k++) Tone(x, hit + 0.008 * k, (1500 + 300 * k) * p, 0.012, 0.5);
                Tone(x, hit + 0.04, 260 * p, 0.05, 0.6, 420 * p, 0.01);
                return x;
            }
            case Sound.ClawSnip:
            {
                // zwei Scheren schnappen kurz nacheinander zu
                var x = Buf(0.5);
                Mix(x, Shape(Band(Noise(0.2, rng), 1500 * p, 2.5), 0.15, 0.04), 0.03, 0.35);
                foreach (var (t, amp) in new[] { (hit - 0.05, 0.6), (hit, 1.1) })
                {
                    Mix(x, Env(High(Noise(0.03, rng), 1500), 0.0004, 0.006), t, 1.5 * amp);
                    Tone(x, t, 760 * p, 0.022, 0.8 * amp, 700 * p);
                    Tone(x, t, 1720 * p, 0.012, 0.4 * amp);
                }
                return x;
            }
            case Sound.SandDig:
            {
                var x = Buf(1.0);
                Mix(x, Shape(Waver(Band(Noise(0.9, rng), 1250 * p, 0.7), 9 * p, 0.7), 0.12, 0.4), 0, 1);
                Grains(x, rng, 50, 0.8, 0.008, 2000, 5200, 0.25, 1.3);
                return x;
            }
            case Sound.UrnCrack:
            {
                // gebrannter Ton springt und die Scherben fallen
                var x = Buf(0.9);
                Mix(x, Env(High(Noise(0.06, rng), 900), 0.0004, 0.012), 0, 1.7);
                Tone(x, 0, 410 * p, 0.05, 1, 360 * p);
                double t = 0.05;
                for (int k = 0; k < 7; k++)
                {
                    double hz = (900 + rng.Next(1500)) * p;
                    Tone(x, t, hz, 0.022, 0.5 - 0.05 * k, hz * 0.96);
                    Mix(x, Env(Band(Noise(0.03, rng), hz * 1.4, 3), 0.0005, 0.006), t, 0.8 - 0.08 * k);
                    t += 0.03 + rng.NextDouble() * 0.08;
                }
                return x;
            }
            case Sound.HollowKnock:
            {
                // hinter dem Fels ist Luft: Der Schlag klingt tief nach
                var x = Buf(0.8);
                Mix(x, Env(Band(Noise(0.04, rng), 1600 * p, 2), 0.0004, 0.007), 0, 1.2);
                Tone(x, 0, 230 * p, 0.14, 1, 205 * p);
                Tone(x, 0.01, 118 * p, 0.24, 0.8, 108 * p, 0.006);
                Tone(x, 0.16, 225 * p, 0.12, 0.22, 205 * p, 0.01);
                return x;
            }
            default:
                return null;
        }
    }
}
