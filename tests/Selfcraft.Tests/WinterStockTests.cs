using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Winter für Vieh und Wild: abmagern, füttern, Trog in Abwesenheit, Folgen für Milch, Eier und Nachwuchs, seltenes und mageres Wild, dazu Regen auf der Esse.</summary>
public static class WinterStockTests
{
    private const float Fat = 0.9f, Lean = 0.4f, Starved = 0.1f;

    private static bool Near(double a, double b, double by = 1e-6) => System.Math.Abs(a - b) <= by;

    // ---------------- Regeln ----------------

    [Test]
    public static void FrostWearsOnlyUnfedKeptAnimalsDown()
    {
        double Month(double air, bool fed, bool kept = true, bool harsh = true, int days = 9) => Fodder.PerHour(air, fed, kept, harsh, days) * days * 24;
        Assert.True(Near(Month(-10, false), -Fodder.LossPerMonth), "zehn Grad Frost: der volle Monatssatz");
        Assert.True(Near(Month(-10, false, days: 30), -Fodder.LossPerMonth), "bei jeder Monatslänge gleich viel je Monat");
        Assert.True(Month(-20, false) < Month(-10, false) && Month(-10, false) < Month(-1, false) && Month(-1, false) < 0, "je kälter, desto mehr");
        Assert.True(Month(-40, false) >= -Fodder.LossPerMonth * 1.4 - 1e-9, "aber nichts verhungert von heute auf morgen");
        Assert.Equal(0.0, Month(-10, false, kept: false), "freies Wild versorgt sich selbst");
        Assert.True(Month(-10, true) >= 0, "gefüttert hält es sein Gewicht");
        Assert.True(Month(4, false) < 0 && Month(7, false) == 0 && Month(12, false) > 0, "kalt: es verliert, kühl: es hält sich, warm: es nimmt zu");
        Assert.True(Month(12, true) > Month(12, false), "Futter macht schneller fett");
        Assert.True(Month(-10, false, harsh: false) > 0, "ohne harte Winter wie bisher");

        Assert.True(!Fodder.Breeds(Lean) && Fodder.Breeds(0.5), "Nachwuchs ab gut genährt");
        Assert.True(Fodder.MilkLiters(Starved) == 0 && Fodder.MilkLiters(Lean) == Livestock.MilkLiters / 2 && Fodder.MilkLiters(0.6) == Livestock.MilkLiters, "Milch");
        Assert.True(Fodder.LayRest(Starved) is null && Fodder.LayRest(Lean) > 1 && Fodder.LayRest(0.6) == 1, "Eier");
    }

    [Test]
    public static void GameIsFatInAutumnAndRareAndLeanInWinter()
    {
        const double Cold = -4, Warm = 18;
        Assert.True(WildWinter.Share(0, Cold, true) == 0.5 && WildWinter.Share(10, Cold, true) == 0.75 && WildWinter.Share(5, Cold, true) == 1, "Januar, November, Juni");
        Assert.True(WildWinter.Share(0, Warm, true) == 1 && WildWinter.Share(0, Cold, false) == 1, "nicht im warmen Land und nicht ohne harte Winter");
        Assert.True(WildWinter.Places(12, 0.5) == 6 && WildWinter.Places(1, 0.5) == 1 && WildWinter.Places(0, 0.5) == 0, "ein Platz bleibt immer");
        double Meat(int month, double mean, bool harsh = true)
        {
            var (min, max) = WildWinter.Weight(month, mean, harsh);
            Assert.True(min >= 0.5 && max <= 1 && min < max, "Gewicht zwischen halb und ganz");
            return Remains.YieldFactor(Remains.NutritionForWeight((min + max) / 2));
        }
        Assert.True(Meat(9, Cold) > Meat(6, Warm) && Meat(6, Warm) > Meat(2, Cold) && Meat(2, Cold) > Meat(0, Cold), "Oktober, Juli, März, Januar");
        Assert.Equal(Meat(6, Warm), Meat(0, Warm), "wo kein Winter ist, bleibt es dabei");
        Assert.Equal(Meat(6, Warm, false), Meat(0, Cold, false), "ohne harte Winter ebenso");
    }

    // ---------------- Vieh ----------------

    private static double Weight(BeastTests.Field f, int id) => f.Server.NutritionOf(id) ?? throw new Exception("das Tier ist fort");

    /// <summary>Tage vergehen in Abwesenheit, danach rechnet der Server nach.</summary>
    private static void Pass(BeastTests.Field f, double days)
    {
        f.Server.PassDaysForTest(days);
        f.Run(1.5);
    }

    [Test]
    public static void UnfedStockLosesWeightOverTheWinterAndIsCaughtUpExactly() => BeastTests.Run(f =>
    {
        f.Server.AirTemperatureForTest = -10;
        int hungry = f.Put(EntityKind.Sheep, Livestock.Female, 6, 0), fed = f.Put(EntityKind.Sheep, Livestock.Female, 12, 0), wild = f.Put(EntityKind.Sheep, Livestock.Female, 18, 0), slow = f.Put(EntityKind.Goat, Livestock.Female, -8, 0);
        f.Server.SetFodderForTest(hungry, Fat, ateHoursAgo: 1000, tame: true);
        f.Server.SetFodderForTest(slow, Fat, ateHoursAgo: 1000, tame: true);
        f.Server.SetFodderForTest(fed, Fat, ateHoursAgo: 0, tame: true);
        f.Server.SetFodderForTest(wild, Fat, ateHoursAgo: 1000, tame: false);
        Assert.True(f.Server.FodderForTest(hungry)!.Value.Wastes && !f.Server.FodderForTest(fed)!.Value.Wastes && !f.Server.FodderForTest(wild)!.Value.Wastes, "nur das ungefütterte zahme Tier magert ab");

        Pass(f, 5);
        Assert.True(Weight(f, fed) >= Fat, "eine Portion hält eine Woche vor");
        Pass(f, 4);
        Assert.True(Near(Weight(f, hungry), Fat - Fodder.LossPerMonth, 0.02), $"ein Monat Frost: {Weight(f, hungry):0.00}");
        Assert.True(Weight(f, fed) < Fat + 0.1 && Weight(f, fed) > Weight(f, hungry) + 0.15, $"das gefütterte verliert erst danach: {Weight(f, fed):0.00}");
        Assert.Equal(Fat, (float)Weight(f, wild), "freies Wild bleibt, wie es ist");
        // neun Tage am Stück oder in Stücken: dasselbe Ergebnis
        Assert.True(Near(Weight(f, slow), Weight(f, hungry), 0.01), "gleich schwer");
        for (int i = 0; i < 2; i++) f.Server.SetFodderForTest(i == 0 ? hungry : slow, Fat, ateHoursAgo: 1000);
        Pass(f, 9);
        double once = Weight(f, hungry);
        f.Server.SetFodderForTest(hungry, Fat, ateHoursAgo: 1000);
        for (int i = 0; i < 18; i++) f.Server.PassDaysForTest(0.5);
        f.Run(1.5);
        Assert.True(Near(once, Weight(f, hungry), 0.01), "in Stücken wie am Stück");

        Pass(f, 200);
        Assert.True(f.Lives(hungry) && Weight(f, hungry) == 0, "ganz ausgezehrt lebt es noch");
        f.Server.AirTemperatureForTest = 15;
        Pass(f, 9);
        Assert.True(Weight(f, hungry) is > 0.3 and < 0.6, $"in der Wärme erholt es sich langsam: {Weight(f, hungry):0.00}");
    });

    [Test]
    public static void APennedWildAnimalWearsDownLikeATameOne() => BeastTests.Run(f =>
    {
        f.Server.AirTemperatureForTest = -10;
        f.Server.FillForTest(f.Feet.Offset(10, 0, 10), f.Feet.Offset(16, 1, 16), BlockIds.StoneFence);
        f.Server.FillForTest(f.Feet.Offset(11, 0, 11), f.Feet.Offset(15, 1, 15), BlockIds.Air);
        int inside = f.Put(EntityKind.Sheep, Livestock.Female, 13, 13), outside = f.Put(EntityKind.Sheep, Livestock.Female, -13, 13);
        foreach (int id in new[] { inside, outside }) f.Server.SetFodderForTest(id, Fat, ateHoursAgo: 1000);
        Assert.True(f.Server.PenOfForTest(inside, look: true) is { Penned: true, Tame: false }, "eingesperrt und wild");
        Pass(f, 9);
        Assert.True(Near(Weight(f, inside), Fat - Fodder.LossPerMonth, 0.02), $"es findet nichts mehr: {Weight(f, inside):0.00}");
        Assert.Equal(Fat, (float)Weight(f, outside), "draußen schon");
    });

    [Test]
    public static void MildWintersLeaveTheStockAsItWas() => BeastTests.Run(f =>
    {
        f.Server.AirTemperatureForTest = -10;
        int sheep = f.Put(EntityKind.Sheep, Livestock.Female, 6, 0);
        f.Server.SetFodderForTest(sheep, 0.6, ateHoursAgo: 1000, tame: true);
        Pass(f, 9);
        Assert.True(Weight(f, sheep) > 0.6, $"{Weight(f, sheep):0.00}");
    }, new WorldSettings { HarshWinters = false });

    [Test]
    public static void ATroughFeedsTheStockWhileNobodyIsThere() => BeastTests.Run(f =>
    {
        f.Server.AirTemperatureForTest = -10;
        var trough = f.Feet.Offset(8, 0, 0);
        f.Server.FillForTest(trough, trough, BlockIds.Trough);
        f.Server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Carrot, 16));
        int Left() => f.Server.ContainerSlotsForTest(trough)[0] is { IsEmpty: false } s ? s.Count : 0;
        int one = f.Put(EntityKind.Sheep, Livestock.Female, 8, 1.6), two = f.Put(EntityKind.Sheep, Livestock.Male, 8, -1.6);
        foreach (int id in new[] { one, two }) f.Server.SetFodderForTest(id, Fat, ateHoursAgo: 1000, tame: true);
        f.Run(60, _ => f.Server.FodderForTest(one) is { AteAgo: < 1 } && f.Server.FodderForTest(two) is { AteAgo: < 1 });
        Assert.True(f.Server.FodderForTest(one)!.Value.Trough == trough && f.Server.FodderForTest(two)!.Value.Trough == trough, "beide fressen auch satt daraus und merken sich den Trog");
        int before = Left();
        Assert.True(before is > 0 and < 16, $"es fehlt etwas: {before}");
        Pass(f, 9);
        int eaten = before - Left();
        Assert.True(eaten is >= 6 and <= 12, $"in neun Tagen fressen zwei Schafe {eaten} Möhren");
        Assert.True(Weight(f, one) >= Fat && Weight(f, two) >= Fat, "und halten ihr Gewicht");
        Pass(f, 27);
        Assert.Equal(0, Left(), "dann ist der Trog leer");
        Assert.True(Weight(f, one) < Fat && Weight(f, two) < Fat && Near(Weight(f, one), Weight(f, two), 0.12), $"und beide magern gleich ab: {Weight(f, one):0.00} und {Weight(f, two):0.00}");
    });

    [Test]
    public static void LeanStockHasNoYoungAndLaysNoEggs() => BeastTests.Run(f =>
    {
        f.Server.AirTemperatureForTest = 12;
        int ewe = f.Put(EntityKind.Sheep, Livestock.Female, 6, 0), ram = f.Put(EntityKind.Sheep, Livestock.Male, 7, 1);
        foreach (int id in new[] { ewe, ram }) f.Server.SetFodderForTest(id, Lean, ateHoursAgo: 0, tame: true);
        f.Server.SetLivestockForTest(ewe, portions: 50, breedInHours: 0);
        // Ohne Zaun und ohne Herde geht jedes seiner Wege, und weiter als zehn Blöcke weg (Livestock.MaleRange) zählt der Widder nicht. Hier geht es um das Futter
        void Together() => f.Server.MoveAnimalForTest(ram, f.Beast(ewe).At + new Vec3d(1.2, 0, 0));
        f.Run(10, _ => { Together(); return false; });
        Assert.Equal(0.0, f.Server.AnimalForTest(ewe)!.Value.PregnantHours, "mager wird sie nicht trächtig");
        f.Server.SetFodderForTest(ewe, 0.8);
        Together();
        f.Run(20, _ => f.Server.AnimalForTest(ewe)!.Value.PregnantHours > 0);
        Assert.True(f.Server.AnimalForTest(ewe)!.Value.PregnantHours > 0, "gut genährt wird sie trächtig");

        f.Clear();
        f.Server.FillForTest(f.Feet.Offset(6, 0, 0), f.Feet.Offset(6, 0, 0), BlockIds.Henbox);
        int hen = f.Server.SpawnChickenForTest(f.At(5, 0), Chickens.Hen, 1);
        int Eggs() => f.Server.ContainerSlotsForTest(f.Feet.Offset(6, 0, 0)).Count(x => !x.IsEmpty) + f.Server.CountForTest(ItemIds.Egg) + f.Server.CountForTest(ItemIds.FertileEgg);
        Assert.Equal(0, Eggs(), "leeres Nest");
        f.Server.SetFodderForTest(hen, Starved, ateHoursAgo: 0, tame: true);
        f.Server.SetChickenForTest(hen, portions: 50, layInHours: 0);
        f.Run(10);
        Assert.Equal(0, Eggs(), "abgemagert legt sie nicht");
        f.Server.SetFodderForTest(hen, 0.8);
        f.Server.SetChickenForTest(hen, portions: 50, layInHours: 0);
        f.Run(60, _ => Eggs() > 0);
        Assert.True(Eggs() > 0, "gut genährt legt sie");
    });

    [Test]
    public static void LeanCowsGiveHalfABucketAndStarvedOnesNone()
    {
        using var g = new BagServerTests.Game();
        int Milk(float nutrition)
        {
            g.Fresh();
            int cow = g.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, g.Feet.Offset(2, 0, 0).Center, generation: 3);
            g.Server.SetLivestockForTest(cow, bornHoursAgo: 5);
            g.Server.SetFodderForTest(cow, nutrition, ateHoursAgo: 0, tame: true);
            g.A.SelectSlot(0);
            g.Set(0, new ItemStack(ItemIds.Bucket, 1));
            var stand = new Vec3d(g.Feet.X + 2.1, g.Feet.Y, g.Feet.Z + 0.5);
            g.Server.MoveAnimalForTest(cow, stand);
            g.Idle(300);
            g.A.Butcher(cow, false);
            for (long end = Environment.TickCount64 + (long)(Livestock.MilkSeconds * 1000) + 300; Environment.TickCount64 < end; Thread.Sleep(50)) { g.Server.MoveAnimalForTest(cow, stand); g.Pump(); }
            g.A.Butcher(cow, true);
            g.Idle(500);
            g.Server.RemoveCreatureForTest(cow);
            return Enumerable.Range(0, g.A.Inventory.Size).Where(i => g.A.Inventory[i].Id == ItemIds.BucketMilk).Sum(i => Barrels.LitersIn(g.A.Inventory[i]));
        }
        Assert.Equal((int)Livestock.MilkLiters, Milk(0.8f), "gut genährt");
        Assert.Equal((int)Livestock.MilkLiters / 2, Milk(Lean), "mager");
        Assert.Equal(0, Milk(Starved), "abgemagert");
    }

    [Test]
    public static void WeightAndLastMealSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            int id;
            double before;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Server.AirTemperatureForTest = -10;
                id = g.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, g.Feet.Offset(3, 0, 0).Center, generation: 3);
                g.Server.SetFodderForTest(id, 0.77, ateHoursAgo: 60, tame: true);
                before = g.Server.FodderForTest(id)!.Value.AteAgo;
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Server.AirTemperatureForTest = -10;
                g.Wait(() => g.Server.AnimalsOfKindForTest(EntityKind.Sheep).Length == 1, "das Schaf ist wieder da");
                id = g.Server.AnimalsOfKindForTest(EntityKind.Sheep)[0];
                Assert.True(Near(g.Server.NutritionOf(id)!.Value, 0.77, 0.03), $"mit seinem Gewicht: {g.Server.NutritionOf(id):0.00}");
                Assert.True(Near(g.Server.FodderForTest(id)!.Value.AteAgo, before, 1), $"und seiner letzten Mahlzeit: vor {g.Server.FodderForTest(id)!.Value.AteAgo:0.0} Stunden");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Wild ----------------

    /// <summary>Dasselbe kühle Land im Juli, im Oktober und im Januar, je acht Runden: wie viele Weidetiere sich einfinden und wie fett sie sind.</summary>
    [Test]
    public static void ColdLandHoldsLessGameInWinter()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 5, Admins = ["Anna"], SpawnCreatures = true,
                Settings = new WorldSettings { CreatureHostility = CreatureHostility.Off, HungerSpeed = 0 },
            });
            server.KeepPredatorsAwayForTest = true;
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => new[] { -64, 0, 64 }.All(dx => new[] { -64, 0, 64 }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
            (double Count, double Fat) Season(double totalDays)
            {
                double count = 0, fat = 0;
                server.HoldForTest(() =>
                {
                    server.SetTotalDaysForTest(totalDays);
                    for (int round = 0; round < 8; round++)
                    {
                        server.RemoveCreaturesNearForTest(a.StartPosition, 400);
                        server.SpawnAnimalsForTest(300);
                        count += server.CensusForTest().Grazers / 8.0;
                        fat += server.GrazerNutritionForTest() is { Length: > 0 } land ? land.Average() / 8 : 0;
                    }
                });
                a.Poll(_ => { });
                return (count, fat);
            }
            double start = 0;
            server.HoldForTest(() => start = a.Calendar.TotalDays);
            // Welten beginnen am 1. Mai; ein Monat hat neun Tage
            var july = Season(start + 2 * 9 + 4);
            var october = Season(start + 5 * 9 + 4);
            var january = Season(start + 8 * 9 + 4);
            Console.WriteLine($"  Wild: Juli {july.Count:0.0} ({july.Fat:0.00}), Oktober {october.Count:0.0} ({october.Fat:0.00}), Januar {january.Count:0.0} ({january.Fat:0.00})");
            Assert.True(january.Count < july.Count * 0.75 && january.Count >= 1, "im Januar deutlich weniger, aber nicht keines");
            Assert.True(october.Fat > july.Fat + 0.15 && january.Fat < july.Fat - 0.1, "im Oktober fett, im Januar mager");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Esse ----------------

    [Test]
    public static void RainPutsOutTheForgeUnlessItStandsUnderARoof()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 20,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            TestSite.ClearSky(server, a, feet, Pump);
            var open = feet.Offset(3, 0, 0);
            var under = feet.Offset(3, 0, 3);
            foreach (var at in new[] { open, under })
            {
                server.SetBlocks((at.Offset(0, -1, 0), BlockIds.Stone), (at, BlockIds.Forge), (at.Offset(0, 1, 0), BlockIds.Air), (at.Offset(0, 3, 0), at == under ? BlockIds.Planks : BlockIds.Air));
                Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.Forge, Pump, "Esse steht");
                server.PutInContainerForTest(at, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 64));
                server.IgniteForTest(at);
                Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.ForgeLit, Pump, "Esse brennt");
            }
            a.SendChat("/wetter regen");
            Assert.Eventually(() => a.World.GetBlock(open) == BlockIds.Forge, Pump, "Regen löscht die Esse im Freien", timeoutMs: 30000);
            Assert.True(server.ContainerSlotsForTest(open)[ContainerRules.FuelSlot] is { Id: ItemIds.Charcoal, Count: > 0 }, "die Kohle bleibt");
            Assert.Equal(BlockIds.ForgeLit, a.World.GetBlock(under), "unter dem Dach brennt sie weiter");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
