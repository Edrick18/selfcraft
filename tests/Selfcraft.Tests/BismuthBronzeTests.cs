using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wismutbronze als eigenes Metall: alles, was die anderen Bronzen können.</summary>
public static class BismuthBronzeTests
{
    private const Metal Bi = Metal.BismuthBronze;

    private static ItemStack[] Grid(params (int Slot, ItemStack Stack)[] cells)
    {
        var grid = new ItemStack[Recipes.GridSize];
        foreach (var (slot, stack) in cells) grid[slot] = stack;
        return grid;
    }

    private static ushort Made(ItemStack[] grid) => Recipes.Match(grid)?.Output.Id ?? 0;

    [Test]
    public static void ZincAndBismuthMakeTheirOwnMetalWithAllItsThings()
    {
        var bar = Casting.Mix([new ItemStack(ItemIds.CopperNugget, Casting.BismuthBronzeCopper), new ItemStack(ItemIds.Sphalerite, Casting.BismuthBronzeZinc),
            new ItemStack(ItemIds.Bismuthinite, Casting.BismuthBronzeBismuth)]);
        Assert.True(bar is { Ok: true, Metal: Bi, Units: Casting.UnitsPerIngot }, "die Mischung gibt Wismutbronze, keine Zinnbronze");

        // Gegenstände: Werkzeuge, Köpfe, Schere, Schlüssel, Hacke, Hammer, Säge, Schilde, Nägel, Schloss, Rüstung
        List<ushort> all =
        [
            Metals.Ingot(Bi), Forging.Plate(Bi), Metals.Tool(Bi, MetalTool.Pickaxe), ToolItems.ShearsOf(Bi), ToolItems.WrenchOf(Bi), OreIds.Pick(Bi),
            ProspectItems.HammerOf(Bi), Boards.SawOf(Bi), Boards.BladeOf(Bi), ProtectionItems.NailsOf(Bi), ProtectionItems.PadlockOf(Bi),
            ArmorParts.ChainRings(Bi), ArmorParts.Platelets(Bi),
        ];
        all.AddRange(Shields.Sizes.Select(s => Shields.Of(Bi, s)));
        foreach (ushort id in all) Assert.True(ItemRegistry.Exists(id) && ItemRegistry.Get(id).Name.Contains("ismutbronze"), $"{id}");
        Assert.Equal(all.Count, all.Distinct().Count(), "jede Kennung einmal");

        // Am Amboss: alles, was dort aus einem Barren wird, mit eigener Rezeptnummer
        foreach (ushort id in new[]
                 {
                     Forging.Plate(Bi), ToolItems.ShearsOf(Bi), ToolItems.WrenchOf(Bi), OreIds.Pick(Bi), ProspectItems.HammerOf(Bi), Boards.BladeOf(Bi),
                     ProtectionItems.NailsOf(Bi), ProtectionItems.PadlockOf(Bi), ArmorParts.ChainRings(Bi), ArmorParts.Platelets(Bi),
                 })
            Assert.True(Forging.All.Any(r => r.Metal == Bi && r.Output.Id == id), $"Vorlage für {ItemRegistry.Get(id).Name}");
        Assert.Equal(Forging.All.Count(), Forging.All.Select(r => r.Id).Distinct().Count(), "keine Vorlagennummer doppelt");
        Recipes.CheckDistinct();

        // Gussform und Kopf: die Köpfe liegen im Kernbereich und werden mit einem Stock zum Werkzeug
        ushort pick = Metals.Tool(Bi, MetalTool.Pickaxe), head = Metals.CastResult(MoldShape.Pickaxe, Bi);
        Assert.True(head == ToolHeads.HeadOf(pick) && head != pick, "aus der Form kommt der Kopf");
        Assert.Equal(pick, Made(Grid((0, new(head, 1)), (3, new(ItemIds.Stick, 1)))), "Kopf auf Stiel");
    }

    [Test]
    public static void GridTakesItAsBronzeButItsArmourStaysItsOwn()
    {
        ItemStack One(ushort id) => new(id, 1);
        ushort board = Recipes.AnyBoard, bar = Metals.Ingot(Bi);

        // Wo ein Rezept Bronze will, taugt sie auch (hier: der Karren)
        Assert.Equal(ItemIds.Cart, Made(Grid((0, One(board)), (1, One(board)), (2, One(board)), (3, One(board)), (4, One(bar)), (5, One(bar)), (6, One(BlockIds.Chest)))),
            "Karren aus Barren der Wismutbronze");

        // Die eigene Rüstung geht vor: aus ihren Blechen wird keine Bronzeplatte
        ushort sheet = Forging.Plate(Bi), own = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.BismuthBronze);
        Assert.Equal(own, Made(Grid((0, One(ItemIds.Cordage)), (2, One(ItemIds.Cordage)), (4, new(sheet, 5)))), "Brustplatte aus Wismutbronze");
        Assert.Equal(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Bronze),
            Made(Grid((0, One(ItemIds.Cordage)), (2, One(ItemIds.Cordage)), (4, new(ItemIds.BronzePlate, 5)))), "die aus Bronze bleibt");

        // Werte wie in Vintage Story: nie stärker als unsere Bronze
        foreach (var form in ArmorParts.OuterForms.Prepend(ArmorForm.Chain))
        {
            var mine = ArmorParts.GuardOf(form, ArmorStuff.BismuthBronze);
            Assert.True(mine.Level == 2 && mine.Share <= ArmorParts.GuardOf(form, ArmorStuff.Bronze).Share && mine.Share > 0.7, $"{form}: {mine.Share}");
        }
        Assert.True(ArmorParts.Exists(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.BismuthBronze), "mit Visier");
    }
}
