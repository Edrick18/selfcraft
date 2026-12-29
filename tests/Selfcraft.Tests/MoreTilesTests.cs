using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die übrigen Fliesen: Farben aus dem Bienenkorbofen, Travertin, Blöcke und Halbblöcke aller dreizehn Sorten (<see cref="MoreTiles"/>).</summary>
public static class MoreTilesTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static ItemStack Made(params ushort[] cells)
    {
        var slots = new ItemStack[9];
        for (int i = 0; i < cells.Length; i++) slots[i] = cells[i] == 0 ? ItemStack.Empty : new ItemStack(cells[i], 1);
        return Recipes.Match(slots)?.Output ?? ItemStack.Empty;
    }

    [Test]
    public static void TheFlapsChooseTheColour()
    {
        ushort[] blue = [MoreTiles.Cream, MoreTiles.Gray, MoreTiles.Black, MoreTiles.Black], red = [MoreTiles.Tan, MoreTiles.Orange, GlazeIds.TileRed, MoreTiles.Brown];
        for (int open = 0; open < 4; open++)
        {
            Assert.Equal(blue[open], BeehiveKiln.Fired(GlazeIds.RawTileBlue, open), $"blauer Ton, {open} Klappen offen");
            Assert.Equal(red[open], BeehiveKiln.Fired(GlazeIds.RawTileRed, open), $"roter Ton, {open} Klappen offen");
        }
        Assert.Equal(GlazeIds.TileOrange, FireRules.Fired(GlazeIds.RawTileRed), "in der Brenngrube bleibt es beim alten");
    }

    [Test]
    public static void EveryTileMakesABlockAndSlabs()
    {
        Assert.Equal(13, MoreTiles.Items.Distinct().Count(), "Sorten");
        for (int k = 0; k < MoreTiles.Items.Length; k++)
        {
            ushort t = MoreTiles.Items[k], m = ItemIds.Mortar, block = MoreTiles.Blocks[k];
            Assert.Equal(new ItemStack(block, GlazeIds.BlocksPerTiles), Made(t, t, t, t, m, t, t, t, t), Name(block));
            int shape = System.Array.FindIndex(Shapes.Materials, x => x.Block == block);
            Assert.Equal(new ItemStack(Shapes.Slab(shape), MoreTiles.SlabsMade), Made(t, m, t, t, t, t), Name(Shapes.Slab(shape)));
            Assert.True(!Shapes.HasStairs(block), Name(block) + ": Treppen gibt es wie in Vintage Story nicht");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == t) && ItemCatalog.Source(t).Length > 20, Name(t));
        }
        Assert.Equal(13, MoreTiles.Items.Select(Name).Distinct().Count(), "jede heißt anders");
    }

    [Test]
    public static void TravertineIsSawn()
    {
        ushort saw = Boards.SawOf(Metal.Copper);
        Assert.Equal(new ItemStack(MoreTiles.Travertine, MoreTiles.PerRock), Made(saw, 0, 0, StoneRocks.Travertine), "Travertin mit der Säge");
        Assert.True(Made(StoneRocks.Travertine).Id != MoreTiles.Travertine, "ohne Säge nicht");
    }
}
