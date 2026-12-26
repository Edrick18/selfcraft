using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Wasser mit dem Eimer versetzen: Ein voller Eimer Süßwasser setzt eine Quelle, die fließt, und der leere Eimer nimmt sie wieder mit. Flüsse, Seen und
/// das fließende Wasser bleiben dabei heil.
/// </summary>
public static class BucketWaterTests
{
    private static ItemStack Water(int liters) => Barrels.Bucket(ItemIds.WaterLiquid, liters);
    private static ItemStack Empty => new(ItemIds.Bucket, 1);

    private static void Hold(BagServerTests.Game g, ItemStack stack)
    {
        g.Fresh();
        g.Set(0, stack);
        g.A.SelectSlot(0);
    }

    private static void Pour(BagServerTests.Game g, BlockPos floor, ItemStack bucket)
    {
        Hold(g, bucket);
        g.A.UseBlock(floor, many: true); // mit Strg
        g.Wait(() => g.A.Inventory[0].Id == ItemIds.Bucket, "ausgegossen");
    }

    private static void Scoop(BagServerTests.Game g, BlockPos at, int liters, bool many = false)
    {
        Hold(g, Empty);
        g.A.UseBlock(at, many: many);
        g.Wait(() => Barrels.LitersIn(g.A.Inventory[0]) == liters, $"geschöpft, {liters} l");
    }

    [Test]
    public static void AFullBucketMakesASourceAndTheEmptyOneTakesItBack()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var floor = default(BlockPos);
            using (var g = new BagServerTests.Game(dir))
            {
                floor = g.Feet.Offset(3, -1, 0);
                var spring = floor.Offset(0, 1, 0);
                Pour(g, floor, Water(10));
                g.Wait(() => g.Block(spring) == BlockIds.Water, "eine Quelle");
                g.Wait(() => BlockRegistry.IsFlowingWater(g.Block(spring.Offset(2, 0, 0))), "sie fließt");

                Scoop(g, floor, 10);
                g.Wait(() => g.Block(spring) != BlockIds.Water && !BlockRegistry.IsFlowingWater(g.Block(spring.Offset(2, 0, 0))), "weg, und das Fließende läuft ab");

                Pour(g, floor, Water(10));
                g.Wait(() => g.Block(spring) == BlockIds.Water, "wieder eine");
                // ein einzelner Liter lässt die Quelle stehen
                Scoop(g, floor, 1, many: true);
                g.Idle();
                Assert.Equal(BlockIds.Water, g.Block(spring), "die Quelle bleibt");
                // in fließendes Wasser gegossen wird es eine Quelle
                var flowing = spring.Offset(3, 0, 0);
                g.Wait(() => BlockRegistry.IsFlowingWater(g.Block(flowing)), "dort fließt es");
                Pour(g, flowing.Offset(0, -1, 0), Water(10));
                g.Wait(() => g.Block(flowing) == BlockIds.Water, "zweite Quelle");
            }
            using var again = new BagServerTests.Game(dir);
            again.Wait(() => again.Block(floor.Offset(0, 1, 0)) == BlockIds.Water, "die Quelle ist gespeichert");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void WithoutControlNothingIsPoured()
    {
        using var g = new BagServerTests.Game();
        var floor = g.Feet.Offset(3, -1, 0);
        Hold(g, Water(10));
        g.A.UseBlock(floor);
        g.Idle();
        Assert.Equal(BlockIds.Air, g.Block(floor.Offset(0, 1, 0)), "kein Wasser in der Welt");
        Assert.Equal(10, Barrels.LitersIn(g.A.Inventory[0]), "der Eimer bleibt voll");
    }

    [Test]
    public static void PartFilledAndSeaBucketsOnlySoakAway()
    {
        using var g = new BagServerTests.Game();
        var floor = g.Feet.Offset(3, -1, 0);
        var above = floor.Offset(0, 1, 0);
        Pour(g, floor, Water(9));
        Pour(g, floor, Larder.SeaBucket(10));
        g.Idle();
        Assert.Equal(BlockIds.Air, g.Block(above), "nirgends Wasser");
    }

    [Test]
    public static void TwoSourcesFillTheGapAndItStays()
    {
        using var g = new BagServerTests.Game();
        var floor = g.Feet.Offset(3, -1, 0);
        var middle = floor.Offset(0, 1, 1);
        Pour(g, floor, Water(10));
        Pour(g, floor.Offset(0, 0, 2), Water(10));
        g.Wait(() => g.Block(middle) == BlockIds.Water, "dazwischen entsteht eine Quelle");
        Scoop(g, middle.Offset(0, -1, 0), 10);
        g.Idle();
        Assert.Equal(BlockIds.Water, g.Block(middle), "sie ist sofort wieder da");
    }

    [Test]
    public static void RiversStayAsTheyAre()
    {
        using var g = new BagServerTests.Game();
        var floor = g.Feet.Offset(3, -1, 0);
        var above = floor.Offset(0, 1, 0);
        ushort river = Streams.Make(1, 0, false);
        g.Server.SetBlocks((above, river));
        g.Wait(() => g.Block(above) == river, "Flusswasser");
        Scoop(g, floor, 10);
        Hold(g, Water(10));
        g.A.UseBlock(floor, many: true);
        g.Idle();
        Assert.Equal(river, g.Block(above), "der Fluss bleibt Fluss");
        Assert.Equal(10, Barrels.LitersIn(g.A.Inventory[0]), "in den Fluss kippt man nichts");
    }
}
