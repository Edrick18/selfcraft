using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bauen und Deko, Teil Stein: Travertin, Tuff und die Metallblöcke.</summary>
public static class StoneDecoTests
{
    private static string Name(ushort id) => BlockRegistry.Get(id).Name;

    private static Recipe? Crafted(string shape, params ItemStack[] parts)
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, 9).ToArray();
        var rows = shape.Split('/');
        int next = 0;
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] != '_') grid[y * 3 + x] = parts[next++];
        return Recipes.Match(grid);
    }

    [Test]
    public static void TheNewRocksDoWhatOtherRocksDo()
    {
        for (int k = 0; k < StoneMetals.TileEnd; k++) TextureAtlas.PixelHi(StoneRocks.Tile(k), 3, 5); // jede eigene Kachel lässt sich malen
        Assert.Equal((int)StoneRocks.First, ContentPacks.Of(ContentId.Deco).FirstBlock, "Bereich des Pakets");
        for (int i = 0; i < StoneRocks.Count; i++)
        {
            int rock = Rocks.Grouped + i;
            ushort raw = StoneRocks.Rock(i), polished = Masonry.Polished(rock), ashlar = Masonry.Ashlar(rock);
            Assert.Equal((int)raw, (int)Rocks.All[rock], "Stelle in der Liste");
            Assert.True(BlockRegistry.IsRock(raw) && Rocks.Is(raw) && BlockDrops.Crumbles(raw), Name(raw) + " ist Gestein");
            foreach (ushort block in (ushort[])[raw, polished, ashlar])
            {
                ushort cut = Chiseled.Of(block);
                Assert.True(cut == block + 1 && Chiseled.Is(cut) && Chiseled.MaterialOf(cut) == block, Name(block) + " lässt sich meißeln");
                Assert.True(!ItemCatalog.Listed.All(d => d.Id != block) && ItemCatalog.Listed.All(d => d.Id != cut), Name(block) + " im Katalog");
            }
            foreach (ushort block in (ushort[])[polished, ashlar])
                Assert.True(Shapes.Materials.Any(m => m.Block == block), Name(block) + ": Treppen und Halbblöcke");
            Assert.Equal((int?)rock, Masonry.RockOf(ashlar), "Gestein der Quader");
            Assert.True(Masonry.IsPolished(polished) && !Masonry.IsPolished(ashlar), "poliert oder Quader");
            Assert.True(Recipes.All.Any(r => r.Output.Id == polished && r.Inputs.Contains(raw)), Name(polished) + ": Rezept");
            Assert.True(Recipes.All.Any(r => r.Output.Id == ashlar && r.Inputs.Contains(ItemIds.Mortar)), Name(ashlar) + ": Rezept");
            Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.DryStoneWall && r.Inputs.Contains(raw))
                || Recipes.All.Any(r => r.Output.Id == ThrownAnchor && r.Inputs.Contains(raw)), Name(raw) + ": Steinanker");

            foreach (bool mossy in (bool[])[false, true])
            {
                ushort boulder = BlockIds.ErraticOf(raw, mossy);
                Assert.True(boulder == StoneRocks.Erratic(i, mossy) && BlockIds.IsErratic(boulder) && BlockIds.IsMossyErratic(boulder) == mossy, Name(boulder));
                Assert.Equal(rock, BlockIds.RockIn(boulder), "Gestein des Findlings");
                Assert.Equal((int)raw, (int)BlockRegistry.Get(boulder).Drop, "Findling gibt sein Gestein");
            }
            ushort rubble = BlockIds.RubbleOf(raw), loose = Rocks.LooseOf(raw);
            Assert.True(rubble == StoneRocks.Rubble(i) && BlockIds.IsRubble(rubble) && BlockIds.RockIn(rubble) == rock, "Geröll");
            Assert.True(loose == StoneRocks.Loose(i) && Rocks.IsLoose(loose) && Rocks.RockOfLoose(loose) == raw, "lose Steine");
            foreach (ushort world in (ushort[])[rubble, loose, BlockIds.ErraticOf(raw, false)])
                Assert.True(ItemCatalog.Listed.All(d => d.Id != world), Name(world) + " liegt nur in der Welt");
            Assert.True(Models.Loose(loose, 0).Count > 0 && Models.Rubble(rubble, 0).Count > 0, "Körper");
        }
    }

    private static ushort ThrownAnchor => Selfcraft.Core.Content.Thrown.ThrownItems.StoneAnchor;

    [Test]
    public static void MetalBlocksAreMadeFromSheetsOrIngots()
    {
        Assert.Equal(17, StoneMetals.Riveted.Length, "genietet");
        Assert.Equal(9, StoneMetals.Plain.Length, "glatt");
        foreach (var (metal, _) in StoneMetals.Riveted)
        {
            ushort part = StoneMetals.PlateOf(metal) ?? Metals.Ingot(metal);
            int count = StoneMetals.PlateOf(metal) is null ? 2 : 1;
            var parts = Enumerable.Repeat(new ItemStack(part, count), 6).ToArray();
            ushort riveted = StoneMetals.RivetedOf(metal);
            Assert.Equal((int)riveted, (int)(Crafted("###/###", parts)?.Output.Id ?? 0), $"{Name(riveted)} aus {ItemRegistry.Get(part).Name}");
            if (!StoneMetals.Plain.Any(p => p.Metal == metal)) continue;
            ushort plain = StoneMetals.PlainOf(metal);
            Assert.Equal((int)plain, (int)(Crafted("T/#", new ItemStack(Recipes.ExampleTool(ToolKind.Hammer), 1), new ItemStack(riveted, 1))?.Output.Id ?? 0), $"{Name(plain)} aus dem genieteten");
        }
        foreach (ushort id in StoneMetals.Riveted.Select(r => StoneMetals.RivetedOf(r.Metal)).Concat(StoneMetals.Plain.Select(p => StoneMetals.PlainOf(p.Metal))))
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def.Drop == id && !def.NeedsTool && !ItemCatalog.Listed.All(d => d.Id != id) && ItemCatalog.Source(id).Length > 0, Name(id));
        }
    }

    [Test]
    public static void LensesReplaceOnlyTheirHostRocks()
    {
        TerrainGenerator gen = new(4711), plain = new(4711) { StoneBeds = false };
        var lenses = gen.StoneLensesNear(0, 0, 3000).ToList();
        foreach (bool tuff in new[] { false, true })
        {
            var some = lenses.Where(l => l.Kind < 3 && l.Kind == 2 == tuff).OrderBy(l => System.Math.Abs(l.X) + System.Math.Abs(l.Z)).Take(16).ToList();
            Assert.True(some.Count == 16, $"{(tuff ? "Tuff" : "Travertin")}linsen: {some.Count}");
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
                        if (now == before || MoreRocks.Is(now) || MoreRocks.RockIn(now) >= 0 || MoreSands.Is(now) || now == MoreEarth.FireClay) continue; // Schieferton, Schlackegestein, ihre Steine und ihr Sand: MoreRocksTests, MoreEarthTests
                        if (StoneRocks.IsRaw(now))
                        {
                            stone++;
                            Assert.True(TerrainGenerator.StoneReplaces(now == StoneRocks.Tuff ? 2 : 1, before), $"{Name(before)} wurde {Name(now)}");
                            continue;
                        }
                        lying++;
                        Assert.True(StoneRocks.IsLoose(now) && before is BlockIds.Air or BlockIds.TallGrass || (Rocks.IsWorldOnly(before) && Rocks.IsWorldOnly(now))
                            || BlockIds.IsRubble(before) && BlockIds.IsRubble(now), // Geröll nimmt das Gestein der Linse an
                            $"{Name(before)} wurde {Name(now)}");
                    }
                }
                if (stone > before0) filled++;
            }
            Console.WriteLine($"    {(tuff ? "Tuff" : "Travertin")}: {stone} Blöcke in {filled} von 16 Linsen, {lying} lose Funde, "
                + $"{lenses.Count(l => l.Kind < 3 && l.Kind == 2 == tuff) / 36.0:0.0} Linsen je km²");
            Assert.True(stone > 500 && filled >= 5, $"{stone} Blöcke in {filled} Linsen");
        }
    }
}
