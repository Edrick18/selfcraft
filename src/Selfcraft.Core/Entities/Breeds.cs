using System.Collections.Concurrent;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Eine Stelle, an der ein Tier erscheinen will. <paramref name="Mean"/>: Jahresmittel in °C auf Meereshöhe, <paramref name="Rain"/>: Regen 0–1,
/// <paramref name="Y"/>: Höhe, <paramref name="Coast"/>: Meer in der Nähe, <paramref name="Forest"/>: Walddichte 0–1; null, wenn sie niemand kennt
/// (dann zählt sie nicht).
/// </summary>
public readonly record struct Place(double Mean, double Rain, int Y, ClimateZone Zone, bool Coast = false, double? Forest = null)
{
    /// <summary>Jahresmittel dort oben: Im Gebirge ist es kälter.</summary>
    public double Temperature => Mean - Climate.HeightCooling(Y);

    public int AboveSea => Y - WorldConstants.SeaLevel;

    /// <summary>Mindestens so viel Wald (oder unbekannt).</summary>
    public bool Wooded(double atLeast) => Forest is not { } f || f >= atLeast;

    /// <summary>Höchstens so viel Wald (oder unbekannt).</summary>
    public bool Open(double atMost) => Forest is not { } f || f <= atMost;
}

/// <summary>
/// Eine Rasse innerhalb einer Tierart. Faktoren gelten gegen die Werte der Art (<see cref="Creatures"/>); alle Zahlen sind vorläufig, von Claude
/// gesetzt. Rasse 0 ist überall die Form, die es schon immer gab. Wie sie sich benimmt, steht in <see cref="Temper"/>.
/// </summary>
public sealed record BreedDef(EntityKind Kind, byte Id, string Female, string Male, string Young)
{
    public double Size { get; init; } = 1;
    public double Health { get; init; } = 1;
    public double Damage { get; init; } = 1;
    public double Speed { get; init; } = 1;

    /// <summary>So schnell stößt ein Treffer es zurück; null: wie die Art.</summary>
    public double? Knock { get; init; }

    /// <summary>So schnell ist es hinter Menschen her, und so weit reicht sein Stoß oder Biss (Blöcke); null: wie die Art, die Reichweite nach der Größe.</summary>
    public double? ChaseSpeed { get; init; }
    public double? Reach { get; init; }

    /// <summary>Trägt auch das Weibchen ein Geweih?</summary>
    public bool FemaleAntlers { get; init; }

    /// <summary>Trägt keines von beiden eins (Wasserreh)?</summary>
    public bool Antlerless { get; init; }

    /// <summary>Ist es nachts unterwegs und ruht am Tag?</summary>
    public bool Nocturnal { get; init; }

    /// <summary>Eigene Ausbeute; null: die der Art.</summary>
    public CreatureDrop[]? Drops { get; init; }

    /// <summary>Hält Winterruhe: Im tiefen Winter erscheint es nicht.</summary>
    public bool Hibernates { get; init; }

    /// <summary>Wie gern es an einer Stelle lebt; 0: dort nie.</summary>
    public Func<Place, double> Lives { get; init; } = _ => 1;

    /// <summary>Junghenne und Junghahn, nur bei Hühnern; null: wie die Art.</summary>
    public string? Pullet { get; init; }
    public string? Cockerel { get; init; }

    /// <summary>Name der Rasse, wie im Lexikon und am Kadaver.</summary>
    public string Name { get => field ?? Male; init; }
}

/// <summary>
/// Rassen der Tierarten: Name, Lebensraum, Größe, Kraft und Beute. Eine Art ohne Eintrag hat nur ihre bisherige Form. Reine Daten und Funktionen
/// ohne Server; die Nummer der Rasse steht am Tier, geht mit übers Netz und in den Spielstand (fehlt sie dort: 0).
/// </summary>
public static class Breeds
{
    /// <summary>Bären.</summary>
    public const byte Brown = 0, Black = 1, Polar = 2, Panda = 3, SunBear = 4;

    /// <summary>Füchse.</summary>
    public const byte RedFox = 0, ArcticFox = 1;

    /// <summary>Wölfe.</summary>
    public const byte Grey = 0, White = 1, Steppe = 2;

    /// <summary>Hirsche (Art „Reh“).</summary>
    public const byte Roe = 0, RedDeer = 1, Moose = 2, Reindeer = 3, Whitetail = 4, Brocket = 5, Marsh = 6, WaterDeer = 7, Pudu = 8, Taruca = 9, Chital = 10, Guemal = 11, Fallow = 12;

    /// <summary>Wildschweine und Wildschafe.</summary>
    public const byte Boar = 0, Warthog = 1, RiverHog = 2, ElderBoar = 3, Mouflon = 0, Bighorn = 1;

    /// <summary>Hausschafe: Sie tragen immer Wolle (<see cref="Content.Wool.Fleece"/>).</summary>
    public const byte Merino = 2, HeathSheep = 3, Karakul = 4, FoxSheep = 5;

    /// <summary>Ziegen: 0 ist die gescheckte Hausziege, die es nur noch über den Befehl /tier gibt; jede Zeile aus <see cref="Livestock.GoatClimates"/> hat ihre eigene Rasse.</summary>
    public const byte PlainGoat = 0, AlpineIbex = 1, NubianIbex = 2, Markhor = 3, SnowGoat = 4, Muskox = 5, Takin = 6, Angora = 7, Sirohi = 8, Valais = 9, NubianGoat = 10, DagestanTur = 11;

    /// <summary>Rinder.</summary>
    public const byte Aurochs = 0, Wisent = 1, Bison = 2;

    /// <summary>Hasen. Der Schneehase trägt im Winter das Kennzeichen <see cref="WinterCoat"/>.</summary>
    public const byte FieldHare = 0, SnowHare = 1, Rabbit = 2, CapeHare = 3;

    /// <summary>Hühner. Wie viel sie legen, ob sie brüten und was sie frieren lässt, steht in <see cref="HenHabits"/>.</summary>
    public const byte Fowl = 0, Leghorn = 1, Brahma = 2, Silkie = 3, Araucana = 4;

    /// <summary>Waschbären, Hyänen, Gazellen und Wapitis.</summary>
    public const byte Raccoon = 0, CrabEater = 1, Cozumel = 2, Spotted = 0, Striped = 1, BrownHyena = 2, Thomson = 0, Dorcas = 1, Dama = 2, Elk = 0, Roosevelt = 1, Tule = 2;

    /// <summary>Hunde und Katzen (Content/Animals/Pets).</summary>
    public const byte HerdDog = 0, HuntDog = 1, GuardDog = 2, SledDog = 3, Mongrel = 4, TabbyCat = 0, BlackCat = 1, RedCat = 2, CalicoCat = 3, ForestCat = 4;

    private static readonly BreedDef[] Defs =
    [
        // Braunbär: kühler Wald, Taiga, Tundra und Gebirge
        new(EntityKind.Bear, Brown, "Braunbärin", "Braunbär", "Junger Braunbär")
        {
            Hibernates = true,
            Lives = p => p.Zone == ClimateZone.Tundra ? 1
                : p.Zone != ClimateZone.Temperate ? 0
                : p.Temperature <= 6 || p.AboveSea >= 45 ? 1
                : p.Temperature <= 10 ? 0.4 : 0,
        },
        // Schwarzbär: gemäßigter, feuchter Wald, nicht hoch hinauf
        new(EntityKind.Bear, Black, "Schwarzbärin", "Schwarzbär", "Junger Schwarzbär")
        {
            Size = 0.84, Health = 0.69, Damage = 0.83, Knock = 3, Hibernates = true, // Vintage Story: Leben 44 gegen 64, Schaden 10 gegen 12
            Drops = [new(ItemIds.RawBushmeat, 12, 2), new(ItemIds.Hide, 4), new(ItemIds.Tallow, 2, 1), new(ItemIds.BlackBearPelt, 1)],
            Lives = p => p.Zone == ClimateZone.Temperate && p.Temperature is >= 4 and <= 19 && p.Rain >= 0.4 && p.AboveSea < 60 ? 1 : 0,
        },
        // Eisbär: Firn und Küste der Tundra, beides nur im kalten Norden, nicht auf verschneiten Gipfeln im gemäßigten Land; er hält keine Winterruhe
        new(EntityKind.Bear, Polar, "Eisbärin", "Eisbär", "Junger Eisbär")
        {
            Size = 1.14, Health = 1.03, Damage = 1.33, Knock = 0, Speed = 1.08, // Vintage Story: Leben 66 gegen 64, Schaden 16 gegen 12
            Drops = [new(ItemIds.RawBushmeat, 22, 2), new(ItemIds.Hide, 6), new(ItemIds.Tallow, 4, 1), new(ItemIds.PolarBearPelt, 1)],
            Lives = p => p.Mean <= -5 && (p.Zone == ClimateZone.Firn || p.Zone == ClimateZone.Tundra && p.Coast) ? 1 : 0,
        },
        // Pandabär (bear-adult.json, panda: Leben 38 gegen 64, Schaden 8 gegen 12, Fleisch 10 ± 2, Fett 2 ± 1, großes Fell): warmer, feuchter Wald,
        // 25 bis 33 °C; frisst Gemüse und Bambus, sucht keine Beute und wehrt sich nur. Dort ohne Junge
        new(EntityKind.Bear, Panda, "Pandabärin", "Pandabär", "Junger Pandabär")
        {
            Size = 0.82, Health = 0.59, Damage = 0.67, Speed = 0.8, Knock = 2,
            Drops = [new(ItemIds.RawBushmeat, 10, 2), new(ItemIds.Hide, 3), new(ItemIds.Tallow, 2, 1), new(ItemIds.PandaPelt, 1)],
            Lives = p => IsHotWood(p, 25, 33, 0.5, 0.5) ? 0.4 : 0,
        },
        // Sonnenbär (bear-adult.json, sun: Leben 34, Schaden 4, Fleisch 9 ± 2, Fett 1 ± 1, mittleres Fell): der heiße, nasse Wald, 24 bis 40 °C
        new(EntityKind.Bear, SunBear, "Sonnenbärin", "Sonnenbär", "Junger Sonnenbär")
        {
            Size = 0.66, Health = 0.53, Damage = 0.33, Speed = 0.8, Knock = 4,
            Drops = [new(ItemIds.RawBushmeat, 9, 2), new(ItemIds.Hide, 2), new(ItemIds.Tallow, 1, 1), new(ItemIds.SunBearPelt, 1)],
            Lives = p => IsHotWood(p, 24, 40, 0.6, 0.4) ? 1 : 0,
        },
        // Rotfuchs: gemäßigtes und kühles Land
        new(EntityKind.Fox, RedFox, "Füchsin", "Fuchs", "Fuchswelpe") { Name = "Fuchs", Lives = p => p.Temperature > ArcticBelow ? 1 : 0 },
        // Polarfuchs (fox-adult.json, arctic: gleiche Werte wie der Rotfuchs): kalter Wald, −70 bis −10 °C an Ort und Stelle; bei uns auch die Tundra, denn in solcher Kälte steht fast nirgends Wald
        new(EntityKind.Fox, ArcticFox, "Polarfüchsin", "Polarfuchs", "Polarfuchswelpe") { Name = "Polarfuchs", Lives = p => p.Temperature <= ArcticBelow && p.Rain >= 0.25 && (p.Zone == ClimateZone.Tundra || p.Wooded(0.5)) ? 1 : 0 },
        // Grauwolf: überall, wo keiner der beiden anderen lebt
        new(EntityKind.Wolf, Grey, "Grauwölfin", "Grauwolf", "Grauwolfwelpe") { Lives = p => p.Zone is ClimateZone.Heath or ClimateZone.Savanna || IsArctic(p) ? 0 : 1 },
        // Polarwolf: Firn und Tundra im kalten Norden
        new(EntityKind.Wolf, White, "Polarwölfin", "Polarwolf", "Polarwolfwelpe") { Lives = p => IsArctic(p) ? 1 : 0 },
        // Steppenwolf: klein, im trockenen offenen Land
        new(EntityKind.Wolf, Steppe, "Steppenwölfin", "Steppenwolf", "Steppenwolfwelpe")
        {
            Size = 0.86, Health = 0.8, Damage = 0.75, Knock = 6, Nocturnal = true,
            Drops = [new(ItemIds.RawBushmeat, 5, 1), new(ItemIds.Hide, 2), new(ItemIds.Tallow, 1)],
            Lives = p => p.Zone is ClimateZone.Heath or ClimateZone.Savanna ? 1 : 0,
        },
        // Reh: Waldrand und Wiese, auch im Trockenen; nicht in der Kälte und nicht oben im Gebirge
        new(EntityKind.Deer, Roe, "Reh", "Rehbock", "Kitz") { Name = "Reh", Lives = p => p.Zone is ClimateZone.Tundra or ClimateZone.Firn || p.Temperature < 3 ? 0 : p.AboveSea >= 60 ? 0.3 : 1 },
        // Rothirsch (dort Wapiti: Leben 30, Schaden 12 und 9): kühler und gemäßigter Wald und Gebirge
        new(EntityKind.Deer, RedDeer, "Hirschkuh", "Rothirsch", "Hirschkalb")
        {
            Size = 1.51, Health = 2.85, Damage = 3, Speed = 1.1, ChaseSpeed = 6.2, Reach = 1.7, Knock = 2.5,
            Drops = [new(ItemIds.RawMeat, 20, 5), new(ItemIds.Hide, 6, 1.5)],
            Lives = p => p.Zone != ClimateZone.Temperate || p.Temperature is < -4 or > 15 || p.Rain < 0.3 ? 0 : p.Temperature < 3 || p.AboveSea >= 45 ? 1 : 0.7,
        },
        // Elch (dort Leben 21, Schaden 12 und 9): Taiga und nasse Tundra; schwer und nicht schnell
        new(EntityKind.Deer, Moose, "Elchkuh", "Elch", "Elchkalb")
        {
            Size = 2.01, Health = 2, Damage = 3, Speed = 0.83, ChaseSpeed = 4.5, Reach = 2.1, Knock = 0.6,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 5), new(ItemIds.Tallow, 2, 0.3)],
            Lives = p => p.Rain < 0.35 || p.AboveSea >= 60 ? 0 : p.Zone == ClimateZone.Temperate && p.Temperature <= 5 ? 1 : p.Zone == ClimateZone.Tundra && p.Rain >= 0.45 ? 0.3 : 0,
        },
        // Rentier (dort Karibu: Leben 21, Schaden 10): Tundra, im kalten Wald seltener, in kalter Heide allein
        new(EntityKind.Deer, Reindeer, "Rentierkuh", "Rentierbulle", "Rentierkalb")
        {
            Name = "Rentier", Size = 1.29, Health = 2, Damage = 2.5, Speed = 1.1, ChaseSpeed = 6.2, Reach = 1.5, Knock = 3, FemaleAntlers = true,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 6, 1)],
            Lives = p => p.Zone is ClimateZone.Tundra or ClimateZone.Firn ? 1 : p.Zone is ClimateZone.Temperate or ClimateZone.Heath && p.Temperature < 3 ? 0.4 : 0,
        },
        // Die weiteren Hirsche nach deer-adult.json: Klima (Temperatur, Regen 0–1, Wald 0–1, Höhe: 1 = Meeresspiegel) und Beute von dort, Leben und
        // Schaden im Verhältnis zum Reh. Ihr Gewicht ist klein, damit das Reh häufig bleibt (vorläufig, Claude)
        new(EntityKind.Deer, Whitetail, "Weißwedelhirschkuh", "Weißwedelhirsch", "Weißwedelkitz")
        {
            Size = 1.3, Health = 2.1, Damage = 2, ChaseSpeed = 6.2, Reach = 1.5, Knock = 2.5,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 5.1), new(ItemIds.Tallow, 2, 0.3)],
            Lives = p => DeerHome(p, -5, 15, 0.25, 1, 0.25, 0.75, 0.9, 1.4) ? 0.4 : 0,
        },
        new(EntityKind.Deer, Brocket, "Spießhirschkuh", "Roter Spießhirsch", "Spießhirschkitz")
        {
            Name = "Roter Spießhirsch", Size = 0.85, Damage = 1.5,
            Drops = [new(ItemIds.RawMeat, 5, 2), new(ItemIds.Hide, 3.4, 1)],
            Lives = p => DeerHome(p, 20, 40, 0.5, 1, 0.6, 1, 0.9, 1.4) ? 0.6 : 0,
        },
        new(EntityKind.Deer, Marsh, "Sumpfhirschkuh", "Sumpfhirsch", "Sumpfhirschkalb")
        {
            Size = 1.45, Health = 2.1, Damage = 1.75, ChaseSpeed = 6, Reach = 1.6, Knock = 1.5,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 5.1), new(ItemIds.Tallow, 2, 0.3)],
            Lives = p => DeerHome(p, 11, 25, 0.35, 1, 0.3, 0.9, 0.9, 1.3) ? 0.4 : 0,
        },
        new(EntityKind.Deer, WaterDeer, "Wasserrehgeiß", "Wasserrehbock", "Wasserrehkitz")
        {
            Name = "Wasserreh", Size = 0.78, Health = 1.1, Damage = 1.5, Antlerless = true,
            Drops = [new(ItemIds.RawMeat, 5, 2), new(ItemIds.Hide, 2.6, 1)],
            Lives = p => DeerHome(p, 5, 18, 0.65, 1, 0, 0.4, 0.9, 1.1) ? 0.6 : 0,
        },
        new(EntityKind.Deer, Pudu, "Pudugeiß", "Pudubock", "Pudukitz")
        {
            Name = "Pudu", Size = 0.6, Health = 0.6, Damage = 0.25, Speed = 0.85,
            Drops = [new(ItemIds.RawMeat, 1), new(ItemIds.Hide, 1)],
            Lives = p => DeerHome(p, 0, 8, 0.5, 0.8, 0.5, 1, 0.9, 1.2) ? 0.6 : 0,
        },
        new(EntityKind.Deer, Taruca, "Tarukakuh", "Tarukahirsch", "Tarukakitz")
        {
            Name = "Taruka", Size = 1.1, Health = 2.1, Damage = 1.5,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 2.6, 1), new(ItemIds.Tallow, 1.8, 0.3)],
            Lives = p => DeerHome(p, 12, 24, 0.1, 0.6, 0, 0.5, 1.2, 1.6) ? 0.4 : 0,
        },
        new(EntityKind.Deer, Chital, "Axishirschkuh", "Axishirsch", "Axishirschkalb")
        {
            Size = 1.2, Health = 2.1, Damage = 2,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 6), new(ItemIds.Tallow, 1.8, 0.3)],
            Lives = p => DeerHome(p, 16, 28, 0.2, 0.9, 0, 0.8, 0.9, 1.2) ? 0.4 : 0,
        },
        new(EntityKind.Deer, Guemal, "Südandenhirschkuh", "Südandenhirsch", "Südandenkalb")
        {
            Size = 1.12, Health = 2.1, Damage = 1.5,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 2.6, 1), new(ItemIds.Tallow, 1.8, 0.3)],
            Lives = p => DeerHome(p, -5, 8, 0.1, 0.6, 0, 0.5, 1.2, 1.6) ? 0.4 : 0,
        },
        new(EntityKind.Deer, Fallow, "Damtier", "Damhirsch", "Damkalb")
        {
            Size = 1.18, Health = 2.1, Damage = 2,
            Drops = [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 6), new(ItemIds.Tallow, 1.8, 0.3)],
            Lives = p => DeerHome(p, -5, 15, 0.4, 1, 0.4, 1, 0.9, 1.2) ? 0.4 : 0,
        },
        // Wildschwein: überall, wo es nicht heiß ist
        new(EntityKind.Pig, Boar, "Bache", "Keiler", "Frischling") { Name = "Wildschwein", Nocturnal = true, Lives = p => p.Mean <= 20 ? 1 : 0 },
        // Warzenschwein (dort gleiche Werte wie das Wildschwein): heiße Steppe
        new(EntityKind.Pig, Warthog, "Warzenbache", "Warzenkeiler", "Junges Warzenschwein") { Name = "Warzenschwein", Speed = 1.1, Lives = p => p.Zone == ClimateZone.Savanna && p.Mean >= 18 ? 1 : 0 },
        // Pinselohrschwein (pig-adult.json, redriver: gleiche Werte): heißer, nasser Wald und Busch, ab 20 °C
        new(EntityKind.Pig, RiverHog, "Pinselohrbache", "Pinselohrkeiler", "Pinselohrfrischling")
        {
            Name = "Pinselohrschwein", Nocturnal = true,
            Lives = p => p.Zone == ClimateZone.Temperate && HotWetWood(p.Mean, p.Rain, p.Y) && p.Wooded(0.5) ? 1 : 0,
        },
        // Alter Keiler (pig-adult.json, eurasian-elder: Leben 45 gegen 15, Schaden 10 und 8 gegen 5 und 4, Fleisch 18 ± 4, ein großes Fell, Fett 4, größerer Körper):
        // ein seltener Einzelgänger, dort ein Zehntel so häufig wie der Keiler
        new(EntityKind.Pig, ElderBoar, "Alte Bache", "Alter Keiler", "Kräftiger Frischling")
        {
            Name = "Alter Keiler", Size = 1.24, Health = 3, Damage = 2, Knock = 1.5, Nocturnal = true,
            Drops = [new(ItemIds.RawMeat, 18, 4), new(ItemIds.Hide, 4), new(ItemIds.Tallow, 4)],
            Lives = p => p.Mean <= 20 ? 0.1 : 0,
        },
        // Mufflon: Hügel und Bergwald; oben im kahlen Gebirge und in der Kälte steht das Dickhornschaf
        new(EntityKind.Sheep, Mouflon, "Mutterschaf", "Widder", "Lamm") { Name = "Wildschaf", Lives = p => IsBare(p) ? 0.2 : 1 },
        // Dickhornschaf (dort gleiche Werte)
        new(EntityKind.Sheep, Bighorn, "Dickhornschaf", "Dickhornwidder", "Dickhornlamm") { Name = "Dickhornschaf", Size = 1.08, Knock = 2, Lives = p => IsBare(p) ? 1 : 0 },
        // Ziegen erscheinen, wo ihre Zeile in Livestock.GoatClimates gilt
        new(EntityKind.Goat, PlainGoat, "Ziege", "Bock", "Zicklein") { Name = "Ziege", Lives = p => Livestock.GoatClimates.Any(c => !Own(c.Breed) && GoatRow(c.Breed, p)) ? 1 : 0 },
        new(EntityKind.Goat, AlpineIbex, "Steingeiß", "Alpensteinbock", "Steinkitz") { Size = 1.05, Lives = p => GoatRow("Alpensteinbock", p) ? 1 : 0 },
        new(EntityKind.Goat, NubianIbex, "Nubische Steingeiß", "Nubischer Steinbock", "Nubisches Steinkitz") { Size = 0.9, Lives = p => GoatRow("Nubischer Steinbock", p) ? 1 : 0 },
        // Schraubenziege (dort Leben 20 gegen 19, Schaden 8 gegen 7,5)
        new(EntityKind.Goat, Markhor, "Schraubengeiß", "Schraubenbock", "Schraubenkitz") { Name = "Schraubenziege", Size = 1.12, Health = 1.05, Damage = 1.07, Lives = p => GoatRow("Schraubenziege", p) ? 1 : 0 },
        new(EntityKind.Goat, SnowGoat, "Schneeziege", "Schneebock", "Schneekitz") { Name = "Schneeziege", Size = 1.1, Lives = p => GoatRow("Schneeziege", p) ? 1 : 0 },
        // Moschusochse (goat-adult.json, muskox: Leben 25 gegen 19, Schaden 9,5 gegen 7,5, Fleisch 16 ± 3, großes Fell 1,7, Fett 2,9 ± 0,5): Tundra
        // und flaches Eisland, kaum Wald
        new(EntityKind.Goat, Muskox, "Moschuskuh", "Moschusbulle", "Moschuskalb")
        {
            Name = "Moschusochse", Size = 1.55, Health = 1.32, Damage = 1.27, Speed = 0.9, Knock = 1,
            Drops = [new(ItemIds.RawMeat, 16, 3), new(ItemIds.Hide, 5.1), new(ItemIds.Tallow, 2.9, 0.5)],
            Lives = p => GoatRow("Moschusochse", p) && p.Open(0.4) ? 1 : 0,
        },
        // Goldtakin (goat-adult.json, takingold: Leben 25, Schaden 9, Fleisch 16 ± 3, großes Fell 1, Fett 1,7 ± 0,5): hohes, kühles Bergland, kaum Wald
        new(EntityKind.Goat, Takin, "Goldtakinkuh", "Goldtakinbulle", "Goldtakinkalb")
        {
            Name = "Goldtakin", Size = 1.4, Health = 1.32, Damage = 1.2, Knock = 1.5,
            Drops = [new(ItemIds.RawMeat, 16, 3), new(ItemIds.Hide, 3), new(ItemIds.Tallow, 1.7, 0.5)],
            Lives = p => GoatRow("Goldtakin", p) && p.Open(0.4) ? 1 : 0,
        },
        // Die Hausziegen und der Tur (goat-adult.json; Leben und Schaden im Verhältnis zu 19 und 7,5 wie oben)
        new(EntityKind.Goat, Angora, "Angoraziege", "Angorabock", "Angorazicklein") { Name = "Angoraziege", Size = 0.94, Damage = 0.93, Lives = p => GoatRow("Angoraziege", p) ? 1 : 0 },
        new(EntityKind.Goat, Sirohi, "Sirohiziege", "Sirohibock", "Sirohizicklein") { Name = "Sirohiziege", Size = 1.02, Damage = 0.8, Lives = p => GoatRow("Sirohi", p) ? 1 : 0 },
        new(EntityKind.Goat, Valais, "Schwarzhalsziege", "Schwarzhalsbock", "Schwarzhalszicklein") { Name = "Schwarzhalsziege", Damage = 0.93, Lives = p => GoatRow("Walliser Schwarzhals", p) ? 1 : 0 },
        new(EntityKind.Goat, NubianGoat, "Nubische Ziege", "Nubischer Ziegenbock", "Nubisches Zicklein") { Name = "Nubische Ziege", Size = 1.08, Damage = 0.8, Lives = p => GoatRow("Nubische Ziege", p) ? 1 : 0 },
        new(EntityKind.Goat, DagestanTur, "Dagestan-Turgeiß", "Dagestan-Tur", "Dagestan-Turkitz") { Name = "Dagestan-Tur", Size = 1.14, Health = 1.05, Lives = p => GoatRow("Dagestan-Tur", p) ? 1 : 0 },
        // Auerochse: Wiese, Savanne und einzeln in der Heide
        new(EntityKind.Cattle, Aurochs, "Kuh", "Stier", "Kalb") { Name = "Auerochse", Lives = p => IsWisentWood(p) || IsPrairie(p) ? 0.5 : 1 },
        // Wisent (kein Rind in Vintage Story, alles vorläufig): feuchter, kühler Wald
        new(EntityKind.Cattle, Wisent, "Wisentkuh", "Wisentbulle", "Wisentkalb") { Name = "Wisent", Size = 1.04, Health = 1.05, Knock = 1, Lives = p => IsWisentWood(p) ? 1 : 0 },
        // Bison: trockenes Grasland, seltener auch die Heide, in großer Herde
        new(EntityKind.Cattle, Bison, "Bisonkuh", "Bisonbulle", "Bisonkalb")
        {
            Name = "Bison", Size = 1.08, Health = 1.2, Damage = 1.1, Speed = 1.1, Knock = 0.6,
            Drops = [new(ItemIds.RawMeat, 26, 4), new(ItemIds.Hide, 7), new(ItemIds.Tallow, 4, 1)],
            Lives = p => IsPrairie(p) ? 1 : p.Zone == ClimateZone.Heath ? 0.35 : 0,
        },
        // Feldhase: offenes Land, nicht in der Kälte
        new(EntityKind.Hare, FieldHare, "Häsin", "Rammler", "Junghase") { Name = "Feldhase", Lives = p => IsSnowy(p) ? 0 : 1 },
        // Schneehase: Tundra, Firn und kaltes Gebirge
        new(EntityKind.Hare, SnowHare, "Schneehäsin", "Schneerammler", "Junger Schneehase") { Name = "Schneehase", Size = 1.04, Lives = p => IsSnowy(p) ? 1 : 0 },
        // Wildkaninchen: milde Wiesen und Heiden, zu mehreren
        new(EntityKind.Hare, Rabbit, "Kaninchenhäsin", "Kaninchenrammler", "Jungkaninchen")
        {
            Name = "Wildkaninchen", Size = 0.78, Health = 0.8, Drops = [new(ItemIds.RawMeat, 1.3, 0.3), new(ItemIds.Hide, 1)],
            Lives = p => p.Zone is ClimateZone.Temperate or ClimateZone.Heath && p.Temperature >= 5 && p.AboveSea < 45 ? 0.5 : 0,
        },
        // Kaphase (hare-adult.json, cape): heißes, trockenes Buschland, 22 bis 40 °C. Die übrigen Hasen dort (indisch, Eselhase, Buschhase)
        // haben in Vintage Story keine Vorkommen
        new(EntityKind.Hare, CapeHare, "Kaphäsin", "Kaphase", "Junger Kaphase")
        {
            Size = 0.95, Speed = 1.05,
            Lives = p => p.Temperature >= 22 && p.Temperature <= 40 && p.Rain >= 0.2 && p.Rain <= 0.45 && p.Wooded(0.25) && p.Open(0.75) ? 1 : 0,
        },
        // Ab hier echte Rassen und Unterarten ohne Vorbild in Vintage Story; Zahlen von Claude, vorläufig. Was die eigene Form einer Art ist, lebt überall weiter.
        // Huhn: das Landhuhn überall, die anderen in ihrem Klima
        new(EntityKind.Chicken, Fowl, "Henne", "Hahn", "Küken") { Name = "Landhuhn", Lives = p => IsColdYard(p) ? 0.5 : 1 },
        // Leghorn: Mittelmeerland, warm und eher trocken; leicht und flink
        new(EntityKind.Chicken, Leghorn, "Leghornhenne", "Leghornhahn", "Leghornküken")
        {
            Name = "Leghorn", Pullet = "Leghorn-Junghenne", Cockerel = "Leghorn-Junghahn", Size = 0.95, Health = 0.9, Speed = 1.2,
            Drops = [new(ItemIds.RawPoultry, 1.25, 0.25), new(ItemIds.Feather, 10, 3)],
            Lives = p => p.Temperature >= 12 && p.Rain <= 0.55 ? 0.8 : 0,
        },
        // Brahma: das große Fleischhuhn mit befiederten Füßen, kühles Land
        new(EntityKind.Chicken, Brahma, "Brahmahenne", "Brahmahahn", "Brahmaküken")
        {
            Name = "Brahma", Pullet = "Brahma-Junghenne", Cockerel = "Brahma-Junghahn", Size = 1.4, Health = 1.8, Speed = 0.8, Knock = 2,
            Drops = [new(ItemIds.RawPoultry, 3.5, 0.5), new(ItemIds.Feather, 20, 5)],
            Lives = p => IsColdYard(p) ? 1 : 0,
        },
        // Seidenhuhn: klein, mit Federn wie Fell, warmes, feuchtes Land
        new(EntityKind.Chicken, Silkie, "Seidenhenne", "Seidenhahn", "Seidenküken")
        {
            Name = "Seidenhuhn", Pullet = "Seiden-Junghenne", Cockerel = "Seiden-Junghahn", Size = 0.8, Health = 0.8, Speed = 0.8,
            Drops = [new(ItemIds.RawPoultry, 1, 0.25), new(ItemIds.Feather, 16, 4)],
            Lives = p => p.Temperature >= 14 && p.Rain > 0.55 ? 0.8 : 0,
        },
        // Araucana: schwanzlos, mit Federbommeln an den Ohren und türkisen Eiern; Hügel und Bergland
        new(EntityKind.Chicken, Araucana, "Araucanahenne", "Araucanahahn", "Araucanaküken")
        {
            Name = "Araucana", Pullet = "Araucana-Junghenne", Cockerel = "Araucana-Junghahn", Health = 1.1,
            Lives = p => p.AboveSea >= 18 && p.Temperature is >= 3 and <= 18 ? 0.9 : 0,
        },
        // Waschbär: gemäßigtes Land; im Heißen und Nassen die beiden anderen
        new(EntityKind.Raccoon, Raccoon, "Waschbärin", "Waschbär", "Waschbärjunges") { Name = "Waschbär", Lives = p => p.Mean <= 24 ? 1 : 0 },
        // Krabbenwaschbär: hochbeinig, kurzhaarig, an Ufern und in Sümpfen
        new(EntityKind.Raccoon, CrabEater, "Krabbenwaschbärin", "Krabbenwaschbär", "Junger Krabbenwaschbär")
        {
            Name = "Krabbenwaschbär", Size = 1.12, Health = 1.2, Damage = 1.2, Speed = 1.15, Nocturnal = true,
            Lives = p => HotAndWet(p) ? 1 : 0,
        },
        // Cozumel-Waschbär: der Zwerg der heißen Küsten
        new(EntityKind.Raccoon, Cozumel, "Cozumel-Waschbärin", "Cozumel-Waschbär", "Junger Cozumel-Waschbär")
        {
            Name = "Cozumel-Waschbär", Size = 0.74, Health = 0.6, Damage = 0.5, Speed = 0.95, Nocturnal = true,
            Drops = [new(ItemIds.RawBushmeat, 1, 0.5), new(ItemIds.Hide, 1)],
            Lives = p => HotAndWet(p) && p.Coast ? 1.5 : 0,
        },
        // Tüpfelhyäne: das Rudel der Savanne
        new(EntityKind.Hyena, Spotted, "Tüpfelhyäne", "Tüpfelhyänenrüde", "Tüpfelhyänenwelpe") { Name = "Tüpfelhyäne", Lives = p => p.Rain < 0.3 || p.Coast ? 0.5 : 1 },
        // Streifenhyäne: klein und scheu, im Trockenen
        new(EntityKind.Hyena, Striped, "Streifenhyäne", "Streifenhyänenrüde", "Streifenhyänenwelpe")
        {
            Name = "Streifenhyäne", Size = 0.82, Health = 0.7, Damage = 0.6, Speed = 0.95, Nocturnal = true,
            Drops = [new(ItemIds.RawBushmeat, 3, 1), new(ItemIds.Hide, 1), new(ItemIds.Tallow, 0.4)],
            Lives = p => p.Rain <= 0.4 ? 0.8 : 0,
        },
        // Schabrackenhyäne: ein Einzelgänger mit langem Mantel, an der Küste und im Hochland
        new(EntityKind.Hyena, BrownHyena, "Schabrackenhyäne", "Schabrackenhyänenrüde", "Schabrackenhyänenwelpe")
        {
            Name = "Schabrackenhyäne", Size = 0.94, Health = 0.85, Damage = 0.8, Nocturnal = true,
            Drops = [new(ItemIds.RawBushmeat, 4, 1), new(ItemIds.Hide, 1.5, 0.5), new(ItemIds.Tallow, 0.6)],
            Lives = p => p.Coast || p.Temperature <= 20 ? 0.9 : 0,
        },
        // Thomsongazelle: die Herden der Savanne
        new(EntityKind.Gazelle, Thomson, "Thomsongazelle", "Thomsonbock", "Thomsonkitz") { Name = "Thomsongazelle", Lives = p => p.Rain < 0.25 ? 0.4 : 1 },
        // Dorkasgazelle: klein, blass und die schnellste, in der trockensten Steppe
        new(EntityKind.Gazelle, Dorcas, "Dorkasgazelle", "Dorkasbock", "Dorkaskitz")
        {
            Name = "Dorkasgazelle", Size = 0.84, Health = 0.75, Speed = 1.08,
            Drops = [new(ItemIds.RawMeat, 8, 2), new(ItemIds.Hide, 1), new(ItemIds.Tallow, 0.5, 0.2)],
            Lives = p => p.Rain <= 0.32 ? 1 : 0,
        },
        // Damagazelle: die größte, hochbeinig, rostrot und weiß; selten
        new(EntityKind.Gazelle, Dama, "Damagazelle", "Damabock", "Damakitz")
        {
            Name = "Damagazelle", Size = 1.3, Health = 1.4, Speed = 1.03, Knock = 1.5,
            Drops = [new(ItemIds.RawMeat, 19, 4), new(ItemIds.Hide, 2), new(ItemIds.Tallow, 1.5, 0.4)],
            Lives = p => p.Rain <= 0.42 && p.Temperature >= 21 ? 0.35 : 0,
        },
        // Wapiti: Bergwald und kühles Land
        new(EntityKind.Wapiti, Elk, "Wapitikuh", "Wapitihirsch", "Wapitikalb") { Name = "Wapiti", Lives = p => p.Rain >= 0.65 ? 0.5 : 1 },
        // Roosevelt-Wapiti: der schwerste, im nassen Wald
        new(EntityKind.Wapiti, Roosevelt, "Roosevelt-Wapitikuh", "Roosevelt-Wapitihirsch", "Roosevelt-Wapitikalb")
        {
            Name = "Roosevelt-Wapiti", Size = 1.12, Health = 1.25, Damage = 1.2, Speed = 0.92, ChaseSpeed = 5.8, Knock = 1.8,
            Drops = [new(ItemIds.RawMeat, 26, 5), new(ItemIds.Hide, 7, 1.5), new(ItemIds.Tallow, 3, 0.5)],
            Lives = p => p.Rain >= 0.6 && p.Temperature >= -4 ? 1 : 0,
        },
        // Tule-Wapiti: der kleinste, im trockenen, offenen Land
        new(EntityKind.Wapiti, Tule, "Tule-Wapitikuh", "Tule-Wapitihirsch", "Tule-Wapitikalb")
        {
            Name = "Tule-Wapiti", Size = 0.86, Health = 0.8, Damage = 0.8, Speed = 1.06, ChaseSpeed = 6.4, Knock = 3,
            Drops = [new(ItemIds.RawMeat, 14, 3), new(ItemIds.Hide, 5, 1), new(ItemIds.Tallow, 1.5, 0.4)],
            Lives = p => p.Rain <= TuleDry && p.Temperature >= -2 ? 1 : 0,
        },
        // Hausschafe. Merinoschaf: feine Wolle, mildes, eher trockenes Land
        new(EntityKind.Sheep, Merino, "Merinoschaf", "Merinowidder", "Merinolamm")
        {
            Name = "Merinoschaf", Size = 1.02, Speed = 0.92, Damage = 0.8,
            Lives = p => p.Temperature is >= 8 and <= 20 && p.Rain <= 0.48 && p.AboveSea < 45 ? 0.35 : 0,
        },
        // Heidschnucke: klein, grau mit schwarzem Kopf, in der Heide
        new(EntityKind.Sheep, HeathSheep, "Heidschnucke", "Schnuckenbock", "Schnuckenlamm")
        {
            Name = "Heidschnucke", Size = 0.88, Health = 0.9, Speed = 1.05,
            Drops = [new(ItemIds.RawMeat, 7, 2), new(ItemIds.Hide, 3, 0.7), new(ItemIds.Tallow, 1, 0.3)],
            Lives = p => p.Zone == ClimateZone.Heath && p.Temperature >= 0 ? 1.2 : 0,
        },
        // Karakulschaf: schwarz, mit Fettschwanz, in der warmen Steppe
        new(EntityKind.Sheep, Karakul, "Karakulschaf", "Karakulwidder", "Karakullamm")
        {
            Name = "Karakulschaf", Size = 1.05, Health = 1.1, Speed = 0.95,
            Drops = [new(ItemIds.RawMeat, 10, 2), new(ItemIds.Hide, 4, 1), new(ItemIds.Tallow, 4, 1)],
            Lives = p => p.Zone == ClimateZone.Savanna || p.Temperature >= 14 && p.Rain <= 0.4 ? 0.8 : 0,
        },
        // Fuchsschaf: fuchsroter Kopf, goldenes Vlies, im feuchten Hügelland
        new(EntityKind.Sheep, FoxSheep, "Fuchsschaf", "Fuchswidder", "Fuchslamm")
        {
            Name = "Fuchsschaf", Speed = 0.95, Damage = 0.9,
            Lives = p => p.Zone == ClimateZone.Temperate && p.Temperature is >= 2 and <= 13 && p.Rain is >= 0.55 and <= 0.85 && p.AboveSea is >= 8 and < 45 ? 0.4 : 0,
        },
        .. Pets.Races,
    ];

    /// <summary>So trocken muss es für den Tule-Wapiti sein, und bis zu so vielen Grad hält er es dann aus.</summary>
    public const double TuleDry = 0.42, TuleWarm = 13;

    /// <summary>Kühles Land, in dem noch Hühner leben (<see cref="Wildlife.ChickenAbove"/>).</summary>
    private static bool IsColdYard(Place p) => p.Temperature < 9;

    /// <summary>Heiß und nass genug für Krabben- und Cozumel-Waschbär.</summary>
    private static bool HotAndWet(Place p) => HotAndWet(p.Mean, p.Rain);

    public static bool HotAndWet(double mean, double rain) => mean is >= 20 and <= 36 && rain >= 0.5;

    /// <summary>Klima und Höhe wie in deer-adult.json; die Höhe als Anteil wie dort (1 = Meeresspiegel).</summary>
    private static bool DeerHome(Place p, double coldest, double hottest, double dry, double wet, double thin, double thick, double low, double high) =>
        p.Temperature >= coldest && p.Temperature <= hottest && p.Rain >= dry && p.Rain <= wet && p.Wooded(thin) && p.Open(thick)
        && Livestock.RelativeHeight(p.Y) is var height && height >= low && height <= high;

    /// <summary>Kahles Gebirge und kaltes offenes Land.</summary>
    private static bool IsBare(Place p) => p.Zone == ClimateZone.Tundra || p.AboveSea >= 45 && p.Rain <= 0.6;

    private static bool IsSnowy(Place p) => p.Zone is ClimateZone.Tundra or ClimateZone.Firn || p.Temperature < 0;

    private static bool IsWisentWood(Place p) => p.Zone == ClimateZone.Temperate && p.Temperature is >= -6 and <= 11 && p.Rain >= 0.45 && p.AboveSea < 60;

    private static bool IsPrairie(Place p) => p.Zone == ClimateZone.Temperate && p.Rain < 0.42 && p.Temperature <= 18 && p.AboveSea < 45;

    /// <summary>Heißer, feuchter Wald der Bären (bear-adult.json, panda und sun): Höhe höchstens 1,6 wie in Vintage Story.</summary>
    private static bool IsHotWood(Place p, double coldest, double hottest, double rain, double forest) =>
        p.Zone == ClimateZone.Temperate && p.Temperature >= coldest && p.Temperature <= hottest && p.Rain >= rain && p.Wooded(forest) && Livestock.RelativeHeight(p.Y) <= 1.6;

    /// <summary>Heiß und nass genug für das Pinselohrschwein (pig-adult.json, redriver): ab 20 °C, Regen ab 0,5, Höhe höchstens 1,5.</summary>
    public static bool HotWetWood(double mean, double rain, int y) => mean - Climate.HeightCooling(y) >= 20 && rain >= 0.5 && Livestock.RelativeHeight(y) <= 1.5;

    /// <summary>Bis zu diesem Jahresmittel (°C) lebt statt des Rotfuchses der Polarfuchs (fox-adult.json, arctic).</summary>
    public const double ArcticBelow = -10;

    /// <summary>Hat diese Ziegenrasse der Klimatabelle eine eigene Figur?</summary>
    private static bool Own(string goat) => goat is "Alpensteinbock" or "Nubischer Steinbock" or "Schraubenziege" or "Schneeziege" or "Moschusochse" or "Goldtakin"
        or "Angoraziege" or "Sirohi" or "Walliser Schwarzhals" or "Nubische Ziege" or "Dagestan-Tur";

    private static bool GoatRow(string goat, Place p) => Livestock.GoatFits(p.Mean, p.Rain, p.Y, goat);

    /// <summary>
    /// Fell eines Hasen: Der Schneehase ist von November bis März weiß, im ewigen Eis das ganze Jahr. <paramref name="mean"/>: Jahresmittel in °C.
    /// </summary>
    public static byte CoatOf(byte breed, double? yearFraction, double mean) =>
        breed == SnowHare && (mean <= -12 || yearFraction is < 0.25 or > 0.84) ? Livestock.WinterCoat : (byte)0;

    private static bool IsArctic(Place p) => p.Mean <= -5 && (p.Zone is ClimateZone.Firn or ClimateZone.Tundra);

    private static readonly Dictionary<(EntityKind, byte), BreedDef> ById = Defs.ToDictionary(d => (d.Kind, d.Id));

    public static IReadOnlyList<BreedDef> All => Defs;

    /// <summary>Die Rassen einer Art; leer, wenn es nur die eine Form gibt.</summary>
    public static IEnumerable<BreedDef> Of(EntityKind kind) => Defs.Where(d => d.Kind == kind);

    public static BreedDef? Of(EntityKind kind, byte breed) => ById.GetValueOrDefault((kind, breed));

    /// <summary>
    /// Ein Tier nach dem Namen seiner Rasse in Kleinbuchstaben (Befehl /tier): deutsch ohne Leerzeichen, etwa „bisonkuh“ oder „nubischersteinbock“, englisch mit
    /// Bindestrichen, etwa „bison-cow“.
    /// </summary>
    public static (EntityKind Kind, byte Breed, byte Variant)? Find(string name)
    {
        return By(text => text.Replace(" ", "")) ?? By(text => Language.Phrasebook.English.Say(text).Replace(' ', '-'));

        (EntityKind, byte, byte)? By(Func<string, string> spell)
        {
            foreach (var b in Defs)
            {
                if (b.Kind == EntityKind.Chicken) // Hühner zählen ihre Varianten anders
                {
                    foreach (var (text, variant) in new[] { (b.Female, Chickens.Hen), (b.Male, Chickens.Rooster), (b.Young, Chickens.Chick), (b.Name, Chickens.Hen) })
                        if (spell(text).Equals(name, StringComparison.OrdinalIgnoreCase)) return (b.Kind, b.Id, variant);
                    continue;
                }
                foreach (var (text, variant) in new[] { (b.Female, Livestock.Female), (b.Male, Livestock.Male), (b.Young, Livestock.BabyFemale), (b.Name, Livestock.Female) })
                    if (spell(text).Equals(name, StringComparison.OrdinalIgnoreCase)) return (b.Kind, b.Id, variant);
            }
            return null;
        }
    }

    /// <summary>Welche Rasse die Jungen dieser Rasse haben: Der alte Keiler ist nur ein altes Wildschwein, seine Frischlinge sind gewöhnliche.</summary>
    public static byte Offspring(EntityKind kind, byte breed) => kind == EntityKind.Pig && breed == ElderBoar ? Boar : breed;

    /// <summary>Wie viele Rassen die Art hat, mindestens eine.</summary>
    public static int Count(EntityKind kind) => System.Math.Max(1, Defs.Count(d => d.Kind == kind));

    /// <summary>Eine Nummer, die es bei dieser Art gibt: Unbekanntes aus einem fremden Spielstand wird zur bisherigen Form.</summary>
    public static byte Known(EntityKind kind, byte breed) => Of(kind, breed) is null ? (byte)0 : breed;

    private static readonly ConcurrentDictionary<(EntityKind, byte), CreatureDef> Fitted = new();

    /// <summary>Die Werte der Art, angepasst an die Rasse. So rechnet alles, was die Werte eines Tiers liest, von selbst mit der Rasse.</summary>
    public static CreatureDef Def(EntityKind kind, byte breed) => breed == 0 || Of(kind, breed) is not { } b ? Creatures.Get(kind) : Fitted.GetOrAdd((kind, breed), _ => Fit(b));

    private static CreatureDef Fit(BreedDef b)
    {
        var def = Creatures.Get(b.Kind);
        return def with
        {
            Name = b.Name, HalfWidth = def.HalfWidth * b.Size, Height = def.Height * b.Size, Health = (float)(def.Health * b.Health), Damage = (float)(def.Damage * b.Damage),
            WalkSpeed = def.WalkSpeed * b.Speed, RunSpeed = def.RunSpeed * b.Speed, AttackRange = b.Reach ?? def.AttackRange * b.Size, Drops = b.Drops ?? def.Drops,
            Knock = b.Knock ?? def.Knock, ChaseSpeed = b.ChaseSpeed ?? def.ChaseSpeed, FemaleAntlers = b.FemaleAntlers, Antlerless = b.Antlerless,
        };
    }

    /// <summary>Name eines bestimmten Tiers, etwa „Schwarzbärin“; Arten ohne Rassen heißen wie bisher (<see cref="Livestock.Name"/>).</summary>
    public static string Name(EntityKind kind, byte breed, byte variant) =>
        Of(kind, breed) is not { } b ? Livestock.Name(kind, variant)
        : kind == EntityKind.Chicken ? variant switch
        {
            Chickens.Hen => b.Female, Chickens.Rooster => b.Male, Chickens.Chick => b.Young,
            Chickens.HenPoult => b.Pullet ?? Chickens.Name(variant), Chickens.RoosterPoult => b.Cockerel ?? Chickens.Name(variant), _ => b.Female,
        }
        : Livestock.IsYoung(variant) ? b.Young : Livestock.Sex(variant) == Livestock.Male ? b.Male : b.Female;

    /// <summary>
    /// Welche Rasse der Art an dieser Stelle erscheint, <paramref name="roll"/> von 0 bis 1; null, wenn hier keine lebt. <paramref name="deepWinter"/>:
    /// Wer Winterruhe hält, bleibt aus.
    /// </summary>
    public static byte? PickAt(EntityKind kind, Place at, bool deepWinter, double roll)
    {
        var here = Of(kind).Where(b => !(b.Hibernates && deepWinter)).Select(b => (b.Id, Weight: b.Lives(at))).Where(b => b.Weight > 0).ToList();
        if (here.Count == 0) return Of(kind).Any() ? null : (byte)0;
        double left = roll * here.Sum(b => b.Weight);
        foreach (var (id, weight) in here)
            if ((left -= weight) <= 0) return id;
        return here[^1].Id;
    }

    /// <summary>
    /// Tiefer Winter: die neun kältesten Wochen eines Jahrs, von Mitte Dezember bis Ende Februar; <paramref name="yearFraction"/> 0 ist der 1. Januar. Vorher und nachher sind Bären noch
    /// oder schon wieder unterwegs, dann aber hungrig.
    /// </summary>
    public static bool DeepWinter(double yearFraction) => yearFraction is < 0.14 or > 0.96;

    /// <summary>Brunft der Rothirsche: von Mitte September bis gegen Ende Oktober.</summary>
    public static bool Rut(double yearFraction) => yearFraction is > 0.7 and < 0.81;

    /// <summary>Brunft dieser Art; die Wildschafe messen sich von Mitte September bis Ende November.</summary>
    public static bool Rut(EntityKind kind, double yearFraction) => kind == EntityKind.Sheep ? yearFraction is > 0.71 and < 0.92 : Rut(yearFraction);
}
