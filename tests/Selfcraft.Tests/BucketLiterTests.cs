using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Mit Strg schöpft und gießt der Eimer einen einzigen Liter: am Wasser, am Fass, an Tank, Siedepfanne und Destille. Auf den Boden gießt er nur mit Strg, dann alles.</summary>
public static class BucketLiterTests
{
    private static ItemStack Water(int liters) => Barrels.Bucket(ItemIds.WaterLiquid, liters);

    [Test]
    public static void OneLiterAtATime()
    {
        foreach (var (what, slots, slot, use) in new (string, ItemStack[], int, Func<ItemStack[], ItemStack, int, ItemStack?>)[]
                 {
                     ("Fass", new ItemStack[ContainerRules.SlotCount(ContainerKind.Barrel)], Barrels.LiquidSlot, Barrels.UseBucket),
                     ("Tank", new ItemStack[ContainerRules.SlotCount(ContainerKind.Tank)], Stainless.TankSlot, Stainless.UseBucket),
                 })
        {
            // gießen: der Eimer wird Liter für Liter leer
            var bucket = Water(3);
            for (int left = 2; left >= 0; left--)
            {
                bucket = use(slots, bucket, 1)!.Value;
                Assert.True(slots[slot].Count == 3 - left && (left == 0 ? bucket.Id == ItemIds.Bucket : Barrels.LitersIn(bucket) == left), $"{what}: noch {left} l im Eimer");
            }
            // schöpfen: ein Liter, der Rest bleibt stehen
            bucket = use(slots, bucket, 1)!.Value;
            Assert.True(Barrels.LitersIn(bucket) == 1 && slots[slot].Count == 2, $"{what}: ein Liter geschöpft");
            // ohne Strg wie bisher so viel, wie geht
            Assert.Equal(ItemIds.Bucket, use(slots, bucket, Barrels.BucketLiters)!.Value.Id, $"{what}: alles hinein");
            Assert.True(Barrels.LitersIn(use(slots, new ItemStack(ItemIds.Bucket, 1), Barrels.BucketLiters)!.Value) == 3 && slots[slot].IsEmpty, $"{what}: alles heraus");
            Assert.True(use(slots, new ItemStack(ItemIds.Bucket, 1), 1) is null, $"{what}: aus dem Leeren kommt kein Liter");
        }
        // ein Rest Meerwasser bleibt Meerwasser, geschöpft wird auch bei fast leerem Fass höchstens, was darin ist
        var barrel = new ItemStack[ContainerRules.SlotCount(ContainerKind.Barrel)];
        Assert.True(Larder.IsSeaWater(Barrels.UseBucket(barrel, Larder.SeaBucket(5), 1)!.Value), "Meerwasser");
    }

    [Test]
    public static void ControlPoursAndDrawsOneLiterInTheWorld()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var g = new BagServerTests.Game(dir);
            g.Fresh();
            BlockPos barrel = g.Feet.Offset(2, 0, 0), tank = g.Feet.Offset(-2, 0, 0), pan = g.Feet.Offset(0, 0, 2), still = g.Feet.Offset(0, 0, -2), pool = g.Feet.Offset(2, -1, 2), floor = g.Feet.Offset(-2, -1, 2);
            g.Server.SetBlocks((barrel, BlockIds.Barrel), (tank, BlockIds.Tank), (pan, Larder.CopperPan), (still.Offset(0, -1, 0), BlockIds.Campfire), (still, BlockIds.Still),
                (pool.Offset(0, -1, 0), BlockIds.Stone), (pool, BlockIds.Water), (floor, BlockIds.Stone));
            g.Wait(() => g.Block(barrel) == BlockIds.Barrel && g.Block(still) == BlockIds.Still && g.Block(pool) == BlockIds.Water, "alles steht");
            void Hold(ItemStack stack)
            {
                g.Server.ClearInventoryForTest("Anna");
                g.Server.SetSlotForTest("Anna", 0, stack);
                g.A.SelectSlot(0);
                g.Wait(() => Assert.Placed(g.A.Inventory[0], stack), "in der Hand");
            }
            int InHand() => g.A.Inventory[0].IsEmpty ? -1 : Barrels.LitersIn(g.A.Inventory[0]);
            int Inside(BlockPos p, int slot) => g.Server.ContainerSlotsForTest(p)[slot].Count;
            void Click(BlockPos p, bool many, Func<bool> done, string what)
            {
                g.A.UseBlock(p, many: many);
                g.Wait(done, what);
            }

            // offenes Wasser: mit Strg ein Liter, vom Stapel bleiben die anderen Eimer leer in der Hand
            Hold(new ItemStack(ItemIds.Bucket, 1));
            Click(pool, true, () => InHand() == 1, "ein Liter aus dem Wasser");
            Hold(new ItemStack(ItemIds.Bucket, 1));
            Click(pool, false, () => InHand() == Barrels.BucketLiters, "ein voller Eimer aus dem Wasser");
            // Fass
            Click(barrel, true, () => InHand() == 9 && Inside(barrel, Barrels.LiquidSlot) == 1, "ein Liter ins Fass");
            Click(barrel, false, () => g.A.Inventory[0].Id == ItemIds.Bucket && Inside(barrel, Barrels.LiquidSlot) == 10, "der Rest ins Fass");
            Click(barrel, true, () => InHand() == 1 && Inside(barrel, Barrels.LiquidSlot) == 9, "ein Liter aus dem Fass");
            // Tank
            Hold(Water(4));
            Click(tank, true, () => InHand() == 3 && Inside(tank, Stainless.TankSlot) == 1, "ein Liter in den Tank");
            // Siedepfanne
            Hold(Larder.SeaBucket(4));
            Click(pan, true, () => InHand() == 3 && Inside(pan, Larder.PanWaterSlot) == 1 && Larder.IsSeaWater(g.A.Inventory[0]), "ein Liter in die Siedepfanne");
            // Destille
            Hold(Water(4));
            Click(still, true, () => InHand() == 3 && Inside(still, Distilling.CoolSlot) == 1, "ein Liter ins Kühlfass");
            Hold(new ItemStack(ItemIds.Bucket, 1));
            Click(still, true, () => InHand() == 1 && Inside(still, Distilling.CoolSlot) == 0, "und wieder heraus");
            // auskippen
            Hold(Water(4));
            g.A.UseBlock(floor);
            g.Idle();
            Assert.Equal(4, InHand(), "ohne Strg bleibt das Wasser im Eimer");
            Click(floor, true, () => g.A.Inventory[0].Id == ItemIds.Bucket, "mit Strg alles auf den Boden");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
