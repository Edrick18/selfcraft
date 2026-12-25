using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Was im Wasser schwimmt und was untergeht: nach dem Stoff, im Becken, in der Strömung und beim Tauchen danach.</summary>
public static class WaterWeightTests
{
    [Test]
    public static void HeavySinksAndLightFloats()
    {
        void All(WaterBehavior what, params ushort[] items)
        {
            foreach (ushort id in items) Assert.Equal(what, WaterWeight.Of(id), ItemRegistry.Get(id).Name);
        }
        All(WaterBehavior.Sinks, Metals.Ingot(Metal.Copper), ItemIds.IronPlate, Metals.Tool(Metal.Iron, MetalTool.Pickaxe), Metals.Armor(Metal.Iron, ArmorPiece.Helmet), ItemIds.FlintAxe, ItemIds.Flint, ItemIds.StoneChunk,
            ItemIds.IronOreChunk, ItemIds.OreLump0, ItemIds.Coal, ItemIds.Brick, ItemIds.Bowl, ItemIds.RawBowl, ItemIds.ClayBall, ItemIds.Glass, ItemIds.Bone, ItemIds.Salt,
            BlockIds.Stone, BlockIds.Dirt, BlockIds.Sand, BlockIds.Gravel, BlockIds.Clay, BlockIds.BrickWall, BlockIds.Vessel, BlockIds.CopperAnvil, Glazing.Block);
        All(WaterBehavior.Floats, ItemIds.Stick, ItemIds.Firewood, ItemIds.WoodClub, ItemIds.StickRod, ItemIds.FlintArrow, ItemIds.DryGrass, ItemIds.PlantFiber, ItemIds.Linen, ItemIds.Hide, ItemIds.Leather, ItemIds.Basket,
            ItemIds.Bucket, ItemIds.Tallow, ItemIds.Beeswax, ItemIds.IceLump, ItemIds.Snow, ItemIds.Feather, ItemIds.Charcoal, ItemIds.Bread, ItemIds.Berries, ItemIds.WheatSeeds,
            BlockIds.Log, BlockIds.Planks, BlockIds.Leaves, BlockIds.Chest, BlockIds.Ice, BlockIds.Torch, BlockIds.Barrel);
        All(WaterBehavior.SinksSlowly, ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.RawPoultry, ItemIds.RawFillet, ItemIds.CuredFish);
        Assert.Equal(WaterBehavior.Sinks, WaterWeight.Of(ItemRegistry.All.Single(d => d.Key == "pot_meat_stew").Id), "ein voller Kochtopf sinkt mit dem Topf");
        foreach (var fish in Fishes.All) Assert.Equal(WaterBehavior.SinksSlowly, WaterWeight.Of(Fishes.ItemOf(fish.Kind)), fish.Name);
        foreach (var part in GunParts.All) Assert.Equal(part.Stuff == PartStuff.Wood ? WaterBehavior.Floats : WaterBehavior.Sinks, WaterWeight.Of(part.Item), part.Name);
        // Nach dem Stoff, nicht nach Zufall: Jedes Metall sinkt in jeder Form, jedes Holz schwimmt
        foreach (var metal in Metals.ToolMetals)
        foreach (ushort id in new[] { Metals.Ingot(metal), Metals.Tool(metal, MetalTool.Axe) })
            if (id != 0) Assert.Equal(WaterBehavior.Sinks, WaterWeight.Of(id), ItemRegistry.Get(id).Name);
        foreach (var d in ItemRegistry.All) Assert.True(WaterWeight.Speed(d.Id) is WaterWeight.Rising or WaterWeight.Falling or WaterWeight.Drooping, d.Name);
    }

    [Test]
    public static void ThePoolSortsWhatFallsIn()
    {
        using var g = new BagServerTests.Game();
        var at = Pool(g, deep: 5);
        ushort[] sinks = [Metals.Ingot(Metal.Copper), ItemIds.Flint, ItemIds.Brick], floats = [BlockIds.Log, ItemIds.Stick, ItemIds.Tallow];
        double floor = at.Y, top = at.Y + 5;
        double HeightOf(ushort id) => g.Server.LyingForTest().Single(l => l.Item.Id == id).At.Y;
        void Drop(ushort id, int i, double y) => g.Server.DropItemForTest(new Vec3d(at.X - 0.9 + 0.9 * (i % 3), y, at.Z - 0.9 + 0.9 * (i / 3)), new ItemStack(id, 1));
        g.Server.HoldForTest(() =>
        {
            for (int i = 0; i < 3; i++)
            {
                Drop(sinks[i], i, top - 0.5);
                Drop(floats[i], i + 3, floor + 0.2);
            }
            Drop(ItemIds.RawMeat, 6, top - 0.5);
            Steps(g, 4);
        });
        foreach (ushort id in sinks) Assert.True(HeightOf(id) < floor + 0.05, $"{ItemRegistry.Get(id).Name} liegt am Grund ({HeightOf(id) - floor:0.00})");
        foreach (ushort id in floats) Assert.True(HeightOf(id) > top - 0.4, $"{ItemRegistry.Get(id).Name} schwimmt oben ({HeightOf(id) - floor:0.00})");
        double half = HeightOf(ItemIds.RawMeat) - floor;
        Assert.True(half is > 1.8 and < 3.5, $"Fleisch sinkt langsam ({half:0.00} über dem Grund)");
        g.Server.HoldForTest(() => Steps(g, 12));
        Assert.True(HeightOf(ItemIds.RawMeat) < floor + 0.05, "und kommt doch an");
        Assert.Equal(7, g.Server.LyingForTest().Count, "nichts geht verloren");
        // Wer hinuntertaucht, hebt es auf; das Schwimmende bekommt er oben
        g.Fresh();
        g.A.SendChat($"/tp {(int)System.Math.Floor(at.X)} {(int)floor} {(int)System.Math.Floor(at.Z)}");
        g.Wait(() => sinks.All(id => g.A.Inventory.Snapshot().Any(s => s.Id == id)), "am Grund aufgehoben");
    }

    /// <summary>Eine Wasserrinne trägt beides fort, auch was schon still am Boden lag, bevor das Wasser kam; am Ende fängt es der Trichter.</summary>
    [Test]
    public static void AChannelCarriesHeavyAndLightThings()
    {
        using var g = new BagServerTests.Game();
        var start = g.Feet.Offset(-5, 0, 4);
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 7; x++)
        for (int z = -1; z <= 1; z++)
            blocks.Add((start.Offset(x, 0, z), z != 0 || x is < 0 or > 6 ? BlockIds.Stone : BlockIds.Air));
        var hopper = start.Offset(6, -1, 0);
        blocks.Add((hopper, BlockIds.Hopper));
        blocks.Add((hopper.Offset(0, -1, 0), BlockIds.Chest));
        g.Server.SetBlocks([.. blocks]);
        g.Wait(() => blocks.All(b => g.Block(b.Item1) == b.Item2), "die Rinne steht");
        ushort ingot = Metals.Ingot(Metal.Iron);
        g.Server.HoldForTest(() =>
        {
            g.Server.DropItemForTest(new Vec3d(start.X + 1.5, start.Y + 0.1, start.Z + 0.5), new ItemStack(ItemIds.Flint, 1));
            g.Server.DropItemForTest(new Vec3d(start.X + 2.5, start.Y + 0.1, start.Z + 0.5), new ItemStack(BlockIds.Log, 1));
            Steps(g, 2); // beide liegen still im Trockenen
        });
        g.Server.SetBlockForTest(start, BlockIds.Water);
        var chest = hopper.Offset(0, -1, 0);
        int Arrived(ushort id) => g.Server.ContainerSlotsForTest(chest).Where(s => s.Id == id).Sum(s => s.Count);
        g.Server.HoldForTest(() =>
        {
            Steps(g, 5);
            g.Server.DropItemForTest(new Vec3d(start.X + 1.5, start.Y + 0.6, start.Z + 0.5), new ItemStack(ingot, 1));
            g.Server.DropItemForTest(new Vec3d(start.X + 1.5, start.Y + 0.6, start.Z + 0.5), new ItemStack(ItemIds.Stick, 1));
            Steps(g, 40);
        });
        foreach (ushort id in new[] { ItemIds.Flint, BlockIds.Log, ingot, ItemIds.Stick })
            Assert.Equal(1, Arrived(id), $"{ItemRegistry.Get(id).Name} kommt in der Truhe an ({string.Join(", ", g.Server.LyingForTest().Select(l => $"{ItemRegistry.Get(l.Item.Id).Name} bei {l.At.X - start.X:0.0}"))})");
    }

    /// <summary>Im tiefen Meer geht nichts unerreichbar verloren: Ein Taucher holt jedes sinkende Stück ein, und am Grund bleibt noch fast die ganze Frist.</summary>
    [Test]
    public static void ADiverOvertakesWhatSinks()
    {
        var sea = new Sea();
        foreach (ushort id in new[] { ItemIds.IronPlate, ItemIds.RawMeat })
        {
            var item = new EntityBody(0.125, 0.16) { Position = new Vec3d(0.5, 95, 0.5), Buoyancy = WaterWeight.Speed(id), Drift = WaterWeight.SunkDrift };
            var diver = new PlayerBody { Position = new Vec3d(0.5, 98, 0.5) }; // springt drei Blöcke darüber ins Wasser
            double t = 0, caught = -1;
            for (; t < 120 && !item.OnGround; t += 1 / 60.0)
            {
                item.Step(sea, 0, 0, 0, false, 1 / 60.0);
                diver.Step(sea, default, 1 / 60.0);
                if (caught < 0 && item.Position.Y - diver.Position.Y > -0.7) caught = t;
            }
            Assert.True(caught is > 0 and < 4, $"{ItemRegistry.Get(id).Name}: eingeholt nach {caught:0.0} Sekunden");
            Assert.True(item.OnGround && t < 0.35 * Rules.DroppedItemsSeconds, $"{ItemRegistry.Get(id).Name}: liegt nach {t:0} Sekunden in 45 Blöcken Tiefe");
        }
    }

    private static readonly WorldSettings Rules = new();

    private sealed class Sea : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y < 50 ? BlockIds.Sand : y < 96 ? BlockIds.Water : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static void Steps(BagServerTests.Game g, double seconds)
    {
        for (int i = 0; i < seconds * GameServer.TicksPerSecond; i++) g.Server.StepForTest();
    }

    /// <summary>Ein Becken neben dem Spieler, innen drei Blöcke breit; zurück kommt die Mitte seines Grunds.</summary>
    private static Vec3d Pool(BagServerTests.Game g, int deep)
    {
        var mid = g.Feet.Offset(-4, 0, 0);
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
        for (int y = -1; y <= deep; y++)
            blocks.Add((mid.Offset(x, y, z), y < 0 || System.Math.Max(System.Math.Abs(x), System.Math.Abs(z)) == 2 ? BlockIds.Stone : y < deep ? BlockIds.Water : BlockIds.Air));
        g.Server.SetBlocks([.. blocks]);
        g.Wait(() => blocks.All(b => g.Block(b.Item1) == b.Item2), "das Becken steht");
        return new Vec3d(mid.X + 0.5, mid.Y, mid.Z + 0.5);
    }
}
