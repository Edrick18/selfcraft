using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Erzrücken: stapft auf vier Säulenbeinen, bäumt sich auf und stampft, bricht zu einem Haufen Gestein zusammen, wenn er stirbt.</summary>
public static partial class AnimalMotion
{
    private const float CollapseSeconds = 1.2f;

    /// <summary>So lange steht ein Fuß des Erzrückens am Boden (Anteil eines Umlaufs): Immer nur einer hebt sich, drei tragen.</summary>
    public const float HulkDuty = 0.77f;

    private static readonly Stilt[] HulkLegs =
    [
        new(Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot, false), new(Joint.FrontRight, Joint.FrontRightLower, Joint.FrontRightFoot, false),
        new(Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, false), new(Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot, false),
    ];

    /// <summary>Wann jeder Fuß auftritt: hinten links, vorn links, hinten rechts, vorn rechts.</summary>
    private static readonly float[] HulkBeat = [0.25f, 0.75f, 0, 0.5f];

    /// <summary>
    /// Schwerer Schritt, ein Fuß nach dem anderen; eilt er, setzt er sie nur schneller. Bei jedem Tritt sackt der Leib auf dieser Seite nach, die
    /// Brocken auf dem Rücken rucken mit. Stehend atmet er langsam und scharrt ab und zu mit einem Vorderfuß. Kampfbereit (<paramref name="alert"/>)
    /// senkt er Stirn und Vorderleib. Im Licht (<paramref name="pain"/>) kauert er sich über seine Füße und zieht den Kopf unter die Stirn.
    /// </summary>
    private static void Trudge(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float way = stride * HulkDuty * move, duck = pain * (1 - 0.5f * move), shiver = pain * (1 - move) * (float)System.Math.Sin(time * 31 + seed);
        float breath = (float)System.Math.Sin(time * 1.1 + seed) * (1 - pain), side = MathF.Cos((p - 0.2f) * MathF.Tau) * move, yaw = 0.03f * MathF.Sin(p * MathF.Tau) * move;
        // Tritt: schnell hinunter, langsam wieder hoch; abwechselnd hinten und vorn
        float beat = p * 4 % 1, sag = Coat.Step(0, 0.3f, beat) * (1 - Coat.Step(0.35f, 1, beat)) * move, tip = (int)(p * 4) % 2 == 0 ? sag : -sag;
        pose[Joint.Body] = new Vector3(0.025f * tip - 0.085f * alert - 0.03f * duck, yaw, 0.035f * side + 0.004f * shiver);
        // so tief, dass jedes Bein im Schritt noch bis zum Boden reicht
        float low = MathF.Min(HulkRoom(gait, HulkLegs[0], way / 2), HulkRoom(gait, HulkLegs[2], way / 2)) - 0.02f;
        pose.Offset = new Vector3(-0.03f * side, low * move - 0.035f * sag - 0.045f * alert - 0.24f * duck + 0.005f * breath * (1 - move), 0.03f * duck);

        Span<Footing> feet = stackalloc Footing[4];
        var (scrape, lift) = HulkScrape(time, seed);
        float rest = (1 - move) * (1 - alert) * (1 - pain);
        for (int i = 0; i < 4; i++)
        {
            var (up, back) = Pace(p - HulkBeat[i], HulkDuty);
            up *= move;
            var at = gait.At(HulkLegs[i].Foot) + new Vector3(0, 0.11f * up, back * way / 2);
            if (i == (seed & 1)) at += new Vector3(0, lift, scrape) * rest;
            feet[i] = new Footing(at, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.2f * up));
        }
        StandOn(pose, gait, HulkLegs, feet);

        // Die Stirn hält den Blick, der Kopf dreht sich darunter nur wenig
        pose[Joint.Neck] = pose[Joint.Neck] * (1 - pain) + new Vector3(-0.15f * alert - 0.26f * duck - 0.02f * tip, -yaw, -0.02f * side);
        pose[Joint.Head] = pose[Joint.Head] * (0.6f * (1 - pain)) + new Vector3(0.1f * alert + 0.1f * duck, 0, 0);
        pose.Shift(Joint.Head, new Vector3(0, -0.03f, 0.15f) * duck);
        pose[Joint.Jaw] += new Vector3(-0.06f * alert, 0, 0);
        pose.Blink = MathF.Max(pose.Blink, 0.85f * pain);

        // Der Grat hebt sich mit dem Atem, ruckt beim Tritt und stellt sich kampfbereit auf; im Licht liegt er eng an
        pose[Joint.MidRightFoot] = new Vector3(-0.02f * tip, -1.4f * yaw, -0.02f * side); // der hintere Block
        HulkRidge(pose, 0.007f * (1 + breath) * (1 - duck) + 0.012f * sag + 0.03f * alert, 0.05f * alert - 0.03f * duck + 0.01f * shiver);
    }

    /// <summary>So viel tiefer als im Stehen (negativ) muss der Rumpf sein, damit das Bein auch <paramref name="ahead"/> Blöcke vor und hinter seinem Platz aufkommt.</summary>
    private static float HulkRoom(Gait gait, in Stilt leg, float ahead)
    {
        var (hip, knee, foot) = (gait.At(leg.Upper), gait.At(leg.Lower), gait.At(leg.Foot));
        float length = ((knee - hip).Length() + (foot - knee).Length()) * 0.98f, z = ahead + MathF.Abs(foot.Z - hip.Z);
        return MathF.Min(0, MathF.Sqrt(length * length - z * z) - (hip.Y - foot.Y));
    }

    /// <summary>Scharren mit einem Vorderfuß alle paar Sekunden: heben, vorsetzen, über den Boden nach hinten ziehen, zurückstellen. Liefert (Z, Höhe).</summary>
    private static (float Z, float Up) HulkScrape(double time, int seed)
    {
        float t = (float)((time + seed * 2.3) % 9.7 / 1.8);
        if (t >= 1) return (0, 0);
        float Hop(float from, float to) => MathF.Sin(System.Math.Clamp((t - from) / (to - from), 0, 1) * MathF.PI);
        return (-0.15f * Coat.Step(0.02f, 0.26f, t) + 0.25f * Coat.Step(0.32f, 0.64f, t) - 0.1f * Coat.Step(0.72f, 0.98f, t), 0.06f * Hop(0, 0.28f) + 0.04f * Hop(0.7f, 1));
    }

    /// <summary>Hebt die Brocken des Grats um <paramref name="up"/> Blöcke und neigt sie um <paramref name="open"/> Rad auseinander.</summary>
    private static void HulkRidge(AnimalPose pose, float up, float open)
    {
        pose.Shift(Joint.MidLeft, new Vector3(0, up, 0));
        pose.Shift(Joint.MidRight, new Vector3(0, up * 0.8f, 0));
        pose.Shift(Joint.MidLeftFoot, new Vector3(0, up * 0.9f, 0));
        pose.Shift(Joint.Tail, new Vector3(0, up * 0.7f, 0));
        pose[Joint.MidLeft] = new Vector3(open, 0, 0.8f * open);
        pose[Joint.MidRight] = new Vector3(-0.6f * open, 0, -0.9f * open);
        pose[Joint.MidLeftFoot] = new Vector3(0.7f * open, 0, 0);
        pose[Joint.Tail] = new Vector3(open, 0, 0);
        // die Schalen gehen dabei einen Spalt weit auf
        pose.Shift(Joint.WingLeft, new Vector3(-0.35f * up, 0.4f * up, 0));
        pose.Shift(Joint.WingRight, new Vector3(0.35f * up, 0.4f * up, 0));
    }

    /// <summary>
    /// Stampfen: Er stemmt sich über den Hinterbeinen hoch auf, beide Vorderfüße in der Luft, und hält kurz still. Dann lässt er sich fallen; genau
    /// bei <see cref="QuakeLead"/> schlagen die Füße auf, wo sie standen. Vorderbeine und Leib stauchen sich, danach kommt er langsam wieder hoch.
    /// </summary>
    private static void Quake(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        const float Drop = 0.66f; // ab hier fällt er
        float fall = System.Math.Clamp((t - Drop) / (QuakeLead - Drop), 0, 1), up = Coat.Step(0.04f, 0.52f, t) * (1 - fall * fall);
        float brace = Coat.Step(0, 0.1f, t) * (1 - Coat.Step(0.12f, 0.34f, t)); // vorher kurz einsinken
        float crush = Coat.Step(QuakeLead, QuakeLead + 0.07f, t) * (1 - Coat.Step(QuakeLead + 0.2f, QuakeSeconds - 0.06f, t));
        float quiver = up * MathF.Sin(t * 47) * 0.006f;

        Span<Footing> feet = stackalloc Footing[4];
        FeetOf(pose, gait, HulkLegs, feet);
        // Er dreht sich um die Hüfte und setzt sich dabei etwas zurück
        var (trunk, hip) = (gait.At(Joint.Body), gait.At(Joint.BackLeft) with { X = 0 });
        float tilt = 0.95f * up;
        var arm = trunk - hip;
        pose.Offset += Vector3.Transform(arm, Quaternion.CreateFromAxisAngle(Vector3.UnitX, tilt)) - arm + new Vector3(quiver, -0.04f * up - 0.035f * brace - 0.12f * crush, 0.06f * up);
        pose[Joint.Body] += new Vector3(tilt - 0.05f * brace - 0.09f * crush, 0, 0);
        var body = pose.RotationOf(Joint.Body);
        for (int i = 0; i < 2; i++)
        {
            // In der Luft hängen die Vorderfüße angewinkelt vor der Brust
            var shoulder = trunk + Vector3.Transform(gait.At(HulkLegs[i].Upper) - trunk, body) + pose.Offset;
            float late = i == 0 == side < 0 ? 1 : 0.92f;
            var air = shoulder + new Vector3(0, -0.42f * late, -0.42f * late);
            feet[i] = new Footing(Vector3.Lerp(feet[i].At, air, up), Quaternion.Slerp(feet[i].Turn, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.15f), up));
        }
        StandOn(pose, gait, HulkLegs, feet);

        // Oben senkt er den Blick auf sein Ziel, das Maul geht auf; der Grat sträubt sich und kracht beim Aufschlag zurück
        pose[Joint.Neck] += new Vector3(-0.3f * up + 0.05f * brace + 0.07f * crush, 0, 0);
        pose[Joint.Head] += new Vector3(-0.12f * up + 0.12f * crush, 0, 0);
        pose[Joint.Jaw] += new Vector3(-0.35f * up * up + 0.06f * crush, 0, 0);
        pose.Blink *= 1 - weight;
        float hop = MathF.Sin(System.Math.Clamp((t - QuakeLead) / 0.26f, 0, 1) * MathF.PI);
        pose.Shift(Joint.MidLeft, pose.ShiftOf(Joint.MidLeft) + new Vector3(0, 0.04f * up + 0.09f * hop, 0));
        pose.Shift(Joint.MidRight, pose.ShiftOf(Joint.MidRight) + new Vector3(0, 0.03f * up + 0.07f * hop, 0));
        pose.Shift(Joint.MidLeftFoot, pose.ShiftOf(Joint.MidLeftFoot) + new Vector3(0, 0.03f * up + 0.1f * hop, 0));
        pose.Shift(Joint.Tail, pose.ShiftOf(Joint.Tail) + new Vector3(0, 0.02f * up + 0.06f * hop, 0));
        pose[Joint.MidLeft] += new Vector3(0.1f * up, 0, 0.12f * up);
        pose[Joint.MidRight] += new Vector3(-0.05f * up, 0, -0.14f * up);
    }

    /// <summary>
    /// Tod: Ein Bein nach dem anderen gibt nach, er sackt erst über die eine, dann über die andere Ecke und schlägt mit dem Leib auf. Dann bricht der
    /// Rücken auf: Schalen und Brocken rutschen auseinander, der Kern versinkt darunter, übrig bleibt ein niedriger Haufen.
    /// </summary>
    private static void Collapse(AnimalPose pose, Gait gait, float p)
    {
        const float Down = 0.36f, Sunk = 0.88f;
        // Zuerst vorn links, dann hinten rechts, vorn rechts und hinten links; jedes sackt wie im freien Fall
        ReadOnlySpan<float> starts = [0.02f, 0.2f, 0.28f, 0.1f];
        Span<float> gone = stackalloc float[4];
        for (int i = 0; i < 4; i++)
        {
            float t = System.Math.Clamp((p - starts[i]) / 0.2f, 0, 1);
            gone[i] = t * t;
        }
        float front = (gone[0] + gone[1]) / 2, back = (gone[2] + gone[3]) / 2, left = (gone[0] + gone[2]) / 2, right = (gone[1] + gone[3]) / 2;
        float bump = p is > 0.48f and < 0.6f ? MathF.Sin((p - 0.48f) / 0.12f * MathF.PI) : 0, apart = Coat.Step(0.5f, 0.95f, p);
        pose.Blink = Coat.Step(0.3f, 0.6f, p);
        pose[Joint.Body] = new Vector3(0.36f * (back - front), 0.06f * front, 0.36f * (left - right));
        pose.Offset = new Vector3(0, 0.03f * bump - Down * (front + back) / 2, 0);

        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < 4; i++)
        {
            int s = i % 2 == 0 ? -1 : 1;
            var slip = new Vector3(s * 0.1f, 0, i < 2 ? -0.1f : 0.14f) * gone[i];
            feet[i] = new Footing(gait.At(HulkLegs[i].Foot) + slip, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -s * 0.3f * gone[i]));
        }
        StandOn(pose, gait, HulkLegs, feet);
        pose[Joint.Neck] = new Vector3(0.1f * gone[0] - 0.25f * back, 0, 0);
        pose[Joint.Jaw] = new Vector3(-0.2f * gone[0] * (1 - apart), 0, 0);

        // Der Kern versinkt; alles andere fällt für sich, also hebt jedes Stück das Versinken auf
        pose.Offset -= new Vector3(0, Sunk * apart, 0);
        foreach (var leg in HulkLegs)
        {
            pose.Shift(leg.Upper, new Vector3(0, (Sunk - 0.22f) * apart, 0));
            pose.Shift(leg.Lower, Vector3.Transform(new Vector3(0, 0.22f * apart, 0), Quaternion.Inverse(pose.RotationOf(leg.Upper))));
        }
        void Piece(Joint joint, float start, float end, Vector3 move, Vector3 turn, bool own = false)
        {
            float t = System.Math.Clamp((p - start) / (end - start), 0, 1), slide = Coat.Step(0, 1, t);
            pose.Shift(joint, new Vector3(move.X * slide, move.Y * t * t + (own ? 0 : Sunk * apart), move.Z * slide));
            pose[joint] += turn * slide;
        }
        Piece(Joint.MidLeftLower, 0.5f, 0.78f, new(-0.04f, -0.06f, 0.02f), new(0, 0.1f, 1.45f));
        Piece(Joint.MidRightLower, 0.56f, 0.84f, new(0.05f, -0.06f, -0.03f), new(0, 0.15f, -1.4f));
        Piece(Joint.WingLeft, 0.54f, 0.88f, new(-0.2f, -0.68f, -0.06f), new(0.1f, 0.25f, 0.3f));
        Piece(Joint.WingRight, 0.5f, 0.84f, new(0.24f, -0.7f, 0.08f), new(-0.08f, 0.3f, -0.3f));
        Piece(Joint.MidLeft, 0.46f, 0.86f, new(-0.7f, -0.62f, 0.6f), new(0.3f, 0.5f, 1.35f));
        Piece(Joint.MidRight, 0.5f, 0.92f, new(0.5f, -0.62f, -0.72f), new(-1.2f, 0.3f, -0.6f));
        Piece(Joint.MidLeftFoot, 0.48f, 0.9f, new(0.75f, -0.6f, 0.2f), new(0.8f, 0.4f, -1));
        Piece(Joint.MidRightFoot, 0.52f, 0.86f, new(0.05f, -0.12f, 0.16f), new(0.1f, -0.2f, 0.06f));
        Piece(Joint.Tail, 0.54f, 0.92f, new(-0.2f, -0.45f, 0.62f), new(1.2f, 0.3f, 0.2f));
        Piece(Joint.TailTip, 0.6f, 0.94f, new(0.34f, 0.2f, -0.16f), new(0.8f, 0.4f, -0.5f), true);
        Piece(Joint.Neck, 0.5f, 0.82f, new(-0.04f, -0.34f, -0.1f), new(-0.05f, -0.15f, 0.12f));
        Piece(Joint.Head, 0.5f, 0.8f, new(0.08f, 0.3f, -0.26f), new(0.3f, 0.25f, 0.1f), true);
    }
}
