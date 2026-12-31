using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Borkenwicht: wankt auf seinen Wurzeln, erstarrt mit erhobenen Ästen zum Stumpf, drischt mit beiden Armen und fällt im Tod wie ein Baum.</summary>
public static partial class AnimalMotion
{
    private static void Lumber(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float duty = RegionalDuty(gait.Kind, run), one = MathF.Sin(p * MathF.Tau), two = MathF.Cos(p * 2 * MathF.Tau), still = 1 - move;
        float creak = (float)System.Math.Sin(time * 0.8 + seed), cower = pain * (1 - 0.5f * move), shiver = cower * (float)System.Math.Sin(time * 35 + seed);
        pose[Joint.Body] = new Vector3(-0.1f * run * move - 0.14f * cower + 0.03f * alert, 0.13f * one * move, 0.085f * one * move + 0.02f * creak * still + 0.006f * shiver);
        pose.Offset = new Vector3(0.02f * one * move, 0.02f * two * move - 0.1f * cower, 0);
        March(pose, gait, SplayLegs, CrossSteps, p, duty, stride * duty * move, 0.11f + 0.05f * run, move);
        float look = pose[Joint.Neck].Y * (1 - pain);
        pose[Joint.Neck] = new Vector3(0.05f * run * move - 0.1f * cower, 1.4f * look - 0.1f * one * move, -0.06f * one * move);
        pose[Joint.Head] = new Vector3(-0.08f * cower, 0.8f * look, 0.03f * creak * still);
        pose[Joint.Jaw] = new Vector3(-0.15f * alert * (1 + 0.4f * (float)System.Math.Sin(time * 9 + seed)), 0, 0);
        pose.Blink = MathF.Max(pose.Blink, 0.9f * pain);
        float rustle = (float)System.Math.Sin(time * 2.3 + seed) * 0.05f + 0.1f * one * move;
        pose[Joint.EarLeft] = new Vector3(-0.12f * run * move, 0, rustle);
        pose[Joint.EarRight] = new Vector3(-0.12f * run * move, 0, 0.8f * rustle);
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.MidLeft : Joint.MidRight;
            float swing = one * s * move, knead = 0.05f * (float)System.Math.Sin(time * 1.9 + s + seed) * still;
            // Kampfbereit greifen die Äste nach vorn; im Licht hält er sie vors Gesicht
            pose[arm] = new Vector3(0.45f * swing + 0.5f * alert + 0.3f * run * move + 1.1f * cower, s * (0.25f * alert + 0.7f * cower), s * (0.1f * alert + 0.35f * cower - 0.12f * run * move + knead));
            pose[arm + 2] = new Vector3(0.2f * MathF.Max(0, swing) + 0.35f * alert + 0.9f * cower, s * 0.3f * cower, s * -0.12f * alert);
            pose[arm + 4] = new Vector3(0.15f * alert + knead * 2 + 0.2f * cower, 0, 0);
        });
    }

    /// <summary>Erstarrt: Der Stamm sitzt auf dem Boden, die Beine liegen darum wie Wurzeln, die Äste ragen still nach oben, die Augen sind zu, nichts an ihm rührt sich mehr.</summary>
    private static void Freeze(AnimalPose pose, Gait gait, float hidden)
    {
        Span<Footing> feet = stackalloc Footing[4];
        FeetOf(pose, gait, SplayLegs, feet);
        foreach (var joint in (ReadOnlySpan<Joint>)[Joint.Body, Joint.Neck, Joint.Head, Joint.Jaw, Joint.EarLeft, Joint.EarRight]) pose[joint] *= 1 - hidden;
        pose.Offset = pose.Offset * (1 - hidden) + new Vector3(0, -0.36f * hidden, 0);
        for (int i = 0; i < 4; i++) feet[i] = feet[i] with { At = Vector3.Lerp(feet[i].At, gait.At(SplayLegs[i].Foot) * new Vector3(1.25f, 1, 1.25f), hidden) };
        StandOn(pose, gait, SplayLegs, feet);
        pose.Blink = MathF.Max(pose.Blink, hidden);
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.MidLeft : Joint.MidRight;
            float high = s < 0 ? 1 : 0.75f;
            pose[arm] = Vector3.Lerp(pose[arm], new Vector3(0, s * -0.2f, s * 0.75f * high), hidden);
            pose[arm + 2] = Vector3.Lerp(pose[arm + 2], new Vector3(0, 0, s * 1.75f * high), hidden);
            pose[arm + 4] = Vector3.Lerp(pose[arm + 4], new Vector3(0.1f, 0, s * -0.3f), hidden);
        });
    }

    /// <summary>Beide Äste fahren hoch über den Stumpf, er dreht sich dabei weg, dann drischt er sie vor sich herunter.</summary>
    private static void Flail(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        Lean(pose, gait, SplayLegs, new Vector3(0.24f * wind - 0.4f * hit, side * (0.3f * wind - 0.2f * hit), 0), new Vector3(0, 0.03f * wind - 0.07f * hit, 0.08f * wind - 0.16f * hit));
        pose[Joint.Neck] += new Vector3(0.06f * wind - 0.02f * hit, side * -0.2f * wind, 0);
        pose[Joint.Head] += new Vector3(0.05f * wind + 0.1f * hit, 0, 0);
        pose[Joint.Jaw] = Vector3.Lerp(pose[Joint.Jaw], new Vector3(-0.5f, 0, 0), weight * wind);
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.MidLeft : Joint.MidRight;
            float late = s == side ? 1 : 0.85f;
            pose[arm] = Vector3.Lerp(Vector3.Lerp(pose[arm], new Vector3(1.9f, s * 0.25f, s * 0.55f) * late, wind), new Vector3(0.55f, s * 1.15f, s * 0.05f), hit);
            pose[arm + 2] = Vector3.Lerp(Vector3.Lerp(pose[arm + 2], new Vector3(1.0f, 0, 0), wind), new Vector3(0.75f * late, 0, 0), hit);
            pose[arm + 4] = Vector3.Lerp(Vector3.Lerp(pose[arm + 4], new Vector3(0.5f, 0, 0), wind), new Vector3(-0.35f, 0, 0), hit);
        });
        pose.Blink *= 1 - weight;
    }

    /// <summary>Tod: Die Wurzeln lassen los, er kippt steif nach vorn, schlägt auf und federt kurz; die Äste legen sich an.</summary>
    private static void Topple(AnimalPose pose, Gait gait, float p)
    {
        float tip = MathF.Pow(System.Math.Clamp((p - 0.05f) / 0.7f, 0, 1), 2.1f), spring = p > 0.75f ? MathF.Sin((p - 0.75f) / 0.25f * MathF.PI) * 0.05f : 0, limp = Coat.Step(0.3f, 0.95f, p);
        pose[Joint.Body] = new Vector3(-MathF.PI / 2 * tip + spring, 0, 0.1f * tip);
        pose.Offset = new Vector3(0, -0.27f * tip + 0.5f * spring, 0.15f * tip);
        pose.Blink = Coat.Step(0.05f, 0.4f, p);
        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < 4; i++)
        {
            int s = i % 2 * 2 - 1;
            var foot = gait.At(SplayLegs[i].Foot);
            var lying = new Vector3(s * (0.3f + 0.12f * Coat.Hash(i, 2, 7)), i < 2 ? 0.15f : 0.34f + 0.1f * Coat.Hash(i, 4, 4), 0.74f);
            feet[i] = new Footing(Vector3.Lerp(foot, lying, Coat.Step(0.25f, 0.8f, p)), Quaternion.Slerp(Quaternion.Identity, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -1.3f), tip));
        }
        StandOn(pose, gait, SplayLegs, feet);
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.MidLeft : Joint.MidRight;
            pose[arm] = new Vector3(s < 0 ? -0.2f : -0.1f, s * 0.05f, s * (s < 0 ? 0.4f : 0.15f)) * limp;
            pose[arm + 2] = new Vector3(0.25f, 0, s * (s < 0 ? 0.9f : 0.3f)) * limp;
            pose[arm + 4] = new Vector3(0.45f, 0, 0) * limp;
        });
        pose[Joint.Jaw] = new Vector3(-0.2f * MathF.Sin(MathF.Min(1, p * 2) * MathF.PI), 0, 0);
    }
}
