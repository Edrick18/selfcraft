using System.Numerics;
using Selfcraft.Core.Content.Animals;

namespace Selfcraft.Core.Figures;

public static partial class AnimalMotion
{
    /// <summary>So lange (Sekunden) gleitet ein Haustier in eine Haltung hinein.</summary>
    public static double PetBlend(PetPose into) => into switch
    {
        PetPose.Bark or PetPose.Scratch => 0.18,
        PetPose.Lie => 0.7,
        PetPose.Sleep => 1.1,
        PetPose.Sit or PetPose.Beg or PetPose.Groom => 0.5,
        _ => 0.35,
    };

    /// <summary>
    /// Ein Hund frisst: Die Vorderläufe geben weit nach, der Hals geht schräg nach vorn hinunter, und der Kopf bleibt vor der Brust. (<see cref="Feed"/> passt zu langen Hälsen;
    /// ein Hund steckte damit den Kopf zwischen die Läufe.)
    /// </summary>
    private static void EatFromBowl(AnimalPose pose, Gait gait, float eat, double time, int seed)
    {
        float look = Pulse(time, 8.1, 1.6, seed * 1.3);
        eat *= 1 - 0.7f * look;
        const float Tilt = -0.3f, Drop = -0.2f, Nod = 0.3f, Over = 0.1f;
        Vector3 body = gait.At(Joint.Body), neck = gait.At(Joint.Neck), head = gait.At(Joint.Head);
        var mouth = Turn(gait.Mouth - head, Nod) + head - neck;
        var root = Turn(neck - body, Tilt) + body + new Vector3(0, Drop * gait.LegLength, 0);
        float reach = MathF.Sqrt(mouth.Y * mouth.Y + mouth.Z * mouth.Z);
        float down = MathF.Asin(System.Math.Clamp((Over - root.Y) / reach, -0.9f, 0.9f)) - MathF.Atan2(mouth.Y, -mouth.Z) - Tilt;
        Plant(pose, gait, Tilt * eat, Drop * eat, 0, Firm(eat));
        float tear = Pulse(time, 3.1, 0.5, seed * 0.7), chew = 0.5f + 0.5f * (float)System.Math.Sin(time * 9 + seed);
        pose[Joint.Neck] += new Vector3((down + 0.1f * tear + 0.03f * chew) * eat, 0, 0);
        pose[Joint.Head] += new Vector3(Nod * eat, 0.12f * (float)System.Math.Sin(time * 19) * tear * eat, 0.15f * tear * eat);
        pose[Joint.Jaw] += new Vector3(-0.22f * chew * eat, 0, 0);

        static Vector3 Turn(Vector3 v, float a) => new(v.X, v.Y * MathF.Cos(a) - v.Z * MathF.Sin(a), v.Y * MathF.Sin(a) + v.Z * MathF.Cos(a));
    }

    /// <summary>Wie tief der Bauch im Stehen unter dem Drehpunkt des Rumpfs liegt, so weit kann es sich also hinlegen (Beinlängen).</summary>
    private static float BellyOf(bool cat, bool young) => cat ? young ? 0.72f : 0.77f : young ? 0.66f : 0.74f;

    /// <summary>
    /// Haltung eines Hunds oder einer Katze über dem Stand aus <see cref="Set"/>. <paramref name="t"/>: Sekunden seit dem Beginn der Haltung; <paramref name="happy"/>
    /// 0 bis 1: Der Hund wedelt mit dem ganzen Hinterteil, die Katze trägt den Schwanz steil hoch.
    /// </summary>
    public static void Pet(AnimalPose pose, Gait gait, PetPose what, bool cat, bool young, float happy, double speed, double time, double t, int seed)
    {
        if (gait.FrontLimb is null || gait.BackLimb is null) return;
        float still = 1 - Coat.Step(0.05f, 0.7f, (float)speed), breath = (float)System.Math.Sin(time * (cat ? 2.4 : 1.9) + seed);
        bool rests = what is PetPose.Lie or PetPose.Sleep, sits = what is PetPose.Sit or PetPose.Beg or PetPose.Groom or PetPose.Scratch;
        if (what != PetPose.None && still < 0.5f && (rests || sits)) return; // wer läuft, sitzt nicht
        int side = (seed & 1) == 0 ? 1 : -1;
        float belly = BellyOf(cat, young);
        switch (what)
        {
            case PetPose.Sit or PetPose.Beg or PetPose.Groom or PetPose.Scratch:
            {
                float tilt = cat ? 0.64f : 0.85f, lift = cat ? -0.345f : -0.31f;
                var lifted = Vector2.Zero;
                Joint busy = Joint.Body;
                if (what == PetPose.Groom) (busy, lifted) = (side > 0 ? Joint.FrontRight : Joint.FrontLeft, new Vector2(0.56f + 0.07f * (float)System.Math.Sin(t * 9), 0.03f));
                if (what == PetPose.Scratch) (busy, lifted) = (side > 0 ? Joint.BackRight : Joint.BackLeft, new Vector2(1.02f + 0.1f * (float)System.Math.Sin(t * 42), -1.02f));
                Fold(pose, gait, tilt, lift, new Vector2(0, cat ? 0.13f : 0.1f), 0, new Vector2(0, -0.36f), 1, busy, lifted);
                pose[Joint.Neck] += new Vector3(-0.5f * tilt + 0.012f * breath, 0, 0);
                pose[Joint.Head] += new Vector3(-0.42f * tilt, 0, 0);
                if (what == PetPose.Beg)
                {
                    pose[Joint.Neck] *= new Vector3(1, 0.2f, 1);
                    pose[Joint.Head] = new Vector3(pose[Joint.Head].X + 0.34f, 0.15f * pose[Joint.Head].Y, 0.24f * (float)System.Math.Sin(t * 0.9 + seed)); // sieht hoch und legt den Kopf schief
                }
                if (what == PetPose.Groom)
                {
                    pose[Joint.Neck] = new Vector3(pose[Joint.Neck].X - 0.5f, -0.24f * side, 0);
                    pose[Joint.Head] = new Vector3(pose[Joint.Head].X - 0.5f + 0.13f * (float)System.Math.Sin(t * 9 + 1), -0.2f * side, -0.2f * side);
                    pose[Joint.Jaw] = new Vector3(-0.14f, 0, 0);
                    pose.Blink = 1;
                }
                if (what == PetPose.Scratch)
                {
                    pose[Joint.Neck] = new Vector3(pose[Joint.Neck].X - 0.35f, -0.42f * side, 0);
                    pose[Joint.Head] = new Vector3(pose[Joint.Head].X, -0.3f * side, 0.42f * side + 0.03f * (float)System.Math.Sin(t * 42));
                    pose.Blink = 1;
                }
                if (cat) Wrap(pose, gait, tilt, side, 0.1f * (float)System.Math.Sin(time * 1.3 + seed));
                else Trail(pose, gait, tilt, -0.4f, 0.02f, happy, time);
                break;
            }
            case PetPose.Lie:
                // Der Hund streckt die Vorderläufe aus, die Katze schlägt sie unter die Brust
                Fold(pose, gait, 0, -belly, cat ? new Vector2(0, 0.18f) : new Vector2(0, -0.72f), cat ? -1 : 0, new Vector2(0, -0.3f), 1);
                pose[Joint.Neck] += new Vector3((cat ? 0.05f : 0.1f) + 0.014f * breath, 0, 0);
                if (!cat && happy < 0.3f) // hechelt ab und zu
                {
                    float pant = Coat.Step(0.25f, 0.5f, (float)System.Math.Sin(time * 0.23 + seed));
                    pose[Joint.Jaw] += new Vector3(-(0.16f + 0.07f * (float)System.Math.Sin(time * 17)) * pant, 0, 0);
                }
                if (cat) Wrap(pose, gait, 0, side, 0.16f * (float)System.Math.Sin(time * 0.9 + seed));
                else Trail(pose, gait, 0, -0.55f, 0, happy, time);
                pose.Squash = new Vector3(1 + 0.012f * breath, 1, 1);
                break;
            case PetPose.Sleep:
            {
                // zusammengerollt: Kopf und Schwanz liegen auf derselben Seite, es atmet langsam und zuckt manchmal im Traum
                float dream = Pulse(time, 19, 2.2, seed * 3.7), slow = (float)System.Math.Sin(time * 1.1 + seed), kick = dream * (float)System.Math.Sin(time * 23);
                Fold(pose, gait, 0, -belly, new Vector2(0, 0.12f + 0.05f * kick), -1, new Vector2(0, -0.3f), 1);
                pose[Joint.Neck] = new Vector3(cat ? -0.62f : -0.66f, -0.78f * side, 0);
                pose[Joint.Head] = new Vector3(cat ? 0.3f : 0.36f, -0.62f * side, -0.16f * side);
                pose[Joint.Jaw] = Vector3.Zero;
                pose[Joint.EarLeft] = pose[Joint.EarRight] = new Vector3(0.16f + 0.2f * kick, 0, 0);
                Wrap(pose, gait, 0, side, 0);
                pose.Blink = 1;
                pose.Squash = new Vector3(1 + 0.024f * slow, 1 + 0.012f * slow, 1);
                break;
            }
            case PetPose.Stretch:
            {
                float far = Coat.Step(0, 0.6f, (float)t);
                Fold(pose, gait, -0.42f * far, -0.2f * far, new Vector2(0, -0.58f * far), 0, Vector2.Zero, -1);
                pose[Joint.Neck] = new Vector3(0.55f * far, 0, 0);
                pose[Joint.Head] = new Vector3(0.18f * far, 0, 0);
                float yawn = Coat.Step(0.5f, 0.9f, (float)t) * (1 - Coat.Step(1.5f, 1.9f, (float)t));
                pose[Joint.Jaw] = new Vector3(-0.75f * yawn, 0, 0);
                if (yawn > 0.3f) pose.Blink = 1;
                Carry(pose, gait, -0.42f * far, cat ? 1.2f : 0.5f);
                break;
            }
            case PetPose.Bow:
            {
                float hop = MathF.Max(0, (float)System.Math.Sin(t * 6.5));
                Fold(pose, gait, -0.46f, -0.22f + 0.05f * hop, new Vector2(0, -0.58f), 0, Vector2.Zero, -1);
                pose[Joint.Neck] = new Vector3(0.62f, 0.2f * (float)System.Math.Sin(t * 3.1), 0);
                pose[Joint.Head] = new Vector3(0.05f, 0, 0.16f * (float)System.Math.Sin(t * 3.1));
                pose[Joint.Jaw] = new Vector3(-0.2f, 0, 0);
                Carry(pose, gait, -0.46f, 0.9f);
                happy = 1;
                break;
            }
            case PetPose.Point:
            {
                var leg = side > 0 ? Joint.FrontRight : Joint.FrontLeft;
                Fold(pose, gait, -0.05f, -0.03f, Vector2.Zero, 1, Vector2.Zero, -1, leg, new Vector2(0.36f, 0.14f));
                pose[Joint.Neck] = new Vector3(-0.2f, 0, 0);
                pose[Joint.Head] = new Vector3(0.18f, 0, 0);
                Carry(pose, gait, -0.05f, 0.12f);
                pose.Blink = 0;
                return; // starr bis in die Schwanzspitze
            }
            case PetPose.Crouch:
            {
                float low = 0.27f * still + 0.12f * (1 - still), wiggle = cat ? still * 0.07f * (float)System.Math.Sin(t * 13) * Coat.Step(0.6f, 1.1f, (float)t) : 0; // vor dem Sprung wackelt das Hinterteil
                if (still > 0.5f) Fold(pose, gait, 0, -low, new Vector2(0, 0.05f), -1, new Vector2(0, -0.1f), -1);
                else
                {
                    pose.Offset -= new Vector3(0, low * gait.LegLength, 0);
                    foreach (var (upper, _) in Legs) pose.Shift(upper, pose.ShiftOf(upper) + new Vector3(0, low * gait.LegLength, 0));
                }
                pose[Joint.Body] += new Vector3(0, wiggle, 0);
                pose[Joint.Neck] = new Vector3(-0.3f, 0, 0);
                pose[Joint.Head] = new Vector3(0.28f, 0, 0);
                Carry(pose, gait, 0, -0.35f);
                pose[Joint.TailTip] += new Vector3(0, 0.5f * (float)System.Math.Sin(time * 7), 0);
                return;
            }
            case PetPose.Bark:
            {
                // jeder Laut stößt den Kopf vor und hebt die Vorderhand
                float beat = MathF.Pow(MathF.Max(0, (float)System.Math.Sin(t * 13.5)), 0.7f);
                if (still > 0.5f) Fold(pose, gait, 0.07f * beat, 0.015f * beat, Vector2.Zero, 1, Vector2.Zero, -1);
                pose[Joint.Neck] = new Vector3(0.16f + 0.2f * beat, 0, 0);
                pose[Joint.Head] = new Vector3(0.02f + 0.12f * beat, 0, 0);
                pose[Joint.Jaw] = new Vector3(cat ? -0.3f * beat : -0.5f * beat, 0, 0);
                pose[Joint.EarLeft] += new Vector3(0.16f * beat, 0, 0);
                pose[Joint.EarRight] += new Vector3(0.16f * beat, 0, 0);
                Carry(pose, gait, 0, 0.45f);
                break;
            }
            case PetPose.Eat:
                if (cat) Feed(pose, gait, still, time, seed);
                else EatFromBowl(pose, gait, still, time, seed);
                break;
        }
        if (happy <= 0 || what == PetPose.Sleep) return;
        if (cat)
        {
            if (!rests && !sits) // steil nach oben, die Spitze schlägt um
            {
                Carry(pose, gait, 0, 1.35f, happy);
                pose[Joint.TailTip] += new Vector3(-0.3f * happy, 0.35f * happy * (float)System.Math.Sin(time * 3 + seed), 0);
            }
            return;
        }
        // Wedeln: erst das Hinterteil, dann die Rute, die Spitze kommt nach
        float wag = (float)System.Math.Sin(time * 15 + seed), late = (float)System.Math.Sin(time * 15 + seed - 1.1);
        if (!rests) pose[Joint.Tail] += new Vector3(-0.3f * happy * (sits ? 0 : 1), 0, 0);
        pose[Joint.Tail] += new Vector3(0, (rests ? 0.5f : 0.72f) * happy * wag, 0);
        pose[Joint.TailTip] += new Vector3(0, 0.45f * happy * late, 0);
        if (!rests && !sits && still > 0.5f)
        {
            pose[Joint.Body] += new Vector3(0, 0.05f * happy * wag, 0);
            pose[Joint.EarLeft] += new Vector3(0.22f * happy, 0, 0);
            pose[Joint.EarRight] += new Vector3(0.22f * happy, 0, 0);
        }
    }

    /// <summary>
    /// Neigt und senkt den Rumpf und stellt jeden Fuß an seinen Platz. <paramref name="front"/> und <paramref name="back"/>: um so viel sind die Füße gegen den Stand
    /// versetzt (Höhe, Z, Beinlängen); mit <paramref name="backKnee"/> 1 klappt das Hinterbein unter den Bauch wie beim Sitzen. <paramref name="busy"/>: Dieses Bein
    /// tut etwas anderes, sein Fuß ist um <paramref name="busyBy"/> versetzt.
    /// </summary>
    private static void Fold(AnimalPose pose, Gait gait, float tilt, float lift, Vector2 front, int frontKnee, Vector2 back, int backKnee, Joint busy = Joint.Body, Vector2 busyBy = default)
    {
        pose[Joint.Body] += new Vector3(tilt, 0, 0);
        pose.Offset += new Vector3(0, lift, 0) * gait.LegLength;
        foreach (var (upper, isFront) in Legs)
        {
            if ((isFront ? gait.FrontLimb : gait.BackLimb) is not { } limb) continue;
            bool other = upper == busy;
            var by = other ? busyBy : isFront ? front : back;
            Bend(pose, gait, limb, upper, limb.Foot + by, gait.BodyAt, tilt, lift, 0, other ? isFront ? -1.1f : 0.5f : 0, 0, other ? 1 : isFront ? frontKnee : backKnee);
        }
    }

    /// <summary>Steigung des Schwanzes im Stand, Wurzel und Spitze (Rad, positiv: nach oben).</summary>
    private static (float Root, float Tip) TailRest(Gait gait)
    {
        Vector3 root = gait.At(Joint.Tail), knee = gait.At(Joint.TailTip), end = gait.TailEnd;
        return (MathF.Atan2(knee.Y - root.Y, knee.Z - root.Z), MathF.Atan2(end.Y - knee.Y, end.Z - knee.Z));
    }

    /// <summary>Ringelrute: Sie bleibt in jeder Haltung auf dem Rücken liegen.</summary>
    private static bool Curled(Gait gait) => TailRest(gait).Root > 1;

    /// <summary>Trägt den Schwanz mit dieser Steigung in gerader Linie.</summary>
    private static void Carry(AnimalPose pose, Gait gait, float tilt, float slope, float share = 1)
    {
        if (Curled(gait)) return;
        var (root, tip) = TailRest(gait);
        float a = root - tilt - slope;
        pose[Joint.Tail] = Vector3.Lerp(pose[Joint.Tail], new Vector3(a, pose[Joint.Tail].Y, 0), share);
        pose[Joint.TailTip] = Vector3.Lerp(pose[Joint.TailTip], new Vector3(tip - tilt - a - slope, pose[Joint.TailTip].Y, 0), share);
    }

    /// <summary>Der Schwanz liegt hinter ihm auf dem Boden: erst schräg hinunter (<paramref name="down"/>), dann flach (<paramref name="flat"/>).</summary>
    private static void Trail(AnimalPose pose, Gait gait, float tilt, float down, float flat, float happy, double time)
    {
        if (Curled(gait)) return;
        var (root, tip) = TailRest(gait);
        float a = root - tilt - down;
        pose[Joint.Tail] = new Vector3(a, (1 - happy) * 0.3f * pose[Joint.Tail].Y, 0);
        pose[Joint.TailTip] = new Vector3(tip - tilt - a - flat, 0, 0);
    }

    /// <summary>Der Schwanz legt sich auf einer Seite um den Körper.</summary>
    private static void Wrap(AnimalPose pose, Gait gait, float tilt, int side, float twitch)
    {
        if (Curled(gait)) return;
        var (root, tip) = TailRest(gait);
        const float Down = -0.42f;
        float a = root - tilt - Down;
        pose[Joint.Tail] = new Vector3(a, 0.95f * side, 0);
        pose[Joint.TailTip] = new Vector3(tip - tilt - a, 1.15f * side + twitch, 0);
    }
}
