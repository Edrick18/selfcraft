using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 6, Teil 3: Feuerton, Feuerziegel, Rennofen und Tiegel-Einheiten wie in Vintage Story.</summary>
public static class FireClayTests
{
    [Test]
    public static void FireClayChainUnitsAndBloomeryRules()
    {
        // Feuerstein brennen: ab 1000 °C, also nicht im Holzfeuer, aber mit Holzkohle
        var calcine = Cooking.Single(ItemIds.Flint);
        Assert.True(calcine.Output == ItemIds.CalcinedFlint && calcine.MeltPoint == 1000, "Feuerstein wird ab 1000 °C gebrannt");
        Assert.True(Heat.FuelTemperature(ItemIds.Firewood) < 1000 && Heat.FuelTemperature(ItemIds.Charcoal) >= 1000, "Holz reicht nicht, Holzkohle schon");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.CalcinedFlint) is { Output: ItemIds.FlintPowder, OutputCount: 1 }, "Handmühle mahlt gebrannten Feuerstein");
        var fireClay = Recipes.All.Single(r => r.Output.Id == ItemIds.FireClay);
        Assert.True(fireClay.Output.Count == 8 && fireClay.Inputs.Count(i => i == ItemIds.ClayBall) == 8 && fireClay.Inputs.Count(i => i == ItemIds.FlintPowder) == 1,
            "8 Ton und 1 Feuersteinmehl geben 8 Feuerton");

        // Feuerton formt den Lehmbackofen; die Ziegel legt man wie in Vintage Story im Raster (4 je Stück) und brennt sie in der Grube
        Assert.Equal(WorkKind.FireClay, Workpieces.KindFor(ItemIds.FireClay), "Feuerton in der Hand formt");
        Assert.True(Workpieces.IsClay(WorkKind.FireClay) && Workpieces.Material(WorkKind.FireClay) == ItemIds.FireClay, "wie Ton, aus Feuerton");
        foreach (var (raw, clay) in new[] { (ItemIds.RawFireBrick, ItemIds.FireClay), (ItemIds.RawBrick, ItemIds.ClayBall) })
        {
            var brick = Recipes.All.Single(r => r.Output.Id == raw);
            Assert.True(brick.Output.Count == 1 && brick.Shape == "##/##" && brick.Inputs.Length == 4 && brick.Inputs.All(i => i == clay), $"{raw}: ein Ziegel aus vier Klumpen");
            Assert.True(!Workpieces.Making(raw).Any(), $"{raw}: wird nicht geformt");
        }
        Assert.Equal(ItemIds.FireBrick, FireRules.Fired(ItemIds.RawFireBrick), "in der Brenngrube gebrannt");
        Assert.True(GroundPiles.Layout(ItemIds.FireBrick) == (1, 24) && FireRules.KilnBatch(ItemIds.RawFireBrick) == 12, "Haufen am Boden, zwölf in der Grube");
        var shown = Models.Shown(BlockIds.PitKiln, [new ItemStack(ItemIds.RawFireBrick, 12)]);
        Assert.True(shown.Count == 12 && shown.All(b => b.Tile == BlockRegistry.TileFireClayFace), "zwölf Feuerziegel in der Grube sichtbar, hell");

        // Rennofen und Kamin aus Feuerziegeln (Vintage Story: 8 und 4)
        var bloomery = Recipes.All.Single(r => r.Output.Id == BlockIds.Bloomery);
        var chimney = Recipes.All.Single(r => r.Output.Id == BlockIds.BloomeryChimney);
        Assert.True(bloomery.Inputs.Length == 8 && bloomery.Inputs.All(i => i == ItemIds.FireBrick), "Rennofen aus 8 Feuerziegeln");
        Assert.True(chimney.Inputs.Length == 4 && chimney.Inputs.All(i => i == ItemIds.FireBrick), "Kamin aus 4 Feuerziegeln");
        Assert.True(Smithing.OrePerBloom == 20 && Smithing.MaxBlooms == 6 && Smithing.BloomHours == 10 && Smithing.ChimneyParts == 1, "20 Brocken je Luppe, 10 Stunden, ein Kamin");
        Assert.True(Mechanics.OrePerBlastIngot == 10, "Hochofen: 10 Brocken je Barren");

        // Alles in der Liste, mit Weg dorthin
        foreach (var id in new[] { ItemIds.CalcinedFlint, ItemIds.FlintPowder, ItemIds.FireClay, ItemIds.RawFireBrick, ItemIds.FireBrick })
        {
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{ItemRegistry.Get(id).Name} in der Liste");
            Assert.True(ItemCatalog.RecipesFor(id).Any() || ItemCatalog.ProcessesFor(id).Any(), $"{ItemRegistry.Get(id).Name}: Weg dorthin");
        }
        Assert.True(ItemCatalog.RecipesFor(ItemIds.RawFireBrick).Any(r => r.Inputs.All(i => i == ItemIds.FireClay)), "aus Feuerton im Raster");

        // Erz: mehr Brocken je Block, weil ein Barren jetzt 20 Brocken braucht
        var rng = new Random(5);
        var pick = ItemRegistry.Get(Metals.Tool(Metal.Bronze, MetalTool.Pickaxe)).Tool;
        var copper = Enumerable.Range(0, 400).Select(_ => BlockDrops.Roll(BlockIds.CopperOre, pick, rng).Where(s => OreLumps.Is(s.Id)).Sum(s => s.Count * OreLumps.Chunks(s.Id).Count)).ToList();
        Assert.True(copper.All(c => c is 4 or 8) && copper.Average() is > 4.6 and < 5.4,
            $"mittleres Kupfererz gibt 1,25 Klumpen zu 4 Brocken wie in Vintage Story ({copper.Min()}–{copper.Max()}, im Schnitt {copper.Average():0.00})");
    }

    [Test]
    public static void BloomeryNeedsHotFuel()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
                Settings = new WorldSettings { DayLengthMinutes = 0.5f },
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Rennofen mit Kamin: Feuerholz ist zu kalt, Holzkohle geht; zu wenig Erz für eine Luppe wird abgelehnt
            var bloomery = feet.Offset(-2, 0, 2);
            server.SetBlocks((bloomery.Offset(0, -1, 0), BlockIds.Granite), (bloomery, BlockIds.Bloomery), (bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney),
                (bloomery.Offset(1, 0, 0), BlockIds.Bellows));
            Assert.Eventually(() => a.World.GetBlock(bloomery.Offset(0, 1, 0)) == BlockIds.BloomeryChimney, Pump, "Rennofen mit Kamin");
            server.PutInContainerForTest(bloomery, ContainerRules.InputSlot, new ItemStack(ItemIds.IronOreChunk, 64));
            server.PutInContainerForTest(bloomery, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 8));
            server.LightForTest(bloomery);
            Thread.Sleep(200);
            Pump();
            Assert.True(a.World.GetBlock(bloomery) == BlockIds.Bloomery, "mit Feuerholz zündet er nicht");
            server.PutInContainerForTest(bloomery, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 2));
            server.LightForTest(bloomery);
            Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.BloomeryLit, Pump, "mit Holzkohle brennt er");
            string Look() => HearthView.BloomeryText(a.Displays.GetValueOrDefault(bloomery));
            var slots = server.ContainerSlotsForTest(bloomery);
            Assert.True(slots[ContainerRules.InputSlot].Count == 24 && slots[ContainerRules.FuelSlot].IsEmpty, "zwei Holzkohle reichen für zwei Luppen: 40 Brocken genommen");
            Assert.Eventually(() => Look().Contains("Brennt: 2 Luppen"), Pump, "zwei Luppen im Brand");
            // halber Brand: noch nichts heraus (10 Spielstunden = 12,5 s Spielzeit, zehnfach schnell 1,25 s)
            Thread.Sleep(300);
            Assert.True(server.ContainerSlotsForTest(bloomery)[ContainerRules.OutputSlot].IsEmpty, "nach drei Stunden noch keine Luppe");
            Assert.Eventually(() => server.ContainerSlotsForTest(bloomery)[ContainerRules.OutputSlot] is { Id: ItemIds.Bloom, Count: 2 }, Pump, "zwei Luppen");
            Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.Bloomery, Pump, "danach aus");
            Assert.True(Heat.Of(server.ContainerSlotsForTest(bloomery)[ContainerRules.OutputSlot]) > 500, "die Luppen kommen heiß heraus");
            Assert.Eventually(() => Look().StartsWith("Fertig: 2 Luppen") && !Look().Contains("Blasebalg"), Pump, "fertig, der Blasebalg spielt keine Rolle");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
