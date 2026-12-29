using Selfcraft.Core;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schieferton, Schlackegestein und was den Gesteinen der Erze fehlte (<see cref="MoreRocks"/>): Abbau, Rezepte, Fundstellen, Bilder.</summary>
public static class MoreRocksTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static ushort Tool(ToolKind kind) => ItemRegistry.All.First(d => d.Tool is { Tier: >= 1 } t && t.Kind == kind).Id;

    private static ItemStack? Crafted(string shape, params ushort[] parts)
    {
        var grid = new ItemStack[9];
        string[] rows = shape.Split('/');
        int next = 0;
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] != '_') grid[y * 3 + x] = new ItemStack(parts[next++], 4);
        return Recipes.Match(grid)?.Output;
    }

    [Test]
    public static void EveryRockHasItsStonesBouldersAndHelp()
    {
        for (int i = 0; i < MoreRocks.Count; i++)
        {
            ushort raw = MoreRocks.All[i];
            int rock = Rocks.Count + i;
            Assert.True(BlockRegistry.IsRock(raw) && ItemCatalog.Source(raw).Length > 0 && ItemCatalog.Listed.Any(d => d.Id == raw), Name(raw));
            foreach (bool mossy in (bool[])[false, true])
            {
                ushort boulder = BlockIds.ErraticOf(raw, mossy);
                Assert.True(BlockIds.IsErratic(boulder) && BlockIds.IsMossyErratic(boulder) == mossy && BlockIds.RockIn(boulder) == rock, Name(boulder));
                Assert.Equal((int)(raw == OreIds.BauxiteRock ? OreIds.Bauxite : raw), BlockRegistry.Get(boulder).Drop, "der Findling gibt sein Gestein");
            }
            ushort rubble = BlockIds.RubbleOf(raw), loose = Rocks.LooseOf(raw);
            Assert.True(BlockIds.IsRubble(rubble) && BlockIds.RockIn(rubble) == rock, Name(rubble));
            Assert.True(Rocks.IsLoose(loose) && Rocks.RockOfLoose(loose) == raw, Name(loose));
            foreach (ushort world in (ushort[])[rubble, loose])
            {
                Assert.True(BlockDrops.Roll(world, null, new Random(3)).Any(s => s.Id == ItemIds.StoneChunk), Name(world) + " gibt Steine");
                Assert.True(ItemCatalog.Listed.All(d => d.Id != world), Name(world) + " liegt nur in der Welt");
            }
            Assert.True(Models.Loose(loose, 0).Count > 0 && Models.Rubble(rubble, 0).Count > 0, "Körper");
            Assert.True(MapGround.KindOf(raw) == MapGround.KindOf(BlockIds.Granite), Name(raw) + ": auf der Karte Fels");
        }
        foreach (ushort raw in (ushort[])[MoreRocks.Shale, MoreRocks.Scoria])
        {
            var def = BlockRegistry.Get(raw);
            Assert.True(def.NeedsTool && def.MinTier == BlockRegistry.RockTier && def.Material == BlockMaterial.Stone, Name(raw) + ": Abbau wie jeder Fels");
            Assert.True(BlockDrops.Roll(raw, ItemRegistry.Tool(Tool(ToolKind.Pickaxe)), new Random(4)).Single().Id == ItemIds.StoneChunk, Name(raw) + " zerbricht");
            Assert.True(Chiseled.Is(Chiseled.Of(raw)) && Chiseled.MaterialOf(Chiseled.Of(raw)) == raw, Name(raw) + " lässt sich meißeln");
        }
    }

    [Test]
    public static void AshlarsAndSlabsAreMadeFromEachRock()
    {
        ushort hammer = Tool(ToolKind.Hammer), chisel = Tool(ToolKind.Chisel);
        for (int i = 0; i < MoreRocks.Polishes; i++)
        {
            ushort raw = MoreRocks.All[i], stuff = raw == OreIds.BauxiteRock ? OreIds.Bauxite : raw, polished = MoreRocks.Polished(i);
            Assert.Equal(new ItemStack(polished, 1), Crafted("#__/#__/#__", hammer, chisel, stuff), Name(polished));
            int form = Array.FindIndex(Shapes.Materials, m => m.Block == polished);
            Assert.True(form >= 0 && Shapes.HasStairs(polished) && ShapeItems.ToolOf(polished) == ToolKind.Chisel, Name(polished) + ": Treppe und Halbblock mit dem Meißel");
            Assert.True(Chiseled.MaterialOf(Chiseled.Of(polished)) == polished && ItemCatalog.Source(polished).Length > 0, Name(polished));
            if (i >= MoreRocks.Ashlars) continue;
            ushort slab = Shapes.Slab(form), ashlar = MoreRocks.Ashlar(i);
            Assert.Equal(new ItemStack(ashlar, 2), Crafted("###/_##", slab, slab, hammer, ItemIds.Mortar, chisel), Name(ashlar));
            Assert.True(Shapes.Materials.Any(m => m.Block == ashlar) && Chiseled.MaterialOf(Chiseled.Of(ashlar)) == ashlar && ItemCatalog.Source(ashlar).Length > 0, Name(ashlar));
        }
        Assert.True(Recipes.All.Where(r => r.Id is >= MoreBlocks.FirstRecipe and < MoreBlocks.FirstRecipe + 40).All(r => !r.Inputs.Contains(MoreRocks.Scoria) || r.Output.Id == Core.Content.Thrown.ThrownItems.StoneAnchor),
            "Schlackegestein lässt sich nicht schleifen");
    }

    [Test]
    public static void NoTwoRocksLookAlike()
    {
        // Mittel und Streuung jedes Gesteins gegen seine Nachbarn, mit denen es zusammen liegt
        (ushort A, ushort B)[] pairs = [(MoreRocks.Shale, BlockIds.Slate), (MoreRocks.Shale, Rocks.Claystone), (MoreRocks.Shale, OreIds.Phyllite), (MoreRocks.Scoria, BlockIds.Basalt), (MoreRocks.Scoria, OreIds.BauxiteRock)];
        foreach (var (a, b) in pairs)
        {
            var x = TextureAtlas.AverageColor(BlockRegistry.Get(a).TileSide);
            var y = TextureAtlas.AverageColor(BlockRegistry.Get(b).TileSide);
            int apart = Math.Abs(x.R - y.R) + Math.Abs(x.G - y.G) + Math.Abs(x.B - y.B);
            Assert.True(apart >= 24, $"{Name(a)} {x} und {Name(b)} {y} sehen sich zu ähnlich ({apart})");
        }
    }

    /// <summary>Schieferton und Schlackegestein liegen in Linsen und ersetzen nur ihre Wirte; darüber liegen ihre Steine.</summary>
    [Test]
    public static void ShaleAndScoriaLieInTheirHostRocks()
    {
        TerrainGenerator gen = new(4711), plain = new(4711) { StoneBeds = false };
        var lenses = gen.StoneLensesNear(0, 0, 3000).ToList();
        foreach (var (kind, raw) in ((int, ushort)[])[(3, MoreRocks.Shale), (4, MoreRocks.Scoria)])
        {
            var some = lenses.Where(l => l.Kind == kind).OrderBy(l => Math.Abs(l.X) + Math.Abs(l.Z)).Take(16).ToList();
            Assert.True(some.Count == 16, $"{Name(raw)}: {some.Count} Linsen");
            int stone = 0, lying = 0, filled = 0;
            foreach (var lens in some)
            {
                var column = new BlockPos(lens.X, 0, lens.Z).Chunk;
                int before0 = stone;
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                {
                    var pos = new ChunkPos(column.X, cy, column.Z);
                    Chunk with = gen.Generate(pos), without = plain.Generate(pos);
                    for (int y = 0; y < 32; y++)
                    for (int z = 0; z < 32; z++)
                    for (int x = 0; x < 32; x++)
                    {
                        ushort now = with.Get(x, y, z), before = without.Get(x, y, z);
                        if (now == raw)
                        {
                            stone++;
                            Assert.True(TerrainGenerator.StoneReplaces(kind, before), $"{Name(before)} wurde {Name(now)}");
                        }
                        else if (now != before && MoreRocks.RockIn(now) is >= 0 and var at && MoreRocks.All[at] == raw) lying++;
                    }
                }
                if (stone > before0) filled++;
            }
            Console.WriteLine($"    {Name(raw)}: {stone} Blöcke in {filled} von 16 Linsen, {lying} lose Funde, {lenses.Count(l => l.Kind == kind) / 36.0:0.0} Linsen je km²");
            Assert.True(stone > 500 && filled >= 5 && lying > 0, $"{stone} Blöcke in {filled} Linsen, {lying} lose Funde");
        }
    }

    /// <summary>Über Nestern dicht unter dem Boden und in Höhlen liegen die Steine der Erzgesteine.</summary>
    [Test]
    public static void OreRocksShowThemselves()
    {
        var found = new Dictionary<ushort, int>();
        foreach (long seed in new[] { 4711L })
        {
            var gen = new TerrainGenerator(seed);
            for (int cx = -14; cx < 14; cx++)
            for (int cz = -14; cz < 14; cz += 3)
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            {
                var chunk = gen.Generate(new ChunkPos((WorldConstants.WorldCenter >> 5) + cx * 4, cy, (WorldConstants.WorldCenter >> 5) + cz * 4));
                for (int k = 0; k < 32 * 32 * 32; k++)
                    if (MoreRocks.RockIn(chunk.Get(k % 32, k / 1024, k / 32 % 32)) is >= 0 and var at && !MoreRocks.IsCut(MoreRocks.All[at]))
                        found[MoreRocks.All[at]] = found.GetValueOrDefault(MoreRocks.All[at]) + 1;
            }
        }
        Console.WriteLine("    " + string.Join(", ", found.Select(f => $"{f.Value} aus {Name(f.Key)}")));
        foreach (ushort rock in (ushort[])[OreIds.Chert, OreIds.Phyllite, OreIds.BauxiteRock, MoreRocks.Shale])
            Assert.True(found.GetValueOrDefault(rock) > 0, "Steine aus " + Name(rock));
    }
}
