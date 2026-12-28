using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Koch-Plan, Schritt 2: Lehmbackofen, Brotlaib und Scheiben.</summary>
public static class OvenTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    [Test]
    public static void StatesSlotsAndRecipes()
    {
        ushort[] states = [BlockIds.ClayOven, BlockIds.ClayOvenLit, BlockIds.ClayOvenHot];
        foreach (ushort state in states)
            for (int f = 0; f < 4; f++)
            {
                ushort id = Facings.Make(state, f);
                Assert.True(Facings.Base(id) == state && Facings.Of(id) == f && ContainerRules.KindOf(id) == ContainerKind.Oven, $"Zustand {state} Richtung {f}");
                Assert.True(Models.Block(id) is { Count: > 10 }, "Modell");
                Assert.Equal(BlockIds.ClayOven, BlockRegistry.Get(id).Drop, "abgebaut wieder der kalte Ofen");
            }
        Assert.True(Flames.Burns(BlockIds.ClayOvenLit) && Flames.Burns(BlockIds.ClayOvenHot) && !Flames.Burns(BlockIds.ClayOven), "Flamme und Glut");
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == BlockIds.ClayOven) && !ItemCatalog.Listed.Any(d => d.Id is BlockIds.ClayOvenLit or BlockIds.ClayOvenHot),
            "im Buch nur der kalte Ofen");

        const ContainerKind oven = ContainerKind.Oven;
        Assert.Equal(5, ContainerRules.SlotCount(oven), "Brennstoff und vier Backplätze");
        Assert.True(ContainerRules.Accepts(oven, Baking.FuelSlot, ItemIds.Firewood) && !ContainerRules.Accepts(oven, Baking.FuelSlot, ItemIds.Coal),
            "nur Feuerholz heizt");
        Assert.True(ContainerRules.Accepts(oven, 1, ItemIds.Dough) && !ContainerRules.Accepts(oven, 1, ItemIds.RawMeat), "nur Teig zum Backen");
        Assert.Equal(Baking.MaxWood, ContainerRules.SlotLimit(oven, ItemIds.Firewood, Baking.FuelSlot), "höchstens sechs Scheite");
        Assert.Equal(1, ContainerRules.SlotLimit(oven, ItemIds.Dough, 2), "ein Teig je Platz");

        var cut = GroundWork.All.Single(t => t.Input == ItemIds.Loaf);
        Assert.True(cut.Input == ItemIds.Loaf && cut.Tool == ToolKind.Knife && cut.Output.Count == 4, "ein Brotlaib gibt am Boden oder auf dem Tisch 4 Scheiben");
        foreach (var (from, to) in new[] { (ItemIds.Dough, ItemIds.SpeltPartBaked), (ItemIds.SpeltPartBaked, ItemIds.Loaf), (ItemIds.Loaf, ItemIds.Bread) })
            Assert.True(ItemCatalog.Processes().Any(p => p.Station == oven && p.Input == from && p.Output == to), "jede Backstufe im Nachschlagewerk");

        float Food(ushort id) => ItemRegistry.Get(id).Food!.Satiety;
        Assert.True(Food(ItemIds.SpeltPartBaked) == 150 && Food(ItemIds.Loaf) == 300 && Food(ItemIds.BreadSlice) == 75 && Food(ItemIds.Bread) == 210,
            "Dinkelbrot halbgebacken 150, fertig 300 (4 Scheiben zu 75), verkohlt 210");
        Assert.True(Food(ItemIds.RiceBread) == 330 && Food(ItemIds.FlaxBread) == 160 && Food(ItemIds.RyeBread) == 300, "je Getreide wie in Vintage Story");
        Assert.True(Breads.Slices(Breads.Rice) == 4 && Breads.Slices(Breads.Flax) == 2, "nie mehr Sättigung in Scheiben als im Brot");
        for (int k = 0; k < Breads.Kinds; k++)
        {
            Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, Breads.Grains[k])?.Output == Breads.Flours[k], "jedes Getreide sein Mehl");
            Assert.True(Recipes.All.Any(r => r.Output.Id == Breads.Doughs[k] && r.Inputs.Contains(Breads.Flours[k]) && r.Inputs.Contains(ItemIds.BucketWater)), "Teig aus Mehl und Wasser");
            Assert.Equal(Breads.Charred[k], FireRules.Cooked(Breads.Doughs[k]), "an der Feuerstelle gleich verkohlt");
            Assert.True(ContainerRules.Accepts(ContainerKind.Oven, 1, Breads.Doughs[k]) && !ContainerRules.Accepts(ContainerKind.Stove, Stoves.PotInputA, Breads.Perfect[k]),
                "Brot gehört in den Ofen, nicht auf den Herd");
        }
    }

    [Test]
    public static void HeatsWithFirewoodAndBakesInTheStoredHeat()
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
            var oven = feet.Offset(2, 0, 0);
            var cold = feet.Offset(-2, 0, 0);
            server.SetBlocks((oven.Offset(0, -1, 0), BlockIds.Stone), (oven, Facings.Make(BlockIds.ClayOven, 1)),
                (cold.Offset(0, -1, 0), BlockIds.Stone), (cold, BlockIds.ClayOven));
            Assert.Eventually(() => a.World.GetBlock(oven) == Facings.Make(BlockIds.ClayOven, 1) && a.World.GetBlock(cold) == BlockIds.ClayOven, Pump, "aufgestellt");

            // Feuerholz und Teig mit Umschalt + Rechtsklick von außen hineinlegen
            server.SetSlotForTest("Anna", 0, S(ItemIds.Firewood, 4));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Firewood, Pump, "Holz in der Hand");
            for (int i = 0; i < 4; i++) a.UseBlock(oven, sneak: true);
            Assert.Eventually(() => server.ContainerSlotsForTest(oven) is { } s && s[Baking.FuelSlot] is { Id: ItemIds.Firewood, Count: 4 }, Pump, "Holz drin");
            server.SetSlotForTest("Anna", 0, S(ItemIds.Dough, 5));
            Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Dough, Pump, "Teig in der Hand");
            for (int i = 0; i < 5; i++) a.UseBlock(oven, sneak: true);
            Assert.Eventually(() => server.ContainerSlotsForTest(oven) is { } s && s.Skip(Baking.FirstSlot).Count(x => x is { Id: ItemIds.Dough, Count: 1 }) == 4
                                    && a.Inventory[0].Count == 1, Pump, "vier Teige, der fünfte bleibt in der Hand");

            // ein einzelnes Scheit reicht nicht zum Backen
            server.PutInContainerForTest(cold, Baking.FuelSlot, S(ItemIds.Firewood));
            server.PutInContainerForTest(cold, Baking.FirstSlot, S(ItemIds.Dough));
            server.LightForTest(cold);
            server.LightForTest(oven);
            Assert.Eventually(() => a.World.GetBlock(oven) == Facings.Make(BlockIds.ClayOvenLit, 1), Pump, "brennt, gleiche Richtung");
            Assert.True(server.ContainerSlotsForTest(oven)![Baking.FirstSlot].Id == ItemIds.Dough, "im Feuer backt noch nichts");

            Assert.Eventually(() => a.World.GetBlock(oven) == Facings.Make(BlockIds.ClayOvenHot, 1), Pump, "Nachhitze", 30000);
            Assert.Eventually(() => server.ContainerSlotsForTest(oven) is { } s && s.Skip(Baking.FirstSlot).All(x => x is { Id: ItemIds.Loaf, Count: 1 }), Pump,
                "vier Brotlaibe", 30000);
            Assert.True(a.World.GetBlock(cold) == BlockIds.ClayOven && server.ContainerSlotsForTest(cold)![Baking.FirstSlot].Id == ItemIds.Dough,
                "mit einem Scheit bleibt der Teig roh");
            Assert.Eventually(() => a.World.GetBlock(oven) == Facings.Make(BlockIds.ClayOven, 1), Pump, "wieder kalt", 30000);
            Assert.True(server.ContainerSlotsForTest(oven)!.Skip(Baking.FirstSlot).All(x => x.Id is ItemIds.Loaf or ItemIds.Bread), "das Brot bleibt liegen, lange vergessen verkohlt es");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void BreadBakesInStagesAndCharsIfLeftInTheOven()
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
            var oven = feet.Offset(2, 0, 0);
            server.SetBlocks((oven.Offset(0, -1, 0), BlockIds.Stone), (oven, BlockIds.ClayOven));
            Assert.Eventually(() => a.World.GetBlock(oven) == BlockIds.ClayOven, Pump, "aufgestellt");
            // jeder Platz kurz vor der nächsten Stufe
            ushort[] put = [ItemIds.RyeDough, ItemIds.RyePartBaked, ItemIds.RyeBread, ItemIds.RyeCharred], then = [ItemIds.RyePartBaked, ItemIds.RyeBread, ItemIds.RyeCharred, ItemIds.RyeCharred];
            for (int i = 0; i < 4; i++) server.PutInContainerForTest(oven, Baking.FirstSlot + i, new ItemStack(put[i], 1, 0, Baking.Done / 100 * 99));
            server.HeatOvenForTest(oven, 60);
            Assert.Eventually(() => server.ContainerSlotsForTest(oven) is { } s && s.Skip(Baking.FirstSlot).Select(x => x.Id).SequenceEqual(then), Pump,
                "jedes eine Stufe weiter, Verkohltes bleibt");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void OvenFacesThePlayerAndKeepsItsHeatOverARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos oven;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                oven = feet.Offset(2, 0, 0);
                server.SetBlocks((oven.Offset(0, -1, 0), BlockIds.Stone), (oven, BlockIds.ClayOven));
                Assert.Eventually(() => a.World.GetBlock(oven) == BlockIds.ClayOven, Pump, "aufgestellt");
                server.PutInContainerForTest(oven, Baking.FuelSlot, S(ItemIds.Firewood, 6));
                server.PutInContainerForTest(oven, Baking.FirstSlot, S(ItemIds.Dough));
                server.LightForTest(oven);
                Assert.Eventually(() => a.World.GetBlock(oven) == BlockIds.ClayOvenHot, Pump, "Nachhitze", 30000);
            }

            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                // erst wenn der Ofen geladen ist: die Abfrage vorher sähe Luft an der Stelle und würde den Inhalt verwerfen
                Assert.Eventually(() => ContainerRules.KindOf(a.World.GetBlock(oven)) == ContainerKind.Oven, Pump, "Ofen nach dem Neustart geladen");
                Assert.Eventually(() => server.ContainerSlotsForTest(oven) is { Length: 5 } s && s[Baking.FirstSlot].Id == ItemIds.Loaf, Pump,
                    "nach dem Neustart backt die Nachhitze weiter", 30000);
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
