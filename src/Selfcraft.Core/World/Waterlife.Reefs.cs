using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Korallenfels in drei Farben: der feste Körper der Riffe, ein gewöhnlicher Block.</summary>
    public const ushort ReefRock = WaterlifeFrom + 17, ReefRockEnd = ReefRock + Waterlife.ReefRocks;

    // Haften an jeder festen Fläche: am Grund, an Wänden und unter Überhängen (Waterlife.Clings)
    public const ushort WallCoral = WaterlifeFrom + 32, SoftCoral = WaterlifeFrom + 33, Barnacles = WaterlifeFrom + 34, AlgaeTurf = WaterlifeFrom + 35;

    // Riff und kühles Meer
    public const ushort GiantClam = WaterlifeFrom + 36, TubeSponge = WaterlifeFrom + 37, TableCoral = WaterlifeFrom + 38, SugarKelp = WaterlifeFrom + 39, ThongWeed = WaterlifeFrom + 108;

    // Tiefer Meeresgrund und warme Schlote
    public const ushort SeaPen = WaterlifeFrom + 109, ColdCoral = WaterlifeFrom + 110, GlassSponge = WaterlifeFrom + 111, TubeWorms = WaterlifeFrom + 112, Vent = WaterlifeFrom + 113,
        VentStone = WaterlifeFrom + 114;

    // Flacher Seegrund
    public const ushort Shoreweed = WaterlifeFrom + 115;

    // Auf dem Wasser und am Ufer: Diese Blöcke stehen über dem Wasserspiegel wie Seerosen und Schilf (Waterlife.Floats, Waterlife.Emerges)
    public const ushort WaterSoldier = WaterlifeFrom + 116, Duckweed = WaterlifeFrom + 117, YellowLily = WaterlifeFrom + 118, Sargassum = WaterlifeFrom + 119,
        WaterPlantain = WaterlifeFrom + 120, Sedge = WaterlifeFrom + 121;
}

// Riffe, Tiefsee und was auf dem Wasser schwimmt: die Arten, die nach den ersten der Gruppe dazukamen, und wie sie sich halten
public static partial class Waterlife
{
    public const int ReefRocks = 3;

    /// <summary>Eigenschaft statt Feld: <see cref="Kinds"/> steht in der anderen Datei und könnte sonst vor diesem Feld entstehen.</summary>
    private static ModernKind[] Later =>
    [
        Rock(BlockIds.ReefRock, "reef_rock_rose", "Korallenfels, altrosa", TileReefRose, 1.6f),
        Rock((ushort)(BlockIds.ReefRock + 1), "reef_rock_ochre", "Korallenfels, ocker", TileReefOchre, 1.6f),
        Rock((ushort)(BlockIds.ReefRock + 2), "reef_rock_violet", "Korallenfels, violett", TileReefViolet, 1.6f),
        Bed(BlockIds.WallCoral, "wall_coral", "Krustenkorallen", TileCoral0 + 4, 0.5f, 8, BlockMaterial.Stone),
        Bed(BlockIds.SoftCoral, "soft_coral", "Weichkoralle", TileSoftCoral, 0.3f, 12, BlockMaterial.Plant),
        Animal(BlockIds.Barnacles, "barnacles", "Seepocken", TileBarnacle, 0.6f, 3),
        Plant(BlockIds.AlgaeTurf, "algae_turf", "Algenrasen", TileTurf),
        Animal(BlockIds.GiantClam, "giant_clam", "Riesenmuschel", TileClamMantle, 0.9f, 9),
        Animal(BlockIds.TubeSponge, "tube_sponge", "Röhrenschwamm", TileTubeSponge, 0.4f, 15),
        Bed(BlockIds.TableCoral, "table_coral", "Tischkoralle", TileCoral0 + 11, 1f, 12, BlockMaterial.Stone),
        Plant(BlockIds.SugarKelp, "sugar_kelp", "Zuckertang", TileSugarKelp),
        Plant(BlockIds.ThongWeed, "thong_weed", "Riementang", TileKelpStem),
        Animal(BlockIds.SeaPen, "sea_pen", "Seefeder", TileSeaPen, 0.3f, 14),
        Bed(BlockIds.ColdCoral, "cold_coral", "Kaltwasserkoralle", TileCrowfootBloom, 0.8f, 12, BlockMaterial.Stone),
        Animal(BlockIds.GlassSponge, "glass_sponge", "Glasschwamm", TileGlassSponge, 0.4f, 14),
        Glowing(Animal(BlockIds.TubeWorms, "tube_worms", "Röhrenwürmer", TileCrowfootBloom, 0.5f, 14), WormLight),
        Glowing(Bed(BlockIds.Vent, "vent", "Warmer Schlot", TileVentStone, 2f, 16, BlockMaterial.Stone), VentLight),
        Rock(BlockIds.VentStone, "vent_stone", "Schlotgestein", TileVentStone, 2.2f),
        Plant(BlockIds.Shoreweed, "shoreweed", "Strandling", TileRiverGrass),
        Afloat(BlockIds.WaterSoldier, "water_soldier", "Krebsschere", TileRiverGrass, 4),
        Afloat(BlockIds.Duckweed, "duckweed", "Wasserlinsen", TileDuckweed, 1),
        Afloat(BlockIds.YellowLily, "yellow_lily", "Teichrose", TilePlantain, 4),
        Afloat(BlockIds.Sargassum, "sargassum", "Treibtang", TileWrack, 3),
        Afloat(BlockIds.WaterPlantain, "water_plantain", "Froschlöffel", TilePlantain, 14),
        Afloat(BlockIds.Sedge, "sedge", "Segge", TileRiverGrass, 14),
    ];

    /// <summary>Licht der Röhrenwürmer und der Schlote: Es reicht nur wenige Blöcke weit, ist in der dunklen Tiefe aber von fern zu sehen.</summary>
    public const byte WormLight = 7, VentLight = 13;

    /// <summary>
    /// So hell glimmt diese Kachel von selbst (0 bis 1, sonst 0): die Kronen der Röhrenwürmer und die Fiedern der Seefedern. Das ist nur Bild und
    /// beleuchtet nichts; in der dunklen Tiefe sieht man sie dadurch auch ohne Lampe.
    /// </summary>
    public static float Glimmer(ushort id, int tile) => id switch
    {
        BlockIds.TubeWorms when tile == Tile(TileRedAlgae) => 0.85f,
        BlockIds.SeaPen when tile == Tile(TileSeaPen) => 0.66f,
        _ => 0,
    };

    /// <summary>Fester Fels unter Wasser: ein voller Block, kein Wasser.</summary>
    private static ModernKind Rock(ushort id, string key, string name, int tile, float hardness) => new(id, key, name)
    {
        Render = RenderKind.Opaque, Hardness = hardness, Material = BlockMaterial.Stone, Interactable = false, Tile = tile,
    };

    private static ModernKind Glowing(ModernKind kind, byte light) => kind with { Tune = (d, n) => kind.Tune!(d, n) with { LightEmission = light } };

    /// <summary>Schwimmt auf dem Wasser oder ragt daraus auf: ein Block über dem Wasserspiegel, der selbst kein Wasser ist.</summary>
    private static ModernKind Afloat(ushort id, string key, string name, int tile, byte high) => new(id, key, name)
    {
        Solid = false, Hardness = 0.05f, Material = BlockMaterial.Plant, Interactable = false, Tile = tile,
        Tune = (d, _) => d with { NeedsSupport = true, Replaceable = true, Box = (1, 0, 1, 15, high, 15) },
    };

    // ---------------- Wer wo hält ----------------

    /// <summary>
    /// Steht dieser Block der Gruppe im Wasser? Dann ist er zugleich Quellwasser. Fester Fels und alles, was auf dem Wasser schwimmt (hinten in der
    /// Gruppe), ist es nicht. Nur Zahlen, denn jede Frage nach Wasser kommt hier vorbei.
    /// </summary>
    public static bool Is(ushort id) =>
        id is >= BlockIds.WaterlifeFrom and <= BlockIds.Shoreweed and not (>= BlockIds.ReefRock and < BlockIds.ReefRockEnd) and not BlockIds.VentStone
        || Content.SkyIds.IsFlotsam(id) // Funde im Watt (Paket Weather)
        || Nature.IsWet(id); // die später dazugekommenen Arten: ein zweiter Bereich, denn die Gruppe hier ist voll

    public static bool IsReefRock(ushort id) => id is >= BlockIds.ReefRock and < BlockIds.ReefRockEnd || Nature.IsReefRock(id);

    /// <summary>Liegt auf der Wasserfläche: Krebsschere, Wasserlinsen, Teichrose, Treibtang.</summary>
    public static bool Floats(ushort id) => id is >= BlockIds.WaterSoldier and <= BlockIds.Sargassum;

    /// <summary>Wurzelt am Ufer oder im flachen Wasser und ragt über die Fläche: Froschlöffel und Segge.</summary>
    public static bool Emerges(ushort id) => id is BlockIds.WaterPlantain or BlockIds.Sedge;

    /// <summary>Gehört über den Wasserspiegel, nicht ins Wasser.</summary>
    public static bool IsAfloat(ushort id) => Floats(id) || Emerges(id);

    /// <summary>Haftet an jeder festen Fläche, auch an Wänden und unter Überhängen; das Bild richtet sich nach ihr.</summary>
    public static bool Clings(ushort id) => id is >= BlockIds.WallCoral and <= BlockIds.AlgaeTurf || Nature.IsGrowth(id);

    private static readonly (int X, int Y, int Z)[] Around = [(0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0)];

    /// <summary>
    /// Kann der Block an dieser Stelle stehen: auf festem Grund, hohe Pflanzen auch auf sich selbst, Haftendes an jeder festen Fläche, Schwimmendes auf
    /// Wasser, Froschlöffel und Seggen an Land oder in einem Block tiefem Wasser?
    /// </summary>
    public static bool Holds(IBlockAccess world, BlockPos pos, ushort id)
    {
        ushort below = world.GetBlock(pos.X, pos.Y - 1, pos.Z);
        if (Floats(id)) return BlockRegistry.IsStillWater(below);
        if (Emerges(id)) return BlockRegistry.CanSupport(below) || BlockRegistry.IsStillWater(below) && BlockRegistry.CanSupport(world.GetBlock(pos.X, pos.Y - 2, pos.Z));
        if (BlockRegistry.CanSupport(below) || IsTall(id) && below == id) return true;
        if (!Clings(id)) return false;
        foreach (var (dx, dy, dz) in Around)
            if (BlockRegistry.CanSupport(world.GetBlock(pos.X + dx, pos.Y + dy, pos.Z + dz))) return true;
        return false;
    }

    /// <summary>Steinflächen der Gruppe lassen sich drehen und spiegeln, damit man keine Kachel wiedererkennt (<c>TextureAtlas.Orientation</c>).</summary>
    public static int? Turns(int tile) => tile == Tile(TileReefRose) || tile == Tile(TileReefOchre) || tile == Tile(TileReefViolet) || tile == Tile(TileVentStone) ? 2 : Nature.Turns(tile);
}
