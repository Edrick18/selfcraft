using System.Globalization;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Language;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Überschriften, unter denen die Regeln auf der Seite „Neue Welt“ stehen.</summary>
public enum RuleGroup : byte
{
    Player,     // Leben und Tod
    Time,       // Zeit und Jahreszeiten
    Survival,   // Überleben und Werkzeug
    Dangers,    // Gefahren
    Creatures,  // Tiere und Monster
    Land,       // Land und Bodenschätze
    Map,        // Karte
}

public static class RuleGroups
{
    /// <summary>Die Überschrift, wie sie auf der Seite steht.</summary>
    public static string NameOf(RuleGroup group) => group switch
    {
        RuleGroup.Player => "Leben und Tod",
        RuleGroup.Time => "Zeit und Jahreszeiten",
        RuleGroup.Survival => "Überleben und Werkzeug",
        RuleGroup.Dangers => "Gefahren",
        RuleGroup.Creatures => "Tiere und Monster",
        RuleGroup.Land => "Land und Bodenschätze",
        RuleGroup.Map => "Karte",
        _ => group.ToString(),
    };
}

/// <summary>Eine wählbare Stufe einer Regel: was dasteht und die Zahl dahinter (Schalter: 0 und 1, Aufzählungen: ihre Nummer).</summary>
public sealed record RuleChoice(string Text, double Value);

/// <summary>
/// Eine Regel der Welt. Die Seite „Neue Welt“, das Pausenmenü und der Befehl /regel lesen alle diese Liste, damit es jede Regel nur einmal gibt.
/// </summary>
public sealed record WorldRule(string Key, RuleGroup Group, string Name, string Hint, RuleChoice[] Choices,
    Func<WorldSettings, double> Get, Action<WorldSettings, double> Set)
{
    /// <summary>Lässt sich auch noch ändern, wenn es die Welt schon gibt (/regel); sonst steckt sie in der erzeugten Landschaft.</summary>
    public bool Live { get; init; } = true;

    /// <summary>Nur einstellbar, solange diese andere Regel gilt.</summary>
    public Func<WorldSettings, bool> Applies { get; init; } = _ => true;

    /// <summary>Ein einfacher Schalter (an oder aus).</summary>
    public bool IsSwitch => ReferenceEquals(Choices, WorldRules.OnOff);

    /// <summary>Die Stufe, die am nächsten an der eingestellten Zahl liegt.</summary>
    public RuleChoice Chosen(WorldSettings s)
    {
        double now = Get(s);
        return Choices.MinBy(c => System.Math.Abs(c.Value - now))!;
    }

    /// <summary>Die Stufe, die ohne eigene Wahl gilt.</summary>
    public RuleChoice Default => Chosen(WorldRules.Defaults);

    public bool IsDefault(WorldSettings s) => Chosen(s) == Default;

    /// <summary>
    /// Die Stufe, die jemand mit <paramref name="text"/> meint: so, wie sie dasteht, nur ihr Anfang, die Zahl darin oder die Zahl dahinter. Groß und
    /// klein, das Malzeichen und Komma oder Punkt sind einerlei.
    /// </summary>
    public RuleChoice? Match(string text)
    {
        string wish = Plain(text);
        if (wish.Length == 0) return null;
        if (IsSwitch && wish is "on" or "ja") wish = "an";
        if (IsSwitch && wish is "off" or "nein") wish = "aus";
        if (Array.Find(Choices, c => Plain(c.Text) == wish) is { } exact) return exact;
        if (double.TryParse(wish, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
            return Array.Find(Choices, c => Plain(c.Text).Split(' ')[0] == wish) ?? Array.Find(Choices, c => System.Math.Abs(c.Value - number) < 1e-6);
        var begins = Array.FindAll(Choices, c => Plain(c.Text).StartsWith(wish, StringComparison.Ordinal));
        if (begins.Length == 1) return begins[0];
        if (Array.Find(Choices, c => Plain(Phrasebook.English.Say(c.Text)) == wish) is { } english) return english;
        begins = Array.FindAll(Choices, c => Plain(Phrasebook.English.Say(c.Text)).StartsWith(wish, StringComparison.Ordinal));
        return begins.Length == 1 ? begins[0] : null;
    }

    private static string Plain(string text)
    {
        string t = text.Trim().ToLowerInvariant().Replace(',', '.');
        return (t.StartsWith('×') || t.StartsWith('x') ? t[1..] : t).Trim();
    }
}

/// <summary>
/// Alle Regeln, die ein Spieler wählen kann. Vorgabe ist, was <see cref="WorldSettings"/> selbst vorgibt (Werte von Vintage Story, vom Nutzer
/// festgelegt); die Stufen daneben sind vorläufig, von Claude gesetzt.
/// </summary>
public static class WorldRules
{
    public static readonly RuleChoice[] OnOff = [new("Aus", 0), new("An", 1)];

    internal static readonly WorldSettings Defaults = new();

    private static RuleChoice[] Times(params double[] factors) =>
        [.. factors.Select(f => new RuleChoice(f == 0 ? "aus" : "× " + f.ToString("0.##", CultureInfo.GetCultureInfo("de-DE")), f))];

    private static WorldRule Switch(string key, RuleGroup group, string name, string hint, Func<WorldSettings, bool> get, Action<WorldSettings, bool> set) =>
        new(key, group, name, hint, OnOff, w => get(w) ? 1 : 0, (w, v) => set(w, v >= 0.5));

    public static readonly WorldRule[] All =
    [
        // Leben und Tod
        new("spielmodus", RuleGroup.Player, "Spielmodus", "So fängt an, wer die Welt zum ersten Mal betritt. /gamemode ändert es jederzeit.",
            [new("Überleben", (int)GameMode.Survival), new("Kreativ", (int)GameMode.Creative)],
            w => (int)w.DefaultMode, (w, v) => w.DefaultMode = (GameMode)(int)v),
        new("tod", RuleGroup.Player, "Beim Tod", "Was liegen bleibt, wenn du stirbst.",
            [new("alles fällt", 0), new("Schnellleiste bleibt", 1), new("Kleidung und Rüstung bleiben", 2), new("nichts geht verloren", 3)],
            w => (int)w.DeathPenalty, (w, v) => w.DeathPenalty = (DeathPenalty)(int)v),
        new("liegezeit", RuleGroup.Player, "Liegengelassenes bleibt", "So lange liegen Dinge am Boden, bevor sie verschwinden.",
            [new("5 Minuten", 300), new("10 Minuten", 600), new("20 Minuten", 1200), new("30 Minuten", 1800), new("60 Minuten", 3600)],
            w => w.DroppedItemsSeconds, (w, v) => w.DroppedItemsSeconds = (int)v),
        new("leben", RuleGroup.Player, "Leben", "So viele Leben hat jeder. Nach dem letzten stehst du nicht mehr auf.",
            [new("unbegrenzt", -1), new("1", 1), new("2", 2), new("3", 3), new("5", 5), new("10", 10), new("20", 20)],
            w => w.PlayerLives, (w, v) => w.PlayerLives = (int)v),
        new("lebenspunkte", RuleGroup.Player, "Lebenspunkte", "Womit du startest. Gute Ernährung gibt mehr dazu.",
            [new("5", 5), new("10", 10), new("15", 15), new("20", 20), new("30", 30)],
            w => w.PlayerHealth, (w, v) => w.PlayerHealth = (float)v),
        new("heilung", RuleGroup.Player, "Heilung", "Wie schnell Wunden von selbst heilen.", Times(0.25, 0.5, 1, 1.5, 2),
            w => w.HealthRegenSpeed, (w, v) => w.HealthRegenSpeed = (float)v),
        new("lauftempo", RuleGroup.Player, "Lauftempo", "Wie schnell du zu Fuß bist.",
            [new("langsam", 1.25), new("gewöhnlich", 1.5), new("flink", 1.75), new("sehr flink", 2)],
            w => w.MoveSpeed, (w, v) => w.MoveSpeed = (float)v),
        new("atem", RuleGroup.Player, "Atemluft", "So lange hältst du ohne Luft durch.",
            [new("20 Sekunden", 20_000), new("40 Sekunden", 40_000), new("60 Sekunden", 60_000), new("2 Minuten", 120_000)],
            w => w.LungCapacityMs, (w, v) => w.LungCapacityMs = (int)v),

        // Zeit und Jahreszeiten
        new("tageslaenge", RuleGroup.Time, "Länge eines Tages", "Tag und Nacht zusammen in echten Minuten.",
            [new("24 Minuten", 24), new("48 Minuten", 48), new("72 Minuten", 72), new("96 Minuten", 96)],
            w => w.DayLengthMinutes, (w, v) => w.DayLengthMinutes = (float)v) { Live = false },
        new("monatslaenge", RuleGroup.Time, "Tage je Monat", "Kurze Monate bringen den Winter früher.",
            [new("3", 3), new("6", 6), new("9", 9), new("12", 12), new("20", 20), new("30", 30)],
            w => w.DaysPerMonth, (w, v) => w.DaysPerMonth = (int)v) { Live = false },
        Switch("jahreszeiten", RuleGroup.Time, "Jahreszeiten", "Ohne: Es bleibt das ganze Jahr bei einer Jahreszeit.", w => w.Seasons, (w, on) => w.Seasons = on) with { Live = false },
        new("festzeit", RuleGroup.Time, "Jahreszeit ohne Wechsel", "Ohne Jahreszeiten bleibt es das ganze Jahr bei dieser.",
            [new("Frühling", GameCalendar.StartMonth), new("Sommer", 6), new("Herbst", 9), new("Winter", 0)],
            w => w.HeldMonth, (w, v) => w.HeldMonth = (int)v) { Live = false, Applies = w => !w.Seasons },
        Switch("winter", RuleGroup.Time, "Harte Winter", "Der Winter ist viel kälter, Frost mindert die Ernte, Wild wird selten und mager, und Vieh ohne Futter magert ab.",
            w => w.HarshWinters, (w, on) => w.HarshWinters = on) with { Applies = w => w.Seasons || w.HeldMonth == 0 },
        Switch("schnee", RuleGroup.Time, "Schnee bleibt liegen", "Wo es schneit, bleibt eine Decke liegen, bis sie taut.",
            w => w.SnowAccumulation, (w, on) => w.SnowAccumulation = on),
        Switch("gezeiten", RuleGroup.Time, "Ebbe und Flut", "Das Meer sinkt und steigt zweimal am Tag um bis zu zwei Blöcke. Über die Küste steigt es nie.",
            w => w.Tides, (w, on) => w.Tides = on),
        Switch("sandsturm", RuleGroup.Time, "Sandstürme", "In Wüsten und trockenen Steppen ziehen Stürme voller Sand auf.",
            w => w.Sandstorms, (w, on) => w.Sandstorms = on),

        // Überleben und Werkzeug
        new("hunger", RuleGroup.Survival, "Hunger", "Wie schnell du hungrig wirst.", Times(0.25, 0.5, 1, 1.5, 2),
            w => w.HungerSpeed, (w, v) => w.HungerSpeed = (float)v),
        new("verderben", RuleGroup.Survival, "Essen verdirbt", "Wie schnell Vorräte schlecht werden.", Times(0, 0.5, 1, 1.5, 2),
            w => w.FoodSpoilSpeed, (w, v) => w.FoodSpoilSpeed = (float)v),
        new("haltbarkeit", RuleGroup.Survival, "Haltbarkeit", "Wie lange Werkzeug, Waffen, Kleidung und Rüstung halten.", Times(0.5, 1, 1.5, 2, 4),
            w => w.ToolDurability, (w, v) => w.ToolDurability = (float)v),
        new("abbautempo", RuleGroup.Survival, "Abbautempo", "Wie schnell du gräbst, hackst und schürfst.", Times(0.5, 1, 1.5, 2, 3),
            w => w.ToolMiningSpeed, (w, v) => w.ToolMiningSpeed = (float)v),
        new("setzlinge", RuleGroup.Survival, "Setzlinge wachsen", "Wie schnell aus Setzlingen Bäume werden.", Times(0.5, 1, 2, 4),
            w => w.SaplingGrowthRate, (w, v) => w.SaplingGrowthRate = (float)v),
        new("kaelte", RuleGroup.Survival, "Kälte ertragen", "Um so viel Grad später frierst du.",
            [new("wie immer", 0), new("5 Grad", 5), new("10 Grad", 10), new("20 Grad", 20)],
            w => w.BodyTemperatureResistance, (w, v) => w.BodyTemperatureResistance = (float)v),
        Switch("kellerfelder", RuleGroup.Survival, "Felder unter der Erde", "Feldfrüchte wachsen auch ohne Himmel über sich.",
            w => w.UndergroundFarming, (w, on) => w.UndergroundFarming = on),
        Switch("wasserquellen", RuleGroup.Survival, "Wasser mitnehmen", "Stehendes Wasser lässt sich schöpfen und woanders als neue Quelle ausgießen.",
            w => w.LiquidSourceTransport, (w, on) => w.LiquidSourceTransport = on),
        Switch("meisseln", RuleGroup.Survival, "Meißeln", "Mit Meißel und Hammer lassen sich Blöcke in kleine Stücke hauen.",
            w => w.Chiseling, (w, on) => w.Chiseling = on),
        new("nahsuche", RuleGroup.Survival, "Nahsuche nach Erz", "So weit um die Stelle findet die Erzsuche jedes Erz genau.",
            [new("aus", 0), new("2 Blöcke", 2), new("4 Blöcke", 4), new("6 Blöcke", 6), new("8 Blöcke", 8)],
            w => w.PropickNodeSearchRadius, (w, v) => w.PropickNodeSearchRadius = (int)v),
        Switch("auktion", RuleGroup.Survival, "Auktionshaus", "Beim Händler lässt sich Ware unter Spielern versteigern.",
            w => w.AllowAuction, (w, on) => w.AllowAuction = on),

        // Gefahren
        Switch("sand", RuleGroup.Dangers, "Sand und Kies fallen", "Was lose ist, rutscht nach, wenn du darunter gräbst.",
            w => w.FallingBlocks, (w, on) => w.FallingBlocks = on),
        Switch("feuer", RuleGroup.Dangers, "Feuer greift über", "Brenngrube und undichter Meiler stecken Gras, Laub und Holz in der Nähe an.",
            w => w.FireSpread, (w, on) => w.FireSpread = on),
        Switch("blitzfeuer", RuleGroup.Dangers, "Blitze zünden", "Ein Einschlag kann Holz, Laub und Gras anzünden; der Regen löscht es meist bald.",
            w => w.LightningFires, (w, on) => w.LightningFires = on) with { Applies = w => w.FireSpread },

        // Tiere und Monster
        new("kreaturen", RuleGroup.Creatures, "Tiere und Monster", "Friedlich: Sie greifen nur an, wenn du sie reizt. Keine Monster: Dann gibt es nur friedliche Tiere.",
            [new("angriffslustig", 0), new("friedlich", 1), new("keine Monster", 2)],
            w => (int)w.CreatureHostility, (w, v) => w.CreatureHostility = (CreatureHostility)(int)v),
        new("staerke", RuleGroup.Creatures, "Stärke der Tiere", "Wie hart Raubtiere und wehrhafte Tiere zuschlagen.", Times(0.5, 1, 1.5, 2, 3),
            w => w.CreatureStrength, (w, v) => w.CreatureStrength = (float)v),
        new("monsterstaerke", RuleGroup.Creatures, "Stärke der Monster", "Wie hart Monster zuschlagen.", Times(0.5, 1, 1.5, 2, 3),
            w => w.MonsterStrength, (w, v) => w.MonsterStrength = (float)v) { Applies = w => w.CreatureHostility != CreatureHostility.Off },
        new("monsterzahl", RuleGroup.Creatures, "Zahl der Monster", "So viele Monster sind höchstens zugleich um dich herum.",
            [new("wenige", 0.5), new("gewöhnlich", 1), new("viele", 1.5), new("sehr viele", 2)],
            w => w.MonsterCount, (w, v) => w.MonsterCount = (float)v) { Applies = w => w.CreatureHostility != CreatureHostility.Off },
        new("schonfrist", RuleGroup.Creatures, "Schonfrist", "So viele Tage kommen am Anfang keine Monster.",
            [new("keine", 0), new("1 Tag", 1), new("3 Tage", 3), new("5 Tage", 5), new("10 Tage", 10)],
            w => w.GraceDays, (w, v) => w.GraceDays = (int)v) { Applies = w => w.CreatureHostility != CreatureHostility.Off },
        new("tierschwimmen", RuleGroup.Creatures, "Tiere schwimmen", "Wie schnell Tiere im Wasser vorankommen.",
            [new("sehr langsam", 0.25), new("langsam", 0.5), new("gemächlich", 0.75), new("gewöhnlich", 1), new("flink", 1.5)],
            w => w.CreatureSwimSpeed, (w, v) => w.CreatureSwimSpeed = (float)v),
        Switch("maeuse", RuleGroup.Creatures, "Mäuse", "Nachts knabbern Mäuse an offen gelagertem Getreide; Katzen und Fallen helfen.", w => w.Mice, (w, on) => w.Mice = on),

        // Land und Bodenschätze
        new("startklima", RuleGroup.Land, "Klima am Start", "In welcher Gegend der Welt du aufwachst.",
            [new("heiß", 0), new("warm", 1), new("gemäßigt", 2), new("kühl", 3), new("eisig", 4)],
            w => (int)w.StartingClimate, (w, v) => w.StartingClimate = (StartingClimate)(int)v) { Live = false },
        new("startkreis", RuleGroup.Land, "Startkreis", "So weit verstreut wachst du auf, solange du kein Bett hast.",
            [new("immer dieselbe Stelle", 0), new("50 Blöcke", 50), new("250 Blöcke", 250), new("1000 Blöcke", 1000)],
            w => w.SpawnRadius, (w, v) => w.SpawnRadius = (int)v),
        new("waerme", RuleGroup.Land, "Wärme der Welt", "Überall wärmer oder kälter.",
            [new("10 Grad kälter", 0.5), new("5 Grad kälter", 0.75), new("gewöhnlich", 1), new("5 Grad wärmer", 1.25), new("10 Grad wärmer", 1.5)],
            w => w.GlobalTemperature, (w, v) => w.GlobalTemperature = (float)v) { Live = false },
        new("regen", RuleGroup.Land, "Regen", "Feuchte Welten sind grüner, trockene karger.", Times(0.5, 0.75, 1, 1.25, 1.5),
            w => w.GlobalPrecipitation, (w, v) => w.GlobalPrecipitation = (float)v) { Live = false },
        new("wald", RuleGroup.Land, "Wald", "Wie dicht die Welt bewaldet ist.",
            [new("kaum", -1), new("weniger", -0.5), new("gewöhnlich", 0), new("mehr", 0.5), new("überall", 1)],
            w => w.GlobalForestation, (w, v) => w.GlobalForestation = (float)v) { Live = false },
        new("erz", RuleGroup.Land, "Erz", "Wie viele Lagerstätten im Boden stecken.", Times(0.5, 1, 1.5, 2, 3),
            w => w.OreDepositRate, (w, v) => w.OreDepositRate = (float)v) { Live = false },
        new("kupfer", RuleGroup.Land, "Kupfer an der Oberfläche", "Wie oft Kupferstücke im Gras liegen.",
            [new("nie", 0), new("selten", 0.06), new("gewöhnlich", 0.12), new("oft", 0.24), new("sehr oft", 0.5)],
            w => w.SurfaceCopperDeposits, (w, v) => w.SurfaceCopperDeposits = (float)v) { Live = false },
        new("zinn", RuleGroup.Land, "Zinn an der Oberfläche", "Wie oft Zinnstücke offen herumliegen.",
            [new("nie", 0), new("gewöhnlich", 0.007), new("oft", 0.02), new("sehr oft", 0.05)],
            w => w.SurfaceTinDeposits, (w, v) => w.SurfaceTinDeposits = (float)v) { Live = false },
        new("weltbreite", RuleGroup.Land, "Breite der Welt", "Von West nach Ost. Die Welt liegt um ihre Mitte; dahinter ist nichts.",
            WorldSizes(), w => w.WorldWidth, (w, v) => w.WorldWidth = (int)v) { Live = false },
        new("weltlaenge", RuleGroup.Land, "Länge der Welt", "Von Nord nach Süd. Die Welt liegt um ihre Mitte; dahinter ist nichts.",
            WorldSizes(), w => w.WorldLength, (w, v) => w.WorldLength = (int)v) { Live = false },
        new("weltrand", RuleGroup.Land, "Weltrand", "Offen: Man kann über den Rand ins Leere fallen. Gesperrt: Niemand kommt hinüber.",
            [new("offen", 0), new("gesperrt", 1)],
            w => w.WorldEdgeBlocked ? 1 : 0, (w, v) => w.WorldEdgeBlocked = v >= 0.5) { Applies = w => w.WorldWidth < WorldConstants.DefaultWorldSize || w.WorldLength < WorldConstants.DefaultWorldSize },
        new("klimaverteilung", RuleGroup.Land, "Verteilung des Klimas", "Nach Breitengrad: Im Süden heiß, im Norden kalt. Flickenteppich: in Flecken.",
            [new("nach Breitengrad", 0), new("Flickenteppich", 1)],
            w => (int)w.ClimateSpread, (w, v) => w.ClimateSpread = (ClimateSpread)(int)v) { Live = false },
        new("polabstand", RuleGroup.Land, "Vom Äquator zum Pol", "Je näher, desto schneller wird es nach Norden und Süden anders.",
            [new("5000 Blöcke", 5000), new("10000 Blöcke", 10_000), new("25000 Blöcke", 25_000), new("50000 Blöcke", 50_000), new("100000 Blöcke", 100_000),
             new("200000 Blöcke", 200_000), new("800000 Blöcke", 800_000)],
            w => w.PolarEquatorDistance, (w, v) => w.PolarEquatorDistance = (int)v) { Live = false, Applies = w => w.ClimateSpread == ClimateSpread.Latitude },
        new("erdwaerme", RuleGroup.Land, "Erdwärme", "Lava tief im Fels und heiße Quellen in unruhigen Gegenden.",
            [new("keine", 0), new("selten", 0.05), new("gelegentlich", 0.1), new("häufig", 0.2), new("sehr häufig", 0.4)],
            w => w.GeologicActivity, (w, v) => w.GeologicActivity = (float)v) { Live = false },
        new("landanteil", RuleGroup.Land, "Land und Meer", "Wie viel von der Welt aus dem Wasser ragt.",
            [new("nur Inseln", -1), new("wenig Land", -0.5), new("gewöhnlich", 0), new("viel Land", 0.5), new("fast nur Land", 1)],
            w => w.LandShare, (w, v) => w.LandShare = (float)v) { Live = false },
        new("meere", RuleGroup.Land, "Weite der Kontinente", "Wie groß Länder und Meere ausfallen.",
            [new("klein", 0.5), new("gewöhnlich", 1), new("weit", 2)],
            w => w.ContinentScale, (w, v) => w.ContinentScale = (float)v) { Live = false },
        new("landschaftsgroesse", RuleGroup.Land, "Größe der Landschaften", "Wie weit sich Tafelberge, Schluchten, Ebenen und Sümpfe erstrecken.",
            [new("klein", 0.5), new("gewöhnlich", 1), new("groß", 1.5), new("sehr groß", 2.5)],
            w => w.LandformScale, (w, v) => w.LandformScale = (float)v) { Live = false },
        new("gebirge", RuleGroup.Land, "Gebirge", "Wie oft sich Berge auftürmen.",
            [new("keine", -1), new("selten", -0.15), new("gewöhnlich", 0), new("häufig", 0.15)],
            w => w.MountainShare, (w, v) => w.MountainShare = (float)v) { Live = false },
        Switch("landrecht", RuleGroup.Land, "Land beanspruchen", "Mit /land sichert sich jeder ein Stück der Welt, auf dem nur er bauen darf.",
            w => w.AllowLandClaiming, (w, on) => w.AllowLandClaiming = on),

        // Karte
        Switch("karte", RuleGroup.Map, "Karte erlaubt", "Mit M geht die Karte auf, mit F6 die kleine am Bildschirmrand. Ohne: Zurechtfinden nur mit den Augen.",
            w => w.AllowMap, (w, on) => w.AllowMap = on),
        Switch("kartenfarbe", RuleGroup.Map, "Karte in Farbe", "Die Karte zeigt die Farben der Welt. Ohne: gezeichnet wie auf Pergament.",
            w => w.ColorAccurateWorldMap, (w, on) => w.ColorAccurateWorldMap = on) with { Applies = w => w.AllowMap },
        Switch("koordinaten", RuleGroup.Map, "Koordinaten erlaubt", "Zeigt auf Wunsch, wo du stehst.",
            w => w.AllowCoordinateHud, (w, on) => w.AllowCoordinateHud = on),
    ];

    private static RuleChoice[] WorldSizes() =>
        [new("5120 Blöcke", 5120), new("10240 Blöcke", 10240), new("51200 Blöcke", 51200), new("102400 Blöcke", 102400), new("512000 Blöcke", 512000),
         new("1024000 Blöcke", WorldConstants.DefaultWorldSize)];

    /// <summary>Regel „Lauftempo“ als Faktor: 1 = das gewöhnliche Tempo (<see cref="Physics.PlayerBody.Pace"/>).</summary>
    public static double WalkPace(WorldSettings s) => s.MoveSpeed / (double)Defaults.MoveSpeed;

    /// <summary>Die Regel zu ihrem Kennwort, deutsch oder englisch: Der Server weiß nicht, in welcher Sprache jemand tippt.</summary>
    public static WorldRule? Find(string key) => All.FirstOrDefault(r => r.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
        ?? All.FirstOrDefault(r => Phrasebook.English.Say(r.Key).Equals(key, StringComparison.OrdinalIgnoreCase)
            || Phrasebook.English.Say(r.Key, "Regel").Equals(key, StringComparison.OrdinalIgnoreCase)); // „leben“ heißt bei den Regeln „lives“, sonst „life“
}
