using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Firnstelzer: stakst hoch über dem Schnee, sticht mit einem Vorderbein zu und bleibt damit stecken, wenn er danebensticht.</summary>
public static partial class AnimalMotion
{
    /// <summary>So weit (Blöcke) vor dem Leib schlägt das Bein ein.</summary>
    public const float LanceOut = 1.75f;

    private static void Teeter(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float duty = RegionalDuty(gait.Kind, run), one = MathF.Sin(p * MathF.Tau), two = MathF.Cos(p * 2 * MathF.Tau);
        float sway = (float)System.Math.Sin(time * 0.9 + seed), bob = (float)System.Math.Sin(time * 1.7 + seed * 2), cower = pain * (1 - 0.6f * move), shiver = cower * (float)System.Math.Sin(time * 39 + seed);
        float still = 1 - move;
        pose[Joint.Body] = new Vector3(-0.05f * run * move + 0.03f * bob * still + 0.09f * alert, 0.05f * one * move, 0.05f * one * move + 0.03f * sway * still);
        pose.Offset = new Vector3(0.035f * sway * still + 0.004f * shiver, 0.03f * two * move + 0.02f * bob * still - 0.05f * alert - 0.12f * cower - 0.06f * run * move, 0);
        March(pose, gait, SplayLegs, CrossSteps, p, duty, stride * duty * move, 0.32f + 0.14f * run, move);
        // Der Kopf ruckt wie bei einem Vogel und bleibt dabei waagerecht
        float jerk = ScurrierJerk(time, seed + 7, 1.1) * still * (1 - alert) * (1 - pain);
        pose[Joint.Neck] = new Vector3(-0.6f * pose[Joint.Body].X - 0.15f * alert - 0.2f * cower, 0.55f * jerk, 0);
        pose[Joint.Head] = new Vector3(-0.2f * alert - 0.25f * cower, 0.4f * jerk, 0.22f * ScurrierJerk(time, seed + 19, 1.7) * still * (1 - pain));
        pose.Blink = MathF.Max(pose.Blink, 0.9f * pain);
        float nip = 0.18f * alert * (1 + (float)System.Math.Sin(time * 11 + seed));
        pose[Joint.EarLeft] = new Vector3(0, 0, -nip);
        pose[Joint.EarRight] = new Vector3(0, 0, nip);
        pose[Joint.Tail] = new Vector3(0.05f * bob + 0.12f * alert - 0.15f * cower, -0.06f * one * move, 0);
    }

    /// <summary>Wo das Bein im Boden steckt.</summary>
    private static Footing LancePoint(Gait gait) => new(new Vector3(0.12f, gait.At(Joint.FrontRightFoot).Y, -LanceOut), Quaternion.Identity);

    /// <summary>Festgefahren: Das rechte Vorderbein steckt weit vorn im Boden, der Leib hängt tief davor und zerrt in Stößen daran.</summary>
    private static void Tug(AnimalPose pose, Gait gait, float stuck, double time, int seed)
    {
        Span<Footing> feet = stackalloc Footing[4];
        FeetOf(pose, gait, SplayLegs, feet);
        float pull = MathF.Max(0, (float)System.Math.Sin(time * 7 + seed));
        pull *= pull * pull;
        pose[Joint.Body] += new Vector3(-0.2f + 0.3f * pull, 0.12f * (float)System.Math.Sin(time * 3.5 + seed), 0.07f) * stuck;
        pose.Offset += new Vector3(0, -0.1f + 0.06f * pull, -0.22f + 0.18f * pull) * stuck;
        var point = LancePoint(gait);
        feet[1] = new Footing(Vector3.Lerp(feet[1].At, point.At, stuck), Quaternion.Slerp(feet[1].Turn, point.Turn, stuck));
        StandOn(pose, gait, SplayLegs, feet);
        pose[Joint.Head] += new Vector3(-0.2f, 0.35f * (float)System.Math.Sin(time * 3.5 + seed), 0) * stuck;
    }

    /// <summary>Er hebt das rechte Vorderbein hoch über den Kopf, lehnt sich zurück und sticht es vor sich in den Boden.</summary>
    private static void Lance(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight)
    {
        Span<Footing> feet = stackalloc Footing[4];
        FeetOf(pose, gait, SplayLegs, feet);
        float back = Coat.Step(LanceLead + 0.35f, LanceSeconds - 0.05f, t), arc = MathF.Sin(back * MathF.PI) * hit; // danach hebt er es wieder heraus
        pose[Joint.Body] += new Vector3(0.3f * wind - 0.2f * hit, 0.1f * wind, -0.1f * wind + 0.07f * hit);
        pose.Offset += new Vector3(-0.1f * wind, 0.08f * wind - 0.1f * hit, 0.22f * wind - 0.22f * hit);
        var high = new Footing(gait.At(Joint.FrontRight) + new Vector3(0.25f, 1.05f, -0.95f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.9f));
        var point = LancePoint(gait);
        var at = feet[1];
        at = new Footing(Vector3.Lerp(at.At, high.At, wind), Quaternion.Slerp(at.Turn, high.Turn, wind));
        at = new Footing(Vector3.Lerp(at.At, point.At, hit) + new Vector3(0, 0.3f * arc, 0), Quaternion.Slerp(at.Turn, point.Turn, hit));
        feet[1] = at;
        StandOn(pose, gait, SplayLegs, feet);
        pose[Joint.Head] += new Vector3(-0.15f * wind - 0.1f * hit, 0, 0);
        pose[Joint.EarLeft] += new Vector3(0, 0, -0.4f * wind);
        pose[Joint.EarRight] += new Vector3(0, 0, 0.4f * wind);
        pose[Joint.Tail] += new Vector3(-0.2f * wind + 0.35f * hit, 0, 0);
        pose.Blink *= 1 - weight;
    }

    /// <summary>Tod: Die Stelzen rutschen auseinander, der Leib fällt zwischen sie, das Eis der Beine zerbricht und liegt flach.</summary>
    private static void Shatter(AnimalPose pose, Gait gait, float p)
    {
        float fall = MathF.Pow(System.Math.Clamp((p - 0.05f) / 0.75f, 0, 1), 1.8f), limp = Coat.Step(0.25f, 0.95f, p), bump = p > 0.8f ? MathF.Sin((p - 0.8f) / 0.2f * MathF.PI) * 0.05f : 0;
        pose[Joint.Body] = new Vector3(-0.1f * fall, 0.2f * fall, 0.16f * fall);
        pose.Offset = new Vector3(0, -1.27f * fall + bump, 0);
        pose.Blink = Coat.Step(0.05f, 0.4f, p);
        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < 4; i++)
        {
            var foot = gait.At(SplayLegs[i].Foot);
            float wide = 1 + (1.55f + 0.7f * Coat.Hash(i, 3, 9)) * Coat.Step(0, 0.8f, p);
            var to = foot * new Vector3(wide, 1, wide);
            float turn = (Coat.Hash(i, 8, 2) - 0.5f) * 0.9f * limp;
            feet[i] = new Footing(Vector3.Transform(to, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn)) + new Vector3(0, 0.03f * limp, 0), Quaternion.Identity);
        }
        StandOn(pose, gait, SplayLegs, feet);
        // Das Knie bricht: Beide Teile des Beins sinken auf den Boden
        for (int i = 0; i < 4; i++)
        {
            var leg = SplayLegs[i];
            var (hip, knee, foot) = (gait.At(leg.Upper), gait.At(leg.Lower), gait.At(leg.Foot));
            var way = Vector3.Normalize((feet[i].At - hip) with { Y = 0 });
            var body = Quaternion.Inverse(pose.RotationOf(Joint.Body));
            Quaternion Along(Vector3 from, float drop) => body * Between(Vector3.Normalize(from), Vector3.Normalize(way with { Y = -drop }));
            var (up, low) = (Along(knee - hip, 0.12f), Along(foot - knee, 0.035f));
            float loose = Coat.Step(0.45f, 1, p);
            pose.Turn(leg.Upper, Quaternion.Slerp(pose.RotationOf(leg.Upper), up, loose));
            pose.Turn(leg.Lower, Quaternion.Slerp(pose.RotationOf(leg.Lower), Quaternion.Inverse(up) * low, loose));
            pose[leg.Foot] *= 1 - loose;
            pose.Shift(leg.Lower, Vector3.Normalize(knee - hip) * (0.12f * loose * Coat.Hash(i, 5, 5)));
        }
        pose[Joint.Neck] = new Vector3(-0.1f, 0.4f, 0.1f) * limp;
        pose[Joint.Tail] = new Vector3(-0.3f, -0.3f, 0) * limp;
        pose[Joint.EarLeft] = new Vector3(0.6f, 0, -0.3f) * limp;
        pose[Joint.EarRight] = new Vector3(0.5f, 0, 0.4f) * limp;

        static Quaternion Between(Vector3 a, Vector3 b)
        {
            var axis = Vector3.Cross(a, b);
            return axis.LengthSquared() < 1e-8f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(System.Math.Clamp(Vector3.Dot(a, b), -1, 1)));
        }
    }
}
