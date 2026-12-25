using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Huscher: trippelt geduckt auf zwei Beinen, rennt in flachen Sätzen, schnellt zum Biss vor und zerstiebt, wenn er stirbt.</summary>
public static partial class AnimalMotion
{
    /// <summary>So schnell fällt er in sich zusammen.</summary>
    private const float ScatterSeconds = 0.5f;

    /// <summary>Von der Krallenspitze, auf der er steht, zur Ferse, an der das Bein endet: Um die Spitze rollt der Fuß ab.</summary>
    public static readonly Vector3 ScurrierHock = new(0, 0.12f, 0.22f);

    /// <summary>So tief hängt der Leib immer zwischen den Beinen (Blöcke unter der gestreckten Figur).</summary>
    private const float ScurrierCrouch = 0.035f;

    /// <summary>So lange steht ein Fuß des Huschers am Boden (Anteil eines Umlaufs).</summary>
    public static float ScurrierDuty(float run) => 0.55f - 0.3f * run;

    private static readonly Stilt[] ScurrierLegs =
        [new(Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, false), new(Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot, false)];

    private static readonly Stilt[] ScurrierArms =
        [new(Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot, false), new(Joint.FrontRight, Joint.FrontRightLower, Joint.FrontRightFoot, false)];

    /// <summary>Fuß mit der Krallenspitze in <paramref name="toe"/>, um sie gedreht: negativ hebt die Ferse.</summary>
    private static Footing ScurrierFoot(Vector3 toe, Quaternion turn) => new(toe + Vector3.Transform(ScurrierHock, turn), turn);

    private static Vector3 ScurrierToe(in Footing foot) => foot.At - Vector3.Transform(ScurrierHock, foot.Turn);

    private static Quaternion ScurrierHeel(float angle) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);

    /// <summary>
    /// Weg der Krallenspitze über einen Umlauf (Höhe und Z gegen ihren Platz) und Neigung des Fußes: am Boden gleichmäßig nach hinten, dabei
    /// hebt sich die Ferse, dann streckt sich das Bein nach hinten aus und zieht unter dem Bauch wieder vor.
    /// </summary>
    private static (float Up, float Back, float Heel) ScurrierStep(float p, float duty, float way, float run)
    {
        p -= MathF.Floor(p);
        float leave = 0.35f + 0.3f * run;
        if (p < duty)
        {
            float s = p / duty;
            return (0, way * (s - 0.5f), -0.15f * (1 - Coat.Step(0, 0.3f, s)) - leave * Coat.Step(0.3f, 1, s));
        }
        float t = (p - duty) / (1 - duty), kick = 28.9f * t * t * MathF.Pow(1 - t, 3); // am größten bei 0,4
        float drag = way / duty * (1 - duty) * t * (1 - t) * (1 - 2 * t); // setzt mit dem Tempo des Bodens auf und hebt so ab
        return ((0.034f + 0.05f * run) * MathF.Sin(t * MathF.PI), way * (0.5f - t * t * (3 - 2 * t)) + drag + 0.42f * run * kick,
            -leave + (leave - 0.15f) * Coat.Step(0, 0.6f, t) - (0.12f + 1.05f * run) * kick * kick);
    }

    /// <summary>Zufällige Richtung −1 bis 1, die er eine Weile hält und dann ruckartig wechselt (alle <paramref name="every"/> Sekunden).</summary>
    private static float ScurrierJerk(double time, int seed, double every, float snap = 0.12f)
    {
        double t = time / every + seed * 0.37;
        long k = (long)System.Math.Floor(t);
        float From(long i) => 2 * Coat.Hash((int)(i & 0xFFFFFF), seed, (int)(every * 100)) - 1;
        return Lerp(From(k - 1), From(k), Coat.Step(0, snap, (float)(t - k)));
    }

    /// <summary>Wo ein Punkt des Kopfs in dieser Haltung ist.</summary>
    private static Vector3 ScurrierHead(AnimalPose pose, Gait gait, Vector3 at)
    {
        foreach (var joint in (ReadOnlySpan<Joint>)[Joint.Head, Joint.Neck, Joint.Body])
            at = gait.At(joint) + pose.ShiftOf(joint) + Vector3.Transform(at - gait.At(joint), pose.RotationOf(joint));
        return at + pose.Offset;
    }

    /// <summary>
    /// Im Gehen schnelle kleine Schritte, tief geduckt; im Rennen kommen beide Hinterbeine fast zugleich auf und werfen ihn in einen langen, flachen
    /// Satz. Der Kopf hält dabei Richtung und Höhe, Schwanz und Lauscher schwingen nach. Stehend ruckt er mit Kopf und Leib und knetet die
    /// Krallen; kampfbereit (<paramref name="alert"/>) kauert er mit angelegten Lauschern und offenem Maul. Quält ihn das Licht (<paramref name="pain"/>),
    /// kauert er sich klein zusammen, dreht den Kopf weg und hält die Ärmchen vor die Augen.
    /// </summary>
    private static void Scurry(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        alert *= 1 - pain;
        float duty = ScurrierDuty(run), way = stride * duty * move, lag = 0.5f - 0.36f * run, leap = run * move, trip = (1 - run) * move;
        float calm = (1 - move) * (1 - alert) * (1 - pain), cower = pain * (1 - 0.75f * move), side = (seed & 1) * 2 - 1;
        float off = duty + lag, fly = Hill(p, off - 0.12f, 1.02f), press = Hill(p, -0.05f, off); // beide Füße weg vom Boden; wieder gelandet
        float one = MathF.Sin(p * MathF.Tau), two = MathF.Cos((p - duty / 2) * 2 * MathF.Tau), shiver = cower * (float)System.Math.Sin(time * 47 + seed);
        float twitch = ScurrierJerk(time, seed + 11, 0.83) * calm, dip = (0.5f + 0.5f * ScurrierJerk(time, seed + 5, 1.27, 0.1f)) * calm;

        // Rumpf: beim Abstoßen hebt sich die Brust, im Flug kippt sie nach vorn
        float tilt = leap * (0.17f * MathF.Cos((p - off + 0.04f) * MathF.Tau) - 0.03f) - 0.05f * trip - 0.1f * alert - 0.05f * dip - 0.16f * cower;
        float yaw = 0.07f * one * trip + 0.1f * twitch + 0.12f * side * cower;
        float lift = leap * (0.085f * fly - 0.045f * press) + trip * (0.007f * two - 0.02f) - 0.06f * alert - 0.03f * dip - pain * Lerp(0.09f, 0.02f, move) - ScurrierCrouch * (1 - 0.7f * leap);
        pose[Joint.Body] = new Vector3(tilt, yaw, 0.05f * one * trip + 0.04f * twitch);
        pose.Offset = new Vector3(0.012f * twitch + 0.002f * shiver, lift, -0.02f * dip - 0.03f * alert - 0.035f * cower);

        Span<Footing> feet = stackalloc Footing[2];
        for (int i = 0; i < 2; i++)
        {
            var (up, back, heel) = ScurrierStep(p - i * lag, duty, way, run);
            var toe = gait.At(ScurrierLegs[i].Foot) - ScurrierHock + new Vector3(0, up * move, back + (0.07f * leap - 0.035f * trip));
            feet[i] = ScurrierFoot(toe, ScurrierHeel(heel * move));
        }
        StandOn(pose, gait, ScurrierLegs, feet);

        // Der Kopf gleicht aus, was der Rumpf tut, und bleibt auf das Ziel gerichtet
        float glance = ScurrierJerk(time, seed, 0.71) * calm, cock = ScurrierJerk(time, seed + 3, 1.13) * calm;
        pose.Shift(Joint.Neck, new Vector3(0, -0.6f * (lift + 0.3f * ScurrierCrouch + 0.21f * tilt) * leap, 0) + new Vector3(0, 0.01f, 0.055f) * cower + new Vector3(0, 0, -0.02f) * leap);
        pose[Joint.Neck] = new Vector3(-0.6f * tilt + 0.1f * dip + 0.05f * alert - 0.12f * cower, -yaw + 0.42f * glance + 0.34f * side * cower, 0);
        pose[Joint.Head] = new Vector3(-0.4f * tilt + 0.06f * alert - 0.02f * cower, 0.4f * glance + 0.24f * side * cower, 0.2f * cock - 0.16f * side * cower);
        pose.Blink = MathF.Max(pose.Blink, 0.85f * pain);
        float gape = 0.24f * alert * (1 + 0.2f * (float)System.Math.Sin(time * 17 + seed)) + 0.1f * leap + 0.05f * calm * MathF.Max(0, cock);
        pose[Joint.Jaw] = new Vector3(-gape * (1 - pain), 0, 0);

        // Lauscher: stehend drehen sie sich einzeln, im Lauf und in Gefahr liegen sie an
        float laid = 0.8f * alert + leap * (0.95f + 0.22f * MathF.Cos((p - off - 0.12f) * MathF.Tau)) + trip * (0.25f + 0.1f * two) + 1.15f * pain * (1 - 0.3f * move);
        FigureBuilder.Both(s =>
        {
            var ear = s < 0 ? Joint.EarLeft : Joint.EarRight;
            float own = ScurrierJerk(time, seed + 17 + s, 0.93, 0.08f) * calm;
            pose[ear] += new Vector3(laid + 0.16f * own, -s * 0.3f * own, -s * 0.1f * cower);
            // Hautfetzen flattern im Lauf hoch, im Kauern liegen sie an
            var rag = s < 0 ? Joint.WingLeft : Joint.WingRight;
            float flap = leap * (0.35f + 0.3f * MathF.Cos((p - off - 0.2f) * MathF.Tau + 0.5f * s)) + trip * 0.12f * (1 + MathF.Sin((p * 2 + 0.1f * s) * MathF.Tau)) + 0.02f * (float)System.Math.Sin(time * 2.6 + s);
            pose[rag] = new Vector3(-0.12f * leap, 0, s * flap);

            // Ärmchen: angezogen; im Satz greifen sie nach vorn, stehend kneten die Krallen
            var arm = s < 0 ? Joint.FrontLeft : Joint.FrontRight;
            float knead = 0.16f * calm * (float)System.Math.Sin(time * 11 + s * 1.3 + seed) * Coat.Step(-0.2f, 0.3f, ScurrierJerk(time, seed + 23, 1.7));
            pose[arm] = new Vector3(leap * (0.25f - 0.55f * MathF.Cos((p - off + 0.2f) * MathF.Tau)) + 0.16f * s * one * trip + knead - 0.25f * alert, 0, 0);
            pose[arm + 4] = new Vector3(0.3f * leap - 0.5f * knead + 0.4f * alert, 0, 0);
            pose[arm + 8] = new Vector3(-0.25f * leap + 0.15f * alert + knead, 0, 0);
        });
        if (pain > 0)
        {
            // Krallen über beide Augen; die Schultern gleiten dafür vor
            float guard = pain * (1 - 0.6f * move);
            Span<Footing> hands = stackalloc Footing[2];
            FeetOf(pose, gait, ScurrierArms, hands);
            var body = pose.RotationOf(Joint.Body);
            for (int i = 0; i < 2; i++)
            {
                int s = i * 2 - 1;
                var slide = new Vector3(0.022f * s, 0.035f, -0.045f) * guard;
                var at = ScurrierHead(pose, gait, new Vector3(0.126f * s, 0.382f, -0.405f)) + new Vector3(0, 0.002f * shiver, 0) - Vector3.Transform(slide, body);
                var turn = body * Quaternion.CreateFromYawPitchRoll(0.3f * s, 1.5f, 0);
                hands[i] = new Footing(Vector3.Lerp(hands[i].At, at, guard), Quaternion.Slerp(hands[i].Turn, turn, guard));
                pose.Shift(ScurrierArms[i].Upper, slide);
            }
            StandOn(pose, gait, ScurrierArms, hands);
        }

        // Schwanz: Gegengewicht, die Spitze kommt später nach; im Licht legt er ihn um sich
        float whip = ScurrierJerk(time, seed + 29, 0.97, 0.2f) * calm;
        pose[Joint.Tail] = new Vector3(-0.7f * tilt + leap * (0.12f + 0.2f * MathF.Cos((p - off - 0.1f) * MathF.Tau)) + 0.1f * alert + 0.3f * cower,
            pose[Joint.Tail].Y * calm - yaw - 0.3f * one * trip + 0.35f * whip + 0.75f * side * cower, 0);
        pose[Joint.TailTip] = new Vector3(leap * 0.3f * MathF.Cos((p - off - 0.28f) * MathF.Tau) - 0.2f * alert + 0.25f * cower,
            pose[Joint.TailTip].Y * calm - 0.35f * MathF.Sin((p - 0.14f) * MathF.Tau) * trip + 0.45f * ScurrierJerk(time - 0.07, seed + 29, 0.97, 0.3f) * calm + 0.95f * side * cower, 0);
    }

    /// <summary>
    /// Biss: Er kauert sich tief zurück, das Maul klappt auf, dann schnellt er flach vor, dabei heben die Füße kurz ab. Das Maul schlägt zu,
    /// ein Riss zur Seite, und schon ist er wieder zurück, früher als <paramref name="hit"/> ausklingt.
    /// </summary>
    private static void Pounce(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        Span<Footing> feet = stackalloc Footing[2];
        FeetOf(pose, gait, ScurrierLegs, feet);
        float dart = hit * (1 - Coat.Step(StrikeLead + 0.04f, StrikeLead + 0.27f, t)); // so weit ist er vorn
        float shy = Coat.Step(StrikeLead + 0.05f, StrikeLead + 0.25f, t) * (1 - Coat.Step(StrikeLead + 0.28f, StrikeSeconds - 0.08f, t)); // duckt sich danach zurück
        float hop = Hill(t, 0.65f * StrikeLead, StrikeLead + 0.17f) * (t < StrikeLead + 0.17f ? 1 : 0);
        float open = Coat.Step(0.2f * StrikeLead, 0.75f * StrikeLead, t) * (1 - Coat.Step(0.85f * StrikeLead, StrikeLead + 0.01f, t));
        float rip = MathF.Sin((t - StrikeLead) * 42) * Coat.Step(StrikeLead, StrikeLead + 0.03f, t) * (1 - Coat.Step(StrikeLead + 0.1f, StrikeLead + 0.26f, t));

        pose[Joint.Body] += new Vector3(-0.03f * wind + 0.2f * dart - 0.05f * shy, 0.05f * side * (wind - dart), 0);
        pose.Offset += new Vector3(0, -0.03f * wind + 0.05f * dart + 0.02f * hop - 0.02f * shy, 0.06f * wind - 0.34f * dart + 0.05f * shy);
        for (int i = 0; i < 2; i++)
        {
            var toe = ScurrierToe(feet[i]);
            float down = 1 - Coat.Step(0, 0.05f, toe.Y); // ein Fuß, der gerade vorschwingt, macht nicht mit
            toe += new Vector3(0, 0.06f, 0.28f) * (hop * down);
            feet[i] = ScurrierFoot(toe, ScurrierHeel((-0.7f * dart - 0.7f * hop) * down) * feet[i].Turn);
        }
        StandOn(pose, gait, ScurrierLegs, feet);

        pose.Shift(Joint.Neck, pose.ShiftOf(Joint.Neck) + new Vector3(0, 0.01f * wind, 0.03f * wind - 0.05f * dart));
        pose[Joint.Neck] += new Vector3(0.2f * wind - 0.14f * dart + 0.05f * shy, 0.12f * side * rip, 0);
        pose[Joint.Head] += new Vector3(0.42f * open - 0.1f * dart * (1 - open), 0.2f * side * rip, 0.3f * side * rip);
        pose[Joint.Jaw] = new Vector3(Lerp(pose[Joint.Jaw].X, 0.03f, weight * (1 - open) * MathF.Max(dart, 0.8f * shy)) - 0.8f * open, 0, 0);
        FigureBuilder.Both(s =>
        {
            var (arm, ear) = s < 0 ? (Joint.FrontLeft, Joint.EarLeft) : (Joint.FrontRight, Joint.EarRight);
            pose[arm] += new Vector3(-0.35f * wind + 0.95f * dart, 0, 0);
            pose[arm + 4] += new Vector3(0.45f * wind - 0.25f * dart, 0, 0);
            pose[arm + 8] += new Vector3(0.25f * wind - 0.4f * dart, 0, 0);
            pose[ear] += new Vector3(0.35f * dart + 0.15f * wind, 0, 0);
            pose[s < 0 ? Joint.WingLeft : Joint.WingRight] += new Vector3(-0.2f * dart, 0, s * (0.5f * dart + 0.25f * shy));
        });
        pose[Joint.Tail] += new Vector3(-0.25f * wind + 0.2f * dart, 0.3f * side * rip, 0);
        pose[Joint.TailTip] += new Vector3(-0.4f * wind + 0.3f * dart, 0, 0);
        pose.Blink *= 1 - weight;
    }

    /// <summary>
    /// Er fällt in sich zusammen: Die Beine geben nach, der Leib schlägt auf und zerstiebt. Kopf, Glieder, Lauscher und Hautfetzen springen ein Stück
    /// auseinander und bleiben als flaches Häufchen liegen, die Augen verlöschen.
    /// </summary>
    private static void Scatter(AnimalPose pose, Gait gait, float p)
    {
        float drop = MathF.Pow(System.Math.Clamp(p / 0.42f, 0, 1), 2), burst = Coat.Step(0.22f, 0.92f, p), arc = MathF.Sin(burst * MathF.PI), limp = Coat.Step(0.1f, 0.6f, p);
        pose[Joint.Body] = new Vector3(-0.06f * drop, 0.1f * drop, 0.07f * drop);
        pose.Offset = new Vector3(0, -ScurrierCrouch - 0.18f * drop, 0);
        pose.Blink = Coat.Step(0.05f, 0.4f, p);
        pose.Shift(Joint.Eyes, new Vector3(0, -0.01f, 0.15f) * Coat.Step(0.42f, 0.6f, p)); // zurück in den Schädel

        // Die Beine knicken weg und liegen dann flach neben ihm
        Span<Footing> feet = stackalloc Footing[2];
        for (int i = 0; i < 2; i++) feet[i] = new Footing(gait.At(ScurrierLegs[i].Foot), Quaternion.Identity);
        StandOn(pose, gait, ScurrierLegs, feet);
        FigureBuilder.Both(s =>
        {
            bool left = s < 0;
            var leg = left ? Joint.BackLeft : Joint.BackRight;
            void Loose(Joint joint, Vector3 turn, Vector3 by, float hop)
            {
                pose[joint] = Vector3.Lerp(pose[joint], turn, limp);
                pose.Shift(joint, by * burst + new Vector3(0, hop * arc, 0));
            }
            Loose(leg, new(0.36f, left ? 0.75f : -0.45f, 0), new(s * 0.06f, -0.12f, left ? -0.03f : 0.05f), 0.07f);
            Loose(leg + 4, new(-0.92f, 0, 0), Vector3.Zero, 0);
            Loose(leg + 8, new(0.98f, 0, 0), Vector3.Zero, 0.02f);
            var arm = left ? Joint.FrontLeft : Joint.FrontRight;
            Loose(arm, new(-1f, -s * 0.9f, 0), new(s * 0.05f, -0.02f, -0.02f), 0.06f);
            Loose(arm + 4, new(1.12f, 0, 0), Vector3.Zero, 0);
            Loose(left ? Joint.EarLeft : Joint.EarRight, new(left ? 1.45f : 1.25f, s * 0.8f, 0), new(s * 0.05f, -0.05f, 0.05f), 0.1f);
            Loose(left ? Joint.WingLeft : Joint.WingRight, new(0.05f, -s * 0.7f, s * 0.8f), new(s * 0.1f, -0.1f, left ? -0.06f : 0.02f), 0.15f);
        });
        // Kopf und Schwanz rollen sich zum Leib hin ein
        pose.Shift(Joint.Neck, new Vector3(0.05f, -0.025f, 0.05f) * burst + new Vector3(0, 0.045f, 0) * drop);
        pose[Joint.Neck] = new Vector3(-0.1f * drop, 0.75f * burst, 0.1f * burst);
        pose[Joint.Head] = new Vector3(0, 0.75f * burst, 0.28f * burst);
        pose[Joint.Jaw] = new Vector3(-0.2f * MathF.Sin(MathF.Min(1, p * 2.5f) * MathF.PI), -0.35f * burst, 0);
        pose.Shift(Joint.Tail, new Vector3(-0.02f, -0.07f, -0.04f) * burst);
        pose[Joint.Tail] = new Vector3(0.12f * drop, -1.2f * burst, 0);
        pose[Joint.TailTip] = new Vector3(0.35f * drop, -1.35f * burst, 0);
        pose.Squash = new Vector3(1 + 0.12f * burst, 1 - 0.6f * Coat.Step(0.3f, 1, p), 1 + 0.02f * burst);
    }
}
