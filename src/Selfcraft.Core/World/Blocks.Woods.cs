using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockRegistry
{
    /// <summary>
    /// Vintage-Treue 8, Teil 1 (432–465): sieben Baumarten und zwei Bambusarten nach dem Vintage-Story-Wiki (Seite „Tree“), danach
    /// Bretter je Holzart (Seite „Planks“: zwölf Hölzer mit eigenen Brettern und gestapelter Bambus). Die Mittelmeerzypresse hat
    /// keinen gesetzten Stamm (ihr Stamm gibt nur Feuerholz), der Crimson-King-Ahorn hat Ahornholz und nur eigenes Laub. Bambus wächst
    /// als dünnes Rohr; mit dem Beil gibt jedes Rohrstück ein Bündel Bambusstangen. Herbstfarben hat nur die Sumpfzypresse
    /// (sie wirft die Nadeln ab), die übrigen neuen Arten bleiben grün (vorläufig).
    /// </summary>
    private static IEnumerable<BlockDef> WoodBlocks()
    {
        foreach (var t in new[]
                 {
                     (BlockIds.BaldCypressLog, BlockIds.BaldCypressLogPlaced, BlockIds.BaldCypressLeaves, "bald_cypress", "Sumpfzypressenstamm",
                         "Sumpfzypressennadeln", TileBaldCypressTop, TileBaldCypressSide, TileBaldCypressLeaves, true),
                     (BlockIds.MedCypressLog, (ushort)0, BlockIds.MedCypressLeaves, "med_cypress", "Mittelmeerzypressenstamm",
                         "Mittelmeerzypressenlaub", TileMedCypressTop, TileMedCypressSide, TileMedCypressLeaves, false),
                     (BlockIds.RedwoodLog, BlockIds.RedwoodLogPlaced, BlockIds.RedwoodLeaves, "redwood", "Mammutbaumstamm", "Mammutbaumnadeln",
                         TileRedwoodTop, TileRedwoodSide, TileRedwoodLeaves, false),
                     (BlockIds.KapokLog, BlockIds.KapokLogPlaced, BlockIds.KapokLeaves, "kapok", "Kapokstamm", "Kapoklaub",
                         TileKapokTop, TileKapokSide, TileKapokLeaves, false),
                     (BlockIds.EbonyLog, BlockIds.EbonyLogPlaced, BlockIds.EbonyLeaves, "ebony", "Ebenholzstamm", "Ebenholzlaub",
                         TileEbonyTop, TileEbonySide, TileEbonyLeaves, false),
                     (BlockIds.PurpleheartLog, BlockIds.PurpleheartLogPlaced, BlockIds.PurpleheartLeaves, "purpleheart", "Purpurherzstamm",
                         "Purpurherzlaub", TilePurpleheartTop, TilePurpleheartSide, TilePurpleheartLeaves, false),
                 })
        {
            var (log, placed, leaves, key, logName, leafName, top, side, leafTile, tinted) = t;
            // Wiki: der Stamm der Mittelmeerzypresse gibt beim Abbauen nur Feuerholz
            yield return Log(log, key + "_log", logName, log == BlockIds.MedCypressLog ? MoreWoods.ThinCypress : log, top, side);
            if (placed != 0) yield return Log(placed, key + "_log_placed", logName + " (gesetzt)", log, top, side);
            yield return Leaves(leaves, key + "_leaves", leafName, leafTile, tinted);
        }
        yield return Leaves(BlockIds.CrimsonKingLeaves, "crimson_king_leaves", "Crimson-King-Ahornlaub", TileCrimsonKingLeaves, false);
        foreach (var (stalk, leaves, key, name, top, side, leafTile) in new[]
                 {
                     (BlockIds.GreenBamboo, BlockIds.GreenBambooLeaves, "green_bamboo", "Grüner Bambus", TileGreenBambooTop, TileGreenBambooSide,
                         TileGreenBambooLeaves),
                     (BlockIds.BrownBamboo, BlockIds.BrownBambooLeaves, "brown_bamboo", "Brauner Bambus", TileBrownBambooTop, TileBrownBambooSide,
                         TileBrownBambooLeaves),
                 })
        {
            yield return new BlockDef(stalk, key, name, RenderKind.Model, true, 1f, ItemIds.BambooStakes, top, side, top)
                { Material = BlockMaterial.Wood, NeedsTool = true, Box = (5, 0, 5, 11, 16, 11) };
            yield return Leaves(leaves, key + "_leaves", name + " (Laub)", leafTile, false);
        }
        for (int i = 0; i < PlankWoods.Length; i++)
        {
            var (key, name) = PlankWoods[i];
            ushort id = (ushort)(BlockIds.BirchPlanks + i);
            int tile = TilePlanks1 + i;
            yield return new BlockDef(id, key, name, RenderKind.Opaque, true, 1.2f, id, tile, tile, tile) { Material = BlockMaterial.Wood };
        }
    }

    /// <summary>Bretter ab <see cref="BlockIds.BirchPlanks"/> in dieser Reihenfolge (Schlüssel, Name; eine Eigenschaft, weil die Blockliste
    /// vor den Feldern dieser Datei gebaut wird).</summary>
    private static (string Key, string Name)[] PlankWoods =>
    [
        ("birch_planks", "Birkenbretter"), ("pine_planks", "Kiefernbretter"), ("maple_planks", "Ahornbretter"), ("larch_planks", "Lärchenbretter"),
        ("walnut_planks", "Walnussbretter"), ("acacia_planks", "Akazienbretter"), ("bald_cypress_planks", "Sumpfzypressenbretter"),
        ("redwood_planks", "Mammutbaumbretter"), ("kapok_planks", "Kapokbretter"), ("ebony_planks", "Ebenholzbretter"),
        ("purpleheart_planks", "Purpurherzbretter"), ("stacked_bamboo", "Gestapelter Bambus"),
    ];

    /// <summary>Alle zwölf Bretter in der Reihenfolge ihrer Kacheln, die Eiche vorn.</summary>
    internal static (string Key, string Name)[] PlankNames => [("planks", "Eichenbretter"), .. PlankWoods];

    private static BlockDef Leaves(ushort id, string key, string name, int tile, bool tinted) =>
        new(id, key, name, RenderKind.Opaque, true, 0.3f, BlockIds.Air, tile, tile, tile)
            { LightOpacity = BlockDef.LeafOpacity, SeasonTinted = tinted, Material = BlockMaterial.Leaves };
}
