using Selfcraft.Core.Content;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Grabsteine, Steinkreuze, Friedhofszaun, Steinbänke und Grabschmuck (<see cref="Graves"/>).</summary>
public static class GraveTests
{
    private static ItemStack[] Grid(Recipe r)
    {
        var grid = new ItemStack[9];
        Array.Fill(grid, ItemStack.Empty);
        var rows = r.Shape!.Split('/');
        int next = 0;
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] == '#') grid[y * 3 + x] = new ItemStack(Recipes.Variants(r.Inputs[next++], false).First(), 1);
        return grid;
    }

    [Test]
    public static void EveryPieceHasRecipeNameTextAndGivesItself()
    {
        ushort[] items = [.. Graves.Items];
        Assert.Equal(87, items.Length, "Stücke");
        Assert.Equal(87, items.Distinct().Count(), "keines doppelt");
        Assert.Equal(87, items.Select(i => ItemRegistry.Get(i).Name).Distinct().Count(), "jedes heißt anders");
        foreach (ushort id in items)
        {
            var def = BlockRegistry.Get(id);
            Assert.True(id is >= Graves.First and < Graves.End && Graves.Is(id), $"{def.Name}: im eigenen Bereich");
            Assert.Equal(id, def.Drop, $"{def.Name}: gibt sich selbst her");
            Assert.True(def.Hardness is > 0 and <= 2, $"{def.Name}: Härte {def.Hardness}");
            var recipes = Recipes.All.Where(r => r.Output.Id == id).ToList();
            Assert.True(recipes.Count == 1 && recipes[0].Id is >= 53700 and < 53800, $"{def.Name}: ein Rezept im eigenen Bereich");
            if (Graves.IsFence(id)) continue; // die Zäune prüft FenceTests, sie stehen gesammelt in der Liste
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name}: in der Liste");
            Assert.True(ItemCatalog.Source(id).Length > 0 && Lexicon.HelpFor(id) is not null, $"{def.Name}: Kurztext und Seite");
        }
        for (int id = Graves.First; id <= Graves.Last; id++)
            if (Graves.Is((ushort)id)) Assert.True(items.Contains(BlockRegistry.Get((ushort)id).Drop), $"Block {id} gibt einen Gegenstand des Friedhofs");
    }

    [Test]
    public static void TheyTurnTowardsThePlayer()
    {
        foreach (ushort id in Graves.Items.Where(i => Graves.IsStone(i) || Graves.IsBench(i) || i is Graves.WoodCross or Graves.IronCross or Graves.Wreath))
        {
            Assert.True(Facings.Has(id), $"{BlockRegistry.Get(id).Name}: hat eine Richtung");
            Assert.Equal(4, Enumerable.Range(0, 4).Select(f => BlockRegistry.Get((ushort)(id + f)).Key).Distinct().Count(), "vier Richtungen");
            for (int f = 0; f < 4; f++) Assert.Equal(id, Facings.Base((ushort)(id + f)), "Grundform");
        }
        Assert.True(!Facings.Has(Graves.Urn) && !Facings.Has(Graves.Candle), "Urne und Licht sehen von allen Seiten gleich aus");
    }

    [Test]
    public static void BenchesAreSeatsAndLightsShine()
    {
        for (int r = 0; r < Graves.RockCount; r++)
            for (int f = 0; f < 4; f++) Assert.True(Furniture.SeatOf(Graves.Bench(r, f)) is { Recovery: > 1 }, "auf der Steinbank kann man sitzen");
        Assert.True(Furniture.SeatOf(Graves.Stone(0, GraveForm.Slab)) is null, "auf der Grabplatte nicht");
        // längs X gebaut schaut man nach Norden oder Süden, sonst nach Osten oder Westen
        for (int look = 0; look < 4; look++)
        {
            Assert.True((Furniture.SitFacing(null!, default, Graves.Bench(3, 0), look) & 1) == 0, "Bank längs X");
            Assert.True((Furniture.SitFacing(null!, default, Graves.Bench(3, 1), look) & 1) == 1, "Bank längs Z");
        }
        Assert.True(BlockRegistry.Get(Graves.CandleLit).LightEmission == 8 && BlockRegistry.Get(Graves.Candle).LightEmission == 0, "nur das brennende Grablicht leuchtet");
    }

    [Test]
    public static void EveryRockHasItsPieces()
    {
        Assert.Equal(Graves.RockCount, Graves.Rocks.Length, "Gesteine");
        foreach (int rock in Enumerable.Range(0, Graves.RockCount))
        {
            ushort block = StoneWalls.Kinds[Graves.Rocks[rock]];
            Assert.Equal(rock, Graves.Nearest(block), $"{BlockRegistry.Get(block).Name}: eigenes Gestein");
            foreach (var r in Recipes.All.Where(r => Graves.IsStone(r.Output.Id) && Graves.RockOf(r.Output.Id) == rock))
                Assert.True(r.Inputs.All(i => i == block) && r.Tool == ToolKind.Hammer, $"{ItemRegistry.Get(r.Output.Id).Name}: nur aus seinem Gestein, mit dem Hammer");
        }
        foreach (ushort kind in StoneWalls.Kinds) Assert.True(Graves.Nearest(kind) is >= 0 and < Graves.RockCount, "jedes Gestein findet ein ähnliches");
    }
}
