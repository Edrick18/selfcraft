using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Masonry: Trockenmauern, Steinzäune, Bruchstein, Pflaster, Fliesen und alte Mauern je Gestein.</summary>
public static class MasonryPackTests
{
    private static string Name(ushort id) => BlockRegistry.Get(id).Name;

    private static Recipe? Crafted(string shape, params ushort[] parts)
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, 9).ToArray();
        var rows = shape.Split('/');
        int next = 0;
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] != '_') grid[y * 3 + x] = new ItemStack(parts[next++], 4);
        return Recipes.Match(grid);
    }

    [Test]
    public static void EveryBlockHasNameRecipeHelpAndPictures()
    {
        var pack = ContentPacks.Of(ContentId.Masonry);
        ushort[] all = [.. StoneWalls.All];
        Assert.Equal(143, all.Length, "Blöcke des Pakets");
        Assert.True(all.SequenceEqual(all.OrderBy(i => i)) && all[0] >= pack.FirstBlock && all[^1] < pack.FirstBlock + ContentPacks.BlocksPerPack, "im eigenen Bereich, in Reihenfolge");
        Assert.Equal(143, all.Select(Name).Distinct().Count(), "jeder heißt anders");
        foreach (ushort id in all)
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def.Id == id && def.Drop == id && def.Solid && def.Material == BlockMaterial.Stone && !def.NeedsTool && def.Hardness is >= 1.5f and <= 2.6f, $"{def.Name}: Steinblock, gibt sich selbst her");
            Assert.Equal(64, ItemRegistry.MaxStack(id), $"{def.Name}: 64 je Feld");
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{def.Name}: Rezept");
            if (!Fences.Is(id))
            {
                Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name}: in der Liste");
                Assert.True(ItemCatalog.Source(id).Length > 0 && Lexicon.HelpFor(id) is not null, $"{def.Name}: Kurztext und Seite");
            }
            foreach (int tile in (int[])[def.TileSide, def.TileTop, def.TileBottom])
                for (int look = 0; look < StoneWalls.Looks; look++) TextureAtlas.PixelHi(TextureAtlas.VariantTile(tile, look), 5, 9);
        }
        Assert.True(Lexicon.Pages.Any(p => p.Id == "guide:mauerwerk"), "Kapitel");
    }

    [Test]
    public static void ABlockOfRockDecidesTheKind()
    {
        const ushort c = ItemIds.StoneChunk;
        ushort clay = ItemIds.ClayBall;
        foreach (int r in StoneWalls.DryRocks.Concat(StoneWalls.CobbleRocks).Distinct())
        {
            // Aus Bauxitgestein bricht nur Bauxit, dort zählen zwei davon
            ushort stuff = r == StoneWalls.Bauxite ? OreIds.Bauxite : StoneWalls.Kinds[r];
            if (StoneWalls.DryRocks.Contains(r))
                Assert.Equal(new ItemStack(StoneWalls.Dry(r), 1), Crafted("###/###/###", c, c, c, c, stuff, c, c, c, c)?.Output, "Trockenmauer " + StoneWalls.Names[r].Name);
            if (StoneWalls.FenceRocks.Contains(r))
                Assert.Equal(new ItemStack(StoneWalls.Fence(r), 1), Crafted("###/###", c, stuff, c, c, c, c)?.Output, "Steinzaun " + StoneWalls.Names[r].Name);
            Assert.Equal(new ItemStack(StoneWalls.Cobble(r), 2), Crafted("###/###/###", c, c, c, c, clay, c, c, stuff, c)?.Output, "Bruchstein " + StoneWalls.Names[r].Name);
            Assert.Equal(new ItemStack(StoneWalls.Fan(r), 2), Crafted("###/###/###", BlockIds.Sand, c, BlockIds.Gravel, c, stuff, c, c, c, c)?.Output, "Fächerpflaster " + StoneWalls.Names[r].Name);
        }
        Assert.Equal(new ItemStack(StoneWalls.Fan(StoneWalls.Mixed), 2),
            Crafted("###/###/###", BlockIds.Sand, c, BlockIds.Gravel, Rocks.Andesite, c, BlockIds.Granite, c, c, c)?.Output, "buntes Pflaster");
        Assert.Equal(new ItemStack(BlockIds.DryStoneWall, 2), Crafted("###/###/###", c, c, c, c, clay, c, c, c, c)?.Output, "nur Brocken und Ton: die gewöhnliche Trockenmauer");
        Assert.Equal(new ItemStack(BlockIds.StoneFence, 1), Crafted("###/###", c, c, c, c, c, c)?.Output, "nur Brocken: der gewöhnliche Steinzaun");
    }

    [Test]
    public static void TilesAndOldWallsAreMadeWithTools()
    {
        ushort hammer = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Hammer }).Id, chisel = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Chisel }).Id, mortar = ItemIds.Mortar, g = BlockIds.Granite;
        Assert.Equal(new ItemStack(StoneWalls.Diamond(StoneWalls.DiamondClean), 4), Crafted("###/###/_#_", hammer, g, chisel, g, mortar, g, g)?.Output, "Rautenfliesen");
        Assert.Equal(new ItemStack(StoneWalls.Diamond(StoneWalls.DiamondMixed), 4),
            Crafted("###/###/_#_", hammer, BlockIds.Granite, chisel, OreIds.Phyllite, mortar, BlockIds.Slate, OreIds.Suevite)?.Output, "bunte Fliesen");
        for (int r = 0; r < StoneWalls.Worked; r++)
        {
            ushort ashlar = Masonry.Ashlar(r), polished = Masonry.Polished(r);
            Assert.Equal(new ItemStack(StoneWalls.Cracked(r), 1), Crafted("#/#", hammer, ashlar)?.Output, "rissig " + StoneWalls.Names[StoneWalls.KindOf(r)].Name);
            Assert.Equal(new ItemStack(StoneWalls.Aged(r), 1), Crafted("##", chisel, ashlar)?.Output, "verwittert " + StoneWalls.Names[StoneWalls.KindOf(r)].Name);
            Assert.Equal(new ItemStack(StoneWalls.AgedPolished(r), 1), Crafted("##", chisel, polished)?.Output, "poliert, verwittert " + StoneWalls.Names[StoneWalls.KindOf(r)].Name);
        }
    }

    [Test]
    public static void StoneFencesOfEveryRockBehaveAlikeAndShowTheirRock()
    {
        foreach (ushort fence in StoneWalls.Fences)
        {
            int rock = StoneWalls.FenceRock(fence);
            Assert.True(Fences.Is(fence) && Fences.KindOf(fence) == FenceKind.Stone && Fences.GateOf(fence) == 0, $"{Name(fence)}: ein Steinzaun");
            Assert.True(BlockRegistry.PipeConnects(fence, BlockIds.StoneFence, 2) && BlockRegistry.PipeConnects(BlockIds.StoneFence, fence, 2)
                        && !BlockRegistry.PipeConnects(fence, BlockIds.Stone, 2) && !BlockRegistry.PipeConnects(fence, BlockIds.BoardFence, 2), $"{Name(fence)}: nach oben nur in Steinzäune");
            Assert.Equal(BlockIds.StoneFence, ItemCatalog.EntryOf(fence), Name(fence));
            Assert.True(ItemCatalog.Family(BlockIds.StoneFence).Contains(fence), Name(fence) + " steht unter Steinzaun");
            var tiles = Models.Connected(fence, 0b000011).Select(b => b.Tile).Distinct().ToList();
            Assert.True(tiles.Contains(StoneWalls.DryTile(rock)) && tiles.Contains(BlockRegistry.Get(StoneWalls.Kinds[rock]).TileSide)
                        && !tiles.Contains(BlockRegistry.TileDryStoneWall) && !tiles.Contains(BlockRegistry.TileStone), $"{Name(fence)}: Mauer und Decksteine aus seinem Gestein");
        }
    }

    [Test]
    public static void WallsWorkForTheForgeAndKeepTheirRocksColor()
    {
        foreach (ushort wall in StoneWalls.Walls)
            Assert.Equal(BlockIds.Forge, Crafted("#_#/#_#/###", wall, wall, wall, wall, wall, wall, wall)?.Output.Id ?? 0, $"Esse aus {Name(wall)}");

        static (double R, double G, double B) Mean(int tile)
        {
            double r = 0, g = 0, b = 0;
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var c = TextureAtlas.PixelHi(tile, x, y);
                (r, g, b) = (r + c.R, g + c.G, b + c.B);
            }
            return (r / 1024, g / 1024, b / 1024);
        }
        foreach (ushort id in StoneWalls.Walls)
        {
            int rock = (id - ContentPacks.Of(ContentId.Masonry).FirstBlock) % 30;
            var wall = Mean(BlockRegistry.Get(id).TileSide);
            var raw = Mean(BlockRegistry.Get(StoneWalls.Kinds[rock]).TileSide);
            double light = (wall.R + wall.G + wall.B) / 3, stone = (raw.R + raw.G + raw.B) / 3;
            Assert.True(light > stone * 0.6 && light < stone * 1.2 && System.Math.Abs(wall.R - wall.B - (raw.R - raw.B)) < 30, $"{Name(id)}: Farbe wie der Fels ({light:0} zu {stone:0})");
        }
    }

    [Test]
    public static void OldWallsStandInTheSitesUnderground()
    {
        var generator = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 10, Exploring = true };
        int cell = WorldConstants.WorldCenter / TerrainGenerator.SiteCell;
        var seen = new HashSet<ushort>();
        for (int j = -2; j <= 2; j++)
        for (int i = -2; i <= 2; i++)
        {
            if (generator.SiteOfCell(cell + i, cell + j) is not { } site) continue;
            for (int x = site.X0; x < site.X0 + site.SizeX; x++)
            for (int y = site.Y0; y < site.Y0 + site.SizeY; y++)
            for (int z = site.Z0; z < site.Z0 + site.SizeZ; z++) seen.Add(site.At(x, y, z));
        }
        foreach (int r in new[] { 0, 4, 5 })
            Assert.True(seen.Contains(StoneWalls.Cracked(r)) && seen.Contains(StoneWalls.Aged(r)) && seen.Contains(StoneWalls.AgedPolished(r)),
                "rissige, verwitterte und stumpfe Steine in den Anlagen aus " + StoneWalls.Names[r].Name);
    }
}
