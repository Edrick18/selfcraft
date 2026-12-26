using Selfcraft.Core.Server;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Was ein Tier gegenüber einem Menschen gerade tut: nichts, herschauen, langsam weggehen, fliehen, anpirschen (oder hungrig folgen), drohen,
/// Scheinangriff (rennt heran und hält davor), angreifen und verfolgen.
/// </summary>
public enum Act : byte { Ignore, Watch, Avoid, Flee, Stalk, Threaten, Bluff, Attack }

/// <summary>Stimmung, die man dem Tier ansieht; geht als kleine Nachricht an die Spiele.</summary>
public enum Mood : byte { Calm, Alert, Threat, Graze, Stalk, Rest }

/// <summary>Wie sich der Mensch bewegt.</summary>
public enum Pace : byte { Still, Sneak, Walk, Run }

/// <summary>
/// Wesen einer Rasse: Entfernungen in Blöcken, Zeiten in Sekunden, Anteile von 0 bis 1. Alle Zahlen sind vorläufig, von Claude gesetzt, nach dem,
/// was man über die Tiere weiß.
/// </summary>
public sealed record TemperDef(EntityKind Kind, byte Breed)
{
    /// <summary>So weit bemerkt es einen gehenden Menschen, und so weit eine Mutter mit Jungen.</summary>
    public double Notice { get; init; }
    public double NoticeWithYoung { get; init; }

    /// <summary>Was es dann in der Ferne tut: weggehen, fliehen oder sich anpirschen.</summary>
    public Act Far { get; init; } = Act.Avoid;

    /// <summary>Näher duldet es niemanden.</summary>
    public double Near { get; init; }

    /// <summary>So lange droht es, bevor es rennt, und mit diesem Anteil ist das nur ein Scheinangriff.</summary>
    public double ThreatSeconds { get; init; }
    public double Bluffs { get; init; }

    /// <summary>Hungrig greift es ab hier an (0: nie), nach so kurzem Drohen.</summary>
    public double HungryRange { get; init; }
    public double HungryThreatSeconds { get; init; }

    /// <summary>Wer den Jungen näher kommt, wird bedroht; kämpft die Mutter für sie, greift sie gleich darauf an, der Eisbär wie bei <see cref="Hunter"/>.</summary>
    public double YoungRange { get; init; }
    public bool FightsForYoung { get; init; }

    /// <summary>Scheu: Es droht nur, wenn es nicht wegkann oder Junge hat.</summary>
    public bool Shy { get; init; }

    /// <summary>
    /// Für dieses Tier ist ein Mensch Beute, und ein Biss ist ohne Rüstung tödlich: Es droht vor jedem Angriff erst <see cref="ThreatSeconds"/> lang, auch
    /// bei den Jungen und getroffen.
    /// </summary>
    public bool Hunter { get; init; }

    /// <summary>Mit diesem Anteil flieht es nach einem Treffer, und unter diesem Anteil Leben immer.</summary>
    public double FleesWhenHit { get; init; }
    public double BreaksAt { get; init; }
}

/// <summary>Alles, was ein Tier in diesem Augenblick über den Menschen vor sich und über sich selbst weiß.</summary>
public readonly record struct Situation()
{
    public double Distance { get; init; } = 100;

    /// <summary>Abstand des Menschen zum nächsten eigenen Jungen; unendlich, wenn es keine führt.</summary>
    public double YoungDistance { get; init; } = double.PositiveInfinity;
    public bool HasYoung => double.IsFinite(YoungDistance);

    /// <summary>Hunger (<see cref="Hunger"/>) und Leben, beide 0 bis 1.</summary>
    public double Fed { get; init; } = 1;
    public double Health { get; init; } = 1;

    public Pace Pace { get; init; } = Pace.Still;

    /// <summary>So schnell kommt der Mensch näher (Blöcke je Sekunde); negativ: Er entfernt sich.</summary>
    public double Closing { get; init; }

    /// <summary>Nichts Festes steht dazwischen.</summary>
    public bool Seen { get; init; } = true;

    /// <summary>Der Mensch hält rohes Fleisch oder rohen Fisch in der Hand.</summary>
    public bool Meat { get; init; }

    /// <summary>Es ist hungrig, und Kadaver, Fleisch oder Fisch liegt so nah, dass sich der Weg dorthin eher lohnt; oder es frisst schon.</summary>
    public bool Food { get; init; }

    /// <summary>Es wollte weg und kam nicht weiter.</summary>
    public bool Cornered { get; init; }
    public bool Night { get; init; }

    /// <summary>Dieser Mensch hat es, sein Junges oder seine Herde gerade getroffen.</summary>
    public bool Hit { get; init; }

    public CreatureHostility Rule { get; init; } = CreatureHostility.Aggressive;

    /// <summary>So weit folgt es Beute gerade (<see cref="Hunger.PersonRange"/>).</summary>
    public double Range { get; init; } = 16;

    /// <summary>So lange tut es schon, was es gerade tut (Sekunden), und ob dieser Mensch schon einen Scheinangriff erlebt hat.</summary>
    public double Since { get; init; }
    public bool Bluffed { get; init; }
}

/// <summary>
/// Wie sich Tiere gegenüber Menschen benehmen, als reine Regeln ohne Server: Aus der Lage (<see cref="Situation"/>) und dem, was das Tier gerade tut,
/// folgt sein nächstes Verhalten (<see cref="Next"/>). Kein Tier greift grundlos an, und man sieht es kommen: aufmerken, drohen, Scheinangriff,
/// Angriff. Wer sich beim Drohen langsam zurückzieht, dem passiert nichts; wer rennt, wird verfolgt. Nur für den Eisbären ist ein Mensch Beute, aber
/// auch er droht vorher.
/// Ausgeführt wird das in <c>GameServer.Temper.cs</c>. Arten ohne Eintrag verhalten sich wie bisher.
/// </summary>
public static class Temper
{
    private static readonly TemperDef[] Defs =
    [
        // Braunbär: geht Menschen aus dem Weg; zu nahe, bei Jungen und mit leerem Magen ist er gefährlich
        new(EntityKind.Bear, Breeds.Brown)
        {
            Notice = 18, NoticeWithYoung = 24, Far = Act.Avoid, Near = 7, ThreatSeconds = 2, Bluffs = 0.7, HungryRange = 10, HungryThreatSeconds = 1,
            YoungRange = 10, FightsForYoung = true, BreaksAt = 0.25,
        },
        // Schwarzbär: flieht lieber; auch die Mutter droht viel und greift selten an
        new(EntityKind.Bear, Breeds.Black)
        {
            Notice = 14, NoticeWithYoung = 18, Far = Act.Flee, Near = 6, ThreatSeconds = 2.5, Bluffs = 0.9, YoungRange = 10, Shy = true, FleesWhenHit = 0.75, BreaksAt = 0.4,
        },
        // Eisbär: pirscht sich an, hungrig schon von weitem, droht und greift an
        new(EntityKind.Bear, Breeds.Polar)
        {
            Notice = 24, NoticeWithYoung = 24, Far = Act.Stalk, Near = 9, ThreatSeconds = 2, HungryRange = 30, YoungRange = 14, FightsForYoung = true, Hunter = true, BreaksAt = 0.15,
        },
    ];

    public static IReadOnlyList<TemperDef> All => Defs;

    public static TemperDef? Of(EntityKind kind, byte breed) => Defs.FirstOrDefault(d => d.Kind == kind && d.Breed == breed);

    /// <summary>So weit bemerkt dieses Raubtier einen gehenden Menschen höchstens, also auch hungrig oder mit Jungen; <paramref name="air"/>: °C an der Stelle.</summary>
    public static double FarthestNotice(EntityKind kind, byte breed, double air)
    {
        double hunts = Hunger.PersonRange(kind, air);
        return Of(kind, breed) is { } t ? System.Math.Max(hunts, System.Math.Max(t.Notice, System.Math.Max(t.NoticeWithYoung, t.HungryRange))) : hunts;
    }

    /// <summary>Schleichen halbiert die Weite, auf die ein Tier einen Menschen bemerkt, Rennen macht sie anderthalbmal so groß.</summary>
    public static double Loudness(Pace pace) => pace switch { Pace.Sneak => 0.5, Pace.Run => 1.5, _ => 1 };

    /// <summary>Wer verdeckt ist, wird nur halb so weit bemerkt; Fleisch in der Hand riecht ein hungriges Tier weiter; bemerkt ist man eine Weile.</summary>
    private const double Hidden = 0.5, MeatSmell = 1.5, Memory = 1.3;

    /// <summary>Ab diesem Tempo gilt es als Weglaufen oder Näherkommen (Blöcke je Sekunde).</summary>
    public const double RunsAway = 2.5, ComesCloser = 0.8, BacksOff = 0.4;

    /// <summary>Droht es schon, zählt noch, wer etwas weiter weg ist: so viele Blöcke mehr, bei den Jungen so viel Mal so weit (sie laufen ja davon).</summary>
    private const double StillNear = 2.5, StillAtYoung = 1.5;

    /// <summary>So lange schaut es erst her, bevor es geht oder flieht (Sekunden).</summary>
    public const double WatchSeconds = 1.4, StartleSeconds = 0.5;

    /// <summary>So kurz warnt eine Mutter, und so weit muss man von den Jungen weg sein, damit sie ablässt.</summary>
    public const double MotherWarns = 0.8, YoungClear = 20;

    /// <summary>Der Scheinangriff endet so nah vor dem Menschen oder nach dieser Zeit; wer dann stehen bleibt, vor dem weicht es zurück, und zwar so lange.</summary>
    public const double BluffStop = 2.8, BluffSeconds = 4, StandOff = 3, LeaveSeconds = 8;

    /// <summary>
    /// So weit verfolgt es jemanden, den es nur vertreiben will, und so weit den, der es getroffen hat. Beute folgt es bis <see cref="Situation.Range"/>; so nah
    /// kommt der hungrige Eisbär auch heran, bevor er droht.
    /// </summary>
    public const double DriveOff = 14, Pursue = 26;

    /// <summary>Satt lässt der Eisbär Menschen in Ruhe, aber so nah droht er.</summary>
    public const double HunterTouch = 5;

    /// <summary>So nah wagt sich ein scheuer Bär nachts an Fleisch in der Hand.</summary>
    public const double ShyBegs = 9;

    /// <summary>
    /// Was es als Nächstes tut. <paramref name="now"/>: was es gerade tut (seit <see cref="Situation.Since"/>); <paramref name="roll"/> von 0 bis 1
    /// entscheidet zwischen Scheinangriff und Angriff.
    /// </summary>
    public static Act Next(TemperDef t, in Situation s, Act now, double roll)
    {
        bool hungry = s.Fed < Hunger.Hungry;
        // Weltregel: „friedlich“ greift an, wer getroffen wurde; „keine Monster“ heißt nur friedliche Tiere, dann droht auch keines
        bool attacks = s.Rule == CreatureHostility.Aggressive || s.Rule == CreatureHostility.Passive && s.Hit, threatens = s.Rule != CreatureHostility.Off;
        bool flees = s.Pace == Pace.Run && s.Closing < -RunsAway;

        if (s.Hit) return s.Health < t.BreaksAt || !attacks ? Act.Flee : s.Distance > Pursue ? Act.Ignore : t.Hunter && now != Act.Attack ? Warns(t, s, now) : Act.Attack;

        // Ein Angriff läuft, bis der Grund weg ist
        if (now == Act.Attack)
        {
            if (!attacks) return Act.Avoid;
            if (t.FightsForYoung && s.HasYoung && s.YoungDistance < YoungClear) return Act.Attack;
            return s.Distance <= (hungry || t.Hunter && s.Fed < Hunger.Full ? s.Range : DriveOff) ? Act.Attack : Act.Watch;
        }
        if (now == Act.Bluff)
        {
            if (flees && attacks) return Act.Attack;
            return s.Distance <= BluffStop || s.Since >= BluffSeconds ? Act.Threaten : Act.Bluff;
        }

        double notice = System.Math.Max(s.HasYoung ? t.NoticeWithYoung : t.Notice, hungry && attacks ? t.HungryRange : 0);
        double senses = Loudness(s.Pace) * (s.Seen ? 1 : Hidden) * (hungry && s.Meat ? MeatSmell : 1);
        if (s.Distance > notice * (now == Act.Ignore ? senses : System.Math.Max(Memory, senses))) return Act.Ignore;

        bool atYoung = s.YoungDistance <= t.YoungRange * (now == Act.Threaten ? StillAtYoung : 1);
        if (atYoung && t.FightsForYoung && !t.Hunter && s.Seen && threatens)
            return now == Act.Threaten && attacks && s.Since >= MotherWarns ? Act.Attack : Act.Threaten;

        // Futter am Boden geht vor, solange ihm keiner zu nahe steht; ein scheuer Bär kommt nur nachts und lässt sich vertreiben
        bool dares = !t.Shy || s.Night && s.Closing < ComesCloser;
        if (s.Food && s.Distance > t.Near && dares) return Act.Ignore;
        if (t.Hunter) return !s.Seen || !threatens ? Act.Watch : attacks && s.Fed < Hunger.Full ? Preys(t, s, now, hungry, atYoung) : HoldsGround(t, s, now, attacks, atYoung);
        if (hungry)
        {
            if (t.HungryRange > 0 && attacks && s.Seen)
            {
                if (s.Distance > t.HungryRange) return Act.Stalk;
                return now == Act.Threaten && s.Since >= t.HungryThreatSeconds ? Act.Attack : Act.Threaten;
            }
            if (t.Shy && s.Meat && dares && attacks) return s.Distance > ShyBegs ? Act.Stalk : Act.Watch;
        }

        if ((s.Distance <= t.Near + (now == Act.Threaten ? StillNear : 0) || atYoung) && s.Seen && threatens && (!t.Shy || s.Cornered || atYoung))
        {
            bool dared = s.Bluffed && s.Closing > ComesCloser; // kommt nach dem Scheinangriff noch näher
            if (now == Act.Avoid && s.Since < LeaveSeconds && !dared) return Act.Avoid;
            if (now != Act.Threaten) return Act.Threaten;
            if (!attacks) return s.Since < 2 * t.ThreatSeconds ? Act.Threaten : Act.Avoid;
            if (flees && !t.Shy || dared) return Act.Attack;
            if (s.Closing < -BacksOff || s.Distance > t.Near && !atYoung) return s.Since < t.ThreatSeconds ? Act.Threaten : Act.Avoid; // der Mensch gibt nach
            if (s.Bluffed) return s.Since < StandOff ? Act.Threaten : Act.Avoid;
            return s.Since < t.ThreatSeconds ? Act.Threaten : roll < t.Bluffs ? Act.Bluff : Act.Attack;
        }
        // Er ist aus der Nähe gegangen: langsam war richtig, rennen nicht
        if (now == Act.Threaten) return flees && attacks && !t.Shy && s.Distance <= t.Near + 5 ? Act.Attack : Act.Avoid;

        switch (t.Far)
        {
            case Act.Flee:
                if (now is Act.Flee or Act.Avoid || s.Distance < t.Near) return Act.Flee;
                return now == Act.Watch && s.Since >= StartleSeconds ? Act.Flee : Act.Watch;
            default:
                return now is Act.Avoid or Act.Flee || now == Act.Watch && s.Since >= WatchSeconds ? Act.Avoid : Act.Watch;
        }
    }

    /// <summary>Der Eisbär droht zu Ende, bevor er angreift.</summary>
    private static Act Warns(TemperDef t, in Situation s, Act now) => now == Act.Threaten && s.Since >= t.ThreatSeconds ? Act.Attack : Act.Threaten;

    /// <summary>Der Eisbär hat Hunger oder ist nur halb satt: Er pirscht sich an, droht und greift an. Wer beim Drohen gleich wegrennt, ist dann zu weit weg.</summary>
    private static Act Preys(TemperDef t, in Situation s, Act now, bool hungry, bool atYoung) =>
        s.Distance > (hungry ? s.Range : t.Near + (now == Act.Threaten ? StillNear : 0)) && !atYoung ? Act.Stalk : Warns(t, s, now);

    /// <summary>Satt droht der Eisbär nur dem, der ihm oder den Jungen zu nahe kommt, und geht dann. Er beißt nur den, der trotzdem weiter auf ihn zukommt.</summary>
    private static Act HoldsGround(TemperDef t, in Situation s, Act now, bool attacks, bool atYoung)
    {
        bool near = s.Distance <= HunterTouch + (now == Act.Threaten ? StillNear : 0) || atYoung, closer = near && s.Closing > ComesCloser;
        if (now == Act.Avoid && s.Since < LeaveSeconds && !closer) return Act.Avoid;
        if (!near) return Act.Watch;
        if (closer && attacks) return Warns(t, s, now);
        return now == Act.Threaten && s.Since >= t.ThreatSeconds + StandOff ? Act.Avoid : Act.Threaten;
    }

    /// <summary>Bleibt es nach einem Treffer und kämpft, oder flieht es? <paramref name="health"/>: Anteil Leben danach.</summary>
    public static bool StandsAndFights(TemperDef t, double health, bool youngNear, double roll) =>
        health >= t.BreaksAt && (youngNear && t.FightsForYoung || roll >= t.FleesWhenHit);

    /// <summary>Woran man das Verhalten erkennt. Beim Rennen und Zuschlagen spricht die Bewegung selbst.</summary>
    public static Mood MoodOf(Act act) => act switch
    {
        Act.Watch => Mood.Alert,
        Act.Threaten or Act.Bluff => Mood.Threat,
        Act.Stalk => Mood.Stalk,
        _ => Mood.Calm,
    };
}
