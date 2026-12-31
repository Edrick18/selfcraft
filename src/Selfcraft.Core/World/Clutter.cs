using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Zierat aus den Ruinen (<see cref="Clutter"/>): 34000–35999, je Stück acht Kennungen. Neues nur hinten anfügen.</summary>
    public const ushort ClutterFrom = 34000, ClutterEnd = 36000;
}

/// <summary>Zu welcher Sorte ein Stück Zierat gehört; im Nachschlagewerk steht je Sorte eine Seite.</summary>
public enum ClutterGroup : byte { Market, Light, Furniture, Storage, Scholar, Workshop, Monument, Rubble, Bones, Shore, Machine, Household, Wares, Depths }

/// <summary>Wo ein Stück in einer Ruine zu liegen kommt.</summary>
public enum ClutterSpot : byte
{
    Floor,
    /// <summary>Hängt an der Wand, über dem Boden.</summary>
    Wall,
    /// <summary>Lehnt am Boden gegen eine Wand.</summary>
    Lean,
    /// <summary>Hängt an der Decke.</summary>
    Hang,
}

/// <summary>Woraus es ist: danach richten sich Härte und Werkzeug.</summary>
public enum ClutterStuff : byte { Wood, Stone, Metal, Ceramic, Cloth, Paper, Bone, Glass }

/// <summary>Eine Flamme eines Stücks, in Pixeln bei Blickrichtung 0.</summary>
public readonly record struct ClutterFlame(float X, float Y, float Z, float Width = 1.5f, float Height = 2.6f);

/// <summary>Ein Stück Zierat. <paramref name="Boxes"/>: was man davon anfasst, bei festen Stücken auch, woran man stößt (Blickrichtung 0).</summary>
public sealed record ClutterPiece(string Key, string Name, ClutterGroup Group, ClutterSpot Spot, ClutterStuff Stuff, bool Solid, GateBox[] Boxes)
{
    /// <summary>Die früheste Epoche der Ruinen, in denen es liegt.</summary>
    public Epoch Since { get; init; }

    /// <summary>Licht, wenn es wiederhergestellt ist; in den Ruinen sind die Lampen aus.</summary>
    public byte Light { get; init; }

    public ClutterFlame[] Flames { get; init; } = [];

    /// <summary>Wo man es findet; die älteren Stücke liegen in jeder Ruine.</summary>
    public ClutterPlace In { get; init; } = ClutterPlace.Ruins;

    /// <summary>Wie weit es über seine Zelle hinausragt.</summary>
    public ClutterReach Over { get; init; }
}

/// <summary>
/// Ruinen-Zierat (Vintage Story: <c>clutter</c>): Marktstände, Lampen, Möbel, Kisten, Bücher, Werkstattkram, Statuen und Schutt. Man findet ihn in
/// Ruinen und bei Händlern, herstellen kann man ihn nicht. Was man findet, ist morsch: Beim Abbauen zerfällt es. Erst mit Pechleim aus dem Kochtopf
/// wiederhergestellt lässt es sich abbauen und woanders aufstellen.
///
/// Je Stück acht Kennungen: zuerst morsch (vier Blickrichtungen), dann wiederhergestellt (vier). Der Gegenstand ist die wiederhergestellte erste
/// Blickrichtung. Modelle: Models.Clutter.cs, Kacheln: TextureAtlas.Clutter.cs. Die Stücke ab Stelle 120 stehen in Clutter.Finds.cs, die letzten in Clutter.Depths.cs.
/// </summary>
public static partial class Clutter
{
    public const int PerPiece = 8;

    private static GateBox B(int x0, int y0, int z0, int x1, int y1, int z1) => new((byte)x0, (byte)y0, (byte)z0, (byte)x1, (byte)y1, (byte)z1);

    private static ClutterPiece Solid(string key, string name, ClutterGroup g, ClutterStuff stuff, Epoch since, ClutterSpot spot, params GateBox[] boxes) =>
        new(key, name, g, spot, stuff, true, boxes) { Since = since };

    private static ClutterPiece Small(string key, string name, ClutterGroup g, ClutterStuff stuff, Epoch since, ClutterSpot spot, params GateBox[] boxes) =>
        new(key, name, g, spot, stuff, false, boxes) { Since = since };

    private const ClutterGroup Mk = ClutterGroup.Market, Li = ClutterGroup.Light, Fu = ClutterGroup.Furniture, St = ClutterGroup.Storage,
        Sc = ClutterGroup.Scholar, Wo = ClutterGroup.Workshop, Mo = ClutterGroup.Monument, Ru = ClutterGroup.Rubble;

    private const ClutterStuff Wd = ClutterStuff.Wood, Sn = ClutterStuff.Stone, Me = ClutterStuff.Metal, Ce = ClutterStuff.Ceramic, Cl = ClutterStuff.Cloth,
        Pa = ClutterStuff.Paper;

    private const ClutterSpot Fl = ClutterSpot.Floor, Wa = ClutterSpot.Wall, Le = ClutterSpot.Lean, Ha = ClutterSpot.Hang;

    private const Epoch E0 = Epoch.Stone, E1 = Epoch.Copper, E2 = Epoch.Bronze, E3 = Epoch.Iron, E4 = Epoch.Mechanics, E5 = Epoch.Industry;

    /// <summary>Alle Stücke. Die Stelle in der Liste steckt in der Kennung: nur hinten anfügen.</summary>
    public static readonly ClutterPiece[] All =
    [
        // ---------------- Markt ----------------
        Solid("stall_counter", "Alte Marktstandtheke", Mk, Wd, E2, Fl, B(0, 0, 3, 16, 13, 13)),
        Solid("stall_counter_cloth", "Marktstandtheke mit Tuch", Mk, Wd, E3, Fl, B(0, 0, 3, 16, 13, 13)),
        Solid("goods_table", "Alter Warentisch", Mk, Wd, E2, Fl, B(0, 0, 2, 16, 11, 14)),
        Solid("vegetable_stand", "Verlassener Gemüsestand", Mk, Wd, E2, Fl, B(0, 0, 2, 16, 11, 14)),
        Solid("pottery_stand", "Töpferstand", Mk, Wd, E2, Fl, B(1, 0, 3, 15, 14, 13)),
        Solid("awning_red", "Vordach, rot gestreift", Mk, Cl, E3, Wa, B(0, 11, 0, 16, 16, 16)),
        Solid("awning_blue", "Vordach, blau gestreift", Mk, Cl, E3, Wa, B(0, 11, 0, 16, 16, 16)),
        Solid("awning_canvas", "Vordach aus Leinen", Mk, Cl, E2, Wa, B(0, 11, 0, 16, 16, 16)),
        Solid("awning_pelt", "Vordach aus Fellen", Mk, Cl, E1, Wa, B(0, 11, 0, 16, 16, 16)),
        Solid("awning_wood", "Vordach aus Brettern", Mk, Wd, E2, Wa, B(0, 11, 0, 16, 16, 16)),
        Solid("stall_post", "Standpfosten mit Korb", Mk, Wd, E1, Fl, B(6, 0, 6, 10, 16, 10)),
        Small("stall_sign", "Verwittertes Händlerschild", Mk, Wd, E2, Wa, B(2, 3, 0, 14, 15, 3)),
        Small("market_scale", "Alte Marktwaage", Mk, Me, E3, Fl, B(1, 0, 5, 15, 13, 11)),
        // ---------------- Licht ----------------
        Small("lantern_rusty", "Rostige Laterne", Li, Me, E3, Fl, B(4, 0, 4, 12, 12, 12)) with { Light = 10, Flames = [new(8, 4.6f, 8)] },
        Small("lantern_hanging", "Alte Hängelaterne", Li, Me, E3, Ha, B(5, 4, 5, 11, 16, 11)) with { Light = 12, Flames = [new(8, 8.6f, 8)] },
        Small("lantern_wall", "Alte Wandlaterne", Li, Me, E3, Wa, B(4, 4, 0, 12, 15, 10)) with { Light = 12, Flames = [new(8, 8.6f, 6)] },
        Small("chandelier", "Eiserner Kronleuchter", Li, Me, E3, Ha, B(1, 4, 1, 15, 16, 15)) with
        {
            Light = 14, Flames = [new(13.5f, 10.4f, 8), new(10.75f, 10.4f, 12.8f), new(5.25f, 10.4f, 12.8f), new(2.5f, 10.4f, 8), new(5.25f, 10.4f, 3.2f), new(10.75f, 10.4f, 3.2f)],
        },
        Small("chandelier_broken", "Herabgestürzter Kronleuchter", Li, Me, E3, Fl, B(1, 0, 1, 15, 5, 15)),
        Small("candelabra", "Kerzenleuchter", Li, Me, E3, Fl, B(3, 0, 6, 13, 13, 10)) with { Light = 11, Flames = [new(4, 11.8f, 8), new(8, 13.8f, 8), new(12, 11.8f, 8)] },
        Small("candlestick_tall", "Alter Standleuchter", Li, Me, E3, Fl, B(5, 0, 5, 11, 16, 11)) with { Light = 11, Flames = [new(8, 16.4f, 8, 1.6f, 3)] },
        Small("candle_stubs", "Kerzenstummel", Li, Cl, E1, Fl, B(3, 0, 3, 13, 7, 13)) with
        {
            Light = 9, Flames = [new(5.5f, 6.6f, 6), new(9.5f, 4.8f, 5.5f), new(8, 3.6f, 10), new(11, 5.6f, 9.5f)],
        },
        Solid("brazier", "Alte Feuerschale", Li, Me, E2, Fl, B(2, 0, 2, 14, 11, 14)) with { Light = 13, Flames = [new(8, 9.5f, 8, 9, 8)] },
        Solid("brazier_cold", "Erkaltete Feuerschale", Li, Me, E2, Fl, B(2, 0, 2, 14, 11, 14)),
        Small("censer", "Räuchergefäß", Li, Me, E3, Ha, B(5, 4, 5, 11, 16, 11)) with { Light = 5 },
        Small("clay_lamp", "Alte Öllampe aus Ton", Li, Ce, E0, Fl, B(3, 0, 5, 14, 5, 11)) with { Light = 8, Flames = [new(12.6f, 4.4f, 8)] },
        Small("firepit_cold", "Erloschene Feuerstelle", Li, Sn, E0, Fl, B(1, 0, 1, 15, 4, 15)),
        // ---------------- Möbel ----------------
        Solid("table_long", "Alter Langtisch", Fu, Wd, E2, Fl, B(0, 0, 2, 16, 14, 14)),
        Solid("table_cloth_red", "Langtisch mit rotem Läufer", Fu, Wd, E3, Fl, B(0, 0, 2, 16, 14, 14)),
        Solid("table_cloth_blue", "Langtisch mit blauem Läufer", Fu, Wd, E3, Fl, B(0, 0, 2, 16, 14, 14)),
        Solid("table_tavern", "Alter Schanktisch", Fu, Wd, E2, Fl, B(1, 0, 1, 15, 13, 15)),
        Solid("table_noble", "Herrschaftstisch", Fu, Wd, E3, Fl, B(0, 0, 1, 16, 14, 15)),
        Solid("table_broken", "Zerbrochener Tisch", Fu, Wd, E1, Fl, B(0, 0, 2, 16, 10, 14)),
        Solid("chair_old", "Alter Stuhl", Fu, Wd, E2, Fl, B(4, 0, 4, 12, 9, 12), B(4, 9, 4, 12, 16, 6)),
        Solid("chair_highback", "Alter Lehnstuhl", Fu, Wd, E3, Fl, B(3, 0, 3, 13, 10, 13), B(3, 10, 3, 13, 16, 6)),
        Small("chair_broken", "Umgekippter Stuhl", Fu, Wd, E2, Fl, B(2, 0, 2, 14, 9, 14)),
        Solid("bench_long", "Alte Sitzbank", Fu, Wd, E1, Fl, B(0, 0, 4, 16, 9, 12)),
        Solid("stool", "Wackliger Hocker", Fu, Wd, E0, Fl, B(4, 0, 4, 12, 9, 12)),
        Solid("bed_canopy", "Altes Himmelbett", Fu, Wd, E3, Fl, B(0, 0, 0, 16, 7, 16), B(0, 7, 0, 16, 15, 2), B(0, 14, 0, 16, 16, 16)),
        Solid("bed_straw", "Altes Strohlager", Fu, Cl, E0, Fl, B(1, 0, 0, 15, 4, 16)),
        Solid("bed_iron", "Rostiges Eisenbett", Fu, Me, E4, Fl, B(1, 0, 0, 15, 7, 16), B(1, 7, 0, 15, 13, 2)),
        Solid("bed_ruined", "Verfallenes Bett", Fu, Wd, E2, Fl, B(1, 0, 0, 15, 6, 16)),
        Solid("cradle", "Alte Wiege", Fu, Wd, E2, Fl, B(3, 0, 2, 13, 9, 14)),
        Small("mattress", "Alte Matratze", Fu, Cl, E0, Fl, B(1, 0, 0, 15, 3, 16)),
        Solid("cupboard", "Alter Küchenschrank", Fu, Wd, E3, Fl, B(1, 0, 0, 15, 16, 8)),
        Solid("wardrobe", "Alter Kleiderschrank", Fu, Wd, E3, Fl, B(1, 0, 0, 15, 16, 10)),
        Solid("coatrack", "Kleiderständer", Fu, Wd, E3, Fl, B(5, 0, 5, 11, 16, 11)),
        Small("shelf_empty", "Leeres Wandregal", Fu, Wd, E2, Wa, B(0, 4, 0, 16, 13, 5)),
        Small("shelf_jars", "Wandregal mit Krügen", Fu, Wd, E2, Wa, B(0, 2, 0, 16, 16, 5)),
        // ---------------- Kisten, Fässer, Töpfe ----------------
        Solid("crate_small", "Kleine alte Kiste", St, Wd, E2, Fl, B(3, 0, 3, 13, 10, 13)),
        Solid("crate_stack", "Gestapelte Kisten", St, Wd, E2, Fl, B(1, 0, 2, 15, 9, 14), B(4, 9, 3, 13, 16, 12)),
        Solid("crate_broken", "Zerborstene Kiste", St, Wd, E1, Fl, B(2, 0, 2, 14, 7, 14)),
        Solid("crate_pots", "Kiste voller Töpfe", St, Wd, E2, Fl, B(2, 0, 2, 14, 12, 14)),
        Solid("crate_junk", "Kiste voll Kram", St, Wd, E2, Fl, B(1, 0, 2, 15, 12, 14)),
        Solid("barrel_big", "Großes Lagerfass", St, Wd, E3, Fl, B(1, 0, 1, 15, 16, 15)),
        Solid("barrel_tapped", "Altes Zapffass", St, Wd, E3, Fl, B(1, 0, 2, 15, 14, 15)),
        Solid("barrel_metal", "Rostige Eisentonne", St, Me, E5, Fl, B(3, 0, 3, 13, 15, 13)),
        Small("bucket_old", "Alter Eimer", St, Wd, E1, Fl, B(4, 0, 4, 12, 9, 12)),
        Solid("trough_old", "Morscher Trog", St, Wd, E0, Fl, B(0, 0, 4, 16, 6, 12)),
        Solid("sack_pile", "Alter Sackstapel", St, Cl, E2, Fl, B(0, 0, 2, 16, 11, 14)),
        Solid("sack", "Verschnürter Sack", St, Cl, E1, Fl, B(4, 0, 4, 12, 12, 12)),
        Solid("amphora", "Amphore", St, Ce, E2, Fl, B(4, 0, 4, 12, 16, 12)),
        Small("jug_tall", "Hoher Krug", St, Ce, E0, Fl, B(5, 0, 5, 12, 12, 11)),
        Solid("vase_painted", "Bemalte Vase", St, Ce, E2, Fl, B(4, 0, 4, 12, 14, 12)),
        Solid("pots_stacked", "Gestapelte Tontöpfe", St, Ce, E0, Fl, B(2, 0, 2, 14, 13, 14)),
        Small("pot_shards", "Scherbenhaufen", St, Ce, E0, Fl, B(2, 0, 2, 14, 3, 14)),
        Solid("cauldron_empty", "Leerer Kessel", St, Me, E2, Fl, B(2, 0, 2, 14, 12, 14)),
        Small("samovar", "Alter Samowar", St, Me, E4, Fl, B(4, 0, 4, 12, 15, 12)),
        Small("jars", "Verstaubte Vorratsgläser", St, Ce, E3, Fl, B(2, 0, 3, 14, 10, 13)),
        // ---------------- Gelehrtenkram ----------------
        Small("books_pile", "Bücherhaufen", Sc, Pa, E3, Fl, B(2, 0, 2, 14, 7, 14)),
        Small("books_stack", "Bücherstapel", Sc, Pa, E3, Fl, B(3, 0, 4, 13, 12, 12)),
        Small("books_row", "Reihe alter Bücher", Sc, Pa, E3, Fl, B(1, 0, 5, 15, 9, 11)),
        Small("book_open", "Aufgeschlagenes Buch", Sc, Pa, E3, Fl, B(2, 0, 4, 14, 3, 12)),
        Solid("lectern_book", "Stehpult mit Folianten", Sc, Wd, E3, Fl, B(3, 0, 3, 13, 16, 13)),
        Solid("lectern", "Leeres Stehpult", Sc, Wd, E3, Fl, B(3, 0, 3, 13, 15, 13)),
        Small("scrolls", "Schriftrollen", Sc, Pa, E2, Fl, B(2, 0, 3, 14, 6, 13)),
        Small("tablet_clay", "Beschriebene Tontafeln", Sc, Ce, E1, Fl, B(2, 0, 3, 14, 6, 13)),
        Small("tablet_stone", "Steintafel mit Zeichen", Sc, Sn, E0, Le, B(2, 0, 0, 14, 15, 6)),
        Solid("globe", "Alter Globus", Sc, Wd, E4, Fl, B(3, 0, 3, 13, 15, 13)),
        Solid("armillary", "Armillarsphäre", Sc, Me, E4, Fl, B(3, 0, 3, 13, 15, 13)),
        Small("astrolabe", "Astrolabium", Sc, Me, E3, Fl, B(4, 0, 5, 12, 12, 11)),
        Small("abacus", "Rechenbrett", Sc, Wd, E2, Fl, B(2, 0, 6, 14, 9, 10)),
        Small("music_box", "Alte Spieldose", Sc, Wd, E4, Fl, B(4, 0, 4, 12, 10, 12)),
        Small("flasks", "Glaskolben", Sc, Ce, E4, Fl, B(2, 0, 4, 14, 11, 12)),
        Solid("drafting_table", "Alter Zeichentisch", Sc, Wd, E4, Fl, B(1, 0, 2, 15, 15, 14)),
        Small("alidade", "Peilscheibe", Sc, Me, E4, Fl, B(2, 0, 2, 14, 4, 14)),
        // ---------------- Werkstatt ----------------
        Solid("anvil_broken", "Zersprungener Amboss", Wo, Me, E3, Fl, B(2, 0, 3, 14, 11, 13)),
        Solid("vise", "Rostiger Schraubstock", Wo, Me, E4, Fl, B(3, 0, 3, 13, 13, 13)),
        Solid("bellows_old", "Zerschlissener Blasebalg", Wo, Wd, E2, Fl, B(1, 0, 3, 16, 9, 13)),
        Solid("grindstone", "Alter Schleifstein", Wo, Sn, E3, Fl, B(2, 0, 3, 14, 14, 13)),
        Small("toolrack", "Werkzeugbrett", Wo, Wd, E2, Wa, B(0, 2, 0, 16, 15, 3)),
        Small("tool_pile", "Rostige Werkzeuge", Wo, Me, E1, Fl, B(1, 0, 1, 15, 4, 15)),
        Small("carpentry_tools", "Schreinerzeug", Wo, Wd, E2, Fl, B(1, 0, 2, 15, 6, 14)),
        Small("wheel_spoked", "Altes Speichenrad", Wo, Wd, E2, Le, B(0, 0, 0, 16, 16, 6)),
        Small("wheel_solid", "Altes Scheibenrad", Wo, Wd, E1, Le, B(1, 0, 0, 15, 14, 6)),
        Small("rope_coil", "Aufgerolltes Seil", Wo, Cl, E0, Fl, B(3, 0, 3, 13, 5, 13)),
        Small("pulley", "Alter Flaschenzug", Wo, Wd, E3, Ha, B(5, 2, 5, 11, 16, 11)),
        Small("ladder_old", "Angelehnte Leiter", Wo, Wd, E1, Le, B(3, 0, 0, 13, 16, 8)),
        Small("scrap_pile", "Alteisenhaufen", Wo, Me, E3, Fl, B(1, 0, 1, 15, 7, 15)),
        Solid("bloomery_ruined", "Geborstener Rennofen", Wo, Sn, E3, Fl, B(1, 0, 1, 15, 13, 15)),
        // ---------------- Ketten, Statuen, Gräber ----------------
        Small("chain_hanging", "Rostige Hängekette", Mo, Me, E3, Ha, B(6, 0, 6, 10, 16, 10)),
        Small("manacles", "Wandfesseln", Mo, Me, E3, Wa, B(2, 1, 0, 14, 13, 4)),
        Small("chain_pile", "Kettenhaufen", Mo, Me, E3, Fl, B(2, 0, 2, 14, 3, 14)),
        Solid("pillory", "Alter Pranger", Mo, Wd, E3, Fl, B(0, 0, 6, 16, 15, 10)),
        Solid("iron_fence", "Schmiedeeisernes Gitter", Mo, Me, E3, Fl, B(0, 0, 7, 16, 15, 9)),
        Solid("statue", "Steinerne Statue", Mo, Sn, E2, Fl, B(3, 0, 3, 13, 16, 13)),
        Solid("bust", "Büste auf Sockel", Mo, Sn, E3, Fl, B(4, 0, 4, 12, 16, 12)),
        Solid("statue_broken", "Zerschlagene Statue", Mo, Sn, E2, Fl, B(2, 0, 2, 14, 9, 14)),
        Solid("grave_round", "Runder Grabstein", Mo, Sn, E2, Fl, B(2, 0, 5, 14, 14, 10)),
        Solid("grave_cross", "Verwittertes Grabkreuz", Mo, Sn, E3, Fl, B(3, 0, 6, 13, 16, 10)),
        Solid("grave_broken", "Zerbrochener Grabstein", Mo, Sn, E1, Fl, B(2, 0, 4, 14, 7, 12)),
        Solid("coffin", "Alter Sarg", Mo, Wd, E3, Fl, B(3, 0, 0, 13, 7, 16)),
        Small("skeleton", "Alte Gebeine", Mo, Sn, E0, Fl, B(1, 0, 1, 15, 4, 15)),
        Solid("bell", "Gesprungene Glocke", Mo, Me, E3, Fl, B(3, 0, 3, 13, 13, 13)),
        // ---------------- Schutt ----------------
        Small("rubble_stone", "Steinschutt", Ru, Sn, E0, Fl, B(0, 0, 0, 16, 5, 16)),
        Small("rubble_brick", "Ziegelschutt", Ru, Ce, E3, Fl, B(1, 0, 1, 15, 5, 15)),
        Small("rubble_wood", "Holzsplitter", Ru, Wd, E0, Fl, B(0, 0, 1, 16, 5, 15)),
        Small("rubble_mixed", "Trümmerschutt", Ru, Sn, E2, Fl, B(0, 0, 0, 16, 6, 16)),
        Small("cloth_pile", "Lumpenhaufen", Ru, Cl, E0, Fl, B(2, 0, 2, 14, 5, 14)),
        Small("bone_pile", "Knochenhaufen", Ru, Sn, E0, Fl, B(2, 0, 2, 14, 6, 14)),
        Small("trash", "Unrat", Ru, Cl, E0, Fl, B(1, 0, 1, 15, 4, 15)),
        .. Finds(),
        .. Depths(),
    ];

    // ---------------- Kennungen ----------------

    public static int Count => All.Length;

    public static bool Is(ushort id) => id >= BlockIds.ClutterFrom && id < BlockIds.ClutterFrom + FirstCount * PerPiece
        || id >= BlockIds.ClutterMoreFrom && id < BlockIds.ClutterMoreFrom + (DepthFirst - FirstCount) * PerPiece
        || id >= BlockIds.ClutterDepthFrom && id < BlockIds.ClutterDepthFrom + DepthCount * PerPiece;

    /// <summary>Fortlaufend über alle Bereiche: Stelle des Stücks mal acht und sein Zustand.</summary>
    private static int Offset(ushort id) => id >= BlockIds.ClutterMoreFrom ? id - BlockIds.ClutterMoreFrom + FirstCount * PerPiece
        : id >= BlockIds.ClutterDepthFrom ? id - BlockIds.ClutterDepthFrom + DepthFirst * PerPiece : id - BlockIds.ClutterFrom;

    /// <summary>Erste Kennung des Stücks an dieser Stelle.</summary>
    private static int First(int index) => index < FirstCount ? BlockIds.ClutterFrom + index * PerPiece
        : index >= DepthFirst ? BlockIds.ClutterDepthFrom + (index - DepthFirst) * PerPiece : BlockIds.ClutterMoreFrom + (index - FirstCount) * PerPiece;

    /// <summary>Stelle des Stücks in <see cref="All"/>.</summary>
    public static int IndexOf(ushort id) => Offset(id) / PerPiece;

    public static ClutterPiece? PieceOf(ushort id) => Is(id) ? All[IndexOf(id)] : null;

    /// <summary>Blickrichtung (0 Norden, wie <see cref="Facings"/>).</summary>
    public static int FacingOf(ushort id) => Is(id) ? Offset(id) % 4 : 0;

    /// <summary>Mit Pechleim wiederhergestellt (oder selbst aufgestellt)? Nur dann lässt es sich abbauen und mitnehmen.</summary>
    public static bool IsRepaired(ushort id) => Is(id) && Offset(id) % PerPiece >= 4;

    /// <summary>Morsch: so steht es in den Ruinen.</summary>
    public static bool IsBrittle(ushort id) => Is(id) && !IsRepaired(id);

    public static ushort Make(int index, bool repaired, int facing = 0) => (ushort)(First(index) + (repaired ? 4 : 0) + (facing & 3));

    /// <summary>Stelle des Stücks mit diesem Kennwort.</summary>
    public static int Find(string key) => Array.FindIndex(All, p => p.Key == key);

    /// <summary>Der Gegenstand zum Stück.</summary>
    public static ushort Item(string key) => Make(Find(key), true);

    public static ushort ItemOf(ushort id) => Is(id) ? Make(IndexOf(id), true) : id;

    /// <summary>Erste Blickrichtung im selben Zustand.</summary>
    public static ushort Base(ushort id) => (ushort)(id - FacingOf(id));

    /// <summary>
    /// An eine Wandseite gesetzt kehrt ein Wandstück ihr den Rücken: die Blickrichtung zur angeklickten Seite (0 +X, 1 −X, 4 +Z, 5 −Z, wie beim
    /// Setzen); null für Boden und Decke.
    /// </summary>
    public static int? FacingFromFace(int face) => face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => null };

    public static ushort Turned(ushort id, int step) => Is(id) ? Make(IndexOf(id), IsRepaired(id), FacingOf(id) + step) : id;

    public static ushort Repaired(ushort id) => Is(id) ? Make(IndexOf(id), true, FacingOf(id)) : id;

    /// <summary>Alle Gegenstände, je Stück einer.</summary>
    public static IEnumerable<ushort> Items => Enumerable.Range(0, All.Length).Select(i => Make(i, true));

    // ---------------- Beim Abbauen ----------------

    /// <summary>Wiederhergestellt kommt das Stück mit, morsch zerfällt es zu nichts.</summary>
    public static List<ItemStack> Drops(ushort id) => IsRepaired(id) ? [new ItemStack(ItemOf(id), 1)] : [];

    // ---------------- Nachschlagewerk ----------------

    private static readonly string[] GroupNames =
    [
        "Zierat: Markt", "Zierat: Lampen und Leuchter", "Zierat: Möbel", "Zierat: Kisten und Töpfe", "Zierat: Gelehrtenkram", "Zierat: Werkstatt",
        "Zierat: Ketten, Statuen, Gräber", "Zierat: Schutt", "Zierat: Gerippe und Knochen", "Zierat: Strandgut und Wracks", "Zierat: Tanks, Rohre, Kessel",
        "Zierat: Kleider, Geschirr, Spielzeug", "Zierat: Händlerauslagen",
        "Zierat: Grube, Gruft, Keller",
    ];

    public static string GroupName(ClutterGroup g) => GroupNames[(int)g];

    /// <summary>Die Gegenstände einer Sorte.</summary>
    public static ushort[] Members(ClutterGroup g) => [.. Enumerable.Range(0, All.Length).Where(i => All[i].Group == g).Select(i => Make(i, true))];

    /// <summary>Der Gegenstand, unter dem die Sorte in der Liste steht.</summary>
    public static ushort EntryOf(ushort id) => Is(id) ? Members(All[IndexOf(id)].Group)[0] : id;

    // ---------------- Körper ----------------

    public static float Hardness(ClutterStuff s) => s switch
    {
        ClutterStuff.Wood => 1f,
        ClutterStuff.Stone => 1.6f,
        ClutterStuff.Metal => 1.4f,
        ClutterStuff.Ceramic => 0.5f,
        ClutterStuff.Cloth => 0.4f,
        ClutterStuff.Bone => 0.6f,
        ClutterStuff.Glass => 0.4f,
        _ => 0.3f,
    };

    public static BlockMaterial Material(ClutterStuff s) => s switch
    {
        ClutterStuff.Wood => BlockMaterial.Wood,
        ClutterStuff.Stone or ClutterStuff.Metal or ClutterStuff.Ceramic or ClutterStuff.Glass => BlockMaterial.Stone,
        _ => BlockMaterial.None,
    };

    /// <summary>Fest: Man stößt daran (<see cref="Bodies"/>). Sonst geht man hindurch.</summary>
    public static bool HasBody(ushort id) => Is(id) && All[IndexOf(id)].Solid;

    private static readonly GateBox[]?[] Framed = new GateBox[]?[MostPieces * PerPiece];

    /// <summary>Die Kästen des Stücks, mit seiner Blickrichtung gedreht.</summary>
    public static IReadOnlyList<GateBox> Boxes(ushort id) =>
        Framed[Offset(id)] ??= [.. All[IndexOf(id)].Boxes.Select(b => Turn(b, FacingOf(id)))];

    /// <summary>Ein Kasten, um Viertel im Uhrzeigersinn um die Blockmitte gedreht (Norden wird Osten).</summary>
    public static GateBox Turn(GateBox b, int turns)
    {
        for (int i = turns & 3; i > 0; i--) b = new((byte)(16 - b.Z1), b.Y0, b.X0, (byte)(16 - b.Z0), b.Y1, b.X1);
        return b;
    }

    /// <summary>Ein Punkt in Pixeln, ebenso gedreht.</summary>
    public static (float X, float Z) Turn(float x, float z, int turns)
    {
        for (int i = turns & 3; i > 0; i--) (x, z) = (16 - z, x);
        return (x, z);
    }

    // ---------------- Kacheln ----------------

    /// <summary>
    /// Kacheln ab <see cref="BlockRegistry.TileClutter0"/>: altes Eichenholz, Hirnholz, helles und dunkles Holz, Eisen, Rost, Messing, Gold, Kupfer mit Grünspan,
    /// Ton, Glasur, bemalter Ton, Stein, gemeißelter Stein, Tontafel, rotes und blaues Tuch, Leinen, rot und blau gestreift, Stroh, Fell, Leder, Buchrücken,
    /// Pergament, Knochen, Seil, Glas, leuchtendes Glas, Globus, Bruchstein, Ziegel, Asche, Glut, Grünzeug, Früchte.
    /// </summary>
    public const int TileOak = 0, TileButt = 1, TilePale = 2, TileDark = 3, TileIron = 4, TileRust = 5, TileBrass = 6, TileGold = 7, TileCopper = 8, TileTerra = 9,
        TileGlaze = 10, TilePainted = 11, TileStone = 12, TileCarved = 13, TileSlab = 14, TileRed = 15, TileBlue = 16, TileCanvas = 17, TileStripeRed = 18,
        TileStripeBlue = 19, TileStraw = 20, TileFur = 21, TileLeather = 22, TileSpines = 23, TilePaper = 24, TileBone = 25, TileRope = 26, TileGlass = 27,
        TileGlow = 28, TileGlobe = 29, TileRubble = 30, TileBrick = 31, TileAsh = 32, TileEmber = 33, TileGreens = 34, TileFruit = 35, TileCount = 36;

    public static int Tile(int k) => k >= FindTile0 ? k == TileClear ? Glazing.Tile(Glazing.TileClear) : BlockRegistry.TileFinds0 + k - FindTile0 : BlockRegistry.TileClutter0 + k;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileClutter0 && tile < BlockRegistry.TileClutter0 + TileCount;

    /// <summary>Glut und erleuchtetes Glas leuchten.</summary>
    public static bool IsGlowTile(int tile) => IsTile(tile) && tile - BlockRegistry.TileClutter0 is TileGlow or TileEmber;
}

public static partial class BlockRegistry
{
    /// <summary>Der Zierat in der Reihenfolge seiner Kennungen: je Stück morsch und wiederhergestellt, je vier Blickrichtungen.</summary>
    private static IEnumerable<BlockDef> ClutterBlocks(int from, int to)
    {
        for (int i = from; i < to; i++)
        for (int k = 0; k < Clutter.PerPiece; k++)
        {
            var piece = Clutter.All[i];
            bool repaired = k >= 4;
            ushort id = Clutter.Make(i, repaired, k);
            var frame = piece.Boxes.Select(b => Clutter.Turn(b, k % 4)).ToList();
            int tile = Clutter.Tile(piece.Stuff switch
            {
                ClutterStuff.Stone => Clutter.TileStone,
                ClutterStuff.Metal => Clutter.TileIron,
                ClutterStuff.Ceramic => Clutter.TileTerra,
                ClutterStuff.Cloth => Clutter.TileCanvas,
                ClutterStuff.Paper => Clutter.TilePaper,
                ClutterStuff.Bone => Clutter.TileBone,
                ClutterStuff.Glass => Clutter.TileGlass,
                _ => Clutter.TileOak,
            });
            string key = k == 4 ? $"clutter_{piece.Key}" : $"clutter_{piece.Key}_{(repaired ? 1 : 0)}{k % 4}";
            yield return new BlockDef(id, key, piece.Name, RenderKind.Model, piece.Solid, Clutter.Hardness(piece.Stuff), BlockIds.Air, tile, tile, tile)
            {
                Material = Clutter.Material(piece.Stuff),
                LightEmission = repaired ? piece.Light : (byte)0,
                Box = (frame.Min(b => b.X0), frame.Min(b => b.Y0), frame.Min(b => b.Z0), frame.Max(b => b.X1), frame.Max(b => b.Y1), frame.Max(b => b.Z1)),
            };
        }
    }
}
