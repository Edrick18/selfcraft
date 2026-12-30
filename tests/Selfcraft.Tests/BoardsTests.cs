using Selfcraft.Core.Effects;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bretter und Handsägen: zwölf Bretter aus einem Stamm, vier sind ein Block, und beim Hin und Her wird es nie mehr.</summary>
public static class BoardsTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static ItemStack[] Grid(params (int Slot, ushort Id)[] put)
    {
        var grid = new ItemStack[Recipes.GridSize];
        foreach (var (slot, id) in put) grid[slot] = new ItemStack(id, 1);
        return grid;
    }

    [Test]
    public static void EveryWoodHasItsBoard()
    {
        Assert.True(Boards.All.SequenceEqual([.. Enumerable.Range(1900, 12).Select(i => (ushort)i), (ushort)25008, (ushort)25009]), "1900 bis 1911, dahinter altes und uraltes Brett; die Nummern stehen in Spielständen");
        Assert.True(Boards.All.Select(Boards.BlockOf).SequenceEqual([.. Trees.AllPlanks, JoineryIds.AgedPlanks, JoineryIds.VeryAgedPlanks]), "in der Reihenfolge der Bretterblöcke");
        foreach (ushort board in Boards.All)
        {
            Assert.True(Name(board).EndsWith("brett", StringComparison.OrdinalIgnoreCase), $"Name in der Einzahl: {Name(board)}");
            Assert.Equal(board, Boards.OfPlanks(Boards.BlockOf(board)), $"{Name(board)}: hin und zurück");
            Assert.True(FireRules.FuelSeconds(board) > 0 && Heat.FuelTemperature(board) > 0, $"{Name(board)}: brennt");
        }
        foreach (var t in Trees.All)
            Assert.Equal(Trees.PlanksOf(t.Log), Boards.BlockOf(Boards.OfLog(t.Log)), $"{Name(t.Log)}: seine eigenen Bretter");
        Assert.Equal("Eichenbrett", Name(ItemIds.Board0), "Eiche steht vorn");
    }

    [Test]
    public static void SawingAndNailingNeverGains()
    {
        ushort saw = Boards.SawOf(Metal.Copper);
        foreach (ushort board in Boards.All)
        {
            ushort block = Boards.BlockOf(board);
            Assert.Equal(new ItemStack(block, 1), Recipes.Match(Grid((0, board), (1, board), (3, board), (4, board)))!.Output, $"{Name(block)}: aus {Boards.PerBlock} Brettern");
            var back = Recipes.Match(Grid((1, saw), (4, block)), out int tool);
            Assert.True(back!.Output == new ItemStack(board, Boards.PerBlock) && tool == 1, $"{Name(block)}: die Säge holt sie wieder heraus und bleibt liegen");
        }
        // Treppen und Halbblöcke: über alle Wege darf aus einem Brett nie mehr als eines werden
        int m = System.Array.FindIndex(Shapes.Materials, x => x.Block == BlockIds.Planks);
        foreach (var (shape, boards) in new[] { (Shapes.Stair(m), Boards.PerStair), (Shapes.Slab(m), Boards.PerSlab) })
        {
            Assert.Equal(new ItemStack(ItemIds.Board0, boards), Recipes.Match(Grid((1, saw), (4, shape)))!.Output, $"{Name(shape)}: zersägt");
            foreach (var r in Recipes.All.Where(r => r.Output.Id == shape && r.Inputs.All(x => x == BlockIds.Planks)))
                Assert.True(r.Output.Count * boards <= Enumerable.Range(0, r.Inputs.Length).Sum(r.Amount) * Boards.PerBlock, $"Rezept {r.Id}: kein Gewinn beim Zersägen");
        }
        Assert.True(Recipes.Match(Grid((0, 1900), (1, 1901), (3, 1900), (4, 1901))) is null, "ein Block ist aus einer Holzart");
        Assert.True(Recipes.All.Where(r => Boards.Is(r.Output.Id)).All(CraftBook.Dismantles), "die Fertiger zersägen keine Blöcke von selbst");
    }

    [Test]
    public static void OneSawOfEachMetal()
    {
        Metal[] metals = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];
        int[] durability = [250, 400, 900, 2250]; // Vintage Story
        var wood = BlockRegistry.Get(BlockIds.Log);
        var looks = new List<string>();
        double before = double.MaxValue;
        for (int i = 0; i < metals.Length; i++)
        {
            ushort saw = Boards.SawOf(metals[i]), blade = Boards.BladeOf(metals[i]);
            Assert.True(blade == 1912 + i && saw == 1916 + i, "die Nummern stehen in Spielständen");
            var tool = ItemRegistry.Tool(saw)!;
            var axe = ItemRegistry.Tool(Metals.Tool(metals[i], MetalTool.Axe))!;
            Assert.True(tool.Kind == ToolKind.Saw && tool.Durability == durability[i] && tool.Tier == axe.Tier, $"{Name(saw)}: {tool}");
            double takes = BlockDrops.BreakSeconds(wood, tool);
            Assert.True(takes < before && takes > BlockDrops.BreakSeconds(wood, axe) && takes < BlockDrops.BreakSeconds(wood, null), $"{Name(saw)}: schneller als die davor, langsamer als das Beil ({takes:0.00} s)");
            before = takes;
            Assert.True(!Trees.Fells(BlockIds.Log, tool), $"{Name(saw)}: nimmt nur einen Stamm heraus");

            var smith = Forging.For(Metals.Ingot(metals[i])).Single(r => r.Output.Id == blade);
            Assert.True(smith.Id == blade && smith.Ingots == 1 && Forging.Get(smith.Id) == smith, $"{Name(blade)}: am Amboss aus einem Barren");
            Assert.Equal(saw, Recipes.Match(Grid((1, blade), (4, ItemIds.Stick)))!.Output.Id, $"{Name(saw)}: Blatt über Stock");
            Assert.Equal(metals[i] is Metal.Iron or Metal.Steel, Hardening.Hardenable(saw), $"{Name(saw)}: härten");

            var parts = Models.Tool(saw)!;
            Assert.True(parts.Count(p => p.RotZ == Models.ToolTurn + 45) >= 6, $"{Name(saw)}: eine Reihe Zähne");
            looks.Add($"{parts.Count}:{string.Join(",", parts.Select(p => p.Tile).Distinct().Order())}");
        }
        Assert.Equal(metals.Length, looks.Distinct().Count(), "vier Metalle, vier Bauarten");
        // Hinter diesen Kacheln hängen andere Gruppen: Jedes Symbol muss sein eigener Körper sein, freigestellt und in seinem Metall
        var icons = metals.Select(m => TextureAtlas.BuildTileRgba(ItemRegistry.Get(Boards.SawOf(m)).Tile)).ToArray();
        for (int i = 0; i < icons.Length; i++)
        {
            int solid = Enumerable.Range(0, icons[i].Length / 4).Count(p => icons[i][p * 4 + 3] >= 128), all = icons[i].Length / 4;
            Assert.True(solid > all / 10 && solid < all / 2, $"{Name(Boards.SawOf(metals[i]))}: das Symbol zeigt die Säge ({solid} von {all} Bildpunkten)");
            Assert.True(icons.Skip(i + 1).All(o => !o.SequenceEqual(icons[i])), $"{Name(Boards.SawOf(metals[i]))}: eigenes Symbol");
        }
        Assert.Equal(SwingStyle.Saw, Motion.StyleFor(ItemRegistry.Tool(Boards.SawOf(Metal.Iron))), "sägt und hackt nicht");
    }

    [Test]
    public static void EverySawCutsBoards()
    {
        foreach (ushort id in new[] { Boards.SawOf(Metal.Copper), ItemIds.CrankSaw, ItemIds.Chainsaw })
        {
            var s = new ItemStack(id, 1);
            Assert.True(Boards.IsSaw(s) && Recipes.Serves(s, ToolKind.Saw), $"{Name(id)}: sägt");
            Assert.Equal(ItemIds.Board0, Recipes.Match(Grid((1, id), (4, BlockIds.Planks)))!.Output.Id, $"{Name(id)}: im Raster");
        }
        var empty = new ItemStack(ItemIds.Chainsaw, 1, ItemRegistry.Get(ItemIds.Chainsaw).Durability);
        Assert.True(!ElectricItems.IsEmpty(empty) || !Boards.IsSaw(empty), "mit leerem Akku nicht");
        Assert.True(!Boards.IsSaw(new ItemStack(Metals.Tool(Metal.Steel, MetalTool.Axe), 1)) && !Boards.IsSaw(ItemStack.Empty), "ein Beil ist keine Säge");
    }
}
