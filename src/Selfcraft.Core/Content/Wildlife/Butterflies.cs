using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>Wie die Flügel gemalt sind (<see cref="Content.ButterflyTextures"/>).</summary>
public enum WingPattern : byte
{
    Plain,   // einfarbig mit feinem Rand
    Dot,     // je Flügel ein Fleck
    Tips,    // farbige Flügelspitzen
    Border,  // breiter Rand mit hellen Tupfen
    Band,    // schräge Binde
    Eyes,    // Augenflecken
    Spots,   // viele Flecken
    Marbled, // gemasert
    Veined,  // dunkle Adern
    Windows, // helle Fenster
}

/// <summary>
/// Eine Schmetterlingsart: wo sie fliegt (Jahresmittel, Regen und Wald wie in Vintage Story, butterfly.json, in unserer Welt etwas weiter gefasst) und wie
/// sie aussieht: Vorder- und Hinterflügel, Zeichnung, Rand. <paramref name="Home"/>: der Lebensraum in Worten. <paramref name="Size"/>: Spannweite in Blöcken.
/// </summary>
public sealed record ButterflySpecies(string Key, string Name, string Home, double MinTemp, double MaxTemp, double MinRain, double MaxRain, double MinForest, double MaxForest,
    int Fore, int Hind, int Mark, int Rim, WingPattern Pattern, float Size)
{
    /// <summary>Fliegt nur hoch oben (Bergfalter); 0: überall.</summary>
    public int MinY { get; init; }

    /// <summary>Mit Schwänzchen an den Hinterflügeln.</summary>
    public bool Tail { get; init; }

    public bool Lives(double mean, double rain, double forest, int y) =>
        mean >= MinTemp && mean <= MaxTemp && rain >= MinRain && rain <= MaxRain && forest >= MinForest && forest <= MaxForest && y >= MinY;
}

/// <summary>Schmetterlinge und Kescher: Arten und reine Regeln. Alle Zahlen vorläufig (Claude).</summary>
public static class Butterflies
{
    /// <summary>So viele Benutzungen hält der Kescher (Vintage Story: bugnet-copper).</summary>
    public const int NetDurability = 200;

    /// <summary>So weit reicht der Kescher (Vintage Story: attackRange 2; vom Auge aus gemessen) und so lange bis zum nächsten Schlag (Sekunden).</summary>
    public const double NetReach = 2.6, NetPause = 0.6;

    /// <summary>So viele fliegen höchstens um einen Spieler.</summary>
    public const int PerPlayer = 6;

    /// <summary>Abstand (Blöcke), in dem sie erscheinen, und ab dem sie verschwinden (Vintage Story: 32).</summary>
    public const double SpawnNear = 8, SpawnFar = 24, Vanish = 40;

    /// <summary>So nah (Blöcke) scheucht sie ein gehender Spieler auf, ein schleichender erst viel näher.</summary>
    public const double Shy = 2.2, ShySneaking = 0.9;

    /// <summary>Flattertempo und Fluchttempo in Blöcken je Sekunde.</summary>
    public const double Speed = 0.8, FleeSpeed = 2.4;

    /// <summary>Unter dieser Lufttemperatur (°C) sitzen sie fest und erscheinen nicht; Falter der Kälte vertragen mehr (<see cref="Awake"/>).</summary>
    public const double AwakeFrom = 9;

    /// <summary>Hälfte der Trefferbox und ihre Höhe: etwas größer als der Falter, sonst träfe man ihn nie.</summary>
    public const double HalfWidth = 0.22, Height = 0.3;

    /// <summary>Die Reihenfolge ist die Nummer im Netz und der Gegenstand: nur hinten anhängen.</summary>
    public static readonly ButterflySpecies[] All =
    [
        // Wiesen und Heiden, mild
        new("brimstone", "Zitronenfalter", "Wiesen und Heiden", 3, 16, 0.25, 0.6, 0, 0.55, 0xF4E24A, 0xEBDA52, 0xE0862A, 0xC9B234, WingPattern.Dot, 0.34f),
        new("large_white", "Großer Kohlweißling", "Wiesen und Heiden", 3, 16, 0.25, 0.6, 0, 0.55, 0xF2F1E6, 0xEFEED8, 0x2C2A26, 0xC8C6B8, WingPattern.Tips, 0.36f),
        new("small_tortoiseshell", "Kleiner Fuchs", "Wiesen und Heiden", 3, 16, 0.25, 0.6, 0, 0.55, 0xD4601E, 0xB84E1C, 0x4E74C4, 0x241C1A, WingPattern.Border, 0.32f),
        new("small_copper", "Kleiner Feuerfalter", "Wiesen und Heiden", 3, 16, 0.25, 0.6, 0, 0.55, 0xEC7C1C, 0x7A4A28, 0x33231A, 0x4A3020, WingPattern.Spots, 0.24f),
        new("green_hairstreak", "Grüner Zipfelfalter", "Wiesen und Heiden", 3, 16, 0.25, 0.6, 0, 0.55, 0x66A640, 0x5A9838, 0xE8F0D8, 0x6E5A3A, WingPattern.Plain, 0.24f),
        // feuchter Wald, mild
        new("peacock", "Tagpfauenauge", "feuchte, lichte Wälder", 3, 16, 0.55, 0.95, 0.45, 1, 0x9E2E1C, 0x8E2A1C, 0x4C7ED4, 0x3A2A22, WingPattern.Eyes, 0.36f),
        new("red_admiral", "Admiral", "feuchte, lichte Wälder", 3, 16, 0.55, 0.95, 0.45, 1, 0x241C1A, 0x2A201C, 0xD8441E, 0x181210, WingPattern.Band, 0.36f),
        new("purple_emperor", "Großer Schillerfalter", "feuchte, lichte Wälder", 3, 16, 0.55, 0.95, 0.45, 1, 0x332C76, 0x2E2866, 0xEDEDE4, 0x18142C, WingPattern.Band, 0.42f),
        new("map_butterfly", "Landkärtchen", "feuchte, lichte Wälder", 3, 16, 0.55, 0.95, 0.45, 1, 0x44301F, 0x3C2A1C, 0xDCB98A, 0x2A1D12, WingPattern.Marbled, 0.26f),
        new("comma", "C-Falter", "feuchte, lichte Wälder", 3, 16, 0.5, 0.95, 0.2, 0.7, 0xCB741E, 0xB0621C, 0x2E1E12, 0x5A3A1E, WingPattern.Spots, 0.3f),
        new("garden_tiger", "Brauner Bär", "warme Wiesen", 9, 22, 0.35, 0.65, 0, 0.5, 0x6E4A2C, 0xD8481E, 0xEFE8D8, 0x2A2140, WingPattern.Marbled, 0.4f),
        // Berge
        new("apollo", "Apollofalter", "Gebirge", 0, 13, 0.15, 0.55, 0, 0.55, 0xEDEADD, 0xE6E2D2, 0xC4302A, 0x44403A, WingPattern.Eyes, 0.4f) { MinY = 128 },
        new("purple_edged_copper", "Lilagold-Feuerfalter", "Gebirge", 0, 13, 0.15, 0.55, 0, 0.55, 0xCA6C2A, 0xB86030, 0x9A54AC, 0x3A2A22, WingPattern.Border, 0.26f) { MinY = 122 },
        // kalt und karg
        new("orange_tip", "Aurorafalter", "kaltes, karges Land", -5, 9, 0, 0.5, 0, 0.45, 0xF4F2E8, 0xE8E8D0, 0xEE7A18, 0x9A988A, WingPattern.Tips, 0.3f),
        new("small_heath", "Kleines Wiesenvögelchen", "kaltes, karges Land", -5, 9, 0, 0.5, 0, 0.45, 0xCAA25C, 0x9A8468, 0x2A1C10, 0x7A5A38, WingPattern.Dot, 0.24f),
        new("swallowtail", "Schwalbenschwanz", "kühle Wälder und Lichtungen", -8, 8, 0.3, 0.7, 0.2, 0.75, 0xF2D64C, 0xE8CC46, 0x221C18, 0x221C18, WingPattern.Veined, 0.46f) { Tail = true },
        new("arctic_white", "Polarweißling", "Tundra und Eis", -22, -3, 0.2, 0.75, 0, 0.55, 0xEAF0F2, 0xE0E8EC, 0x8E9AA6, 0xB8C2CA, WingPattern.Veined, 0.3f),
        new("mourning_cloak", "Trauermantel", "kalte Wälder", -22, -5, 0.2, 0.75, 0.3, 1, 0x421E20, 0x3A1A1C, 0x5474C0, 0xF0DC9C, WingPattern.Border, 0.44f),
        new("milberts_tortoiseshell", "Milberts Fuchs", "kalte Wälder", -22, -5, 0.2, 0.75, 0.3, 1, 0x30201A, 0x2C1E18, 0xE8942C, 0x1A120E, WingPattern.Band, 0.3f),
        // heiß und offen
        new("monarch", "Monarchfalter", "heißes, offenes Land", 23, 38, 0.15, 0.5, 0, 0.55, 0xE2741C, 0xE8821E, 0x1A1410, 0x1A1410, WingPattern.Veined, 0.44f),
        new("blue_pansy", "Blaue Junonia", "heißes, offenes Land", 23, 38, 0.15, 0.5, 0, 0.55, 0x1E1A28, 0x2C5CC8, 0xF0E8D0, 0x3A3040, WingPattern.Eyes, 0.32f),
        new("acmon_blue", "Acmon-Bläuling", "heißes, offenes Land", 23, 38, 0.15, 0.5, 0, 0.55, 0x6A92DA, 0x5E84CC, 0xE8962E, 0x2C2C42, WingPattern.Border, 0.22f),
        new("african_clouded_yellow", "Afrikanischer Postillion", "heißes Trockenland", 27, 40, 0.15, 0.5, 0, 0.55, 0xEAA01E, 0xE89218, 0xF4E060, 0x1E160E, WingPattern.Border, 0.3f),
        new("african_map", "Afrikanischer Landkärtchenfalter", "heißes Trockenland", 27, 45, 0, 0.25, 0, 0.35, 0xF0EBDD, 0xE8E2D0, 0x44362A, 0x8A5A30, WingPattern.Marbled, 0.34f),
        // Regenwald
        new("blue_morpho", "Blauer Morphofalter", "Regenwald", 22, 36, 0.7, 1, 0.55, 1, 0x1E7CE0, 0x1C6CD0, 0x8CD2F8, 0x141210, WingPattern.Border, 0.5f),
        new("goliath_birdwing", "Goliath-Vogelschwingenfalter", "Regenwald", 22, 36, 0.7, 1, 0.55, 1, 0x1C1A16, 0xE8D040, 0x4CC85A, 0x141210, WingPattern.Band, 0.62f),
        new("atlas_moth", "Atlasspinner", "Regenwald", 22, 36, 0.7, 1, 0.55, 1, 0xA85A30, 0x9A4A2C, 0xEADCBC, 0xC8A070, WingPattern.Windows, 0.62f),
        new("emerald_swallowtail", "Smaragd-Schwalbenschwanz", "Regenwald", 22, 36, 0.7, 1, 0.55, 1, 0x1C1E1A, 0x181A18, 0x32D284, 0x101210, WingPattern.Band, 0.44f) { Tail = true },
        new("madagascan_sunset", "Madagaskar-Sonnenfalter", "Regenwald", 22, 36, 0.7, 1, 0.55, 1, 0x17151B, 0xE05028, 0x3CCA90, 0xE8E4F0, WingPattern.Band, 0.42f) { Tail = true },
        new("chestnut_tiger", "Kastanientiger", "Regenwald", 22, 36, 0.6, 0.95, 0.55, 1, 0x241A18, 0x8A3A1E, 0xA8D8E4, 0x1A100E, WingPattern.Windows, 0.42f),
        new("golden_birdwing", "Goldener Vogelschwingenfalter", "Regenwald", 22, 36, 0.6, 0.95, 0.55, 1, 0x1C1810, 0xF2C228, 0xD8D0B0, 0x1C1810, WingPattern.Border, 0.56f),
        new("scarlet_mormon", "Scharlach-Mormon", "Regenwald", 22, 36, 0.7, 1, 0.55, 1, 0x1A1416, 0x1E1618, 0xD8303A, 0x0E0A0C, WingPattern.Spots, 0.48f) { Tail = true },
    ];

    public static ushort ItemOf(int species) => (ushort)(ItemIds.Butterfly0 + species);

    public static int? SpeciesOf(ushort item) => item >= ItemIds.Butterfly0 && item < ItemIds.Butterfly0 + All.Length ? item - ItemIds.Butterfly0 : null;

    /// <summary>Fliegt bei diesem Wetter: warm genug (Falter der Kälte schon eher), bei Tag und ohne Regen.</summary>
    public static bool Awake(ButterflySpecies s, double air, double daylight, double precipitation) =>
        daylight > 0.5 && precipitation <= 0 && air >= System.Math.Min(AwakeFrom, s.MaxTemp - 6);

    /// <summary>Eine Art für diese Stelle, gleich häufig unter denen, die hier leben und gerade fliegen; null, wenn keine.</summary>
    public static int? Pick(double mean, double rain, double forest, int y, double air, double daylight, double precipitation, double roll)
    {
        var here = new System.Collections.Generic.List<int>();
        for (int i = 0; i < All.Length; i++)
            if (All[i].Lives(mean, rain, forest, y) && Awake(All[i], air, daylight, precipitation)) here.Add(i);
        return here.Count == 0 ? null : here[System.Math.Min((int)(roll * here.Count), here.Count - 1)];
    }

    /// <summary>Unter diesen Blumen und Gräsern erscheinen sie (Vintage Story: in Blumen und hohem Gras).</summary>
    public static bool Feeds(ushort block) => block == World.BlockIds.TallGrass || Bees.IsFlower(block);
}
