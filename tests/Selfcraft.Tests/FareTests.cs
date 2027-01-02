using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Essen wie in Vintage Story: Raubtierfleisch, Pökelgeflügel, eingelegte Sojabohnen und das Nachlassen beim Verderben.</summary>
public static class FareTests
{
    [Test]
    public static void PredatorsGiveBushmeat()
    {
        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear, EntityKind.Fox, EntityKind.Raccoon, EntityKind.Hyena })
        {
            var drops = Creatures.All.Single(c => c.Kind == kind).Drops;
            Assert.True(drops.Any(d => d.Item == ItemIds.RawBushmeat) && !drops.Any(d => d.Item == ItemIds.RawMeat), $"{kind}: Raubtierfleisch");
        }
        foreach (var breed in new[] { Breeds.Of(EntityKind.Bear, Breeds.Black), Breeds.Of(EntityKind.Bear, Breeds.Polar), Breeds.Of(EntityKind.Wolf, Breeds.Steppe) })
            Assert.True(breed!.Drops!.Any(d => d.Item == ItemIds.RawBushmeat), breed.Male + ": Raubtierfleisch");
    }

    [Test]
    public static void NewFoodsCookCureAndKeep()
    {
        Assert.Equal(ItemIds.CookedBushmeat, Cooking.Single(ItemIds.RawBushmeat).Output, "Raubtierfleisch brät man");
        Assert.True(Larder.CureOf(ItemIds.RawPoultry)!.Cured == ItemIds.CuredPoultry && Larder.CureOf(ItemIds.RawBushmeat)!.Cured == ItemIds.CuredBushmeat
                    && Larder.CureOf(ItemIds.Soybean)!.Cured == ItemIds.PickledSoybeans, "Pökeln und Einlegen");
        foreach (var (item, satiety, hours) in new (ushort, float, double)[]
                 {
                     (ItemIds.CuredPoultry, 150, 8760 + 4380), (ItemIds.CuredBushmeat, 90, 8760 + 4380), (ItemIds.CookedBushmeat, 120, 120 + 36), (ItemIds.PickledSoybeans, 150, 4320 + 432),
                 })
        {
            Assert.Equal(satiety, ItemRegistry.Get(item).Food!.Satiety, ItemRegistry.Get(item).Name);
            Assert.Equal(hours / 24, Farming.ShelfLifeDays(item), ItemRegistry.Get(item).Name + ": hält");
            Assert.True(Selfcraft.Core.Meshing.Models.ItemForm(item) is { Count: > 0 }, ItemRegistry.Get(item).Name + ": eigene Form");
        }
    }

    [Test]
    public static void SpoilingFoodFillsLess()
    {
        var (fresh, transition, _) = Farming.Perish(ItemIds.CookedMeat);
        var meat = new ItemStack(ItemIds.CookedMeat, 1) with { Data = (int)((fresh + transition) * 60) };
        Assert.Equal(1f, Farming.Goodness(meat, 0, 1), "frisch");
        Assert.Equal(0.5f, Farming.Goodness(meat, (fresh + transition / 2) * 60, 1), "halb durch die Zeit am Verderben");
        Assert.Equal(1f, Farming.Goodness(meat, 0, 0), "verdirbt nichts, lässt nichts nach");
    }

    [Test]
    public static void JuiceAndWineSpoilInBucketJugAndCup()
    {
        foreach (var (id, days) in new (ushort, double)[]
                 {
                     (ItemIds.CupGrapeJuice, 9), (ItemIds.BucketGrapeJuice, 9), (ItemIds.CupBeer, 142), (ItemIds.BucketGrapeWine, 142), (ItemIds.JugJuice, 9), (ItemIds.JugWine, 142),
                 })
            Assert.Equal(days, Farming.ShelfLifeDays(id), ItemRegistry.Get(id).Name + ": hält");
        foreach (var id in new[] { ItemIds.BucketVodka, ItemIds.CupVodka, ItemIds.BucketWort, ItemIds.BucketHoney, ItemIds.BucketLinseedOil, ItemIds.BucketWater })
            Assert.True(!Farming.IsPerishable(id), ItemRegistry.Get(id).Name + " verdirbt nicht");

        var bucket = new ItemStack(ItemIds.BucketGrapeJuice, 1, 4800 | 10);
        Assert.True(Barrels.LitersIn(bucket) == 10 && Barrels.SpoilStamp(bucket) == 4800, "Liter und Frist getrennt");
        Assert.True(Barrels.Left(bucket, 7) == bucket with { Data = 4800 | 7 }, "weniger Liter, gleiche Frist");
        var tank = Barrels.Filled(ItemStack.Empty, bucket, 4);
        Assert.True(tank.Id == ItemIds.GrapeJuiceLiquid && tank.Count == 4 && Barrels.SpoilStamp(tank) == 4800 && Barrels.Drawn(tank, 4) == bucket with { Data = 4800 | 4 }, "ins Fass und zurück");
        var jug = Stowage.FromBucket(Barrels.Left(bucket, 3));
        Assert.True(jug.Id == ItemIds.JugJuice && Stowage.Liters(jug) == 3 && Stowage.AsBucket(jug) == bucket with { Data = 4800 | 3 },
            "der Krug nimmt die Frist mit");
        Assert.True(Farming.Spoiled(bucket) == new ItemStack(ItemIds.Bucket, 1) && Farming.Spoiled(jug).Id == Stowage.Jug
                    && Farming.Spoiled(new ItemStack(ItemIds.CupBeer, 3)) == new ItemStack(ItemIds.Cup, 3), "verdorben bleibt das Gefäß");
    }

    [Test]
    public static void WineInTheBarrelTurnsToVinegar()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-fare-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2,
                SpawnCreatures = false, Settings = new WorldSettings { FoodSpoilSpeed = 1 },
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Wait(Func<bool> condition, string what) => Assert.Eventually(condition, () => a.Poll(_ => { }), what, 15000);
            var feet = a.StartPosition.ToBlockPos();
            Wait(() => a.World.HasChunk(feet.Chunk), "Chunk");
            var barrel = feet.Offset(2, 0, 0);
            var chest = feet.Offset(-2, 0, 0);
            server.SetBlocks((barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel), (chest.Offset(0, -1, 0), BlockIds.Stone), (chest, BlockIds.Chest));
            Wait(() => a.World.GetBlock(barrel) == BlockIds.Barrel && a.World.GetBlock(chest) == BlockIds.Chest, "Fass und Truhe stehen");
            server.PutInContainerForTest(barrel, Barrels.LiquidSlot, new ItemStack(ItemIds.GrapeWineLiquid, 10));
            server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.BucketGrapeJuice, 1, 10));
            server.PutInContainerForTest(chest, 1, new ItemStack(ItemIds.CupGrapeJuice, 2));
            Wait(() => Barrels.SpoilStamp(server.BarrelForTest(barrel)!.Value.Liquid) != 0 && Farming.IsStamped(server.ContainerSlotsForTest(chest)[1]), "gestempelt");
            server.PassDaysForTest(400);
            Wait(() => server.BarrelForTest(barrel)!.Value is { Liquid: { Id: Selfcraft.Core.Content.PantryIds.VinegarLiquid, Count: 10 }, Input.IsEmpty: true }, "Wein sauer geworden: ebenso viel Essig (Paket Pantry), nichts Verdorbenes");
            Wait(() => server.ContainerSlotsForTest(chest) is var c && c[0] == new ItemStack(ItemIds.Bucket, 1) && c[1] == new ItemStack(ItemIds.Cup, 2), "Eimer und Becher leer");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
