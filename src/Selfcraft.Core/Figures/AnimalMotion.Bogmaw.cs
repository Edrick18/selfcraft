using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Moorschlund: watschelt, sinkt zum Lauern in den Boden, schleudert die Zunge und fällt im Tod wie ein nasser Sack zusammen.</summary>
public static partial class AnimalMotion
{
    /// <summary>So weit (Blöcke) schiebt sich die Zunge aus dem Maul.</summary>
    public const float TongueOut = 2.75f;

    private static void Waddle(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float duty = RegionalDuty(gait.Kind, run), one = MathF.Sin(p * MathF.Tau), two = MathF.Cos(p * 2 * MathF.Tau), breath = (float)System.Math.Sin(time * 1.3 + seed) * (1 - pain);
        float shiver = pain * (float)System.Math.Sin(time * 37 + seed);
        pose[Joint.Body] = new Vector3(0.03f * two * run * move, 0.07f * one * move, 0.075f * one * move + 0.01f * shiver);
        pose.Offset = new Vector3(0, 0.014f * two * move + 0.006f * breath * (1 - move) - 0.09f * pain * (1 - 0.5f * move) + 0.02f * alert, 0);
        March(pose, gait, BogLegs, CrossSteps, p, duty, stride * duty * move, 0.07f + 0.04f * run, move);
        // Der Deckel hebt sich beim Atmen einen Spalt; kampfbereit steht das Maul offen
        float gape = 0.05f + 0.035f * breath + 0.05f * move * MathF.Abs(one) + 0.2f * alert * (1 + 0.15f * (float)System.Math.Sin(time * 5 + seed));
        pose[Joint.Neck] = Vector3.Zero;
        pose[Joint.Head] = new Vector3(gape * (1 - pain), 0, 0);
        pose[Joint.Jaw] = new Vector3(-0.35f * gape * (1 - pain), 0, 0);
        pose.Blink = MathF.Max(pose.Blink, 0.9f * pain);
        float wind = (float)System.Math.Sin(time * 1.1 + seed);
        pose[Joint.WingLeft] = new Vector3(0.05f * wind - 0.1f * run * move, 0, 0.06f * wind + 0.1f * one * move);
        pose[Joint.WingRight] = new Vector3(0.04f * wind - 0.1f * run * move, 0, 0.05f * (float)System.Math.Sin(time * 0.9 + seed) + 0.1f * one * move);
    }

    /// <summary>Er sinkt bis über die Beine ein, das Maul ist zu, die Stielaugen sind eingezogen: eine Bülte wie jede andere.</summary>
    private static void SinkIn(AnimalPose pose, Gait gait, float hidden)
    {
        pose[Joint.Head] = Vector3.Lerp(pose[Joint.Head], new Vector3(-0.07f, 0, 0), hidden);
        pose[Joint.Jaw] = Vector3.Lerp(pose[Joint.Jaw], new Vector3(0.05f, 0, 0), hidden);
        // Unterkiefer, Zähne und Beine verschwinden im Boden, der Deckel liegt auf wie eine Grassode
        pose.Shift(Joint.Jaw, new Vector3(0, -0.2f, 0.06f) * hidden);
        pose.Shift(Joint.Head, new Vector3(0, -0.11f, 0) * hidden);
        FigureBuilder.Both(s =>
        {
            pose.Shift(s < 0 ? Joint.FrontLeft : Joint.FrontRight, new Vector3(s * -0.1f, -0.28f, 0) * hidden);
            pose.Shift(s < 0 ? Joint.BackLeft : Joint.BackRight, new Vector3(s * -0.1f, -0.28f, 0) * hidden);
        });
        foreach (var eye in (ReadOnlySpan<Joint>)[Joint.EarLeft, Joint.EarRight, Joint.Eyes]) pose.Shift(eye, new Vector3(0, -0.36f, 0.05f) * hidden);
        pose[Joint.Body] *= 1 - 0.8f * hidden;
        pose.Blink = MathF.Max(pose.Blink, hidden);
        Lean(pose, gait, BogLegs, Vector3.Zero, new Vector3(0, -0.29f * hidden, 0));
    }

    /// <summary>Er lehnt sich zurück und reißt das Maul auf, darin sieht man die Zunge zucken; dann schießt sie hinaus und zieht sich wieder ein.</summary>
    private static void Lash(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight)
    {
        float Hit = LashLead, open = Coat.Step(0, 0.45f * Hit, t) * (1 - Coat.Step(Hit + 0.45f, LashSeconds - 0.15f, t));
        float shoot = Coat.Step(Hit - 0.11f, Hit + 0.01f, t) * (1 - Coat.Step(Hit + 0.1f, Hit + 0.5f, t));
        float quiver = wind * MathF.Sin(t * 60);
        Lean(pose, gait, BogLegs, new Vector3(0.16f * wind - 0.05f * hit, 0, 0), new Vector3(0, 0.04f * wind, 0.07f * wind - 0.08f * hit));
        pose[Joint.Head] = Vector3.Lerp(pose[Joint.Head], new Vector3(0.78f, 0, 0), open);
        pose[Joint.Jaw] = Vector3.Lerp(pose[Joint.Jaw], new Vector3(-0.2f, 0, 0), open);
        pose[Joint.Beard] = new Vector3(0.2f * shoot - pose[Joint.Body].X * shoot, 0.02f * quiver, 0);
        pose.Shift(Joint.Beard, new Vector3(0, 0, 0.04f * wind - 0.05f * MathF.Abs(quiver) - 0.5f * shoot));
        foreach (var piece in (ReadOnlySpan<Joint>)[Joint.MidLeft, Joint.MidRight, Joint.MidLeftLower]) pose.Shift(piece, new Vector3(0, 0, -(TongueOut - 0.5f) / 3 * shoot));
        pose.Blink *= 1 - weight;
        pose[Joint.WingLeft] += new Vector3(0.25f * wind - 0.3f * hit, 0, 0);
        pose[Joint.WingRight] += new Vector3(0.22f * wind - 0.34f * hit, 0, 0);
    }

    /// <summary>Tod: Das Maul klappt auf, die Luft geht hinaus, der Buckel fällt zu einem flachen Fladen zusammen.</summary>
    private static void Deflate(AnimalPose pose, Gait gait, float p)
    {
        float gasp = Coat.Step(0, 0.15f, p) * (1 - Coat.Step(0.25f, 0.6f, p)), fall = Coat.Step(0.12f, 0.75f, p), flat = Coat.Step(0.25f, 1, p);
        pose[Joint.Head] = new Vector3(0.45f * gasp + 0.05f * flat, 0.06f * fall, 0.05f * fall);
        pose[Joint.Jaw] = new Vector3(-0.1f * gasp, 0, 0);
        pose.Blink = Coat.Step(0.1f, 0.45f, p);
        pose[Joint.Body] = new Vector3(0.05f * gasp, 0, 0.03f * fall);
        pose.Offset = new Vector3(0, 0.03f * gasp - 0.03f * fall, 0);
        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < 4; i++)
            feet[i] = new Footing(gait.At(BogLegs[i].Foot) + new Vector3((i % 2 * 2 - 1) * 0.06f, 0, i < 2 ? -0.08f : 0.1f) * fall, Quaternion.Identity);
        StandOn(pose, gait, BogLegs, feet);
        pose[Joint.WingLeft] = new Vector3(-0.5f, 0, 0.7f) * fall;
        pose[Joint.WingRight] = new Vector3(0.4f, 0, -0.9f) * fall;
        pose.Squash = new Vector3(1 + 0.22f * flat, 1 - 0.66f * flat, 1 + 0.16f * flat);
    }
}
