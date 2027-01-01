using Selfcraft.Core.Server;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Was ein Tier gegenüber einem Menschen gerade tut: nichts, herschauen, langsam weggehen, fliehen, anpirschen (oder hungrig folgen), drohen,
/// Scheinangriff (rennt heran und hält davor), angreifen und verfolgen, neugierig näher kommen, mit den anderen einen Ring um die Jungen schließen.
/// </summary>
public enum Act : byte { Ignore, Watch, Avoid, Flee, Stalk, Threaten, Bluff, Attack, Approach, Guard }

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

    /// <summary>
    /// Neugierig: Hat es keinen Hunger, kommt es so nah heran, sieht so lange (<see cref="StareSeconds"/>) zu und geht wieder. 0: nie.
    /// </summary>
    public double ComesTo { get; init; }

    /// <summary>So lange sieht es her, bevor es geht oder weitergrast (Sekunden).</summary>
    public double StareSeconds { get; init; }

    // ---------------- Pflanzenfresser ----------------

    /// <summary>Für dieses Tier ist jeder Mensch eine Gefahr und keiner Beute.</summary>
    public bool Grazer { get; init; }

    /// <summary>Kommt jemand so nah, flieht es, und erst so weit weg bleibt es stehen und sieht zurück.</summary>
    public double FleesAt { get; init; }
    public double FleesTo { get; init; }

    /// <summary>Kommt jemand so nah, geht es ihm im Trab aus dem Weg. 0: Es sieht her und geht erst nach einer Weile.</summary>
    public double AvoidsAt { get; init; }

    /// <summary>Hält stand: Unter <see cref="Near"/> droht es, und wer so nah kommt, den greift es danach an. 0: Es flieht nur.</summary>
    public double ChargesAt { get; init; }

    /// <summary>Kommt es nicht weg, droht es dem, der so nah ist, und greift ihn dann an. 0: Auch in der Enge drückt es sich nur weg.</summary>
    public double AtBay { get; init; }

    /// <summary>Flieht in Sprüngen.</summary>
    public bool Bounds { get; init; }

    /// <summary>Drückt sich flach an den Boden und verlässt sich darauf, dass man es übersieht.</summary>
    public bool Hides { get; init; }

    /// <summary>Schlägt auf der Flucht Haken.</summary>
    public bool Zigzags { get; init; }

    /// <summary>Flieht dorthin, wo es bergauf geht, und setzt dabei natürliche Stufen bis zu so vielen Blöcken hinauf (1: wie jedes Tier).</summary>
    public bool Uphill { get; init; }
    public int Climbs { get; init; } = 1;

    /// <summary>Bei Gefahr stellen sich die Großen um die Kälber.</summary>
    public bool Rings { get; init; }

    /// <summary>Erschrickt eines, rennt die ganze Herde los und stößt um, was im Weg steht.</summary>
    public bool Stampedes { get; init; }

    /// <summary>Misst sich mit anderen Männchen: Sie nehmen Anlauf und stoßen die Hörner gegeneinander.</summary>
    public bool Spars { get; init; }

    /// <summary>Die Herde läuft hinter einem Leittier her, auf der Flucht und wenn sie weiterzieht.</summary>
    public bool Follows { get; init; }

    /// <summary>Wesen des Männchens und das in der Brunft; null: wie das Weibchen und wie sonst.</summary>
    public TemperDef? Bull { get; init; }
    public TemperDef? Rutting { get; init; }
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

    /// <summary>Es lebt in einem Pferch und hat sich an Menschen etwas gewöhnt; es ruht gerade; hingelegtes Futter lockt es.</summary>
    public bool Penned { get; init; }
    public bool Dozes { get; init; }
    public bool Tempted { get; init; }
    public bool Night { get; init; }

    /// <summary>Dieser Mensch hat es, sein Junges oder seine Herde gerade getroffen.</summary>
    public bool Hit { get; init; }

    public CreatureHostility Rule { get; init; } = CreatureHostility.Aggressive;

    /// <summary>So weit folgt es Beute gerade (<see cref="Hunger.PersonRange"/>).</summary>
    public double Range { get; init; } = 16;

    /// <summary>Einer aus seinem Rudel ist schon hinter diesem Menschen her.</summary>
    public bool Pack { get; init; }

    /// <summary>Diesen Menschen lässt es gerade in Ruhe: Es hat ihn genug gesehen oder die Verfolgung aufgegeben.</summary>
    public bool Left { get; init; }

    /// <summary>So lange tut es schon, was es gerade tut (Sekunden), und ob dieser Mensch schon einen Scheinangriff erlebt hat.</summary>
    public double Since { get; init; }
    public bool Bluffed { get; init; }
}

/// <summary>
/// Wie sich Tiere gegenüber Menschen benehmen, als reine Regeln ohne Server: Aus der Lage (<see cref="Situation"/>) und dem, was das Tier gerade tut,
/// folgt sein nächstes Verhalten (<see cref="Next"/>). Kein Tier greift grundlos an, und man sieht es kommen: aufmerken, drohen, Scheinangriff,
/// Angriff. Wer sich beim Drohen langsam zurückzieht, dem passiert nichts; wer rennt, wird verfolgt. Nur für den Eisbären ist ein Mensch Beute, aber
/// auch er droht vorher. Pflanzenfresser fliehen oder halten stand (<see cref="Grazes"/>).
/// Ausgeführt wird das in <c>GameServer.Temper.cs</c>. Arten und Rassen ohne Eintrag verhalten sich wie bisher, auch der Grauwolf.
/// </summary>
public static class Temper
{
    // Rothirsch und Rentier fliehen in Vintage Story ab 20 Blöcken, und ein getroffener Hirsch wehrt sich dort jedes zweite Mal
    private static readonly TemperDef RedDeer = new(EntityKind.Deer, Breeds.RedDeer)
    {
        Grazer = true, Notice = 24, FleesAt = 20, FleesTo = 32, StareSeconds = 4, FleesWhenHit = 1, BreaksAt = 0.4,
    };
    private static readonly TemperDef Reindeer = new(EntityKind.Deer, Breeds.Reindeer)
    {
        Grazer = true, Notice = 24, FleesAt = 20, FleesTo = 32, StareSeconds = 4, FleesWhenHit = 1, BreaksAt = 0.4, Follows = true,
    };
    // Die weiteren Hirsche fliehen wie Reh oder Rothirsch, nach ihrer Größe (vorläufig, Claude): die kleinen spät und in Sprüngen, die Rudeltiere
    // früh und als Ganzes
    private static TemperDef Flighty(byte breed, double notice, double flees, double to, double hit, bool bounds = false, bool follows = false) =>
        new(EntityKind.Deer, breed) { Grazer = true, Notice = notice, FleesAt = flees, FleesTo = to, StareSeconds = bounds ? 6 : 4, FleesWhenHit = hit, BreaksAt = 0.4, Bounds = bounds, Follows = follows };

    // Dort greift jeder zweite getroffene Elch an, vom Bullen fast jeder, und der Bulle auch ungereizt; hier droht er vorher
    private static readonly TemperDef Moose = new(EntityKind.Deer, Breeds.Moose)
    {
        Grazer = true, Notice = 20, NoticeWithYoung = 20, Near = 8, ChargesAt = 5, ThreatSeconds = 2, StareSeconds = 4, YoungRange = 9, FightsForYoung = true, FleesWhenHit = 0.5, BreaksAt = 0.4,
    };

    // Wehren sie sich nach einem Treffer? So oft wie in Vintage Story: Keiler 90 %, Bache 60 %, Widder 95 %, Schaf 75 %, Bock 50 %, Ziege nie; Rinder vorläufig.
    // Schwein und Schaf traben dort ab 14 Blöcken davon, Ziegen rennen ab 12, der Nubische Steinbock ab 16
    private static readonly TemperDef Boar = new(EntityKind.Pig, Breeds.Boar)
    {
        Grazer = true, Notice = 16, AvoidsAt = 14, FleesAt = 6, FleesTo = 22, StareSeconds = 3, YoungRange = 7, FightsForYoung = true, AtBay = 4, ThreatSeconds = 1.5, FleesWhenHit = 0.4,
    };
    private static readonly TemperDef Mouflon = new(EntityKind.Sheep, Breeds.Mouflon)
    {
        Grazer = true, Notice = 20, AvoidsAt = 14, FleesAt = 9, FleesTo = 28, StareSeconds = 3, Uphill = true, FleesWhenHit = 0.25,
    };
    private static readonly TemperDef Bighorn = new(EntityKind.Sheep, Breeds.Bighorn)
    {
        Grazer = true, Notice = 22, AvoidsAt = 14, FleesAt = 7, FleesTo = 26, StareSeconds = 5, Uphill = true, Climbs = 2, FleesWhenHit = 0.25,
    };
    private static readonly TemperDef Goat = new(EntityKind.Goat, Breeds.PlainGoat) { Grazer = true, Notice = 18, FleesAt = 12, FleesTo = 28, StareSeconds = 4, FleesWhenHit = 1 };
    private static readonly TemperDef Ibex = Goat with { Breed = Breeds.AlpineIbex, Uphill = true, Climbs = 3 };
    private static readonly TemperDef SnowGoat = Ibex with { Breed = Breeds.SnowGoat, AvoidsAt = 12, FleesAt = 0, Near = 7, ChargesAt = 4, ThreatSeconds = 2, StareSeconds = 5 };

    // Moschusochse und Takin sind in Vintage Story Ziegen (goat-adult.json): Sie fliehen bei Annäherung (fleeentity, Moschusochse ab 16, sonst 12 Blöcke);
    // nach einem Treffer wehrt sich nur der Bock zur Hälfte (aggressiveondamage), und unter 40 % Leben flieht auch er
    private static readonly TemperDef Muskox = Goat with { Breed = Breeds.Muskox, FleesAt = 16, FleesTo = 32, BreaksAt = 0.4 };
    private static readonly TemperDef Takin = Goat with { Breed = Breeds.Takin, Uphill = true, BreaksAt = 0.4 };

    private static readonly TemperDef Aurochs = new(EntityKind.Cattle, Breeds.Aurochs)
    {
        Grazer = true, Notice = 18, AvoidsAt = 8, FleesAt = 3, FleesTo = 16, StareSeconds = 4, YoungRange = 5, FightsForYoung = true, AtBay = 4, ThreatSeconds = 1.5, Rings = true, FleesWhenHit = 0.6,
    };
    private static readonly TemperDef Wisent = new(EntityKind.Cattle, Breeds.Wisent)
    {
        Grazer = true, Notice = 20, AvoidsAt = 14, Near = 8, ChargesAt = 4, ThreatSeconds = 5, StareSeconds = 6, FleesWhenHit = 0.6,
    };
    private static readonly TemperDef Bison = new(EntityKind.Cattle, Breeds.Bison)
    {
        Grazer = true, Notice = 22, FleesAt = 9, FleesTo = 34, StareSeconds = 5, YoungRange = 6, FightsForYoung = true, AtBay = 5, ThreatSeconds = 1.5, Follows = true, Stampedes = true, FleesWhenHit = 0.6,
    };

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
        // Pandabär und Sonnenbär (bear-adult.json): suchen niemanden, weichen Menschen auf 5 Blöcke aus und schlagen nur zur Wehr zu
        new(EntityKind.Bear, Breeds.Panda)
        {
            Notice = 10, NoticeWithYoung = 12, Far = Act.Flee, Near = 5, ThreatSeconds = 2.5, Bluffs = 0.9, Shy = true, FleesWhenHit = 0.3, BreaksAt = 0.3,
        },
        new(EntityKind.Bear, Breeds.SunBear)
        {
            Notice = 12, NoticeWithYoung = 14, Far = Act.Flee, Near = 5, ThreatSeconds = 2, Bluffs = 0.6, Shy = true, FleesWhenHit = 0.05, BreaksAt = 0.3,
        },
        // Polarwolf: kennt kaum Menschen, kommt aus Neugier bis 8 Blöcke heran und geht wieder; nur hungrig greift er an, das Rudel mit ihm
        new(EntityKind.Wolf, Breeds.White)
        {
            Notice = 20, NoticeWithYoung = 20, Near = 5, ComesTo = 8, StareSeconds = 8, ThreatSeconds = 1.5, HungryRange = 12, HungryThreatSeconds = 1.5, YoungRange = 6, FightsForYoung = true,
            BreaksAt = 0.25,
        },
        // Steppenwolf: der scheueste, flieht schon von weitem und greift nie von sich aus an
        new(EntityKind.Wolf, Breeds.Steppe)
        {
            Notice = 22, NoticeWithYoung = 22, Far = Act.Flee, Near = 6, ThreatSeconds = 2.5, Bluffs = 0.9, YoungRange = 6, Shy = true, FleesWhenHit = 0.9, BreaksAt = 0.5,
        },
        // Reh: erstarrt erst, flieht spät und nicht weit; wer schleicht, kommt nah heran
        new(EntityKind.Deer, Breeds.Roe) { Grazer = true, Notice = 16, FleesAt = 9, FleesTo = 26, StareSeconds = 6, FleesWhenHit = 1, BreaksAt = 0.4, Bounds = true },
        // Rothirsch: In der Brunft hält der Hirsch stand
        RedDeer with
        {
            Bull = RedDeer with { FleesWhenHit = 0.5 },
            Rutting = RedDeer with { Near = 9, ChargesAt = 5, ThreatSeconds = 2, FleesWhenHit = 0.1 },
        },
        // Elch: flieht nicht, er droht und greift an; am gefährlichsten ist die Kuh mit Kalb
        Moose with { Bull = Moose with { FleesWhenHit = 0.05 } },
        // Rentier: flieht geschlossen hinter dem Leittier
        Reindeer with { Bull = Reindeer with { FleesWhenHit = 0.5 } },
        Flighty(Breeds.Whitetail, 18, 12, 30, 1, bounds: true),
        Flighty(Breeds.Brocket, 14, 8, 22, 1, bounds: true),
        Flighty(Breeds.Marsh, 20, 16, 30, 0.7),
        Flighty(Breeds.WaterDeer, 14, 9, 24, 1, bounds: true),
        Flighty(Breeds.Pudu, 10, 6, 14, 1, bounds: true),
        Flighty(Breeds.Taruca, 20, 14, 28, 0.9),
        Flighty(Breeds.Chital, 22, 16, 30, 1, follows: true),
        Flighty(Breeds.Guemal, 16, 10, 24, 0.9),
        Flighty(Breeds.Fallow, 20, 14, 28, 0.9, follows: true),
        // Wildschwein: trabt davon; die Bache lässt niemanden an die Frischlinge, der Keiler niemanden näher als 4 (dort 7)
        Boar with { Bull = Boar with { Near = 7, ChargesAt = 4, FleesAt = 0, FleesWhenHit = 0.1 } },
        // Warzenschwein: rennt früh und weit; nur wenn es nicht wegkommt, kämpft es, dann aber sofort
        new(EntityKind.Pig, Breeds.Warthog) { Grazer = true, Notice = 24, FleesAt = 16, FleesTo = 36, StareSeconds = 3, AtBay = 6, ThreatSeconds = 0.8, FleesWhenHit = 0.9 },
        // Pinselohrschwein: wie das Wildschwein
        Boar with { Breed = Breeds.RiverHog, Bull = Boar with { Breed = Breeds.RiverHog, Near = 7, ChargesAt = 4, FleesAt = 0, FleesWhenHit = 0.1 } },
        // Alter Keiler: weicht niemandem, droht kurz und stürmt; auch die alte Bache steht
        Boar with { Breed = Breeds.ElderBoar, FleesAt = 0, Near = 6, ChargesAt = 3.5, Bull = Boar with { Breed = Breeds.ElderBoar, Near = 8, ChargesAt = 5, FleesAt = 0, FleesWhenHit = 0.1 } },
        // Mufflon: flieht bergauf
        Mouflon with { Bull = Mouflon with { FleesWhenHit = 0.05 } },
        // Dickhornschaf: steht auf Felsbändern und lässt einen näher heran; im Herbst messen sich die Widder und dulden niemanden
        Bighorn with
        {
            Bull = Bighorn with { FleesWhenHit = 0.05 },
            Rutting = Bighorn with { AvoidsAt = 0, FleesAt = 0, Near = 8, ChargesAt = 5, ThreatSeconds = 2, Spars = true, FleesWhenHit = 0.05 },
        },
        // Ziegen: fliehen an steile Stellen, wo andere nicht hinkommen; die Schneeziege weicht dort nicht mehr
        Goat with { Bull = Goat with { FleesWhenHit = 0.5 } },
        Ibex with { Bull = Ibex with { FleesWhenHit = 0.5 } },
        Ibex with { Breed = Breeds.NubianIbex, Notice = 22, FleesAt = 16, FleesTo = 32, Bull = Ibex with { Breed = Breeds.NubianIbex, Notice = 22, FleesAt = 16, FleesTo = 32, FleesWhenHit = 0.5 } },
        Ibex with { Breed = Breeds.Markhor, Bull = Ibex with { Breed = Breeds.Markhor, FleesWhenHit = 0.5 } },
        SnowGoat with { Bull = SnowGoat with { FleesWhenHit = 0.5 } },
        Muskox with { Bull = Muskox with { FleesWhenHit = 0.5 } },
        Takin with { Bull = Takin with { FleesWhenHit = 0.5 } },
        // Die Hausziegen fliehen wie die gescheckte Ziege, der Tur klettert wie der Steinbock
        Goat with { Breed = Breeds.Angora, Bull = Goat with { Breed = Breeds.Angora, FleesWhenHit = 0.5 } },
        Goat with { Breed = Breeds.Sirohi, Bull = Goat with { Breed = Breeds.Sirohi, FleesWhenHit = 0.5 } },
        Goat with { Breed = Breeds.Valais, Bull = Goat with { Breed = Breeds.Valais, FleesWhenHit = 0.5 } },
        Goat with { Breed = Breeds.NubianGoat, Bull = Goat with { Breed = Breeds.NubianGoat, FleesWhenHit = 0.5 } },
        Ibex with { Breed = Breeds.DagestanTur, Bull = Ibex with { Breed = Breeds.DagestanTur, FleesWhenHit = 0.5 } },
        // Auerochse: Die Kühe gehen aus dem Weg und schließen sich um die Kälber, der Stier stellt sich
        Aurochs with { Bull = Aurochs with { AvoidsAt = 0, FleesAt = 0, Near = 9, ChargesAt = 5, ThreatSeconds = 2, FleesWhenHit = 0.1 } },
        // Wisent: ruhig, weicht aus und droht lange, bevor er stößt
        Wisent with { Bull = Wisent with { FleesWhenHit = 0.1 } },
        // Bison: Erschrickt eines, rennt die ganze Herde
        Bison with { Bull = Bison with { FleesAt = 0, Near = 9, ChargesAt = 5, ThreatSeconds = 2, FleesWhenHit = 0.1 } },
        // Hasen: Feld- und Schneehase drücken sich, bis man fast auf sie tritt; das Kaninchen flieht früh und nicht weit
        new(EntityKind.Hare, Breeds.FieldHare) { Grazer = true, Notice = 14, Hides = true, FleesAt = 3, FleesTo = 26, StareSeconds = 20, Zigzags = true, FleesWhenHit = 1 },
        new(EntityKind.Hare, Breeds.SnowHare) { Grazer = true, Notice = 14, Hides = true, FleesAt = 3.5, FleesTo = 24, StareSeconds = 20, Zigzags = true, FleesWhenHit = 1 },
        new(EntityKind.Hare, Breeds.Rabbit) { Grazer = true, Notice = 14, FleesAt = 9, FleesTo = 18, StareSeconds = 3, Zigzags = true, FleesWhenHit = 1 },
        // Kaphase: im offenen Buschland, drückt sich nicht, rennt früher und weiter als der Feldhase (vorläufig, Claude)
        new(EntityKind.Hare, Breeds.CapeHare) { Grazer = true, Notice = 16, FleesAt = 6, FleesTo = 30, StareSeconds = 10, Zigzags = true, FleesWhenHit = 1 },
        .. Content.NewAnimals.Tempers,
        .. Pets.Tempers,
        .. BreedTempers.All, // Hühner, Hausschafe und die Rassen von Waschbär, Hyäne, Gazelle und Wapiti
    ];

    private static readonly Dictionary<(EntityKind, byte), TemperDef> ByBreed = Defs.ToDictionary(d => (d.Kind, d.Breed));

    public static IReadOnlyList<TemperDef> All => Defs;

    public static TemperDef? Of(EntityKind kind, byte breed) => ByBreed.GetValueOrDefault((kind, breed));

    /// <summary>Wesen eines bestimmten ausgewachsenen Tiers; <paramref name="rut"/>: Es ist Brunftzeit.</summary>
    public static TemperDef? Of(EntityKind kind, byte breed, byte variant, bool rut) =>
        Of(kind, breed) is not { } t || variant != Livestock.Male ? Of(kind, breed) : rut && t.Rutting is { } r ? r : t.Bull ?? t;

    /// <summary>So weit bemerkt dieses Raubtier einen gehenden Menschen höchstens, also auch hungrig oder mit Jungen; <paramref name="air"/>: °C an der Stelle.</summary>
    public static double FarthestNotice(EntityKind kind, byte breed, double air)
    {
        double hunts = Hunger.PersonRange(kind, air);
        return Of(kind, breed) is { } t ? System.Math.Max(hunts, System.Math.Max(t.Notice, System.Math.Max(t.NoticeWithYoung, t.HungryRange))) : hunts;
    }

    /// <summary>Schleichen halbiert die Weite, auf die ein Tier einen Menschen bemerkt, Rennen macht sie anderthalbmal so groß.</summary>
    public const double Loudest = 1.5;
    public static double Loudness(Pace pace) => pace switch { Pace.Sneak => 0.5, Pace.Run => Loudest, _ => 1 };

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
    /// Pflanzenfresser: So lange rennen sie höchstens hinter jemandem her, so lange sehen sie nach der Flucht zurück, und so lange grast der Elch, bevor er
    /// wieder hersieht (Sekunden).
    /// </summary>
    public const double ChargeSeconds = 6, LooksBack = 3, CalmSeconds = 15;

    /// <summary>
    /// Im Pferch lassen wilde Tiere Menschen doppelt so nah heran, ruhend bemerken sie sie erst später, und kommt eines nicht weg, bleibt es stehen, solange
    /// niemand auf diesen Anteil der Fluchtweite heran ist.
    /// </summary>
    private const double InPen = 0.5, Dozing = 0.7, NoWayOut = 0.4;

    /// <summary>Ab hier schließt sich der Ring um die Kälber (Blöcke), und so lange bleibt er nach dem Schreck (Sekunden).</summary>
    public const double RingAt = 12, RingSeconds = 6;

    /// <summary>So schnell trabt ein Tier davon, das nur ausweicht (Anteil am Rennen, in Vintage Story bei Schwein und Schaf 0,42).</summary>
    public const double Trot = 0.42;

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

        // Polarwölfe jagen zusammen: Rennt einer los, machen die anderen mit
        if (s.Pack && s.Fed < Hunger.Full) hungry = true;

        if (s.Hit) return s.Health < t.BreaksAt || !attacks ? Act.Flee : s.Distance > Pursue ? Act.Ignore : t.Hunter && now != Act.Attack ? Warns(t, s, now) : Act.Attack;

        if (t.Grazer) return Grazes(t, s, now, attacks, threatens);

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

        if (t.ComesTo > 0 && !s.Cornered) return Nosy(t, s, now);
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

    /// <summary>Neugierig: herschauen, näher kommen, zusehen, gehen. Wer auf es zugeht oder rennt, vertreibt es.</summary>
    private static Act Nosy(TemperDef t, in Situation s, Act now)
    {
        if (now == Act.Flee || now == Act.Avoid && s.Since < LeaveSeconds || s.Distance <= t.Near || s.Closing > RunsAway) return Act.Avoid;
        if (s.Left) return Act.Ignore;
        if (s.Distance <= t.ComesTo + (now == Act.Watch ? StillNear : 0)) return now == Act.Watch && s.Since >= t.StareSeconds ? Act.Avoid : Act.Watch;
        return now == Act.Approach || now == Act.Watch && s.Since >= WatchSeconds ? Act.Approach : Act.Watch;
    }

    /// <summary>
    /// Pflanzenfresser. Die meisten sehen her, laufen davon, sobald jemand zu nahe kommt, und sehen aus der Ferne zurück; steht man nur da, gehen sie nach einer
    /// Weile. Schwein, Schaf und Rind traben erst nur aus dem Weg. Elch, Stier und Hirsch in der Brunft bleiben, drohen und stoßen den, der trotzdem kommt;
    /// Mütter tun das für ihre Jungen und manche in der Enge.
    /// </summary>
    private static Act Grazes(TemperDef t, in Situation s, Act now, bool attacks, bool threatens)
    {
        if (now == Act.Attack) return attacks && s.Distance <= DriveOff && s.Since < ChargeSeconds ? Act.Attack : Act.Avoid;

        double nerve = s.Penned ? InPen : 1, flees = t.FleesAt * nerve;
        bool still = now == Act.Threaten, stuck = s.Cornered && s.Distance > flees * NoWayOut;
        bool atBay = s.Cornered && s.Distance <= t.AtBay + (still && t.AtBay > 0 ? StillNear : 0);
        if (now == Act.Flee && !(atBay && threatens)) return s.Distance < t.FleesTo * nerve && !stuck ? Act.Flee : Act.Watch;

        double senses = Loudness(s.Pace) * (s.Seen ? 1 : Hidden);
        if (s.Distance > t.Notice * (s.Dozes ? Dozing : 1) * (now == Act.Ignore ? senses : System.Math.Max(Memory, senses))) return now == Act.Watch && s.Since < LooksBack ? Act.Watch : Act.Ignore;

        bool atYoung = t.FightsForYoung && s.YoungDistance <= t.YoungRange * (still ? StillAtYoung : 1), holds = t.ChargesAt > 0 && s.Distance <= t.Near + (still ? StillNear : 0);
        // Hingelegtes Futter ist ihm wichtiger als ein Mensch, der ruhig bleibt
        if (s.Tempted && s.Pace != Pace.Run && !atYoung && !(t.ChargesAt > 0 && s.Distance <= t.ChargesAt)) return Act.Ignore;
        if (threatens && s.Seen && (atYoung || holds || atBay))
        {
            if (now == Act.Avoid && s.Since < LeaveSeconds && s.Closing <= ComesCloser) return Act.Avoid;
            if (!still) return Act.Threaten;
            bool tooNear = atYoung || atBay || s.Distance <= t.ChargesAt;
            if (attacks && tooNear && s.Closing > -BacksOff && s.Since >= (atYoung ? MotherWarns : t.ThreatSeconds)) return Act.Attack;
            return s.Since < t.ThreatSeconds + StandOff ? Act.Threaten : Act.Avoid;
        }
        if (t.Rings && s.HasYoung && s.Distance <= (RingAt + (now == Act.Guard ? StillNear : 0)) * nerve) return Act.Guard;
        if (t.ChargesAt > 0 && t.AvoidsAt <= 0 && threatens)
        {
            // Wer Abstand hält, den lässt es links liegen
            if (now == Act.Ignore && s.Since < CalmSeconds) return Act.Ignore;
            if (now == Act.Avoid) return s.Since < LeaveSeconds ? Act.Avoid : Act.Watch;
            return now == Act.Watch && s.Since >= t.StareSeconds ? Act.Ignore : Act.Watch;
        }
        if (s.Distance <= flees * senses && !stuck) return Act.Flee;
        if (t.AvoidsAt > 0 || t.Hides)
        {
            if (!s.Cornered && s.Distance <= t.AvoidsAt * nerve * (now == Act.Avoid ? Memory : senses)) return now is Act.Avoid or Act.Threaten || now == Act.Watch && s.Since >= WatchSeconds ? Act.Avoid : Act.Watch;
            if (now == Act.Ignore && s.Since < CalmSeconds) return Act.Ignore;
            return now == Act.Watch && s.Since >= t.StareSeconds ? Act.Ignore : Act.Watch;
        }
        if (now == Act.Avoid) return s.Since < LeaveSeconds ? Act.Avoid : Act.Watch;
        return now == Act.Watch && s.Since >= t.StareSeconds ? Act.Avoid : Act.Watch;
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
        Act.Watch or Act.Approach or Act.Guard => Mood.Alert,
        Act.Threaten or Act.Bluff => Mood.Threat,
        Act.Stalk => Mood.Stalk,
        _ => Mood.Calm,
    };
}
