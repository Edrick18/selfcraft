using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Urnenkriecher: trippelt mit der Urne auf dem Rücken, zieht alles hinein und steht als Krug da, kneift mit der großen Schere.</summary>
public static partial class AnimalMotion
{
    private static void Potter(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float duty = RegionalDuty(gait.Kind, run), one = MathF.Sin(p * MathF.Tau), two = MathF.Cos(p * 2 * MathF.Tau), still = 1 - move;
        float cower = pain * (1 - 0.6f * move), rattle = (float)System.Math.Sin(time * 33 + seed) * cower, sniff = (float)System.Math.Sin(time * 2.7 + seed);
        pose[Joint.Body] = new Vector3(0.05f * alert - 0.03f * run * move, 0.06f * one * move, 0.05f * one * move);
        pose.Offset = new Vector3(0, 0.012f * two * move - 0.07f * cower, 0);
        March(pose, gait, SplayLegs, CrossSteps, p, duty, stride * duty * move, 0.075f + 0.03f * run, move);
        // Die schwere Urne schwankt etwas später als der Leib
        pose[Joint.Tail] = new Vector3(0.03f * MathF.Cos((p * 2 - 0.2f) * MathF.Tau) * move + 0.015f * sniff * still + 0.12f * cower, 0, 0.07f * MathF.Sin((p - 0.15f) * MathF.Tau) * move + 0.02f * rattle);
        pose[Joint.Neck] = pose[Joint.Neck] * (1 - pain) + new Vector3(0.05f * alert, 0, 0);
        pose.Shift(Joint.Neck, new Vector3(0, 0, 0.11f * pain + 0.02f * MathF.Max(0, two) * move));
        pose[Joint.Head] *= 1 - pain;
        pose.Blink = MathF.Max(pose.Blink, 0.9f * pain);
        pose[Joint.Jaw] = new Vector3(0.1f * sniff - 0.2f * alert, 0, 0);
        float feel = (float)System.Math.Sin(time * 3.1 + seed * 2);
        pose[Joint.EarLeft] = new Vector3(0.18f * sniff + 0.5f * pain + 0.3f * run * move, 0.16f * feel, 0);
        pose[Joint.EarRight] = new Vector3(0.18f * feel + 0.5f * pain + 0.3f * run * move, 0.16f * sniff, 0);
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.MidLeft : Joint.MidRight;
            float bob = 0.06f * MathF.Sin((p * 2 + 0.25f * s) * MathF.Tau) * move, idle = 0.05f * (float)System.Math.Sin(time * 1.4 + s + seed) * still;
            pose[arm] = new Vector3(0.12f + bob + idle + 0.3f * alert - 0.1f * cower, s * (-0.12f * alert + 0.45f * cower), 0);
            pose[arm + 2] = new Vector3(0.1f * alert + bob, s * (0.2f * alert + 0.35f * cower), 0);
            pose[arm + 4] = new Vector3(-0.1f * alert - 0.1f, 0, s * 0.3f * alert * (float)System.Math.Sin(time * 6 + s));
        });
    }

    /// <summary>In der Urne: Sie kippt auf und steht auf ihrem Fuß, Kopf, Scheren und Beine sind darin verschwunden.</summary>
    private static void PullIn(AnimalPose pose, Gait gait, float hidden)
    {
        pose.Tuck = hidden;
        foreach (var joint in (ReadOnlySpan<Joint>)[Joint.Body, Joint.Neck, Joint.Head]) pose[joint] *= 1 - hidden;
        pose.Offset *= 1 - hidden;
        pose[Joint.Tail] = Vector3.Lerp(pose[Joint.Tail], new Vector3(AnimalFigures.UrnUpright, 0, 0), hidden);
        pose.Shift(Joint.Tail, new Vector3(0, -0.135f, -0.255f) * hidden);
        pose.Shift(Joint.Neck, Vector3.Lerp(pose.ShiftOf(Joint.Neck), new Vector3(0, -0.02f, 0.13f), hidden));
        pose.Blink = MathF.Max(pose.Blink, hidden);
        FigureBuilder.Both(s =>
        {
            pose.Shift(s < 0 ? Joint.MidLeft : Joint.MidRight, new Vector3(-0.07f * s, -0.02f, 0.14f) * hidden);
            pose.Shift(s < 0 ? Joint.FrontLeft : Joint.FrontRight, new Vector3(-0.05f * s, 0, 0.05f) * hidden);
            pose.Shift(s < 0 ? Joint.BackLeft : Joint.BackRight, new Vector3(-0.05f * s, 0, -0.03f) * hidden);
        });
    }

    /// <summary>Er hebt die große rechte Schere weit auf und zur Seite, stemmt sich hoch und schnappt damit vor sich zu; die kleine hält dagegen.</summary>
    private static void Snip(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight)
    {
        Lean(pose, gait, SplayLegs, new Vector3(0.22f * wind - 0.08f * hit, 0.18f * wind - 0.16f * hit, 0), new Vector3(0, 0.07f * wind - 0.02f * hit, 0.08f * wind - 0.2f * hit));
        pose[Joint.MidRight] = Vector3.Lerp(Vector3.Lerp(pose[Joint.MidRight], new Vector3(1.0f, -0.5f, 0.35f), wind), new Vector3(0.18f, 0.55f, 0), hit);
        pose[Joint.MidRightLower] = Vector3.Lerp(Vector3.Lerp(pose[Joint.MidRightLower], new Vector3(0.45f, -0.35f, 0), wind), new Vector3(-0.05f, -0.45f, 0), hit);
        pose[Joint.MidRightFoot] = Vector3.Lerp(Vector3.Lerp(pose[Joint.MidRightFoot], new Vector3(0.35f, 0, 0.7f), wind), new Vector3(0, 0.2f, 1.45f), hit);
        pose[Joint.MidLeft] += new Vector3(0.4f * wind + 0.1f * hit, 0.25f * hit, 0);
        pose[Joint.Tail] += new Vector3(-0.14f * wind + 0.1f * hit, 0, 0.05f * hit);
        pose[Joint.Neck] += new Vector3(-0.05f * wind, 0, 0);
        pose[Joint.EarLeft] += new Vector3(0.4f * weight, 0, 0);
        pose[Joint.EarRight] += new Vector3(0.4f * weight, 0, 0);
        pose.Blink *= 1 - weight;
    }

    /// <summary>Tod: Die Beine geben nach, die Urne rutscht vom Rücken, kippt zur Seite und rollt aus; die Scheren fallen auf.</summary>
    private static void Spill(AnimalPose pose, Gait gait, float p)
    {
        float sag = Coat.Step(0, 0.4f, p), slip = Coat.Step(0.15f, 0.7f, p), hop = MathF.Sin(slip * MathF.PI), limp = Coat.Step(0.25f, 0.9f, p), rock = p > 0.7f ? MathF.Sin((p - 0.7f) / 0.3f * MathF.Tau) * (1 - p) * 0.3f : 0;
        pose[Joint.Body] = new Vector3(0, 0, 0.05f * sag);
        pose.Offset = new Vector3(0, -0.2f * sag, 0);
        pose.Blink = Coat.Step(0.1f, 0.5f, p);
        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < 4; i++) feet[i] = new Footing(gait.At(SplayLegs[i].Foot) + new Vector3((i % 2 * 2 - 1) * 0.13f, 0, i < 2 ? -0.05f : 0.06f) * sag, Quaternion.Identity);
        StandOn(pose, gait, SplayLegs, feet);
        // Liegend: die Achse der Urne flach, die Öffnung zeigt schräg nach vorn
        pose[Joint.Tail] = new Vector3(-0.62f * slip, 0.7f * slip, (0.5f + rock) * slip);
        pose.Shift(Joint.Tail, new Vector3(0.46f, -0.04f, 0.24f) * slip + new Vector3(0, 0.07f * hop, 0));
        pose[Joint.Neck] = new Vector3(-0.12f, -0.3f, 0.12f) * limp;
        pose[Joint.Head] = new Vector3(-0.05f, -0.2f, 0) * limp;
        pose[Joint.EarLeft] = new Vector3(-0.45f, 0.4f, 0) * limp;
        pose[Joint.EarRight] = new Vector3(-0.4f, -0.5f, 0) * limp;
        FigureBuilder.Both(s =>
        {
            var arm = s < 0 ? Joint.MidLeft : Joint.MidRight;
            pose[arm] = new Vector3(0.02f, -s * 0.35f, -s * 0.25f) * limp;
            pose[arm + 2] = new Vector3(0, -s * 0.3f, 0) * limp;
            pose[arm + 4] = new Vector3(0, -s * 0.2f, s * 0.2f) * limp;
        });
    }
}
