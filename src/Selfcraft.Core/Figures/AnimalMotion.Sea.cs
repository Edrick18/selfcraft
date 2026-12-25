using System.Numerics;

namespace Selfcraft.Core.Figures;

// Die großen Tiere des Meeres: Delfin und Wal, Hai, Rochen, Schildkröte, Krake, Robbe. Alle sind ständig im Wasser; ihre Nase zeigt dorthin, wohin sie schwimmen.
public static partial class AnimalMotion
{
    /// <summary>Neigung beim Auf- und Abtauchen aus dem Tempo nach oben und dem nach vorn, höchstens <paramref name="most"/>.</summary>
    private static float Climb(double speed, float air, float most) => System.Math.Clamp(MathF.Atan2(air, MathF.Max((float)speed, 0.7f)), -most, most);

    /// <summary>Delfin und Wal: Der Schwanz schlägt auf und ab, die Welle läuft vom Rumpf in die Flosse; in der Kurve legen sie sich schräg.</summary>
    private static void Undulate(AnimalPose pose, float p, float move, double speed, double time, int seed, float air, float turn)
    {
        float a = p * MathF.Tau, idle = (float)System.Math.Sin(time * 1.1 + seed) * (1 - move), lean = System.Math.Clamp(turn, -1.6f, 1.6f);
        float stroke = 0.07f + 0.17f * move;
        pose[Joint.Body] = new Vector3(Climb(speed, air, 1.15f) + 0.05f * MathF.Sin(a) * move + 0.03f * idle, 0, 0.4f * lean);
        pose[Joint.Head] = new Vector3(-0.05f * MathF.Sin(a + 0.5f) * move, 0.12f * lean, 0);
        pose[Joint.Tail] = new Vector3(stroke * MathF.Sin(a - 0.7f) + 0.04f * idle, -0.14f * lean, 0);
        pose[Joint.TailTip] = new Vector3(stroke * 1.25f * MathF.Sin(a - 1.5f) + 0.05f * idle, -0.12f * lean, 0);
        pose[Joint.Beard] = new Vector3(stroke * 1.6f * MathF.Sin(a - 2.4f), 0, 0);
        float steer = 0.08f * (float)System.Math.Sin(time * 0.8 + seed * 2);
        FigureBuilder.Both(s =>
        {
            pose[s < 0 ? Joint.FrontLeft : Joint.FrontRight] = new Vector3(0.12f * steer, 0, s * (steer + 0.05f * MathF.Sin(a - 1) * move));
            pose[s < 0 ? Joint.FrontLeftLower : Joint.FrontRightLower] = new Vector3(0, 0, s * 1.4f * (float)System.Math.Sin(time * 0.8 + seed * 2 - 0.9) * 0.08f); // nur der Wal
        });
        pose[Joint.Jaw] = new Vector3(-0.1f * Pulse(time, 13, 1.1, seed * 1.3), 0, 0);
        pose.Blink = Pulse(time, 7.1, 0.25, seed * 0.7) > 0.4f ? 1 : 0;
    }

    /// <summary>Hai: Die Welle läuft seitwärts durch den Schwanz, der Kopf schwingt kaum merklich dagegen; er steht nie ganz still.</summary>
    private static void Cruise(AnimalPose pose, float p, float move, double speed, double time, int seed, float air, float turn)
    {
        float a = p * MathF.Tau, sway = 0.05f + 0.13f * move, lean = System.Math.Clamp(turn, -1.8f, 1.8f);
        pose[Joint.Body] = new Vector3(Climb(speed, air, 0.7f), 0.03f * MathF.Sin(a), 0.22f * lean);
        pose[Joint.Head] = new Vector3(0, -0.05f * MathF.Sin(a) + 0.16f * lean, 0);
        pose[Joint.Tail] = new Vector3(0, sway * MathF.Sin(a - 0.7f) - 0.2f * lean, 0);
        pose[Joint.TailTip] = new Vector3(0, sway * 1.4f * MathF.Sin(a - 1.5f) - 0.16f * lean, 0);
        pose[Joint.Beard] = new Vector3(0, sway * 1.7f * MathF.Sin(a - 2.4f), 0);
        float steer = 0.07f * (float)System.Math.Sin(time * 0.7 + seed);
        FigureBuilder.Both(s => pose[s < 0 ? Joint.FrontLeft : Joint.FrontRight] = new Vector3(0.1f * steer, 0, s * steer));
        pose[Joint.Jaw] = new Vector3(-0.06f - 0.05f * (float)System.Math.Sin(time * 1.6 + seed), 0, 0);
    }

    /// <summary>Er schnappt zu: Maul weit auf, Kopf hoch, dann vor und schütteln.</summary>
    private static void Snap(AnimalPose pose, float wind, float hit, float t)
    {
        pose[Joint.Head] += new Vector3(0.3f * wind + 0.1f * hit, 0.2f * MathF.Sin((t - StrikeLead) * 30) * hit, 0);
        pose[Joint.Jaw] += new Vector3(-0.75f * wind - 0.2f * hit, 0, 0);
        pose.Offset += new Vector3(0, 0, 0.1f * wind - 0.3f * hit);
    }

    /// <summary>Rochen: Die Ränder der Scheibe wellen; liegt er am Grund, liegt sie flach und hebt sich nur leise.</summary>
    private static void Glide(AnimalPose pose, float p, float move, double speed, double time, int seed, float air, float turn)
    {
        float a = p * MathF.Tau, still = 1 - move, breath = (float)System.Math.Sin(time * 1.5 + seed) * 0.03f * still, lean = System.Math.Clamp(turn, -1.5f, 1.5f);
        pose[Joint.Body] = new Vector3(Climb(speed, air, 0.6f) * MathF.Max(move, 0.3f), 0, 0.3f * lean);
        pose.Offset = new Vector3(0, 0.015f * MathF.Sin(a + 2.2f) * move, 0);
        FigureBuilder.Both(s =>
        {
            pose[s < 0 ? Joint.WingLeft : Joint.WingRight] = new Vector3(0, 0, s * ((0.06f + 0.34f * MathF.Sin(a)) * move + breath));
            pose[s < 0 ? Joint.FrontLeft : Joint.FrontRight] = new Vector3(0.1f * MathF.Cos(a) * move, 0, s * ((0.08f + 0.46f * MathF.Sin(a - 0.9f)) * move - 0.05f * still + breath));
        });
        float swing = (float)System.Math.Sin(time * 0.9 + seed);
        pose[Joint.Tail] = new Vector3(0.03f * MathF.Sin(a) * move, 0.09f * swing - 0.2f * lean, 0);
        pose[Joint.TailTip] = new Vector3(0, 0.12f * (float)System.Math.Sin(time * 0.9 + seed - 0.8) - 0.15f * lean, 0);
        pose[Joint.Beard] = new Vector3(0, 0.16f * (float)System.Math.Sin(time * 0.9 + seed - 1.6), 0);
        pose.Blink = Pulse(time, 6.3, 0.3, seed) > 0.4f ? 1 : 0;
    }

    /// <summary>Schildkröte: Die vorderen Flossen schlagen wie Flügel, nach unten kräftig und nach oben flach; dazwischen gleitet sie.</summary>
    private static void Row(AnimalPose pose, float p, float move, double speed, double time, int seed, float air, float turn)
    {
        // schnell hinunter, langsam hinauf
        float t = p < 0.4f ? p / 0.4f * 0.5f : 0.5f + (p - 0.4f) / 0.6f * 0.5f, a = t * MathF.Tau, lean = System.Math.Clamp(turn, -1.4f, 1.4f);
        float drift = (float)System.Math.Sin(time * 1.1 + seed) * (1 - move);
        pose[Joint.Body] = new Vector3(Climb(speed, air, 0.8f) - 0.05f * MathF.Sin(a) * move, 0, 0.3f * lean);
        pose.Offset = new Vector3(0, -0.02f * MathF.Cos(a) * move, 0);
        FigureBuilder.Both(s =>
        {
            float up = 0.12f + 0.62f * MathF.Cos(a) * move + 0.1f * drift;
            pose[s < 0 ? Joint.FrontLeft : Joint.FrontRight] = new Vector3(-0.4f * MathF.Sin(a) * move, s * 0.2f * MathF.Sin(a) * move, s * up);
            pose[s < 0 ? Joint.FrontLeftLower : Joint.FrontRightLower] = new Vector3(0, 0, s * (0.4f * MathF.Cos(a - 0.9f) * move + 0.1f * drift));
            pose[s < 0 ? Joint.BackLeft : Joint.BackRight] = new Vector3(0, s * (0.12f + 0.1f * drift) + 0.3f * lean, s * 0.14f * MathF.Cos(a - 1.6f) * move);
        });
        float look = (float)System.Math.Sin(time * 0.45 + seed * 1.9) * 0.3f;
        pose[Joint.Neck] = new Vector3(0.08f - 0.4f * Climb(speed, air, 0.5f), look * 0.6f + 0.15f * lean, 0);
        pose[Joint.Head] = new Vector3(0.05f, look * 0.5f, 0);
        pose[Joint.Jaw] = new Vector3(-0.22f * Pulse(time, 5.5, 0.8, seed), 0, 0); // rupft
        pose.Blink = Pulse(time, 5.9, 0.25, seed * 0.8) > 0.4f ? 1 : 0;
    }

    /// <summary>
    /// Krake: Am Grund tasten und schlängeln die Arme jeder für sich. Schwimmt sie schnell, legen sie sich zusammen, und sie schießt mit dem Sack
    /// voran davon; der Server dreht sie dafür mit den Augen zum Feind.
    /// </summary>
    private static void Writhe(AnimalPose pose, float move, double speed, double time, int seed, float air)
    {
        float jet = Coat.Step(1.1f, 2.4f, (float)speed), crawl = (1 - jet) * (0.5f + 0.5f * move), breath = (float)System.Math.Sin(time * 1.9 + seed);
        pose[Joint.Body] = new Vector3(1.05f * jet - 0.25f * jet * System.Math.Clamp(air, -1, 1), 0.06f * (float)System.Math.Sin(time * 0.6 + seed) * (1 - jet), 0);
        pose.Offset = new Vector3(0, 0.02f * crawl * (float)System.Math.Sin(time * 2.4 + seed) + 0.05f * jet, 0);
        pose[Joint.Head] = new Vector3(0.25f * (1 - jet) + 0.05f * breath, 0.1f * (float)System.Math.Sin(time * 0.8 + seed * 2), 0.06f * (float)System.Math.Sin(time * 0.7 + seed));
        for (int k = 0; k < AnimalFigures.OctopusArms.Length; k++)
        {
            var (upper, lower, tip) = AnimalFigures.OctopusArms[k];
            float a = AnimalFigures.OctopusArm(k), wave = (float)System.Math.Sin(time * (1.3 + 1.2 * crawl) + k * 2.4 + seed), late = (float)System.Math.Sin(time * (1.3 + 1.2 * crawl) + k * 2.4 + seed - 1.1);
            // hinunter heißt: um die waagerechte Achse quer zum Arm drehen
            var axis = new Vector3(MathF.Sin(a), 0, -MathF.Cos(a));
            void Bend(Joint joint, float down, float side) => pose.Turn(joint, Quaternion.CreateFromAxisAngle(Vector3.UnitY, side) * Quaternion.CreateFromAxisAngle(axis, down));
            Bend(upper, (1.05f + 0.08f * wave) * jet - (0.1f + 0.12f * wave) * crawl, 0.16f * late * crawl);
            Bend(lower, 0.12f * jet * (1 + wave) - 0.2f * late * crawl, 0.3f * wave * crawl);
            if (tip is { } end) Bend(end, 0.08f * jet - 0.35f * MathF.Max(0, late) * crawl, 0.5f * late * crawl + 0.1f * wave * jet);
        }
        pose.Blink = Pulse(time, 8.7, 0.4, seed) > 0.3f ? 1 : 0;
    }

    /// <summary>
    /// Robbe: An Land robbt sie auf dem Bauch, Brust und Hinterleib heben sich nacheinander; ruhend liegt sie da, hebt den Kopf und lässt ihn wieder
    /// sinken. Im Wasser streckt sie sich und schlägt mit den Hinterflossen zur Seite.
    /// </summary>
    private static void Flop(AnimalPose pose, float p, float move, double speed, double time, int seed, float air, float wet, float turn)
    {
        float a = p * MathF.Tau, land = 1 - System.Math.Clamp(wet, 0, 1), swim = 1 - land, rest = land * (1 - move), lean = System.Math.Clamp(turn, -1.6f, 1.6f);
        float hump = MathF.Max(0, MathF.Sin(a)) * move * land, heave = MathF.Max(0, MathF.Sin(a - 1.9f)) * move * land;
        float wake = Coat.Step(-0.25f, 0.35f, (float)System.Math.Sin(time * 0.23 + seed * 1.7)); // döst oder sieht sich um
        pose.Offset = new Vector3(0, 0.045f * hump + 0.025f * heave, 0);
        pose[Joint.Body] = new Vector3(0.16f * hump - 0.1f * heave + Climb(speed, air, 0.9f) * swim, 0, (0.3f * lean + 0.06f * MathF.Sin(a) * move) * swim);
        pose[Joint.Neck] = new Vector3((0.3f * wake - 0.32f * (1 - wake)) * rest + 0.22f * move * land - 0.32f * swim, (0.35f * (float)System.Math.Sin(time * 0.5 + seed) * wake * rest) + 0.18f * lean * swim, 0);
        pose[Joint.Head] = new Vector3((-0.06f * wake - 0.02f) * rest - 0.1f * land * move + 0.1f * swim, 0.3f * (float)System.Math.Sin(time * 0.67 + seed * 2) * wake * rest, 0);
        float beat = MathF.Sin(a) * (0.25f + 0.75f * move) * swim;
        pose[Joint.Tail] = new Vector3(-0.14f * rest * wake - 0.2f * heave + 0.12f * swim, 0.2f * beat - 0.15f * lean * swim, 0);
        pose[Joint.TailTip] = new Vector3(-0.12f * rest * wake - 0.15f * heave + 0.12f * swim, 0.32f * MathF.Sin(a - 0.9f) * (0.25f + 0.75f * move) * swim, 0);
        FigureBuilder.Both(s =>
        {
            pose[s < 0 ? Joint.FrontLeft : Joint.FrontRight] = new Vector3(0.5f * hump, s * (0.35f * swim - 0.4f * hump), s * (0.25f * hump - 0.35f * swim + 0.12f * lean * s * swim));
            pose[s < 0 ? Joint.BackLeft : Joint.BackRight] = new Vector3(0.08f * swim, 0.4f * MathF.Sin(a - 1.7f) * (0.25f + 0.75f * move) * swim + s * 0.08f * wake * rest, 0);
        });
        pose[Joint.Jaw] = new Vector3(-0.35f * Pulse(time, 17, 1.4, seed * 2.3) * land, 0, 0); // gähnt
        pose.Blink = MathF.Max(rest * (1 - wake), Pulse(time, 4.7, 0.22, seed * 0.77) > 0.35f ? 1 : 0);
    }
}
