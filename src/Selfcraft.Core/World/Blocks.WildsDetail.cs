using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

// Wildnis, Gruppe Kleinformen: Blöcke der kleinen Formen auf dem Boden (Felsbrocken, Geröll, liegende Stämme, Stümpfe, Strandgut …)
public static partial class BlockIds
{
    /// <summary>
    /// Findling: je altes Gestein (Reihenfolge <see cref="BlockRegistry.StainedRocks"/>) kahl und bemoost. Volle Würfel mit
    /// verwitterter Oberfläche, vom einzelnen Brocken bis zum Felsblock aus hundert; der Kern großer Findlinge ist das Gestein selbst.
    /// </summary>
    public const ushort Erratic0 = DetailFrom;

    /// <summary>Geröll, ein Häufchen faustgroßer Steine, je Gestein.</summary>
    public const ushort Rubble0 = Erratic0 + 2 * WildRocks;

    /// <summary>Liegende Stämme: je Holzart (<see cref="WildWood"/>) längs X und Z, dann dieselben bemoost.</summary>
    public const ushort FallenLog0 = Rubble0 + WildRocks;

    /// <summary>Angeschwemmter Stamm am Strand, längs X und Z.</summary>
    public const ushort DriftLog = FallenLog0 + 4 * WildWood.Count;

    /// <summary>Baumstümpfe: je Holzart ein fester und ein morscher.</summary>
    public const ushort Stump0 = DriftLog + 2;

    /// <summary>Hochgeklappter Wurzelballen am Ende eines umgestürzten Stamms, der längs X oder Z liegt.</summary>
    public const ushort RootPlate = Stump0 + 2 * WildWood.Count;

    public const ushort BrushPile = RootPlate + 2, FallenBranch = BrushPile + 1, Shells = BrushPile + 2, Driftwood = BrushPile + 3,
        Pebbles = BrushPile + 4, Molehill = BrushPile + 5;

    /// <summary>Zahl der alten Gesteine, deren Brocken und Geröll hier stehen; die der neuen stehen in <see cref="Rocks"/>.</summary>
    public const int WildRocks = 6;

    /// <summary>Zahl der Blöcke dieser Gruppe; Kennungen ab <see cref="DetailFrom"/>.</summary>
    public const int DetailCount = Molehill + 1 - DetailFrom;

    /// <summary>Nur in der Welt, nicht als Gegenstand zu bekommen.</summary>
    private static bool DetailOnly(ushort id) => true;

    public static bool IsErratic(ushort id) => id >= Erratic0 && id < Rubble0 || Rocks.IsErratic(id);

    public static bool IsMossyErratic(ushort id) => IsErratic(id) && (id - (MoreRocks.IsErratic(id) ? MoreRocks.Erratic(0, false) : StoneRocks.IsErratic(id) ? StoneRocks.Erratic0 : Rocks.IsErratic(id) ? Rocks.Erratic0 : Erratic0)) % 2 == 1;

    /// <summary>Gestein eines Findlings oder von Geröll, Stelle in <see cref="BlockRegistry.StainedRocks"/>.</summary>
    public static int RockIn(ushort id) => MoreRocks.RockIn(id) is var more and >= 0 ? Rocks.Count + more : StoneRocks.IsErratic(id) ? Rocks.Grouped + (id - StoneRocks.Erratic0) / 2 : StoneRocks.IsRubble(id) ? Rocks.Grouped + id - StoneRocks.Rubble0
        : Rocks.IsErratic(id) ? WildRocks + (id - Rocks.Erratic0) / 2 : Rocks.IsRubble(id) ? WildRocks + id - Rocks.Rubble0
        : id < Rubble0 ? (id - Erratic0) / 2 : id - Rubble0;

    /// <summary>Block, den der Flächenbau mit seinesgleichen zu einer gerundeten Masse verschmilzt: der Wurzelballen.</summary>
    public static bool IsRounded(ushort id) => id is RootPlate or RootPlate + 1;

    public static bool IsRubble(ushort id) => id >= Rubble0 && id < FallenLog0 || Rocks.IsRubble(id);

    /// <summary>Liegender Stamm im Wald (nicht das Treibholz).</summary>
    public static bool IsFallenLog(ushort id) => id >= FallenLog0 && id < DriftLog;

    public static bool IsStump(ushort id) => id >= Stump0 && id < RootPlate;

    /// <summary>Findling aus diesem Gestein (anderer Fels wird zu gewöhnlichem Stein).</summary>
    public static ushort ErraticOf(ushort rock, bool mossy) => MoreRocks.IndexOf(rock) is var more and >= 0 ? MoreRocks.Erratic(more, mossy) : RockIndex(rock) >= Rocks.Grouped ? StoneRocks.Erratic(RockIndex(rock) - Rocks.Grouped, mossy) :
        (ushort)((RockIndex(rock) is var i && i < WildRocks ? Erratic0 + 2 * i : Rocks.Erratic0 + 2 * (i - WildRocks)) + (mossy ? 1 : 0));

    public static ushort RubbleOf(ushort rock) => MoreRocks.IndexOf(rock) is var more and >= 0 ? MoreRocks.Rubble(more) : RockIndex(rock) >= Rocks.Grouped ? StoneRocks.Rubble(RockIndex(rock) - Rocks.Grouped)
        : (ushort)(RockIndex(rock) is var i && i < WildRocks ? Rubble0 + i : Rocks.Rubble0 + i - WildRocks);

    private static int RockIndex(ushort rock) => System.Math.Max(0, System.Array.IndexOf(BlockRegistry.StainedRocks, rock));

    /// <summary>Liegender Stamm der Holzart Nummer <paramref name="wood"/>, längs Z oder längs X.</summary>
    public static ushort FallenLogOf(int wood, bool alongZ, bool mossy) => (ushort)(FallenLog0 + 4 * wood + (mossy ? 2 : 0) + (alongZ ? 1 : 0));

    public static ushort StumpOf(int wood, bool rotten) => (ushort)(Stump0 + 2 * wood + (rotten ? 1 : 0));
}

/// <summary>
/// Hölzer, aus denen Stämme im Wald liegen und Stümpfe stehen: alle Baumarten mit eigenem Holz. Bambus hat keinen Stamm, der
/// Crimson-King-Ahorn hat Ahornholz.
/// </summary>
public static class WildWood
{
    public const int Count = 13;

    /// <summary>Nummer des Holzes einer Baumart, −1 beim Bambus.</summary>
    public static int Of(TreeKind kind) => kind switch
    {
        TreeKind.CrimsonKing => (int)TreeKind.Maple,
        TreeKind.GreenBamboo or TreeKind.BrownBamboo => -1,
        _ => (int)kind,
    };

    /// <summary>
    /// Schlüssel, Name vor „-stamm“ und „-stumpf“, gewachsener Stamm, was er gibt, und die Kacheln von Schnitt und Rinde. Eine Funktion,
    /// kein Feld: die Blockliste entsteht vor den Feldern der Kacheln und darf sie nicht nachschlagen.
    /// </summary>
    public static (string Key, string Name, ushort Log, ushort Drop, int Cut, int Bark) Look(int wood) => (TreeKind)wood switch
    {
        TreeKind.Oak => ("oak", "Eichen", BlockIds.Log, BlockIds.Log, BlockRegistry.TileLogTop, BlockRegistry.TileLogSide),
        TreeKind.Birch => ("birch", "Birken", BlockIds.BirchLog, BlockIds.BirchLog, BlockRegistry.TileBirchTop, BlockRegistry.TileBirchSide),
        TreeKind.Pine => ("pine", "Kiefern", BlockIds.PineLog, BlockIds.PineLog, BlockRegistry.TilePineTop, BlockRegistry.TilePineSide),
        TreeKind.Maple => ("maple", "Ahorn", BlockIds.MapleLog, BlockIds.MapleLog, BlockRegistry.TileMapleTop, BlockRegistry.TileMapleSide),
        TreeKind.Larch => ("larch", "Lärchen", BlockIds.LarchLog, BlockIds.LarchLog, BlockRegistry.TileLarchTop, BlockRegistry.TileLarchSide),
        TreeKind.Walnut => ("walnut", "Walnuss", BlockIds.WalnutLog, BlockIds.WalnutLog, BlockRegistry.TileWalnutTop, BlockRegistry.TileWalnutSide),
        TreeKind.Acacia => ("acacia", "Akazien", BlockIds.AcaciaLog, BlockIds.AcaciaLog, BlockRegistry.TileAcaciaTop, BlockRegistry.TileAcaciaSide),
        TreeKind.BaldCypress => ("bald_cypress", "Sumpfzypressen", BlockIds.BaldCypressLog, BlockIds.BaldCypressLog,
            BlockRegistry.TileBaldCypressTop, BlockRegistry.TileBaldCypressSide),
        // der Stamm der Mittelmeerzypresse gibt auch stehend nur Feuerholz
        TreeKind.MedCypress => ("med_cypress", "Mittelmeerzypressen", BlockIds.MedCypressLog, ItemIds.Firewood,
            BlockRegistry.TileMedCypressTop, BlockRegistry.TileMedCypressSide),
        TreeKind.Redwood => ("redwood", "Mammutbaum", BlockIds.RedwoodLog, BlockIds.RedwoodLog, BlockRegistry.TileRedwoodTop, BlockRegistry.TileRedwoodSide),
        TreeKind.Kapok => ("kapok", "Kapok", BlockIds.KapokLog, BlockIds.KapokLog, BlockRegistry.TileKapokTop, BlockRegistry.TileKapokSide),
        TreeKind.Ebony => ("ebony", "Ebenholz", BlockIds.EbonyLog, BlockIds.EbonyLog, BlockRegistry.TileEbonyTop, BlockRegistry.TileEbonySide),
        TreeKind.Purpleheart => ("purpleheart", "Purpurherz", BlockIds.PurpleheartLog, BlockIds.PurpleheartLog,
            BlockRegistry.TilePurpleheartTop, BlockRegistry.TilePurpleheartSide),
        _ => throw new System.ArgumentOutOfRangeException(nameof(wood)),
    };
}

/// <summary>Was die kleinen Formen beim Abbauen geben, wo es mehr ist als der eine Gegenstand aus <see cref="BlockDef.Drop"/>.</summary>
public static class DetailDrops
{
    /// <summary>
    /// Beute eines Blocks der Gruppe Kleinformen, oder null (dann gilt <see cref="BlockDef.Drop"/>). Es gibt nur vorhandene Gegenstände; ein
    /// Stamm gibt vier Feuerholz, ein Stumpf höchstens halb so viel (Mengen vorläufig von Claude).
    /// </summary>
    public static List<ItemStack>? Roll(ushort id, Random rng)
    {
        List<ItemStack> Some(params (ushort Id, double Avg, double Var)[] parts)
        {
            var list = new List<ItemStack>();
            foreach (var (item, avg, var) in parts)
                if (BlockDrops.Amount(rng, avg, var) is > 0 and var n) list.Add(new ItemStack(item, n));
            return list;
        }

        if (BlockIds.IsRubble(id)) return Some((ItemIds.StoneChunk, 2, 1));
        if (BlockIds.IsStump(id))
            return (id - BlockIds.Stump0) % 2 == 1 ? Some((ItemIds.Stick, 1.5, 0.5)) : Some((ItemIds.Firewood, 1.5, 0.5), (ItemIds.Stick, 1, 1));
        return id switch
        {
            BlockIds.DriftLog or BlockIds.DriftLog + 1 => Some((ItemIds.Firewood, 2, 1)),
            BlockIds.RootPlate or BlockIds.RootPlate + 1 => Some((Soil.Dirt(Soil.DefaultTier), 1, 0), (ItemIds.Stick, 1, 1)),
            BlockIds.BrushPile => Some((ItemIds.Stick, 3, 1)),
            BlockIds.FallenBranch => Some((ItemIds.Stick, 1.5, 0.5)),
            BlockIds.Driftwood => Some((ItemIds.Stick, 1.5, 0.5)),
            BlockIds.Molehill => Some((Soil.Dirt(Soil.DefaultTier), 0.5, 0)),
            _ => null,
        };
    }
}

public static partial class BlockRegistry
{
    /// <summary>Kacheln der Gruppe, Nummer ab <see cref="TileDetail0"/>; vom Moos gibt es <see cref="DetailMosses"/> Bilder.</summary>
    public const int DetailMoss = 0, DetailMosses = 3, DetailRot = 3, DetailRoots = 4, DetailDrift = 5, DetailDriftCut = 6, DetailShellLight = 7,
        DetailShellDark = 8, DetailLitter = 9, DetailCrumbs = 10, DetailFungus = 11;

    /// <summary>Zahl der Kacheln dieser Gruppe ab <see cref="TileDetail0"/>, gemalt in <c>TextureAtlas.WildsDetail.cs</c>.</summary>
    public const int DetailTiles = 12;

    private static IEnumerable<BlockDef> DetailBlocks()
    {
        (string Key, string Name, int Tile, float Hardness, ushort Rock)[] rocks =
        [
            ("stone", "Stein", TileStone, 2.0f, BlockIds.Stone), ("granite", "Granit", TileGranite, 2.4f, BlockIds.Granite),
            ("sandstone", "Sandstein", TileSandstone, 1.6f, BlockIds.Sandstone), ("slate", "Schiefer", TileSlate, 1.8f, BlockIds.Slate),
            ("basalt", "Basalt", TileBasalt, 2.6f, BlockIds.Basalt), ("limestone", "Kalkstein", TileLimestone, 1.8f, BlockIds.Limestone),
        ];
        // Findlinge verhalten sich beim Abbauen wie das Gestein selbst: nur mit einer Spitzhacke ab Kupfer, dann ein Block davon
        for (int i = 0; i < 2 * rocks.Length; i++)
        {
            var (key, name, tile, hardness, rock) = rocks[i / 2];
            yield return new BlockDef((ushort)(BlockIds.Erratic0 + i), $"erratic_{key}{(i % 2 == 1 ? "_mossy" : "")}",
                $"{(i % 2 == 1 ? "Bemooster Findling" : "Findling")} aus {name}", RenderKind.Opaque, true, hardness, rock, tile, tile, tile)
                { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = RockTier };
        }
        for (int i = 0; i < rocks.Length; i++)
            yield return new BlockDef((ushort)(BlockIds.Rubble0 + i), $"rubble_{rocks[i].Key}", rocks[i].Name + "geröll", RenderKind.Model, false, 0.3f,
                ItemIds.StoneChunk, rocks[i].Tile, rocks[i].Tile, rocks[i].Tile)
                { Material = BlockMaterial.Stone, NeedsSupport = true, Box = (1, 0, 1, 15, 5, 15), ItemTile = TileStoneChunk };

        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            var (key, name, _, drop, cut, bark) = WildWood.Look(wood);
            for (int k = 0; k < 4; k++)
                yield return new BlockDef((ushort)(BlockIds.FallenLog0 + 4 * wood + k), $"fallen_{key}_log_{(k < 2 ? "" : "mossy_")}{(k % 2 == 0 ? "x" : "z")}",
                    $"{(k < 2 ? "Liegender" : "Bemooster")} {name}stamm", RenderKind.Model, true, 1.5f, drop, bark, bark, bark)
                    { Material = BlockMaterial.Wood, NeedsTool = true, Box = (0, 0, 0, 16, 15, 16), ItemTile = cut };
        }
        for (int k = 0; k < 2; k++)
            yield return new BlockDef((ushort)(BlockIds.DriftLog + k), $"drift_log_{(k == 0 ? "x" : "z")}", "Angeschwemmter Stamm", RenderKind.Model, true, 1.2f,
                ItemIds.Firewood, TileDetail0 + DetailDrift, TileDetail0 + DetailDrift, TileDetail0 + DetailDrift)
                { Material = BlockMaterial.Wood, NeedsTool = true, Box = (0, 0, 0, 16, 12, 16) };
        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            var (key, name, _, _, cut, bark) = WildWood.Look(wood);
            yield return new BlockDef(BlockIds.StumpOf(wood, false), $"{key}_stump", name + "stumpf", RenderKind.Model, true, 1.5f, ItemIds.Firewood, cut, bark, bark)
                { Material = BlockMaterial.Wood, NeedsTool = true, NeedsSupport = true, Box = (1, 0, 1, 15, 12, 15), ItemTile = cut };
            // morsch: bricht auch in der Hand, gibt aber nur noch Stöcke
            yield return new BlockDef(BlockIds.StumpOf(wood, true), $"{key}_stump_rotten", $"Morscher {name}stumpf", RenderKind.Model, true, 0.8f, ItemIds.Stick,
                TileDetail0 + DetailRot, bark, bark)
                { Material = BlockMaterial.Wood, NeedsSupport = true, Box = (1, 0, 1, 15, 12, 15), ItemTile = TileDetail0 + DetailRot };
        }
        int roots = TileDetail0 + DetailRoots;
        for (int k = 0; k < 2; k++)
            yield return new BlockDef((ushort)(BlockIds.RootPlate + k), $"root_plate_{(k == 0 ? "x" : "z")}", "Wurzelteller", RenderKind.Model, true, 0.9f,
                ItemIds.Stick, roots, roots, roots) { Material = BlockMaterial.Soil };

        BlockDef Loose(ushort id, string key, string name, ushort drop, int tile, byte height, BlockMaterial material, float hardness = 0.2f) =>
            new(id, key, name, RenderKind.Model, false, hardness, drop, tile, tile, tile)
                { Material = material, NeedsSupport = true, Box = (1, 0, 1, 15, height, 15) };

        yield return Loose(BlockIds.BrushPile, "brush_pile", "Reisighaufen", ItemIds.Stick, TileDetail0 + DetailLitter, 9, BlockMaterial.Wood, 0.4f);
        yield return Loose(BlockIds.FallenBranch, "fallen_branch", "Abgebrochener Ast", ItemIds.Stick, TileLooseSticks, 4, BlockMaterial.Wood);
        yield return Loose(BlockIds.Shells, "shells", "Muscheln", BlockIds.Shells, TileDetail0 + DetailShellLight, 2, BlockMaterial.Stone, 0.1f); // Vintage Story: Kalk erst aus der Mühle
        yield return Loose(BlockIds.Driftwood, "driftwood", "Treibholz", ItemIds.Stick, TileDetail0 + DetailDrift, 5, BlockMaterial.Wood);
        yield return Loose(BlockIds.Pebbles, "pebbles", "Kiesel", ItemIds.StoneChunk, TileGravel, 2, BlockMaterial.Stone, 0.1f);
        yield return Loose(BlockIds.Molehill, "molehill", "Maulwurfshügel", Soil.Dirt(Soil.DefaultTier), TileDetail0 + DetailCrumbs, 6, BlockMaterial.Soil);
    }
}
