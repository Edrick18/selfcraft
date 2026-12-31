using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Puddelofen auf dem Server.</summary>
public static partial class SteelTests
{
    /// <summary>Ofen in einer Reihe nach Osten, vorn ist Süden; Anna steht davor. Zurück kommt der Herd.</summary>
    private static BlockPos Furnace(Game g, int chimney = 3)
    {
        var h = g.At;
        var parts = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
            for (int z = -1; z <= 3; z++) parts.Add((h.Offset(x, -1, z), BlockIds.Stone));
        parts.AddRange([(h.Offset(-1, 0, 0), SteelIds.Firebox), (h, SteelIds.Hearth), (h.Offset(1, 0, 0), SteelIds.Flue)]);
        for (int y = 1; y <= chimney; y++) parts.Add((h.Offset(1, y, 0), Shapes.Chimney(Shapes.ChimneyMaterials[0])));
        g.Server.SetBlocks([.. parts]);
        g.Wait(() => g.Block(h.Offset(1, 0, 0)) == SteelIds.Flue && Shapes.IsChimney(g.Block(h.Offset(1, chimney, 0))), "der Ofen steht");
        g.Stand(h.Offset(0, 0, 2), 0);
        return h;
    }

    private static PuddleView? Look(Game g, BlockPos h) => Puddling.View(g.Anna.Displays.GetValueOrDefault(h));

    private static void Light(Game g, BlockPos h)
    {
        g.Hand(BlockIds.Torch);
        g.Anna.Ignite(h.Offset(-1, 0, 0), false);
        g.Anna.Ignite(h.Offset(-1, 0, 0), true);
    }

    private static void Stir(Game g, BlockPos h, Func<bool> until, string what, double seconds = 30)
    {
        g.Hand(SteelIds.Rabble);
        long next = 0;
        g.Wait(() =>
        {
            if (g.Server.TickForTest >= next)
            {
                g.Anna.Grind(h);
                next = g.Server.TickForTest + 4;
            }
            return until();
        }, what, seconds);
    }

    [Test]
    public static void StirredPigIronBecomesBlooms()
    {
        using var g = new Game();
        var h = Furnace(g);
        // Kohle in die Feuerung, Roheisen in den Herd: jeder Teil nimmt beides
        g.Hand(ItemIds.Coal, 20);
        g.Anna.UseBlock(h.Offset(-1, 0, 0));
        g.Wait(() => g.Count(h, ItemIds.Coal) == 20 && g.Held.IsEmpty, "Kohle liegt darin");
        g.Hand(ItemIds.PigIron, 20);
        g.Anna.UseBlock(h);
        g.Wait(() => g.Count(h, ItemIds.PigIron) == Puddling.PigLimit && g.Held.Count == 4, "zwei Hitzen Roheisen, der Rest bleibt in der Hand");
        Light(g, h);
        g.Wait(() => SteelIds.IsHot(g.Block(h)) && SteelIds.IsHot(g.Block(h.Offset(-1, 0, 0))) && SteelIds.IsHot(g.Block(h.Offset(1, 0, 0))), "alle drei Teile glühen");
        g.Wait(() => Look(g, h) is { Step: PuddleStep.Boiling }, "geschmolzen und kocht", 40);
        Assert.True(Look(g, h) is { Charge: Puddling.Charge }, "acht auf einmal");
        // ohne Rühren geschieht nichts, außer dass Eisen verbrennt
        var before = g.Server.SteelForTest(h)!.Value.Progress;
        g.Wait(() => Look(g, h) is { Waste: > 0.08 }, "ungerührt verbrennt es");
        Assert.Equal(before, g.Server.SteelForTest(h)!.Value.Progress, "ungerührt kommt es nicht voran");
        Stir(g, h, () => g.Count(h, ItemIds.Bloom) > 0, "gerührt werden daraus Luppen");
        int blooms = g.Count(h, ItemIds.Bloom);
        Assert.True(blooms is 6 or 7, $"ein wenig ist verbrannt: {blooms}");
        Assert.True(g.Count(h, ItemIds.Slag) >= 4, "Schlacke ist angefallen");
        Assert.Equal(8, g.Count(h, ItemIds.PigIron) + g.Server.SteelForTest(h)!.Value.Setting, "die zweite Hitze ist noch ganz");
        // glühend: mit bloßer Hand nicht, mit der Zange schon
        g.Hand(0);
        g.Anna.UseBlock(h);
        g.Wait(() => g.LastChat.Contains("Zange"), "zu heiß für die Hand");
        Assert.Equal(blooms, g.Count(h, ItemIds.Bloom), "noch darin");
    }

    [Test]
    public static void WellStirredNothingIsLost()
    {
        using var g = new Game();
        var h = Furnace(g);
        g.Put(h, Puddling.FuelSlot, ItemIds.Coal, 30);
        Light(g, h);
        g.Server.SetSteelForTest(h, 1300, 8, progress: 0, phase: (int)PuddleStep.Boiling);
        Stir(g, h, () => g.Count(h, ItemIds.Bloom) > 0, "Luppen");
        Assert.Equal(8, g.Count(h, ItemIds.Bloom), "aus acht Roheisen acht Luppen");
        Assert.True(g.Server.ContainerSlotsForTest(h)[Puddling.BloomSlot] is var b && Heat.Of(b) > 1000, "schmiedeheiß");
    }

    [Test]
    public static void UnfinishedFurnacesSayWhatIsMissing()
    {
        using var g = new Game();
        var h = Furnace(g, chimney: 2);
        g.Put(h, Puddling.FuelSlot, ItemIds.Coal, 5);
        Light(g, h);
        g.Wait(() => g.LastChat.Contains("Schornstein"), "zwei Blöcke ziehen nicht genug");
        Assert.True(!g.Server.SteelForTest(h)!.Value.Lit, "bleibt aus");
        g.Set((h.Offset(1, 3, 0), Shapes.Chimney(Shapes.ChimneyMaterials[0])));
        Light(g, h);
        g.Wait(() => g.Server.SteelForTest(h)!.Value.Lit, "mit drei brennt er");
        // die Feuerung fehlt: Er geht aus, nichts geht verloren
        g.Server.SetSteelForTest(h, 1300, 8, phase: (int)PuddleStep.Boiling);
        g.Server.SetBlocks((h.Offset(-1, 0, 0), BlockIds.Air));
        g.Wait(() => Look(g, h) is { Fault: PuddleFault.Firebox, Lit: false } && !SteelIds.IsHot(g.Block(h)), "ohne Feuerung geht er aus");
        g.Hand(ToolItem());
        g.Anna.RequestBreak(h);
        g.Wait(() => g.Block(h) == BlockIds.Air && g.Have(ItemIds.PigIron) == 8 && g.Have(SteelIds.Hearth) == 1, "das Eisen im Herd liegt als Roheisen da");
    }

    /// <summary>Eine Spitzhacke, die jeden Block des Pakets abbaut.</summary>
    private static ItemStack ToolItem() => new(ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Pickaxe, Tier: >= 3 }).Id, 1);

    [Test]
    public static void AFullHearthWaits()
    {
        using var g = new Game();
        var h = Furnace(g);
        int full = ItemRegistry.MaxStack(ItemIds.Slag);
        g.Put(h, Puddling.SlagSlot, ItemIds.Slag, full);
        g.Put(h, Puddling.FuelSlot, ItemIds.Coal, 30);
        Light(g, h);
        g.Server.SetSteelForTest(h, 1300, 8, progress: 1, phase: (int)PuddleStep.Done);
        g.Ticks(40);
        Assert.True(g.Count(h, ItemIds.Bloom) == 0 && g.Server.SteelForTest(h)!.Value.Setting == 8, "ohne Platz für die Schlacke bleibt alles im Herd");
        g.Hand(0);
        g.Anna.UseBlock(h);
        g.Wait(() => g.Have(ItemIds.Slag) == full && g.Count(h, ItemIds.Bloom) == 8, "Schlacke heraus, dann kommen die Luppen");
    }

    /// <summary>Trichter bringen Kohle und Roheisen, ein Greifer nimmt die Luppen heraus.</summary>
    [Test]
    public static void HoppersFeedIt()
    {
        using var g = new Game();
        var h = Furnace(g);
        BlockPos coal = h.Offset(0, 1, 0), chest = h.Offset(0, 2, 0);
        g.Server.SetBlocks((coal, BlockIds.Hopper), (chest, BlockIds.Chest));
        g.Wait(() => g.Block(chest) == BlockIds.Chest, "Trichter und Truhe stehen");
        g.Put(chest, 0, ItemIds.Coal, 6);
        g.Put(chest, 1, ItemIds.PigIron, 10);
        g.Wait(() => g.Count(h, ItemIds.Coal) == 6 && g.Count(h, ItemIds.PigIron) == 10, "beides kommt an", 60);
        // unter dem Herd nimmt ein Trichter Fertiges heraus, nie das Roheisen
        var below = h.Offset(0, -1, 0);
        var store = h.Offset(0, -2, 0);
        g.Server.SetBlocks((store, BlockIds.Chest), (below, BlockIds.Hopper));
        g.Wait(() => g.Block(below) == BlockIds.Hopper, "Trichter darunter");
        g.Put(h, Puddling.BloomSlot, ItemIds.Bloom, 5);
        g.Put(h, Puddling.SlagSlot, ItemIds.Slag, 3);
        g.Wait(() => g.Count(store, ItemIds.Bloom) == 5 && g.Count(store, ItemIds.Slag) == 3, "Luppen und Schlacke in der Truhe", 60);
        Assert.Equal(10, g.Count(h, ItemIds.PigIron), "Roheisen bleibt");
    }

    [Test]
    public static void AHeatSurvivesARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos h;
            using (var g = new Game(dir))
            {
                h = Furnace(g);
                g.Put(h, Puddling.FuelSlot, ItemIds.Coal, 30);
                Light(g, h);
                g.Wait(() => g.Server.SteelForTest(h)!.Value.Lit, "brennt");
                g.Server.SetSteelForTest(h, 1320, 7, progress: 0.4, phase: (int)PuddleStep.Boiling, burnt: 12);
                g.Ticks(3);
            }
            using (var g = new Game(dir, h, speed: 0.1))
            {
                g.Wait(() => Look(g, h) is { Step: PuddleStep.Boiling, Charge: 7, Lit: true }, "die Hitze ist noch da");
                var now = g.Server.SteelForTest(h)!.Value;
                Assert.True(Math.Abs(now.Progress - 0.4) < 1e-6 && now.Temperature > 1200, "Fortschritt und Wärme auch");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
