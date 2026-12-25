using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Dornspucker: stakst wiegend auf vier Wurzeln, bläht vor dem Schuss den Balg auf und welkt, wenn er stirbt.</summary>
public static partial class AnimalMotion
{
    private const float WitherSeconds = 0.9f;

    /// <summary>Der Dorn im Maul und der Kern des Balgs: Gelenke, die sonst das mittlere Beinpaar des Klüftlings bewegen.</summary>
    internal const Joint SpitterThorn = Joint.MidLeftFoot, SpitterCore = Joint.MidRightFoot;

    /// <summary>Die sechs Hüllblätter des Balgs und wohin jedes zeigt: vorn, Seite, hinten, je links und rechts.</summary>
    internal static readonly (Joint Joint, Vector3 Way)[] SpitterHusks =
    [
        SpitterHusk(Joint.MidLeft, -30), SpitterHusk(Joint.MidRight, 30), SpitterHusk(Joint.WingLeft, -88), SpitterHusk(Joint.WingRight, 88),
        SpitterHusk(Joint.MidLeftLower, -138), SpitterHusk(Joint.MidRightLower, 138),
    ];

    private static (Joint, Vector3) SpitterHusk(Joint joint, float degrees) => (joint, new Vector3(MathF.Sin(degrees * MathF.PI / 180), 0, -MathF.Cos(degrees * MathF.PI / 180)));

    private static readonly Stilt[] SpitterLegs =
    [
        new(Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot, true), new(Joint.FrontRight, Joint.FrontRightLower, Joint.FrontRightFoot, true),
        new(Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, true), new(Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot, true),
    ];

    /// <summary>So lange steht ein Fuß des Dornspuckers am Boden (Anteil eines Umlaufs): Im Gehen tragen immer drei, in Eile zwei über Kreuz.</summary>
    public static float SpitterDuty(float run) => 0.78f - 0.24f * SpitterHaste(run);

    /// <summary>0 im Gehen, 1 in seinem schnellsten Lauf (3,2 Blöcke/s, dort ist <see cref="Run"/> erst bei 0,2).</summary>
    private static float SpitterHaste(float run) => MathF.Min(1, run / 0.216f);

    /// <summary>
    /// Bläht den Balg um <paramref name="by"/> weiter auf (negativ: Er fällt zusammen); 0 ist die Ruhe, 1 prall. Die Hüllblätter weichen nach
    /// außen, dazwischen schimmert die Haut.
    /// </summary>
    private static void SpitterSwell(AnimalPose pose, float by)
    {
        foreach (var (joint, way) in SpitterHusks)
        {
            pose.Shift(joint, pose.ShiftOf(joint) + (way * 0.13f + new Vector3(0, 0.02f, 0)) * by);
            pose.Turn(joint, pose.RotationOf(joint) * Quaternion.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, way), 0.07f * by));
        }
    }

    /// <summary>
    /// Stakst Wurzel für Wurzel, der Strunk wiegt sich über den stehenden Beinen, der Kopf hält dagegen, die Ranken schwingen nach. Kampfbereit
    /// (<paramref name="alert"/>) ist der Balg halb gefüllt, das Maul offen und auf das Ziel gerichtet. Im Licht (<paramref name="pain"/>) zieht er
    /// sich zusammen, duckt den Kopf auf den Balg und schließt die Seitenblätter wie eine Blüte vor den Augen.
    /// </summary>
    private static void Sway(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        alert *= 1 - pain;
        float haste = SpitterHaste(run), duty = SpitterDuty(run), way = stride * duty * move, calm = 1 - pain;
        float Wave(double speed, double late = 0) => (float)System.Math.Sin(time * speed + seed - late);
        float one = MathF.Sin(p * MathF.Tau), late = MathF.Sin(p * MathF.Tau - 0.9f), two = MathF.Cos(p * 2 * MathF.Tau), shiver = 0.012f * pain * Wave(41);
        float cower = pain * (1 - 0.6f * move), idle = (1 - move) * calm;
        float lean = -0.05f * move - 0.13f * haste * move + 0.02f * idle * Wave(0.7) + 0.05f * alert - 0.1f * cower, tip = 0.055f * one * move + 0.035f * idle * Wave(0.9);
        pose[Joint.Body] = new Vector3(lean, 0.05f * late * move + shiver, tip);
        pose.Offset = new Vector3(0.02f * one * move, -0.015f * move + 0.012f * two * move - 0.12f * cower + 0.02f * alert, 0.02f * cower);

        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < SpitterLegs.Length; i++)
        {
            // Gehen: hinten links, vorn links, hinten rechts, vorn rechts; in Eile über Kreuz
            var (walk, trot) = i switch { 0 => (0.25f, 0.5f), 1 => (0.75f, 1f), 2 => (0f, 0f), _ => (0.5f, 0.5f) };
            var (up, back) = Pace(p - Lerp(walk, trot, haste), duty);
            feet[i] = new Footing(gait.At(SpitterLegs[i].Foot) + new Vector3(0, up * (0.12f + 0.05f * haste) * move, back * way / 2), Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.35f * up * move));
        }
        StandOn(pose, gait, SpitterLegs, feet);

        SpitterSwell(pose, 0.07f * Wave(1.6) * calm + 0.5f * alert + 0.05f * alert * Wave(5) - 0.32f * pain + 0.05f * two * move);
        // Der Strunk biegt sich gegen das Wiegen, der Kopf bleibt gerade
        pose[Joint.Neck] = pose[Joint.Neck] * calm + new Vector3(-0.6f * lean + 0.04f * two * move + 0.05f * alert - 0.42f * cower, -0.05f * late * move, -0.7f * tip);
        pose[Joint.Head] = pose[Joint.Head] * calm + new Vector3(-0.4f * lean - 0.04f * two * move - 0.05f * alert - 0.12f * cower - 0.12f * pain, shiver, -0.3f * tip);
        pose[Joint.Jaw] = pose[Joint.Jaw] * calm + new Vector3(-0.04f - 0.03f * Wave(1.6) * calm - 0.16f * alert + 0.16f * pain, 0, 0);
        float open = 0.03f * Wave(1.6, 0.4) * calm + 0.2f * alert;
        // Eines der Seitenblätter schließt sich über dem anderen
        (float left, float right) = (seed & 1) == 0 ? (1.5f, 1.32f) : (1.32f, 1.5f);
        pose[Joint.EarLeft] = pose[Joint.EarLeft] * (0.3f * calm) + new Vector3(0, open - left * pain, 0);
        pose[Joint.EarRight] = pose[Joint.EarRight] * (0.3f * calm) - new Vector3(0, open - right * pain, 0);
        pose.Shift(Joint.EarLeft, new Vector3(-0.02f, 0.03f, -0.19f) * pain);
        pose.Shift(Joint.EarRight, new Vector3(0.02f, 0.03f, -0.19f) * pain);
        pose.Shift(SpitterThorn, new Vector3(0, 0, 0.2f * pain)); // eingezogen, damit die Blätter davor schließen
        pose.Blink = MathF.Max(pose.Blink, 0.8f * pain);

        pose[Joint.Tail] = new Vector3(-0.5f * lean + 0.05f * idle * Wave(1.1, 1) + 0.12f * haste * move + 0.3f * cower, 0, -0.12f * late * move - 0.07f * idle * Wave(0.9, 0.9));
        pose[Joint.TailTip] = new Vector3(0.1f * haste * move, 0, 0.16f * MathF.Sin(p * MathF.Tau - 1.8f) * move + 0.1f * idle * Wave(0.9, 1.8));
        HangBeard(pose);
    }

    /// <summary>
    /// Er lehnt sich zurück, der Balg schwillt an, bis man die Haut darunter leuchten sieht, die Hüllblätter am Maul gehen weit auf. Dann schnellt der
    /// Kopf vor, der Balg fällt zusammen, und der Dorn ist weg; ein neuer schiebt sich nach. Die Füße stehen fest.
    /// </summary>
    private static void Spit(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        const float Shot = SpitLead;
        // Der Kopf hält sich länger zurück als der Rumpf und schnellt in einer Zehntelsekunde vor
        float draw = Coat.Step(0.04f, 0.4f, t) * (1 - Coat.Step(Shot - 0.12f, Shot, t)), snap = Coat.Step(Shot - 0.12f, Shot, t) * (1 - Coat.Step(Shot + 0.12f, SpitSeconds - 0.08f, t));
        float full = Coat.Step(0, 0.46f, t) * (1 - Coat.Step(Shot - 0.07f, Shot + 0.07f, t)), slack = Coat.Step(Shot - 0.07f, Shot + 0.07f, t) * (1 - Coat.Step(Shot + 0.2f, SpitSeconds - 0.05f, t));
        float open = Coat.Step(0.08f, 0.42f, t) * (1 - Coat.Step(Shot + 0.08f, Shot + 0.5f, t)), empty = Coat.Step(Shot - 0.02f, Shot + 0.04f, t) * (1 - Coat.Step(Shot + 0.25f, SpitSeconds - 0.06f, t));
        float quake = 0.02f * full * MathF.Sin(t * 55); // unter Druck zittert er

        Span<Footing> feet = stackalloc Footing[4];
        FeetOf(pose, gait, SpitterLegs, feet);
        pose[Joint.Body] += new Vector3(0.2f * wind - 0.2f * hit, 0.05f * side * (wind - hit), quake);
        pose.Offset += new Vector3(0, -0.05f * wind - 0.02f * hit, 0.08f * wind - 0.13f * hit);
        StandOn(pose, gait, SpitterLegs, feet);

        SpitterSwell(pose, 0.75f * full - 0.95f * slack);
        pose[Joint.Neck] += new Vector3(0.34f * draw - 0.3f * snap, 0, 0);
        pose.Shift(Joint.Neck, pose.ShiftOf(Joint.Neck) + new Vector3(0, 0.03f, 0.03f) * draw + new Vector3(0, 0.1f, -0.09f) * snap);
        pose[Joint.Head] += new Vector3(-0.42f * draw + 0.46f * snap, 0, -quake);
        pose[Joint.Jaw] += new Vector3(-0.5f * open, 0, 0);
        pose[Joint.EarLeft] += new Vector3(0, 0.42f * open, 0);
        pose[Joint.EarRight] += new Vector3(0, -0.42f * open, 0);
        pose.Shift(SpitterThorn, pose.ShiftOf(SpitterThorn) + new Vector3(0, 0, 0.05f * draw + 0.27f * empty));
        pose[Joint.Tail] += new Vector3(-0.25f * wind + 0.4f * hit, 0, 0);
        pose.Blink *= 1 - weight;
        HangBeard(pose);
    }

    /// <summary>Kippt das Knie eines Beins um die Linie von der Hüfte zum Fuß (Rad); der Fuß bleibt, wo er ist, und behält seine Drehung.</summary>
    private static void SpitterKnee(AnimalPose pose, Gait gait, in Stilt leg, Vector3 foot, float angle)
    {
        var trunk = gait.At(Joint.Body);
        var way = trunk + Vector3.Transform(foot - pose.Offset - trunk, Quaternion.Inverse(pose.RotationOf(Joint.Body))) - gait.At(leg.Upper);
        var (upper, lower) = (pose.RotationOf(leg.Upper), pose.RotationOf(leg.Lower));
        var (tipped, stood) = (Quaternion.CreateFromAxisAngle(Vector3.Normalize(way), angle) * upper, upper * lower * pose.RotationOf(leg.Foot));
        pose.Turn(leg.Upper, tipped);
        pose.Turn(leg.Foot, Quaternion.Inverse(tipped * lower) * stood);
    }

    /// <summary>
    /// Er welkt: Der Balg fällt ein, die Beine knicken weg, der Strunk sinkt auf den Boden. Die Hüllblätter klappen wie eine verblühte Blume nach
    /// außen, obenauf bleibt der schlaffe Kopf liegen.
    /// </summary>
    private static void Wither(AnimalPose pose, Gait gait, float p)
    {
        float jolt = Coat.Step(0, 0.1f, p) * (1 - Coat.Step(0.1f, 0.3f, p)), sink = 0.3f * Coat.Step(0.08f, 0.35f, p) + 0.7f * Coat.Step(0.2f, 0.62f, p);
        float limp = Coat.Step(0.2f, 0.72f, p), bloom = Coat.Step(0.28f, 0.85f, p), droop = Coat.Step(0.12f, 0.7f, p), flat = Coat.Step(0.4f, 1, p);
        const float Down = 0.25f;
        pose.Blink = Coat.Step(0.15f, 0.5f, p);
        pose[Joint.Body] = new Vector3(0.12f * jolt, 0.1f * sink, 0.08f * sink * (1 - limp));
        pose.Offset = new Vector3(0, 0.02f * jolt - Down * sink, 0);

        // Die Füße rutschen am Boden nach außen weg, die Knie kippen zur Seite, bis die Wurzeln flach liegen
        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < SpitterLegs.Length; i++)
        {
            var (hip, foot) = (gait.At(SpitterLegs[i].Upper), gait.At(SpitterLegs[i].Foot));
            feet[i] = new Footing(foot + ((foot - hip) with { Y = 0 }) * ((0.35f + 0.25f * Coat.Hash(i, 4, 2)) * limp) + new Vector3(0, 0.055f * limp, 0), Quaternion.Identity);
        }
        StandOn(pose, gait, SpitterLegs, feet);
        for (int i = 0; i < SpitterLegs.Length; i++) SpitterKnee(pose, gait, SpitterLegs[i], feet[i].At, (i is 0 or 3 ? 1.4f : -1.4f) * limp);

        // Balg: fällt ein, dann kippen die Blätter eins nach dem anderen nach außen
        SpitterSwell(pose, 0.35f * jolt - 0.5f * Coat.Step(0.08f, 0.35f, p) * (1 - bloom));
        for (int i = 0; i < SpitterHusks.Length; i++)
        {
            var (joint, way) = SpitterHusks[i];
            float vary = Coat.Hash(i, 9, 4), fold = Coat.Step(0.24f + 0.12f * vary, 0.74f + 0.14f * vary, p);
            pose.Shift(joint, pose.ShiftOf(joint) + way * (0.03f + 0.08f * vary) * fold);
            pose.Turn(joint, pose.RotationOf(joint) * Quaternion.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, way), (1.3f + 0.2f * vary) * fold));
        }
        pose.Shift(SpitterCore, new Vector3(0, -0.3f * bloom, 0));
        pose[Joint.Neck] = new Vector3(0.15f * jolt - 1.15f * droop, 0.35f * droop, 0.2f * droop);
        pose[Joint.Head] = new Vector3(0.1f * jolt + 0.75f * droop, 0.2f * droop, 0.3f * droop);
        pose[Joint.Jaw] = new Vector3(-0.35f * droop, 0, 0);
        pose[Joint.EarLeft] = new Vector3(0, 0.3f * droop, 0);
        pose[Joint.EarRight] = new Vector3(0, -0.5f * droop, 0);
        pose[Joint.Tail] = new Vector3(0.5f * droop, 0, 0);
        pose.Squash = new Vector3(1 + 0.12f * flat, 1 - 0.6f * flat, 1 + 0.12f * flat);
        HangBeard(pose);
    }
}
