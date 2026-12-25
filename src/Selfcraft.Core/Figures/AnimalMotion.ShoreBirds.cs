using System.Numerics;

namespace Selfcraft.Core.Figures;

// Möwe und Reiher: Fliegen, Gehen, Schwimmen. Ihre Figuren stehen mit ausgebreiteten Schwingen da, hier werden sie am Boden angelegt.
public static partial class AnimalMotion
{
    /// <summary>
    /// Angelegte Schwinge rechts: Der Arm zeigt nach hinten, seine Oberseite nach außen, die Vorderkante nach unten. Links ist es das Spiegelbild.
    /// </summary>
    private static readonly Quaternion FoldedRight = new(-0.5f, -0.5f, -0.5f, 0.5f), FoldedLeft = new(-0.5f, 0.5f, 0.5f, 0.5f);

    /// <summary>
    /// Setzt beide Schwingen. <paramref name="open"/>: 0 angelegt, 1 ausgebreitet; <paramref name="arm"/> und <paramref name="hand"/>: Hebung in Rad.
    /// Angelegt schiebt sich die Hand über den Arm, sonst ragte sie weit über den Schwanz hinaus.
    /// </summary>
    private static void Wings(AnimalPose pose, Gait gait, float open, float arm, float hand, float twist = 0) => FigureBuilder.Both(s =>
    {
        float reach = MathF.Abs(gait.At(Joint.FrontRight).X - gait.At(Joint.WingRight).X), t = Coat.Step(0, 1, open);
        var spread = Quaternion.CreateFromYawPitchRoll(0, twist, s * arm);
        // zum Schwanz hin senkt sich die angelegte Schwinge etwas, oben neigt sie sich über den Rücken
        var folded = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s * 0.09f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.14f) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, s * -0.05f) * (s < 0 ? FoldedLeft : FoldedRight);
        var (inner, outer) = s < 0 ? (Joint.WingLeft, Joint.FrontLeft) : (Joint.WingRight, Joint.FrontRight);
        pose.Turn(inner, Quaternion.Slerp(folded, spread, t));
        pose.Shift(inner, new Vector3(s * 0.085f, -0.34f, 0.02f) * (reach * (1 - t))); // die Schulter ist oben, die Schwinge liegt an der Seite
        pose[outer] = new Vector3(0, 0, s * hand * t);
        pose.Shift(outer, new Vector3(-s * 0.88f * reach, 0, 0) * (1 - t));
    });

    /// <summary>Fliegen, Schwimmen, Gehen und Stehen; <paramref name="wet"/> −1 in der Luft, 1 auf dem Wasser, 0 am Boden.</summary>
    private static void Soar(AnimalPose pose, Gait gait, float p, float move, float run, double speed, double time, int seed, float air, float wet, float turn)
    {
        bool heron = gait.Kind == GaitKind.Heron;
        float fly = System.Math.Clamp(-wet, 0, 1), swim = System.Math.Clamp(wet, 0, 1), ground = 1 - MathF.Max(fly, swim), stand = 1 - fly;
        if (ground > 0.5f)
        {
            Rest(pose, gait, time, seed, 1 - move);
            Strut(pose, gait, p, move, run * 0.5f, StrideAt(gait, speed), time, 0);
        }
        else if (swim > 0) // sitzt auf dem Wasser und schaukelt
        {
            Rest(pose, gait, time, seed, swim);
            float swell = (float)System.Math.Sin(time * 1.5 + seed);
            pose.Offset = new Vector3(0, 0.008f * swell, 0);
            pose[Joint.Body] += new Vector3(0.03f * (float)System.Math.Sin(time * 1.1 + seed * 2), 0, 0.04f * swell);
            float stroke = (float)System.Math.Sin(time * 6 + seed) * (0.15f + 0.5f * move);
            FigureBuilder.Both(s => pose[s < 0 ? Joint.BackLeft : Joint.BackRight] = new Vector3(0.3f + s * stroke, 0, 0));
        }
        // Flug: schlägt beim Steigen und in Schüben, dazwischen gleitet er mit leicht gehobenen Schwingen; der Reiher rudert stetig
        double rate = heron ? 1.55 : 2.7;
        float work = heron ? 0.55f + 0.45f * Coat.Step(0, 1, air) : MathF.Max(Coat.Step(0.1f, 1.2f, air), 0.75f * Pulse(time, 6.4, 2.6, seed * 1.9));
        if (air < -1.2f) work *= 0.2f;
        float beat = (float)(time * rate + seed * 0.37) * MathF.Tau, up = MathF.Sin(beat), late = MathF.Sin(beat - 0.9f), big = heron ? 0.55f : 0.62f;
        float glide = 1 - work, sink = Coat.Step(1.5f, 4, -air); // im Sturz zieht sie die Schwingen an
        Wings(pose, gait, fly * (1 - 0.45f * sink), 0.14f * glide + big * up * work, -0.1f * glide + big * 0.75f * late * work, 0.12f * MathF.Cos(beat) * work);
        float lean = System.Math.Clamp(turn, -1.4f, 1.4f) * 0.55f;
        pose.Offset += new Vector3(0, -0.03f * up * work * fly, 0);
        pose[Joint.Body] += new Vector3((Climb(speed, air, 0.9f) * 0.6f + 0.05f) * fly, 0, lean * fly);
        FigureBuilder.Both(s =>
        {
            // die Beine nach hinten gestreckt
            var (upper, lower, foot) = s < 0 ? (Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot) : (Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot);
            pose[upper] = Vector3.Lerp(pose[upper], new Vector3(-1.42f, 0, 0), fly);
            pose[lower] = Vector3.Lerp(pose[lower], new Vector3(-0.1f, 0, 0), fly);
            pose[foot] = Vector3.Lerp(pose[foot], new Vector3(-1.2f, 0, 0), fly);
        });
        pose[Joint.Tail] += new Vector3(0.08f * fly, 0, -0.4f * lean * fly);
        if (!heron)
        {
            pose[Joint.Neck] = Vector3.Lerp(pose[Joint.Neck], new Vector3(-0.75f, 0.2f * (float)System.Math.Sin(time * 0.6 + seed), 0), fly);
            pose[Joint.Head] = Vector3.Lerp(pose[Joint.Head], new Vector3(0.45f, 0.15f * (float)System.Math.Sin(time * 0.6 + seed - 0.4), 0), fly);
            pose[Joint.Jaw] += new Vector3(-0.35f * Pulse(time, 9.3, 0.5, seed * 1.1), 0, 0);
            return;
        }
        // der Reiher: im Flug den Hals auf die Schultern gelegt; am Boden still, mal gereckt, mal eingezogen und zum Wasser gebeugt
        float crouch = Coat.Step(0.1f, 0.6f, (float)System.Math.Sin(time * 0.17 + seed * 2.3)) * stand * (1 - move);
        var neck = Vector3.Lerp(new Vector3(-0.35f * crouch, 0.2f * (float)System.Math.Sin(time * 0.31 + seed) * (1 - crouch), 0), new Vector3(-0.55f, 0, 0), fly);
        float fold = 0.25f * crouch + 1.75f * fly, nod = 0.2f * (MathF.Sin(p * 2 * MathF.Tau) - 0.3f) * move * ground;
        pose[Joint.Neck] = neck + new Vector3(nod, 0, 0);
        pose[Joint.Beard] = new Vector3(fold - nod * 0.5f, 0, 0);
        pose[Joint.Head] = new Vector3(-(neck.X + fold) - 0.38f * crouch - 0.5f * nod, 0, 0);
    }

    /// <summary>Der Reiher stößt zu: Er holt den Hals ein und lässt ihn nach vorn unten schnellen.</summary>
    private static void Stab(AnimalPose pose, float wind, float hit)
    {
        pose[Joint.Neck] += new Vector3(0.25f * wind - 1.15f * hit, 0, 0);
        pose[Joint.Beard] += new Vector3(0.5f * wind - 0.75f * hit, 0, 0);
        pose[Joint.Head] += new Vector3(-0.7f * wind + 0.95f * hit, 0, 0);
        pose[Joint.Jaw] += new Vector3(-0.3f * hit, 0, 0);
    }
}
