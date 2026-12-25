using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Schlickgänger: schlurft gebeugt auf zwei Beinen, schlägt mit einem schweren Schlammarm zu und zerfließt, wenn er stirbt.</summary>
public static partial class AnimalMotion
{
    /// <summary>So weit steht er immer vorgebeugt.</summary>
    private const float Stooped = 0.2f;

    /// <summary>
    /// Der Rumpf wankt über das Bein, das gerade steht, und das rechte schleift nach. Die Arme pendeln schwer hinterher; hat er ein Ziel
    /// (<paramref name="alert"/>) oder rennt er, streckt er sie vor. Im Licht (<paramref name="pain"/>) krümmt er sich, wendet den Kopf ab und hält
    /// einen Arm vor die Augen; auf der Flucht daraus nur den Arm.
    /// </summary>
    private static void Shamble(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float cower = pain * (1 - 0.7f * move), side = (seed & 1) * 2 - 1, shiver = pain * (float)System.Math.Sin(time * 23 + seed);
        float duty = 0.66f - 0.42f * run, way = stride * duty * move;
        float over = MathF.Cos((p - duty / 2) * MathF.Tau), step = MathF.Cos(p * MathF.Tau), two = MathF.Cos((p - duty / 2) * 2 * MathF.Tau);
        float idle = (1 - move) * (float)System.Math.Sin(time * 0.8 + seed), breath = 0.02f * (float)System.Math.Sin(time * 1.5 + seed);
        float lean = -Stooped - 0.08f * move - 0.3f * run - 0.1f * alert - 0.2f * cower + breath;

        Span<Footing> feet = stackalloc Footing[2];
        FeetOf(pose, gait, ShamblerLegs, feet);
        // so tief, dass das hintere Bein im Schritt noch bis zum Boden reicht
        var (hip, knee, foot) = (gait.At(Joint.BackLeft), gait.At(Joint.BackLeftLower), gait.At(Joint.BackLeftFoot));
        float leg = ((hip - knee).Length() + (knee - foot).Length()) * 0.98f, ahead = way / 2 + 0.03f;
        float low = MathF.Min(0, MathF.Sqrt(leg * leg - ahead * ahead) - (hip.Y - foot.Y));
        pose.Offset = new Vector3(-0.04f * over * move, low * move - 0.02f * move + 0.018f * two * move - 0.03f * alert - 0.13f * cower, 0.05f * cower);
        pose[Joint.Body] += new Vector3(lean + 0.03f * two * move, 0.09f * step * move + side * 0.3f * cower + 0.012f * shiver, (0.075f - 0.03f * run) * over * move + 0.022f * idle);
        for (int i = 0; i < 2; i++)
        {
            var (up, back) = Pace(p - i * 0.5f, duty);
            float high = i == 0 ? 0.12f : 0.06f + 0.06f * run; // rechts schleift es
            feet[i] = new Footing(feet[i].At + new Vector3(0, high * up, way / 2 * back) * new Vector3(1, move, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitX, (i == 0 ? -0.22f : -0.08f) * up * move));
        }
        StandOn(pose, gait, ShamblerLegs, feet);

        float swing = MathF.Cos(p * MathF.Tau - 0.5f) * move * (0.34f + 0.1f * run), hang = -lean, reach = (0.55f * run + 0.4f * alert) * (1 - pain);
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.FrontLeft : Joint.FrontRight;
            float sway = 0.05f * (float)System.Math.Sin(time * 0.9 + seed + s);
            pose[arm] = new Vector3(hang + s * swing * (1 - 0.4f * alert) + reach + sway, 0, s * (0.05f + 0.1f * alert));
            pose[arm + 4] = new Vector3(0.1f + 0.35f * reach + 0.12f * move, 0, 0);
            pose[arm + 8] = new Vector3(0.12f * reach - 0.1f * s * swing, 0, 0);
            if (pain <= 0) return;
            // der eine Arm quer vor den Augen, der andere an den Leib gezogen
            bool shield = s == (int)side;
            pose[arm] = Vector3.Lerp(pose[arm], shield ? new Vector3(1.75f + 0.02f * shiver, 0, -s * 0.22f) : new Vector3(hang + 0.5f, 0, -s * 0.16f), pain);
            pose[arm + 4] = Vector3.Lerp(pose[arm + 4], shield ? new Vector3(0.95f, 0, -s * 0.95f) : new Vector3(0.9f, 0, -s * 0.5f), pain);
        });
        // Der Kopf hält den Blick und wackelt träge nach
        pose[Joint.Neck] = pose[Joint.Neck] * (1 - pain) + new Vector3(-lean * 0.75f - 0.05f * two * move - 0.35f * cower, -0.06f * step * move - side * 0.22f * pain, 0);
        pose[Joint.Head] += new Vector3(0.05f * alert, 0, -0.07f * over * move + 0.06f * idle);
        pose[Joint.Head] = pose[Joint.Head] with { X = pose[Joint.Head].X - 0.2f * cower, Y = pose[Joint.Head].Y * (1 - pain) };
        pose.Blink = MathF.Max(pose.Blink, 0.75f * pain);
        pose[Joint.Jaw] += new Vector3(-0.2f * pain - 0.05f - 0.05f * (float)System.Math.Sin(time * 1.5 + seed) - 0.22f * MathF.Max(alert, run), 0, 0);
        pose[Joint.Tail] += new Vector3(-lean * 0.8f, 0, 0);
        HangBeard(pose);
    }

    /// <summary>Ein Arm geht über den Kopf, der Rumpf dreht sich auf; dann schlägt er mit dem ganzen Gewicht nach vorn herunter.</summary>
    private static void Slam(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        Span<Footing> feet = stackalloc Footing[2];
        FeetOf(pose, gait, ShamblerLegs, feet);
        float down = Coat.Step(StrikeLead, StrikeLead + 0.18f, t); // der Arm fällt noch weiter
        pose[Joint.Body] += new Vector3(0.24f * wind - 0.32f * hit, side * (-0.3f * wind + 0.34f * hit), side * (-0.06f * wind + 0.05f * hit));
        pose.Offset += new Vector3(0, -0.02f * wind - 0.12f * hit, 0.07f * wind - 0.27f * hit);
        StandOn(pose, gait, ShamblerLegs, feet);
        var (arm, other) = side < 0 ? (Joint.FrontLeft, Joint.FrontRight) : (Joint.FrontRight, Joint.FrontLeft);
        pose[arm] += new Vector3(2.25f * wind + (0.95f - 0.6f * down) * hit, 0, side * (0.12f * wind - 0.16f * hit));
        pose[arm + 4] += new Vector3(0.75f * wind + 0.05f * hit, 0, 0);
        pose[arm + 8] += new Vector3(0.25f * wind - 0.15f * hit, 0, 0);
        pose[other] += new Vector3(0.3f * wind - 0.55f * hit, 0, -side * 0.12f * hit);
        pose[other + 4] += new Vector3(0.5f * hit, 0, 0);
        pose[Joint.Neck] += new Vector3(-0.18f * wind + 0.22f * hit, side * (0.25f * wind - 0.28f * hit), 0);
        pose[Joint.Jaw] += new Vector3(-0.32f * weight, 0, 0);
        pose.Blink *= 1 - weight;
        HangBeard(pose);
    }

    /// <summary>Er sackt in die Knie, sinkt vornüber und läuft zu einer Pfütze auseinander, die Augen verlöschen.</summary>
    private static void Melt(AnimalPose pose, Gait gait, float p)
    {
        Span<Footing> feet = stackalloc Footing[2];
        FeetOf(pose, gait, ShamblerLegs, feet);
        float jolt = Coat.Step(0, 0.1f, p) * (1 - Coat.Step(0.1f, 0.35f, p)), sink = Coat.Step(0.05f, 0.62f, p), run = Coat.Step(0.28f, 1, p);
        pose.Offset = new Vector3(0, -0.5f * sink, 0.12f * sink);
        pose[Joint.Body] = new Vector3(0.1f * jolt - Stooped - 0.45f * sink, 0.12f * sink, 0.16f * sink);
        for (int i = 0; i < 2; i++) feet[i] = feet[i] with { At = feet[i].At + new Vector3((i == 0 ? -0.1f : 0.1f) * sink, 0, 0) };
        StandOn(pose, gait, ShamblerLegs, feet);
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.FrontLeft : Joint.FrontRight;
            // die Arme knicken ein und laufen gefaltet mit in die Pfütze, sonst ragen sie flach daraus hervor
            pose[arm] = new Vector3(Stooped + 0.25f * jolt + 0.7f * sink + 0.1f * run, 0, s * 0.45f * run);
            pose[arm + 4] = new Vector3(0.3f * jolt + 0.7f * sink + 1.5f * run, 0, 0);
        });
        pose[Joint.Neck] = new Vector3(0.75f * Stooped + 0.3f * jolt - 0.45f * sink, 0, 0.15f * sink);
        pose[Joint.Head] = new Vector3(0.1f * jolt - 0.25f * sink, 0, 0.2f * sink);
        pose[Joint.Jaw] = new Vector3(-0.55f * sink, 0, 0);
        pose.Blink = Coat.Step(0.3f, 0.65f, p);
        float flat = run * run;
        pose.Squash = new Vector3(1 + 0.7f * run, 1 - 0.93f * MathF.Min(1, 0.35f * run + 0.65f * flat), 1 + 0.7f * run);
        HangBeard(pose);
    }
}
