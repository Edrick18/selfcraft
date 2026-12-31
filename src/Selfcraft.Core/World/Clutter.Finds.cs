using Selfcraft.Core.Content.Trade;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Zweiter Bereich des Zierats (<see cref="Clutter"/>): 50000–51999, je Stück acht Kennungen. Neues nur hinten anfügen.</summary>
    public const ushort ClutterMoreFrom = 50000, ClutterMoreEnd = 52000;
}

/// <summary>In welcher Art Ruine ein Stück liegt, oder am Strand; Händlerlager stellen sich ihre Stücke selbst hin.</summary>
[Flags]
public enum ClutterPlace : byte
{
    /// <summary>Wohnhäuser, Gehöfte, Burgen, Mühlen.</summary>
    Home = 1,
    /// <summary>Schmieden, Schmelzstellen, Gruben, Mühlen, Fabriken.</summary>
    Works = 2,
    /// <summary>Burgen, Kapellen, Türme, Fabriken.</summary>
    Learned = 4,
    /// <summary>Gräber, Steinkreise, Kapellen, Burgen.</summary>
    Grave = 8,
    /// <summary>Wo gehandelt wurde: Speicher, Gehöfte, Burgen, Wallburgen, Mühlen.</summary>
    Market = 16,
    /// <summary>Lagerplätze, Gruben, Brunnen, einsame Türme.</summary>
    Wild = 32,
    Beach = 64,
    /// <summary>In verschütteten Bergwerken, Katakomben und Kellern (Content/Explore), nicht in den Ruinen an der Oberfläche.</summary>
    Under = 128,
    Ruins = Home | Works | Learned | Grave | Market | Wild,
}

/// <summary>
/// So weit (Pixel) ragt ein großes Stück bei Blickrichtung 0 über seine Zelle hinaus: nach Westen (−X), Osten, hinten (−Z), vorn und oben. In den Ruinen, am
/// Strand und beim Aufstellen sind die Felder, in die es ragt, frei.
/// </summary>
public readonly record struct ClutterReach(int West = 0, int East = 0, int Back = 0, int Front = 0, int Up = 0)
{
    public bool Any => West > 0 || East > 0 || Back > 0 || Front > 0 || Up > 0;
}

public static partial class Clutter
{
    /// <summary>So viele Stücke liegen im ersten Bereich (ab <see cref="BlockIds.ClutterFrom"/>), alle weiteren im zweiten und die letzten im dritten (Clutter.Depths.cs).</summary>
    public const int FirstCount = 120;

    /// <summary>So viele Stücke passen in alle Bereiche.</summary>
    private const int MostPieces = FirstCount + (BlockIds.ClutterMoreEnd - BlockIds.ClutterMoreFrom + BlockIds.ClutterDepthEnd - BlockIds.ClutterDepthFrom) / PerPiece;

    private const ClutterGroup Bo = ClutterGroup.Bones, Sh = ClutterGroup.Shore, Ma = ClutterGroup.Machine, Hh = ClutterGroup.Household, Wr = ClutterGroup.Wares;

    private const ClutterStuff Bn = ClutterStuff.Bone, Gl = ClutterStuff.Glass;

    private const ClutterPlace Home = ClutterPlace.Home, Works = ClutterPlace.Works, Learned = ClutterPlace.Learned, Grave = ClutterPlace.Grave,
        Market = ClutterPlace.Market, Wild = ClutterPlace.Wild, Beach = ClutterPlace.Beach;

    /// <summary>Die Stücke ab Kennung 50000, in der Reihenfolge ihrer Kennungen: nur hinten anfügen.</summary>
    private static ClutterPiece[] Finds() =>
    [
        // ---------------- Gerippe und Knochen ----------------
        Small("carcass_tiny", "Winziges Tiergerippe", Bo, Bn, E0, Fl, B(4, 0, 5, 13, 3, 11)) with { In = Home | Works | Wild | Market },
        Small("carcass_small", "Kleines Tiergerippe", Bo, Bn, E0, Fl, B(2, 0, 4, 15, 4, 12)) with { In = Home | Works | Wild | Grave },
        Small("carcass_medium", "Tiergerippe", Bo, Bn, E0, Fl, B(0, 0, 3, 16, 6, 13)) with { In = Home | Works | Wild | Market },
        Small("carcass_large", "Großes Tiergerippe", Bo, Bn, E0, Fl, B(0, 0, 1, 16, 9, 15)) with { In = Works | Wild | Home, Over = new(West: 6, East: 9) },
        Small("fishbones", "Fischgräte", Bo, Bn, E0, Fl, B(1, 0, 5, 15, 2, 11)) with { In = Home | Market | Wild | Beach },
        Small("ribcage", "Brustkorb eines Tiers", Bo, Bn, E0, Fl, B(1, 0, 2, 15, 9, 14)) with { In = Works | Wild | Grave | Beach },
        Small("ribcage_broken", "Zerbrochener Brustkorb", Bo, Bn, E0, Fl, B(1, 0, 2, 15, 8, 14)) with { In = Works | Wild | Grave },
        Small("skeleton_lying", "Liegendes Gerippe", Bo, Bn, E0, Fl, B(0, 0, 3, 16, 4, 13)) with { In = Grave | Works | Wild | Home, Over = new(West: 5, East: 5) },
        Small("skeleton_sitting", "Sitzendes Gerippe", Bo, Bn, E0, Le, B(3, 0, 0, 13, 14, 14)) with { In = Grave | Works | Wild | Home | Learned },
        Small("skeleton_curled", "Zusammengekauertes Gerippe", Bo, Bn, E0, Fl, B(2, 0, 2, 14, 4, 14)) with { In = Grave | Works | Wild },
        Small("skeleton_bed", "Gerippe auf dem Strohlager", Bo, Bn, E1, Fl, B(1, 0, 0, 15, 5, 16)) with { In = Home | Works | Learned, Over = new(Front: 8) },
        Solid("whale_skull", "Walschädel", Bo, Bn, E0, Fl, B(0, 0, 0, 16, 12, 16)) with { In = Beach, Over = new(12, 16, 7, 7) },
        Small("whale_jaw", "Kieferbogen eines Wals", Bo, Bn, E0, Fl, B(0, 0, 6, 16, 16, 10)) with { In = Beach, Over = new(8, 8, 0, 0, 16) },
        Solid("whale_ribs", "Walrippen", Bo, Bn, E0, Fl, B(0, 0, 4, 16, 7, 12)) with { In = Beach, Over = new(0, 0, 10, 10, 9) },
        Solid("whale_spine", "Walwirbel", Bo, Bn, E0, Fl, B(0, 0, 3, 16, 8, 13)) with { In = Beach },
        Solid("whale_tail", "Schwanzwirbel eines Wals", Bo, Bn, E0, Fl, B(0, 0, 4, 16, 6, 12)) with { In = Beach, Over = new(West: 6) },
        Small("whale_limb", "Flossenknochen eines Wals", Bo, Bn, E0, Fl, B(0, 0, 3, 16, 4, 13)) with { In = Beach, Over = new(5, 5) },
        Solid("whale_vertebra", "Einzelner Walwirbel", Bo, Bn, E0, Fl, B(3, 0, 3, 13, 9, 13)) with { In = Beach | Grave | Home },

        // ---------------- Strandgut und Wracks ----------------
        Solid("boat_bow", "Bootswrack, Bug", Sh, Wd, E2, Fl, B(0, 0, 2, 15, 10, 14)) with { In = Beach, Over = new(East: 3, Up: 1) },
        Solid("boat_middle", "Bootswrack, Mitte", Sh, Wd, E2, Fl, B(0, 0, 1, 16, 9, 15)) with { In = Beach },
        Solid("boat_stern", "Bootswrack, Heck", Sh, Wd, E2, Fl, B(1, 0, 2, 16, 10, 14)) with { In = Beach, Over = new(West: 3) },
        Solid("boat_ribs", "Spanten eines Wracks", Sh, Wd, E1, Fl, B(0, 0, 5, 16, 5, 11)) with { In = Beach },
        Small("wreck_planks", "Wrackteile", Sh, Wd, E1, Fl, B(0, 0, 1, 16, 5, 15)) with { In = Beach },
        Small("wreck_mast", "Gebrochener Mast", Sh, Wd, E2, Fl, B(0, 0, 3, 16, 5, 13)) with { In = Beach, Over = new(7, 7) },
        Small("oar_broken", "Gebrochenes Ruder", Sh, Wd, E0, Fl, B(0, 0, 3, 16, 2, 13)) with { In = Beach | Wild | Home },
        Small("oars", "Angelehnte Ruder", Sh, Wd, E1, Le, B(2, 0, 0, 14, 16, 6)) with { In = Home | Market | Wild, Over = new(Up: 7) },
        Small("rope_heap", "Seilhaufen", Sh, Cl, E0, Fl, B(1, 0, 1, 15, 4, 15)) with { In = Beach | Works | Market | Home },
        Small("mooring_rope", "Aufgeschossenes Ankertau", Sh, Cl, E1, Fl, B(1, 0, 1, 15, 6, 15)) with { In = Beach | Works | Market },
        Small("anchor", "Alter Anker", Sh, Me, E2, Le, B(1, 0, 0, 15, 16, 5)) with { In = Home | Market | Learned },
        Small("anchor_buried", "Halb vergrabener Anker", Sh, Me, E2, Fl, B(0, 0, 3, 16, 12, 13)) with { In = Beach },
        Small("fishing_net", "Altes Fischernetz", Sh, Cl, E0, Fl, B(1, 0, 1, 15, 4, 15)) with { In = Beach | Home | Wild },
        Small("ship_wheel", "Altes Steuerrad", Sh, Wd, E3, Le, B(0, 0, 0, 16, 16, 4)) with { In = Learned | Market },
        Solid("washed_crate", "Angespülte Kiste", Sh, Wd, E2, Fl, B(2, 0, 2, 14, 9, 14)) with { In = Beach },
        Solid("washed_barrel", "Angespültes Fass", Sh, Wd, E3, Fl, B(1, 0, 3, 15, 9, 13)) with { In = Beach },
        Small("fish_basket", "Alte Fischreuse", Sh, Wd, E0, Fl, B(1, 0, 4, 15, 8, 12)) with { In = Beach | Wild | Home },

        // ---------------- Gelehrtenkram ----------------
        Small("sundial_diptych", "Klappsonnenuhr", Sc, Wd, E3, Fl, B(4, 0, 4, 12, 9, 12)) with { In = Learned | Home },
        Small("sundial_equatorial", "Äquatorialsonnenuhr", Sc, Me, E3, Fl, B(3, 0, 3, 13, 13, 13)) with { In = Learned | Grave },
        Small("lab_set", "Laborgerät", Sc, Gl, E4, Fl, B(1, 0, 3, 15, 13, 13)) with { In = Learned | Works },
        Small("lab_broken", "Zerschlagenes Laborgerät", Sc, Gl, E4, Fl, B(1, 0, 1, 15, 6, 15)) with { In = Learned | Works },
        Small("alembic", "Destillierkolben", Sc, Me, E3, Fl, B(1, 0, 3, 15, 13, 13)) with { In = Learned | Home },
        Small("bottles", "Alte Flaschen", Sc, Gl, E3, Fl, B(2, 0, 3, 14, 10, 13)) with { In = Learned | Home | Market },
        Small("reagents", "Reagenzien", Sc, Gl, E4, Fl, B(1, 0, 3, 15, 8, 13)) with { In = Learned | Works },
        Small("medicine", "Alte Arzneien", Sc, Gl, E3, Fl, B(2, 0, 3, 14, 7, 13)) with { In = Learned | Home },
        Small("drafting_tools", "Zeichengerät", Sc, Me, E4, Fl, B(1, 0, 2, 15, 3, 14)) with { In = Learned | Works },
        Small("precision_tools", "Feinmessgerät", Sc, Me, E4, Fl, B(1, 0, 2, 15, 7, 14)) with { In = Learned | Works },
        Small("sea_charts", "Seekarten und Kompass", Sc, Pa, E3, Fl, B(1, 0, 2, 15, 4, 14)) with { In = Learned | Market },
        Small("writing_set", "Schreibzeug", Sc, Pa, E2, Fl, B(2, 0, 3, 14, 7, 13)) with { In = Learned | Home },
        Small("lens_stand", "Linsengestell", Sc, Me, E4, Fl, B(3, 0, 2, 13, 13, 14)) with { In = Learned | Works },
        Small("shelf_bottles", "Wandregal mit Flaschen", Sc, Wd, E3, Wa, B(0, 2, 0, 16, 16, 5)) with { In = Learned | Home },
        Small("shelf_reagents", "Wandregal mit Reagenzien", Sc, Wd, E4, Wa, B(0, 2, 0, 16, 16, 5)) with { In = Learned | Works },
        Small("shelf_instruments", "Wandregal mit Messgerät", Sc, Wd, E4, Wa, B(0, 2, 0, 16, 16, 5)) with { In = Learned | Works },

        // ---------------- Tanks, Rohre, Kessel ----------------
        Solid("tank_glass", "Glastank", Ma, Gl, E4, Fl, B(2, 0, 2, 14, 16, 14)) with { In = Works | Learned },
        Solid("tank_glass_broken", "Zerbrochener Glastank", Ma, Gl, E4, Fl, B(2, 0, 2, 14, 11, 14)) with { In = Works | Learned },
        Solid("tank_glass_large", "Großer Glastank", Ma, Gl, E4, Fl, B(1, 0, 1, 15, 16, 15)) with { In = Works | Learned, Over = new(Up: 16) },
        Solid("tank_glass_large_broken", "Zerbrochener großer Glastank", Ma, Gl, E4, Fl, B(1, 0, 1, 15, 16, 15)) with { In = Works | Learned, Over = new(Up: 10) },
        Solid("tank_metal", "Metalltank", Ma, Me, E4, Fl, B(1, 0, 1, 15, 16, 15)) with { In = Works },
        Solid("tank_metal_lying", "Liegender Metalltank", Ma, Me, E4, Fl, B(0, 0, 2, 16, 14, 14)) with { In = Works, Over = new(4, 4) },
        Solid("pump_broken", "Zerbrochene Pumpe", Ma, Me, E4, Fl, B(2, 0, 3, 14, 14, 13)) with { In = Works },
        Small("pipe_rusty", "Altes Eisenrohr", Ma, Me, E4, Fl, B(0, 0, 5, 16, 7, 11)) with { In = Works },
        Solid("pipe_riser", "Steigrohr", Ma, Me, E4, Fl, B(5, 0, 5, 11, 16, 11)) with { In = Works },
        Solid("pipe_elbow", "Rohrbogen", Ma, Me, E4, Fl, B(5, 0, 5, 16, 16, 11)) with { In = Works },
        Small("pipe_bend", "Rohrkrümmer", Ma, Me, E4, Fl, B(5, 0, 5, 16, 7, 16)) with { In = Works },
        Solid("pipe_tee", "Rohrverzweigung", Ma, Me, E4, Fl, B(0, 0, 5, 16, 16, 11)) with { In = Works },
        Small("pipe_broken", "Gebrochene Rohre", Ma, Me, E4, Fl, B(1, 0, 1, 15, 6, 15)) with { In = Works },
        Small("copper_pipe", "Altes Kupferrohr", Ma, Me, E4, Fl, B(0, 0, 5, 16, 7, 11)) with { In = Works },
        Solid("copper_riser", "Altes Kupfersteigrohr", Ma, Me, E4, Fl, B(5, 0, 5, 11, 16, 11)) with { In = Works },
        Solid("copper_elbow", "Alter Kupferrohrbogen", Ma, Me, E4, Fl, B(5, 0, 5, 16, 16, 11)) with { In = Works },
        Small("pipe_lamp", "Rohrlampe", Ma, Me, E4, Wa, B(4, 3, 0, 12, 14, 9)) with { In = Works | Learned, Light = 11 },
        Small("porthole", "Bullauge", Ma, Me, E4, Wa, B(2, 2, 0, 14, 14, 3)) with { In = Works | Market },
        Small("sight_glass", "Schauglas", Ma, Me, E4, Wa, B(5, 1, 0, 11, 15, 5)) with { In = Works },
        Small("gauge", "Druckmesser", Ma, Me, E4, Wa, B(3, 2, 0, 13, 14, 5)) with { In = Works },
        Small("valve", "Altes Ventil", Ma, Me, E4, Fl, B(2, 0, 4, 14, 12, 12)) with { In = Works },
        Solid("boiler_big", "Großer alter Kessel", Ma, Me, E5, Fl, B(0, 0, 0, 16, 16, 16)) with { In = Works, Over = new(7, 7, 0, 0, 8) },
        Small("boiler_door", "Alte Kesseltür", Ma, Me, E5, Le, B(1, 0, 0, 15, 15, 5)) with { In = Works },
        Solid("metal_shelf", "Altes Metallregal", Ma, Me, E4, Fl, B(0, 0, 0, 16, 16, 7)) with { In = Works | Learned },
        Solid("metal_shelf_broken", "Verbogenes Metallregal", Ma, Me, E4, Fl, B(0, 0, 0, 16, 13, 9)) with { In = Works | Learned },
        Solid("metal_chair", "Alter Metallstuhl", Ma, Me, E4, Fl, B(4, 0, 4, 12, 9, 12), B(4, 9, 4, 12, 16, 6)) with { In = Works | Learned },
        Small("metal_chair_broken", "Umgekippter Metallstuhl", Ma, Me, E4, Fl, B(2, 0, 2, 14, 9, 14)) with { In = Works | Learned },
        Solid("metal_table", "Alter Metalltisch", Ma, Me, E4, Fl, B(0, 0, 2, 16, 14, 14)) with { In = Works | Learned },

        // ---------------- Kleider, Geschirr, Spielzeug ----------------
        Small("clothes_pile", "Kleiderstapel", Hh, Cl, E1, Fl, B(1, 0, 3, 15, 8, 13)) with { In = Home | Market },
        Small("fabric_pile", "Stoffstapel", Hh, Cl, E2, Fl, B(2, 0, 3, 14, 9, 13)) with { In = Home | Market },
        Small("fabric_bolts", "Stoffballen", Hh, Cl, E2, Fl, B(1, 0, 2, 15, 9, 14)) with { In = Home | Market },
        Small("shoe_pile", "Schuhhaufen", Hh, Cl, E1, Fl, B(1, 0, 1, 15, 6, 15)) with { In = Home | Market },
        Solid("coat_stand", "Mantelständer", Hh, Wd, E3, Fl, B(4, 0, 4, 12, 16, 12)) with { In = Home | Learned, Over = new(Up: 7) },
        Small("coat_stand_fallen", "Umgefallener Kleiderständer", Hh, Wd, E3, Fl, B(0, 0, 3, 16, 6, 13)) with { In = Home | Learned, Over = new(5, 5) },
        Small("wall_hooks", "Alte Wandhaken", Hh, Wd, E2, Wa, B(1, 7, 0, 15, 13, 4)) with { In = Home | Works | Learned },
        Small("wall_coat", "Mantel am Haken", Hh, Cl, E2, Wa, B(2, 0, 0, 14, 15, 5)) with { In = Home | Learned },
        Solid("wash_tub", "Waschbrett mit Zuber", Hh, Wd, E2, Fl, B(1, 0, 1, 15, 9, 15)) with { In = Home, Over = new(Up: 3) },
        Small("washboard", "Altes Waschbrett", Hh, Wd, E2, Le, B(4, 0, 0, 12, 15, 5)) with { In = Home },
        Small("clay_dishes", "Altes Tongeschirr", Hh, Ce, E0, Fl, B(1, 0, 2, 15, 8, 14)) with { In = Home | Market | Wild },
        Small("table_dishes", "Altes Tischgeschirr", Hh, Ce, E2, Fl, B(1, 0, 2, 15, 7, 14)) with { In = Home | Learned },
        Small("clay_kettle", "Alter Tonkessel", Hh, Ce, E1, Fl, B(3, 0, 4, 14, 9, 12)) with { In = Home | Wild },
        Small("clay_figures", "Alte Tonfiguren", Hh, Ce, E0, Fl, B(1, 0, 4, 15, 9, 12)) with { In = Home | Grave },
        Small("clay_horse", "Tonpferd", Hh, Ce, E1, Fl, B(2, 0, 5, 14, 12, 11)) with { In = Home | Grave | Learned },
        Small("wooden_toys", "Altes Holzspielzeug", Hh, Wd, E1, Fl, B(1, 0, 2, 15, 7, 14)) with { In = Home },
        Solid("rocking_horse", "Altes Schaukelpferd", Hh, Wd, E3, Fl, B(1, 0, 4, 15, 14, 12)) with { In = Home, Over = new(Up: 1) },
        Solid("toy_chest", "Alte Spielzeugkiste", Hh, Wd, E2, Fl, B(1, 0, 3, 15, 10, 13)) with { In = Home },
        Solid("crib", "Alte Krippe", Hh, Wd, E2, Fl, B(1, 0, 3, 15, 13, 13)) with { In = Home },
        Small("pelt_small", "Kleines Tierfell", Hh, Cl, E0, Fl, B(1, 0, 2, 15, 1, 14)) with { In = Home | Wild | Market },
        Small("pelt_large", "Großes Tierfell", Hh, Cl, E0, Fl, B(0, 0, 0, 16, 1, 16)) with { In = Home | Wild | Market, Over = new(8, 8, 3, 3) },
        Small("pelt_frame", "Aufgespanntes Tierfell", Hh, Cl, E0, Le, B(1, 0, 0, 15, 16, 5)) with { In = Home | Wild | Market },
        Small("pelt_stack", "Fellstapel", Hh, Cl, E0, Fl, B(1, 0, 2, 15, 7, 14)) with { In = Home | Wild | Market },
        Small("cushion_pile", "Kissenhaufen", Hh, Cl, E2, Fl, B(1, 0, 1, 15, 8, 15)) with { In = Home | Learned | Market },
        Small("shelf_clothes", "Wandregal mit Kleidern", Hh, Wd, E2, Wa, B(0, 2, 0, 16, 16, 5)) with { In = Home | Market },
        Small("shelf_shoes", "Wandregal mit Schuhen", Hh, Wd, E2, Wa, B(0, 2, 0, 16, 16, 5)) with { In = Home | Market },
        Small("shelf_toys", "Wandregal mit Spielzeug", Hh, Wd, E2, Wa, B(0, 2, 0, 16, 16, 5)) with { In = Home },
        Small("sewing_things", "Altes Nähzeug", Hh, Cl, E1, Fl, B(2, 0, 3, 14, 6, 13)) with { In = Home | Market },

        // ---------------- Händlerauslagen: je Händlerart zwei, in der Reihenfolge von TraderKind ----------------
        Solid("ware_crops", "Auslage: Feldfrüchte", Wr, Wd, E1, Fl, B(0, 0, 2, 16, 12, 14)) with { In = Market },
        Solid("ware_seeds", "Auslage: Saatgut", Wr, Cl, E1, Fl, B(1, 0, 2, 15, 9, 14)) with { In = Market },
        Solid("ware_pottery", "Auslage: Töpferwaren", Wr, Wd, E1, Fl, B(0, 0, 2, 16, 16, 14)) with { In = Market },
        Solid("ware_crafts", "Auslage: Kunsthandwerk", Wr, Wd, E2, Fl, B(1, 0, 2, 15, 15, 14)) with { In = Market },
        Solid("ware_timber", "Auslage: Bretter und Balken", Wr, Wd, E1, Fl, B(0, 0, 2, 16, 13, 14)) with { In = Market | Works },
        Solid("ware_bricks", "Auslage: Ziegel und Steine", Wr, Sn, E2, Fl, B(1, 0, 2, 15, 11, 14)) with { In = Market | Works },
        Solid("ware_clothes", "Auslage: Kleider", Wr, Cl, E2, Fl, B(0, 0, 4, 16, 16, 12)) with { In = Market, Over = new(Up: 5) },
        Solid("ware_hats", "Auslage: Hüte und Schuhe", Wr, Wd, E2, Fl, B(1, 0, 3, 15, 15, 13)) with { In = Market },
        Solid("ware_ores", "Auslage: Erze und Barren", Wr, Wd, E2, Fl, B(0, 0, 2, 16, 11, 14)) with { In = Market | Works },
        Solid("ware_hides", "Auslage: Häute und Fasern", Wr, Wd, E1, Fl, B(0, 0, 3, 16, 16, 13)) with { In = Market },
        Solid("ware_furniture", "Auslage: Möbel", Wr, Wd, E2, Fl, B(1, 0, 2, 15, 16, 14)) with { In = Market, Over = new(Up: 5) },
        Solid("ware_lamps", "Auslage: Lampen und Rahmen", Wr, Wd, E3, Fl, B(0, 0, 3, 16, 16, 13)) with { In = Market, Light = 8 },
        Solid("ware_jewels", "Auslage: Schmuck", Wr, Wd, E2, Fl, B(1, 0, 2, 15, 15, 14)) with { In = Market | Learned },
        Solid("ware_rugs", "Auslage: Teppiche", Wr, Cl, E2, Fl, B(1, 0, 2, 15, 16, 14)) with { In = Market },
        Solid("ware_weapons", "Auslage: Waffen und Schilde", Wr, Wd, E2, Fl, B(0, 0, 3, 16, 16, 13)) with { In = Market, Over = new(Up: 4) },
        Solid("ware_travel", "Auslage: Reisebedarf", Wr, Wd, E1, Fl, B(1, 0, 2, 15, 15, 14)) with { In = Market },
        Solid("ware_treasure", "Auslage: Fundstücke", Wr, Wd, E2, Fl, B(1, 0, 2, 15, 13, 14)) with { In = Market | Learned },
        Solid("ware_maps", "Auslage: Karten", Wr, Wd, E3, Fl, B(1, 0, 3, 15, 16, 13)) with { In = Market | Learned },
    ];

    // ---------------- Händlerwaren ----------------

    /// <summary>Ein drittes Stück, das zum Händler passt; die beiden Auslagen stehen in <see cref="Finds"/> in der Reihenfolge der Händlerarten.</summary>
    private static readonly string[] AlsoShown =
        ["clay_dishes", "clay_figures", "copper_pipe", "clothes_pile", "pelt_stack", "crib", "cushion_pile", "rope_heap", "bottles"];

    /// <summary>Was im Lager eines Händlers dieser Art aufgestellt ist: seine zwei Auslagen und ein passendes Stück.</summary>
    public static string[] ShownBy(TraderKind kind)
    {
        int first = Find("ware_crops") + 2 * (int)kind;
        return [All[first].Key, All[first + 1].Key, AlsoShown[(int)kind]];
    }

    // ---------------- Große Stücke ----------------

    /// <summary>
    /// Die Felder, in die ein großes Stück ragt, als Abstand von seinem eigenen (ohne dieses): bei jeder Blickrichtung die ganze Fläche. Was höchstens
    /// zwei Pixel hinausragt, zählt nicht.
    /// </summary>
    public static IReadOnlyList<(int X, int Y, int Z)> ReachOf(ushort id)
    {
        if (PieceOf(id) is not { Over.Any: true } piece) return [];
        return ReachCells[IndexOf(id) * 4 + FacingOf(id)] ??= Cells(piece.Over, FacingOf(id));
    }

    private static readonly (int X, int Y, int Z)[]?[] ReachCells = new (int, int, int)[]?[MostPieces * 4];

    private static (int X, int Y, int Z)[] Cells(ClutterReach r, int facing)
    {
        static int Far(int px) => px > 2 ? (px + 15) / 16 : 0;
        var cells = new List<(int, int, int)>();
        for (int y = 0; y <= Far(r.Up); y++)
        for (int z = -Far(r.Back); z <= Far(r.Front); z++)
        for (int x = -Far(r.West); x <= Far(r.East); x++)
        {
            if (x == 0 && y == 0 && z == 0) continue;
            var (cx, cz) = (x, z);
            for (int i = facing; i > 0; i--) (cx, cz) = (-cz, cx);
            cells.Add((cx, y, cz));
        }
        return [.. cells];
    }

    // ---------------- Kacheln ----------------

    /// <summary>
    /// Die Kacheln der weiteren Stücke zählen ab hier und liegen ab <see cref="BlockRegistry.TileFinds0"/> im Atlas (gezeichnet in TextureAtlas.ClutterFinds.cs).
    /// </summary>
    public const int FindTile0 = 100000;

    public const int TileGreenCloth = FindTile0, TilePurpleCloth = FindTile0 + 1, TileOchreCloth = FindTile0 + 2, TileWhiteCloth = FindTile0 + 3,
        TileBrownCloth = FindTile0 + 4, TilePlaid = FindTile0 + 5, TileRugRed = FindTile0 + 6, TileRugBlue = FindTile0 + 7, TileDarkLeather = FindTile0 + 8,
        TileWhaleBone = FindTile0 + 9, TileGreyWood = FindTile0 + 10, TileTarWood = FindTile0 + 11, TileHullPaint = FindTile0 + 12, TileBarnacle = FindTile0 + 13,
        TileRivets = FindTile0 + 14, TileSteel = FindTile0 + 15, TileCopperBright = FindTile0 + 16, TileDial = FindTile0 + 17, TileLiquidGreen = FindTile0 + 18,
        TileLiquidAmber = FindTile0 + 19, TileLiquidBlue = FindTile0 + 20, TileLiquidRed = FindTile0 + 21, TileSilver = FindTile0 + 22, TileVelvet = FindTile0 + 23,
        TileChart = FindTile0 + 24, TileDelft = FindTile0 + 25, TileCream = FindTile0 + 26, TileToyRed = FindTile0 + 27, TileToyBlue = FindTile0 + 28,
        TileToyYellow = FindTile0 + 29, TileGrain = FindTile0 + 30, TileSeeds = FindTile0 + 31, TileCopperOre = FindTile0 + 32, TileIronOre = FindTile0 + 33,
        TileNet = FindTile0 + 34, TileCork = FindTile0 + 35, TileWhiteFur = FindTile0 + 36, TileRedFur = FindTile0 + 37, TileLabel = FindTile0 + 38,
        TilePlan = FindTile0 + 39, TileGreyCloth = FindTile0 + 40, TileGem = FindTile0 + 41, TileDamp = FindTile0 + 42, TileSkin = FindTile0 + 43,
        TileCover = FindTile0 + 44, TileFindEnd = FindTile0 + 45;

    public const int FindTiles = TileFindEnd - FindTile0;

    /// <summary>Durchsichtiges Glas (<see cref="Glazing.TileClear"/>) für Tanks, Kolben und Flaschen.</summary>
    public const int TileClear = FindTile0 + 90000;

    public static bool IsFindTile(int tile) => tile >= BlockRegistry.TileFinds0 && tile < BlockRegistry.TileFinds0 + FindTiles;
}
