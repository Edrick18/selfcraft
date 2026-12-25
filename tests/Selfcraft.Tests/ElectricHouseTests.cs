using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Strom im Haus: Türantrieb, Funkbrett, Klänge und was Lexikon und Anzeige dazu sagen.</summary>
public static class ElectricHouseTests
{
    // ---------------- Aufbau ----------------

    /// <summary>Welt mit einem Spieler, ein Steinboden in der Luft und ein Akku für den Strom.</summary>
    private sealed class House : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly BlockPos O;
        public readonly List<ClientEvent.SoundPlayed> Heard = new();

        public House()
        {
            Server = new GameServer(MechanicsTests.Options(_dir));
            Server.Start();
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            O = MechanicsTests.Area(A, Pump);
            var floor = new List<(BlockPos, ushort)>();
            for (int x = -4; x <= 5; x++)
            for (int z = -8; z <= 12; z++)
                floor.Add((O.Offset(x, -1, z), BlockIds.Stone));
            Server.SetBlocks([.. floor]);
        }

        public void Pump() => A.Poll(e => { if (e is ClientEvent.SoundPlayed s) Heard.Add(s); });

        public ushort this[BlockPos p] => A.World.GetBlock(p);

        /// <summary>Stellt den Spieler auf den Boden, <paramref name="z"/> Blöcke südlich der Tür (oder des Bretts).</summary>
        public void Stand(double z, double x = 0.5) => A.SendMove(new Vec3d(O.X + x, O.Y, O.Z + z), 0, 0);

        public void Wait(double seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(20); }
        }

        /// <summary>Bleibt es eine Weile dabei?</summary>
        public void Stays(Func<bool> what, string message, double seconds = 2.2)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until)
            {
                Pump();
                Assert.True(what(), message);
                Thread.Sleep(20);
            }
        }

        public void Soon(Func<bool> what, string message, int ms = 6000) => Assert.Eventually(what, Pump, message, ms);

        public void Dispose()
        {
            A.Dispose();
            Server.Dispose();
            MechanicsTests.Cleanup(_dir);
        }
    }

    private static (BlockPos, ushort)[] Door(BlockPos p, bool open = false) =>
        [(p, Doors.Make(BlockIds.WoodDoor, 0, open, false)), (p.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 0, open, true))];

    /// <summary>
    /// Tür bei O mit Sturz, darüber (südlich am Sturz) der Türantrieb, daneben ein Akku. Der Spieler steht weit weg.
    /// </summary>
    private static (BlockPos Drive, BlockPos Battery) DoorWithDrive(House h, double charge)
    {
        BlockPos lintel = h.O.Offset(0, 2, 0), drive = h.O.Offset(0, 2, 1), battery = h.O.Offset(1, 2, 1);
        h.Stand(9);
        h.Server.SetBlocks([.. Door(h.O), (lintel, BlockIds.Stone), (drive, BlockIds.DoorDrive), (battery, BlockIds.Battery)]);
        h.Soon(() => Doors.IsDoor(h[h.O]) && Electrics.PartOf(h[drive]) == ElectricPart.DoorDrive, "Tür und Antrieb stehen");
        h.Server.SetBatteryForTest(battery, charge);
        if (charge > 0) h.Soon(() => Electrics.IsOn(h[drive]), "Antrieb hat Strom");
        return (drive, battery);
    }

    private static bool Open(House h, BlockPos? door = null)
    {
        var p = door ?? h.O;
        return Doors.IsOpen(h[p]) && Doors.IsOpen(h[p.Offset(0, 1, 0)]);
    }

    private static bool Shut(House h, BlockPos? door = null)
    {
        var p = door ?? h.O;
        return Doors.IsDoor(h[p]) && !Doors.IsOpen(h[p]) && !Doors.IsOpen(h[p.Offset(0, 1, 0)]);
    }

    // ---------------- Türantrieb ----------------

    [Test]
    public static void DoorOpensForPlayersAndShutsBehindThem()
    {
        using var h = new House();
        DoorWithDrive(h, 1);
        h.Stays(() => Shut(h), "niemand da: zu", 1.5);
        h.Stand(5);
        h.Stays(() => Shut(h), "noch zu weit weg", 1);
        h.Stand(3);
        h.Soon(() => Open(h), "herangekommen: auf", 1500);
        h.Stays(() => Open(h), "bleibt offen, solange jemand da ist");
        h.Stand(0.5); // in der Tür stehen
        h.Stays(() => Open(h), "schlägt nicht auf dem Spieler zu");
        h.Stand(-7);
        h.Soon(() => Shut(h), "durchgegangen: zu");
        h.Stays(() => Shut(h), "und bleibt zu", 1.5);

        // ein Stockwerk tiefer zählt nicht
        h.A.SendMove(new Vec3d(h.O.X + 0.5, h.O.Y + 4, h.O.Z + 0.5), 0, 0);
        h.Stays(() => Shut(h), "ein Stockwerk darüber: zu", 1.2);
    }

    [Test]
    public static void DoorDriveNeedsPower()
    {
        using var h = new House();
        var (drive, battery) = DoorWithDrive(h, 0);
        h.Stand(3);
        h.Stays(() => Shut(h) && !Electrics.IsOn(h[drive]), "ohne Strom geht nichts von allein", 1.5);
        h.A.UseBlock(h.O);
        h.Soon(() => Open(h), "von Hand geht sie");
        h.Stand(9);
        h.Stays(() => Open(h), "und bleibt, wie sie steht");

        // Strom da, aber sie wurde von Hand geöffnet: bleibt offen, bis wieder jemand kommt
        h.Server.SetBatteryForTest(battery, 1);
        h.Soon(() => Electrics.IsOn(h[drive]), "Strom da");
        h.Stays(() => Open(h), "der Antrieb schließt nur, was er geöffnet hat");
        h.Stand(2.5);
        h.Wait(0.6);
        h.Stand(9);
        h.Soon(() => Shut(h), "neu herangekommen und gegangen: jetzt schließt er");

        // Strom fällt aus, während sie offen ist
        h.Stand(2.5);
        h.Soon(() => Open(h), "auf");
        h.Server.SetBatteryForTest(battery, 0);
        h.Soon(() => !Electrics.IsOn(h[drive]), "Strom weg");
        h.Stand(9);
        h.Stays(() => Open(h), "ohne Strom bleibt sie stehen");
    }

    [Test]
    public static void MonstersAndAnimalsDoNotOpenDoorsButHoldThem()
    {
        using var h = new House();
        DoorWithDrive(h, 1);
        h.Server.KeepPredatorsAwayForTest = false;
        int pig = h.Server.SpawnAnimalForTest(EntityKind.Pig, 0, new Vec3d(h.O.X + 0.5, h.O.Y, h.O.Z + 1.8));
        int mud = h.Server.SpawnWildForTest(EntityKind.Mudwalker, new Vec3d(h.O.X + 0.5, h.O.Y, h.O.Z - 1.5));
        var until = DateTime.UtcNow.AddSeconds(2.5);
        while (DateTime.UtcNow < until)
        {
            h.Server.MoveAnimalForTest(pig, new Vec3d(h.O.X + 0.5, h.O.Y, h.O.Z + 1.8));
            h.Server.MoveAnimalForTest(mud, new Vec3d(h.O.X + 0.5, h.O.Y, h.O.Z - 1.5));
            h.Pump();
            Assert.True(Shut(h), "Schwein und Schlickgänger davor: zu");
            Thread.Sleep(40);
        }
        h.Server.RemoveCreatureForTest(mud);

        // Steht ein Tier in der offenen Tür, wartet sie
        h.Stand(2.5);
        h.Soon(() => Open(h), "Spieler: auf");
        h.Server.MoveAnimalForTest(pig, new Vec3d(h.O.X + 0.5, h.O.Y, h.O.Z + 0.6));
        h.Stand(9);
        until = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < until)
        {
            h.Server.MoveAnimalForTest(pig, new Vec3d(h.O.X + 0.5, h.O.Y, h.O.Z + 0.6));
            h.Pump();
            Assert.True(Open(h), "Schwein in der Tür: bleibt offen");
            Thread.Sleep(40);
        }
        h.Server.RemoveCreatureForTest(pig);
        h.Soon(() => Shut(h), "Tür frei: zu");
    }

    [Test]
    public static void HandSettingStaysUntilSomeoneComesAgain()
    {
        using var h = new House();
        DoorWithDrive(h, 1);
        h.Stand(3);
        h.Soon(() => Open(h), "auf");
        h.A.UseBlock(h.O);
        h.Soon(() => Shut(h), "von Hand geschlossen");
        h.Stays(() => Shut(h), "bleibt zu, obwohl jemand davorsteht");
        h.Stand(9);
        h.Wait(1.8);
        h.Stand(3);
        h.Soon(() => Open(h), "wiedergekommen: der Antrieb öffnet wieder");
        h.Stand(9);
        h.Soon(() => Shut(h), "und schließt");

        // von Hand geöffnet, ohne in die Nähe zu kommen (Reichweite der Hand ist größer)
        h.Stand(4.3);
        h.Stays(() => Shut(h), "außerhalb des Antriebs", 1);
        h.A.UseBlock(h.O);
        h.Soon(() => Open(h), "von Hand geöffnet");
        h.Stand(9);
        h.Stays(() => Open(h), "bleibt offen", 3);
    }

    [Test]
    public static void LeverHoldsTheDoorOpen()
    {
        using var h = new House();
        DoorWithDrive(h, 1);
        var lever = h.O.Offset(1, 0, 1);
        h.Server.SetBlocks((lever, BlockIds.Lever));
        h.Soon(() => h[lever] == BlockIds.Lever, "Hebel steht");
        h.Stand(3);
        h.Soon(() => Open(h), "Hebel aus: der Antrieb arbeitet");
        h.A.UseBlock(lever);
        h.Soon(() => h[lever] == BlockIds.LeverOn, "Hebel um");
        h.Stand(9);
        h.Stays(() => Open(h), "umgelegt hält er die Tür offen", 3);
        h.Stand(3);
        h.Wait(0.5);
        h.A.UseBlock(lever);
        h.Soon(() => Shut(h), "zurückgelegt: zu");
        h.Stays(() => Shut(h), "und bleibt zu, solange man davorsteht");
        h.Stand(9);
        h.Wait(1.8);
        h.Stand(3);
        h.Soon(() => Open(h), "danach arbeitet der Antrieb wieder");
    }

    [Test]
    public static void DoubleDoorWithTwoDrivesDoesNotFlutter()
    {
        using var h = new House();
        DoorWithDrive(h, 1);
        var second = h.O.Offset(-1, 0, 0);
        h.Server.SetBlocks([.. Door(second), (second.Offset(0, 2, 0), BlockIds.Stone), (second.Offset(0, 2, 1), BlockIds.DoorDrive), (second.Offset(0, 3, 1), BlockIds.Battery)]);
        h.Soon(() => Doors.IsDoor(h[second]), "Doppeltür");
        h.Server.SetBatteryForTest(second.Offset(0, 3, 1), 1);
        h.Soon(() => Electrics.IsOn(h[second.Offset(0, 2, 1)]), "zweiter Antrieb wach");
        h.Wait(0.5);

        int changes = 0;
        bool left = Open(h), right = Open(h, second);
        void Watch(double seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until)
            {
                h.Pump();
                if (Open(h) != left) { left = !left; changes++; }
                if (Open(h, second) != right) { right = !right; changes++; }
                Thread.Sleep(5);
            }
        }
        // am Rand des Kreises hin und her, dann davor, dann weg
        for (int i = 0; i < 6; i++) { h.Stand(i % 2 == 0 ? 3.4 : 3.8); Watch(0.25); }
        h.Stand(2);
        Watch(2);
        Assert.True(left && right && changes == 2, $"beide Flügel gehen einmal auf ({changes} Bewegungen)");
        h.Stand(9);
        Watch(3);
        Assert.True(!left && !right && changes == 4, $"und einmal zu ({changes} Bewegungen)");
    }

    // ---------------- Funkbrett ----------------

    private static int Count(House h, BlockPos pos, ushort id) => h.Server.ContainerSlotsForTest(pos).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

    private static long Shown(House h, ushort id) => h.A.Terminal?.Entries.Where(e => e.ItemId == id).Sum(e => e.Count) ?? 0;

    /// <summary>Funkbrett bei O mit Akku daneben, der Spieler davor.</summary>
    private static BlockPos Radio(House h, params (BlockPos, ushort)[] more)
    {
        var battery = h.O.Offset(0, 0, -1);
        h.Stand(2.5);
        h.Server.SetBlocks([(h.O, BlockIds.RadioBoard), (battery, BlockIds.Battery), .. more]);
        h.Server.SetBatteryForTest(battery, 1);
        h.Soon(() => Electrics.PartOf(h[h.O]) == ElectricPart.RadioBoard && Electrics.IsOn(h[h.O]), "Funkbrett hat Strom");
        foreach (var (pos, id) in more) h.Soon(() => h[pos] == id, $"{BlockRegistry.Get(id).Name} steht", 10000);
        return battery;
    }

    [Test]
    public static void RadioBoardFindsChestsAround()
    {
        using var h = new House();
        BlockPos near = h.O.Offset(4, 0, 0), vessel = h.O.Offset(0, 9, 12), edge = h.O.Offset(-16, 0, 0), beyond = h.O.Offset(17, 0, 0), corner = h.O.Offset(12, 0, -12),
            ruin = h.O.Offset(3, 0, 3), fridge = h.O.Offset(-4, 0, 2);
        var battery = Radio(h, (near, BlockIds.Chest), (vessel, BlockIds.Vessel), (edge, BlockIds.Chest), (beyond, BlockIds.Chest), (corner, BlockIds.Chest),
            (ruin, BlockIds.RuinChestFrom), (fridge, BlockIds.Fridge));
        h.Server.PutInContainerForTest(near, 0, new ItemStack(ItemIds.Flint, 5));
        h.Server.PutInContainerForTest(vessel, 0, new ItemStack(ItemIds.Flint, 7));
        h.Server.PutInContainerForTest(edge, 0, new ItemStack(ItemIds.Flint, 11));
        h.Server.PutInContainerForTest(beyond, 0, new ItemStack(ItemIds.Flint, 100));
        h.Server.PutInContainerForTest(corner, 0, new ItemStack(ItemIds.Flint, 100));
        h.Server.PutInContainerForTest(fridge, 0, new ItemStack(ItemIds.Berries, 3));
        h.A.UseBlock(h.O);
        h.Soon(() => h.A.Terminal is { Tier: 4, Chests: 4 }, "Fenster mit vier Behältern: Truhe, Gefäß, Truhe am Rand, Kühlschrank");
        Assert.True(Shown(h, ItemIds.Flint) == 23 && Shown(h, ItemIds.Berries) == 3 && h.A.Terminal!.Entries.Length == 2,
            $"nur was im Umkreis liegt, nichts aus der alten Truhe ({Shown(h, ItemIds.Flint)} Feuerstein, {h.A.Terminal!.Entries.Length} Sorten)");

        // eine neue Truhe kommt gleich dazu, eine abgebaute verschwindet
        var late = h.O.Offset(2, 0, -3);
        h.Server.SetBlocks((late, BlockIds.Chest));
        h.Soon(() => h.A.Terminal is { Chests: 5 }, "neue Truhe gefunden", 3500);
        h.Server.SetBlocks((late, BlockIds.Air));
        h.Soon(() => h.A.Terminal is { Chests: 4 }, "abgebaute Truhe ist weg", 3500);

        // ohne Strom ist das Brett leer, und nichts geht hinein oder heraus
        h.Server.SetBatteryForTest(battery, 0);
        h.Soon(() => !Electrics.IsOn(h[h.O]) && h.A.Terminal is { Chests: 0, Entries.Length: 0 }, "ohne Strom: leer");
        Luggage.Wear(h.Server, h.A, h.Pump);
        h.Server.SetSlotForTest("Anna", Inventory.FirstContent, new ItemStack(ItemIds.Stick, 9));
        h.Soon(() => h.A.Inventory.CountOf(ItemIds.Stick) == 9, "Stöcke im Rucksack");
        h.A.TerminalStoreAll();
        h.A.TerminalClick(ItemIds.Flint, 0, 2);
        h.Wait(1);
        Assert.True(h.A.Inventory.CountOf(ItemIds.Stick) == 9 && h.A.Inventory.CountOf(ItemIds.Flint) == 0, "ohne Strom geht nichts hinein und nichts heraus");
        h.Server.SetBatteryForTest(battery, 1);
        h.Soon(() => h.A.Terminal is { Chests: 4 }, "Strom wieder da: alles wieder zu sehen");
    }

    [Test]
    public static void RadioBoardLosesNothing()
    {
        using var h = new House();
        BlockPos a = h.O.Offset(4, 0, 0), b = h.O.Offset(-3, 0, 5), fridge = h.O.Offset(4, 0, 4);
        Radio(h, (a, BlockIds.Chest), (b, BlockIds.Chest), (fridge, BlockIds.Fridge));
        h.Server.ClearInventoryForTest("Anna");
        h.Server.PutInContainerForTest(a, 0, new ItemStack(ItemIds.Flint, 40));
        h.Server.PutInContainerForTest(b, 3, new ItemStack(ItemIds.Flint, 25));
        h.A.UseBlock(h.O);
        h.Soon(() => Shown(h, ItemIds.Flint) == 65, "65 Feuerstein zu sehen");
        int Total() => Count(h, a, ItemIds.Flint) + Count(h, b, ItemIds.Flint) + h.A.Inventory.CountOf(ItemIds.Flint) + (h.A.Cursor.Id == ItemIds.Flint ? h.A.Cursor.Count : 0);

        int stack = System.Math.Min(65, ItemRegistry.MaxStack(ItemIds.Flint));
        h.A.TerminalClick(ItemIds.Flint, 0, 2);
        h.Soon(() => h.A.Inventory.CountOf(ItemIds.Flint) == stack && Shown(h, ItemIds.Flint) == 65 - stack, "ein Stapel im Inventar");
        Assert.Equal(65, Total(), "nichts verloren beim Entnehmen");
        Luggage.Wear(h.Server, h.A, h.Pump);
        h.Server.SetSlotForTest("Anna", Inventory.FirstContent, new ItemStack(ItemIds.Flint, 10));
        h.Server.SetSlotForTest("Anna", Inventory.FirstContent + 1, new ItemStack(ItemIds.RawMeat, 4));
        h.Soon(() => h.A.Inventory.CountOf(ItemIds.RawMeat) == 4, "Fleisch im Rucksack");
        int before = Total();
        h.A.TerminalStoreAll();
        h.Soon(() => h.A.Inventory.CountOf(ItemIds.RawMeat) == 0 && Shown(h, ItemIds.RawMeat) == 4, "Rucksack eingelagert");
        Assert.Equal(before, Total(), "nichts verloren beim Einlagern");
        Assert.Equal(0, Count(h, fridge, ItemIds.Flint), "keine Steine im Kühlschrank");
        // Solange der Kühlschrank noch gar nichts annimmt (sein Fenster und seine Regeln entstehen in einem eigenen Schritt), liegt das
        // Fleisch in einer Truhe
        Assert.Equal(ContainerRules.Accepts(ContainerKind.Fridge, 0, ItemIds.RawMeat) ? 4 : 0, Count(h, fridge, ItemIds.RawMeat), "Verderbliches in den Kühlschrank");

        // Rezepte holen ihre Zutaten auch von hier (wie am Lagerhaus)
        var torch = Recipes.All.First(r => r.Output.Id == BlockIds.TorchUnlit);
        for (int i = 0; i < torch.Inputs.Length; i++) h.Server.PutInContainerForTest(b, 10 + i, new ItemStack(torch.Inputs[i], torch.Amount(i) + 1));
        h.Soon(() => torch.Inputs.All(i => Shown(h, i) > 0), "Zutaten im Lager");
        h.A.FillRecipe(torch.Id);
        h.Soon(() => h.A.GridRecipe?.Output.Id == BlockIds.TorchUnlit, "Zutaten im Raster");
        h.A.ClickSlot(SlotArea.Output, 0, 2);
        h.Soon(() => h.A.Inventory.CountOf(BlockIds.TorchUnlit) == torch.Output.Count, "hergestellt");
        // Leer gewordene Rasterfelder füllt jedes Lagerbrett gleich aus dem Lager nach: Der Rest liegt also in Truhe oder Raster
        Assert.True(torch.Inputs.All(i => Count(h, b, i) + h.A.Grid.Where(g => g.Id == i).Sum(g => g.Count) == 1), "genau die Zutaten eines Stücks verbraucht");
    }

    [Test]
    public static void RadioBoardAndPipesCountTogether()
    {
        using var h = new House();
        // Leitung vom Brett nach Osten bis über den Umkreis hinaus, eine Truhe daran nah, eine weit weg; eine Truhe nur im Funk
        var pipes = Enumerable.Range(1, 19).Select(i => (h.O.Offset(i, 0, 0), BlockIds.StoragePipe)).ToArray();
        BlockPos both = h.O.Offset(3, 0, 1), far = h.O.Offset(20, 0, 0), air = h.O.Offset(-4, 0, 3), farther = h.O.Offset(-4, 0, 17), lone = h.O.Offset(-4, 0, 16),
            link = h.O.Offset(-4, 0, 15);
        Radio(h, [.. pipes, (both, BlockIds.Chest), (far, BlockIds.Chest), (air, BlockIds.Chest), (link, BlockIds.Chest), (lone, BlockIds.StoragePipe), (farther, BlockIds.Chest)]);
        h.Server.PutInContainerForTest(both, 0, new ItemStack(ItemIds.Flint, 5));
        h.Server.PutInContainerForTest(far, 0, new ItemStack(ItemIds.Flint, 7));
        h.Server.PutInContainerForTest(air, 0, new ItemStack(ItemIds.Flint, 11));
        h.Server.PutInContainerForTest(link, 0, new ItemStack(ItemIds.Flint, 13));
        h.Server.PutInContainerForTest(farther, 0, new ItemStack(ItemIds.Flint, 100));
        h.A.UseBlock(h.O);
        h.Soon(() => h.A.Terminal is { Chests: 4 }, "Leitung und Funk zusammen, keine Truhe doppelt");
        Assert.Equal(36L, Shown(h, ItemIds.Flint), "jede Truhe zählt einmal, und an der Leitung einer nur gefunkten Truhe geht es nicht weiter");
    }

    [Test]
    public static void RadioBoardDrivesInputOutputAndPorts()
    {
        using var h = new House();
        BlockPos chest = h.O.Offset(4, 0, 0), input = h.O.Offset(-3, 0, 2), output = h.O.Offset(-3, 0, 4), port = h.O.Offset(4, 1, 4), buffer = port.Offset(0, -1, 0);
        var battery = Radio(h, (chest, BlockIds.Chest), (input, BlockIds.InputChest), (output, BlockIds.OutputChest), (port, BlockIds.StoragePort), (buffer, BlockIds.Hopper));
        h.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flint, 30));
        h.Server.PutInContainerForTest(input, 0, new ItemStack(ItemIds.Stick, 6));
        h.Server.SetContainerSettingForTest(output, ItemIds.Flint, 8);
        h.Server.SetContainerSettingForTest(port, ItemIds.Flint, 4);
        h.Soon(() => Count(h, chest, ItemIds.Stick) == 6 && Count(h, input, ItemIds.Stick) == 0, "Annahmetruhe leert sich ohne Leitung");
        h.Soon(() => Count(h, output, ItemIds.Flint) == 8, "Ausgabetruhe hält ihren Vorrat");
        h.Soon(() => Count(h, buffer, ItemIds.Flint) == 4, "Lagerzugang füllt den Trichter daneben");
        Assert.Equal(30, Count(h, chest, ItemIds.Flint) + Count(h, output, ItemIds.Flint) + Count(h, buffer, ItemIds.Flint), "nichts verloren, nichts doppelt");

        h.Server.SetBatteryForTest(battery, 0);
        h.Soon(() => !Electrics.IsOn(h[h.O]), "Strom weg");
        h.Wait(1.2);
        h.Server.PutInContainerForTest(input, 0, new ItemStack(ItemIds.Stick, 6));
        h.Wait(2.5);
        Assert.Equal(6, Count(h, input, ItemIds.Stick), "ohne Strom bleibt alles liegen");
    }

    // ---------------- Klänge ----------------

    [Test]
    public static void ElectricThingsAreHeard()
    {
        Assert.Equal(Sound.LoopDynamo, Sounds.Machine(BlockIds.Dynamo + 2), "Dynamo surrt");
        Assert.Equal(Sound.LoopHum, Sounds.Machine(BlockIds.SteamGenerator), "Dampfgenerator summt");
        Assert.Equal(Sound.LoopHum, Sounds.Machine(Electrics.With(BlockIds.ElectricMotor, true)), "laufender Motor summt");
        Assert.Equal(Sound.None, Sounds.Machine(BlockIds.ElectricMotor), "Motor ohne Strom ist still");
        Assert.True(Sounds.Info(Sound.LoopHum) is { Gain: <= 0.15f, Range: <= 10 } && Sounds.Info(Sound.LoopDynamo) is { Gain: <= 0.15f, Range: <= 10 }, "leise und nur nah");
        Assert.Equal(Sound.DrillDig, Sounds.Tool(new ItemStack(ItemIds.PowerDrill, 1)), "Bohrhammer");
        Assert.Equal(Sound.SawDig, Sounds.Tool(new ItemStack(ItemIds.Chainsaw, 1)), "Kettensäge");
        Assert.Equal(Sound.None, Sounds.Tool(new ItemStack(ItemIds.Chainsaw, 1, ElectricItems.SawCharge)), "leer: kein Motor");
        Assert.Equal(Sound.None, Sounds.Tool(ItemStack.Empty), "bloße Hand");
        var w = new ElectricTests.Blocks { [0, 100, 0] = BlockIds.ElectricFurnace, [3, 100, 0] = Electrics.With(BlockIds.ElectricFurnace, true), [0, 100, 3] = Electrics.With(BlockIds.Fridge, true) };
        Assert.Equal(new BlockPos(3, 100, 0).Center, Sounds.Hums(w, new BlockPos(0, 100, 0)).Single(), "nur der heizende Elektroofen summt");

        using var h = new House();
        var power = h.O.Offset(0, 0, -1);
        h.Stand(2.5);
        h.Server.SetBlocks((power.Offset(0, 0, -1), BlockIds.Stone), (power, BlockIds.PowerSwitch));
        h.Soon(() => h[power] == BlockIds.PowerSwitch, "Schalter hängt");
        h.A.UseBlock(power);
        h.Soon(() => Electrics.IsOn(h[power]) && h.Heard.Any(s => s.Sound == Sound.SwitchClick && (s.Position - power.Center).Length < 0.1), "Schalter klackt");
    }

    // ---------------- Lexikon und Anzeige ----------------

    [Test]
    public static void LexiconExplainsEveryElectricItem()
    {
        var pages = Lexicon.Guides.Where(p => p.Id is "guide:strom" or "guide:stromgeraete").ToList();
        Assert.Equal(2, pages.Count, "zwei Artikel");
        string Text(LexiconPage p) => string.Join("\n", p.Parts.SelectMany(x => x.Lines));
        foreach (ushort item in Electrics.IconItems)
        {
            string name = ItemRegistry.Get(item).Name;
            var about = Lexicon.Guides.Where(p => p.About.Contains(item)).Select(p => p.Id).ToList();
            Assert.Equal(item == BlockIds.ElectricStove ? "guide:kochherde" : about.FirstOrDefault(x => x.StartsWith("guide:strom")), string.Join(", ", about),
                $"{name}: genau ein Artikel handelt davon");
            Assert.True(pages.Any(p => p.Parts.Any(x => x.Kind == PartKind.Recipes && x.Ids.Contains(item))), $"{name}: kein Artikel zeigt, wie er entsteht");
            Assert.True(ItemCatalog.Source(item).Length > 20 && ItemCatalog.Explains(item), $"{name}: kein Kurztext");
            Assert.True(Lexicon.Find(Lexicon.HelpFor(item)) is { } help && help.Id == about[0], $"{name}: die Hilfe führt zu diesem Artikel");
        }
        // Zahlen kommen aus den Regeln
        string power = Text(pages[0]), devices = Text(pages[1]);
        foreach (var k in Cables.Kinds) Assert.True(power.Contains($"{k.Name}|{k.MaxWatts:0} W|"), $"{k.Name} in der Tabelle");
        foreach (var k in ElectricLamps.Kinds) Assert.True(devices.Contains($"{k.Name}|{k.Light}|{k.SafeRadius}|{k.Watts:0} W"), $"{k.Name} in der Tabelle");
        Assert.True(power.Contains($"|{Electrics.SteamWattsPerForce * Mechanics.SteamEnginePower:0} W") && power.Contains($"{Rotors.SmallWaterMax}|{Rotors.SmallWaterMax * Electrics.DynamoWattsPerForce:0} W"),
            "Ausbeute von Wasserrad und Dampf");
        Assert.True(Text(Lexicon.Find("guide:kochherde")!).Contains($"{Stoves.Kinds[5].Name}|Strom|{Stoves.Kinds[5].Pots}|–"), "Elektroherd in der Herdtabelle, ohne Glut");
        // „schneller als jedes Werkzeug von Hand“ steht in Kurztext und Artikel
        foreach (ushort tool in new[] { ItemIds.PowerDrill, ItemIds.Chainsaw })
        {
            var info = ItemRegistry.Get(tool).Tool!;
            var faster = ItemRegistry.All.Where(d => !ElectricItems.IsPowered(d.Id) && d.Tool is { } t && t.Kind == info.Kind && t.Speed >= info.Speed).Select(d => d.Name);
            Assert.Equal("", string.Join(", ", faster), $"{ItemRegistry.Get(tool).Name}: schneller als alles von Hand");
        }
        foreach (string word in new[] { "Elektrizität", "Batterie", "Generator", "Bohrmaschine", "kabellos" })
            Assert.True(Lexicon.Search(word).Count > 0, $"Suche „{word}“ findet etwas");
    }

    [Test]
    public static void LookingAtElectricBlocksTellsTheirState()
    {
        var w = new ElectricTests.Blocks();
        var p = new BlockPos(0, 100, 0);
        for (int id = BlockIds.ElectricFrom; id < BlockIds.ElectricEnd; id++)
        {
            w[0, 100, 0] = (ushort)id;
            Assert.True(BlockInfo.StateText(w, p, (ushort)id).Length > 0, $"{BlockRegistry.Get((ushort)id).Key}: Anzeige");
        }
        string At(ushort id) { w[0, 100, 0] = id; return BlockInfo.StateText(w, p, id); }
        Assert.True(At(BlockIds.RadioBoard).Contains("Kein Strom") && At(BlockIds.RadioBoard).Contains("nicht angeschlossen"), "Funkbrett ohne alles");
        w[1, 100, 0] = Cables.Kinds[0].First;
        Assert.Equal("Kein Strom", At(BlockIds.RadioBoard), "mit Kabel, ohne Strom");
        Assert.Equal("An", At(Electrics.With(BlockIds.RadioBoard, true)), "läuft");
        Assert.True(At(BlockIds.DoorDrive).Contains("keine Tür"), "Türantrieb ohne Tür");
        w[0, 100, 1] = Doors.Make(BlockIds.WoodDoor, 0, false, false);
        Assert.True(!At(BlockIds.DoorDrive).Contains("keine Tür"), "Türantrieb an einer Tür");
        Assert.True(At(BlockIds.PowerSwitch).StartsWith("Aus") && At(Electrics.With(BlockIds.PowerSwitch, true)).StartsWith("An"), "Schalter");
    }
}
