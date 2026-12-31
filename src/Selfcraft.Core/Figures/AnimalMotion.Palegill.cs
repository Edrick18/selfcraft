using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Blindkiemer: schlängelt sich auf kurzen Beinen, hebt zum Horchen den Kopf, schnappt aus der Schlange heraus zu und erschlafft im Tod.</summary>
public static partial class AnimalMotion
{
    private static void Slither(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float duty = RegionalDuty(gait.Kind, run), still = 1 - move, cower = pain * (1 - 0.5f * move), shiver = cower * (float)System.Math.Sin(time * 38 + seed);
        // Eine Welle läuft vom Kopf bis zur Schwanzspitze; der Kopf selbst bleibt auf Kurs
        float Wave(float lag) => MathF.Sin((p - lag) * MathF.Tau) * move;
        float drift = (float)System.Math.Sin(time * 0.7 + seed), slow = (float)System.Math.Sin(time * 0.7 + seed - 1), yaw = 0.17f * Wave(0.1f);
        pose[Joint.Body] = new Vector3(0.02f * alert, yaw, 0.04f * Wave(0.25f) + 0.008f * shiver);
        pose.Offset = new Vector3(0, 0.008f * MathF.Cos(p * 2 * MathF.Tau) * move + 0.005f * drift * still - 0.07f * cower, 0);
        March(pose, gait, SplayLegs, CrossSteps, p, duty, stride * duty * move, 0.055f + 0.03f * run, move);
        pose[Joint.Neck] = new Vector3(0.05f * alert - 0.03f * cower, -0.7f * yaw + 0.16f * drift * still * (1 - pain), 0);
        pose[Joint.Head] = new Vector3(0.04f * drift * still + 0.04f * alert, -0.35f * yaw + 0.1f * slow * still * (1 - pain) + 0.4f * cower, 0);
        pose[Joint.Jaw] = new Vector3(-0.12f * alert - 0.03f * (1 + drift) * still * (1 - pain), 0, 0);
        pose[Joint.Tail] = new Vector3(-0.03f * cower, -yaw + 0.38f * Wave(0.3f) + 0.13f * slow * still + 0.6f * cower, 0);
        pose[Joint.TailTip] = new Vector3(0, 0.6f * Wave(0.5f) + 0.2f * (float)System.Math.Sin(time * 0.7 + seed - 2) * still + 0.8f * cower, 0);
        pose[Joint.Beard] = new Vector3(0.1f * (float)System.Math.Sin(time * 3 + seed), 0.14f * (float)System.Math.Sin(time * 1.9 + seed), 0);
        pose.Blink = 0.95f * pain; // er hat keine Lider; die Kiemen legen sich an
        FigureBuilder.Both(s =>
        {
            // Die Büschel fächeln der Reihe nach und liegen im Lauf und im Licht nach hinten an
            float fan = (float)System.Math.Sin(time * 2.6 + seed + s * 0.4), later = (float)System.Math.Sin(time * 2.6 + seed + s * 0.4 - 0.9), back = 0.35f * run * move + 0.7f * pain - 0.35f * alert;
            pose[s < 0 ? Joint.EarLeft : Joint.EarRight] = new Vector3(0.1f * fan + 0.5f * back, 0, s * (0.08f * fan - 0.5f * back));
            pose[s < 0 ? Joint.WingLeft : Joint.WingRight] = new Vector3(0, s * (-0.1f * later - 0.7f * back), s * 0.09f * later);
        });
    }

    /// <summary>Horcht: Der Vorderleib kommt hoch, der Kopf pendelt langsam von Seite zu Seite, die Kiemen stehen weit ab.</summary>
    private static void Listen(AnimalPose pose, Gait gait, float listen, double time, int seed)
    {
        float turn = (float)System.Math.Sin(time * 1.1 + seed);
        Lean(pose, gait, SplayLegs, new Vector3(0.16f * listen, 0, 0), new Vector3(0, 0.03f * listen, 0));
        pose[Joint.Neck] = Vector3.Lerp(pose[Joint.Neck], new Vector3(0.2f, 0.35f * turn, 0), listen);
        pose[Joint.Head] = Vector3.Lerp(pose[Joint.Head], new Vector3(-0.22f, 0.3f * turn, 0.2f * turn), listen);
        pose[Joint.Tail] += new Vector3(-0.14f * listen, 0, 0);
        FigureBuilder.Both(s =>
        {
            pose[s < 0 ? Joint.EarLeft : Joint.EarRight] += new Vector3(-0.3f, 0, s * 0.25f) * listen;
            pose[s < 0 ? Joint.WingLeft : Joint.WingRight] += new Vector3(0, s * 0.45f, 0) * listen;
        });
    }

    /// <summary>Er zieht sich in ein S zusammen, der Kopf geht hoch, das Maul klappt weit auf; dann schnellt der ganze Leib vor und schnappt zu.</summary>
    private static void Gulp(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        float Hit = GulpLead, open = Coat.Step(0.1f * Hit, 0.7f * Hit, t) * (1 - Coat.Step(0.92f * Hit, Hit + 0.03f, t));
        float shake = MathF.Sin((t - Hit) * 26) * Coat.Step(Hit + 0.02f, Hit + 0.08f, t) * (1 - Coat.Step(Hit + 0.25f, Hit + 0.45f, t));
        Lean(pose, gait, SplayLegs, new Vector3(0.2f * wind + 0.03f * hit, side * 0.22f * wind, 0), new Vector3(0, 0.03f * wind + 0.02f * hit, 0.12f * wind - 0.36f * hit));
        pose[Joint.Neck] += new Vector3(0.16f * wind + 0.05f * hit, side * -0.4f * wind + 0.1f * shake, 0);
        pose[Joint.Head] = Vector3.Lerp(pose[Joint.Head], new Vector3(0.32f * open + 0.02f * hit, side * 0.2f * wind + 0.2f * shake, 0.3f * shake), weight);
        pose[Joint.Jaw] = Vector3.Lerp(pose[Joint.Jaw], new Vector3(-0.55f * open, 0, 0), weight);
        pose[Joint.Tail] += new Vector3(-0.12f * wind, side * 0.5f * (wind - hit), 0);
        pose[Joint.TailTip] += new Vector3(0, side * 0.8f * (wind - hit), 0);
        FigureBuilder.Both(s =>
        {
            pose[s < 0 ? Joint.EarLeft : Joint.EarRight] += new Vector3(-0.35f * wind + 0.4f * hit, 0, s * (0.35f * wind - 0.3f * hit));
            pose[s < 0 ? Joint.WingLeft : Joint.WingRight] += new Vector3(0, s * (0.55f * wind - 0.4f * hit), 0);
        });
    }

    /// <summary>Tod: Ein letztes Aufbäumen, dann liegt er lang und schlaff da, der Kopf auf der Seite, der Schwanz ringelt sich ein.</summary>
    private static void Sag(AnimalPose pose, Gait gait, float p)
    {
        float arch = Coat.Step(0, 0.18f, p) * (1 - Coat.Step(0.18f, 0.5f, p)), fall = Coat.Step(0.18f, 0.7f, p), limp = Coat.Step(0.3f, 1, p), whip = MathF.Sin(p * 18) * (1 - Coat.Step(0.3f, 0.8f, p)) * Coat.Step(0, 0.1f, p);
        pose[Joint.Body] = new Vector3(0.16f * arch, 0.06f * whip, 0.2f * fall);
        pose.Offset = new Vector3(0, 0.04f * arch - 0.125f * fall, 0);
        pose.Blink = Coat.Step(0.1f, 0.5f, p);
        Span<Footing> feet = stackalloc Footing[4];
        for (int i = 0; i < 4; i++)
        {
            int s = i % 2 * 2 - 1;
            feet[i] = new Footing(gait.At(SplayLegs[i].Foot) + new Vector3(0.12f * s, 0, i < 2 ? -0.07f : 0.13f) * fall, Quaternion.Identity);
        }
        StandOn(pose, gait, SplayLegs, feet);
        pose[Joint.Neck] = new Vector3(0.25f * arch - 0.04f * fall, 0.28f * limp, 0);
        pose[Joint.Head] = new Vector3(0.1f * arch - 0.02f * limp, 0.3f * limp, 0.12f * limp);
        pose[Joint.Jaw] = new Vector3(-0.35f * arch - 0.06f * limp, 0, 0);
        pose[Joint.Tail] = new Vector3(0.02f * limp, 0.25f * whip - 0.5f * limp, 0);
        pose[Joint.TailTip] = new Vector3(0, 0.4f * whip - 0.9f * limp, 0);
        pose[Joint.Beard] = new Vector3(0.8f, 0, 0) * limp;
        FigureBuilder.Both(s =>
        {
            pose[s < 0 ? Joint.EarLeft : Joint.EarRight] = new Vector3(0.75f, 0, -s * 0.85f) * limp;
            pose[s < 0 ? Joint.WingLeft : Joint.WingRight] = new Vector3(0, -s * 0.5f, -s * 0.35f) * limp;
        });
        pose.Squash = new Vector3(1 + 0.08f * limp, 1 - 0.25f * limp, 1);
    }
}
