using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Explore;

/// <summary>
/// Was in den Krügen liegt. Wie bei den alten Truhen (<see cref="Loot"/>) folgt alles aus Startzahl und Stelle, und kein Krug erspart eine Epoche: kein
/// Eisen und Stahl, keine Gussformen und Maschinen. Die Funde richten sich nach der Entfernung vom Start.
/// </summary>
public static class ExploreLoot
{
    private readonly record struct Find(ushort Item, int Min, int Max, double Weight, Epoch From = Epoch.Stone);

    private static readonly Find[] Supply =
    [
        new(ItemIds.WheatSeeds, 2, 5, 5), new(ItemIds.CarrotSeeds, 2, 4, 4), new(ItemIds.FlaxSeeds, 2, 4, 3), new(ItemIds.RoastedGrain, 2, 5, 5),
        new(ItemIds.Tallow, 1, 3, 3), new(ItemIds.Poultice, 1, 2, 3), new(ItemIds.LinenBandage, 1, 2, 3, Epoch.Copper), new(ItemIds.Wheat, 3, 8, 4, Epoch.Copper),
        new(ItemIds.Beeswax, 1, 2, 2, Epoch.Bronze), new(ItemIds.Rye, 4, 10, 4, Epoch.Bronze), new(ItemIds.Flour, 2, 6, 3, Epoch.Mechanics),
    ];

    private static readonly Find[] Craft =
    [
        new(ItemIds.Flint, 2, 5, 6), new(ItemIds.Stick, 3, 8, 6), new(ItemIds.Cordage, 1, 3, 6), new(ItemIds.ClayBall, 4, 10, 5), new(ItemIds.FlaxFibers, 2, 6, 5),
        new(ItemIds.Feather, 2, 5, 3), new(ItemIds.Bone, 1, 4, 3), new(ItemIds.Linen, 1, 3, 4, Epoch.Copper), new(ItemIds.Charcoal, 2, 5, 3, Epoch.Copper),
        new(ItemIds.Leather, 1, 2, 3, Epoch.Bronze),
    ];

    private static readonly Find[] Ore =
    [
        new(ItemIds.StoneChunk, 4, 10, 6), new(ItemIds.Flint, 2, 5, 4), new(ItemIds.CopperNugget, 2, 6, 7), new(ItemIds.Charcoal, 2, 5, 3),
        new(ItemIds.Cassiterite, 1, 4, 4, Epoch.Bronze), new(ItemIds.Coal, 2, 6, 3, Epoch.Iron), new(ItemIds.Sulfur, 1, 3, 2, Epoch.Industry),
    ];

    private static readonly Find[] Treasure =
    [
        new(Content.Trade.TradeIds.Coin, 3, 12, 8), new(ItemIds.CopperNugget, 3, 6, 4), new(ItemIds.Linen, 2, 4, 3, Epoch.Copper),
        new(ItemIds.Beeswax, 2, 4, 2, Epoch.Bronze), new(ItemIds.HoneyBandage, 1, 2, 2, Epoch.Bronze),
    ];

    private static readonly Find[] Tech =
    [
        new(ItemIds.StoneChunk, 3, 8, 3), new(ItemIds.Gear, 1, 3, 5, Epoch.Bronze), new(ItemIds.CopperPlate, 1, 2, 5, Epoch.Copper),
        new(ItemIds.CopperNugget, 2, 5, 4), new(ItemIds.Charcoal, 2, 6, 3), new(ItemIds.CopperWire, 1, 3, 3, Epoch.Industry),
    ];

    /// <summary>Vintage Story, lootvessel-tool: Werkzeug aus Feuerstein, selten eins aus Kupfer, ein paar Münzen (dort rostige Zahnräder).</summary>
    private static readonly Find[] Tool =
    [
        new(ItemIds.FlintAxe, 1, 1, 10), new(ItemIds.FlintShovel, 1, 1, 10), new(ItemIds.FlintKnife, 1, 1, 10), new(Content.Trade.TradeIds.Coin, 2, 4, 1),
        .. new[] { MaterialPart.Axe, MaterialPart.Shovel, MaterialPart.Pickaxe, MaterialPart.Scythe, MaterialPart.Knife, MaterialPart.Sword }
            .Select(p => new Find(ToolMaterials.Id(Metal.Copper, p), 1, 1, 1, Epoch.Copper)),
    ];

    /// <summary>Vintage Story, lootvessel-farming.</summary>
    private static readonly Find[] Farm =
    [
        new(ItemIds.Basket, 1, 1, 5), new(ItemIds.HidePouch, 1, 1, 1), new(ItemIds.Feather, 3, 10, 7.5), new(ItemIds.FlaxFibers, 2, 10, 7.5), new(ItemIds.Cordage, 2, 8, 3.5),
        new(ItemIds.CabbageSeeds, 2, 4, 7.5), new(ItemIds.DryGrass, 5, 10, 7.5), new(ToolMaterials.Id(Metal.Copper, MaterialPart.Scythe), 1, 1, 1, Epoch.Copper),
    ];

    private static Find[] TableOf(JarKind kind) => kind switch
    {
        JarKind.Supply => Supply,
        JarKind.Craft => Craft,
        JarKind.Ore => Ore,
        JarKind.Treasure => Treasure,
        JarKind.Tool => Tool,
        JarKind.Farm => Farm,
        _ => Tech,
    };

    /// <summary>Besondere Funde eines Krugs, jeder mit eigener Aussicht.</summary>
    private static (ushort Item, double Chance)[] Specials(JarKind kind) => kind switch
    {
        JarKind.Supply => [(ExploreIds.TreasureMap, 0.04), (DyeingIds.MadderSeeds, 0.05), (DyeingIds.WoadSeeds, 0.05), (DyeingIds.WeldSeeds, 0.05), (TravelIds.BoneSkates, 0.02), (TravelIds.Poles, 0.02), .. DecoJewels.SupplyLoot, .. Wardrobe.SupplyLoot],
        JarKind.Craft => [(ExploreIds.GliderPlan, 0.06), (DyeingIds.SilkThread, 0.05), (DyeingIds.Soap, 0.05)],
        JarKind.Treasure => [(ExploreIds.TreasureMap, 0.35), (ExploreIds.GliderPlan, 0.2), (ExploreIds.ResonanceCore, 0.1), (DyeingIds.SilkCloth, 0.1), (TravelIds.SilkEnvelope, 0.02), .. DecoJewels.TreasureLoot, .. Wardrobe.TreasureLoot],
        JarKind.Tech => [(ExploreIds.ResonanceCore, 0.55), (ExploreIds.GliderPlan, 0.1), (ExploreIds.TreasureMap, 0.15)],
        _ => [],
    };

    /// <summary>Alle Dinge, die ein Krug dieser Art in dieser Epoche geben kann.</summary>
    public static IEnumerable<ushort> ItemsOf(JarKind kind, Epoch epoch) =>
        TableOf(kind).Where(f => f.From <= epoch).Select(f => f.Item).Concat(Specials(kind).Select(s => s.Item)).Distinct();

    /// <summary>Die Funde aus diesem Krug an dieser Stelle.</summary>
    public static List<ItemStack> Roll(JarKind kind, Epoch epoch, long seed, BlockPos pos)
    {
        double U(int salt) => Gen.Hashing.Unit(seed + salt * 7919L + 0x4A41, pos.X, pos.Y, pos.Z);
        var table = TableOf(kind).Where(f => f.From <= epoch).ToArray();
        double total = table.Sum(f => f.Weight);
        var found = new List<ItemStack>();
        int rolls = (kind == JarKind.Treasure ? 2 : 1) + (int)(U(0) * 2.2);
        for (int i = 0; i < rolls && total > 0; i++)
        {
            double pick = U(1 + i * 2) * total;
            var find = table[^1];
            foreach (var f in table)
                if ((pick -= f.Weight) < 0) { find = f; break; }
            int count = find.Min + (int)(U(2 + i * 2) * (find.Max - find.Min + 1));
            found.Add(new ItemStack(find.Item, count));
        }
        var specials = Specials(kind);
        for (int i = 0; i < specials.Length; i++)
            if (U(100 + i) < specials[i].Chance) found.Add(new ItemStack(specials[i].Item, 1));
        return found;
    }
}
