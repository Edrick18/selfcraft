using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class FireTests
{
    [Test]
    public static void ContainerSlotsOnlyTakeWhatFits()
    {
        var fire = new BlockContainer(new BlockPos(0, 0, 0), ContainerKind.Campfire);
        var cursor = new ItemStack(ItemIds.RawMeat, 3);
        fire.Click(ContainerRules.FuelSlot, ref cursor, right: false);
        Assert.True(fire.Slots[ContainerRules.FuelSlot].IsEmpty && cursor.Count == 3, "Fleisch ist kein Brennstoff");
        fire.Click(ContainerRules.InputSlot, ref cursor, right: false);
        Assert.True(fire.Slots[ContainerRules.InputSlot].Count == 3 && cursor.IsEmpty, "Fleisch zum Garen");
        Assert.True(fire.Insert(new ItemStack(ItemIds.Firewood, 5)).IsEmpty && fire.Slots[ContainerRules.FuelSlot].Count == 5, "Feuerholz als Brennstoff");
        Assert.Equal(7, fire.Insert(new ItemStack(ItemIds.Berries, 7)).Count, "Beeren passen ohne Kochtopf nirgends");

        // Mit Kochtopf im Feld „Garen“ nehmen die vier Felder darunter Zutaten, höchstens sechs je Feld
        var pot = new BlockContainer(new BlockPos(0, 0, 0), ContainerKind.Campfire);
        var potStack = new ItemStack(ItemIds.CookingPot, 1);
        pot.Click(ContainerRules.InputSlot, ref potStack, right: false);
        Assert.True(pot.Slots[ContainerRules.InputSlot].Id == ItemIds.CookingPot, "Kochtopf steht im Feuer");
        Assert.True(pot.Insert(new ItemStack(ItemIds.Carrot, 8)).IsEmpty && pot.Slots[Casting.ContentFirst].Count == 6 && pot.Slots[Casting.ContentFirst + 1].Count == 2,
            "höchstens sechs Möhren je Feld");

        // Brenngrube und Abgestelltes haben kein Fenster: nichts lässt sich hineinklicken
        var kiln = new BlockContainer(new BlockPos(0, 0, 0), ContainerKind.PitKiln);
        var raw = new ItemStack(ItemIds.RawBowl, 4);
        kiln.Click(0, ref raw, right: false);
        Assert.True(kiln.Slots[0].IsEmpty && raw.Count == 4, "Brenngrube baut man am Boden, nicht im Fenster");
    }

    [Test]
    public static void MealsAndSingleCookingLikeVintageStory()
    {
        ItemStack S(ushort id, int n) => new(id, n);
        var stew = Cooking.Evaluate([S(ItemIds.RawMeat, 3), S(ItemIds.RawPoultry, 3), S(ItemIds.Carrot, 3), ItemStack.Empty]);
        Assert.True(stew.Meal == MealKind.MeatStew && stew.Servings == 3, $"Fleischeintopf, drei Portionen ({stew.Problem})");
        Assert.True(stew.Seconds >= Cooking.PotMinSeconds, "Kochzeit mindestens 40 s");
        Assert.True(Cooking.Evaluate([S(ItemIds.RawMeat, 2), S(ItemIds.RawMeat, 3)]).Meal is null, "ungleich viele je Feld: keine Mahlzeit");
        Assert.True(Cooking.Evaluate([S(ItemIds.RawMeat, 2)]).Meal is null, "ein Feld Fleisch ist keine Mahlzeit");
        Assert.True(Cooking.Evaluate([S(ItemIds.Wheat, 2), S(ItemIds.Wheat, 2), S(ItemIds.Berries, 2)]).Meal == MealKind.Porridge, "Brei aus Getreide mit Beeren");
        Assert.True(Cooking.Evaluate([S(ItemIds.Egg, 1), S(ItemIds.Egg, 1)]).Meal == MealKind.ScrambledEggs, "Rührei");
        Assert.True(Cooking.Evaluate([S(ItemIds.Carrot, 7), S(ItemIds.Carrot, 7)]).Meal is null, "höchstens sechs Portionen");

        var full = Cooking.PackPot(MealKind.Porridge, 2, 100_000);
        var (pot, bowl) = Cooking.Serve(full);
        Assert.True(Cooking.Servings(pot) == 1 && bowl.Id == Cooking.BowlMeal(MealKind.Porridge) && bowl.Data == (100_000 & ~7), "eine Portion in die Schüssel");
        var (empty, _) = Cooking.Serve(pot);
        Assert.Equal(ItemIds.CookingPot, empty.Id, "leer geschöpft bleibt der Kochtopf");
        Assert.True(ItemRegistry.Get(bowl.Id).Food is { Satiety: > 0 } && Farming.IsPerishable(bowl.Id) && Farming.IsPerishable(full.Id), "Schüssel macht satt, Mahlzeiten verderben");

        Assert.Equal(ItemIds.CookedMeat, FireRules.Cooked(ItemIds.RawMeat), "Fleisch gart einzeln");
        Assert.Equal(0, (int)FireRules.Cooked(ItemIds.Carrot), "Möhren nur im Kochtopf");
        Assert.True(FireRules.Fired(ItemIds.RawBowl) == ItemIds.Bowl && FireRules.Fired(ItemIds.RawCookingPot) == ItemIds.CookingPot, "Schüssel und Kochtopf brennen");
        Assert.True(Workpieces.Making(ItemIds.RawBowl).Any() && Workpieces.Making(ItemIds.RawCookingPot).Any(), "Schüssel und Kochtopf aus Ton formen");
        Assert.True(FireRules.FuelSeconds(ItemIds.Firewood) == 24 && Heat.FuelTemperature(ItemIds.Firewood) == 700, "Feuerholz wie in Vintage Story");
        // Möbel und Laub brennen wie in Vintage Story, mit wenig Hitze; Metall nicht
        Assert.True(FireRules.FuelSeconds(BlockIds.Chest) == 35 && FireRules.FuelSeconds(BlockIds.Barrel) == 20 && FireRules.FuelSeconds(BlockIds.Leaves) == 10
            && FireRules.FuelSeconds(BlockIds.WoodDoor) == 25 && FireRules.FuelSeconds(BlockIds.StrawBed) == 40 && FireRules.FuelSeconds(BlockIds.TorchUnlit) == 8 && FireRules.FuelSeconds(ItemIds.OakBark) == 10
            && Heat.FuelTemperature(BlockIds.Chest) == 600, "Holzsachen und Laub brennen");
        Assert.True(ItemRegistry.All.Where(d => d.Key is "iron_bunk" or "spring_bed" or "iron_door" or "crate_trap" or "iron_fence").All(d => FireRules.FuelSeconds(d.Id) == 0),
            "Eisen und Fallen nicht");
        Assert.True(ItemRegistry.All.Count(d => d.Key.StartsWith("board_fence_") && FireRules.FuelSeconds(d.Id) == 10) > 5, "Bretterzäune jeder Holzart");

        // Feuerholz entsteht am Stamm in der Welt (LogWorkTests), im Raster nicht mehr
        var grid = new ItemStack[Recipes.GridSize];
        grid[4] = S(BlockIds.Log, 1);
        grid[1] = S(ItemIds.FlintAxe, 1);
        Assert.True(Recipes.Match(grid)?.Output.Id != ItemIds.Firewood, "kein Feuerholz im Raster");
        var torchGrid = new ItemStack[Recipes.GridSize];
        torchGrid[4] = S(ItemIds.Stick, 1);
        torchGrid[1] = S(ItemIds.DryGrass, 2);
        Assert.Equal(BlockIds.TorchUnlit, Recipes.Match(torchGrid)?.Output.Id ?? 0, "Fackel aus zwei Trockengras über dem Stock, unangezündet");
    }

    /// <summary>Ein Stapel gart Stück für Stück von selbst weiter, das Fertige sammelt sich, und das Fenster sagt, wie weit der Brennstoff reicht.</summary>
    [Test]
    public static void AStackCooksPieceByPiece()
    {
        Assert.True(Cooking.PieceSeconds(ItemIds.RawMeat, 200) == 30 && Cooking.PieceSeconds(ItemIds.RawMeat, 700) == 7.5 && Cooking.PieceSeconds(ItemIds.RawMeat, 200, 2) == 15, "je heißer, desto schneller; ein Herd kocht schneller");
        Assert.True(Cooking.PieceSeconds(ItemIds.Lime, 830) == 20 && Cooking.PieceSeconds(ItemIds.Flint, 1000) == 13 && Cooking.PieceSeconds(BlockIds.Stone, 1000) == 0, "Kalk, Feuerstein, Stein");
        static ItemStack S(ushort id, int count) => new(id, count);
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
            server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire));
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.Campfire, Pump, "Feuerstelle");
            (int Raw, int Done) Meat() => server.ContainerSlotsForTest(fire) is { } s
                ? (s[ContainerRules.InputSlot].Count, s[ContainerRules.OutputSlot] is { Id: ItemIds.CookedMeat } done ? done.Count : 0) : default;
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.RawMeat, 40));
            server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Charcoal, 20));
            server.LightForTest(fire);
            a.UseBlock(fire);
            string info = "";
            var seen = new HashSet<int>();
            Assert.Eventually(() => Meat() is (0, 40), () =>
            {
                Pump();
                var (raw, done) = Meat();
                Assert.Equal(40, raw + done, "nichts verloren, nichts doppelt");
                seen.Add(done);
                if (a.Container is { } c && c.Info.Contains("danach noch")) info = c.Info;
            }, "der ganze Stapel ist gar", 60000);
            Assert.True(seen.Count > 5, $"nach und nach, nicht auf einen Schlag ({string.Join(", ", seen.Order())})");
            Assert.True(info.Contains("Rohes Fleisch: ") && info.Contains("Der Brennstoff reicht für alle"), $"im Fenster steht, wie weit das Feuer reicht ({info})");
            Assert.True(server.ContainerSlotsForTest(fire)![ContainerRules.FuelSlot].Count > 10, "wenige Kohlen reichen für den ganzen Stapel");

            // Kalk: zwei geben einen, ein einzelner bleibt liegen
            server.PutInContainerForTest(fire, ContainerRules.OutputSlot, ItemStack.Empty);
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.Lime, 7));
            Assert.Eventually(() => server.ContainerSlotsForTest(fire) is { } s && s[ContainerRules.InputSlot].Count == 1 && s[ContainerRules.OutputSlot] == S(ItemIds.Quicklime, 3), Pump, "drei Branntkalk", 60000);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void FirepitPitKilnAndCharcoalPitLikeVintageStory()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        ServerOptions Options() => new()
        {
            WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
            ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30, QuickIgnite = true,
        };
        try
        {
            BlockPos vesselPos;
            using (var server = new GameServer(Options()))
            {
                server.Start();
                server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
                server.Info.Settings.FireSpread = false; // Funken der Brenngrube prüft BlazeTests
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                int Count(ushort id) => a.Inventory.CountOf(id);
                int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
                void Hold(ushort id) { a.SelectSlot(SlotOf(id)); Pump(); Thread.Sleep(30); Pump(); }
                void Ignite(BlockPos p) { a.Ignite(p, false); a.Ignite(p, true); }
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

                // Eine ebene Granitfläche um den Startpunkt, darüber Luft
                for (int dz = -4; dz <= 4; dz++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    server.SetBlockForTest(feet.Offset(dx, -1, dz), BlockIds.Granite);
                    server.SetBlockForTest(feet.Offset(dx, 0, dz), BlockIds.Air);
                    server.SetBlockForTest(feet.Offset(dx, 1, dz), BlockIds.Air);
                }
                var firePos = feet.Offset(3, 0, 0);
                Assert.Eventually(() => a.World.GetBlock(firePos.Offset(0, -1, 0)) == BlockIds.Granite && a.World.GetBlock(firePos) == BlockIds.Air, Pump, "Fläche liegt");

                foreach (var cmd in new[] { "dry_grass 16", "firewood 24", "stick 8", "fire_drill", "meat 4", "poultry 2", "raw_bowl 2", "cooking_pot", "bowl 2" })
                    a.SendChat("/gib " + cmd);
                Assert.Eventually(() => Count(ItemIds.Bowl) == 2 && Count(ItemIds.CookingPot) == 1, Pump, "alles bekommen");

                // Feuerstelle: Umschalt + Rechtsklick mit Trockengras auf den Boden, dann viermal Feuerholz
                Hold(ItemIds.DryGrass);
                a.UseBlock(firePos.Offset(0, -1, 0), sneak: true);
                Assert.Eventually(() => a.World.GetBlock(firePos) == BlockIds.FirepitBuild, Pump, "Feuerstelle im Bau");
                Hold(ItemIds.Firewood);
                for (int i = 0; i < 3; i++) a.UseBlock(firePos);
                Thread.Sleep(150);
                Pump();
                Assert.Eventually(() => a.World.GetBlock(firePos) == Firepits.BuildBlock(3), Pump, "mit drei Feuerholz noch nicht fertig, die Scheite sind zu sehen");
                a.UseBlock(firePos);
                Assert.Eventually(() => a.World.GetBlock(firePos) == BlockIds.Campfire, Pump, "mit dem vierten Feuerholz fertig");
                Assert.True(server.ContainerSlotsForTest(firePos) is { } fs && fs[ContainerRules.FuelSlot] is { Id: ItemIds.Firewood, Count: 4 },
                    "das Feuerholz liegt als Brennstoff darin");

                // Von außen: Umschalt + Rechtsklick legt rohes Fleisch zum Garen hinein
                Hold(ItemIds.RawMeat);
                a.UseBlock(firePos, sneak: true);
                a.UseBlock(firePos, sneak: true);
                Assert.Eventually(() => Count(ItemIds.RawMeat) == 2, Pump, "zwei Fleisch hineingelegt");
                Assert.Eventually(() => server.ContainerSlotsForTest(firePos) is { } s && s[ContainerRules.InputSlot] is { Id: ItemIds.RawMeat, Count: 2 }, Pump,
                    "zwei Fleisch liegen zum Garen darin");

                // Anzünden durch Halten: ohne Halten passiert nichts, danach brennt es; der Feuerbohrer nutzt sich ab
                Hold(ItemIds.FireDrill);
                a.Ignite(firePos, true);
                Thread.Sleep(150);
                Pump();
                Assert.True(a.World.GetBlock(firePos) == BlockIds.Campfire, "ohne Halten kein Feuer");
                Ignite(firePos);
                Assert.Eventually(() => a.World.GetBlock(firePos) == BlockIds.CampfireLit, Pump, "Feuer brennt");
                Assert.Eventually(() => a.Inventory[a.Inventory.Selected].Data == 1, Pump, "Feuerbohrer abgenutzt");
                Assert.Eventually(() => server.ContainerSlotsForTest(firePos) is { } s && s[ContainerRules.OutputSlot] is { Id: ItemIds.CookedMeat, Count: 2 }, Pump,
                    "beide Stücke gegart");

                // Ausgebrannt: erst Glut, in der neues Feuerholz von selbst wieder Feuer fängt
                Assert.Eventually(() => a.World.GetBlock(firePos) == BlockIds.CampfireEmbers, Pump, "nur noch Glut", timeoutMs: 40000);
                Hold(ItemIds.Firewood);
                a.UseBlock(firePos, sneak: true);
                Assert.Eventually(() => a.World.GetBlock(firePos) == BlockIds.CampfireLit, Pump, "Feuerholz auf der Glut fängt Feuer");
                Assert.Eventually(() => a.World.GetBlock(firePos) == BlockIds.CampfireEmbers, Pump, "wieder Glut", timeoutMs: 20000);
                Assert.Eventually(() => a.World.GetBlock(firePos) == BlockIds.Campfire, Pump, "Glut erloschen: kalt", timeoutMs: 20000);

                // Kochtopf: in das Feld „Garen“, Fleisch und Geflügel je zwei darunter, anzünden: zwei Portionen Fleischeintopf
                a.UseBlock(firePos, sneak: true); // Brennstoff von außen
                a.UseBlock(firePos, sneak: true);
                a.UseBlock(firePos);
                Assert.Eventually(() => a.Container?.Kind == ContainerKind.Campfire, Pump, "Feuerstelle offen");
                a.ClickSlot(SlotArea.Container, ContainerRules.OutputSlot, 2);
                Assert.Eventually(() => Count(ItemIds.CookedMeat) == 2, Pump, "Gegartes herausgenommen");
                a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.CookingPot), 2);
                Assert.Eventually(() => a.Container!.Slots[ContainerRules.InputSlot].Id == ItemIds.CookingPot, Pump, "Kochtopf im Feuer");
                a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.RawMeat), 2);
                Assert.Eventually(() => a.Container!.Slots[Casting.ContentFirst].Id == ItemIds.RawMeat, Pump, "Fleisch im Topf");
                a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.RawPoultry), 2);
                Assert.Eventually(() => a.Container!.Slots[Casting.ContentFirst + 1] is { Id: ItemIds.RawPoultry, Count: 2 }, Pump, "Geflügel im Topf");
                Assert.Eventually(() => a.Container!.Info.Contains("Fleischeintopf"), Pump, "die Anzeige nennt die Mahlzeit");
                Hold(ItemIds.FireDrill);
                Ignite(firePos);
                Assert.Eventually(() => a.Container?.Slots[ContainerRules.OutputSlot] is { } pot && pot.Id == Cooking.PotMeal(MealKind.MeatStew)
                                        && Cooking.Servings(pot) == 2, Pump, "zwei Portionen Fleischeintopf gekocht", timeoutMs: 30000);
                Assert.True(a.Container!.Slots.Skip(Casting.ContentFirst).All(s => s.IsEmpty), "die Zutaten sind verkocht");
                a.CloseInventory();
                Hold(ItemIds.Bowl);
                a.UseBlock(firePos);
                Assert.Eventually(() => Count(Cooking.BowlMeal(MealKind.MeatStew)) == 1 && Count(ItemIds.Bowl) == 1, Pump, "eine Portion in die Schüssel geschöpft");
                a.SendChat("/satt 300");
                Assert.Eventually(() => a.Stats!.Satiety < 301, Pump, "hungrig");
                Hold(Cooking.BowlMeal(MealKind.MeatStew));
                a.Eat();
                Assert.Eventually(() => a.Stats!.Satiety > 600 && Count(ItemIds.Bowl) == 2, Pump, "gegessen, die Schüssel bleibt");

                // Brenngrube: in einem Loch (ringsum und darunter Granit) zwei rohe Schüsseln abstellen, Gras, Stöcke, Feuerholz, anzünden
                var kilnPos = feet.Offset(-3, 0, 0);
                foreach (var side in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) server.SetBlockForTest(kilnPos.Offset(side.Item1, 0, side.Item2), BlockIds.Granite);
                Assert.Eventually(() => a.World.GetBlock(kilnPos.Offset(-1, 0, 0)) == BlockIds.Granite, Pump, "Grube gegraben");
                Hold(ItemIds.RawBowl);
                a.UseBlock(kilnPos.Offset(0, -1, 0), sneak: true);
                Assert.Eventually(() => a.World.GetBlock(kilnPos) == BlockIds.GroundStorage, Pump, "Schüssel abgestellt");
                a.UseBlock(kilnPos, sneak: true);
                Assert.Eventually(() => server.ContainerSlotsForTest(kilnPos) is { } g && g.Take(4).Sum(x => x.Id == ItemIds.RawBowl ? x.Count : 0) == 2, Pump, "zwei Schüsseln");
                Hold(ItemIds.DryGrass);
                for (int i = 0; i < 5; i++) a.UseBlock(kilnPos, sneak: true);
                Assert.Eventually(() => a.World.GetBlock(kilnPos) == BlockIds.KilnGrass
                                        && server.ContainerSlotsForTest(kilnPos)?[ContainerRules.KilnGrassSlot].Count == FireRules.KilnGrass, Pump, "zehn Trockengras");
                Hold(ItemIds.Stick);
                for (int i = 0; i < 2; i++) a.UseBlock(kilnPos, sneak: true);
                Assert.Eventually(() => a.World.GetBlock(kilnPos) == BlockIds.KilnSticks, Pump, "acht Stöcke");
                Hold(ItemIds.Firewood);
                for (int i = 0; i < 4; i++) a.UseBlock(kilnPos, sneak: true);
                Assert.Eventually(() => a.World.GetBlock(kilnPos) == BlockIds.PitKiln, Pump, "vier Feuerholz: bereit zum Anzünden");
                // Eine offene Seite: zündet nicht
                server.SetBlockForTest(kilnPos.Offset(0, 0, 1), BlockIds.Air);
                Hold(ItemIds.FireDrill);
                Ignite(kilnPos);
                Thread.Sleep(200);
                Pump();
                Assert.True(a.World.GetBlock(kilnPos) == BlockIds.PitKiln, "offene Grube zündet nicht");
                server.SetBlockForTest(kilnPos.Offset(0, 0, 1), BlockIds.Granite);
                Ignite(kilnPos);
                Assert.Eventually(() => a.World.GetBlock(kilnPos) == BlockIds.PitKilnLit, Pump, "Brenngrube brennt");
                server.SetProgressForTest(kilnPos, 0.999);
                Assert.Eventually(() => a.World.GetBlock(kilnPos) == BlockIds.GroundStorage
                                        && server.ContainerSlotsForTest(kilnPos) is { } g && g.Sum(x => x.Id == ItemIds.Bowl ? x.Count : 0) == 2
                                        && g.All(x => x.Id is 0 or ItemIds.Bowl), Pump, "nur die gebrannten Schüsseln stehen da");
                a.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => a.Inventory[i].IsEmpty));
                Pump();
                a.UseBlock(kilnPos);
                a.UseBlock(kilnPos);
                Assert.Eventually(() => Count(ItemIds.Bowl) == 4 && a.World.GetBlock(kilnPos) == BlockIds.Air, Pump, "Schüsseln aufgenommen");

                // Feuerholz stapeln: acht Scheite sind zwei Stufen (der Meiler steht in CharringTests)
                var pile = feet.Offset(0, 0, 3);
                Hold(ItemIds.Firewood);
                a.UseBlock(pile.Offset(0, -1, 0), sneak: true);
                Assert.Eventually(() => a.World.GetBlock(pile) == BlockIds.FirewoodPile1, Pump, "Feuerholzstapel, erste Stufe");
                for (int i = 0; i < 3; i++) a.UseBlock(pile, sneak: true);
                Assert.Eventually(() => server.ContainerSlotsForTest(pile)?[0].Count == 8, Pump, "acht Scheite gestapelt");
                Assert.Eventually(() => Piles.Stage(a.World.GetBlock(pile)) == 2, Pump, "acht Scheite sind zwei Stufen");

                // Vorratsgefäß: Beeren hinein, nach dem Neustart noch da.
                vesselPos = feet.Offset(3, 0, 3);
                a.SendChat("/gib vessel");
                a.SendChat("/gib berries 5");
                Assert.Eventually(() => Count(BlockIds.Vessel) == 1 && Count(ItemIds.Berries) == 5, Pump, "Gefäß und Beeren");
                Assert.True(SlotOf(BlockIds.Vessel) < Inventory.HotbarSize, "Gefäß in der Schnellleiste");
                Hold(BlockIds.Vessel);
                a.RequestPlace(vesselPos);
                Assert.Eventually(() => a.World.GetBlock(vesselPos) == BlockIds.Vessel, Pump, "Gefäß steht");
                a.UseBlock(vesselPos);
                Assert.Eventually(() => a.Container?.Kind == ContainerKind.Vessel, Pump, "Gefäß offen");
                a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Berries), 2);
                Assert.Eventually(() => a.Container!.Slots[0].Id == ItemIds.Berries && Count(ItemIds.Berries) == 0, Pump, "Beeren im Gefäß");
                a.CloseInventory();
                Thread.Sleep(100);
            }

            using (var server = new GameServer(Options()))
            {
                server.Start();
                server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(vesselPos.Chunk), Pump, "Chunk");
                a.UseBlock(vesselPos);
                Assert.Eventually(() => a.Container is { } c && c.Slots[0].Id == ItemIds.Berries && c.Slots[0].Count == 5, Pump, "Beeren nach dem Neustart noch im Gefäß");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void ClayLiesAtShores()
    {
        var gen = new Selfcraft.Core.Gen.TerrainGenerator(4711);
        const int sea = WorldConstants.SeaLevel, n = WorldConstants.ChunkSize;

        // Ein Ufer suchen und die Chunks drumherum erzeugen.
        (int X, int Z)? shore = null;
        for (int r = 0; r < 4000 && shore is null; r += 32)
        for (int a = 0; a < 32 && shore is null; a++)
        {
            int x = WorldConstants.WorldCenter + (int)(System.Math.Cos(a * System.Math.PI / 16) * r);
            int z = WorldConstants.WorldCenter + (int)(System.Math.Sin(a * System.Math.PI / 16) * r);
            int h = gen.SurfaceHeight(x, z);
            if (h >= sea - 3 && h <= sea) shore = (x, z);
        }
        Assert.True(shore is not null, "ein Ufer gefunden");
        int clay = 0;
        int cx0 = shore!.Value.X / n, cz0 = shore.Value.Z / n, cy = sea / n;
        for (int cz = cz0 - 3; cz <= cz0 + 3; cz++)
        for (int cx = cx0 - 3; cx <= cx0 + 3; cx++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
            for (int ly = 0; ly < n; ly++)
            for (int lz = 0; lz < n; lz++)
            for (int lx = 0; lx < n; lx++)
                if (chunk.Get(lx, ly, lz) == BlockIds.Clay) clay++;
        }
        Assert.True(clay > 20, $"Ton am Ufer bei {shore} ({clay} Blöcke)");
    }

    /// <summary>Plätze nahe den Füßen, an denen man etwas auf festen Boden stellen kann.</summary>
    private static IEnumerable<BlockPos> FreeSpots(ChunkMap world, BlockPos feet)
    {
        for (int r = 2; r <= 3; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != r || (dx + dz) % 2 != 0) continue;
            for (int dy = -2; dy <= 2; dy++)
            {
                var p = feet.Offset(dx, dy, dz);
                if (world.GetBlock(p) == BlockIds.Air && BlockRegistry.IsOpaque(world.GetBlock(p.Offset(0, -1, 0))))
                {
                    yield return p;
                    break;
                }
            }
        }
    }
}
