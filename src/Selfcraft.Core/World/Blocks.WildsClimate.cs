namespace Selfcraft.Core.World;

// Wildnis, Gruppe Klimazonen: Blöcke der Klimazonen (Wüste, Savanne, Heide, Tundra, Eis)
public static partial class BlockIds
{
    /// <summary>Zahl der Blöcke dieser Gruppe; Kennungen ab <see cref="ClimateFrom"/>.</summary>
    public const int ClimateCount = 24;

    // Böden
    public const ushort Firn = ClimateFrom, Ice = ClimateFrom + 1, SnowyIce = ClimateFrom + 2, StonySand = ClimateFrom + 3, CrackedEarth = ClimateFrom + 4,
        HeathSoil = ClimateFrom + 5, MossGround = ClimateFrom + 6, LichenGround = ClimateFrom + 7, DryTurf = ClimateFrom + 8;

    // Wüste und Savanne: der Säulenkaktus steht aus Gliedern übereinander (Stamm, ein Glied mit Armen, Kuppe)
    public const ushort CactusStem = ClimateFrom + 9, CactusArms = ClimateFrom + 10, CactusTop = ClimateFrom + 11, BarrelCactus = ClimateFrom + 12,
        PricklyPear = ClimateFrom + 13, OrganCactus = ClimateFrom + 14, DryShrub = ClimateFrom + 15, DryGrassTuft = ClimateFrom + 16, SavannaGrass = ClimateFrom + 17;

    // Heide und Tundra
    public const ushort Heather = ClimateFrom + 18, Broom = ClimateFrom + 19, SilverGrass = ClimateFrom + 20, DwarfShrub = ClimateFrom + 21,
        CottonGrass = ClimateFrom + 22, Lichen = ClimateFrom + 23;

    /// <summary>Böden der Klimazonen, auf denen lose Steine, Feuerstein und Erzhinweise liegen wie auf Gras und Sand.</summary>
    public static bool IsClimateGround(ushort id) => id >= StonySand && id <= DryTurf;

    /// <summary>Bewachsener Boden: Gras, Heide, Moos, Flechte, dürres Gras, bewachsener Torf. Einblockhohe Stufen darin sind ganz bewachsen.</summary>
    public static bool IsTurf(ushort id) => IsSward(id) || id >= HeathSoil && id <= DryTurf || id == SparsePeat;

    /// <summary>Grasnarbe: Gras jeder Stufe und Waldboden, der unter Laub und Nadeln daraus besteht.</summary>
    public static bool IsSward(ushort id) => Soil.IsGrass(id) || Meadow.IsFloor(id);

    /// <summary>Boden, vor dem eine Stufe bewachsen aussieht: <see cref="IsTurf"/>, die kahlen Böden der Klimazonen und Torf.</summary>
    public static bool IsLandCover(ushort id) => IsSward(id) || IsClimateGround(id) || IsPeat(id);

    /// <summary>
    /// Fruchtbarkeitsstufe der Klimaböden (<see cref="Soil.Percent"/>), −1 für alles andere. Nach den Stufen aus Vintage Story: Heide, Flechte
    /// und rissige Erde sehr arm (5 %), dürres Gras und Moos arm (25 %). Sand, steiniger Sand und Firn tragen keinen Acker.
    /// </summary>
    public static int ClimateTier(ushort id) => id switch
    {
        HeathSoil or LichenGround or CrackedEarth => 0,
        MossGround or DryTurf => 1,
        _ => Meadow.IsFloor(id) ? Meadow.FloorTier : -1,
    };

    /// <summary>Eis über Wasser: aufgehackt wird es wieder Wasser.</summary>
    public static bool IsIce(ushort id) => id is Ice or SnowyIce;

    /// <summary>Kakteen; sie stechen, wenn man sie berührt.</summary>
    public static bool IsCactus(ushort id) => id >= CactusStem && id <= OrganCactus;

    /// <summary>Glieder eines Säulenkaktus: hackt man eines ab, fällt alles darüber.</summary>
    public static bool IsColumnCactus(ushort id) => id >= CactusStem && id <= CactusTop || Content.FloraIds.IsColumn(id); // auch Saguaro und Baumfarn

    /// <summary>Nur in der Welt, nicht als Gegenstand zu bekommen: Böden geben Sand oder Erde, Pflanzen geben Stöcke, Trockengras oder Beeren.</summary>
    private static bool ClimateOnly(ushort id) => true;
}

public static partial class BlockRegistry
{
    /// <summary>Zahl der Kacheln dieser Gruppe ab <see cref="TileClimate0"/>, gemalt in <c>TextureAtlas.WildsClimate.cs</c>.</summary>
    public const int ClimateTiles = (int)ClimateTile.Count;

    /// <summary>Kachel der Gruppe im Atlas.</summary>
    internal static int Tile(ClimateTile t) => TileClimate0 + (int)t;

    /// <summary>Härte (Sekunden mit der Hand) der Böden und Pflanzen; Eis hackt die Spitzhacke am schnellsten.</summary>
    private const float SoftGround = 0.75f, IceHardness = 2.2f, CactusHardness = 0.9f;

    /// <summary>So stark dämpft Eis das Licht: darunter ist es dämmrig, nicht schwarz.</summary>
    private const byte IceOpacity = 2;

    private static IEnumerable<BlockDef> ClimateBlocks()
    {
        BlockDef Ground(ushort id, string key, string name, ushort drop, ClimateTile top, ClimateTile side, int bottom) =>
            new(id, key, name, RenderKind.Opaque, true, SoftGround, drop, Tile(top), Tile(side), bottom) { Material = BlockMaterial.Soil };
        BlockDef Frozen(ushort id, string key, string name, ClimateTile top) =>
            new(id, key, name, RenderKind.Opaque, true, IceHardness, BlockIds.Air, Tile(top), Tile(ClimateTile.IceSide), Tile(ClimateTile.IceTop))
                { Material = BlockMaterial.Stone, LightOpacity = IceOpacity };
        BlockDef Cactus(ushort id, string key, string name, byte inset, byte height) =>
            new(id, key, name, RenderKind.Model, true, CactusHardness, BlockIds.Air, Tile(ClimateTile.CactusCap), Tile(ClimateTile.CactusSkin), Tile(ClimateTile.CactusCap))
                { Material = BlockMaterial.Plant, NeedsSupport = true, Box = (inset, 0, inset, (byte)(16 - inset), height, (byte)(16 - inset)) };
        BlockDef Plant(ushort id, string key, string name, ClimateTile tile, byte inset, byte height) =>
            new(id, key, name, RenderKind.Model, false, 0.05f, BlockIds.Air, Tile(tile), Tile(tile), Tile(tile))
                { Material = BlockMaterial.Plant, NeedsSupport = true, Replaceable = true, Box = (inset, 0, inset, (byte)(16 - inset), height, (byte)(16 - inset)) };

        ushort Earth(ushort id) => Soil.Dirt(BlockIds.ClimateTier(id)); // Erde derselben Fruchtbarkeit
        return
        [
            Ground(BlockIds.Firn, "firn", "Firn", BlockIds.Air, ClimateTile.FirnTop, ClimateTile.FirnSide, Tile(ClimateTile.FirnSide)),
            Frozen(BlockIds.Ice, "ice", "Eis", ClimateTile.IceTop),
            Frozen(BlockIds.SnowyIce, "snowy_ice", "Verschneites Eis", ClimateTile.SnowyIceTop),
            Ground(BlockIds.StonySand, "stony_sand", "Steiniger Sand", BlockIds.Sand, ClimateTile.StonySand, ClimateTile.StonySand, TileSand),
            Ground(BlockIds.CrackedEarth, "cracked_earth", "Rissige Erde", Earth(BlockIds.CrackedEarth), ClimateTile.CrackedTop, ClimateTile.CrackedSide, TileSoil0),
            Ground(BlockIds.HeathSoil, "heath_soil", "Heideboden", Earth(BlockIds.HeathSoil), ClimateTile.HeathTop, ClimateTile.HeathSide, TileSoil0),
            Ground(BlockIds.MossGround, "moss_ground", "Moosboden", Earth(BlockIds.MossGround), ClimateTile.MossTop, ClimateTile.MossSide, TileSoil0),
            Ground(BlockIds.LichenGround, "lichen_ground", "Flechtenboden", Earth(BlockIds.LichenGround), ClimateTile.LichenTop, ClimateTile.LichenSide, TileSoil0),
            Ground(BlockIds.DryTurf, "dry_turf", "Dürrer Grasboden", Earth(BlockIds.DryTurf), ClimateTile.DryTurfTop, ClimateTile.DryTurfSide, TileSoil0),

            Cactus(BlockIds.CactusStem, "cactus_stem", "Säulenkaktus", 3, 16),
            Cactus(BlockIds.CactusArms, "cactus_arms", "Säulenkaktus", 3, 16),
            Cactus(BlockIds.CactusTop, "cactus_top", "Säulenkaktus", 3, 12),
            Cactus(BlockIds.BarrelCactus, "barrel_cactus", "Kugelkaktus", 3, 8),
            Cactus(BlockIds.PricklyPear, "prickly_pear", "Feigenkaktus", 3, 14),
            Cactus(BlockIds.OrganCactus, "organ_cactus", "Orgelkaktus", 2, 16),
            Plant(BlockIds.DryShrub, "dry_shrub", "Dürrer Strauch", ClimateTile.DryShrub, 2, 13),
            Plant(BlockIds.DryGrassTuft, "dry_grass_tuft", "Dürres Grasbüschel", ClimateTile.DryGrass, 3, 9),
            Plant(BlockIds.SavannaGrass, "savanna_grass", "Savannengras", ClimateTile.SavannaGrass, 1, 16) with { Hardness = 0.25f }, // wie hohes Gras
            Plant(BlockIds.Heather, "heather", "Heidekraut", ClimateTile.Heather, 1, 8),
            Plant(BlockIds.Broom, "broom", "Ginster", ClimateTile.Broom, 1, 16),
            Plant(BlockIds.SilverGrass, "silver_grass", "Silbergras", ClimateTile.SilverGrass, 3, 8),
            Plant(BlockIds.DwarfShrub, "dwarf_shrub", "Zwergstrauch", ClimateTile.DwarfShrub, 1, 6),
            Plant(BlockIds.CottonGrass, "cotton_grass", "Wollgras", ClimateTile.CottonGrass, 2, 12),
            Plant(BlockIds.Lichen, "reindeer_lichen", "Rentierflechte", ClimateTile.LichenTuft, 2, 5),
        ];
    }
}

/// <summary>Kacheln der Klimazonen in der Reihenfolge im Atlas.</summary>
internal enum ClimateTile
{
    // Böden (oben, Seite)
    FirnTop, FirnSide, IceTop, IceSide, SnowyIceTop, StonySand, CrackedTop, CrackedSide, HeathTop, HeathSide, MossTop, MossSide, LichenTop, LichenSide,
    DryTurfTop, DryTurfSide,
    // Kakteen
    CactusSkin, CactusCap, CactusFlower, PearPad, PearFruit,
    // ausgeschnittene Pflanzen
    DryShrub, DryGrass, SavannaGrass, SilverGrass, CottonGrass, Heather, HeatherTop, Broom, DwarfShrub, DwarfShrubTop, LichenTuft,
    Count,
}
