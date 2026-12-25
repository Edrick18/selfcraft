using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Stapel dürfen nicht verschwinden, wenn nur ein Stück davon gebraucht wird.</summary>
public static class StackTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    [Test]
    public static void OnlyOneEmptyBucketOfTheStackIsFilled()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var ground = feet.Offset(2, 0, 0);
            var barrel = feet.Offset(-2, 0, 0);
            var still = feet.Offset(0, 0, 2);
            var press = feet.Offset(0, 0, -2);
            server.SetBlocks((ground, BlockIds.Stone), (ground.Offset(0, 1, 0), BlockIds.Water),
                (barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel),
                (still.Offset(0, -1, 0), BlockIds.Stone), (still, BlockIds.Still),
                (press.Offset(0, -1, 0), BlockIds.Stone), (press, BlockIds.FruitPress));
            Assert.Eventually(() => a.World.GetBlock(press) == BlockIds.FruitPress && a.World.GetBlock(still) == BlockIds.Still, Pump, "aufgestellt");

            void HoldFour()
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, S(ItemIds.Bucket, 4));
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0] is { Id: ItemIds.Bucket, Count: 4 } && a.Inventory.CountOf(ItemIds.BucketWater) == 0, Pump, "vier leere Eimer");
            }
            bool ThreeLeftAndOne(ushort filled, int liters) => a.Inventory[0] is { Id: ItemIds.Bucket, Count: 3 }
                && a.Inventory.Snapshot().Count(x => x.Id == filled && x.Data == liters) == 1;

            // am Wasser
            HoldFour();
            a.UseBlock(ground);
            Assert.Eventually(() => ThreeLeftAndOne(ItemIds.BucketWater, 10), Pump, "Wasser: drei leere bleiben");

            // am Fass
            server.PutInContainerForTest(barrel, Barrels.LiquidSlot, S(ItemIds.WaterLiquid, 20));
            HoldFour();
            a.UseBlock(barrel);
            Assert.Eventually(() => ThreeLeftAndOne(ItemIds.BucketWater, 10), Pump, "Fass: drei leere bleiben");
            Assert.Equal(10, server.BarrelForTest(barrel)!.Value.Liquid.Count, "zehn Liter im Fass");

            // an der Destille
            server.PutInContainerForTest(still, Distilling.KettleSlot, S(ItemIds.BeerLiquid, 5));
            HoldFour();
            a.UseBlock(still);
            Assert.Eventually(() => ThreeLeftAndOne(ItemIds.BucketBeer, 5), Pump, "Destille: drei leere bleiben");

            // unter die Presse
            HoldFour();
            a.UseBlock(press);
            Assert.Eventually(() => a.Inventory[0] is { Id: ItemIds.Bucket, Count: 3 }, Pump, "Presse: drei leere bleiben in der Hand");
            Assert.Equal(1, server.PressForTest(press)!.Value.Bucket.Count, "ein Eimer darunter");

            // alter Spielstand mit ganzem Stapel darunter: nach dem Pressen fallen die übrigen heraus
            server.PutInContainerForTest(press, Drinks.BucketSlot, S(ItemIds.Bucket, 3));
            server.PutInContainerForTest(press, Drinks.FruitSlot, S(ItemIds.Grapes, 40));
            server.ClearInventoryForTest("Anna");
            Assert.Eventually(() => a.Inventory[0].IsEmpty, Pump, "leere Hand");
            int Loose() => a.Entities.Values.Where(x => x.Kind == EntityKind.Item && x.ItemId == ItemIds.Bucket).Sum(x => x.Count)
                           + a.Inventory.CountOf(ItemIds.Bucket);
            Assert.Eventually(() => server.PressForTest(press)!.Value.Bucket.Id == ItemIds.BucketGrapeJuice, () =>
            {
                a.Grind(press);
                Thread.Sleep(80);
                Pump();
            }, "gepresst", 40000);
            Assert.Eventually(() => Loose() == 2, Pump, "zwei Eimer fallen heraus");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void OnlyOnePotOfTheStackBecomesAMeal()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var fire = feet.Offset(2, 0, 0);
            server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.CampfireLit));
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer");
            server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Coal, 8));
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot, 3));
            server.PutInContainerForTest(fire, Casting.ContentFirst, S(ItemIds.Wheat, 2));
            server.PutInContainerForTest(fire, Casting.ContentFirst + 1, S(ItemIds.Rye, 2));
            server.LightForTest(fire);
            Assert.Eventually(() => server.ContainerSlotsForTest(fire) is { } s && Cooking.IsPotMeal(s[ContainerRules.OutputSlot].Id), Pump, "gekocht", 30000);
            var slots = server.ContainerSlotsForTest(fire)!;
            Assert.True(slots[ContainerRules.InputSlot] is { Id: ItemIds.CookingPot, Count: 2 }, "zwei leere Töpfe bleiben");
            Assert.Equal(1, slots[ContainerRules.OutputSlot].Count, "eine Mahlzeit");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void TakingFoodOntoTheCursorMixesTheDates()
    {
        ushort cooked = Cooking.Single(ItemIds.RawMeat).Output;
        var fire = new BlockContainer(default, ContainerKind.Campfire);
        fire.Slots[ContainerRules.OutputSlot] = S(cooked, 1, 4000);
        var cursor = S(cooked, 1, 2000);
        fire.Click(ContainerRules.OutputSlot, ref cursor, false);
        Assert.True(cursor is { Count: 2, Data: 3000 }, $"gemischt ({cursor.Count}, {cursor.Data})");
        Assert.True(fire.Slots[ContainerRules.OutputSlot].IsEmpty, "Feld leer");
    }
}
