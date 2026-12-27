using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Werkzeugköpfe wie in Vintage Story: Form und Amboss geben den Kopf, im Raster kommt der Stiel dazu.</summary>
public static class ToolHeadTests
{
    [Test]
    public static void EveryHeadOnAStickGivesItsTool()
    {
        var grid = new ItemStack[9];
        var wrong = new List<string>();
        foreach (var (head, tool, _, _) in ToolHeads.All)
        {
            Array.Fill(grid, ItemStack.Empty);
            grid[1] = Heat.With(new ItemStack(head, 1), 300);
            grid[4] = new ItemStack(ItemIds.Stick, 1);
            var made = Recipes.Match(grid);
            if (made?.Output.Id != tool || made.Output.Extra != grid[1].Extra || Forging.NeedsHandle(head) || !Forging.NeedsHandle(tool))
                wrong.Add(ItemRegistry.Get(head).Name);
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} Köpfe passen nicht: {string.Join(", ", wrong.Take(6))}");
        Assert.True(ToolHeads.All.Count > 150, $"{ToolHeads.All.Count} Köpfe");
    }

    [Test]
    public static void MoldAndAnvilGiveTheHead()
    {
        ushort pick = Metals.Tool(Metal.Copper, MetalTool.Pickaxe), head = ToolHeads.HeadOf(pick);
        Assert.True(head != pick && ToolHeads.ToolOf(head) == pick, "die Spitzhacke hat einen Kopf");
        Assert.Equal(head, Metals.CastResult(MoldShape.Pickaxe, Metal.Copper), "aus der Form");
        var smith = Forging.For(Metals.Ingot(Metal.Copper)).First(r => r.Output.Id == pick);
        Assert.Equal(head, Forging.Finished(smith, 800).Id, "vom Amboss");
        Assert.Equal(Casting.Units(new ItemStack(pick, 1), out _), Casting.Units(new ItemStack(head, 1), out _), "der Kopf schmilzt wie das neue Werkzeug ein");
        Assert.True(Hardening.HoldsHeat(head) && ItemRegistry.MaxStack(head) == 1, "heiß aus der Form, einzeln im Feld");
        Assert.True(ItemCatalog.ProcessesFor(head).Any(p => p.Station == ContainerKind.Anvil), "die Liste nennt den Amboss");
        Assert.True(ItemRegistry.Get(head).Name.StartsWith("Kopf für "), ItemRegistry.Get(head).Name);
    }

    [Test]
    public static void HeadsLookLikeTheirToolWithoutTheHandle()
    {
        foreach (var (head, tool, _, _) in ToolHeads.All)
        {
            var body = Models.Tool(head);
            Assert.True(body is { Count: > 0 } && body.Count < Models.Tool(tool)!.Count, ItemRegistry.Get(head).Name + ": ohne Stiel");
            Assert.True(body!.All(b => b.Tile != BlockRegistry.TileToolWood && b.Tile != BlockRegistry.TileToolLeather), ItemRegistry.Get(head).Name + ": kein Holz und kein Griff");
        }
    }
}
