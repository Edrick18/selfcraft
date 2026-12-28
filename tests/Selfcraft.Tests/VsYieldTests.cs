using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Erträge wie in Vintage Story: je Erzblock im Mittel 1,25, Salpeter ein halber, lose Steine einer, Schilf ein Halm.</summary>
public static class VsYieldTests
{
    private static double Mean(ushort block, ushort item)
    {
        var rng = new Random(11);
        var tool = ItemRegistry.Tool(Metals.Tool(Metal.Steel, MetalTool.Pickaxe));
        return Enumerable.Range(0, 8000).Average(_ => BlockDrops.Roll(block, tool, rng).Where(s => s.Id == item).Sum(s => s.Count));
    }

    [Test]
    public static void OreBlocksGiveWhatTheyGiveThere()
    {
        ushort copper = BlockIds.CopperOre, iron = Ores.Block(2, OreGrade.Rich), lead = Ores.Block(Ores.Lead, OreGrade.Poor);
        foreach (var (block, item, avg) in new[]
                 {
                     (BlockIds.CoalOre, ItemIds.Coal, 1.25), (Minerals.LigniteOre, ItemIds.Lignite, 1.25), (Minerals.AnthraciteOre, ItemIds.Anthracite, 1.25),
                     (copper, OreLumps.Of(copper), 1.25), (iron, OreLumps.Of(iron), 1.25), (lead, OreLumps.Of(lead), 1.25),
                     (Minerals.ZincOre, ItemIds.ZincLump, 1.25), (Minerals.BismuthOre, ItemIds.BismuthLump, 1.25), (Minerals.ChromiteOre, ItemIds.ChromiteLump, 1.25),
                     (Minerals.SulfurCrust, ItemIds.Sulfur, 1.25), (BlockIds.PhosphoriteOre, ItemIds.Phosphorite, 1.25), (BlockIds.SaltpeterOre, ItemIds.Saltpeter, 0.5),
                     (OreIds.GraphiteOre, OreIds.Graphite, 1.25), (OreIds.OlivineOre, OreIds.Olivine, 1.25), (OreIds.FluoriteOre, OreIds.Fluorite, 1.25),
                     (OreIds.LapisOre, OreIds.Lapis, 1.25), (OreIds.CorundumOre, OreIds.Corundum, 1.25), (OreIds.CinnabarOre, OreIds.Cinnabar, 1.25),
                     (OreIds.SylviteOre, OreIds.Sylvite, 2.5),
                 })
        {
            double mean = Mean(block, item);
            Assert.True(System.Math.Abs(mean - avg) < 0.04, $"{BlockRegistry.Get(block).Name}: im Mittel {mean:0.00} statt {avg}");
        }
        ushort pyrite = Ores.Block(Ores.Pyrite, OreGrade.Medium);
        Assert.Equal(1.0, Mean(pyrite, OreLumps.Of(pyrite)), "Pyrit gibt es in Vintage Story nicht, er bleibt bei einem Klumpen");
        Assert.Equal(1.0, Mean(BlockIds.LooseStones, ItemIds.StoneChunk), "lose Steine geben einen");
    }

    [Test]
    public static void ReedsGiveOneStalkByHandAndKnife()
    {
        var rng = new Random(5);
        var knife = ItemRegistry.Tool(ItemIds.FlintKnife);
        Assert.True(knife is { Kind: ToolKind.Knife }, "ein Messer");
        foreach (ushort plant in new[] { BlockIds.Cattail, BlockIds.CattailInWater, BlockIds.Reed, BlockIds.ReedInWater })
        foreach (var tool in new[] { null, knife })
        {
            var drops = BlockDrops.Roll(plant, tool, rng);
            Assert.True(drops.Count == 1 && drops[0] == new ItemStack(ItemIds.ReedStalk, 1), $"{BlockRegistry.Get(plant).Key}: ein Schilfhalm, sonst nichts");
        }
    }

    [Test]
    public static void StacksHoldWhatTheyHoldThere()
    {
        (ushort Item, int Size)[] want =
        [
            (ItemIds.Crucible, 4), (ItemIds.Crock, 1), (ItemIds.RawCrock, 8), (ItemIds.CookingPot, 8), (ItemIds.RawCookingPot, 8), (ItemIds.Bucket, 5), (ItemIds.Paddle, 1), (ToolItems.PlumbAndSquare, 1),
            (OreIds.Diamond, 64), (ItemIds.LinenBandage, 32), (ItemIds.Poultice, 16), (Fishes.ItemOf(FishKind.Pike), 8), (Fishes.ItemOf(FishKind.Salmon), 16),
            (Fishes.ItemOf(FishKind.Perch), 32), (Fishes.ItemOf(FishKind.Minnow), 32), (OrchardItems.Fruit(FruitTrees.All[0].Kind), 64),
        ];
        foreach (var (item, size) in want) Assert.Equal(size, ItemRegistry.MaxStack(item), ItemRegistry.Get(item).Name);
        // im Feuer bleibt es bei einem Tiegel: sonst gingen beim Schmelzen die anderen verloren
        foreach (var kind in Enum.GetValues<ContainerKind>().Where(Casting.HasCrucible))
            Assert.Equal(1, ContainerRules.SlotLimit(kind, ItemIds.Crucible, ContainerRules.VesselSlot(kind)), kind.ToString());
    }

    [Test]
    public static void DiggingTakesAsLongAsThere()
    {
        double Took(ushort block, ushort tool) => BlockDrops.BreakSeconds(BlockRegistry.Get(block), ItemRegistry.Tool(tool));
        ushort Tool(Metal m, MetalTool t) => Metals.Tool(m, t);
        foreach (var (block, tool, seconds) in new[]
                 {
                     // Fels 8 durch 2 hat unsere Skala halbiert (4), Erz hat dort Widerstand 8: Kupfer 4, Bronze 6, Eisen 7,5, Stahl 9
                     (BlockIds.CopperOre, Tool(Metal.Copper, MetalTool.Pickaxe), 2.0), (BlockIds.IronOre, Tool(Metal.Bronze, MetalTool.Pickaxe), 4 / 3.0),
                     (BlockIds.CoalOre, Tool(Metal.Bronze, MetalTool.Pickaxe), 4 / 3.0), (BlockIds.Stone, Tool(Metal.Iron, MetalTool.Pickaxe), 8 / 7.5),
                 })
            Assert.True(System.Math.Abs(Took(block, tool) - seconds) < 0.01, $"{BlockRegistry.Get(block).Name} mit {ItemRegistry.Get(tool).Name}: {Took(block, tool):0.00} statt {seconds:0.00} s");
        var snow = BlockRegistry.Get(SnowLayers.SnowBlock);
        Assert.True(System.Math.Abs(BlockDrops.BreakSeconds(snow, null) - 3.5) < 0.05, $"Schneeblock von Hand: {BlockDrops.BreakSeconds(snow, null):0.00} s");
        var bare = BlockRegistry.Get(BlockIds.TallGrass);
        Assert.True(System.Math.Abs(BlockDrops.BreakSeconds(bare, null) - 0.5) < 0.01, $"Gras von Hand: {BlockDrops.BreakSeconds(bare, null):0.00} s");
        Assert.True(Took(BlockIds.Leaves, ItemIds.StoneAxe) < Took(BlockIds.Leaves, ItemIds.FlintKnife), "am Laub hilft das Beil, nicht das Messer");
        foreach (var kind in new[] { ToolKind.Pickaxe, ToolKind.Axe, ToolKind.Shovel, ToolKind.Knife, ToolKind.Scythe })
            Assert.True(BlockDrops.WearsBreaking(kind), $"{kind} nutzt an jedem Block ab");
        // Muscheln sind erst in der Mühle Kalk
        Assert.True(BlockDrops.Roll(BlockIds.Shells, null, new Random(1)) is [{ Id: BlockIds.Shells, Count: 1 }], "man hebt die Muschel auf");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, BlockIds.Shells) is { Output: ItemIds.Lime, OutputCount: 2 }, "gemahlen gibt sie 2 Kalk");
    }

    [Test]
    public static void MagnetiteHasAsManyChunksAsLimonite()
    {
        foreach (var grade in Enum.GetValues<OreGrade>())
        {
            ushort magnetite = Minerals.Block(OreVariant.Magnetite, grade), limonite = Minerals.Block(OreVariant.Limonite, grade);
            Assert.Equal(OreLumps.Chunks(OreLumps.Of(limonite)).Count, OreLumps.Chunks(OreLumps.Of(magnetite)).Count, grade.ToString());
        }
    }
}
