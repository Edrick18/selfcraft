using System.Numerics;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Haltung eines Insassen, von seinen Füßen aus (rechts, hoch, nach hinten; vorn ist −Z), in Blöcken und Bogenmaß.
/// <paramref name="Lean"/>: der Rumpf neigt sich nach vorn, <paramref name="Twist"/>: er dreht sich nach links. Die Hände sind null, wenn sie nichts am
/// Boot greifen; dann liegen sie auf den Schenkeln oder halten, was der Spieler in der Hand hat. <paramref name="Kneel"/>: Er kniet, sonst sitzt er.
/// <paramref name="Splay"/>: So weit zeigt jedes Bein nach außen.
/// </summary>
public readonly record struct SeatPose(float HipHeight, float Lean, float Twist, Vector3? HandRight, Vector3? HandLeft, Vector3 FootRight, Vector3 FootLeft, bool Kneel,
    float Splay = 0.07f);

/// <summary>
/// Wie Riemen, Paddel, Pinne und Rad sich bewegen und wo die Hände dabei sind. Boot (<c>BoatRig</c>) und Figur (<c>PlayerModel.Boat</c>) fragen
/// beide hier, darum liegen die Hände immer am Griff. Gerudert wird mit dem Gesicht nach vorn: Die Griffe werden weggeschoben, die Blätter ziehen
/// nach hinten durchs Wasser, danach schwingen sie flach darüber zurück.
/// </summary>
public static class BoatMotion
{
    /// <summary>Oberkante der Sitzbank über den Füßen.</summary>
    public const float Bench = 0.2f;

    /// <summary>So viel tiefer als im Stehen sind Kopf und Augen im Sitzen (Hüfte der Figur 0,76 über dem Boden).</summary>
    public const float SeatDrop = 0.44f;

    /// <summary>Hüftgelenk über den Füßen: auf der Bank, kniend und auf dem Deck sitzend.</summary>
    private const float BenchHip = 0.76f - SeatDrop, KneelHip = 0.34f, DeckHip = 0.15f;

    /// <summary>Wie weit ein Arm reicht, von der Schulter bis in die Faust.</summary>
    public const float ArmReach = 0.69f;

    /// <summary>Schulter der Figur: seitlicher Abstand und Höhe über der Hüfte.</summary>
    public const float ShoulderSide = 0.33f, ShoulderAboveHip = 0.62f;

    // ---------------- Takt ----------------

    /// <summary>Wie tief das Blatt gerade eintaucht (0 bis 1) und wie hoch es über das Wasser schwingt (0 bis 1).</summary>
    public static (float Dip, float Lift) Beat(float stroke)
    {
        const float pull = (float)BoatBody.StrokePull;
        if (stroke < pull) return (MathF.Pow(MathF.Max(0, MathF.Sin(stroke / pull * MathF.PI)), 0.6f), 0); // am Ende des Zugs läge der Sinus gerundet unter 0, und die Potenz wäre keine Zahl
        return (0, MathF.Pow(MathF.Max(0, MathF.Sin((stroke - pull) / (1 - pull) * MathF.PI)), 0.7f));
    }

    /// <summary>1, wenn das Blatt ganz vorn ist, −1 ganz hinten.</summary>
    private static float Fore(float stroke) => MathF.Cos(stroke * MathF.Tau);

    /// <summary>Anteil einer Seite am Zug: Beim Wenden zieht der äußere Riemen, der innere macht wenig und schiebt bei vollem Ausschlag zurück.</summary>
    public static float Share(float rudder, int side) => 1 - 1.5f * MathF.Max(0, rudder * side);

    // ---------------- Riemen ----------------

    /// <summary>Griffhöhe über den Füßen: Blatt im Wasser, an der Wasserfläche und darüber.</summary>
    private const float HandleDeep = 0.675f, HandleLevel = 0.625f, HandleHigh = 0.55f;
    private const float HandleSide = 0.21f, HandleFore = -0.47f, HandleSweep = 0.18f;

    /// <summary>
    /// Die Dolle steht so weit vor den Füßen dessen, der rudert, und ein Stück vor den Händen: Die Blätter holen weit vorn aus und ziehen bis neben ihn,
    /// darum sieht er sie arbeiten.
    /// </summary>
    public const float OarlockFore = -0.67f;

    /// <summary>Faust am Griff des Riemens; <paramref name="side"/> +1 rechts, −1 links.</summary>
    public static Vector3 OarHandle(float stroke, float rudder, int side)
    {
        var (dip, lift) = Beat(stroke);
        float share = Share(rudder, side);
        float y = HandleLevel + (HandleDeep - HandleLevel) * dip + (HandleHigh - HandleLevel) * lift;
        return new Vector3(side * HandleSide, y, HandleFore + HandleSweep * Fore(stroke) * share);
    }

    /// <summary>Höhe der Dolle, damit das Blatt beim Zug <paramref name="depth"/> hoch über dem Bootsboden liegt, also im Wasser.</summary>
    /// <param name="floor">Höhe der Füße.</param>
    /// <param name="lever">Wievielmal so weit wie die Hand das Blatt von der Dolle weg ist.</param>
    public static float OarlockHeight(float floor, float lever, float depth) => (depth + lever * (floor + HandleDeep)) / (1 + lever);

    /// <summary>Drehung des Blatts um den Schaft: senkrecht im Wasser, flach auf dem Rückweg.</summary>
    public static float Feather(float stroke)
    {
        const float pull = (float)BoatBody.StrokePull, turn = 0.09f;
        if (stroke < pull) return 0;
        float t = stroke - pull, left = 1 - stroke;
        return MathF.PI / 2 * 0.86f * MathF.Min(1, MathF.Min(t, left) / turn);
    }

    // ---------------- Paddel ----------------

    /// <summary>Länge des Paddels vom Knauf bis zur Spitze des Blatts und wie weit die untere Hand vom Knauf weg greift.</summary>
    public const float PaddleLength = 1.72f, PaddleGrip = 0.6f;

    /// <summary>
    /// Knauf und Richtung zum Blatt. <paramref name="side"/>: 1 rechts am Floß, −1 links, dazwischen geht das Paddel vorn hinüber.
    /// </summary>
    public static (Vector3 Knob, Vector3 Along) Paddle(float stroke, float side)
    {
        var (dip, lift) = Beat(stroke);
        float fore = Fore(stroke), over = 1 - side * side;
        var knob = new Vector3(0.13f * side, 0.84f + 0.04f * lift, -0.43f + 0.06f * fore);
        var blade = new Vector3(1.2f * side, -0.13f - 0.24f * dip + 0.33f * lift + 0.9f * over, -0.42f - 0.55f * fore - 0.9f * over);
        return (knob, Vector3.Normalize(blade - knob));
    }

    /// <summary>Auf welcher Seite gepaddelt wird: außen in der Kurve; geradeaus bleibt es, wo es ist. Der Wechsel dauert gut eine halbe Sekunde.</summary>
    public static float PaddleSide(float side, float rudder, float dt)
    {
        float goal = rudder > 0.25f ? -1 : rudder < -0.25f ? 1 : side >= 0 ? 1 : -1;
        float step = dt / 0.3f;
        return MathF.Abs(goal - side) <= step ? goal : side + MathF.Sign(goal - side) * step;
    }

    // ---------------- Segel ----------------

    /// <summary>
    /// Wie das Segel zum Wind steht. <paramref name="wind"/>: Richtung im Rahmen des Boots, in die er weht (0 nach vorn, positiv nach links).
    /// Boom: Winkel des Baums um den Mast (0 nach hinten, positiv: das Ende nach rechts), er weht nach Lee, bis die Schot ihn hält.
    /// Belly: Bauch als Anteil des vollen, mit dem Vorzeichen seiner Seite. Flutter: Weht der Wind fast von vorn, schlägt das Tuch.
    /// </summary>
    public static (float Boom, float Belly, float Flutter) SailTrim(float wind, float gust)
    {
        wind = MathF.IEEERemainder(wind, MathF.Tau);
        float off = MathF.Abs(wind), lee = wind > 0 ? -1 : 1;
        float open = System.Math.Clamp((MathF.PI - off) * 0.5f, 0.1f, 1.35f);
        float draws = Smooth((MathF.PI - off - 0.35f) / 0.4f); // 0: das Boot liegt im Wind
        float power = MathF.Min(1.25f, 0.35f + 0.65f * MathF.Max(0, gust));
        return (lee * open * (0.35f + 0.65f * draws), lee * draws * power, (1 - draws) * MathF.Min(1, 0.25f + gust * 0.75f));
    }

    // ---------------- Pinne und Rad ----------------

    /// <summary>Ruderschaft und Griff der Pinne, von den Füßen dessen aus, der steuert.</summary>
    public static readonly Vector3 TillerPivot = new(0, 0.62f, 0.8f), TillerGrip = new(0.34f, 0.6f, 0.18f);

    /// <summary>Ausschlag der Pinne und des Ruderblatts bei vollem Ruder.</summary>
    public const float TillerSwing = 0.2f;

    /// <summary>Winkel des Ruders um die Hochachse (positiv nach links wie jede Drehung um Y): nach rechts gesteuert geht das Blatt nach rechts, die Pinne nach links.</summary>
    public static float RudderAngle(float rudder) => rudder * TillerSwing;

    public static Vector3 Tiller(float rudder)
    {
        var arm = TillerGrip - TillerPivot;
        return TillerPivot + Vector3.Transform(arm, Quaternion.CreateFromAxisAngle(Vector3.UnitY, RudderAngle(rudder)));
    }

    /// <summary>Mitte des Steuerrads, von den Füßen aus, seine Neigung (oben nach vorn) und der Abstand der Hände von der Nabe.</summary>
    public static readonly Vector3 HelmCentre = new(0, 0.66f, -0.47f);
    public const float HelmTilt = 0.42f, HelmGrip = 0.165f;

    /// <summary>Drehung des Steuerrads, vom Platz aus gesehen im Uhrzeigersinn.</summary>
    public static float HelmTurn(float rudder) => rudder * 1.05f;

    public static Vector3 Helm(float rudder, int side)
    {
        float a = (side > 0 ? 0.25f : MathF.PI - 0.25f) - HelmTurn(rudder);
        var flat = new Vector3(MathF.Cos(a) * HelmGrip, MathF.Sin(a) * HelmGrip, 0);
        return HelmCentre + Vector3.Transform(flat, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -HelmTilt));
    }

    // ---------------- Haltung ----------------

    /// <param name="paddleSide">Nur beim Paddeln: auf welcher Seite das Blatt ist (<see cref="Paddle"/>).</param>
    public static SeatPose Pose(BoatDrive drive, bool driver, float stroke, float rudder, float paddleSide = 1)
    {
        Vector3 foot(int side, float x, float z) => new(side * x, 0, z);
        if (!driver)
            return drive == BoatDrive.Paddle
                ? new(DeckHip, -0.02f, 0, null, null, foot(1, 0.14f, -0.5f), foot(-1, 0.14f, -0.46f), false)
                : drive == BoatDrive.Steam // die vorderen Bänke stehen dort, wo der Rumpf schon schmaler wird
                    ? new(BenchHip, -0.04f, 0, null, null, foot(1, 0.1f, -0.32f), foot(-1, 0.1f, -0.29f), false)
                    : new(BenchHip, -0.04f, 0, null, null, foot(1, 0.14f, -0.42f), foot(-1, 0.14f, -0.38f), false);
        switch (drive)
        {
            case BoatDrive.Paddle:
            {
                var (knob, along) = Paddle(stroke, paddleSide);
                var low = knob + along * PaddleGrip;
                float right = Smooth((paddleSide + 0.3f) / 0.6f); // welche Hand unten greift, wechselt vorn vor der Brust
                float fore = Fore(stroke);
                return new(KneelHip, 0.12f + 0.09f * fore, paddleSide * 0.2f * fore, Vector3.Lerp(knob, low, right), Vector3.Lerp(low, knob, right),
                    foot(1, 0.15f, 0.2f), foot(-1, 0.15f, 0.2f), true);
            }
            case BoatDrive.Oars:
            {
                Vector3 r = OarHandle(stroke, rudder, 1), l = OarHandle(stroke, rudder, -1);
                float push = (HandleFore - (r.Z + l.Z) / 2) / HandleSweep; // 1: ganz weggeschoben
                return new(BenchHip, 0.12f + 0.2f * push, (r.Z - l.Z) * 0.5f, r, l, foot(1, 0.15f, -0.44f), foot(-1, 0.15f, -0.44f), false);
            }
            case BoatDrive.Sail:
                return new(BenchHip, 0.02f, -0.12f - 0.1f * rudder, Tiller(rudder), null, foot(1, 0.16f, -0.36f), foot(-1, 0.15f, -0.44f), false);
            default:
                return new(BenchHip, 0.04f, 0, Helm(rudder, 1), Helm(rudder, -1), foot(1, 0.13f, -0.42f), foot(-1, 0.13f, -0.38f), false);
        }
    }

    /// <summary>So weit zeigen die Beine im Ausguck nach außen, so weit vor dem Körper stehen die Füße: auf der Saling, neben dem Mast.</summary>
    private const float CrowSplay = 0.5f, CrowFoot = 0.3f;

    /// <summary>So weit dreht der Rumpf im Ausguck höchstens zur Seite; weiter herum stieße ein Arm an den Mast.</summary>
    public const float CrowTurn = 0.25f;

    /// <summary>Im Ausguck: Er hockt hinter dem Mast und hat ihn zwischen den Knien. Nur der Rumpf dreht sich mit dem Blick, die Füße bleiben stehen.</summary>
    /// <param name="turn">Blick aus der Fahrtrichtung, nach links (Rad).</param>
    public static SeatPose Crow(float turn)
    {
        float side = 0.13f + CrowFoot * MathF.Tan(CrowSplay); // von der Hüfte aus schräg nach vorn
        return new(BenchHip, -0.02f, System.Math.Clamp(turn, -CrowTurn, CrowTurn), null, null, new(side, 0, -CrowFoot), new(-side, 0, -CrowFoot), false, CrowSplay);
    }

    private static float Smooth(float t)
    {
        t = System.Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
