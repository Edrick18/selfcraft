using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket „Reiten und Fallen“: die Fallen für Landtiere.</summary>
public static class RidingTests
{
    private const ushort Carrot = ItemIds.Carrot;

    private static ushort Empty(TrapKind trap) => Traps.EmptyOf(trap);

    // ---------------- Regeln ----------------

    [Test]
    public static void TrapsFollowTheChancesOfTheModel()
    {
        Assert.Equal(2, Traps.PreyOf(EntityKind.Chicken, 0, Chickens.Chick), "Küken");
        Assert.Equal(1, Traps.PreyOf(EntityKind.Chicken, 0, Chickens.Rooster), "Hahn");
        Assert.Equal(3, Traps.PreyOf(EntityKind.Hare, 0, 0), "Hase");
        Assert.Equal(4, Traps.PreyOf(EntityKind.Goat, 0, Livestock.Baby), "Zicklein");
        Assert.Equal(Traps.FawnOfRed, Traps.PreyOf(EntityKind.Deer, Breeds.RedDeer, Livestock.BabyFemale), "Hirschkalb");
        Assert.Equal(-1, Traps.PreyOf(EntityKind.Deer, Breeds.RedDeer, Livestock.Female), "Hirschkuh");
        Assert.Equal(-1, Traps.PreyOf(EntityKind.Deer, Breeds.Moose, Livestock.Baby), "Elchkalb");
        Assert.Equal((0.8, 0.0), Traps.Chances(EntityKind.Chicken, 0, Chickens.Chick, TrapKind.Basket)!.Value, "Küken im Korb");
        Assert.Equal((0.4, 0.0), Traps.Chances(EntityKind.Deer, Breeds.RedDeer, Livestock.Baby, TrapKind.Crate)!.Value, "Hirschkalb in der Kiste");
        Assert.Equal((0.0, 0.5), Traps.Chances(EntityKind.Sheep, 0, Livestock.Female, TrapKind.Basket)!.Value, "Schaf zerlegt den Korb");
        Assert.Equal((0.0, 0.0), Traps.Chances(EntityKind.Deer, Breeds.Moose, Livestock.Baby, TrapKind.Basket)!.Value, "Elchkalb frisst nur");
        Assert.True(Traps.Chances(EntityKind.Deer, Breeds.RedDeer, Livestock.Female, TrapKind.Crate) is { Catch: 0 }, "Ausgewachsene fängt man nicht");

        Assert.True(Traps.IsBait(TrapKind.Basket, ItemIds.Wheat) && !Traps.IsBait(TrapKind.Crate, ItemIds.Wheat), "Körner nur im Korb");
        Assert.True(Traps.IsBait(TrapKind.Crate, Carrot) && !Traps.IsBait(TrapKind.Crate, ItemIds.Parsnip), "Pastinake frisst keiner");
        Assert.True(Traps.Eats(EntityKind.Hare, Carrot) && !Traps.Eats(EntityKind.Hare, ItemIds.Wheat), "Hasen nur Gemüse");

        foreach (var (trap, state) in Traps.All)
        {
            ushort block = Traps.Block(trap, state);
            Assert.True(BlockRegistry.Exists(block) && ItemRegistry.Exists(block), $"{Traps.Name(trap, state)} steht in der Liste");
            Assert.True(Selfcraft.Core.Meshing.Models.Block(block) is { Count: > 0 }, $"{Traps.Name(trap, state)} hat eine Form");
        }
        Assert.Equal(1, ItemRegistry.MaxStack(Traps.FullOf(TrapKind.Crate, Traps.FawnOfRed)), "volle Fallen stapeln sich nicht");
    }

    [Test]
    public static void TrapsAreMadeFromABasketAndFromPlanksWithBronzeNails()
    {
        var recipes = Traps.Recipes(10200).ToList();
        var basket = recipes[0];
        Assert.True(basket.Inputs.Contains(BlockIds.ReedBasket) && basket.Inputs.Contains(ItemIds.Stick), "Korbfalle aus Standkorb und Stock");
        var crates = recipes.Skip(1).ToList();
        Assert.Equal(3, crates.Count, "Bronze, Eisen, Stahl");
        Assert.True(crates.All(r => r.Output.Id == Empty(TrapKind.Crate) && !r.Inputs.Contains(Nails.Of(Metal.Copper))), "kein Kupfer");
        Assert.True(crates.All(r => r.Inputs.Zip(r.Amounts!, (id, n) => (id, n)).Where(x => x.id == Recipes.AnyBoard).Sum(x => x.n) == 20), "zwanzig Bretter");
        Assert.True(crates.All(r => r.Inputs.Zip(r.Amounts!, (id, n) => (id, n)).Where(x => Nails.Is(x.id)).Sum(x => x.n) == 4), "vier Sätze Nägel");
    }

    // ---------------- Auf dem Server ----------------

    private static BlockPos Set(BagServerTests.Game game, int dx, int dz, ushort block)
    {
        var at = game.Feet.Offset(dx, 0, dz);
        game.Server.SetBlocks((at, block));
        game.Wait(() => game.Block(at) == block, "gesetzt");
        return at;
    }

    private static void Hold(BagServerTests.Game game, int slot, ItemStack stack)
    {
        game.A.SelectSlot(slot);
        game.Set(slot, stack);
    }

    private static IEnumerable<ItemStack> Stacks(BagServerTests.Game game) => Enumerable.Range(0, game.A.Inventory.Size).Select(i => game.A.Inventory[i]);

    private static int Calf(BagServerTests.Game game, int dx, int dz) =>
        game.Server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Baby, game.Feet.Offset(dx, 0, dz).Center, breed: Breeds.RedDeer);

    [Test]
    public static void AFawnCaughtInACrateIsCarriedHomeAndSetFree()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var trap = Set(game, 3, 0, Empty(TrapKind.Crate));
        Hold(game, 0, new ItemStack(ItemIds.Wheat, 3));
        game.A.UseBlock(trap);
        game.Idle();
        Assert.Equal(Empty(TrapKind.Crate), game.Block(trap), "Körner halten nicht");
        Hold(game, 0, new ItemStack(Carrot, 3));
        game.A.UseBlock(trap);
        game.Wait(() => game.Block(trap) == Traps.Block(TrapKind.Crate, Traps.Baited) && game.A.Inventory[0].Count == 2, "beködert");
        Assert.True(server.SnareForTest(trap) is { Bait: Carrot, Prisoner: 0 }, "die Möhre liegt drin");

        int calf = Calf(game, 4, 1);
        server.CatchForTest(trap, calf);
        game.Wait(() => game.Block(trap) == Traps.FullOf(TrapKind.Crate, Traps.FawnOfRed), "zu");
        Assert.True(server.AnimalForTest(calf) is null, "das Kalb ist aus der Welt");
        int number = server.SnareForTest(trap)!.Value.Prisoner;
        Assert.True(server.PrisonerForTest(number) is { Kind: EntityKind.Deer, Variant: Livestock.Baby, Breed: Breeds.RedDeer }, "und steckt in der Falle");

        // mit leerer Hand aufnehmen: die volle Falle mit ihrer Nummer
        Hold(game, 1, ItemStack.Empty);
        game.A.UseBlock(trap);
        game.Wait(() => game.Block(trap) == BlockIds.Air && Stacks(game).Any(x => Traps.IsFull(x.Id) && x.Extra == number), "getragen");

        // freilassen: zurück in die Welt, die leere Falle bleibt
        int slot = Enumerable.Range(0, Inventory.HotbarSize).First(i => Traps.IsFull(game.A.Inventory[i].Id));
        game.A.SelectSlot(slot);
        game.A.SendContent(new ReleaseTrapMsg(game.Feet.Offset(-3, 0, 0)));
        game.Wait(() => game.A.Inventory[slot].Id == Empty(TrapKind.Crate), "leere Falle in der Hand");
        var deer = server.AnimalsOfKindForTest(EntityKind.Deer);
        Assert.Equal(1, deer.Length, "genau ein Kalb");
        Assert.True(server.AnimalForTest(deer[0]) is { Variant: Livestock.Baby, Tame: false }, "so wild wie zuvor");
        Assert.True(server.PrisonerForTest(number) is null, "die Falle ist leer");
    }

    [Test]
    public static void AnAnimalComesToTheBaitByItself()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var trap = Set(game, 0, -4, Traps.Block(TrapKind.Basket, Traps.Baited));
        server.BaitForTest(trap, ItemIds.Wheat);
        server.RunCommand($"/tp {game.Feet.X} {game.Feet.Y} {game.Feet.Z + 20} Anna"); // wer danebensteht, verjagt die Tiere
        game.Wait(() => server.PositionForTest("Anna") is { } at && at.Z > game.Feet.Z + 15, "Anna ist weit weg");
        server.SpawnChickenForTest(game.Feet.Offset(2, 0, -3).Center, Chickens.Chick);
        game.Wait(() =>
        {
            if (server.SnareForTest(trap) is null or { Bait: 0, Prisoner: 0 }) // gefressen, ohne gefangen zu sein: nachlegen
            {
                server.SetBlocks((trap, Traps.Block(TrapKind.Basket, Traps.Baited)));
                server.BaitForTest(trap, ItemIds.Wheat);
            }
            return game.Block(trap) == Traps.FullOf(TrapKind.Basket, 2);
        }, "das Küken geht in den Korb", 60000);
        Assert.True(server.SnareForTest(trap) is { Prisoner: > 0 }, "das Küken sitzt darin");
    }

    /// <summary>Die Falle hat einen Körper: Auch ein großes Tier muss von außen an den Köder kommen.</summary>
    [Test]
    public static void ABigAnimalReachesTheBaitFromOutsideTheTrap()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var trap = Set(game, 0, -4, Traps.Block(TrapKind.Crate, Traps.Baited));
        server.BaitForTest(trap, ItemIds.RawMeat);
        server.RunCommand($"/tp {game.Feet.X} {game.Feet.Y} {game.Feet.Z + 20} Anna");
        game.Wait(() => server.PositionForTest("Anna") is { } at && at.Z > game.Feet.Z + 15, "Anna ist weit weg");
        server.SpawnAnimalForTest(EntityKind.Bear, Livestock.Female, game.Feet.Offset(3, 0, -4).Center);
        game.Wait(() => server.SnareForTest(trap) is null or { Bait: 0 }, "der Bär frisst den Köder", 60000);
    }

    [Test]
    public static void AnAdultOnlySmashesTheTrap()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var trap = Set(game, 3, 0, Empty(TrapKind.Basket));
        Hold(game, 0, new ItemStack(Carrot, 20));
        int ewe = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, game.Feet.Offset(4, 0, 0).Center);
        for (int i = 0; i < 40 && game.Block(trap) != Traps.Block(TrapKind.Basket, Traps.Broken); i++) // zerlegt zu 50 %
        {
            server.SetBlocks((trap, Empty(TrapKind.Basket)));
            game.A.UseBlock(trap);
            game.Wait(() => server.SnareForTest(trap) is { Bait: Carrot }, "beködert");
            server.SpringForTest(trap, ewe);
            game.Idle(60);
        }
        game.Wait(() => game.Block(trap) == Traps.Block(TrapKind.Basket, Traps.Broken), "zerlegt");
        Assert.True(server.AnimalForTest(ewe) is not null, "das Schaf ist frei");
        server.SetBlocks((trap, BlockIds.Air));
        game.Wait(() => game.A.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.ReedStalk), "Schilfhalme fallen heraus");
    }

    [Test]
    public static void RemovedTrapsGiveBackBaitAndAnimal()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var trap = Set(game, 3, 0, Empty(TrapKind.Crate));
        Hold(game, 0, new ItemStack(Carrot, 1));
        game.A.UseBlock(trap);
        game.Wait(() => server.SnareForTest(trap) is { Bait: Carrot }, "beködert");
        server.SetBlocks((trap, BlockIds.Air));
        game.Wait(() => server.SnareForTest(trap) is null, "vergessen");
        game.Wait(() => game.A.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == Carrot) || Stacks(game).Any(x => x.Id == Carrot), "der Köder fällt heraus");

        server.SetBlocks((trap, Empty(TrapKind.Crate)));
        game.Wait(() => game.Block(trap) == Empty(TrapKind.Crate), "neu gestellt");
        server.CatchForTest(trap, Calf(game, -3, 0));
        game.Wait(() => Traps.IsFull(game.Block(trap)), "zu");
        server.SetBlocks((trap, BlockIds.Air));
        game.Wait(() => server.AnimalsOfKindForTest(EntityKind.Deer).Length == 1, "zerschlagen: das Kalb ist frei");
    }

    [Test]
    public static void AnAnimalLeftTooLongDiesInTheTrap()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var trap = Set(game, 3, 0, Empty(TrapKind.Basket));
        int hen = server.SpawnChickenForTest(game.Feet.Offset(4, 0, 0).Center, Chickens.Hen);
        server.CatchForTest(trap, hen);
        game.Wait(() => Traps.IsFull(game.Block(trap)), "zu");
        int number = server.SnareForTest(trap)!.Value.Prisoner;
        server.AgePrisonerForTest(number, Traps.LiveHours + 1);
        Hold(game, 0, ItemStack.Empty);
        game.A.UseBlock(trap, sneak: true);
        game.Wait(() => game.Block(trap) == Empty(TrapKind.Basket), "geöffnet");
        Assert.Equal(0, server.AnimalsOfKindForTest(EntityKind.Chicken).Length, "sie ist tot");
        Assert.True(server.RemainsCount(EntityKind.Carcass) == 1, "ein Kadaver bleibt");
    }

    [Test]
    public static void AFullTrapCanBeSetDownAndKeepsItsAnimal()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var trap = Set(game, 3, 0, Empty(TrapKind.Crate));
        server.CatchForTest(trap, Calf(game, 4, 0));
        game.Wait(() => Traps.IsFull(game.Block(trap)), "zu");
        int number = server.SnareForTest(trap)!.Value.Prisoner;
        Hold(game, 0, ItemStack.Empty);
        game.A.UseBlock(trap);
        game.Wait(() => Traps.IsFull(game.A.Inventory[0].Id), "getragen");
        game.A.SelectSlot(0);
        var at = game.Feet.Offset(-3, 0, 0);
        game.A.SendContent(new PlaceTrapMsg(at, 0));
        game.Wait(() => Traps.IsFull(game.Block(at)) && game.A.Inventory[0].IsEmpty, "abgestellt");
        Assert.True(server.SnareForTest(at) is { } snare && snare.Prisoner == number, "mit demselben Tier");
        Assert.Equal(0, server.AnimalsOfKindForTest(EntityKind.Deer).Length, "es sitzt noch darin");
    }

    [Test]
    public static void PrisonersSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos trap;
            int number;
            using (var game = new BagServerTests.Game(dir))
            {
                trap = Set(game, 3, 0, Empty(TrapKind.Crate));
                game.Server.CatchForTest(trap, Calf(game, 4, 0));
                game.Wait(() => Traps.IsFull(game.Block(trap)), "zu");
                number = game.Server.SnareForTest(trap)!.Value.Prisoner;
            }
            using (var again = new BagServerTests.Game(dir))
            {
                again.Wait(() => again.Server.SnareForTest(trap) is { } s && s.Prisoner == number, "die Falle steht noch");
                Assert.True(again.Server.PrisonerForTest(number) is { Kind: EntityKind.Deer, Variant: Livestock.Baby, Breed: Breeds.RedDeer }, "mit demselben Kalb");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Zähmen und Reiten ----------------

    private static int Deer(BagServerTests.Game game, int dx, int dz) =>
        game.Server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Female, game.Feet.Offset(dx, 0, dz).Center);

    /// <summary>Das Kalb des Reittiers.</summary>
    private static int WapitiCalf(BagServerTests.Game game, int dx, int dz) =>
        game.Server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Baby, game.Feet.Offset(dx, 0, dz).Center);

    /// <summary>Eine lange, freie Bahn nach Norden.</summary>
    private static void Track(BagServerTests.Game game, int length = 28)
    {
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -length; dz < -6; dz++)
        for (int dx = -6; dx <= 6; dx++)
        {
            blocks.Add((game.Feet.Offset(dx, -1, dz), BlockIds.Planks));
            for (int dy = 0; dy <= 4; dy++) blocks.Add((game.Feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        game.Wait(() => blocks.All(b => game.A.World.HasChunk(b.Item1.Chunk)), "Chunks der Bahn");
        game.Server.SetBlocks([.. blocks]);
        game.Wait(() => blocks.All(b => game.Block(b.Item1) == b.Item2), "Bahn steht");
    }

    /// <summary>So lange reiten, wie das Spiel es je Bild täte.</summary>
    private static void Ride(BagServerTests.Game game, MountInput input, int ms)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double last = 0;
        while (clock.ElapsedMilliseconds < ms)
        {
            game.Pump();
            Thread.Sleep(10);
            double now = clock.Elapsed.TotalSeconds;
            game.A.Ride(input, now - last);
            last = now;
        }
    }

    private static void Mount(BagServerTests.Game game, int deer)
    {
        Hold(game, 8, ItemStack.Empty);
        game.A.UseMount(deer, false);
        game.Wait(() => game.A.MountId == deer, "aufgesessen");
    }

    /// <summary>Zu dem Tier, das mit einem davongelaufen ist.</summary>
    private static void Back(BagServerTests.Game game, int deer)
    {
        game.Idle(300);
        var near = game.Server.AnimalPositionForTest(deer)!.Value;
        game.Server.RunCommand($"/tp {(int)System.Math.Floor(near.X)} {(int)System.Math.Floor(near.Y)} {(int)System.Math.Floor(near.Z) + 2} Anna");
        game.Wait(() => game.Server.PositionForTest("Anna") is { } p && (p - game.Server.AnimalPositionForTest(deer)!.Value).Length < 4, "wieder beim Tier");
    }

    [Test]
    public static void TackIsMadeFromLeatherAndNails()
    {
        var recipes = Tacks.Recipes(10220).Take(3).ToList(); // Sattel, Zaum, Taschen; der Rest steht in RidingExtrasTests
        Assert.Equal(3, recipes.Count, "eines je Teil");
        Assert.True(recipes.All(r => Nails.All.All(nails => r.Inputs.Select((_, i) => i).Where(i => Nails.Is(r.Inputs[i])).All(i => r.Takes(i, nails)))), "Nägel aus jedem Metall");
        foreach (var (item, leather, nails) in new[] { (Tacks.Saddle, 19, 2), (Tacks.Bridle, 7, 2), (Tacks.Saddlebags, 23, 4) })
            Assert.True(recipes.Where(r => r.Output.Id == item).All(r => r.Inputs.Zip(r.Amounts!, (id, n) => (id, n)).Where(x => x.id == ItemIds.Leather).Sum(x => x.n) == leather
                && r.Inputs.Zip(r.Amounts!, (id, n) => (id, n)).Where(x => Nails.Is(x.id)).Sum(x => x.n) == nails), $"{ItemRegistry.Get(item).Name}: {leather} Leder, {nails} Nägel");
        foreach (var item in new[] { Tacks.Saddle, Tacks.Bridle, Tacks.Saddlebags })
        {
            Assert.True(ItemRegistry.Exists(item) && ItemRegistry.MaxStack(item) == 1, "ein Stück je Platz");
            Assert.True(Selfcraft.Core.Meshing.Models.ItemForm(item) is { Count: > 5 }, "mit Form");
        }
    }

    [Test]
    public static void ACalfFedTwelveTimesGrowsUpAndStaysTame()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        int calf = WapitiCalf(game, 3, 0);
        server.FeedCalfForTest(calf, Mounts.TamePortions - 1);
        Assert.True(server.AnimalForTest(calf) is { Variant: Livestock.Baby, Tame: true }, "nach elf Portionen noch ein Kalb");
        Assert.True(server.MountForTest(calf) is null, "noch kein Reittier");
        var at = server.AnimalPositionForTest(calf)!.Value;
        server.DropItemForTest(at + new Vec3d(0.6, 0.2, 0), new ItemStack(Carrot, 1));
        game.Wait(() => server.MountForTest(calf) is not null, "die zwölfte holt es sich selbst", 30000);
        Assert.True(server.AnimalForTest(calf) is { Variant: Livestock.Female or Livestock.Male }, "ausgewachsen");
        Assert.True(server.MountForTest(calf) is { Tack: Tack.None, Breaks: 0, Needed: >= 15 and <= 25 }, "halb zahm, noch nicht eingeritten");
    }

    [Test]
    public static void TackGoesOnByHandAndComesOffInTheWindow()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        int wild = Deer(game, 2, 1);
        Hold(game, 0, new ItemStack(Tacks.Saddle, 1));
        game.A.UseMount(wild, false);
        game.Idle();
        Assert.True(server.MountForTest(wild) is null && game.A.Inventory[0].Id == Tacks.Saddle, "ein wildes Tier nimmt keinen Sattel");

        int deer = Deer(game, 2, -1);
        server.MakeMountForTest(deer, Tack.None);
        Hold(game, 1, new ItemStack(Tacks.Saddlebags, 1));
        game.A.UseMount(deer, false);
        game.Idle();
        Assert.True(server.MountForTest(deer)!.Value.Tack == Tack.None && game.A.Inventory[1].Id == Tacks.Saddlebags, "Taschen brauchen den Sattel");
        game.A.SelectSlot(0);
        game.A.UseMount(deer, false);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == Tack.Saddle && game.A.Inventory[0].IsEmpty, "gesattelt");
        game.A.SelectSlot(1);
        game.A.UseMount(deer, false);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == (Tack.Saddle | Tack.Bags), "mit Taschen");
        Hold(game, 2, new ItemStack(Tacks.Bridle, 1));
        game.A.UseMount(deer, false);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == (Tack.Saddle | Tack.Bags | Tack.Bridle), "gezäumt");
        game.Wait(() => game.A.MountStates.TryGetValue(deer, out var seen) && seen.Tack == (Tack.Saddle | Tack.Bags | Tack.Bridle), "das Spiel weiß es");

        Hold(game, 3, ItemStack.Empty);
        game.A.UseMount(deer, true);
        game.Wait(() => game.A.Container is { Kind: ContainerKind.SaddleBags } c && c.Slots.Length == Mounts.Slots, "Fenster offen");
        game.Set(4, new ItemStack(Carrot, 20));
        game.A.ClickSlot(SlotArea.Inventory, 4, 2); // Umschalt: in die Taschen
        game.Wait(() => game.A.Container!.Slots[Mounts.FirstLoad] is { Id: Carrot, Count: 20 }, "Möhren in der Tasche");
        game.A.ClickSlot(SlotArea.Container, Mounts.BagsSlot, 2);
        game.A.ClickSlot(SlotArea.Container, Mounts.SaddleSlot, 2);
        game.Idle();
        Assert.True(server.MountForTest(deer)!.Value.Tack == (Tack.Saddle | Tack.Bags | Tack.Bridle), "beladene Taschen und der Sattel darunter bleiben");
        game.A.ContainerAction(SlotArea.Container, ContainerAction.TakeAll);
        game.Wait(() => game.A.Container!.Slots[Mounts.FirstLoad].IsEmpty, "Ladung geholt");
        Assert.True(server.MountForTest(deer)!.Value.Tack == (Tack.Saddle | Tack.Bags | Tack.Bridle), "„Alles nehmen“ lässt das Sattelzeug dran");
        game.A.ClickSlot(SlotArea.Container, Mounts.BagsSlot, 2);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == (Tack.Saddle | Tack.Bridle), "leere Taschen ab");
        game.A.ClickSlot(SlotArea.Container, Mounts.SaddleSlot, 2);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == Tack.Bridle && Stacks(game).Any(x => x.Id == Tacks.Saddle), "Sattel ab");
        game.Set(5, new ItemStack(Carrot, 3));
        game.A.ClickSlot(SlotArea.Inventory, 5, 2);
        game.Idle();
        Assert.True(game.A.Container!.Slots.Skip(Mounts.FirstLoad).All(x => x.IsEmpty), "ohne Taschen keine Ladung");
    }

    [Test]
    public static void AHalfTameDeerThrowsItsRiderUntilItIsUsedToHim()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        int deer = Deer(game, 2, 0);
        server.MakeMountForTest(deer, Tack.Saddle);
        Hold(game, 8, ItemStack.Empty);
        game.A.UseMount(deer, false);
        game.Idle();
        Assert.Equal(0, game.A.MountId, "ohne Zaumzeug kein Reiten");
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle);
        Mount(game, deer);
        Assert.True(game.A.MountWild, "es geht mit ihm durch");
        game.Wait(() => game.A.MountId == 0, "abgeworfen", 20000);
        Assert.Equal(1, server.MountForTest(deer)!.Value.Breaks, "ein Tag geübt");
        Back(game, deer);
        Mount(game, deer);
        game.Wait(() => game.A.MountId == 0, "wieder abgeworfen", 20000);
        Assert.Equal(1, server.MountForTest(deer)!.Value.Breaks, "am selben Tag lernt es nichts mehr");

        server.AlmostTameForTest(deer);
        Back(game, deer);
        Mount(game, deer);
        game.Wait(() => (server.MountForTest(deer)!.Value.Tack & Tack.Tamed) != 0, "zahm", 20000);
        game.Wait(() => !game.A.MountWild && game.A.MountId == deer, "und er bleibt oben");
    }

    [Test]
    public static void ATameDeerGallopsStepsUpAndLetsItsRiderOff()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        game.B = game.Join("Bea");
        game.Wait(() => server.PositionForTest("Bea") is not null, "Bea ist da");
        Track(game, 30);
        int deer = Deer(game, 0, -2);
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Tamed);
        Mount(game, deer);
        Assert.True(!game.A.MountWild, "zahm");
        game.Wait(() => game.B!.MountStates.TryGetValue(deer, out var seen) && seen.Rider == game.A.PlayerId, "Bea sieht Anna im Sattel");
        game.A.MountBody.Yaw = 0;
        Ride(game, new MountInput(1, 0, true, false), 1200);
        double from = game.A.MountBody.Position.Z;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Ride(game, new MountInput(1, 0, true, false), 700);
        double speed = (from - game.A.MountBody.Position.Z) / clock.Elapsed.TotalSeconds;
        Assert.True(speed > 9.5 && speed < 11.2, $"Galopp {speed:0.0} Blöcke je Sekunde");
        game.Wait(() => System.Math.Abs(server.AnimalPositionForTest(deer)!.Value.Z - game.A.MountBody.Position.Z) < 1, "der Server folgt");
        game.Wait(() => server.PositionForTest("Anna") is { } p && System.Math.Abs(p.Z - game.A.MountBody.Position.Z) < 1.5, "der Reiter mit ihm");
        game.Wait(() => game.B!.Entities.TryGetValue(deer, out var e) && System.Math.Abs(e.Position.Z - game.A.MountBody.Position.Z) < 1.5, "Bea sieht es ankommen");

        // anhalten, dann eine Stufe: im Trab hinauf
        Ride(game, new MountInput(0, 0, false, false), 900);
        var here = game.A.MountBody.Position.ToBlockPos();
        var steps = new List<(BlockPos, ushort)>();
        for (int dx = -3; dx <= 3; dx++)
        for (int dz = 3; dz <= 6; dz++) steps.Add((here.Offset(dx, 0, -dz), BlockIds.Planks));
        server.SetBlocks([.. steps]);
        game.Wait(() => steps.All(b => game.Block(b.Item1) == b.Item2), "Stufe steht");
        Ride(game, new MountInput(1, 0, false, false), 800);
        Assert.True(game.A.MountBody.Position.Y > here.Y + 0.9, "eine Stufe nimmt es im Gang");

        game.A.LeaveMount();
        game.Wait(() => game.A.MountId == 0, "abgestiegen");
        game.Wait(() => game.B!.MountStates[deer].Rider == 0, "Bea sieht den leeren Sattel");
        game.Wait(() => server.PositionForTest("Anna") is { } p && (p - server.AnimalPositionForTest(deer)!.Value).Length is > 0.6 and < 3, "steht neben dem Tier");
        var stays = server.AnimalPositionForTest(deer)!.Value;
        game.Idle(1500);
        Assert.True((server.AnimalPositionForTest(deer)!.Value - stays).Length < 0.3, "gesattelt wartet es");
    }

    [Test]
    public static void ADeadMountLeavesItsTackAndLoadAndMountsSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            int breaks;
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                int deer = Deer(game, 2, 0);
                server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Tamed);
                breaks = server.MountForTest(deer)!.Value.Needed;
                // ein Rothirsch, gezähmt bevor der Wapiti kam
                server.MakeMountForTest(server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Female, game.Feet.Offset(-3, 0, 0).Center, breed: Breeds.RedDeer), Tack.Saddle | Tack.Tamed);
                server.SaveForTest();
            }
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                game.Wait(() => server.AnimalsOfKindForTest(EntityKind.Wapiti).Length == 1 && server.AnimalsOfKindForTest(EntityKind.Deer).Length == 1, "beide sind wieder da");
                Assert.True(server.MountForTest(server.AnimalsOfKindForTest(EntityKind.Deer)[0]) is { Tack: Tack.Saddle | Tack.Tamed }, "der alte Rothirsch bleibt Reittier");
                int deer = server.AnimalsOfKindForTest(EntityKind.Wapiti)[0];
                Assert.True(server.MountForTest(deer) is { Tack: Tack.Saddle | Tack.Bridle | Tack.Tamed } kept && kept.Needed == breaks, "mit Sattel, Zaum und zahm");
                server.KillForTest(deer);
                game.Wait(() => server.AnimalsOfKindForTest(EntityKind.Wapiti).Length == 0, "tot");
                var lying = server.LooseStacksForTest();
                Assert.True(lying.Any(x => x.Id == Tacks.Saddle) && lying.Any(x => x.Id == Tacks.Bridle), "Sattel und Zaum liegen da");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
