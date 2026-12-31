using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Womit ein Wesen zuschlägt: Biss, Kopfstoß, Geweih, Hauer, Hörner nach dem Aufbäumen, Pranke; Schlammarm, Steinkrallen; Hörner von unten (Rind); Dorn, Sprung mit Biss, Stampfen; Tritt mit dem Vorderlauf (Hirsche ohne Geweih).</summary>
public enum StrikeKind : byte { None, Bite, Butt, Gore, Hook, Rear, Paw, Slam, Hack, Toss, Spit, Pounce, Quake, Snap, Stab, Kick, Lash, Heave, Lance, Flail, Gulp, Snip }

/// <summary>Angriff, Zucken bei Treffern und Umfallen beim Tod. Längen in Beinlängen des Tiers.</summary>
public static partial class AnimalMotion
{
    /// <summary>
    /// So lange dauert das Ausholen in der gezeichneten Bewegung (Sekunden). Wie lange ein Tier wirklich ausholt, steht bei seiner Art
    /// (<see cref="Entities.CreatureDef.StrikeLead"/>); <see cref="Paced"/> dehnt die Bewegung darauf.
    /// </summary>
    public const float StrikeLead = 0.25f;

    /// <summary>Dauer eines gezeichneten Angriffs vom Ausholen bis zum ruhigen Stand; kürzer als der Abstand zweier Schläge.</summary>
    public const float StrikeSeconds = 0.95f;

    /// <summary>
    /// Der Dornspucker bläht sich lange auf, bevor der Dorn fliegt, und der Erzrücken hebt sich hoch auf, bevor er aufstampft: Wer hinsieht, kann
    /// ausweichen. Nach dieser Zeit löst der Server den Schuss und das Stampfen aus.
    /// </summary>
    public const float SpitLead = 0.6f, SpitSeconds = 1.3f, QuakeLead = 0.9f, QuakeSeconds = 1.9f;

    /// <summary>Zeit vom Ausholen bis zum Treffer und bis zum ruhigen Stand, je Art des Angriffs.</summary>
    public static (float Lead, float Seconds) TimesOf(StrikeKind strike) => strike switch
    {
        StrikeKind.Spit => (SpitLead, SpitSeconds),
        StrikeKind.Quake => (QuakeLead, QuakeSeconds),
        StrikeKind.Lash => (LashLead, LashSeconds), // die Monster der Gegenden (AnimalMotion.NewMonsters.cs)
        StrikeKind.Heave => (HeaveLead, HeaveSeconds),
        StrikeKind.Lance => (LanceLead, LanceSeconds),
        StrikeKind.Flail => (FlailLead, FlailSeconds),
        StrikeKind.Gulp => (GulpLead, GulpSeconds),
        StrikeKind.Snip => (SnipLead, SnipSeconds),
        _ => (StrikeLead, StrikeSeconds),
    };

    /// <summary>
    /// Zeit in der gezeichneten Bewegung, <paramref name="seconds"/> nach dem Beginn des Ausholens: Bis zum Treffer läuft sie so langsam, dass er nach
    /// <paramref name="lead"/> Sekunden sitzt, danach wie gezeichnet.
    /// </summary>
    public static double Paced(StrikeKind strike, double seconds, double lead)
    {
        double hit = TimesOf(strike).Lead;
        return seconds < lead ? seconds * hit / lead : seconds - lead + hit;
    }

    /// <summary>Dauer des Zuckens nach einem Treffer.</summary>
    public const float FlinchSeconds = 0.4f;

    private static readonly (Joint Upper, bool Front)[] Legs = [(Joint.FrontLeft, true), (Joint.FrontRight, true), (Joint.BackLeft, false), (Joint.BackRight, false)];

    /// <summary>
    /// Neigt (<paramref name="tilt"/>, Rad), hebt und schiebt den Rumpf nach vorn, während die Füße auf ihrem Platz am Boden bleiben. Mit
    /// <paramref name="weight"/> 0 bis 1 gehen die Beine aus ihrer bisherigen Haltung dorthin über. <paramref name="paw"/>: Dieses Vorderbein
    /// steht nicht, sein Fuß ist um (Höhe, Z) versetzt. <paramref name="rear"/> 0 bis 1: beide Vorderbeine hängen angewinkelt in der Luft,
    /// <paramref name="hang"/> versetzt; ohne Angabe weit nach vorn gestreckt.
    /// </summary>
    private static void Plant(AnimalPose pose, Gait gait, float tilt, float lift, float ahead, float weight, (Joint Leg, Vector2 By)? paw = null, float rear = 0, Vector2? hang = null)
    {
        pose[Joint.Body] += new Vector3(tilt, 0, 0);
        pose.Offset += new Vector3(0, lift, -ahead) * gait.LegLength;
        foreach (var (upper, front) in Legs)
        {
            if ((front ? gait.FrontLimb : gait.BackLimb) is not { } limb) continue;
            var before = (Upper: pose[upper], Lower: pose[upper + 4], Foot: pose[upper + 8], Shift: pose.ShiftOf(upper));
            var foot = limb.Foot + new Vector2(0, ahead);
            float level = 0;
            if (paw is { } p && p.Leg == upper) (foot, level) = (foot + p.By, 0.6f * MathF.Min(1, p.By.X));
            else if (front && rear > 0)
            {
                foot += (hang ?? new Vector2(0.62f + 1.1f * MathF.Max(0, tilt), -0.32f)) * rear;
                level = -1.1f * rear;
            }
            // Vorn knickt das Knie nach vorn, hinten das Sprunggelenk nach hinten
            Bend(pose, gait, limb, upper, foot, gait.BodyAt, tilt, lift, 0, level, 0, gait.Kind == GaitKind.Walker ? front ? 1 : -1 : 0);
            pose[upper] = Vector3.Lerp(before.Upper, pose[upper], weight);
            pose[upper + 4] = Vector3.Lerp(before.Lower, pose[upper + 4], weight);
            pose[upper + 8] = Vector3.Lerp(before.Foot, pose[upper + 8], weight);
            pose.Shift(upper, Vector3.Lerp(before.Shift, pose.ShiftOf(upper), weight));
        }
    }

    // ---------------- Angriff ----------------

    /// <summary>
    /// Legt einen Angriff über die Haltung aus <see cref="Set"/>. <paramref name="t"/>: Sekunden seit dem Ausholen, bei
    /// <see cref="StrikeLead"/> trifft er (Schuss und Stampfen später, <see cref="TimesOf"/>). <paramref name="side"/> −1 oder 1: Pranke, Hauer und Kopfdrehung wechseln die Seite.
    /// </summary>
    public static void Strike(AnimalPose pose, Gait gait, float t, int side)
    {
        var (Hit, Seconds) = TimesOf(gait.Strike);
        if (gait.Strike == StrikeKind.None || t <= 0 || t >= Seconds) return;
        float wind = Coat.Step(0, 0.55f * Hit, t) * (1 - Coat.Step(0.6f * Hit, Hit, t)); // ausholen
        float hit = Coat.Step(0.6f * Hit, Hit, t) * (1 - Coat.Step(Hit + 0.1f, Seconds - 0.05f, t)); // zuschlagen, langsam zurück
        float weight = Coat.Step(0, 0.06f, t) * (1 - Coat.Step(Seconds - 0.25f, Seconds, t));
        // Hals und Kopf: X nickt, Y dreht, Z neigt
        void Turn(Joint joint, Vector3 atWind, Vector3 atHit) => pose[joint] += atWind * wind + atHit * hit;
        void Stand(float tiltWind, float tiltHit, float liftWind, float liftHit, float aheadWind, float aheadHit, (Joint, Vector2)? paw = null, float rear = 0) =>
            Plant(pose, gait, tiltWind * wind + tiltHit * hit, liftWind * wind + liftHit * hit, aheadWind * wind + aheadHit * hit, weight, paw, rear);
        if (RegionalStrike(pose, gait, t, wind, hit, weight, side)) return;
        switch (gait.Strike)
        {
            case StrikeKind.Slam: Slam(pose, gait, t, wind, hit, weight, side); return;
            case StrikeKind.Hack: Hack(pose, gait, t, wind, hit, weight, side); return;
            case StrikeKind.Spit: Spit(pose, gait, t, wind, hit, weight, side); return;
            case StrikeKind.Pounce: Pounce(pose, gait, t, wind, hit, weight, side); return;
            case StrikeKind.Quake: Quake(pose, gait, t, wind, hit, weight, side); return;
            case StrikeKind.Snap: Snap(pose, wind, hit, t); return; // AnimalMotion.Sea.cs
            case StrikeKind.Stab: Stab(pose, wind, hit); return; // AnimalMotion.ShoreBirds.cs
            case StrikeKind.Bite: // ducken, vorschnellen, zuschnappen und den Kopf schütteln
                Stand(-0.06f, 0.04f, -0.22f, -0.12f, -0.2f, 0.52f);
                Turn(Joint.Neck, new(0.3f, 0, 0), new(-0.26f, 0, 0));
                Turn(Joint.Head, new(0.08f, 0, 0), new(0.24f, 0, 0));
                float shake = MathF.Sin((t - Hit) * 30) * hit * Coat.Step(Hit, Hit + 0.06f, t);
                pose[Joint.Head] += new Vector3(0, 0.16f * shake, 0.22f * shake * side);
                pose[Joint.Jaw] = new Vector3(-0.62f * Coat.Step(0.1f * Hit, 0.6f * Hit, t) * (1 - Coat.Step(0.85f * Hit, Hit + 0.02f, t)), 0, 0);
                break;
            case StrikeKind.Butt: // zurück, dann mit gesenkter Stirn hinein
                Stand(0.05f, -0.09f, -0.03f, -0.13f, -0.18f, 0.36f);
                Turn(Joint.Neck, new(0.12f, 0, 0), new(-0.75f, 0, 0));
                Turn(Joint.Head, new(-0.35f, 0, 0), new(-0.6f, 0, 0));
                break;
            case StrikeKind.Gore: // Geweih senken, von unten hochreißen
                Stand(-0.12f, 0.03f, -0.12f, -0.1f, -0.1f, 0.34f);
                Turn(Joint.Neck, new(-1.05f, 0, 0), new(-0.6f, 0.1f * side, 0));
                Turn(Joint.Head, new(-0.75f, 0, 0), new(-0.65f, 0, 0.22f * side));
                break;
            case StrikeKind.Toss: // Stirn tief, dann mit dem ganzen Gewicht vor und ein Horn von unten hochwerfen
                Stand(-0.07f, 0.05f, -0.09f, -0.05f, -0.2f, 0.44f);
                Turn(Joint.Neck, new(-0.5f, -0.1f * side, 0), new(-0.12f, 0.2f * side, 0));
                Turn(Joint.Head, new(-0.45f, 0, 0.1f * side), new(-0.1f, 0.12f * side, -0.38f * side));
                break;
            case StrikeKind.Hook: // Rüssel tief zur Seite, die Hauer nach oben reißen
                Stand(-0.08f, 0.05f, -0.14f, -0.12f, -0.14f, 0.42f);
                Turn(Joint.Neck, new(-0.32f, 0.26f * side, 0), new(0.12f, -0.2f * side, 0));
                Turn(Joint.Head, new(-0.12f, 0.2f * side, 0.12f * side), new(0.3f, -0.18f * side, -0.34f * side));
                break;
            case StrikeKind.Rear: // aufbäumen und mit den Hörnern herunterkommen
                Stand(0.62f, -0.1f, 0.12f, -0.12f, -0.1f, 0.4f, null, wind);
                Turn(Joint.Neck, new(-0.35f, 0, 0), new(-0.72f, 0, 0));
                Turn(Joint.Head, new(-0.55f, 0, 0), new(-0.7f, 0, 0));
                break;
            case StrikeKind.Kick: // Kopf hoch, vorn anheben und mit einem Vorderlauf zuschlagen
                var hoof = side < 0 ? Joint.FrontLeft : Joint.FrontRight;
                float back = Coat.Step(Hit + 0.05f, Hit + 0.25f, t); // danach setzt er den Lauf wieder auf
                Stand(0.3f, 0.06f, 0.05f, -0.05f, -0.12f, 0.32f, (hoof, new Vector2(0.75f, -0.7f) * wind + new Vector2(0.5f, -1.15f) * hit * (1 - back)), wind);
                Turn(Joint.Neck, new(0.05f, 0, 0), new(0.1f, 0, 0));
                Turn(Joint.Head, new(-0.12f, 0, 0), new(0.05f, 0, 0));
                break;
            case StrikeKind.Paw: // halb aufrichten, eine Pranke hoch, quer herunter
                var leg = side < 0 ? Joint.FrontLeft : Joint.FrontRight;
                float down = Coat.Step(Hit, Hit + 0.16f, t); // die Pranke fegt weiter bis zum Boden
                Stand(0.5f, 0.04f, 0.06f, -0.1f, -0.1f, 0.26f, (leg, new Vector2(1.75f, -0.75f) * wind + new Vector2(0.75f, -0.95f) * hit * (1 - down)), wind);
                pose[leg] += new Vector3(0, 0, side * (0.55f * wind - 0.45f * hit * (1 - down)));
                pose[Joint.Body] += new Vector3(0, side * (-0.12f * wind + 0.18f * hit), side * -0.06f * wind);
                Turn(Joint.Neck, new(-0.38f, 0.12f * side, 0), new(-0.1f, 0.12f * side, 0));
                pose[Joint.Jaw] = new Vector3(-0.42f * weight, 0, 0);
                break;
        }
        pose[Joint.EarLeft] += new Vector3(0.45f * weight, 0, 0);
        pose[Joint.EarRight] += new Vector3(0.45f * weight, 0, 0);
        pose.Blink *= 1 - weight;
        HangBeard(pose);
    }

    // ---------------- Treffer ----------------

    /// <summary>Zucken nach einem Treffer vor <paramref name="t"/> Sekunden: Kopf hoch und zur Seite, Maul auf, Ohren zurück.</summary>
    public static void Flinch(AnimalPose pose, Gait gait, float t, int side)
    {
        if (t is < 0 or >= FlinchSeconds) return;
        float e = Coat.Step(0, 0.05f, t) * (1 - Coat.Step(0.12f, FlinchSeconds, t));
        if (gait.Kind == GaitKind.Hulk) e *= 0.4f; // ihn hält ein Treffer kaum auf
        if (gait.Kind is GaitKind.Crab or GaitKind.Frog or GaitKind.Jelly)
        {
            pose[Joint.Body] += new Vector3(-0.12f, 0, 0.2f * side) * e; // haben keinen Hals
            return;
        }
        if (gait.Kind >= GaitKind.Fluke && !IsRegional(gait.Kind)) // zucken mit dem ganzen Leib
        {
            pose[Joint.Body] += new Vector3(0.08f, 0.16f * side, 0.14f * side) * e;
            pose[Joint.Tail] += new Vector3(0, -0.22f * side, 0) * e;
            if (e > 0.5f) pose.Blink = 1;
            return;
        }
        Span<Footing> feet = stackalloc Footing[6];
        var legs = StiltsOf(gait);
        FeetOf(pose, gait, legs, feet);
        pose[Joint.Body] += new Vector3(-0.04f, 0.05f * side, 0.09f * side) * e;
        StandOn(pose, gait, legs, feet); // Monster halten die Füße am Boden
        pose[Joint.Neck] += new Vector3(0.28f, 0.3f * side, 0) * e;
        pose[Joint.Head] += new Vector3(-0.1f, 0.12f * side, -0.12f * side) * e;
        pose[Joint.Jaw] += new Vector3(-0.35f * e, 0, 0);
        pose[Joint.EarLeft] += new Vector3(0.55f * e, 0, 0);
        pose[Joint.EarRight] += new Vector3(0.55f * e, 0, 0);
        pose[Joint.Tail] += new Vector3(-0.35f * e, 0, 0);
        if (e > 0.5f) pose.Blink = 1;
        HangBeard(pose);
    }

    // ---------------- Umfallen ----------------

    /// <summary>So lange fällt das Tier: große langsamer als kleine.</summary>
    public static float FallSeconds(Gait gait, float scale) => gait.Kind switch
    {
        GaitKind.Shambler => 1.1f,
        GaitKind.Crawler => 0.6f,
        GaitKind.Spitter => WitherSeconds,
        GaitKind.Scurrier => ScatterSeconds,
        GaitKind.Hulk => CollapseSeconds,
        GaitKind.Crab or GaitKind.Frog or GaitKind.Jelly => WaterFallSeconds,
        GaitKind.Rimestilt or GaitKind.Stumpling or GaitKind.Palegill => 1.1f,
        >= GaitKind.Fluke => 0.9f,
        _ => MathF.Min(1.08f, 0.55f + 0.42f * gait.LegLength * scale), // auch ein Elch liegt nach gut einer Sekunde
    };

    /// <summary>
    /// Tod: Die Beine knicken ein, das Tier kippt auf die Seite und erschlafft. <paramref name="p"/> läuft von 0 (steht) bis 1, dort ist es die
    /// Haltung aus <see cref="Lying"/>. Liefert die Neigung zur Seite in Rad (0 bis π/2, beim Aufschlag federt sie kurz). Monster kippen nicht:
    /// Der Schlickgänger zerfließt, der Klüftling zerfällt in seine Steine, der Dornspucker welkt, der Huscher zerstiebt, der Erzrücken bricht zusammen.
    /// </summary>
    public static float Fall(AnimalPose pose, Gait gait, float p)
    {
        if (gait.Kind >= GaitKind.Shambler && gait.Kind != GaitKind.Duck)
        {
            pose.Clear();
            p = System.Math.Clamp(p, 0, 1);
            if (RegionalFall(pose, gait, p)) return 0;
            switch (gait.Kind)
            {
                case GaitKind.Shambler: Melt(pose, gait, p); break;
                case GaitKind.Crawler: Crumble(pose, gait, p); break;
                case GaitKind.Spitter: Wither(pose, gait, p); break;
                case GaitKind.Scurrier: Scatter(pose, gait, p); break;
                case GaitKind.Hulk: Collapse(pose, gait, p); break;
                default: Expire(pose, gait, p); break;
            }
            return 0;
        }
        Lying(pose, gait);
        if (p >= 1) return MathF.PI / 2;
        p = MathF.Max(0, p);
        float limp = Coat.Step(0.56f, 0.92f, p), buckle = Coat.Step(0, 0.36f, p) * (1 - Coat.Step(0.68f, 0.92f, p)), up = Coat.Step(0, 0.12f, p) * (1 - Coat.Step(0.12f, 0.45f, p));
        foreach (var joint in (ReadOnlySpan<Joint>)[Joint.Neck, Joint.Head, Joint.Tail]) pose[joint] *= limp;
        foreach (var (upper, _) in Legs)
            foreach (var joint in (ReadOnlySpan<Joint>)[upper, upper + 4, upper + 8]) pose[joint] *= limp;
        pose[Joint.Neck] += new Vector3(0.22f * up - 0.5f * buckle, 0, 0);
        pose[Joint.Head] += new Vector3(0.15f * up - 0.1f * buckle, 0, 0);
        pose[Joint.Jaw] = new Vector3(-0.3f * up, 0, 0);
        pose.Blink = Coat.Step(0.1f, 0.5f, p);
        // vorn brechen sie zuerst ein
        Plant(pose, gait, -0.16f * buckle, -0.4f * buckle, 0, Coat.Step(0, 0.1f, p) * (1 - limp));
        HangBeard(pose);
        float tip = System.Math.Clamp((p - 0.2f) / 0.58f, 0, 1);
        float spring = p > 0.78f ? 0.07f * MathF.Sin((p - 0.78f) / 0.22f * MathF.PI) : 0;
        return MathF.PI / 2 * MathF.Pow(tip, 2.2f) - spring;
    }

    /// <summary>Der Bart hängt nach unten, auch wenn der Kopf am Boden ist; dort liegt er halb auf.</summary>
    private static void HangBeard(AnimalPose pose) => pose[Joint.Beard] = new Vector3(-0.38f * (pose[Joint.Neck].X + pose[Joint.Head].X), 0, 0);
}
