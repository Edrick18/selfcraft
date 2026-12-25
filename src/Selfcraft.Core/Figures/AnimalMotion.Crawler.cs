using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Klüftling: krabbelt auf sechs Beinen, hackt mit den vorderen zu und zerfällt in seine Steine, wenn er stirbt.</summary>
public static partial class AnimalMotion
{
    /// <summary>So lange steht ein Fuß des Klüftlings am Boden (Anteil eines Umlaufs): Im Gehen tragen immer mindestens drei.</summary>
    public static float CrawlerDuty(float run) => 0.6f - 0.18f * run;

    /// <summary>
    /// Dreifußgang: vorn und hinten auf der einen Seite zusammen mit der Mitte der anderen. Der Leib wippt und giert dabei leicht, der Kopf
    /// bleibt gerade. Stehend tippt ab und zu ein Vorderbein auf; kampfbereit (<paramref name="alert"/>) hebt er sich vorn und öffnet die Zangen.
    /// Quält ihn das Licht (<paramref name="pain"/>), duckt er sich an den Boden, zieht den Kopf unter den Panzer und kneift die Augen zu;
    /// stehend hält er zitternd eine Sichel davor.
    /// </summary>
    private static void Skitter(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float duty = CrawlerDuty(run), way = stride * duty * move, one = MathF.Sin(p * MathF.Tau), two = MathF.Cos(p * 2 * MathF.Tau);
        alert *= 1 - pain;
        float duck = pain * (1 - 0.3f * move), cower = pain * (1 - move), shiver = cower * (float)System.Math.Sin(time * 43 + seed);
        float yaw = 0.05f * one * move + 0.008f * shiver, breath = (float)System.Math.Sin(time * 2.3 + seed) * (1 - pain);
        pose[Joint.Body] = new Vector3(0.13f * alert - 0.05f * run * move - 0.05f * duck, yaw, 0.025f * one * move);
        pose.Offset = new Vector3(0.004f * shiver, 0.01f * two * move - 0.015f * run * move + 0.02f * alert - 0.125f * duck, 0.02f * cower);
        // Die Panzerhälften heben und senken sich mit dem Atem; im Licht legen sie sich eng an
        pose[Joint.WingLeft] = new Vector3(0, 0, -0.014f * (1 + breath) + 0.05f * duck);
        pose[Joint.WingRight] = new Vector3(0, 0, 0.014f * (1 + breath) - 0.05f * duck);

        Span<Footing> feet = stackalloc Footing[6];
        float tap = Pulse(time, 6.3, 0.9, seed * 1.3) * (1 - move) * (1 - alert) * (1 - pain) * MathF.Abs((float)System.Math.Sin(time * 10.5));
        for (int i = 0; i < CrawlerLegs.Length; i++)
        {
            bool second = i is 1 or 2 or 5;
            var (up, back) = Pace(p + (second ? 0.5f : 0), duty);
            var at = gait.At(CrawlerLegs[i].Foot) + new Vector3(0, up * (0.1f + 0.05f * run) * move, back * way / 2);
            at = new Vector3(at.X * (1 - 0.13f * cower), at.Y, at.Z * (1 - 0.13f * cower));
            if (i == (seed & 1))
            {
                at += new Vector3(0, 0.09f, -0.03f) * tap;
                int s = i == 0 ? -1 : 1;
                at = Vector3.Lerp(at, new Vector3(-0.03f * s, 0.11f + 0.006f * shiver, -0.68f), cower); // quer vor die Augen
            }
            feet[i] = new Footing(at, Quaternion.Identity);
        }
        StandOn(pose, gait, CrawlerLegs, feet);

        pose[Joint.Neck] = pose[Joint.Neck] * (1 - pain) + new Vector3(-0.08f * alert + 0.04f * run * move - 0.04f * duck, -yaw, 0);
        pose[Joint.Head] *= 1 - pain;
        pose.Shift(Joint.Neck, new Vector3(0, -0.015f, 0.12f) * duck);
        pose.Blink = MathF.Max(pose.Blink, 0.75f * pain);
        float open = 0.4f * alert * (1 + 0.25f * (float)System.Math.Sin(time * 13 + seed)) + 0.12f * move * MathF.Abs(one) * (1 - pain) - 0.35f * duck;
        pose[Joint.EarLeft] += new Vector3(0, open, 0);
        pose[Joint.EarRight] += new Vector3(0, -open, 0);
    }

    /// <summary>Bäumt sich vorn auf, reißt beide Sicheln hoch und hackt sie nach vorn herunter; Mitte und hinten bleiben stehen.</summary>
    private static void Hack(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        Span<Footing> feet = stackalloc Footing[6];
        FeetOf(pose, gait, CrawlerLegs, feet);
        pose[Joint.Body] += new Vector3(0.42f * wind - 0.13f * hit, 0.06f * side * (wind - hit), 0);
        pose.Offset += new Vector3(0, 0.07f * wind - 0.02f * hit, 0.07f * wind - 0.2f * hit);
        for (int i = 0; i < 2; i++)
        {
            int s = i == 0 ? -1 : 1;
            float lead = s == side ? 1 : 0.8f; // eine Sichel greift weiter
            feet[i] = feet[i] with { At = feet[i].At + new Vector3(-0.08f * s, 1.0f * lead, -0.22f) * wind + new Vector3(-0.26f * s, 0.1f, -0.42f * lead) * hit };
        }
        StandOn(pose, gait, CrawlerLegs, feet);
        pose[Joint.Neck] += new Vector3(-0.1f * wind + 0.1f * hit, 0, 0);
        float snap = 0.45f * wind - 0.3f * hit;
        pose[Joint.EarLeft] += new Vector3(0, snap, 0);
        pose[Joint.EarRight] += new Vector3(0, -snap, 0);
        pose.Blink *= 1 - weight;
    }

    /// <summary>Zerfall: Er zuckt, die Beine geben nach, der Leib schlägt auf, und die Platten rutschen auseinander.</summary>
    private static void Crumble(AnimalPose pose, Gait gait, float p)
    {
        float jolt = Coat.Step(0, 0.1f, p) * (1 - Coat.Step(0.1f, 0.25f, p)), fall = Coat.Step(0.12f, 0.3f, p) * 0.35f + 0.65f * MathF.Pow(System.Math.Clamp((p - 0.12f) / 0.38f, 0, 1), 2);
        float apart = Coat.Step(0.42f, 0.95f, p), bump = p is > 0.5f and < 0.72f ? MathF.Sin((p - 0.5f) / 0.22f * MathF.PI) : 0;
        pose.Blink = Coat.Step(0.08f, 0.35f, p);
        pose[Joint.Body] = new Vector3(0.1f * jolt, 0.05f * fall, 0.04f * jolt);
        pose.Offset = new Vector3(0, 0.03f * jolt - 0.185f * fall + 0.02f * bump, 0);

        // Erst stehen die Füße noch, dann klappen die Beine flach zur Seite weg
        Span<Footing> feet = stackalloc Footing[6];
        for (int i = 0; i < CrawlerLegs.Length; i++) feet[i] = new Footing(gait.At(CrawlerLegs[i].Foot), Quaternion.Identity);
        StandOn(pose, gait, CrawlerLegs, feet);
        float limp = Coat.Step(0.22f, 0.7f, p);
        for (int i = 0; i < CrawlerLegs.Length; i++)
        {
            var leg = CrawlerLegs[i];
            var (hip, knee, foot) = (gait.At(leg.Upper), gait.At(leg.Lower), gait.At(leg.Foot));
            var across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, (foot - hip) with { Y = 0 }));
            float Rise(Vector3 v) => MathF.Atan2(v.Y, new Vector2(v.X, v.Z).Length());
            float vary = Coat.Hash(i, 4, 2) - 0.5f;
            // Winkel um die Querachse: positiv senkt das Bein
            var upper = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f * vary) * Quaternion.CreateFromAxisAngle(across, Rise(knee - hip) + 0.16f);
            var lower = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.9f * vary + (i % 2 == 0 ? -0.35f : 0.35f)) * Quaternion.CreateFromAxisAngle(across, Rise(foot - knee) + 0.1f);
            pose.Turn(leg.Upper, Quaternion.Slerp(pose.RotationOf(leg.Upper), upper, limp));
            pose.Turn(leg.Lower, Quaternion.Slerp(pose.RotationOf(leg.Lower), Quaternion.Inverse(upper) * lower, limp));
            pose[leg.Foot] *= 1 - limp;
            // die Glieder lösen sich voneinander
            pose.Shift(leg.Lower, Vector3.Normalize(knee - hip) * ((0.06f + 0.1f * MathF.Abs(vary)) * apart));
        }

        // Platten: die Hälften nach außen, die hintere nach hinten, der Kopf fällt vor. Der Leib dazwischen versinkt, übrig bleibt ein flacher Haufen
        const float Sunk = 0.12f;
        pose.Offset -= new Vector3(0, Sunk * apart, 0);
        foreach (var leg in CrawlerLegs) pose.Shift(leg.Upper, new Vector3(0, Sunk * apart, 0));
        pose.Shift(Joint.WingLeft, new Vector3(-0.2f, Sunk - 0.095f, 0.04f) * apart);
        pose[Joint.WingLeft] = new Vector3(0.04f, 0.28f, 0.2f) * apart;
        pose.Shift(Joint.WingRight, new Vector3(0.16f, Sunk - 0.085f, -0.07f) * apart);
        pose[Joint.WingRight] = new Vector3(-0.1f, 0.34f, -0.2f) * apart;
        pose.Shift(Joint.Tail, new Vector3(0.07f, Sunk - 0.125f, 0.2f) * apart);
        pose[Joint.Tail] = new Vector3(0.02f, -0.4f, 0.08f) * apart;
        pose.Shift(Joint.Neck, new Vector3(0.03f, Sunk, -0.1f) * apart);
        pose[Joint.Neck] = new Vector3(0.12f * jolt - 0.02f * fall, 0.18f * apart, 0.08f * apart);
        pose[Joint.EarLeft] = new Vector3(0, 0.35f * fall, 0);
        pose[Joint.EarRight] = new Vector3(0, -0.5f * fall, 0);
    }
}
