using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Obstbrände: jeder Obstwein wird in der Destille zu seinem Brand.</summary>
public static class BrandyTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    [Test]
    public static void EveryFruitWineHasItsBrandy()
    {
        var wines = Drinks.All.Where(d => d.Distils != 0 && d.Liquid != ItemIds.BeerLiquid).ToList();
        Assert.Equal(18, wines.Count, "je Obstwein ein Brand, dazu Met und die fünf Biere aus Mehl");
        Assert.Equal(18, wines.Select(d => d.Distils).Distinct().Count(), "jeder seinen eigenen");
        Assert.Equal(ItemIds.VodkaLiquid, Drinks.ByLiquid(ItemIds.BeerLiquid)!.Distils, "Bier gibt weiter Wodka");
        foreach (var wine in wines)
        {
            var brandy = Drinks.ByLiquid(wine.Distils)!;
            Assert.True(brandy is { Distilled: true, Alcohol: Drinks.DistilledAlcohol, NoNutrition: true } && Drinks.ShelfHours(brandy) == 0, brandy.Name + ": gebrannt, hält ewig");
            var full = Barrels.Bucket(brandy.Liquid, 6);
            Assert.True(full.Id == brandy.Bucket && Barrels.LiquidIn(full.Id) == brandy.Liquid && Barrels.LiquidName(brandy.Liquid) == brandy.Name, brandy.Name + ": Eimer");
            Assert.True(ItemRegistry.Get(brandy.Cup).Food is { Satiety: Drinks.FermentedSatiety } && !Farming.IsPerishable(brandy.Cup), brandy.Name + ": Becher");
            Assert.True(ItemCatalog.Listed.Any(x => x.Id == brandy.Cup) && !ItemCatalog.Listed.Any(x => x.Id == brandy.Liquid || x.Id == brandy.Bucket), brandy.Name + ": im Nachschlagewerk");
            Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.Still && p.Input == wine.Cup && p.Output == brandy.Cup), brandy.Name + ": Weg im Buch");
        }
    }

    [Test]
    public static void FromAppleWineToBrandy()
    {
        string dir = MechanicsTests.TempDir();
        ushort apple = OrchardItems.WineLiquid(0), cherry = OrchardItems.WineLiquid(1), brandy = OrchardItems.BrandyLiquid(3);
        try
        {
            var feet = default(BlockPos);
            var fire = default(BlockPos);
            var still = default(BlockPos);
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                fire = feet.Offset(2, 0, 0);
                still = fire.Offset(0, 1, 0);
                server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (still, BlockIds.Air));
                server.LightCampfireForTest(fire);
                Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer");

                void Hold(ItemStack stack)
                {
                    server.ClearInventoryForTest("Anna");
                    server.SetSlotForTest("Anna", 0, stack);
                    a.SelectSlot(0);
                    Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
                }
                void Pour(ushort liquid, int liters)
                {
                    Hold(Barrels.Bucket(liquid, liters));
                    a.UseBlock(still, false);
                }
                (ItemStack Kettle, ItemStack Cool, ItemStack Spirit) Parts() => server.StillForTest(still)!.Value;

                Hold(S(BlockIds.Still));
                a.RequestPlace(still);
                Assert.Eventually(() => ContainerRules.KindOf(a.World.GetBlock(still)) == ContainerKind.Still, Pump, "auf der Feuerstelle");
                Pour(ItemIds.WaterLiquid, 10);
                Assert.Eventually(() => Parts().Cool.Count == 10, Pump, "Kühlwasser");

                // fünf Liter Bier: ein halber Liter Wodka ist angefangen. Der Wein zählt von vorn
                Pour(ItemIds.BeerLiquid, 5);
                Assert.Eventually(() => Parts().Kettle.IsEmpty && a.Inventory[0].Id == ItemIds.Bucket, Pump, "Bier durchgelaufen", 30000);
                Pour(apple, 5);
                Assert.Eventually(() => Parts().Kettle.IsEmpty && a.Inventory[0].Id == ItemIds.Bucket, Pump, "Apfelwein durchgelaufen", 30000);
                Assert.True(Parts().Spirit.IsEmpty, "aus halbem Bier und halbem Wein wird nichts");
            }

            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk nach dem Laden");
                server.LightCampfireForTest(fire);
                Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer wieder");

                void Hold(ItemStack stack)
                {
                    server.ClearInventoryForTest("Anna");
                    server.SetSlotForTest("Anna", 0, stack);
                    a.SelectSlot(0);
                    Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
                }
                void Pour(ushort liquid, int liters)
                {
                    Hold(Barrels.Bucket(liquid, liters));
                    a.UseBlock(still, false);
                }
                (ItemStack Kettle, ItemStack Cool, ItemStack Spirit) Parts() => server.StillForTest(still)!.Value;

                Pour(apple, 5);
                Assert.Eventually(() => Parts().Spirit is { Count: 1 } s && s.Id == brandy, Pump, "zusammen zehn Liter geben einen Apfelbrand", 30000);

                // eine andere Sorte wartet, bis die Vorlage leer ist
                Pour(cherry, 10);
                Assert.Eventually(() => Parts().Kettle.Id == cherry, Pump, "Kirschwein im Kessel");
                Thread.Sleep(2500);
                Pump();
                Assert.True(Parts().Kettle.Count == 10 && Facings.Base(a.World.GetBlock(still)) == BlockIds.Still, "solange Apfelbrand in der Vorlage steht, läuft nichts");
                Pour(apple, 3);
                Thread.Sleep(250);
                Pump();
                Assert.True(Parts().Kettle.Id == cherry && Parts().Kettle.Count == 10 && a.Inventory[0].Id == OrchardItems.WineBucket(0), "im Kessel steht nur eine Sorte");

                Hold(S(ItemIds.Cup));
                a.UseBlock(still, false);
                Assert.Eventually(() => a.Inventory.CountOf(OrchardItems.BrandyCup(3)) == 1, Pump, "ein Becher Apfelbrand");
                Assert.Eventually(() => Parts().Spirit is { Count: 1 } s && s.Id == OrchardItems.BrandyLiquid(4), Pump, "jetzt Kirschbrand", 30000);
                Hold(S(ItemIds.Bucket));
                a.UseBlock(still, false);
                Assert.Eventually(() => a.Inventory[0].Id == OrchardItems.BrandyBucket(4), Pump, "im Eimer");
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
