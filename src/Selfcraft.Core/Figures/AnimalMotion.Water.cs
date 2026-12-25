using System.Numerics;

namespace Selfcraft.Core.Figures;

// Wasserwelt: Krabbeln, Hüpfen und Schwimmen des Froschs, Watscheln und Paddeln der Ente, Pulsen der Qualle
public static partial class AnimalMotion
{
    /// <summary>
    /// Haltung der Wassertiere. <paramref name="p"/>: Stand des Gangs im Umlauf, <paramref name="move"/> 0 bis 1, <paramref name="wet"/> 0 bis 1:
    /// Es schwimmt.
    /// </summary>
    private static void SetWater(AnimalPose pose, Gait gait, float p, float move, float run, double speed, double time, int seed, float air, float wet, float turn)
    {
        switch (gait.Kind)
        {
            case GaitKind.Crab: Scuttle(pose, gait, p, move, time, seed); break;
            case GaitKind.Frog: Leap(pose, p, move, time, seed, air, wet); break;
            case GaitKind.Duck: Paddle(pose, gait, p, move, run, speed, time, seed, air, wet); break;
            case GaitKind.Jelly: Throb(pose, time, seed); break;
            case GaitKind.Fluke: Undulate(pose, p, move, speed, time, seed, air, turn); break; // AnimalMotion.Sea.cs
            case GaitKind.Shark: Cruise(pose, p, move, speed, time, seed, air, turn); break;
            case GaitKind.Ray: Glide(pose, p, move, speed, time, seed, air, turn); break;
            case GaitKind.Turtle: Row(pose, p, move, speed, time, seed, air, turn); break;
            case GaitKind.Octopus: Writhe(pose, move, speed, time, seed, air); break;
            case GaitKind.Seal: Flop(pose, p, move, speed, time, seed, air, wet, turn); break;
            case GaitKind.Gull or GaitKind.Heron: Soar(pose, gait, p, move, run, speed, time, seed, air, wet, turn); break; // AnimalMotion.ShoreBirds.cs
        }
    }

    // ---------------- Krebse ----------------

    private static readonly (Joint Upper, Joint Lower, float Phase)[] CrabPairs =
        [(Joint.FrontLeft, Joint.FrontLeftLower, 0), (Joint.MidLeft, Joint.MidLeftLower, 0.5f), (Joint.BackLeft, Joint.BackLeftLower, 0.12f)];

    /// <summary>Beine heben sich abwechselnd; die Krabbe zieht und schiebt sich seitwärts, der Flusskrebs geht vorwärts. In Ruhe bewegt er Scheren und Fühler.</summary>
    private static void Scuttle(AnimalPose pose, Gait gait, float p, float move, double time, int seed)
    {
        foreach (var (upper, lower, shift) in CrabPairs)
            FigureBuilder.Both(s =>
            {
                float q = (p + shift + (s < 0 ? 0 : 0.5f)) * MathF.Tau, lift = MathF.Max(0, MathF.Sin(q)) * move, swing = MathF.Cos(q) * move;
                var (up, low) = (s < 0 ? upper : upper + 1, s < 0 ? lower : lower + 1);
                if (gait.Sideways)
                {
                    pose[up] = new Vector3(0, 0, s * 0.42f * lift);
                    pose[low] = new Vector3(0, 0, s * 0.34f * swing);
                }
                else
                {
                    pose[up] = new Vector3(0, 0.34f * swing * s, s * 0.34f * lift);
                    pose[low] = new Vector3(0, 0, -s * 0.12f * lift);
                }
            });
        float rest = 1 - move, breath = (float)System.Math.Sin(time * 2.3 + seed);
        pose.Offset = new Vector3(0, 0.004f * MathF.Sin(p * 2 * MathF.Tau) * move, 0);
        pose[Joint.Body] = new Vector3(0, 0, gait.Sideways ? 0.03f * MathF.Sin(p * MathF.Tau) * move : 0);
        // Scheren: tasten, ab und zu gehoben; Fühler schwingen
        float show = Pulse(time, 11, 2.4, seed * 1.7) * rest;
        FigureBuilder.Both(s =>
        {
            float own = (float)System.Math.Sin(time * 0.9 + seed + s) * 0.08f * rest;
            pose[s < 0 ? Joint.WingLeft : Joint.WingRight] = new Vector3(0.1f * move + 0.5f * show + own * 0.5f, s * (-0.12f * move + own - 0.25f * show), s * 0.12f * show);
            pose[s < 0 ? Joint.EarLeft : Joint.EarRight] = gait.Sideways
                ? new Vector3(0.22f * Pulse(time, 3.7, 0.5, seed * 0.9 + s) + 0.3f * show, 0, 0)
                : new Vector3(0.14f * (float)System.Math.Sin(time * 1.7 + seed + s), 0.22f * (float)System.Math.Sin(time * 1.15 + seed * 2 + s * 2), 0);
        });
        pose[Joint.Tail] = new Vector3(-0.05f + 0.03f * breath, 0, 0);
        pose[Joint.TailTip] = new Vector3(-0.1f + 0.05f * breath, 0, 0);
    }

    // ---------------- Frosch ----------------

    /// <summary>
    /// Ein Satz: Die Hinterbeine klappen auf und strecken sich nach hinten, solange er fliegt; im Wasser stößt er sich mit ihnen ab. Sitzend pumpt
    /// die Kehle.
    /// </summary>
    private static void Leap(AnimalPose pose, float p, float move, double time, int seed, float air, float wet)
    {
        float fly = (1 - wet) * System.Math.Clamp(MathF.Abs(air) / 2.2f, 0, 1);
        float kick = wet * move * Coat.Step(0, 0.3f, p) * (1 - Coat.Step(0.45f, 0.95f, p)); // Stoß, gleiten, anziehen
        float drift = wet * (1 - move) * 0.35f; // treibt mit halb offenen Beinen
        float reach = MathF.Max(fly, MathF.Max(kick, drift));
        FigureBuilder.Both(s =>
        {
            var (up, low, foot) = s < 0 ? (Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot) : (Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot);
            pose[up] = new Vector3(0, -s * 2.25f * reach, 0);
            pose[low] = new Vector3(0, s * 2.4f * reach, 0);
            pose[foot] = new Vector3(0, -s * 2.5f * reach, 0);
            var front = s < 0 ? Joint.FrontLeft : Joint.FrontRight;
            pose[front] = new Vector3(0.9f * fly * (air < 0 ? -0.6f : 1) + 1.1f * kick, -s * 0.5f * drift, 0);
        });
        pose[Joint.Body] = new Vector3(System.Math.Clamp(air * 0.12f, -0.4f, 0.45f) * (1 - wet) + 0.22f * wet * (1 - move), 0, 0);
        float throat = (0.5f + 0.5f * (float)System.Math.Sin(time * 7.5 + seed)) * (1 - reach);
        pose.Shift(Joint.Jaw, new Vector3(0, -0.006f * throat, 0));
        pose[Joint.Head] = new Vector3(0.05f * (float)System.Math.Sin(time * 0.7 + seed), 0.12f * Pulse(time, 7.3, 1.6, seed) - 0.12f * Pulse(time, 9.1, 1.2, seed * 2.1), 0);
        pose.Blink = Pulse(time, 5.2, 0.22, seed * 0.77) > 0.35f ? 1 : 0;
    }

    // ---------------- Ente ----------------

    /// <summary>So lange gründelt eine Ente, und so oft (Sekunden).</summary>
    private const double DabbleEvery = 23, DabbleSeconds = 5;

    /// <summary>Wie weit sie gerade gründelt, 0 bis 1: Kopf unter Wasser, Schwanz in die Höhe.</summary>
    public static float DabbleAt(double time, int seed)
    {
        double t = (time + seed * 6.1) % DabbleEvery;
        return t < DabbleSeconds ? Coat.Step(0, 0.7f, (float)t) * (1 - Coat.Step((float)DabbleSeconds - 0.8f, (float)DabbleSeconds, (float)t)) : 0;
    }

    private static void Paddle(AnimalPose pose, Gait gait, float p, float move, float run, double speed, double time, int seed, float air, float wet)
    {
        if (wet < 0.5f)
        {
            Rest(pose, gait, time, seed, 1 - move);
            Strut(pose, gait, p, move, run, StrideAt(gait, speed), time, MathF.Min(1, MathF.Abs(air) / 2));
            pose[Joint.Body] += new Vector3(0, 0, 0.09f * MathF.Sin(p * MathF.Tau) * move); // watschelt
            return;
        }
        float still = 1 - Coat.Step(0.35f, 0.9f, (float)speed), dab = DabbleAt(time, seed) * still;
        Rest(pose, gait, time, seed, still * (1 - dab));
        float hurry = Coat.Step(1.6f, 2.6f, (float)speed);
        // Paddelschlag: ein Fuß nach dem anderen; auf der Flucht schlägt sie mit den Flügeln auf das Wasser
        double beat = time * (3 + 5 * System.Math.Min(1, speed)) + seed;
        FigureBuilder.Both(s =>
        {
            float stroke = (float)System.Math.Sin(beat + (s < 0 ? 0 : System.Math.PI)) * (0.25f + 0.6f * move);
            pose[s < 0 ? Joint.BackLeft : Joint.BackRight] = new Vector3(0.35f + stroke, 0, 0);
            pose[s < 0 ? Joint.BackLeftLower : Joint.BackRightLower] = new Vector3(0.25f * stroke, 0, 0);
            pose[s < 0 ? Joint.BackLeftFoot : Joint.BackRightFoot] = new Vector3(-0.4f - 0.5f * stroke, 0, 0);
        });
        float flap = (float)System.Math.Sin(time * 24) * hurry;
        pose[Joint.WingLeft] = new Vector3(-0.1f * hurry - 0.5f * flap, -0.9f * hurry, -0.9f * hurry);
        pose[Joint.WingRight] = new Vector3(-0.1f * hurry - 0.5f * flap, 0.9f * hurry, 0.9f * hurry);
        float swell = (float)System.Math.Sin(time * 1.5 + seed);
        pose.Offset = new Vector3(0, 0.008f * swell + 0.03f * dab, 0);
        pose[Joint.Body] += new Vector3(0.03f * (float)System.Math.Sin(time * 1.1 + seed * 2) + 0.12f * hurry - 1.15f * dab, 0, 0.03f * swell);
        pose[Joint.Neck] += new Vector3(-0.35f * hurry - 1.1f * dab, 0, 0);
        pose[Joint.Head] += new Vector3(0.3f * hurry - 0.2f * dab, 0, 0);
        pose[Joint.Tail] += new Vector3(0, 0.35f * (float)System.Math.Sin(time * 14) * Pulse(time, 8.3, 0.9, seed) + 0.2f * (float)System.Math.Sin(time * 9) * dab, 0);
    }

    // ---------------- Qualle ----------------

    /// <summary>So lange dauert ein Pulsschlag der Qualle (Sekunden); der Server schiebt sie im selben Takt.</summary>
    public const double JellyBeat = 2.6;

    /// <summary>Wie eng der Schirm gerade ist: 0 offen, 1 zusammengezogen. Kurz zu, langsam auf.</summary>
    public static float JellyAt(double time, int seed)
    {
        float t = (float)((time / JellyBeat + seed * 0.37) % 1);
        return t < 0.28f ? Coat.Step(0, 0.28f, t) : 1 - Coat.Step(0.28f, 1, t);
    }

    private static void Throb(AnimalPose pose, double time, int seed)
    {
        float tight = JellyAt(time, seed);
        pose.Squash = new Vector3(1.05f - 0.2f * tight, 0.97f + 0.07f * tight, 1.05f - 0.2f * tight);
        pose[Joint.Body] = new Vector3(0.08f * (float)System.Math.Sin(time * 0.5 + seed), 0, 0.08f * (float)System.Math.Cos(time * 0.43 + seed * 2));
        // Fäden schleppen nach: Sie hängen dem Schirm einen Augenblick hinterher
        for (int k = 0; k < AnimalFigures.JellyThreads.Length; k++)
        {
            var (upper, lower) = AnimalFigures.JellyThreads[k];
            float a = k * MathF.Tau / 6 + 0.26f, late = JellyAt(time - 0.35, seed), wave = (float)System.Math.Sin(time * 1.3 - k * 0.9 + seed) * 0.12f;
            // auswärts neigen heißt: um die Achse quer zur Richtung (cos a, sin a) drehen
            float outward = 0.28f * (1 - late) - 0.12f + wave;
            pose[upper] = new Vector3(-MathF.Sin(a) * outward, 0, MathF.Cos(a) * outward);
            pose[lower] = new Vector3(-MathF.Sin(a) * wave * 1.6f, 0, MathF.Cos(a) * wave * 1.6f);
        }
        pose[Joint.Tail] = new Vector3(0.1f * (float)System.Math.Sin(time * 0.9 + seed), 0, 0.1f * (float)System.Math.Sin(time * 0.75 + seed * 3));
        pose[Joint.TailTip] = new Vector3(0.16f * (float)System.Math.Sin(time * 0.9 + seed - 0.8), 0, 0.16f * (float)System.Math.Sin(time * 0.75 + seed * 3 - 0.8));
    }

    // ---------------- Tod ----------------

    private const float WaterFallSeconds = 0.5f;

    /// <summary>Krebs und Frosch rollen auf den Rücken oder strecken sich, die Qualle fällt in sich zusammen. Ihr Körper liegt gleich als Gegenstand da.</summary>
    private static void Expire(AnimalPose pose, Gait gait, float p)
    {
        float limp = Coat.Step(0, 0.8f, p);
        if (gait.Kind >= GaitKind.Fluke)
        {
            // die Großen rollen auf den Rücken, Vögel lassen die Schwingen hängen
            pose[Joint.Body] = new Vector3(0, 0, (gait.Kind == GaitKind.Heron ? 1.5f : 2.7f) * limp);
            if (gait.Kind is GaitKind.Gull or GaitKind.Heron) Wings(pose, gait, 0.25f + 0.2f * limp, 0, 0);
            pose.Blink = limp;
            return;
        }
        if (gait.Kind == GaitKind.Jelly)
        {
            pose.Squash = new Vector3(1 + 0.25f * limp, 1 - 0.7f * limp, 1 + 0.25f * limp);
            return;
        }
        pose.Squash = new Vector3(1, 1 - 0.35f * limp, 1);
        foreach (var (upper, _, _) in CrabPairs)
            FigureBuilder.Both(s => pose[s < 0 ? upper : upper + 1] = new Vector3(0, 0, gait.Kind == GaitKind.Crab ? s * 0.5f * limp : 0));
        pose.Blink = limp;
    }
}
