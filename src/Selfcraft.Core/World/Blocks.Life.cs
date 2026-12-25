using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockRegistry
{
    /// <summary>
    /// Vintage-Treue 6, Teil 4: Birke und Kiefer (245–250) wie der Eichenstamm, mit eigenem gesetztem Stamm (gehört zu keinem Baum);
    /// das Kiefernlaub bleibt im Winter grün. Zwiebel, Rübe und Roggen (251–262) mit je vier Stufen. Vintage-Treue 7, Teil 1:
    /// Ahorn, Lärche, Walnuss, Akazie (263–274), Kohl, Pastinake, Sojabohne, Erdnuss, Amaranth, Sonnenblume (275–298).
    /// </summary>
    private static IEnumerable<BlockDef> LifeBlocks()
    {
        yield return Log(BlockIds.BirchLog, "birch_log", "Birkenstamm", BlockIds.BirchLog, TileBirchTop, TileBirchSide);
        yield return Log(BlockIds.BirchLogPlaced, "birch_log_placed", "Birkenstamm (gesetzt)", BlockIds.BirchLog, TileBirchTop, TileBirchSide);
        yield return new BlockDef(BlockIds.BirchLeaves, "birch_leaves", "Birkenlaub", RenderKind.Opaque, true, 0.3f, BlockIds.Air,
            TileBirchLeaves, TileBirchLeaves, TileBirchLeaves) { LightOpacity = BlockDef.LeafOpacity, SeasonTinted = true, Material = BlockMaterial.Leaves };
        yield return Log(BlockIds.PineLog, "pine_log", "Kiefernstamm", BlockIds.PineLog, TilePineTop, TilePineSide);
        yield return Log(BlockIds.PineLogPlaced, "pine_log_placed", "Kiefernstamm (gesetzt)", BlockIds.PineLog, TilePineTop, TilePineSide);
        yield return new BlockDef(BlockIds.PineLeaves, "pine_leaves", "Kiefernnadeln", RenderKind.Opaque, true, 0.3f, BlockIds.Air,
            TilePineLeaves, TilePineLeaves, TilePineLeaves) { LightOpacity = BlockDef.LeafOpacity, Material = BlockMaterial.Leaves };
        foreach (var d in CropStages(BlockIds.Onion0, "onion", "Zwiebelpflanze", TileOnion0, ItemIds.OnionSeeds)) yield return d;
        foreach (var d in CropStages(BlockIds.Turnip0, "turnip", "Rübenpflanze", TileTurnip0, ItemIds.TurnipSeeds)) yield return d;
        foreach (var d in CropStages(BlockIds.Rye0, "rye", "Roggen", TileRye0, ItemIds.RyeSeeds)) yield return d;

        // Vintage-Treue 7, Teil 1: Ahorn und Walnuss färben sich im Herbst, die Lärche wirft die Nadeln (gelb), die Akazie bleibt grün
        foreach (var t in new[]
                 {
                     (BlockIds.MapleLog, BlockIds.MapleLogPlaced, BlockIds.MapleLeaves, "maple", "Ahornstamm", "Ahornlaub", TileMapleTop, TileMapleSide, TileMapleLeaves, true),
                     (BlockIds.LarchLog, BlockIds.LarchLogPlaced, BlockIds.LarchLeaves, "larch", "Lärchenstamm", "Lärchennadeln", TileLarchTop, TileLarchSide, TileLarchLeaves, true),
                     (BlockIds.WalnutLog, BlockIds.WalnutLogPlaced, BlockIds.WalnutLeaves, "walnut", "Walnussstamm", "Walnusslaub", TileWalnutTop, TileWalnutSide, TileWalnutLeaves, true),
                     (BlockIds.AcaciaLog, BlockIds.AcaciaLogPlaced, BlockIds.AcaciaLeaves, "acacia", "Akazienstamm", "Akazienlaub", TileAcaciaTop, TileAcaciaSide, TileAcaciaLeaves, false),
                 })
        {
            var (log, placed, leaves, key, logName, leafName, top, side, leafTile, tinted) = t;
            yield return Log(log, key + "_log", logName, log, top, side);
            yield return Log(placed, key + "_log_placed", logName + " (gesetzt)", log, top, side);
            yield return new BlockDef(leaves, key + "_leaves", leafName, RenderKind.Opaque, true, 0.3f, BlockIds.Air, leafTile, leafTile, leafTile)
                { LightOpacity = BlockDef.LeafOpacity, SeasonTinted = tinted, Material = BlockMaterial.Leaves };
        }
        foreach (var d in CropStages(BlockIds.Cabbage0, "cabbage", "Kohl", TileCabbage0, ItemIds.CabbageSeeds)) yield return d;
        foreach (var d in CropStages(BlockIds.Parsnip0, "parsnip", "Pastinake", TileParsnip0, ItemIds.ParsnipSeeds)) yield return d;
        foreach (var d in CropStages(BlockIds.Soybean0, "soybean", "Sojabohne", TileSoybean0, ItemIds.SoybeanSeeds)) yield return d;
        foreach (var d in CropStages(BlockIds.Peanut0, "peanut", "Erdnuss", TilePeanut0, ItemIds.PeanutSeeds)) yield return d;
        foreach (var d in CropStages(BlockIds.Amaranth0, "amaranth", "Amaranth", TileAmaranth0, ItemIds.AmaranthSeeds)) yield return d;
        foreach (var d in CropStages(BlockIds.Sunflower0, "sunflower", "Sonnenblume", TileSunflower0, ItemIds.SunflowerSeeds)) yield return d;
    }

    private static BlockDef Log(ushort id, string key, string name, ushort drop, int top, int side) =>
        new(id, key, name, RenderKind.Opaque, true, 1.5f, drop, top, side, top) { Material = BlockMaterial.Wood, NeedsTool = true };
}
