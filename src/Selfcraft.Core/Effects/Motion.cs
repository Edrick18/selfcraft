using Selfcraft.Core.Items;
namespace Selfcraft.Core.Effects;

/// <summary>Haltung einer Klötzchenfigur in einem Augenblick: Beinwinkel, Wippen des Körpers und Kopf (Nicken, Drehen; Rad, Blöcke).</summary>
public readonly record struct CreaturePose(float Leg, float Bob, float HeadPitch, float HeadYaw);

/// <summary>
/// Lage des Arms in der Ich-Sicht gegenüber der Ruhelage: Verschiebung (Blöcke, Kameraraum), Drehung um die Schulter und Kippen im
/// Handgelenk (Rad), mit dem der Gegenstand zuschlägt.
/// </summary>
public readonly record struct HandPose(float X, float Y, float Z, float Pitch, float Yaw, float Roll, float Wrist);

/// <summary>Schlagbewegungen je Werkzeugart: Stoß, Hieb schräg, Schlag von oben, Stich nach unten, Heranziehen, Schnitt,
/// Mähschwung, gerader Stich, Hammerschlag, Reiben, Sägen, beidhändiger Hieb, Andrücken eines laufenden Elektrowerkzeugs, Stampfen.</summary>
public enum SwingStyle : byte { Punch, Chop, Pick, Dig, Pull, Slash, Reap, Thrust, Hammer, Drill, Saw, Cleave, Power, Ram, Knap }

/// <summary>Lage eines Werkzeugs in der Faust: erst um den Stiel (Yaw), dann nach vorn (Pitch), dann seitlich (Roll), in Rad.</summary>
public readonly record struct HoldPose(float Pitch, float Yaw, float Roll, float Size = 0.36f);

/// <summary>
/// Grafik-Plan, Teil 8: Bewegungen der Figuren ohne Godot, damit sie sich prüfen lassen. Tiere setzen die Beine im Gang, wippen dabei
/// und halten den Kopf ruhig; stehen sie, sehen sie sich um, Grasfresser senken ab und zu den Kopf zum Fressen, der Schwanz pendelt.
/// Der Arm in der Ich-Sicht holt beim Schlagen nach vorn unten aus, wippt beim Gehen und taucht beim Wechsel des Gegenstands kurz ab.
/// </summary>
public static class Motion
{
    /// <summary>Welche Schlagbewegung ein Werkzeug macht; ohne Werkzeug (null) der einfache Stoß.</summary>
    public static SwingStyle StyleOf(ToolKind? kind) => kind switch
    {
        ToolKind.Axe or Items.Crowbars.Kind => SwingStyle.Chop,
        ToolKind.Pickaxe or Content.OreIds.ProspectingPick => SwingStyle.Pick,
        ToolKind.Shovel or Content.WeatherPack.ShovelKind or Content.WeatherPack.BroomKind => SwingStyle.Dig,
        ToolKind.Hoe => SwingStyle.Pull,
        ToolKind.Knife or ToolKind.Sword => SwingStyle.Slash,
        ToolKind.Scythe => SwingStyle.Reap,
        ToolKind.Spear or ToolKind.Chisel => SwingStyle.Thrust,
        ToolKind.Hammer or ToolKind.GeoHammer => SwingStyle.Hammer,
        ToolKind.FireStarter => SwingStyle.Drill,
        ToolKind.Rammer => SwingStyle.Ram,
        ToolKind.Saw => SwingStyle.Saw,
        _ => SwingStyle.Punch,
    };

    /// <summary>Die Bewegung eines bestimmten Werkzeugs: zweite Formen (Werkzeug-Varianten) schlagen teils anders als ihre Art.</summary>
    public static SwingStyle StyleFor(ToolInfo? tool) => tool?.Form switch
    {
        ToolForm.Cleaver => SwingStyle.Chop,
        ToolForm.Sickle => SwingStyle.Slash,
        ToolForm.Club => SwingStyle.Hammer,
        ToolForm.Saw => SwingStyle.Saw,
        ToolForm.Drill => SwingStyle.Drill,
        ToolForm.PowerDrill or ToolForm.Chainsaw => SwingStyle.Power,
        >= ToolForm.PowerSpade and <= ToolForm.CoreDrill => SwingStyle.Power,
        ToolForm.Mace => SwingStyle.Hammer,
        ToolForm.BattleAxe => SwingStyle.Chop,
        ToolForm.WarPick => SwingStyle.Pick,
        ToolForm.Halberd or ToolForm.GreatAxe => SwingStyle.Cleave,
        ToolForm.Pike => SwingStyle.Thrust,
        ToolForm.StunBaton => SwingStyle.Hammer,
        ToolForm.Machete => SwingStyle.Slash,
        ToolForm.TitanAxe => SwingStyle.Chop,
        _ => StyleOf(tool?.Kind),
    };

    /// <summary>
    /// Wie ein bestimmtes Werkzeug in der Faust steht (lange, breite und neue Formen anders als ihre Art). Gehalten wird wie beim Benutzen
    /// (Vorbild Vintage Story): Schneide, Spitze und Schlagfläche zeigen nach vorn zum Ziel, nicht quer zur Kamera. Yaw nahe π/2 heißt
    /// „Schneide nach vorn“, ein negatives Pitch neigt den Stiel nach vorn.
    /// </summary>
    public static HoldPose Hold(ToolInfo tool) => tool.Form switch
    {
        ToolForm.Longsword => new(-0.7f, 1.95f, 0.3f, 0.47f),
        ToolForm.Sledge => new(-0.65f, 1.9f, 0.2f, 0.4f),
        ToolForm.Cleaver => new(-0.85f, 1.9f, 0.25f),
        ToolForm.Sickle => new(-1.1f, 2.9f, 0.15f, 0.34f), // Klinge flach zur Mitte
        ToolForm.Saw => new(-1.0f, 1.85f, 0.15f, 0.4f),
        ToolForm.Drill => new(-1.15f, 0.35f, 0.15f, 0.36f),
        // Elektrowerkzeuge liegen in der Faust: die Spitze nach vorn, 26° zur Mitte und 13° nach oben, sodass man Rücken und linke Seite sieht (vorläufig)
        ToolForm.PowerDrill => new(-1.067f, 2.640f, 1.086f, 0.5f),
        ToolForm.Chainsaw => new(-1.067f, 2.640f, 1.086f, 0.54f),
        >= ToolForm.PowerSpade and <= ToolForm.CoreDrill => new(-1.067f, 2.640f, 1.086f, 0.52f),
        ToolForm.Mace => new(-0.65f, 1.9f, 0.2f, 0.38f),
        ToolForm.BattleAxe => new(-0.65f, 2.05f, 0.2f, 0.41f),
        ToolForm.WarPick => new(-0.65f, 1.9f, 0.2f, 0.41f),
        // Stangenwaffen und Zweihandaxt: groß, damit man ihre Länge sieht, neben dem Fadenkreuz; die Pike liegt zum Stoß fast waagerecht
        ToolForm.Halberd => new(-0.65f, 2.0f, 0.05f, 0.58f),
        ToolForm.GreatAxe => new(-0.6f, 2.05f, 0.1f, 0.5f),
        ToolForm.Pike => new(-1.3f, 1.9f, 0.1f, 0.78f),
        ToolForm.StunBaton => new(-0.7f, 1.9f, 0.25f, 0.38f),
        ToolForm.Machete => new(-0.7f, 1.95f, 0.3f, 0.41f),
        ToolForm.TitanAxe => new(-0.65f, 2.05f, 0.2f, 0.38f),
        _ => Hold(tool.Kind),
    };

    /// <summary>Elektrowerkzeuge hält man waagerecht am Bügelgriff, die Spitze nach vorn (statt an einem Stiel, der aus der Faust nach oben zeigt).</summary>
    public static bool Level(ToolInfo tool) => tool.Form is ToolForm.PowerDrill or ToolForm.Chainsaw or >= ToolForm.PowerSpade and <= ToolForm.CoreDrill;

    /// <summary>Wie das Werkzeug in der Faust steht.</summary>
    public static HoldPose Hold(ToolKind kind) => kind switch
    {
        ToolKind.Axe => new(-0.7f, 2.2f, 0.22f),
        ToolKind.Pickaxe or Content.OreIds.ProspectingPick => new(-0.7f, 2.15f, 0.22f),
        ToolKind.Hoe => new(-0.8f, 2.1f, 0.22f),
        ToolKind.Hammer or ToolKind.GeoHammer => new(-0.65f, 2.15f, 0.22f),
        ToolKind.Shovel or Content.WeatherPack.ShovelKind or Content.WeatherPack.BroomKind => new(-0.95f, 0.15f, 0.15f, 0.42f), // nach vorn gestreckt, das Blatt von oben
        ToolKind.Spear => new(-1.25f, 1.9f, 0.1f, 0.5f),   // zum Stoß nach vorn, die Spitze zum Ziel
        ToolKind.Tongs => new(-1.15f, 0.3f, 0.2f),
        ToolKind.Sword => new(-0.7f, 1.95f, 0.3f, 0.41f),
        ToolKind.Knife => new(-1.05f, 1.9f, 0.25f),
        ToolKind.Chisel => new(-1.2f, 1.57f, 0.2f),
        ToolKind.Scythe => new(-1.15f, 3.14f, 0, 0.4f),    // Stiel nach vorn, das Blatt flach nach links
        ToolKind.Saw => new(-1.1f, 1.75f, 0.15f, 0.4f),    // nach vorn, die Zähne nach unten
        ToolKind.FireStarter => new(-0.2f, 0.4f, 0.15f),
        ToolKind.Bow => new(-0.1f, -2.3f, 0.4f, 0.46f),   // schräg gehalten, die Sehne zum Spieler
        ToolKind.Rammer => new(-1.05f, 0.5f, 0.42f, 0.5f), // der Klotz zeigt nach vorn zur Wand
        ToolKind.Crossbow => new(-1.3f, 3.0f, 0.2f, 0.36f), // ungeladen: nach vorn, die Arme quer
        ToolKind.Needle or ToolKind.BenchTool => new(-1.05f, 0.4f, 0.2f),
        Content.ToolItems.ShearsKind or Content.ToolItems.WrenchKind => new(-1.05f, 0.35f, 0.2f),
        Items.Crowbars.Kind => new(-0.75f, 2.0f, 0.2f, 0.38f),
        Content.ToolItems.GrunterKind => new(-0.6f, 2.7f, 0.22f), // ein Stab, den man in den Boden stößt
        Content.WritingIds.SieveKind => new(-1.35f, 0.1f, 0.15f), // flach wie beim Schütteln
        ToolKind.None => new(-1.0f, 0.35f, 0.15f),          // Kescher: der Reif liegt flach nach vorn
        _ => new(-0.75f, 1.9f, 0.22f),
    };

    /// <summary>
    /// Ein Schlag mit dem Werkzeug: <paramref name="t"/> läuft von 0 (Ruhe) über Ausholen und Treffen wieder zu 1 (Ruhe).
    /// </summary>
    public static HandPose Hand(SwingStyle style, float t, double walkPhase, float walk, float equip)
    {
        t = System.Math.Clamp(t, 0, 1);
        float s = (float)System.Math.Sin(t * System.Math.PI);
        if (style == SwingStyle.Punch) return Hand(s, walkPhase, walk, equip);
        var rest = Hand(0, walkPhase, walk, equip);
        var move = Strike(style, t, s);
        return new HandPose(rest.X + move.X, rest.Y + move.Y, rest.Z + move.Z, rest.Pitch + move.Pitch, rest.Yaw + move.Yaw, rest.Roll + move.Roll,
            rest.Wrist + move.Wrist);
    }

    private static HandPose Strike(SwingStyle style, float t, float s)
    {
        // Ausholen und Treffer: (X, Y, Z, Pitch, Yaw, Roll, Wrist) als Abweichung von der Ruhelage
        (HandPose Back, HandPose Hit) keys = style switch
        {
            // flach genug, dass das Werkzeug auch beim Treffer im Bild bleibt
            SwingStyle.Chop => (new(0.04f, 0.02f, 0.02f, 0.12f, -0.2f, -0.45f, 0.3f), new(-0.15f, 0.11f, -0.1f, -0.06f, 0.3f, 0.45f, -0.35f)),
            SwingStyle.Pick => (new(0, 0.03f, 0.03f, 0.16f, -0.05f, 0, 0.4f), new(-0.1f, 0.13f, -0.13f, -0.08f, 0.16f, 0, -0.45f)),
            SwingStyle.Dig => (new(0, 0.03f, 0.1f, 0.05f, -0.05f, 0, 0.3f), new(-0.1f, 0.13f, -0.2f, -0.04f, 0.18f, 0, -0.2f)),
            SwingStyle.Pull => (new(-0.02f, 0.05f, -0.14f, 0.1f, 0.1f, 0, 0.1f), new(-0.07f, 0.1f, 0.05f, -0.06f, 0.14f, 0, -0.35f)),
            SwingStyle.Slash => (new(0.05f, 0.02f, 0.02f, 0.05f, -0.2f, -0.5f, 0.1f), new(-0.12f, 0.08f, -0.1f, -0.02f, 0.35f, 0.7f, -0.4f)),
            SwingStyle.Reap => (new(0.07f, 0.02f, 0.03f, 0, -0.3f, -0.3f, 0), new(-0.18f, 0.09f, -0.08f, -0.02f, 0.45f, 0.4f, -0.1f)),
            SwingStyle.Thrust => (new(0.02f, 0.02f, 0.17f, 0.03f, -0.05f, 0, 0.05f), new(-0.1f, 0.03f, -0.28f, -0.05f, 0.14f, 0, -0.18f)),
            SwingStyle.Hammer => (new(0.02f, 0.03f, 0.02f, 0.14f, -0.05f, 0, 0.35f), new(-0.1f, 0.1f, -0.09f, -0.08f, 0.2f, 0, -0.45f)),
            // Stampfer: zu sich heran und gerade in die Wand stoßen
            SwingStyle.Ram => (new(0.03f, 0.03f, 0.16f, 0.1f, -0.06f, 0, 0.12f), new(-0.12f, 0.07f, -0.24f, -0.06f, 0.16f, 0, -0.3f)),
            // Schlagstein: kurz anheben und vor sich auf das Stück am Boden schlagen
            SwingStyle.Knap => (new(0, 0.07f, 0.02f, 0.14f, -0.02f, 0, 0.12f), new(-0.2f, -0.01f, -0.17f, -0.14f, 0.2f, 0, -0.3f)),
            // beidhändig: weit nach oben rechts ausholen und quer durchziehen (das Handgelenk kaum zurück, sonst steht der Kopf vor der Nase)
            SwingStyle.Cleave => (new(0.05f, 0.06f, -0.06f, 0.22f, -0.14f, -0.35f, 0.15f), new(-0.15f, 0.11f, -0.1f, -0.08f, 0.28f, 0.45f, -0.5f)),
            _ => default,
        };
        if (style == SwingStyle.Drill) // Feuerbohrer: hin und her reiben
        {
            float rub = (float)System.Math.Sin(t * System.Math.PI * 4);
            return new HandPose(rub * 0.035f * s, -0.04f * s, 0, -0.08f * s, rub * 0.1f * s, 0, -0.2f * s);
        }
        if (style == SwingStyle.Saw) // Kurbelsäge: schiebt vor und zieht zurück, zweimal je Schlag
        {
            float push = (float)System.Math.Sin(t * System.Math.PI * 4);
            return new HandPose(-0.04f * s, 0.03f * s, (-0.06f - push * 0.13f) * s, -0.04f * s, 0.12f * s, 0.25f * s, -0.45f * s);
        }
        if (style == SwingStyle.Power) // Bohrhammer, Kettensäge: ansetzen und andrücken, die Spitze steht am Fadenkreuz; dabei zittert die Maschine schnell
        {
            float press = Smooth(System.Math.Min(1, 4 * System.Math.Min(t, 1 - t)));
            float shake = (float)System.Math.Sin(t * System.Math.PI * 24) * press; // 6 Schwingungen zwischen PressFrom und PressTo
            return new HandPose(-0.04f * press + shake * 0.005f, 0.1f * press + shake * 0.006f, -0.2f * press, 0.1f * press + shake * 0.006f, 0, 0, shake * 0.012f);
        }
        var (backAt, hitAt) = Beats(style);
        if (t < backAt) return Mix(default, keys.Back, Smooth(t / backAt));
        if (t < hitAt)
        {
            float k = (t - backAt) / (hitAt - backAt);
            return Mix(keys.Back, keys.Hit, k * k); // beschleunigt in den Treffer
        }
        // Wucht: am Treffer federt das Werkzeug kurz zurück und bleibt dort einen Moment, dann erst zurück in die Ruhe
        var rebound = Mix(keys.Hit, default, 0.16f);
        float holdAt = hitAt + 0.12f;
        if (t < holdAt) return Mix(keys.Hit, rebound, (float)System.Math.Sin((t - hitAt) / (holdAt - hitAt) * System.Math.PI / 2));
        return Mix(rebound, default, Smooth((t - holdAt) / (1 - holdAt)));
    }

    /// <summary>Bis wohin ausgeholt wird und wann getroffen wird (Anteile eines Schlags); schweres Gerät holt länger aus.</summary>
    public static (float Back, float Hit) Beats(SwingStyle style) => style switch
    {
        SwingStyle.Pick => (0.42f, 0.66f),
        SwingStyle.Cleave => (0.45f, 0.68f),
        SwingStyle.Ram => (0.42f, 0.62f),
        SwingStyle.Chop or SwingStyle.Hammer or SwingStyle.Reap => (0.38f, 0.62f),
        SwingStyle.Slash or SwingStyle.Thrust => (0.24f, 0.5f),
        _ => (0.3f, 0.56f),
    };

    /// <summary>So viele Sekunden nach dem Ausholen trifft der Schlag.</summary>
    public static double HitSeconds(SwingStyle style) => Duration(style) * Beats(style).Hit;

    /// <summary>So lange geht der Arm nach dem Treffer höchstens zurück; dauert der Schlag länger, ruht er, bis der nächste folgt.</summary>
    private const double Recover = 0.5;

    /// <summary>
    /// Stand der Bewegung (0 bis 1), <paramref name="seconds"/> Sekunden nach dem Klick auf ein Tier: Der Treffer im Bild fällt auf den Treffer im
    /// Kampf (<see cref="Blow.Hit"/>), wie lang auch immer das Werkzeug beim Arbeiten ausholt.
    /// </summary>
    public static double At(SwingStyle style, double seconds, Blow blow)
    {
        double hit = Beats(style).Hit;
        return seconds < blow.Hit
            ? System.Math.Max(0, seconds) / blow.Hit * hit
            : System.Math.Min(1, hit + (seconds - blow.Hit) / System.Math.Min(Recover, blow.Seconds - blow.Hit) * (1 - hit));
    }

    /// <summary>In diesem Teil der Bewegung sind Bohrhammer und Kettensäge angesetzt (davor und danach geht es in die Ruhelage).</summary>
    public const double PressFrom = 0.25, PressTo = 0.75;

    /// <summary>
    /// Den Stand der Bewegung um <paramref name="step"/> weiterrücken. Beim Arbeiten folgt Schlag auf Schlag; Elektrowerkzeuge bleiben stattdessen
    /// angesetzt und zittern weiter, bis man loslässt. Sonst läuft die Bewegung aus bis 0 (Ruhe).
    /// </summary>
    public static double Advance(SwingStyle style, double cycle, double step, bool working)
    {
        cycle += step;
        // das Zittern macht in diesem Stück ganze Schwingungen, deshalb ruckt die Wiederholung nicht
        if (working && style == SwingStyle.Power && cycle >= PressTo) return PressFrom + (cycle - PressTo) % (PressTo - PressFrom);
        return cycle < 1 ? cycle : working ? cycle % 1 : 0;
    }

    /// <summary>Dauer eines Schlags in Sekunden.</summary>
    public static float Duration(SwingStyle style) => style switch
    {
        SwingStyle.Pick => 0.6f,
        SwingStyle.Ram => (float)World.Earthen.BlowPause - 0.04f,
        SwingStyle.Knap => (float)Items.AutoWork.KnapSeconds,
        SwingStyle.Cleave => 0.72f,
        SwingStyle.Chop or SwingStyle.Reap => 0.56f,
        SwingStyle.Dig => 0.52f,
        SwingStyle.Pull or SwingStyle.Drill or SwingStyle.Saw => 0.5f,
        SwingStyle.Power => 0.7f,
        SwingStyle.Hammer => 0.45f,
        SwingStyle.Slash or SwingStyle.Thrust => 0.34f,
        _ => 0.4f,
    };

    private static float Smooth(float k) => k * k * (3 - 2 * k);

    private static HandPose Mix(HandPose a, HandPose b, float k) => new(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Z + (b.Z - a.Z) * k,
        a.Pitch + (b.Pitch - a.Pitch) * k, a.Yaw + (b.Yaw - a.Yaw) * k, a.Roll + (b.Roll - a.Roll) * k, a.Wrist + (b.Wrist - a.Wrist) * k);

    /// <summary>
    /// Gang der Klötzchenfiguren (Monster und Mitspieler; Tiere bewegt <see cref="Figures.AnimalMotion"/>): <paramref name="phase"/> läuft mit dem Gang, <paramref name="amount"/> 0 (steht) bis 1 (läuft), <paramref name="time"/> in
    /// Sekunden, <paramref name="seed"/> macht jede Figur anders.
    /// </summary>
    public static CreaturePose Creature(double phase, double amount, double time, int seed)
    {
        float a = (float)System.Math.Clamp(amount, 0, 1);
        float leg = (float)System.Math.Sin(phase) * 0.7f * a;
        float bob = (float)System.Math.Abs(System.Math.Sin(phase)) * 0.035f * a;

        // im Stehen umsehen: zwei langsame Schwingungen, je Figur versetzt
        double t = time * 0.35 + seed * 1.7;
        float look = (float)(System.Math.Sin(t) * 0.55 + System.Math.Sin(t * 2.3 + 1) * 0.25) * (1 - a);
        float pitch = (float)System.Math.Sin(phase * 2) * 0.06f * a + (float)System.Math.Sin(t * 0.7 + 2) * 0.08f * (1 - a);

        return new CreaturePose(leg, bob, pitch, look);
    }

    /// <summary>
    /// Arm in der Ich-Sicht: <paramref name="swing"/> 0..1 (1 = Schlag ganz durch), <paramref name="walkPhase"/> und
    /// <paramref name="walk"/> (0..1) vom Gehen, <paramref name="equip"/> 1 gleich nach dem Wechsel, dann gegen 0.
    /// </summary>
    public static HandPose Hand(float swing, double walkPhase, float walk, float equip)
    {
        float s = System.Math.Clamp(swing, 0, 1), w = System.Math.Clamp(walk, 0, 1), e = System.Math.Clamp(equip, 0, 1);
        // Schlag: der Arm stößt etwas vor und zur Mitte, das Handgelenk kippt den Gegenstand nach vorn unten
        float pitch = -0.15f * s - 0.5f * e;
        float yaw = 0.3f * s;
        float roll = -0.15f * s;
        float wrist = -0.85f * s;
        float x = -0.1f * s + (float)System.Math.Cos(walkPhase) * 0.014f * w;
        float y = 0.06f * s - (float)System.Math.Abs(System.Math.Sin(walkPhase)) * 0.022f * w - 0.38f * e;
        float z = -0.12f * s;
        return new HandPose(x, y, z, pitch, yaw, roll, wrist);
    }
}
