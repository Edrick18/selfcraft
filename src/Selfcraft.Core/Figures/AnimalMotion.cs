using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Haltung einer Tierfigur in einem Augenblick: Drehung je Gelenk (Rad um X, Y und Z), Versatz des ganzen Körpers, Lidschlag.</summary>
public sealed class AnimalPose
{
    private readonly Vector3[] _turn = new Vector3[Enum.GetValues<Joint>().Length], _shift = new Vector3[Enum.GetValues<Joint>().Length];

    /// <summary>Verschiebung der ganzen Figur (Wippen, Sprung).</summary>
    public Vector3 Offset { get; set; }

    /// <summary>0: Augen offen, 1: zu.</summary>
    public float Blink { get; set; }

    /// <summary>Wie weit es gerade von selbst zum Grasen gebeugt ist, 0 bis 1; eine Stimmung holt den Kopf wieder hoch (<see cref="AnimalMotion.Moods"/>).</summary>
    public float Grazing { get; set; }

    /// <summary>Stauchung der ganzen Figur über dem Boden: Der Schlickgänger zerfließt.</summary>
    public Vector3 Squash { get; set; } = Vector3.One;

    /// <summary>Drehung eines Gelenks: X nickt (positiv: Nase oder Fuß nach vorn oben), Y dreht zur Seite, Z neigt.</summary>
    public Vector3 this[Joint joint]
    {
        get => _turn[(int)joint];
        set => _turn[(int)joint] = value;
    }

    /// <summary>Verschiebung eines Gelenks gegen den Teil, an dem es hängt: das Schulterblatt gleitet mit dem Bein.</summary>
    public Vector3 ShiftOf(Joint joint) => _shift[(int)joint];

    public void Shift(Joint joint, Vector3 by) => _shift[(int)joint] = by;

    public Quaternion RotationOf(Joint joint) => _turn[(int)joint] is var t ? Quaternion.CreateFromYawPitchRoll(t.Y, t.X, t.Z) : default;

    /// <summary>Setzt die Drehung eines Gelenks aus einer Drehung im Raum.</summary>
    public void Turn(Joint joint, Quaternion q)
    {
        var ahead = Vector3.Transform(Vector3.UnitZ, q);
        this[joint] = new Vector3(-MathF.Asin(System.Math.Clamp(ahead.Y, -1, 1)), MathF.Atan2(ahead.X, ahead.Z),
            MathF.Atan2(Vector3.Transform(Vector3.UnitX, q).Y, Vector3.Transform(Vector3.UnitY, q).Y));
    }

    /// <summary>0 bis 1: Kopf und Glieder sind eingezogen (Urnenkriecher in seiner Urne).</summary>
    public float Tuck { get; set; }

    public Vector3 ScaleOf(Joint joint) => joint switch
    {
        Joint.Eyes => new Vector3(1, 1 - 0.88f * Blink, 1),
        Joint.Neck or Joint.MidLeft or Joint.MidRight or Joint.FrontLeft or Joint.FrontRight or Joint.BackLeft or Joint.BackRight when Tuck > 0 => new Vector3(1 - 0.72f * Tuck),
        _ => Vector3.One,
    };

    /// <summary>Mischt mit einer anderen Haltung: 0 ist ganz <paramref name="other"/>, 1 bleibt diese.</summary>
    public void MixFrom(AnimalPose other, float own)
    {
        for (int i = 0; i < _turn.Length; i++)
        {
            _turn[i] = Vector3.Lerp(other._turn[i], _turn[i], own);
            _shift[i] = Vector3.Lerp(other._shift[i], _shift[i], own);
        }
        Offset = Vector3.Lerp(other.Offset, Offset, own);
        Squash = Vector3.Lerp(other.Squash, Squash, own);
        Tuck = float.Lerp(other.Tuck, Tuck, own);
    }

    public void Clear()
    {
        Array.Clear(_turn);
        Array.Clear(_shift);
        (Offset, Squash, Blink, Grazing, Tuck) = (Vector3.Zero, Vector3.One, 0, 0, 0);
    }
}

/// <summary>
/// Bewegung der Tiere und Monster ohne Godot, damit sie sich prüfen lässt. Im Schritt setzt das Tier Bein für Bein und beugt es beim Vorschwingen, im
/// Galopp stoßen sich die Hinterbeine gemeinsam ab; die Schrittlänge passt zum Tempo, die Füße rutschen nicht. Stehend sieht es sich um, frisst
/// vom Boden, zuckt mit den Ohren, blinzelt und bewegt den Schwanz.
/// </summary>
public static partial class AnimalMotion
{
    /// <summary>Um so viel rückt der Gang (Anteil eines Umlaufs) bei diesem Tempo in <paramref name="dt"/> Sekunden vor.</summary>
    public static double Advance(Gait gait, double speed, double dt) => speed * dt / StrideAt(gait, speed);

    /// <summary>Schrittlänge bei einem Tempo (Blöcke je Sekunde).</summary>
    public static float StrideAt(Gait gait, double speed) => gait.Stride * (1 + 1.4f * Run(speed));

    /// <summary>0 im Schritt, 1 im Galopp.</summary>
    public static float Run(double speed) => Coat.Step(2.6f, 4.6f, (float)speed);

    /// <summary>
    /// Wie viele Füße aufsetzen, während der Gang von <paramref name="from"/> nach <paramref name="to"/> rückt. Nur Vierbeiner treten hörbar auf:
    /// Hasen und Vögel sind zu leicht, die meisten Monster gleiten oder huschen.
    /// </summary>
    public static int Footfalls(Gait gait, double from, double to, double speed)
    {
        if (to <= from || gait.Kind is not (GaitKind.Walker or GaitKind.Hulk)) return 0;
        float run = gait.Kind == GaitKind.Hulk ? 0 : Run(speed);
        int falls = 0;
        foreach (var leg in Quadruped)
        {
            double beat = leg.Walk + (leg.Gallop - leg.Walk) * run; // der Fuß setzt auf, wenn sein Umlauf neu beginnt (Leg)
            falls += (int)(System.Math.Floor(to - beat) - System.Math.Floor(from - beat));
        }
        return falls;
    }

    /// <summary>
    /// Setzt <paramref name="pose"/>. <paramref name="phase"/>: Stand des Gangs in Umläufen (<see cref="Advance"/>), <paramref name="speed"/> in
    /// Blöcken je Sekunde, <paramref name="time"/> in Sekunden, <paramref name="seed"/> macht jedes Tier anders, <paramref name="air"/>: Tempo nach
    /// oben oder unten in der Luft (Hühner flattern), <paramref name="alert"/> 0 bis 1: kampfbereit, es sieht sich nicht um und frisst nicht.
    /// <paramref name="pain"/> 0 bis 1: Ein Monster steht im Licht und schützt sich davor (<see cref="Entities.Darkness"/>).
    /// <paramref name="wet"/> 0 bis 1: Es schwimmt (nur Wassertiere); −1: Es fliegt (Möwe, Reiher). <paramref name="turn"/>: so schnell dreht es sich gerade
    /// (Rad je Sekunde, nach links positiv), danach legen sich Schwimmer und Flieger in die Kurve.
    /// </summary>
    public static void Set(AnimalPose pose, Gait gait, double phase, double speed, double time, int seed, float air = 0, float alert = 0, float pain = 0, float wet = 0, float turn = 0)
    {
        pose.Clear();
        alert *= 1 - pain; // im Licht denkt kein Monster an Kampf
        float run = Run(speed), move = Coat.Step(0.05f, 0.7f, (float)speed), rest = 1 - move;
        if (IsRegional(gait.Kind))
        {
            Rest(pose, gait, time, seed, rest * (1 - alert));
            SetRegional(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed), time, seed, alert, pain);
            return;
        }
        if (gait.Kind >= GaitKind.Crab)
        {
            SetWater(pose, gait, (float)(phase - System.Math.Floor(phase)), gait.Kind == GaitKind.Crab ? Coat.Step(0.03f, 0.3f, (float)speed) : move, run, speed, time, seed, air, wet, turn);
            return;
        }
        Rest(pose, gait, time, seed, rest * (1 - alert));
        switch (gait.Kind)
        {
            case GaitKind.Walker: Walk(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed)); break;
            case GaitKind.Hopper: Hop(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run); break;
            case GaitKind.Bird: Strut(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed), time, MathF.Min(1, MathF.Abs(air) / 2)); break;
            case GaitKind.Shambler: Shamble(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed), time, seed, alert, pain); return;
            case GaitKind.Crawler: Skitter(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed), time, seed, alert, pain); return;
            case GaitKind.Spitter: Sway(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed), time, seed, alert, pain); return;
            case GaitKind.Scurrier: Scurry(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed), time, seed, alert, pain); return;
            case GaitKind.Hulk: Trudge(pose, gait, (float)(phase - System.Math.Floor(phase)), move, run, StrideAt(gait, speed), time, seed, alert, pain); return;
        }
        if (alert > 0 && gait.Strike != StrikeKind.None)
        {
            // Kopf tief, Ohren angelegt
            pose[Joint.Neck] += new Vector3(-0.2f * alert, 0, 0);
            pose[Joint.EarLeft] += new Vector3(0.35f * alert, 0, 0);
            pose[Joint.EarRight] += new Vector3(0.35f * alert, 0, 0);
        }
        HangBeard(pose);
    }

    // ---------------- Stehen ----------------

    /// <summary>Wie weit ein stehendes Tier gerade zum Fressen gebeugt ist, 0 bis 1.</summary>
    public static float GrazeAt(double time, int seed) => Coat.Step(0.35f, 0.7f, (float)System.Math.Sin(time * 0.21 + seed * 3.1));

    /// <summary>Kurzer Ausschlag 0 → 1 → 0 alle <paramref name="every"/> Sekunden, <paramref name="length"/> Sekunden lang.</summary>
    private static float Pulse(double time, double every, double length, double shift)
    {
        double t = (time + shift) % every;
        return t < length ? (float)System.Math.Sin(t / length * System.Math.PI) : 0;
    }

    private static void Rest(AnimalPose pose, Gait gait, double time, int seed, float rest)
    {
        // umsehen: zwei langsame Schwingungen, je Tier versetzt; dazu der Atem
        double t = time * 0.35 + seed * 1.7;
        float look = (float)(System.Math.Sin(t) * 0.42 + System.Math.Sin(t * 2.3 + 1) * 0.2) * rest;
        float nod = (float)System.Math.Sin(t * 0.7 + 2) * 0.07f * rest, breath = (float)System.Math.Sin(time * 1.7 + seed) * 0.012f;
        float graze = gait.Graze is null ? 0 : GrazeAt(time, seed) * rest;
        look *= 1 - graze;
        pose.Grazing = graze;
        var (down, tilt) = gait.Graze ?? (0, 0);
        bool peck = gait.Kind is GaitKind.Bird or GaitKind.Duck; // Hühner picken in schnellen Stößen, andere rupfen langsam
        float bite = graze * (peck ? 0.5f * MathF.Max(0, (float)System.Math.Sin(time * 7 + seed)) : 0.05f * (float)System.Math.Sin(time * 2.2 + seed));
        pose.Shift(Joint.Neck, new Vector3(0, -gait.GrazeDrop * graze, 0));
        pose[Joint.Neck] = new Vector3(nod + breath + down * graze + bite * (peck ? 1 : -1), look * 0.5f, 0);
        pose[Joint.Head] = new Vector3(nod * 0.5f + tilt * graze, look * 0.6f, look * 0.12f);
        pose[Joint.Jaw] = new Vector3(-0.09f * graze * (0.5f + 0.5f * (float)System.Math.Sin(time * 9 + seed)), 0, 0);

        // Ohren zucken einzeln, Lider schlagen zu
        pose[Joint.EarLeft] = new Vector3(0, 0.5f * Pulse(time, 5.3, 0.28, seed * 1.9), 0.14f * Pulse(time, 9.1, 1.6, seed));
        pose[Joint.EarRight] = new Vector3(0, -0.5f * Pulse(time, 6.7, 0.28, seed * 2.7), -0.14f * Pulse(time, 9.1, 1.6, seed));
        pose.Blink = Pulse(time, 4.1, 0.2, seed * 0.77) > 0.35f ? 1 : 0;

        // Schwanz: ruhiges Pendeln, ab und zu ein schnelles Wedeln
        float wag = (float)System.Math.Sin(time * 2.1 + seed) * 0.45f + (float)System.Math.Sin(time * 17 + seed) * Pulse(time, 7.7, 1.1, seed * 1.3);
        pose[Joint.Tail] = new Vector3(0, gait.TailSwing * wag, 0);
        pose[Joint.TailTip] = new Vector3(0, gait.TailSwing * 0.8f * (float)System.Math.Sin(time * 2.1 + seed - 0.9), 0);
    }

    // ---------------- Vier Beine ----------------

    private static readonly (Joint Upper, Joint Lower, Joint Foot, bool Front, float Walk, float Gallop)[] Quadruped =
    [
        (Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, false, 0f, 0f), (Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot, true, 0.25f, 0.42f),
        (Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot, false, 0.5f, 0.09f), (Joint.FrontRight, Joint.FrontRightLower, Joint.FrontRightFoot, true, 0.75f, 0.53f),
    ];

    /// <summary>
    /// Ein Bein im Umlauf <paramref name="p"/>: steht den Anteil <paramref name="duty"/> der Zeit am Boden und zieht dabei gleichmäßig nach hinten,
    /// dann schwingt es vor. Liefert den Winkel oben (Anteil −1 bis 1) und die Beugung (0 bis 1).
    /// </summary>
    private static (float Swing, float Fold) Leg(float p, float duty)
    {
        p -= MathF.Floor(p);
        if (p < duty) return (1 - 2 * p / duty, 0);
        float s = (p - duty) / (1 - duty);
        return (-MathF.Cos(s * MathF.PI), MathF.Max(0, MathF.Sin(MathF.Min(1, s * 1.15f) * MathF.PI)));
    }

    private static void Walk(AnimalPose pose, Gait gait, float phase, float move, float run, float stride)
    {
        if (move <= 0) return;
        float duty = 0.64f - 0.3f * run;
        // Schritt: der Rumpf hebt sich zweimal je Umlauf und wiegt sich leicht; Galopp: einmal, wenn alle Füße in der Luft sind
        float two = MathF.Sin(phase * 2 * MathF.Tau), one = MathF.Sin(phase * MathF.Tau), cos = MathF.Cos(phase * MathF.Tau);
        float lift = move * ((1 - run) * 0.012f * two + run * gait.LegLength * 0.16f * MathF.Max(0, (MathF.Cos((phase - 0.93f) * MathF.Tau) - 0.4f) / 0.6f));
        pose.Offset = new Vector3(0, lift, 0);
        foreach (var (upper, lower, foot, front, walk, gallop) in Quadruped)
        {
            var (s, fold) = Leg(phase - (walk + (gallop - walk) * run), duty);
            fold *= move;
            // Der Fuß legt am Boden stride · duty zurück; daraus der Winkel oben. Damit er dabei am Boden bleibt, gleitet die Schulter nach.
            // Hinten steht der Fuß nicht genau unter der Hüfte (behind)
            var (length, behind) = front ? (gait.FrontLeg, gait.FrontFoot) : (gait.BackLeg, gait.BackFoot);
            float reach = MathF.Sqrt(length * length + behind * behind);
            float rock = run * gait.Flex * one; // Wiegen des Rumpfs: es soll den stehenden Fuß weder schieben noch in den Boden drücken
            float to = behind - System.Math.Clamp(s * stride * duty / 2, -0.58f * length, 0.58f * length) * move + length * rock;
            float swing = MathF.Atan2(behind, length) - MathF.Asin(System.Math.Clamp(to / reach, -0.8f, 0.8f));
            float sink = length - MathF.Sqrt(MathF.Max(0, reach * reach - to * to));
            sink -= ((front ? gait.Shoulder : gait.Hip) + to) * rock;
            pose.Shift(upper, new Vector3(0, -MathF.Min(sink + lift, 0.17f * length) * (1 - fold) + 0.1f * length * MathF.Sqrt(fold), 0)); // beim Vorschwingen hebt die Schulter den Fuß, sonst streifen die Zehen den Boden
            float bend = 0.75f + 0.75f * run;
            pose[upper] = new Vector3(swing + (front ? 0.22f : 0.3f) * fold, 0, 0);
            // Vorn knickt das Bein nach hinten ein, hinten klappt der Mittelfuß nach vorn
            pose[lower] = new Vector3(front ? -bend * 1.25f * fold : bend * 0.45f * fold - 0.5f * bend * fold * (1 - s), 0, 0);
            pose[foot] = new Vector3((front ? -0.7f : -0.55f) * gait.Droop * fold - (swing + rock) * (1 - fold), 0, 0);
        }
        pose[Joint.Body] += new Vector3(run * gait.Flex * one, 0, (1 - run) * 0.018f * one * move);
        pose[Joint.Neck] += new Vector3(move * ((1 - run) * 0.045f * two + run * (gait.RunNeck - gait.Flex * 1.3f * one)), 0, 0);
        pose[Joint.Head] += new Vector3(move * ((1 - run) * -0.03f * two - run * (gait.RunNeck * 0.75f - gait.Flex * 0.5f * one)), 0, 0);
        pose[Joint.EarLeft] += new Vector3(0.5f * run, 0, 0);
        pose[Joint.EarRight] += new Vector3(0.5f * run, 0, 0);
        pose[Joint.Tail] += new Vector3(-gait.TailRun * run, gait.TailSwing * 0.7f * one * move, 0);
        pose[Joint.TailTip] += new Vector3(-gait.TailRun * 0.4f * run, gait.TailSwing * 0.6f * cos * move, 0);
    }

    // ---------------- Hasen und Hühner: der Fuß führt, das Bein folgt ----------------

    /// <summary>
    /// Ein Bein von der Seite, gemessen in Beinlängen: Hüfte, Knie (oder Sprunggelenk) und Fuß als (Höhe, Z). Die Figur setzt ihre Gelenke
    /// danach (<see cref="At"/>), <see cref="Bend"/> rechnet zu einem Ort des Fußes die Winkel aus. So steht der Fuß am Boden, wo er soll.
    /// </summary>
    public readonly record struct Limb(Vector2 Hip, Vector2 Knee, Vector2 Foot)
    {
        /// <summary>Länge des ausgestreckten Beins.</summary>
        public float Reach => (Knee - Hip).Length() + (Foot - Knee).Length();

        /// <summary>Ort eines Gelenks in Blöcken.</summary>
        public static Vector3 At(Vector2 p, float x, float legLength) => new(x, p.X * legLength, p.Y * legLength);
    }

    /// <summary>Vorder- und Hinterlauf des Hasen (sitzend gefaltet, das Sprunggelenk hinten an der Ferse) und Bein der Hühner.</summary>
    public static readonly Limb HopFront = new(new(1f, -0.556f), new(0.528f, -0.64f), new(0.122f, -0.667f)), HopHind = new(new(1f, 0.444f), new(0.194f, 0.944f), new(0.111f, 0.056f)),
        BirdLeg = new(new(1f, 0.036f), new(0.536f, 0.107f), new(0.064f, 0.036f));

    /// <summary>Drehpunkt des Rumpfs von Hasen und Hühnern in Beinlängen (Höhe, Z).</summary>
    public static readonly Vector2 HopBody = new(0.944f, 0.111f), BirdBody = new(1.179f, 0.071f);

    private static Vector2 Turn(Vector2 v, float a) => new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));

    /// <summary>
    /// Beugt ein Bein so, dass der Fuß in <paramref name="foot"/> steht (Beinlängen, das Tier läuft auf der Stelle). Liegt der Ort zu weit weg,
    /// streckt es sich nur in seine Richtung. <paramref name="slide"/>: Die Hüfte gleitet am Rumpf vor und zurück (die Lende biegt sich).
    /// <paramref name="level"/>: Neigung des Fußes, 0 liegt flach am Boden; <paramref name="free"/> 1: Er hängt stattdessen gestreckt am Bein.
    /// <paramref name="knee"/>: 1 beugt das Knie nach vorn, −1 nach hinten, 0 dorthin, wo es im Stehen steht.
    /// </summary>
    private static void Bend(AnimalPose pose, Gait gait, Limb limb, Joint upper, Vector2 foot, Vector2 body, float tilt, float lift, float slide, float level, float free, int knee = 0)
    {
        var hip = body + Turn(limb.Hip + new Vector2(0, slide) - body, tilt) + new Vector2(lift, 0);
        float a = (limb.Knee - limb.Hip).Length(), b = (limb.Foot - limb.Knee).Length();
        // Das Knie liegt immer auf derselben Seite wie im Stehen
        var (stand, bent) = (limb.Foot - limb.Hip, limb.Knee - limb.Hip);
        float side = knee != 0 ? knee : MathF.Sign(stand.X * bent.Y - stand.Y * bent.X);
        Vector2 Knee()
        {
            var way = foot - hip;
            float l = System.Math.Clamp(way.Length(), MathF.Abs(a - b) + 0.02f, (a + b) * 0.999f);
            way = Vector2.Normalize(way);
            foot = hip + way * l;
            float along = (a * a - b * b + l * l) / (2 * l);
            return hip + way * along + new Vector2(-way.Y, way.X) * MathF.Sqrt(MathF.Max(0, a * a - along * along)) * side;
        }
        var joint = Knee();
        float floor = MathF.Min(limb.Knee.X, 0.194f);
        if (joint.X < floor && hip.X - floor < a)
        {
            // Die Ferse läge im Boden: Sie setzt auf, und der Fuß liegt von dort flach nach vorn
            joint = new Vector2(floor, hip.Y - side * MathF.Sqrt(a * a - (hip.X - floor) * (hip.X - floor)));
            foot.Y = joint.Y + side * MathF.Sqrt(MathF.Max(0, b * b - (foot.X - floor) * (foot.X - floor)));
        }
        float up = Between(bent, joint - hip), low = Between(limb.Foot - limb.Knee, foot - joint);
        pose.Shift(upper, new Vector3(0, 0, slide * gait.LegLength));
        pose[upper] = new Vector3(up - tilt, 0, 0);
        pose[upper + 4] = new Vector3(low - up, 0, 0);
        pose[upper + 8] = new Vector3((level - low) * (1 - free), 0, 0);
        static float Between(Vector2 from, Vector2 to) => MathF.Atan2(from.X * to.Y - from.Y * to.X, Vector2.Dot(from, to));
    }

    /// <summary>
    /// Weg eines Fußes über einen Umlauf: am Boden gleichmäßig von <paramref name="land"/> nach <paramref name="leave"/>, dann ausschwingen, heben
    /// (<paramref name="high"/>) und wieder nach vorn. Liefert den Ort und wie weit er in der Luft ist (0 am Boden, 1 mitten im Schwung).
    /// </summary>
    private static (Vector2 Foot, float Air) Swing(float p, float duty, float ground, float land, float leave, float high, float drag)
    {
        p -= MathF.Floor(p);
        if (p < duty) return (new Vector2(ground, land + (leave - land) * p / duty), 0);
        float t = (p - duty) / (1 - duty), air = MathF.Sin(t * MathF.PI);
        float z = leave + (land - leave) * t * t * (3 - 2 * t) + drag * t * (1 - t) * (1 - 2 * t);
        return (new Vector2(ground + high * air, z), air);
    }

    /// <summary>Wie weit das Tier gerade zum Fressen gebeugt ist, abgelesen am Hals, den <see cref="Rest"/> schon gesenkt hat.</summary>
    private static float Stoop(AnimalPose pose, Gait gait) => gait.Graze is { } g ? Coat.Step(0.1f, 0.65f, pose[Joint.Neck].X / g.Neck) : 0;

    // ---------------- Hoppeln ----------------

    /// <summary>
    /// Ein Sprung je Umlauf. Die Hinterläufe landen gemeinsam weit vorn, stoßen sich ab und strecken sich; der Hase fliegt, setzt vorn auf (rechts
    /// kurz nach links) und zieht hinten unter dem Bauch nach. Langsam ein kleiner Hopser, schnell ein flacher weiter Satz.
    /// </summary>
    private static void Hop(AnimalPose pose, Gait gait, float p, float move, float run)
    {
        float stoop = Stoop(pose, gait), tau = MathF.Tau, stride = gait.Stride * (1 + 1.4f * run) / gait.LegLength;
        float Mix(float slow, float fast) => Lerp(slow, fast, run) * move;
        // Zeiten im Umlauf: hinten am Boden von 0 bis hindOff, vorn ab foreOn
        float hindOff = Lerp(0.38f, 0.2f, run), foreOn = Lerp(0.58f, 0.54f, run), foreStay = Lerp(0.26f, 0.12f, run);
        float hindWay = MathF.Min(stride * hindOff, 2f) * move, foreWay = MathF.Min(stride * foreStay, 1.1f) * move;

        // Rumpf: beim Abstoßen hebt sich die Brust, beim Landen das Hinterteil. Er fliegt nach dem Abstoß weit und nach den Vorderläufen kurz
        float tilt = Mix(-0.1f, -0.1f) + Mix(0.16f, 0.24f) * MathF.Cos((p - Lerp(0.36f, 0.27f, run)) * tau) - 0.3f * stoop;
        float lift = Mix(0.34f, 0.7f) * Hill(p, hindOff - 0.08f, foreOn + 0.05f) + Mix(0.12f, 0.2f) * Hill(p, foreOn + foreStay - 0.05f, 1.14f) - 0.03f * move - 0.1f * stoop;
        pose[Joint.Body] += new Vector3(tilt, 0, 0);
        pose.Offset = new Vector3(0, lift * gait.LegLength, 0);

        float loin = -MathF.Cos((p - 0.02f) * tau); // −1: Hinterläufe unter dem Bauch, 1: weit nach hinten gestreckt
        FigureBuilder.Both(s =>
        {
            float late = s > 0 ? Lerp(0.03f, 0.06f, run) : 0, mid = HopFront.Foot.Y + Mix(-0.02f, -0.06f);
            var (at, air) = Swing(p - foreOn - late, foreStay, HopFront.Foot.X, mid - foreWay / 2, mid + foreWay / 2, Mix(0.36f, 0.5f), Mix(1.4f, 3f));
            at.X += 0.7f * MathF.Max(0, lift) * MathF.Min(1, air * 2); // im Flug hebt der Rumpf die Füße mit
            Bend(pose, gait, HopFront, s < 0 ? Joint.FrontLeft : Joint.FrontRight, at, HopBody, tilt, lift, 0, -0.9f * air * move, 0);
            // hinten beide zugleich, vorn an den Vorderläufen vorbei
            float land = HopHind.Foot.Y - Mix(0.5f, 0.6f);
            (at, air) = Swing(p, hindOff, HopHind.Foot.X, land, land + hindWay, Mix(0.36f, 0.66f), Mix(2.4f, 4.6f));
            at += new Vector2(0.95f * MathF.Max(0, lift) * MathF.Min(1, air * 2), Mix(0.3f, 1.3f) * Hill(p, hindOff, foreOn + 0.16f)); // nach dem Abstoß lang gestreckt
            Bend(pose, gait, HopHind, s < 0 ? Joint.BackLeft : Joint.BackRight, at, HopBody, tilt, lift, Mix(0.14f, 0.24f) * loin, 0, MathF.Min(1, air * 1.6f) * move);
        });

        // Der Kopf bleibt ruhig, während der Rumpf wippt; im Lauf streckt er sich vor und die Löffel liegen an
        pose[Joint.Neck] += new Vector3((stoop > 0 ? 0 : -0.75f * tilt) - 0.42f * run * move, 0, 0);
        pose[Joint.Head] += new Vector3(0.36f * run * move, 0, 0);
        float ears = 0.12f * move * MathF.Sin((p - 0.1f) * tau) + 1.15f * run * move;
        pose[Joint.EarLeft] += new Vector3(ears, 0, 0);
        pose[Joint.EarRight] += new Vector3(ears * 0.96f, 0, 0);
    }

    /// <summary>Weicher Hügel 0 → 1 → 0 zwischen zwei Zeiten eines Umlaufs, auch über das Ende hinweg.</summary>
    private static float Hill(float p, float from, float to)
    {
        float t = (p - from - MathF.Floor(p - from)) / (to - from);
        return t < 1 ? MathF.Pow(MathF.Sin(t * MathF.PI), 2) : 0;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    // ---------------- Zwei Beine ----------------

    /// <summary>
    /// Hühnergang: Die Füße stehen fest am Boden, die Knie sind gebeugt, der Kopf bleibt stehen und ruckt dann vor. Im Lauf lehnt es sich vor
    /// und schlägt mit halb offenen Flügeln, in der Luft (<paramref name="air"/>) mit ganz offenen. Beim Picken kippt der ganze Rumpf mit.
    /// </summary>
    private static void Strut(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, float air)
    {
        float stoop = Stoop(pose, gait), duty = 0.62f - 0.26f * run, way = MathF.Min(stride / gait.LegLength * duty, 1.35f) * move;
        float two = MathF.Cos((p - duty / 2) * 2 * MathF.Tau); // 1, wenn ein Fuß mitten unter dem Körper steht
        float tilt = -0.72f * stoop - 0.16f * run * move;
        // so tief, dass das Bein vorn und hinten im Schritt noch bis zum Boden reicht
        float reach = BirdLeg.Reach * 0.985f, tall = MathF.Sqrt(reach * reach - way * way / 4) - (BirdLeg.Hip.X - BirdLeg.Foot.X);
        float lift = MathF.Min(0, tall) * move + (0.02f * (1 - run) - 0.05f * run) * two * move + 0.02f * run * move - 0.1f * stoop;
        pose[Joint.Body] += new Vector3(tilt, 0, MathF.Sin(p * MathF.Tau) * 0.035f * move);
        pose.Offset = new Vector3(0, lift * gait.LegLength, 0);
        FigureBuilder.Both(s =>
        {
            float ahead = BirdLeg.Foot.Y - 0.12f * run * move;
            var (at, swing) = Swing(p - (s < 0 ? 0 : 0.5f), duty, BirdLeg.Foot.X, ahead - way / 2, ahead + way / 2, (0.44f + 0.1f * run) * move, 0.9f * way);
            at += new Vector2(0.18f, 0.1f) * air * (1 - move); // im Flattern baumeln die Beine
            Bend(pose, gait, BirdLeg, s < 0 ? Joint.BackLeft : Joint.BackRight, at, BirdBody, tilt, lift, 0, -0.6f * swing * move, 0);
        });

        // Der Kopf bleibt stehen, während der Körper geht, und ruckt dann vor
        float jerk = p * 2 % 1, nod = (jerk < 0.7f ? 1 - 2 * jerk / 0.7f : -1 + 2 * (jerk - 0.7f) / 0.3f) * move * (1 - run * 0.65f);
        pose[Joint.Neck] += new Vector3(-0.32f * nod - 0.34f * run * move, 0, 0);
        pose[Joint.Head] += new Vector3(0.32f * nod + 0.42f * run * move, 0, 0);

        // Flügel: aufklappen (Roll), nach außen schwenken (Gier) und schlagen (Nick)
        float open = MathF.Max(0.55f * run * move, air), beat = (float)System.Math.Sin(time * 26) * open;
        pose[Joint.WingLeft] = new Vector3(-0.15f * open - 0.6f * beat, -0.95f * open, -1.0f * open);
        pose[Joint.WingRight] = new Vector3(-0.15f * open - 0.6f * beat, 0.95f * open, 1.0f * open);
        pose[Joint.Tail] += new Vector3(0.25f * run * move, 0, 0);
    }

    // ---------------- Liegen ----------------

    /// <summary>Kadaver: Beine schlaff und leicht angewinkelt, der Kopf hängt, die Augen sind zu.</summary>
    public static void Lying(AnimalPose pose, Gait gait)
    {
        pose.Clear();
        pose.Blink = 1;
        pose[Joint.Neck] = new Vector3(-0.35f, 0, -0.3f * gait.LieTurn);
        pose[Joint.Head] = new Vector3(-0.2f, 0, -0.7f * gait.LieTurn);
        pose[Joint.Tail] = new Vector3(0.1f, 0, 0);
        foreach (var (upper, lower, foot, front, walk, _) in Quadruped)
        {
            float vary = walk * 0.35f;
            pose[upper] = new Vector3((front ? 0.42f : -0.3f) - vary * (front ? 0.6f : -0.6f), 0, 0);
            pose[lower] = new Vector3(front ? -0.55f + vary : 0.2f, 0, 0);
            pose[foot] = new Vector3(-0.35f, 0, 0);
        }
    }
}
