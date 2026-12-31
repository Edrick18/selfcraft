namespace Selfcraft.Core.Entities;

/// <summary>
/// Das Wesen der Hühner, der Hausschafe und der Rassen von Waschbär, Hyäne, Gazelle und Wapiti, für <see cref="Temper"/>. Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
internal static class BreedTempers
{
    private static readonly TemperDef Ewe = new(EntityKind.Sheep, Breeds.Merino) { Grazer = true, Notice = 12, AvoidsAt = 6, FleesAt = 3, FleesTo = 14, StareSeconds = 6, Follows = true, FleesWhenHit = 0.25 };
    private static readonly TemperDef Heath = new(EntityKind.Sheep, Breeds.HeathSheep) { Grazer = true, Notice = 18, AvoidsAt = 10, FleesAt = 6, FleesTo = 22, StareSeconds = 4, FleesWhenHit = 0.25 };
    private static readonly TemperDef Karakul = new(EntityKind.Sheep, Breeds.Karakul) { Grazer = true, Notice = 14, AvoidsAt = 8, FleesAt = 4, FleesTo = 18, StareSeconds = 8, FleesWhenHit = 0.25 };
    private static readonly TemperDef FoxSheep = new(EntityKind.Sheep, Breeds.FoxSheep) { Grazer = true, Notice = 14, AvoidsAt = 7, FleesAt = 4, FleesTo = 20, StareSeconds = 5, Uphill = true, FleesWhenHit = 0.25 };

    private static readonly TemperDef Roosevelt = new(EntityKind.Wapiti, Breeds.Roosevelt) { Grazer = true, Notice = 20, FleesAt = 13, FleesTo = 24, StareSeconds = 7, FleesWhenHit = 0.8, BreaksAt = 0.3 };
    private static readonly TemperDef Tule = new(EntityKind.Wapiti, Breeds.Tule) { Grazer = true, Notice = 30, FleesAt = 25, FleesTo = 42, StareSeconds = 3, FleesWhenHit = 1, BreaksAt = 0.4, Follows = true };

    public static readonly TemperDef[] All =
    [
        // Landhuhn: lässt einen herankommen und rennt erst vor den Füßen davon
        new(EntityKind.Chicken, Breeds.Fowl) { Grazer = true, Notice = 8, FleesAt = 2.2, FleesTo = 8, StareSeconds = 4, FleesWhenHit = 1 },
        // Leghorn: nervös, flieht früh und schlägt Haken
        new(EntityKind.Chicken, Breeds.Leghorn) { Grazer = true, Notice = 14, FleesAt = 6, FleesTo = 18, StareSeconds = 2, FleesWhenHit = 1, Zigzags = true },
        // Brahma: gelassen, geht nur aus dem Weg
        new(EntityKind.Chicken, Breeds.Brahma) { Grazer = true, Notice = 8, AvoidsAt = 2.5, FleesAt = 1, FleesTo = 5, StareSeconds = 8, FleesWhenHit = 1 },
        // Seidenhuhn: zutraulich, man kann es fast aufheben
        new(EntityKind.Chicken, Breeds.Silkie) { Grazer = true, Notice = 6, FleesAt = 0.9, FleesTo = 4, StareSeconds = 12, FleesWhenHit = 1 },
        // Araucana: wachsam, flattert in Sprüngen davon, am liebsten bergauf
        new(EntityKind.Chicken, Breeds.Araucana) { Grazer = true, Notice = 12, FleesAt = 4, FleesTo = 15, StareSeconds = 4, FleesWhenHit = 1, Bounds = true, Uphill = true },

        // Merinoschaf: ruhig, die Herde läuft hinter einem Leittier her
        Ewe with { Bull = Ewe with { FleesWhenHit = 0.05 } },
        // Heidschnucke: flink und wachsam
        Heath with { Bull = Heath with { FleesWhenHit = 0.05 } },
        // Karakulschaf: Der Widder weicht nicht
        Karakul with { Bull = Karakul with { AvoidsAt = 0, FleesAt = 0, Near = 5, ChargesAt = 3, ThreatSeconds = 2, FleesWhenHit = 0.05 } },
        // Fuchsschaf: flieht bergauf wie das Wildschaf, aber später
        FoxSheep with { Bull = FoxSheep with { FleesWhenHit = 0.05 } },

        // Krabbenwaschbär: geht aus dem Weg und droht dem, der ihm folgt
        new(EntityKind.Raccoon, Breeds.CrabEater) { Notice = 14, NoticeWithYoung = 16, Far = Act.Avoid, Near = 4, ThreatSeconds = 1.5, Bluffs = 0.4, YoungRange = 5, FightsForYoung = true, FleesWhenHit = 0.2, BreaksAt = 0.3 },
        // Cozumel-Waschbär: neugierig, kommt nah heran und sieht zu; wehrlos
        new(EntityKind.Raccoon, Breeds.Cozumel) { Notice = 16, NoticeWithYoung = 16, Far = Act.Avoid, Near = 1.8, ComesTo = 4, ThreatSeconds = 1, Bluffs = 0.95, YoungRange = 2, Shy = true, StareSeconds = 7, FleesWhenHit = 1, BreaksAt = 0.8 },

        // Streifenhyäne: scheu, droht mit gesträubter Mähne und rennt fast immer nur zum Schein; auch hungrig greift sie niemanden an
        new(EntityKind.Hyena, Breeds.Striped) { Notice = 20, NoticeWithYoung = 20, Far = Act.Flee, Near = 5, ThreatSeconds = 3, Bluffs = 0.85, YoungRange = 5, Shy = true, FleesWhenHit = 0.85, BreaksAt = 0.5 },
        // Schabrackenhyäne: allein unterwegs, geht aus dem Weg; hungrig droht sie lange, bevor sie zubeißt
        new(EntityKind.Hyena, Breeds.BrownHyena)
        {
            Notice = 18, NoticeWithYoung = 20, Far = Act.Avoid, Near = 6, ThreatSeconds = 2.5, Bluffs = 0.7, HungryRange = 8, HungryThreatSeconds = 2, YoungRange = 6, FightsForYoung = true, FleesWhenHit = 0.7, BreaksAt = 0.45,
        },

        // Dorkasgazelle: flieht als Erste und am weitesten, jede für sich
        new(EntityKind.Gazelle, Breeds.Dorcas) { Grazer = true, Notice = 34, FleesAt = 28, FleesTo = 48, StareSeconds = 1.5, FleesWhenHit = 1, BreaksAt = 0.4, Zigzags = true, Bounds = true },
        // Damagazelle: sieht lange her und flieht später, die Herde hinter dem Leittier
        new(EntityKind.Gazelle, Breeds.Dama) { Grazer = true, Notice = 28, FleesAt = 17, FleesTo = 36, StareSeconds = 6, FleesWhenHit = 1, BreaksAt = 0.4, Bounds = true, Follows = true },

        // Roosevelt-Wapiti: flieht spät; der Bulle stellt sich oft, in der Brunft fast immer
        Roosevelt with
        {
            Bull = Roosevelt with { FleesWhenHit = 0.25 },
            Rutting = Roosevelt with { Near = 11, ChargesAt = 6, ThreatSeconds = 2.5, FleesWhenHit = 0.05 },
        },
        // Tule-Wapiti: flieht früh und weit, die ganze Herde
        Tule with
        {
            Bull = Tule with { FleesWhenHit = 0.7 },
            Rutting = Tule with { Near = 8, ChargesAt = 4, ThreatSeconds = 1.5, FleesWhenHit = 0.2 },
        },
    ];
}
