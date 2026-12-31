using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Dünenpflug: rudert auf sechs Beinen durch den Sand, bäumt sich auf und schlägt die Schar herunter; im Tod liegt er auf dem Rücken.</summary>
public static partial class AnimalMotion
{
    private static readonly float[] TripodSteps = [0, 0.5f, 0.5f, 0, 0, 0.5f];

    /// <summary>So tief (Blöcke) steckt er im Sand, wenn er sich eingegraben hat: Nur der Grat und der Schwanzfächer sehen heraus.</summary>
    private const float Buried = 0.37f;

    private static void Plough(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        float duty = RegionalDuty(gait.Kind, run), one = MathF.Sin(p * MathF.Tau), two = MathF.Cos(p * 2 * MathF.Tau), breath = (float)System.Math.Sin(time * 1.6 + seed);
        float cower = pain * (1 - 0.6f * move), shiver = cower * (float)System.Math.Sin(time * 41 + seed), sweep = (float)System.Math.Sin(time * 0.6 + seed * 2);
        float yaw = 0.09f * one * move;
        pose[Joint.Body] = new Vector3(0.02f * two * move + 0.07f * alert, yaw, 0.03f * one * move + 0.006f * shiver);
        pose.Offset = new Vector3(0, 0.008f * two * move + 0.004f * breath * (1 - move) - 0.06f * cower, 0);
        March(pose, gait, CrawlerLegs, TripodSteps, p, duty, stride * duty * move, 0.1f + 0.04f * run, move);
        // Der Kopf schiebt die Schar vor sich her und schwenkt sie hin und her
        pose[Joint.Neck] = new Vector3(-0.06f * cower, -0.8f * yaw + 0.12f * sweep * (1 - move) * (1 - pain), 0);
        pose[Joint.Head] = new Vector3(0.03f * breath * (1 - move) + 0.1f * alert - 0.04f * cower, -0.5f * yaw + 0.1f * sweep * (1 - move) * (1 - pain), 0);
        pose[Joint.Jaw] = new Vector3(-0.1f * alert, 0, 0);
        pose.Blink = MathF.Max(pose.Blink, 0.85f * pain);
        float chew = 0.12f * alert * (float)System.Math.Sin(time * 14 + seed);
        pose[Joint.EarLeft] = new Vector3(0, 0.1f * alert + chew, 0);
        pose[Joint.EarRight] = new Vector3(0, -0.1f * alert - chew, 0);
        float lash = (float)System.Math.Sin(time * 1.4 + seed);
        pose[Joint.Tail] = new Vector3(0.1f * alert - 0.1f * cower, -1.2f * yaw + 0.12f * lash * (1 - move), 0);
        pose[Joint.TailTip] = new Vector3(0.12f * alert, 0.22f * MathF.Sin((p - 0.2f) * MathF.Tau) * move + 0.16f * (float)System.Math.Sin(time * 1.4 + seed - 0.8) * (1 - move), 0);
    }

    /// <summary>Eingegraben: Der ganze Leib liegt unter der Oberfläche und schwimmt in Wellen, die Beine rudern dort weiter.</summary>
    private static void Burrow(AnimalPose pose, Gait gait, float hidden, double time, int seed)
    {
        float wave = (float)System.Math.Sin(time * 5 + seed);
        pose.Offset -= new Vector3(0, (Buried - 0.015f * wave) * hidden, 0);
        pose[Joint.Body] = pose[Joint.Body] * (1 - 0.6f * hidden) + new Vector3(0.02f * wave * hidden, 0, 0);
        pose[Joint.Tail] += new Vector3(0.24f * hidden, 0, 0);
        pose[Joint.TailTip] += new Vector3(0.3f * hidden, 0, 0);
        pose[Joint.Head] += new Vector3(-0.06f * hidden, 0, 0);
        pose.Blink = MathF.Max(pose.Blink, hidden);
    }

    /// <summary>Er stemmt sich auf dem Schwanz hoch, die Grabschaufeln in der Luft, und schlägt die Schar mit dem ganzen Gewicht herunter.</summary>
    private static void Heave(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight)
    {
        Span<Footing> feet = stackalloc Footing[6];
        FeetOf(pose, gait, CrawlerLegs, feet);
        float dig = hit * (1 - Coat.Step(HeaveLead + 0.12f, HeaveLead + 0.4f, t)), shake = MathF.Sin((t - HeaveLead) * 34) * Coat.Step(HeaveLead, HeaveLead + 0.05f, t) * (1 - Coat.Step(HeaveLead + 0.15f, HeaveLead + 0.5f, t));
        pose[Joint.Body] += new Vector3(0.62f * wind - 0.09f * dig, 0.03f * shake, 0);
        pose.Offset += new Vector3(0, 0.2f * wind - 0.05f * dig, 0.12f * wind - 0.3f * hit);
        for (int i = 0; i < 4; i++)
        {
            int s = i % 2 * 2 - 1;
            var (up, ahead) = i < 2 ? (new Vector3(-0.04f * s, 0.75f, -0.18f), new Vector3(0.04f * s, 0, -0.22f)) : (new Vector3(0, 0.3f, -0.06f), new Vector3(0, 0, -0.1f));
            feet[i] = feet[i] with { At = feet[i].At + up * wind + ahead * hit };
        }
        StandOn(pose, gait, CrawlerLegs, feet);
        pose[Joint.Neck] += new Vector3(0.12f * wind - 0.06f * dig, 0, 0);
        pose[Joint.Head] += new Vector3(0.22f * wind - 0.02f * dig, 0.05f * shake, 0);
        pose[Joint.Jaw] += new Vector3(-0.35f * wind, 0, 0);
        pose[Joint.EarLeft] += new Vector3(0, 0.55f * wind - 0.2f * hit, 0);
        pose[Joint.EarRight] += new Vector3(0, -0.55f * wind + 0.2f * hit, 0);
        pose[Joint.Tail] += new Vector3(-0.42f * wind + 0.15f * dig, 0, 0);
        pose[Joint.TailTip] += new Vector3(-0.2f * wind + 0.35f * dig, 0, 0);
        pose.Blink *= 1 - weight;
    }

    /// <summary>Tod: Ein Ruck wirft ihn herum, er schaukelt auf dem Rücken aus, die Beine ziehen sich über dem Bauch zusammen.</summary>
    private static void Overturn(AnimalPose pose, Gait gait, float p)
    {
        float roll = Coat.Step(0.03f, 0.7f, p), rock = p > 0.6f ? MathF.Sin((p - 0.6f) / 0.4f * MathF.Tau * 1.5f) * (1 - p) * 0.35f : 0, curl = Coat.Step(0.3f, 0.95f, p);
        pose[Joint.Body] = new Vector3(0.06f * MathF.Sin(roll * MathF.PI), 0.25f * roll, MathF.PI * 0.97f * roll + rock);
        pose.Offset = new Vector3(0.05f * roll, 0.3f * MathF.Sin(roll * MathF.PI) + 0.02f * roll, 0);
        pose.Blink = Coat.Step(0.1f, 0.5f, p);
        for (int i = 0; i < CrawlerLegs.Length; i++)
        {
            int s = i % 2 * 2 - 1;
            var leg = CrawlerLegs[i];
            float vary = Coat.Hash(i, 7, 3) - 0.5f;
            // Auf dem Rücken ist „nach unten“ oben: Die Knie klappen nach innen über den Bauch
            pose[leg.Upper] = new Vector3(0.15f * vary, 0.4f * vary, -s * (0.75f + 0.2f * vary)) * curl;
            pose[leg.Lower] = new Vector3(0, 0, -s * (0.75f + 0.5f * vary)) * curl;
            pose[leg.Foot] = new Vector3(0.5f * curl, 0, 0);
        }
        pose[Joint.Neck] = new Vector3(0.1f * curl, 0.16f * curl, 0);
        pose[Joint.Jaw] = new Vector3(-0.3f * curl, 0, 0);
        pose[Joint.Tail] = new Vector3(0.05f * curl, 0.3f * curl, 0);
        pose[Joint.TailTip] = new Vector3(0, 0.5f * curl, 0);
    }
}
