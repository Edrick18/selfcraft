using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    // Stehendes Wasser: See und Teich
    public const ushort TallPondweed = WaterlifeFrom, Hornwort = WaterlifeFrom + 1, Waterweed = WaterlifeFrom + 2, Stonewort = WaterlifeFrom + 3;

    // Meer, kühl und gemäßigt
    public const ushort Eelgrass = WaterlifeFrom + 4, Bladderwrack = WaterlifeFrom + 5, Kelp = WaterlifeFrom + 6, RedAlgae = WaterlifeFrom + 7;

    // Festsitzende und kriechende Tiere am Grund, versunkene Äste
    public const ushort Sponge = WaterlifeFrom + 8, SeaAnemone = WaterlifeFrom + 9, MusselBed = WaterlifeFrom + 10, WaterSnails = WaterlifeFrom + 11,
        Starfish = WaterlifeFrom + 12, SeaUrchin = WaterlifeFrom + 13, SunkenBranch = WaterlifeFrom + 14;

    /// <summary>Versunkener Stamm, längs X; die Kennung danach längs Z.</summary>
    public const ushort SunkenLog = WaterlifeFrom + 15;

    /// <summary>Korallen: je Wuchs (<see cref="CoralForm"/>) drei Farben (<see cref="Waterlife.CoralColors"/>).</summary>
    public const ushort Coral0 = WaterlifeFrom + 20, CoralEnd = Coral0 + Waterlife.CoralForms * Waterlife.CoralColors;

    // Süßwasser mit Strömung: je Art eine Kennung für stehendes Wasser, dahinter eine je Flusswasser (Waterlife.StreamStates)
    public const ushort Crowfoot = WaterlifeFrom + 40, RiverGrass = Crowfoot + Waterlife.StreamStates, WaterMoss = RiverGrass + Waterlife.StreamStates,
        RiverMussels = WaterMoss + Waterlife.StreamStates, WaterlifeStreamEnd = RiverMussels + Waterlife.StreamStates;
}

/// <summary>Wuchs einer Koralle.</summary>
public enum CoralForm : byte { Staghorn, Brain, Fan, Plate }

/// <summary>In welchem Wasser etwas am Grund lebt.</summary>
[System.Flags]
public enum WaterHabitat : byte { Lake = 1, River = 2, CoolSea = 4, WarmSea = 8 }

/// <summary>Wo etwas am Grund lebt: Gewässer und Wassertiefe in Blöcken (<paramref name="Deepest"/> 0: nach unten ohne Grenze).</summary>
public sealed record WaterlifePlace(ushort Block, WaterHabitat Water, int Shallowest, int Deepest = 0)
{
    public bool Fits(WaterHabitat water, int depth) => (Water & water) != 0 && depth >= Shallowest && (Deepest == 0 || depth <= Deepest);
}

/// <summary>
/// Gruppe „Wasserwelt“: was am Grund von Seen, Flüssen und Meer wächst und sitzt, dazu Riff und Schwimmendes (<c>Waterlife.Reefs.cs</c>). Was davon im
/// Wasser steht (<see cref="Is"/>), ist zugleich stehendes Quellwasser wie die Reuse (<see cref="Angling.InWater"/>): Man schwimmt hindurch, Fische und Boote ebenso, er fließt nicht weg, und wer ihn pflückt, hinterlässt Wasser.
/// Was im Fluss wächst, trägt dessen Strömung in der Kennung (<see cref="StreamOf"/>), darum zieht das Wasser dort weiter wie daneben
/// (<see cref="Streams"/>). Wo was wächst, entscheidet <c>TerrainGenerator.WaterBed.cs</c>. Kennungen ab <see cref="BlockIds.WaterlifeFrom"/>,
/// Gegenstände in <see cref="Items.WaterlifeItems"/>. Alle Zahlen vorläufig (Claude).
/// </summary>
public static partial class Waterlife
{
    public const int CoralForms = 4, CoralColors = 3;

    /// <summary>Zustände einer Art, die auch in der Strömung wächst: stehendes Wasser und jedes Flusswasser.</summary>
    public const int StreamStates = 1 + 2 * Streams.Directions;

    public static readonly ModernKind[] Kinds =
    [
        Plant(BlockIds.TallPondweed, "tall_pondweed", "Hohes Laichkraut", TilePondweed),
        Plant(BlockIds.Hornwort, "hornwort", "Hornblatt", TileHornwort),
        Plant(BlockIds.Waterweed, "waterweed", "Wasserpest", TileWaterweed),
        Plant(BlockIds.Stonewort, "stonewort", "Armleuchteralgen", TileStonewort),
        Plant(BlockIds.Eelgrass, "eelgrass", "Seegras", TileEelgrass),
        Plant(BlockIds.Bladderwrack, "bladderwrack", "Blasentang", TileWrack),
        Plant(BlockIds.Kelp, "kelp", "Tang", TileKelp),
        Plant(BlockIds.RedAlgae, "red_algae", "Rotalgen", TileRedAlgae),
        Animal(BlockIds.Sponge, "sponge", "Schwamm", TileSponge, 0.4f, 11),
        Animal(BlockIds.SeaAnemone, "sea_anemone", "Seeanemone", TileAnemone, 0.4f, 9),
        Animal(BlockIds.MusselBed, "mussel_bed", "Miesmuscheln", TileMussel, 0.5f, 5),
        Animal(BlockIds.WaterSnails, "water_snails", "Wasserschnecken", TileSnail, 0.2f, 4),
        Animal(BlockIds.Starfish, "starfish", "Seestern", TileStarfish, 0.2f, 2),
        Animal(BlockIds.SeaUrchin, "sea_urchin", "Seeigel", TileUrchin, 0.3f, 6),
        Bed(BlockIds.SunkenBranch, "sunken_branch", "Versunkener Ast", TileSunkenWood, 0.4f, 7, BlockMaterial.Wood),
        Bed(BlockIds.SunkenLog, "sunken_log", "Versunkener Stamm", TileSunkenWood, 1.5f, 11, BlockMaterial.Wood) with { Extra = 2 },
        .. Enumerable.Range(0, CoralForms * CoralColors).Select(i => Bed((ushort)(BlockIds.Coral0 + i), $"coral_{i}", CoralNames[i], TileCoral0 + i, 0.8f, 13, BlockMaterial.Stone)),
        Plant(BlockIds.Crowfoot, "water_crowfoot", "Flutender Hahnenfuß", TileCrowfoot) with { Extra = StreamStates },
        Plant(BlockIds.RiverGrass, "river_grass", "Flussgras", TileRiverGrass) with { Extra = StreamStates },
        Plant(BlockIds.WaterMoss, "water_moss", "Quellmoos", TileWaterMoss) with { Extra = StreamStates },
        Animal(BlockIds.RiverMussels, "river_mussels", "Flussmuscheln", TileRiverMussel, 0.5f, 4) with { Extra = StreamStates },
        .. Later,
    ];

    private static string[] CoralNames =>
    [
        "Geweihkoralle, ocker", "Geweihkoralle, altrosa", "Geweihkoralle, graublau", "Hirnkoralle, oliv", "Hirnkoralle, braunrot", "Hirnkoralle, sandfarben",
        "Fächerkoralle, violett", "Fächerkoralle, rostrot", "Fächerkoralle, gelb", "Tellerkoralle, braun", "Tellerkoralle, graugrün", "Tellerkoralle, altrosa",
    ];

    /// <summary>Alles darin steht im Wasser: kein Hindernis, Licht wie Wasser, braucht festen Grund unter sich.</summary>
    private static ModernKind Bed(ushort id, string key, string name, int tile, float hardness, byte high, BlockMaterial material) => new(id, key, name)
    {
        Solid = false, Hardness = hardness, Material = material, Interactable = false, Tile = tile,
        Tune = (d, _) => d with { LightOpacity = BlockDef.WaterOpacity, NeedsSupport = true, Box = (1, 0, 1, 15, high, 15) },
    };

    private static ModernKind Animal(ushort id, string key, string name, int tile, float hardness, byte high) => Bed(id, key, name, tile, hardness, high, BlockMaterial.Stone);

    /// <summary>Pflanzen weichen beim Bauen wie hohes Gras.</summary>
    private static ModernKind Plant(ushort id, string key, string name, int tile) => Bed(id, key, name, tile, 0.1f, 16, BlockMaterial.Plant) with
    {
        Tune = (d, _) => d with { LightOpacity = BlockDef.WaterOpacity, NeedsSupport = true, Replaceable = true, Box = (2, 0, 2, 14, 16, 14) },
    };

    /// <summary>
    /// Wo was lebt, für das Lexikon und die Prüfung der Welterzeugung (<c>TerrainGenerator.WaterBed.cs</c>); Korallen stehen einmal für alle da, ebenso der
    /// Korallenfels. Bei dem, was an Wänden haftet, auf dem Riff steht oder obenauf schwimmt, zählt die Tiefe des Grundes darunter.
    /// </summary>
    public static readonly WaterlifePlace[] Places =
    [
        new(BlockIds.TallPondweed, WaterHabitat.Lake, 3, 8),
        new(BlockIds.Hornwort, WaterHabitat.Lake, 3, 12),
        new(BlockIds.SpikedMilfoil, WaterHabitat.Lake, 1, 8),
        new(BlockIds.NorthernMilfoil, WaterHabitat.Lake, 1, 8),
        new(BlockIds.ParrotFeather, WaterHabitat.Lake, 3, 7),
        new(BlockIds.SeaLace, WaterHabitat.CoolSea, 1, 10),
        new(BlockIds.IrishMoss, WaterHabitat.CoolSea, 1, 6),
        new(BlockIds.ColouredEelgrass, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.MoreSponge0, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.ReefCrust0, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.FanWorms, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.DeadCoralInWater0, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.Waterweed, WaterHabitat.Lake, 1, 7),
        new(BlockIds.Stonewort, WaterHabitat.Lake, 1, 15),
        new(BlockIds.Crowfoot, WaterHabitat.River, 1),
        new(BlockIds.RiverGrass, WaterHabitat.River, 1),
        new(BlockIds.WaterMoss, WaterHabitat.River, 1),
        new(BlockIds.RiverMussels, WaterHabitat.Lake | WaterHabitat.River, 1),
        new(BlockIds.WaterSnails, WaterHabitat.Lake | WaterHabitat.CoolSea | WaterHabitat.WarmSea, 1),
        new(BlockIds.Eelgrass, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 2, 14),
        new(BlockIds.Bladderwrack, WaterHabitat.CoolSea, 1, 12),
        new(BlockIds.Kelp, WaterHabitat.CoolSea, 5, 17),
        new(BlockIds.RedAlgae, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.MusselBed, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 1),
        new(BlockIds.Starfish, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 1),
        new(BlockIds.SeaUrchin, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 1),
        new(BlockIds.ReefRock, WaterHabitat.WarmSea, 4, 24),
        new(BlockIds.Coral0, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.TableCoral, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.WallCoral, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.SeaAnemone, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.TubeSponge, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.GiantClam, WaterHabitat.WarmSea, 2, 24),
        new(BlockIds.SoftCoral, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 2),
        new(BlockIds.Barnacles, WaterHabitat.CoolSea, 4, 24),
        new(BlockIds.AlgaeTurf, WaterHabitat.Lake | WaterHabitat.CoolSea | WaterHabitat.WarmSea, 1, 24),
        new(BlockIds.SugarKelp, WaterHabitat.CoolSea, 3, 24),
        new(BlockIds.ThongWeed, WaterHabitat.CoolSea, 2, 12),
        new(BlockIds.SeaPen, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 12),
        new(BlockIds.ColdCoral, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 15),
        new(BlockIds.GlassSponge, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 15),
        new(BlockIds.VentStone, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 17),
        new(BlockIds.Vent, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 17),
        new(BlockIds.TubeWorms, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 17),
        new(BlockIds.Sargassum, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 8),
        new(BlockIds.Shoreweed, WaterHabitat.Lake, 1, 4),
        new(BlockIds.WaterSoldier, WaterHabitat.Lake, 1, 4),
        new(BlockIds.Duckweed, WaterHabitat.Lake, 1, 5),
        new(BlockIds.YellowLily, WaterHabitat.Lake, 2, 6),
        new(BlockIds.WaterPlantain, WaterHabitat.Lake | WaterHabitat.River, 0, 1),
        new(BlockIds.Sedge, WaterHabitat.Lake | WaterHabitat.River, 0, 1),
        new(BlockIds.Sponge, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 2),
        new(BlockIds.SunkenBranch, WaterHabitat.Lake | WaterHabitat.CoolSea | WaterHabitat.WarmSea, 2),
        new(BlockIds.SunkenLog, WaterHabitat.Lake | WaterHabitat.CoolSea | WaterHabitat.WarmSea, 2),
    ];

    /// <summary>Eintrag in <see cref="Places"/> zu einem Block der Gruppe.</summary>
    public static WaterlifePlace PlaceOf(ushort id)
    {
        ushort kind = IsCoral(id) ? BlockIds.Coral0 : IsReefRock(id) ? BlockIds.ReefRock
            : Nature.IsAnemone(id) ? BlockIds.SeaAnemone : Nature.IsSponge(id) ? BlockIds.MoreSponge0 : Nature.IsGrowth(id) ? BlockIds.ReefCrust0
            : Nature.IsDeadInWater(id) ? BlockIds.DeadCoralInWater0 : id == BlockIds.BoneWorms ? BlockIds.FanWorms
            : id is >= BlockIds.ColouredEelgrass and < BlockIds.ColouredEelgrass + 3 ? BlockIds.ColouredEelgrass : Modern.ItemOf(id);
        return Places.Single(p => p.Block == kind);
    }

    // ---------------- Kacheln (ab der ersten der Gruppe) ----------------

    public const int TilePondweed = 0, TilePondweedTip = 1, TileHornwort = 2, TileWaterweed = 3, TileStonewort = 4, TileEelgrass = 5, TileWrack = 6,
        TileKelp = 7, TileKelpTip = 8, TileKelpStem = 9, TileRedAlgae = 10, TileSponge = 11, TileSpongeInside = 12, TileAnemone = 13, TileAnemoneFoot = 14, TileMussel = 15,
        TileSnail = 16, TileStarfish = 17, TileUrchin = 18, TileSunkenWood = 19, TileCrowfoot = 20, TileCrowfootBloom = 21, TileRiverGrass = 22, TileWaterMoss = 23,
        TileRiverMussel = 24, TileUrchinSpines = 25, TileMossStone = 26, TileCoral0 = 27, TileSurfaceEnd = TileCoral0 + CoralForms * CoralColors, TileReefRose = 39;

    // hinter den 40 Oberflächen: die Gegenstände zeigen ihre Körper statt gemalter Symbole, darum ist dort Platz für ihre Farben
    public const int TileCrab = 40, TileCrabCooked = 41, TileMusselMeat = 42, TileMusselCooked = 43, TileKelpDry = 44, TileFrogMeat = 45, TileFrogFried = 46, TileJelly = 47;

    // dahinter die Flächen der später dazugekommenen Arten; damit sind alle 64 Kacheln der Gruppe belegt
    public const int TileReefOchre = 48, TileReefViolet = 49, TileVentStone = 50, TilePebbleDrift = 51, TileSoftCoral = 52, TileBarnacle = 53, TileTurf = 54, TileClamMantle = 55,
        TileTubeSponge = 56, TileSugarKelp = 57, TileSeaPen = 58, TileGlassSponge = 59, TileDuckweed = 60, TilePlantain = 61, TileRoots = 62, TileSandDrift = 63;

    internal static int Tile(int k) => Modern.Tile(ModernGroup.Waterlife, k);

    // ---------------- Kennungen ----------------

    /// <summary>Welches Flusswasser in diesem Block zieht (0–15 wie die Kennungen von <see cref="Streams"/>), −1 für alles andere.</summary>
    public static int StreamOf(ushort id)
    {
        int n = id - BlockIds.Crowfoot;
        return n < 0 || n >= BlockIds.WaterlifeStreamEnd - BlockIds.Crowfoot ? -1 : n % StreamStates - 1;
    }

    /// <summary>Wächst die Art auch in der Strömung?</summary>
    public static bool LivesInStreams(ushort id) => id >= BlockIds.Crowfoot && id < BlockIds.WaterlifeStreamEnd;

    /// <summary>
    /// Die Kennung dieser Art in dem Wasser <paramref name="water"/> (stehendes oder Flusswasser); null, wo sie nicht wächst: in der Strömung hält sich nur,
    /// was dafür gemacht ist.
    /// </summary>
    public static ushort? In(ushort kind, ushort water)
    {
        kind = Modern.ItemOf(kind);
        int stream = Streams.IndexOf(water);
        if (LivesInStreams(kind)) return (ushort)(kind + stream + 1);
        return stream < 0 ? kind : null;
    }

    /// <summary>Eine der zwölf ersten Riffkorallen (<see cref="FormOf"/>)?</summary>
    public static bool IsFirstCoral(ushort id) => id >= BlockIds.Coral0 && id < BlockIds.CoralEnd;

    /// <summary>Eine lebende Riffkoralle, auch die weiteren Formen und Farben (<see cref="Nature.Corals"/>).</summary>
    public static bool IsCoral(ushort id) => IsFirstCoral(id) || Nature.IsCoral(id);

    public static CoralForm FormOf(ushort coral) => (CoralForm)((coral - BlockIds.Coral0) / CoralColors);

    public static ushort Coral(CoralForm form, int color) => (ushort)(BlockIds.Coral0 + (int)form * CoralColors + color);

    /// <summary>Pflanzen und Algen, die sich im Wasser wiegen; Tiere, Korallen und Holz stehen still.</summary>
    public static bool Sways(ushort id) => Is(id) && BlockRegistry.Get(id).Material == BlockMaterial.Plant || id is BlockIds.SeaAnemone or BlockIds.SeaPen || Nature.IsAnemone(id);

    /// <summary>Wächst über mehrere Blöcke hinauf: Stiel unter Stiel, oben eine Spitze.</summary>
    public static bool IsTall(ushort id) => id is BlockIds.Kelp or BlockIds.TallPondweed or BlockIds.Hornwort or BlockIds.ThongWeed
        or BlockIds.SpikedMilfoil or BlockIds.NorthernMilfoil or BlockIds.ParrotFeather;

    // ---------------- Bewegung im Bild ----------------

    /// <summary>
    /// Wiegen unter Wasser steht im Fach „Färbung“ der Ecken: <c>−(SwayCode + Strömung) − Anteil · 0,9</c>; Strömung 0 in stehendem Wasser, sonst die Kennung
    /// des Flusswassers + 1, der Anteil 0 am Fuß und 1 am freien Ende (<c>BlockMaterials</c>).
    /// </summary>
    public const float SwayCode = 20, SwayShare = 0.9f;

    /// <summary>Statt der Strömung: geht im Meer mit Ebbe und Flut, als Krone tief im Wasser oder als Pflanze, die auf dem Grund liegen bleibt, wenn er trockenfällt.</summary>
    public const int SwaySinks = 61, SwayLies = 62;

    public static float Sway(int stream, float share) => -(SwayCode + stream + 1) - System.Math.Clamp(share, 0, 1) * SwayShare;
}
