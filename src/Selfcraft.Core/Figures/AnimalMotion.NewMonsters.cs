using System;
using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Die sechs Monster der Gegenden: Moorschlund, Dünenpflug, Firnstelzer, Borkenwicht, Blindkiemer und Urnenkriecher. Hier steht, was sie gemeinsam haben;
/// Gang, Angriff und Tod jeder Art stehen in eigenen Dateien. Die Stimmungen der Tiere bedeuten bei ihnen etwas anderes: <see cref="Entities.Mood.Stalk"/>
/// heißt versteckt (abgetaucht, eingegraben, erstarrt, in der Urne), <see cref="Entities.Mood.Threat"/> heißt festgefahren (der Firnstelzer steckt im Boden),
/// <see cref="Entities.Mood.Alert"/> heißt horchen (Blindkiemer).
/// </summary>
public static partial class AnimalMotion
{
    /// <summary>Ausholen und Dauer der Angriffe der sechs: Man soll sie kommen sehen.</summary>
    public const float LashLead = 0.7f, LashSeconds = 1.6f, HeaveLead = 0.6f, HeaveSeconds = 1.4f, LanceLead = 0.8f, LanceSeconds = 1.7f,
        FlailLead = 0.5f, FlailSeconds = 1.2f, GulpLead = 0.5f, GulpSeconds = 1.25f, SnipLead = 0.5f, SnipSeconds = 1.15f;

    private static readonly Stilt[] SplayLegs =
    [
        new(Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot, true), new(Joint.FrontRight, Joint.FrontRightLower, Joint.FrontRightFoot, true),
        new(Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, true), new(Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot, true),
    ];

    private static readonly Stilt[] BogLegs = [.. SplayLegs.Select(l => l with { Sideways = false })];

    /// <summary>Gang der vier Beine: über Kreuz, die Hinterbeine etwas früher.</summary>
    private static readonly float[] CrossSteps = [0, 0.5f, 0.55f, 0.05f];

    /// <summary>Gehört die Figur zu den sechs Monstern der Gegenden?</summary>
    public static bool IsRegional(GaitKind kind) => kind >= GaitKind.Bogmaw;

    private static Stilt[] RegionalLegs(GaitKind kind) => kind switch { GaitKind.Bogmaw => BogLegs, GaitKind.Duneplow => CrawlerLegs, _ => SplayLegs };

    /// <summary>So lange steht ein Fuß dieser Art am Boden (Anteil eines Umlaufs).</summary>
    public static float RegionalDuty(GaitKind kind, float run) => kind switch
    {
        GaitKind.Bogmaw => 0.62f - 0.14f * run,
        GaitKind.Duneplow => 0.6f - 0.16f * run,
        GaitKind.Rimestilt => 0.66f - 0.16f * run,
        GaitKind.Stumpling => 0.64f - 0.14f * run,
        GaitKind.Palegill => 0.62f - 0.14f * run,
        _ => 0.62f - 0.14f * run,
    };

    private static void SetRegional(AnimalPose pose, Gait gait, float p, float move, float run, float stride, double time, int seed, float alert, float pain)
    {
        switch (gait.Kind)
        {
            case GaitKind.Bogmaw: Waddle(pose, gait, p, move, run, stride, time, seed, alert, pain); break;
            case GaitKind.Duneplow: Plough(pose, gait, p, move, run, stride, time, seed, alert, pain); break;
            case GaitKind.Rimestilt: Teeter(pose, gait, p, move, run, stride, time, seed, alert, pain); break;
            case GaitKind.Stumpling: Lumber(pose, gait, p, move, run, stride, time, seed, alert, pain); break;
            case GaitKind.Palegill: Slither(pose, gait, p, move, run, stride, time, seed, alert, pain); break;
            case GaitKind.Urnback: Potter(pose, gait, p, move, run, stride, time, seed, alert, pain); break;
        }
    }

    private static void RegionalMood(AnimalPose pose, Gait gait, in MoodMix mix, double speed, double time, int seed)
    {
        float hidden = Soft(mix.Stalk), stuck = Soft(mix.Threat), listen = Soft(mix.Alert);
        switch (gait.Kind)
        {
            case GaitKind.Bogmaw: if (hidden > 0) SinkIn(pose, gait, hidden); break;
            case GaitKind.Duneplow: if (hidden > 0) Burrow(pose, gait, hidden, time, seed); break;
            case GaitKind.Rimestilt: if (stuck > 0) Tug(pose, gait, stuck, time, seed); break;
            case GaitKind.Stumpling: if (hidden > 0) Freeze(pose, gait, hidden); break;
            case GaitKind.Palegill: if (listen > 0) Listen(pose, gait, listen, time, seed); break;
            case GaitKind.Urnback: if (hidden > 0) PullIn(pose, gait, hidden); break;
        }
    }

    private static bool RegionalStrike(AnimalPose pose, Gait gait, float t, float wind, float hit, float weight, int side)
    {
        switch (gait.Strike)
        {
            case StrikeKind.Lash: Lash(pose, gait, t, wind, hit, weight); return true;
            case StrikeKind.Heave: Heave(pose, gait, t, wind, hit, weight); return true;
            case StrikeKind.Lance: Lance(pose, gait, t, wind, hit, weight); return true;
            case StrikeKind.Flail: Flail(pose, gait, t, wind, hit, weight, side); return true;
            case StrikeKind.Gulp: Gulp(pose, gait, t, wind, hit, weight, side); return true;
            case StrikeKind.Snip: Snip(pose, gait, t, wind, hit, weight); return true;
            default: return false;
        }
    }

    private static bool RegionalFall(AnimalPose pose, Gait gait, float p)
    {
        switch (gait.Kind)
        {
            case GaitKind.Bogmaw: Deflate(pose, gait, p); return true;
            case GaitKind.Duneplow: Overturn(pose, gait, p); return true;
            case GaitKind.Rimestilt: Shatter(pose, gait, p); return true;
            case GaitKind.Stumpling: Topple(pose, gait, p); return true;
            case GaitKind.Palegill: Sag(pose, gait, p); return true;
            case GaitKind.Urnback: Spill(pose, gait, p); return true;
            default: return false;
        }
    }

    private static float Soft(float t) => t * t * (3 - 2 * t);

    /// <summary>Setzt die Füße im Takt des Gangs; der Rumpf muss vorher stehen. <paramref name="steps"/>: Versatz je Bein in Umläufen.</summary>
    private static void March(AnimalPose pose, Gait gait, Stilt[] legs, ReadOnlySpan<float> steps, float p, float duty, float way, float high, float move)
    {
        Span<Footing> feet = stackalloc Footing[legs.Length];
        for (int i = 0; i < legs.Length; i++)
        {
            var (up, back) = Pace(p + steps[i], duty);
            feet[i] = new Footing(gait.At(legs[i].Foot) + new Vector3(0, up * high * move, back * way / 2), Quaternion.Identity);
        }
        StandOn(pose, gait, legs, feet);
    }

    /// <summary>Bewegt den Rumpf, während die Füße stehen bleiben, wo sie gerade sind.</summary>
    private static void Lean(AnimalPose pose, Gait gait, Stilt[] legs, Vector3 turn, Vector3 by)
    {
        Span<Footing> feet = stackalloc Footing[legs.Length];
        FeetOf(pose, gait, legs, feet);
        pose[Joint.Body] += turn;
        pose.Offset += by;
        StandOn(pose, gait, legs, feet);
    }
}
