using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Standkorb: der Behälter der Steinzeit, aus nichts als Schilf.</summary>
public static class ReedBasketTests
{
    [Test]
    public static void WovenFromReedAlone()
    {
        var grid = new ItemStack[Recipes.GridSize];
        foreach (int slot in (int[])[0, 2, 3, 4, 5, 6, 7, 8]) grid[slot] = new ItemStack(ItemIds.ReedStalk, ReedBaskets.Stalks / 8);
        Assert.Equal(new ItemStack(BlockIds.ReedBasket, 1), Recipes.Match(grid)!.Output, "acht Bündel aus Halmen");
        System.Array.Fill(grid, ItemStack.Empty);
        (grid[0], grid[1]) = (new(ItemIds.FlintKnife, 1), new(BlockIds.ReedBasket, 1));
        var back = Recipes.Match(grid, out int tool)!;
        Assert.True(back.Output == new ItemStack(ItemIds.ReedStalk, ReedBaskets.StalksBack) && tool == 0, "das Messer schneidet ihn auf und bleibt");
        Assert.True(ReedBaskets.StalksBack < ReedBaskets.Stalks && CraftBook.Dismantles(back), "und kein Fertiger tut das von selbst");
    }

    [Test]
    public static void HoldsEightAndBelongsToTheStore()
    {
        var kind = ContainerRules.KindOf(BlockIds.ReedBasket);
        Assert.Equal(ContainerKind.ReedBasket, kind, "ein Behälter");
        Assert.Equal(8, ContainerRules.SlotCount(kind), "Felder wie im Vorbild");
        Assert.Equal(BlockRegistry.Get(BlockIds.ReedBasket).Name, ContainerRules.Title(kind), "Titel des Fensters");
        Assert.True(ContainerRules.IsStorage(kind) && ContainerRules.IsPantry(kind) && ContainerRules.IsPlain(kind) && BlockRegistry.IsStorageNode(BlockIds.ReedBasket), "wie das Vorratsgefäß");
        Assert.True(ContainerRules.Accepts(kind, 0, ItemIds.StoneChunk) && ContainerRules.OutputSlots(kind).Count() == 8, "nimmt alles und gibt alles wieder her");
        Assert.True(BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.ReedBasket), null) < BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Chest), null), "schneller weggeräumt als eine Truhe");
    }

    [Test]
    public static void ItsFormFitsItsBox()
    {
        var def = BlockRegistry.Get(BlockIds.ReedBasket);
        var boxes = Models.Block(BlockIds.ReedBasket)!;
        Assert.True(boxes.Count >= 25, $"{boxes.Count} Quader");
        Assert.True(boxes.Min(b => b.Y0) >= 0 && MathF.Abs(boxes.Max(b => b.Y1) - def.Box.Y1) < 0.5f, "steht auf dem Boden, so hoch wie sein Kasten");
        Assert.True(MathF.Abs(boxes.Min(b => b.X0) + boxes.Max(b => b.X1) - 16) < 0.2f && MathF.Abs(boxes.Min(b => b.Z0) + boxes.Max(b => b.Z1) - 16) < 0.2f, "steht in der Mitte");
        int n = TextureAtlas.TileSize;
        int filled = Enumerable.Range(0, n * n).Count(i => TextureAtlas.PixelHi(def.ItemTile, i % n, i / n).A > 0);
        Assert.True(filled > n * n / 4, $"das Symbol hat {filled} Bildpunkte");
    }
}
