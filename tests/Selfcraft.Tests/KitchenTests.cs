using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Koch-Plan, Schritt 1: Nährwerte je Zutat, Gerichte mit Namen, Milch im Topf, Quark im Fass und Käse im Keller.</summary>
public static class KitchenTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);
    private static string TempDir() => MechanicsTests.TempDir();

    private static float Group(Cooking.Nourishment n, FoodGroup g) => n.Groups[(int)g];

    private static bool Near(float a, float b) => System.Math.Abs(a - b) < 0.5f;

    [Test]
    public static void EveryIngredientFeedsItsOwnGroup()
    {
        // Fleischeintopf: die Sättigung ist die Summe, zwei Gruppen geben noch keinen Zuschlag
        var meat = Cooking.Evaluate([S(ItemIds.RawMeat), S(ItemIds.RawMeat), S(ItemIds.Carrot), S(ItemIds.Onion)]);
        Assert.True(meat.Meal == MealKind.MeatStew && meat.Servings == 1, $"Fleischeintopf mit zweimal Gemüse ({meat.Problem})");
        var bowl = new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 0, meat.Mix);
        var n = Cooking.NourishmentOf(bowl);
        Assert.True(Near(n.Satiety, 1140) && Near(Group(n, FoodGroup.Protein), 840) && Near(Group(n, FoodGroup.Vegetable), 300),
            $"Eiweiß 840, Gemüse 300 ({n.Satiety})");
        Assert.Equal("Fleischeintopf mit Möhre und Zwiebel", Cooking.DishName(bowl), "Name nennt die Beigaben");

        // Die Reihenfolge der Felder ist egal
        Assert.Equal(meat.Mix, Cooking.Evaluate([S(ItemIds.Onion), S(ItemIds.RawMeat), S(ItemIds.Carrot), S(ItemIds.RawMeat)]).Mix, "gleiche Zutaten, gleiches Gericht");

        // Brei aus vier Sachen und drei Gruppen: 10 % mehr Ernährung, die Sättigung bleibt die Summe
        var porridge = Cooking.Evaluate([S(ItemIds.Wheat), S(ItemIds.Rye), S(ItemIds.Quark), S(ItemIds.Berries)]);
        Assert.True(porridge.Meal == MealKind.Porridge, $"Brei mit Quark und Beeren ({porridge.Problem})");
        var p = Cooking.NourishmentOf(new ItemStack(Cooking.BowlMeal(MealKind.Porridge), 1, 0, porridge.Mix));
        Assert.True(Near(p.Satiety, 750) && Near(Group(p, FoodGroup.Grain), 528) && Near(Group(p, FoodGroup.Dairy), 165) && Near(Group(p, FoodGroup.Fruit), 132),
            $"Zuschlag ab drei Gruppen ({p.Satiety}, {Group(p, FoodGroup.Grain)})");

        var eggs = Cooking.Evaluate([S(ItemIds.Egg), S(ItemIds.Egg), S(ItemIds.Cheese), S(ItemIds.Carrot)]);
        Assert.True(eggs.Meal == MealKind.ScrambledEggs && Cooking.DishName(new ItemStack(Cooking.BowlMeal(MealKind.ScrambledEggs), 1, 0, eggs.Mix)) == "Rührei mit Möhre und Käse",
            $"Rührei mit Käse ({eggs.Problem})");

        // Kein Gericht macht eine Zutat schlechter als allein gegessen oder gebraten
        foreach (var d in ItemRegistry.All)
        {
            if (Cooking.Value(d.Id) is not { } inPot) continue;
            float alone = d.Food?.Satiety ?? 0;
            float roasted = Cooking.Single(d.Id) is { Output: not 0 } c && ItemRegistry.Get(c.Output).Food is { } f ? f.Satiety : 0;
            Assert.True(inPot.Satiety >= alone && inPot.Satiety >= roasted, $"{d.Name}: im Topf {inPot.Satiety}, allein {alone}, gebraten {roasted}");
        }

        // Mahlzeiten aus Spielständen ohne Zutatenliste behalten ihre alten Werte
        var old = Cooking.NourishmentOf(S(Cooking.BowlMeal(MealKind.MeatStew)));
        Assert.True(Near(old.Satiety, 650) && Near(Group(old, FoodGroup.Protein), 650), "alte Schüssel wie früher");
    }

    [Test]
    public static void MilkGoesIntoThePotByTheBucket()
    {
        var bucket = Barrels.Bucket(ItemIds.MilkLiquid, 5);
        var soup = Cooking.Evaluate([S(ItemIds.Carrot, 3), S(ItemIds.Onion, 3), S(ItemIds.Wheat, 3), bucket]);
        Assert.True(soup.Meal == MealKind.VegetableStew && soup.Servings == 3, $"Gemüseeintopf mit Milch ({soup.Problem})");
        var n = Cooking.NourishmentOf(new ItemStack(Cooking.BowlMeal(MealKind.VegetableStew), 1, 0, soup.Mix));
        Assert.True(Near(n.Satiety, 690) && Group(n, FoodGroup.Dairy) > 0, $"Milch zählt mit ({n.Satiety})");
        Assert.True(Cooking.Evaluate([S(ItemIds.Carrot, 3), S(ItemIds.Onion, 3), Barrels.Bucket(ItemIds.MilkLiquid, 2)]).Meal is null, "zu wenig Milch für drei Portionen");
        Assert.True(Cooking.Evaluate([bucket]).Meal is null, "Milch allein ist kein Gericht");
        Assert.Equal(1, ContainerRules.SlotLimit(ContainerKind.Campfire, ItemIds.BucketMilk, Casting.ContentFirst), "Eimer stapeln sich nicht");

        // Ins Lager: verschiedene Gerichte bleiben verschieden
        var chest = new BlockContainer(default, ContainerKind.Chest);
        var a = new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 8000, Cooking.Mix([ItemIds.RawMeat, ItemIds.RawMeat]));
        var b = a with { Extra = Cooking.Mix([ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.Carrot]) };
        chest.Slots[0] = a;
        chest.Slots[1] = b;
        Assert.True(!a.SameKind(b), "stapeln nicht zusammen");
        Assert.Equal(b.Extra, chest.Take(a.Id, 1, 8000, b.Extra).Extra, "genau das angeklickte Gericht");
    }

    [Test]
    public static void CookedEatenAndSavedWithItsIngredients()
    {
        string dir = TempDir();
        try
        {
            ItemStack kept;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                var fire = feet.Offset(2, 0, 0);
                server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.CampfireLit));
                Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer");
                server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Coal, 8));
                server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot));
                server.PutInContainerForTest(fire, Casting.ContentFirst, S(ItemIds.Wheat, 2));
                server.PutInContainerForTest(fire, Casting.ContentFirst + 1, S(ItemIds.Rye, 2));
                server.PutInContainerForTest(fire, Casting.ContentFirst + 2, S(ItemIds.Berries, 2));
                server.PutInContainerForTest(fire, Casting.ContentFirst + 3, Barrels.Bucket(ItemIds.MilkLiquid, 5));
                server.LightForTest(fire);
                Assert.Eventually(() => server.ContainerSlotsForTest(fire) is { } s && Cooking.IsPotMeal(s[ContainerRules.OutputSlot].Id), Pump, "gekocht", 30000);
                var slots = server.ContainerSlotsForTest(fire)!;
                Assert.True(slots[Casting.ContentFirst + 3] is { Id: ItemIds.BucketMilk } left && Barrels.LitersIn(left) == 3, "der Eimer behält 3 von 5 Litern");
                Assert.True(slots[Casting.ContentFirst].IsEmpty && slots[ContainerRules.InputSlot].IsEmpty, "Zutaten verkocht");

                server.SetSlotForTest("Anna", 0, S(ItemIds.Bowl, 2));
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Bowl, Pump, "Schüsseln");
                a.UseBlock(fire);
                Assert.Eventually(() => a.Inventory.Snapshot().Any(x => Cooking.IsBowlMeal(x.Id)), Pump, "Portion geschöpft");
                int at = Array.FindIndex(a.Inventory.Snapshot(), x => Cooking.IsBowlMeal(x.Id));
                var bowl = a.Inventory[at];
                Assert.True(bowl.Extra != 0 && Cooking.DishName(bowl) == "Brei mit Dinkel, Roggen, Beeren und Milch", $"die Schüssel kennt ihre Zutaten ({Cooking.DishName(bowl)})");
                Assert.True(ItemRegistry.Describe(bowl).Contains("Milch") && ItemRegistry.Describe(bowl).Contains("+750"), ItemRegistry.Describe(bowl));
                a.UseBlock(fire); // zweite Portion bleibt für nach dem Neustart
                Assert.Eventually(() => a.Inventory.Snapshot().Count(x => Cooking.IsBowlMeal(x.Id)) == 2, Pump, "zweite Portion");

                a.SendChat("/satt 300");
                Assert.Eventually(() => a.Stats!.Satiety < 301, Pump, "hungrig");
                float dairy = a.Stats!.Nutrients[(int)FoodGroup.Dairy], grain = a.Stats.Nutrients[(int)FoodGroup.Grain], fruit = a.Stats.Nutrients[(int)FoodGroup.Fruit];
                a.SelectSlot(at);
                a.Eat();
                Assert.Eventually(() => a.Stats!.Satiety > 980, Pump, "gegessen: 750 Sättigung");
                Assert.True(a.Stats!.Nutrients[(int)FoodGroup.Dairy] > dairy + 150 && a.Stats.Nutrients[(int)FoodGroup.Grain] > grain + 515
                            && a.Stats.Nutrients[(int)FoodGroup.Fruit] > fruit + 120, "drei Gruppen auf einmal, auch Milch");
                kept = a.Inventory.Snapshot().First(x => Cooking.IsBowlMeal(x.Id));
            }

            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => a.Inventory.Snapshot().Any(x => Cooking.IsBowlMeal(x.Id) && x.Extra == kept.Extra), () => a.Poll(_ => { }),
                    "nach dem Neustart noch dasselbe Gericht");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Milch verdirbt auch im Eimer: Liter und Frist teilen sich ein Feld, am Ende bleibt der leere Eimer.</summary>
    [Test]
    public static void MilkInTheBucketTurnsBadAndLeavesTheBucket()
    {
        var stamped = Barrels.Bucket(ItemIds.MilkLiquid, 7) with { Data = 90000 & ~Barrels.MilkLiterBits | 7 };
        Assert.True(Farming.IsStamped(stamped) && !Farming.IsStamped(Barrels.Bucket(ItemIds.MilkLiquid, 10)) && Barrels.LitersIn(stamped) == 7, "Liter und Frist nebeneinander");
        var poured = Barrels.Left(stamped, 4);
        Assert.True(Barrels.LitersIn(poured) == 4 && poured.Data - 4 == stamped.Data - 7, "der Rest wird beim Abgießen nicht frischer");
        Assert.True(Barrels.Left(stamped, 0) == S(ItemIds.Bucket) && Farming.Spoiled(stamped) == S(ItemIds.Bucket), "leer oder verdorben: der Eimer bleibt");
        Assert.True(ItemRegistry.Describe(stamped, 90000 - 60).Contains("verd"), ItemRegistry.Describe(stamped, 90000 - 60));

        string dir = TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk), Pump, "Chunk");
            server.SetSlotForTest("Anna", 5, Barrels.Bucket(ItemIds.MilkLiquid, 7));
            Assert.Eventually(() => Farming.IsStamped(a.Inventory[5]) && Barrels.LitersIn(a.Inventory[5]) == 7, Pump, "bekommt eine Frist, sieben Liter bleiben");
            server.PassDaysForTest(3);
            Thread.Sleep(2500); // mindestens ein Takt fürs Verderben
            Pump();
            Assert.True(a.Inventory[5].Id == ItemIds.BucketMilk && Barrels.LitersIn(a.Inventory[5]) == 7, "nach drei Tagen noch gut");
            server.PassDaysForTest(6);
            Assert.Eventually(() => a.Inventory[5] == S(ItemIds.Bucket), Pump, "nach neun Tagen verdorben: ein leerer Eimer");
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Umfüllen macht Milch nicht frischer: Die Frist geht mit ins Fass, in den Tank und in den hingestellten Eimer und kommt mit heraus.</summary>
    [Test]
    public static void PouringMilkTakesItsAgeAlong()
    {
        const int end = 90000 & ~Barrels.MilkLiterBits;
        ItemStack Milk(int liters, int until) => Barrels.Bucket(ItemIds.MilkLiquid, liters) with { Data = until | liters };
        foreach (var (slots, at, use) in new (ItemStack[], int, Func<ItemStack[], ItemStack, ItemStack?>)[]
                 { (new ItemStack[Barrels.Slots], Barrels.LiquidSlot, (slots, b) => Barrels.UseBucket(slots, b)), (new ItemStack[1], Stainless.TankSlot, (slots, b) => Stainless.UseBucket(slots, b)) })
        {
            Assert.True(use(slots, Milk(10, end)) == S(ItemIds.Bucket) && slots[at] == S(ItemIds.MilkLiquid, 10, end), "die Frist geht mit hinein");
            Assert.Equal(Milk(10, end), use(slots, S(ItemIds.Bucket))!.Value, "und mit heraus");
            use(slots, Milk(10, end));
            use(slots, Milk(5, end + 480));
            Assert.Equal(S(ItemIds.MilkLiquid, 15, end + 160), slots[at], "zusammengegossen zählt das Mittel nach Litern");
            slots[at] = ItemStack.Empty;
            use(slots, Barrels.Bucket(ItemIds.WaterLiquid, 10));
            Assert.True(slots[at] == S(ItemIds.WaterLiquid, 10) && use(slots, S(ItemIds.Bucket)) == Barrels.Bucket(ItemIds.WaterLiquid, 10), "Wasser hat keine Frist");
        }
        var (stood, thirds) = IceVessels.Unpack(Milk(7, end));
        Assert.True(stood[0] == S(ItemIds.MilkLiquid, 7, end) && IceVessels.Pack(stood, thirds) == Milk(7, end), "hingestellt und wieder genommen");

        string dir = TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            server.AirTemperatureForTest = 30;
            BlockPos barrel = feet.Offset(-2, 0, 0), tank = feet.Offset(2, 0, 0), bucket = feet.Offset(0, 0, 2);
            server.SetBlocks((barrel, BlockIds.Barrel), (tank, BlockIds.Tank), (tank.Offset(0, 1, 0), BlockIds.TankTop), (bucket, BlockIds.StandingBucket));
            ItemStack In(BlockPos pos, int slot) => server.ContainerSlotsForTest(pos) is { } s && s.Length > slot ? s[slot] : default;
            Assert.Eventually(() => a.World.GetBlock(bucket) == BlockIds.StandingBucket && a.World.GetBlock(tank) == BlockIds.Tank, Pump, "aufgebaut");
            server.PutInContainerForTest(barrel, Barrels.LiquidSlot, S(ItemIds.MilkLiquid, 1)); // für Quark zu wenig
            server.PutInContainerForTest(tank, Stainless.TankSlot, S(ItemIds.MilkLiquid, 300));
            server.PutInContainerForTest(bucket, 0, S(ItemIds.MilkLiquid, 7));
            Assert.Eventually(() => In(barrel, Barrels.LiquidSlot).Data > 0 && In(tank, 0).Data > 0 && In(bucket, 0).Data > 0, Pump, "alle drei bekommen ihre Frist");
            int before = In(tank, 0).Data;
            server.PassDaysForTest(9);
            Assert.Eventually(() => In(bucket, 0).IsEmpty, Pump, "nach neun heißen Tagen ist der stehende Eimer leer");
            Assert.True(a.World.GetBlock(bucket) == BlockIds.StandingBucket && In(barrel, Barrels.LiquidSlot) is { Id: ItemIds.MilkLiquid, Count: 1 }, "der Eimer steht noch, im Fass bleibt der saure Rest");
            Assert.True(In(tank, 0) is { Id: ItemIds.MilkLiquid, Count: 300 } kept && kept.Data - before > 8.9 * Farming.MinutesPerDay, "im Edelstahltank altert sie nicht");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void MilkTurnsToQuarkAndCheeseRipensInTheCellar()
    {
        string dir = TempDir();
        try
        {
            // Quark und Käse zählen nach dem Kalender: die Zeit springt
            var options = new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30,
                Settings = new WorldSettings { DayLengthMinutes = 1 },
            };
            using var server = new GameServer(options);
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Keller: 3 × 3 × 3 innen, ringsum Stein; draußen daneben eine Truhe
            var origin = feet.Offset(-2, 12, 4);
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = 0; x < 5; x++)
            for (int y = 0; y < 5; y++)
            for (int z = 0; z < 5; z++)
                blocks.Add((origin.Offset(x, y, z), x is 0 or 4 || y is 0 or 4 || z is 0 or 4 ? BlockIds.Stone : BlockIds.Air));
            var cellar = origin.Offset(2, 1, 2);
            var outside = feet.Offset(2, 0, 0);
            var barrel = feet.Offset(-2, 0, 0);
            blocks.Add((cellar, BlockIds.Vessel));
            blocks.Add((outside, BlockIds.Vessel));
            blocks.Add((barrel, BlockIds.Barrel));
            server.SetBlocks(blocks.ToArray());
            Assert.Eventually(() => a.World.GetBlock(cellar) == BlockIds.Vessel && a.World.GetBlock(barrel) == BlockIds.Barrel, Pump, "aufgebaut");

            server.PutInContainerForTest(barrel, Barrels.LiquidSlot, S(ItemIds.MilkLiquid, 11));
            Assert.Eventually(() => server.ContainerSlotsForTest(barrel) is { } s && s[Barrels.LiquidSlot].Count == 11 && server.CuringForTest(barrel) is { Progress: > 0 }, Pump, "die Milch steht");
            server.PassDaysForTest(Dairy.CurdHours / 24 - 0.5);
            Thread.Sleep(300);
            Assert.True(server.BarrelForTest(barrel) is { Output.IsEmpty: true }, "nach zweieinhalb Tagen noch Milch");
            server.PassDaysForTest(0.55);
            Assert.Eventually(() => server.BarrelForTest(barrel) is { Output: { Id: ItemIds.Quark, Count: 5 }, Liquid: { Count: 1 } }, Pump,
                "aus 11 l Milch werden 5 Quark, 1 l bleibt");

            server.PutInContainerForTest(cellar, 0, S(ItemIds.CheeseYoung, 4));
            server.PutInContainerForTest(outside, 0, S(ItemIds.CheeseYoung, 4));
            Assert.Eventually(() => server.ContainerSlotsForTest(cellar) is { } s && s[0] is { Id: ItemIds.CheeseYoung, Data: > 0 }, Pump, "im Keller reift er");
            Assert.True(server.ContainerSlotsForTest(outside)![0] is { Id: ItemIds.CheeseYoung, Data: 0 }, "draußen reift nichts");
            server.PassDaysForTest(Dairy.RipenMinutes / 1440.0 + 1);
            Assert.Eventually(() => server.ContainerSlotsForTest(cellar) is { } s && s[0] is { Id: ItemIds.Cheese, Count: 4 }, Pump, "im Keller gereift");
            Assert.True(server.ContainerSlotsForTest(outside)![0] is { Id: ItemIds.CheeseYoung, Data: 0 }, "draußen auch nach zwei Wochen nicht");
        }
        finally { Directory.Delete(dir, true); }
    }
}
