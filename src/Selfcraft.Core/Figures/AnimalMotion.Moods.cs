using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

/// <summary>Wie stark jede Stimmung gerade die Haltung prägt, 0 bis 1. Ein Tier gleitet von einer in die andere.</summary>
public struct MoodMix
{
    public float Alert { get; private set; }
    public float Threat { get; private set; }
    public float Graze { get; private set; }
    public float Stalk { get; private set; }
    public float Rest { get; private set; }

    /// <summary>Ganz in dieser Stimmung.</summary>
    public static MoodMix Full(Mood mood)
    {
        var mix = new MoodMix();
        mix.Towards(mood, 100);
        return mix;
    }

    /// <summary>Rückt in <paramref name="dt"/> Sekunden auf die gemeldete Stimmung zu: Aufmerken geht schnell, Hinlegen langsam.</summary>
    public void Towards(Mood mood, double dt)
    {
        Alert = Step(Alert, mood == Mood.Alert, 0.3);
        Threat = Step(Threat, mood == Mood.Threat, 0.5);
        Graze = Step(Graze, mood == Mood.Graze, 0.7);
        Stalk = Step(Stalk, mood == Mood.Stalk, 0.5);
        Rest = Step(Rest, mood == Mood.Rest, 1.2);
        float Step(float now, bool on, double seconds) => System.Math.Clamp(now + (on ? 1 : -1) * (float)(dt / seconds), 0, 1);
    }

    public readonly bool None => Alert + Threat + Graze + Stalk + Rest <= 0;
}

/// <summary>
/// Haltung nach der Stimmung (<see cref="Mood"/>), über Stand und Gang gelegt: Kopf hoch und herschauen, der Bär richtet sich drohend auf, geducktes
/// Anpirschen, Fressen am Kadaver, Ruhen auf dem Bauch. Der Hase kennt davon nur zwei: Er macht sich lang oder drückt sich flach an den Boden.
/// </summary>
public static partial class AnimalMotion
{
    /// <summary>So weit richtet sich ein drohender Bär auf (Rad) und schwankt dabei.</summary>
    private const float Upright = 1.05f, UprightSway = 0.02f;

    /// <summary>Um diesen Anteil der Beinlänge duckt sich ein anpirschendes Tier, und so tief sinkt ein ruhendes.</summary>
    private const float Crouch = 0.1f, Belly = 0.56f;

    /// <summary>
    /// Legt die Stimmung über die Haltung aus <see cref="Set"/>. Aufrichten, Fressen und Ruhen gibt es nur im Stehen; wer losrennt, kommt von selbst
    /// wieder auf alle viere.
    /// </summary>
    public static void Moods(AnimalPose pose, Gait gait, in MoodMix mix, double speed, double time, int seed)
    {
        if (mix.None) return;
        if (IsRegional(gait.Kind)) RegionalMood(pose, gait, mix, speed, time, seed);
        if (gait.Kind == GaitKind.Hopper) Press(pose, gait, mix, speed);
        if (gait.Kind != GaitKind.Walker || gait.FrontLimb is null) return;
        float still = 1 - Coat.Step(0.05f, 0.7f, (float)speed);
        float alert = Ease(mix.Alert), stalk = Ease(mix.Stalk), threat = Ease(mix.Threat), eat = Ease(mix.Graze) * still, rest = Ease(mix.Rest) * still;
        void Ears(float back)
        {
            pose[Joint.EarLeft] += new Vector3(back, 0, 0);
            pose[Joint.EarRight] += new Vector3(back, 0, 0);
        }

        // Wer etwas vorhat, sieht sich nicht um: Der Blick ruht auf dem, was vor ihm ist
        float gaze = 1 - MathF.Max(MathF.Max(alert, stalk), MathF.Max(threat, MathF.Max(eat, rest)));
        pose[Joint.Neck] *= new Vector3(1, gaze, 1);
        pose[Joint.Head] *= new Vector3(1, gaze, gaze);
        if (gait.Graze is { } g)
        {
            // Wer aufmerkt, droht oder ruht, grast nicht: Der Kopf kommt hoch. Pflanzenfresser fressen in ihrer Haltung, nicht wie am Kadaver
            float busy = MathF.Max(MathF.Max(alert, stalk), MathF.Max(threat, rest)), bend = float.Lerp(pose.Grazing * (1 - busy), 1, eat) - pose.Grazing;
            pose[Joint.Neck] += new Vector3(g.Neck * bend, 0, 0);
            pose[Joint.Head] += new Vector3(g.Head * bend, 0, 0);
            pose.Shift(Joint.Neck, pose.ShiftOf(Joint.Neck) + new Vector3(0, 0.05f * gait.LegLength * alert - gait.GrazeDrop * bend, 0)); // beim Aufmerken macht es den Hals lang
            eat = 0;
        }

        if (alert > 0)
        {
            pose[Joint.Neck] += new Vector3(0.38f * alert, 0, 0);
            pose[Joint.Head] += new Vector3(-0.2f * alert, 0, 0);
            Ears(-0.18f * alert);
        }
        if (stalk > 0)
        {
            // Der Rumpf sinkt, die Schultern bleiben stehen und treten hervor
            float low = Crouch * gait.LegLength * stalk;
            pose.Offset -= new Vector3(0, low, 0);
            foreach (var (upper, _) in Legs) pose.Shift(upper, pose.ShiftOf(upper) + new Vector3(0, low, 0));
            pose[Joint.Neck] += new Vector3(-0.3f * stalk, 0, 0);
            pose[Joint.Head] += new Vector3(0.24f * stalk, 0, 0);
            Ears(0.2f * stalk);
        }
        if (threat > 0) Threaten(pose, gait, threat, still, time, seed);
        if (eat > 0) Feed(pose, gait, eat, time, seed);
        if (rest > 0) LieDown(pose, gait, rest, time, seed);
        HangBeard(pose);

        static float Ease(float t) => t * t * (3 - 2 * t);
    }

    /// <summary>Hase: Aufmerksam macht er sich lang; drückt er sich, liegt der Bauch am Boden, der Hals ist gestreckt und die Löffel liegen auf dem Rücken.</summary>
    private static void Press(AnimalPose pose, Gait gait, in MoodMix mix, double speed)
    {
        float still = 1 - Coat.Step(0.05f, 0.7f, (float)speed), flat = Smooth(mix.Stalk) * still, alert = Smooth(mix.Alert) * still, busy = MathF.Max(flat, alert), low = 0.36f * gait.LegLength * flat;
        pose[Joint.Neck] = pose[Joint.Neck] * new Vector3(1 - busy, 1 - busy, 1) + new Vector3(0.45f * alert - 0.55f * flat, 0, 0);
        pose[Joint.Head] = pose[Joint.Head] * new Vector3(1 - busy, 1 - busy, 1 - busy) + new Vector3(-0.3f * alert + 0.5f * flat, 0, 0);
        pose[Joint.Body] *= new Vector3(1 - busy, 1, 1); // wer frisst, richtet sich dafür auf
        pose.Offset = new Vector3(pose.Offset.X, pose.Offset.Y * (1 - busy) - low, pose.Offset.Z);
        foreach (var (upper, _) in Legs) pose.Shift(upper, pose.ShiftOf(upper) + new Vector3(0, low, 0));
        pose.Shift(Joint.Neck, pose.ShiftOf(Joint.Neck) + new Vector3(0, 0.08f * gait.LegLength * alert, 0));
        var fold = new Vector3(1.3f * flat - 0.12f * alert, 0, 0);
        pose[Joint.EarLeft] = pose[Joint.EarLeft] * (1 - busy) + fold;
        pose[Joint.EarRight] = pose[Joint.EarRight] * (1 - busy) + fold;

        static float Smooth(float t) => t * t * (3 - 2 * t);
    }

    /// <summary>Die Beine folgen dem Rumpf von Anfang an ganz, sonst rutschen oder versinken die Füße auf halbem Weg.</summary>
    private static float Firm(float share) => Coat.Step(0, 0.12f, share);

    private static void Threaten(AnimalPose pose, Gait gait, float threat, float still, double time, int seed)
    {
        pose[Joint.EarLeft] += new Vector3(0.35f * threat, 0, 0);
        pose[Joint.EarRight] += new Vector3(0.35f * threat, 0, 0);
        pose.Blink *= 1 - threat;
        // Maul halb offen, es brummt und schnaubt in Stößen
        float huff = 0.5f + 0.5f * (float)System.Math.Sin(time * 5.5 + seed);
        pose[Joint.Jaw] += new Vector3(-(0.2f + 0.18f * huff) * threat * (gait.Graze is null ? 1 : 0.2f), 0, 0); // Pflanzenfresser schnauben nur
        if (gait.Strike != StrikeKind.Paw)
        {
            // Kopf tief, Geweih und Hörner zeigen nach vorn
            var (neck, head) = gait.Strike switch { StrikeKind.Gore => (-0.6f, -0.5f), StrikeKind.Toss => (-0.45f, -0.35f), StrikeKind.Butt or StrikeKind.Rear => (-0.4f, -0.4f), _ => (-0.25f, 0) };
            pose[Joint.Neck] += new Vector3(neck * threat, 0, 0);
            pose[Joint.Head] += new Vector3(head * threat, 0, 0);
            if (gait.Graze is not null) Scrape(pose, gait, threat * still, time, seed);
            return;
        }
        float up = threat * still;
        pose[Joint.Neck] += new Vector3(-0.42f * up - 0.18f * (threat - up), 0, 0);
        pose[Joint.Head] += new Vector3(-0.38f * up + 0.05f * huff * up, 0, 0);
        if (up <= 0) return;
        // auf den Hinterbeinen, die Tatzen hängen vor der Brust; der Rumpf schwankt
        float sway = (float)System.Math.Sin(time * 1.6 + seed);
        Plant(pose, gait, Upright * up, 0.35f * up, -0.27f * up, Firm(up), null, up, new Vector2(1.08f, 0.1f));
        pose[Joint.Body] += new Vector3(0, 0.05f * sway * up, UprightSway * sway * up);
        foreach (var (upper, side) in ((Joint, int)[])[(Joint.FrontLeft, -1), (Joint.FrontRight, 1)])
            pose[upper] += new Vector3(0.06f * sway * side * up, 0, 0.1f * side * up);
    }

    /// <summary>Pflanzenfresser scharren beim Drohen: Alle paar Sekunden zieht ein Vorderlauf dreimal über den Boden nach hinten.</summary>
    private static void Scrape(AnimalPose pose, Gait gait, float share, double time, int seed)
    {
        const double Every = 4.2, Stroke = 0.7;
        share *= MathF.Min(1, 2.5f * Pulse(time, Every, 3 * Stroke, seed * 1.1));
        if (share <= 0) return;
        float round = (float)((time + seed * 1.1) % Every / Stroke) * MathF.Tau, swing = 0.34f * MathF.Cos(round) * share, fold = MathF.Max(0, -MathF.Sin(round)) * share;
        float sink = (1 - MathF.Cos(swing)) * (1 - fold); // zurück bleibt der Huf am Boden, vor hebt ihn die Schulter
        pose.Shift(Joint.FrontLeft, pose.ShiftOf(Joint.FrontLeft) + new Vector3(0, gait.FrontLeg * (0.1f * fold - sink), 0));
        pose[Joint.FrontLeft] += new Vector3(swing + 0.25f * fold, 0, 0);
        pose[Joint.FrontLeftLower] += new Vector3(-0.95f * fold, 0, 0);
        pose[Joint.FrontLeftFoot] += new Vector3(-swing * (1 - fold) - 0.3f * fold, 0, 0);
    }

    /// <summary>Frisst am Kadaver: Schultern tief, das Maul am Boden, es reißt und kaut; ab und zu hebt es den Kopf und sieht sich um.</summary>
    private static void Feed(AnimalPose pose, Gait gait, float eat, double time, int seed)
    {
        float look = Pulse(time, 7.3, 1.8, seed * 1.3);
        eat *= 1 - 0.75f * look;
        const float Tilt = -0.17f, Drop = -0.13f, Nod = -0.3f, Over = 0.09f; // so hoch über dem Boden bleibt das Maul
        // So weit muss der Hals hinunter, damit das Maul den Boden erreicht
        Vector3 body = gait.At(Joint.Body), neck = gait.At(Joint.Neck), head = gait.At(Joint.Head);
        var mouth = Turn(gait.Mouth - head, Nod) + head - neck;
        var root = Turn(neck - body, Tilt) + body + new Vector3(0, Drop * gait.LegLength, 0);
        float reach = MathF.Sqrt(mouth.Y * mouth.Y + mouth.Z * mouth.Z);
        float down = MathF.Asin(System.Math.Clamp((Over - root.Y) / reach, -0.97f, 0.97f)) - MathF.Atan2(mouth.Y, -mouth.Z) - Tilt;
        Plant(pose, gait, Tilt * eat, Drop * eat, 0, Firm(eat));
        float tear = Pulse(time, 3.1, 0.5, seed * 0.7), chew = 0.5f + 0.5f * (float)System.Math.Sin(time * 8 + seed);
        pose[Joint.Neck] += new Vector3((down + 0.12f * tear + 0.02f * chew) * eat, 0, 0);
        pose[Joint.Head] += new Vector3(Nod * eat, 0.16f * (float)System.Math.Sin(time * 21) * tear * eat, 0.2f * tear * eat);
        pose[Joint.Jaw] += new Vector3(-0.2f * chew * eat, 0, 0);

        static Vector3 Turn(Vector3 v, float a) => new(v.X, v.Y * MathF.Cos(a) - v.Z * MathF.Sin(a), v.Y * MathF.Sin(a) + v.Z * MathF.Cos(a));
    }

    /// <summary>Ruht auf dem Bauch, die Beine untergeschlagen, der Kopf tief; es atmet langsam und hat die Augen meist zu.</summary>
    private static void LieDown(AnimalPose pose, Gait gait, float rest, double time, int seed)
    {
        Plant(pose, gait, 0, -Belly * rest, 0, Firm(rest));
        // Wer den Kopf schon im Stehen tief trägt wie Schwein und Bison, senkt ihn im Liegen nicht noch weiter
        float carried = System.Math.Clamp((gait.At(Joint.Head).Y - gait.At(Joint.Neck).Y) / (0.2f * gait.LegLength) - 0.5f, -0.6f, 1);
        pose[Joint.Neck] += new Vector3(-0.2f * carried * rest, 0.12f * (float)System.Math.Sin(time * 0.17 + seed) * rest, 0);
        pose[Joint.Head] += new Vector3(-0.05f * rest, 0, 0);
        if (rest > 0.9f && Pulse(time, 11, 3, seed * 1.7) <= 0) pose.Blink = 1;
        pose.Squash = new Vector3(1 + 0.014f * (float)System.Math.Sin(time * 1.5 + seed) * rest, 1, 1);
    }
}
