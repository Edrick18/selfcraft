using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Was die Elektrogeräte tun: Elektroofen, Kühlschrank, Ladestation, Elektroherd und die Werkzeuge mit Ladung. Strom kommt aus einem Akku
/// direkt daneben (das Netz selbst prüft <see cref="ElectricTests"/>).
/// </summary>
public static class ElectricDeviceTests
{
    private static readonly ushort IronIngot = Metals.Ingot(Metal.Iron);

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    /// <summary>Ein Server mit Anna darin; die Welt liegt in einem eigenen Ordner, der am Ende verschwindet (außer er wird gereicht).</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;

        /// <summary>Bauplatz in der Luft über Annas Startplatz.</summary>
        public readonly BlockPos At;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, double fireSpeed = 30)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = fireSpeed,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            At = MechanicsTests.Area(Anna, Pump);
        }

        public void Pump() => Anna.Poll(_ => { });
        public void Wait(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, Pump, what, ms);

        public void Idle(int ms = 1500)
        {
            Thread.Sleep(ms);
            Pump();
        }

        public BlockPos Place(int dx, int dy, int dz, ushort id)
        {
            var pos = At.Offset(dx, dy, dz);
            Server.SetBlocks((pos, id));
            Wait(() => Anna.World.GetBlock(pos) != BlockIds.Air, "aufgestellt");
            return pos;
        }

        /// <summary>Akku mit dieser Ladung.</summary>
        public BlockPos Battery(int dx, int dy, int dz, double share)
        {
            var pos = Place(dx, dy, dz, BlockIds.Battery);
            Server.SetBatteryForTest(pos, share);
            return pos;
        }

        /// <summary>Anna hierhin stellen (auf Glas, das nimmt kein Licht) und in diese Richtung sehen lassen.</summary>
        public void Stand(BlockPos feet, double yaw = 0, bool sneak = false)
        {
            var to = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - to).Length < 0.01, "steht dort");
            Anna.SendMove(to, (float)yaw, 0, sneak);
            Idle(150);
        }

        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);
        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);
        public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);
        public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);
        public string Info(BlockPos pos) => Server.FurnaceInfoForTest(pos) ?? "";

        public void Hold(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Wait(() => Assert.Placed(Anna.Inventory[0], stack), "in der Hand");
        }

        public void Break(BlockPos pos)
        {
            Anna.RequestBreak(pos);
            Wait(() => Block(pos) == BlockIds.Air, "abgebaut");
            Idle(150);
        }

        /// <summary>Schlägt zu und erwartet, dass der Block stehen bleibt.</summary>
        public void Bounce(BlockPos pos)
        {
            ushort was = Block(pos);
            Anna.RequestBreak(pos);
            Idle(400);
            Assert.Equal(was, Block(pos), "prallt ab");
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void RulesOfSlotsAndCharge()
    {
        // Akku: das versteckte Feld nimmt nichts; Ladestation: nur Elektrowerkzeuge; Kühlschrank: alles, Greifer dürfen heran
        Assert.True(ContainerRules.SlotHidden(ContainerKind.Battery, 0) && !ContainerRules.Accepts(ContainerKind.Battery, 0, ItemIds.Coal), "Akku nimmt nichts");
        Assert.True(ContainerRules.Accepts(ContainerKind.Charger, 0, ItemIds.PowerDrill) && ContainerRules.Accepts(ContainerKind.Charger, 1, ItemIds.Chainsaw)
                    && !ContainerRules.Accepts(ContainerKind.Charger, 0, ItemIds.FlintAxe) && !ContainerRules.OutputSlots(ContainerKind.Charger).Any(), "Ladestation");
        Assert.True(ContainerRules.IsPantry(ContainerKind.Fridge) && ContainerRules.OutputSlots(ContainerKind.Fridge).Count() == ContainerRules.FridgeSlots, "Kühlschrank ist ein Vorrat");
        Assert.True(ContainerRules.Accepts(ContainerKind.ElectricFurnace, ContainerRules.MachineInSlot, ItemIds.Bloom)
                    && !ContainerRules.Accepts(ContainerKind.ElectricFurnace, ContainerRules.MachineInSlot, ItemIds.Charcoal)
                    && !ContainerRules.Accepts(ContainerKind.ElectricFurnace, ContainerRules.MachineOutSlot, ItemIds.Bloom), "Elektroofen");

        // Ein Barren kostet nicht weniger Erz als bisher
        var ore = Mechanics.Recipes.Where(r => r.Machine == ContainerKind.ElectricFurnace && r.InputCount > 1 && r.Extra == 0 && GlazingItems.MeltUnits(r.Input, out _) == 0
                                                 && !MachiningItems.Swarfs.Any(s => s.Swarf == r.Input) && !MetalItems.IsBits(r.Input)).ToList(); // Metallbruch: MetalScrapTests; Späne: MachiningTests; Glas und Gold: GlazingTests, mit Zugabe: StainlessTests
        Assert.True(ore.Count == 4 && ore.All(r => r.InputCount == Smithing.OrePerBloom && r.OutputCount == 1), $"Erz je Barren ({string.Join(", ", ore.Select(r => $"{r.Input}: {r.InputCount}"))})");

        // Elektrowerkzeuge: leer heißt bloße Hand, zerbrechen können sie nicht
        foreach (ushort id in (ushort[])[ItemIds.PowerDrill, ItemIds.Chainsaw])
        {
            int full = ElectricItems.FullCharge(id);
            ItemStack last = S(id, 1, full - 1), empty = Inventory.Worn(last);
            Assert.True(!empty.IsEmpty && ElectricItems.ChargeOf(empty) == 0 && Inventory.Worn(empty) == empty, "zerbricht nie");
            Assert.True(ItemRegistry.Tool(last) == ItemRegistry.Tool(id) && ItemRegistry.Tool(empty) is null, "leer wie die Hand");
            Assert.True(ItemRegistry.Describe(empty).Contains("leer") && ItemRegistry.Describe(S(id)).Contains("100 %"), "Name mit Ladung");
            Assert.Equal(empty with { Data = full - 7 }, ElectricItems.Charged(empty, 7), "laden");
            Assert.Equal(S(id), ElectricItems.Charged(empty, 10_000), "höchstens voll");
        }
        Assert.True(Inventory.Worn(S(ItemIds.FlintAxe, 1, ItemRegistry.Get(ItemIds.FlintAxe).Durability - 1)).IsEmpty, "andere zerbrechen wie immer");
        Assert.True(Farming.FridgeRate * 3 < Farming.PerishRate(Farming.CellarTemperature), "im Kühlschrank hält es sehr viel länger als im Keller");
    }

    // ---------------- Geräte ----------------

    [Test]
    public static void FurnaceMeltsOnlyWithPowerAndSlowerWithLess()
    {
        using var g = new Game(fireSpeed: 8); // langsamer als sonst: ein Barren braucht so mehrere Durchgänge, das Tempo wird messbar
        var alone = g.Place(0, 0, 0, BlockIds.ElectricFurnace);
        g.Put(alone, ContainerRules.MachineInSlot, S(ItemIds.CopperNugget, 19));
        g.Idle();
        Assert.True(g.In(alone, ItemIds.CopperNugget) == 19 && !Electrics.IsOn(g.Block(alone)), "ohne Strom nichts");

        var own = g.Battery(0, 0, 1, 1);
        g.Idle();
        Assert.True(g.In(alone, ItemIds.CopperNugget) == 19 && g.Server.GridAt(alone) is { Want: 0 } && g.Info(alone).Contains("19 von 20"),
            $"zu wenig Erz: Er wartet und braucht keinen Strom ({g.Info(alone)})");
        g.Put(alone, ContainerRules.MachineInSlot, S(ItemIds.CopperNugget, 32));
        g.Put(alone, ContainerRules.InputSlots(ContainerKind.ElectricFurnace)[^1], S(ItemIds.MalachiteChunk, 13)); // beide Kupfererze gemischt
        g.Wait(() => g.In(alone, ItemIds.CopperIngot) == 2, "zwei Barren");
        g.Idle();
        Assert.True(g.In(alone, ItemIds.CopperNugget) + g.In(alone, ItemIds.MalachiteChunk) == 5 && g.In(alone, ItemIds.CopperIngot) == 2, "40 Brocken für zwei Barren, fünf bleiben");
        Assert.True(!Electrics.IsOn(g.Block(alone)), "danach ist er wieder kalt");

        // Tempo: Ein zweiter hängt an einem Kupferkabel (höchstens 120 W), an dem vier Kühlschränke vor ihm die Hälfte nehmen
        g.Put(alone, ContainerRules.MachineOutSlot, ItemStack.Empty);
        g.Server.SetBatteryForTest(own, 1);
        for (int x = 4; x <= 5; x++)
        {
            g.Place(x, -1, 0, BlockIds.Stone);
            g.Place(x, 0, 0, Cables.Kinds[0].First);
            foreach (int z in (int[])[-1, 1]) g.Place(x, 0, z, BlockIds.Fridge);
        }
        var slow = g.Place(6, 0, 0, BlockIds.ElectricFurnace);
        var half = g.Battery(3, 0, 0, 1);
        foreach (var f in new[] { alone, slow }) g.Put(f, ContainerRules.MachineInSlot, S(ItemIds.PigIron, 60));
        g.Wait(() => g.In(slow, IronIngot) > 0 && g.Server.GridAt(slow) is { Ratio: > 0.4 and < 0.6 }, "halber Strom");
        Assert.True(g.Server.GridAt(alone) is { Ratio: > 0.95 }, "der eine hat genug");
        int a0 = g.In(alone, IronIngot), s0 = g.In(slow, IronIngot);
        g.Wait(() => g.In(alone, IronIngot) >= a0 + 10, "zehn Barren", 60000);
        double ratio = (g.In(slow, IronIngot) - s0) / (double)(g.In(alone, IronIngot) - a0);
        Assert.True(ratio is > 0.38 and < 0.62, $"halber Strom, halbes Tempo ({ratio:0.00})");
        Assert.True(Electrics.IsOn(g.Block(alone)) && Electrics.IsOn(g.Block(slow)) && g.Info(slow).Contains("zu wenig Strom"), $"beide heizen ({g.Info(slow)})");
        g.Server.SetBatteryForTest(half, 0);
        g.Wait(() => !Electrics.IsOn(g.Block(slow)) && g.Info(slow).Contains("kein Strom"), "Akku leer");
    }

    [Test]
    public static void FridgeKeepsFoodOnlyWithPower()
    {
        using var g = new Game();
        var cold = g.Place(0, 0, 0, BlockIds.Fridge);
        var battery = g.Battery(0, 0, 1, 1);
        var warm = g.Place(4, 0, 0, BlockIds.Fridge);
        var chest = g.Place(6, 0, 0, BlockIds.Chest);
        foreach (var p in new[] { cold, warm, chest }) g.Put(p, 0, S(ItemIds.RawMeat, 3));
        g.Wait(() => Electrics.IsOn(g.Block(cold)) && new[] { cold, warm, chest }.All(p => g.Slots(p)[0].Data > 0), "kühlt, alles hat ein Datum");
        Assert.True(!Electrics.IsOn(g.Block(warm)) && g.Info(cold).Contains("Kühlt auf 4") && g.Info(warm).Contains("Kühlt nicht"), $"{g.Info(cold)} / {g.Info(warm)}");
        int c0 = g.Slots(cold)[0].Data, w0 = g.Slots(warm)[0].Data, t0 = g.Slots(chest)[0].Data;
        const double days = 1;
        g.Server.PassDaysForTest(days);
        g.Wait(() => g.Slots(cold)[0].Data > c0 + 1000, "das Datum rückt nach hinten");
        g.Idle(2500); // die Kontrolle läuft alle zwei Sekunden
        double Kept(BlockPos p, int from) => (g.Slots(p)[0].Data - from) / (days * Farming.MinutesPerDay);
        Assert.True(Kept(cold, c0) is > 0.9 and < 1.1, $"im Kühlschrank vergeht für das Fleisch kaum Zeit ({Kept(cold, c0):0.00})");
        // Den Verderb rechnet der Server mit einer Temperatur, die er sich je Behälter eine Weile merkt: nach dem Tagessprung noch die alte oder schon die neue.
        // Darum hier die Geschwindigkeit selbst vergleichen und nur prüfen, dass der Sprung bei beiden fast ganz zählt.
        double warmRate = g.Server.StoreClimateAt(warm)!.Value.Rate, chestRate = g.Server.StoreClimateAt(chest)!.Value.Rate;
        Assert.True(Math.Abs(warmRate - chestRate) < 0.01, $"ohne Strom wie die Truhe daneben ({warmRate:0.00}, {chestRate:0.00})");
        Assert.True(Kept(warm, w0) < 0.5 && Kept(chest, t0) < 0.5, $"draußen und ohne Strom hält nichts den Tag auf ({Kept(warm, w0):0.00}, {Kept(chest, t0):0.00})");

        // Strom weg: er kühlt nicht mehr
        g.Server.SetBatteryForTest(battery, 0);
        g.Wait(() => !Electrics.IsOn(g.Block(cold)) && g.Info(cold).Contains("Kühlt nicht"), "Akku leer");
        g.Server.PassDaysForTest(30);
        g.Wait(() => g.In(cold, ItemIds.RawMeat) == 0 && g.In(chest, ItemIds.RawMeat) == 0, "dann verdirbt es auch hier");
    }

    [Test]
    public static void StoragePutsFoodIntoTheFridgeFirst()
    {
        using var g = new Game();
        var o = g.At;
        BlockPos chest = o, terminal = o.Offset(1, 0, 0), fridge = o.Offset(2, 0, 0);
        g.Server.SetBlocks((chest, BlockIds.Chest), (terminal, BlockIds.Terminal1), (fridge, BlockIds.Fridge), (o.Offset(1, -1, 2), BlockIds.Stone));
        g.Stand(o.Offset(1, 0, 2));
        g.Server.SetSlotForTest("Anna", 8, ItemStack.Empty);
        g.Anna.SelectSlot(8);
        Luggage.Wear(g.Server, g.Anna, g.Pump);
        g.Server.SetSlotForTest("Anna", Inventory.FirstContent + 1, S(ItemIds.RawMeat, 5));
        g.Server.SetSlotForTest("Anna", Inventory.FirstContent, S(ItemIds.Flint, 5));
        g.Wait(() => g.Anna.Inventory[Inventory.FirstContent].Id == ItemIds.Flint, "im Rucksack");
        g.Anna.UseBlock(terminal);
        g.Wait(() => g.Anna.Terminal is not null, "Lagerzugriff offen");
        g.Anna.TerminalStoreAll();
        g.Wait(() => g.In(fridge, ItemIds.RawMeat) == 5 && g.In(chest, ItemIds.Flint) == 5, "Fleisch in den Kühlschrank, Feuerstein in die Truhe");
        g.Wait(() => g.Anna.Terminal!.Entries.Any(e => e.ItemId == ItemIds.RawMeat && e.Count == 5), "das Lager sieht den Kühlschrank");
        // Ist die Truhe voll, bleibt anderes im Rucksack
        for (int i = 0; i < g.Slots(chest).Length; i++) g.Put(chest, i, S(ItemIds.Coal, ItemRegistry.MaxStack(ItemIds.Coal)));
        g.Server.SetSlotForTest("Anna", Inventory.FirstContent, S(ItemIds.Flint, 3));
        g.Wait(() => g.Anna.Inventory[Inventory.FirstContent] == S(ItemIds.Flint, 3), "noch mehr Feuerstein");
        g.Anna.TerminalStoreAll();
        g.Idle(500);
        Assert.True(g.In(fridge, ItemIds.Flint) == 0 && g.Anna.Inventory[Inventory.FirstContent] == S(ItemIds.Flint, 3), "in den Kühlschrank kommt aus dem Lager nur Verderbliches");
    }

    [Test]
    public static void ChargerFillsToolsAndHoppersPutNothingWrong()
    {
        using var g = new Game();
        var charger = g.Place(0, 0, 0, BlockIds.Charger);
        g.Put(charger, 0, S(ItemIds.PowerDrill, 1, ElectricItems.FullCharge(ItemIds.PowerDrill)));
        g.Put(charger, 1, S(ItemIds.Chainsaw, 1, 100));
        g.Idle();
        Assert.True(g.Slots(charger)[0].Data == ElectricItems.FullCharge(ItemIds.PowerDrill) && !Electrics.IsOn(g.Block(charger)), "ohne Strom lädt nichts");
        var battery = g.Battery(0, 0, 1, 1);
        g.Wait(() => Electrics.IsOn(g.Block(charger)) && g.Info(charger).Contains("Lädt Bohrhammer"), "lädt den Bohrhammer zuerst");
        g.Wait(() => g.Slots(charger) is [{ Data: 0 }, { Data: 0 }], "beide voll");
        g.Wait(() => !Electrics.IsOn(g.Block(charger)) && g.Server.GridAt(charger) is { Want: 0 } && g.Info(charger).Contains("Alles geladen"), "dann braucht sie nichts mehr");

        // Trichter: ins versteckte Feld des Akkus und in die Ladestation kommt nichts Falsches
        g.Put(charger, 0, ItemStack.Empty);
        var overBattery = g.Place(0, 1, 1, BlockIds.Hopper);
        var overCharger = g.Place(0, 1, 0, BlockIds.Hopper);
        g.Put(overBattery, 0, S(ItemIds.Coal, 4));
        g.Put(overBattery, 1, S(ItemIds.PowerDrill, 1, 5));
        g.Put(overCharger, 0, S(ItemIds.FlintAxe));
        g.Put(overCharger, 1, S(ItemIds.PowerDrill, 1, 300));
        g.Wait(() => g.Slots(charger)[0] is { Id: ItemIds.PowerDrill, Data: 0 }, "der Bohrhammer aus dem Trichter wird geladen");
        g.Idle();
        Assert.True(g.Slots(battery).All(s => s.IsEmpty) && g.In(overBattery, ItemIds.Coal) == 4 && g.In(overBattery, ItemIds.PowerDrill) == 1, "in den Akku kommt nichts");
        Assert.True(g.In(overCharger, ItemIds.FlintAxe) == 1, "das Feuersteinbeil bleibt im Trichter");

        // Abbauen: Werkzeuge fallen heraus, der Akku gibt nur sich selbst
        g.Server.SetBlocks((overBattery, BlockIds.Air), (overCharger, BlockIds.Air), (charger.Offset(2, -1, 0), BlockIds.Stone));
        g.Hold(ItemStack.Empty);
        g.Stand(charger.Offset(2, 0, 0));
        int saws = g.Server.LooseItemCount(ItemIds.Chainsaw) + g.Anna.Inventory.CountOf(ItemIds.Chainsaw);
        g.Break(charger);
        g.Wait(() => g.Server.LooseItemCount(ItemIds.Chainsaw) + g.Anna.Inventory.CountOf(ItemIds.Chainsaw) == saws + 1, "die Kettensäge fällt heraus");
        g.Break(battery);
        Assert.Equal(-1.0, g.Server.BatteryAt(battery), "Akku ist weg");
    }

    [Test]
    public static void StoveCooksFromStoresNearbyOnlyWithPower()
    {
        using var g = new Game();
        ushort stew = Cooking.PotMeal(MealKind.VegetableStew);
        var stove = g.Place(0, 0, 0, BlockIds.ElectricStove);
        var chest = g.Place(6, 0, 0, BlockIds.Chest);
        var fridge = g.Place(0, 0, 7, BlockIds.Fridge);
        var tooFar = g.Place(-9, 0, 0, BlockIds.Chest);
        g.Put(chest, 0, S(ItemIds.CookingPot, 3));
        g.Put(chest, 1, S(ItemIds.Onion, 4));
        g.Put(fridge, 0, S(ItemIds.Carrot, 4));
        g.Put(tooFar, 0, S(ItemIds.Carrot, 8));

        // Einmal von Hand gekocht, dann merkt er es sich
        g.Put(stove, Stoves.PotInputA, S(ItemIds.CookingPot));
        g.Put(stove, Stoves.ContentFirstA, S(ItemIds.Carrot, 2));
        g.Put(stove, Stoves.ContentFirstA + 1, S(ItemIds.Onion, 2));
        g.Idle();
        Assert.True(g.Server.StoveForTest(stove) is { Lit: false, Progress: 0 } && !Stoves.IsLit(g.Block(stove)) && g.Info(stove).Contains("ein Strom"),
            $"ohne Strom kocht er nicht ({g.Info(stove)})");
        var battery = g.Battery(0, 0, 1, 1);
        g.Wait(() => Stoves.IsLit(g.Block(stove)) && Stoves.Cold(g.Block(stove)) == BlockIds.ElectricStove, "heizt mit Strom");
        Assert.True(g.Server.GridAt(stove) is { Want: Electrics.StoveWattsPerPot } || !Stoves.IsLit(g.Block(stove)), "ein Topf, ein Teil Strom");
        g.Wait(() => g.In(chest, stew) + g.In(fridge, stew) == 3, "danach zwei Eintöpfe aus Truhe und Kühlschrank, alle in die nächsten Vorräte", 60000);
        g.Wait(() => g.Server.StoveRangeForTest(stove)!.Value.Waiting.Contains(ItemRegistry.Get(ItemIds.Carrot).Name), "dann fehlen Möhren");
        Assert.True(g.In(tooFar, ItemIds.Carrot) == 8, "weiter als acht Blöcke holt er nichts");
        g.Wait(() => !Stoves.IsLit(g.Block(stove)) && g.Server.GridAt(stove) is { Want: 0 }, "ohne Arbeit braucht er keinen Strom");
        Assert.True(g.Info(stove).Contains("in den Vorräten"), g.Info(stove));

        // Mitten im Kochen fällt der Strom aus
        g.Put(chest, 5, S(ItemIds.CookingPot, 1));
        g.Put(chest, 6, S(ItemIds.Onion, 2));
        g.Server.SetBatteryForTest(battery, 0);
        g.Wait(() => g.Server.StoveRangeForTest(stove) is { Running: false }, "kein Strom");
        g.Put(fridge, 0, S(ItemIds.Carrot, 2));
        g.Idle(3000);
        Assert.True(g.In(fridge, ItemIds.Carrot) == 2 && g.In(chest, stew) + g.In(fridge, stew) == 3, "ohne Strom holt er auch nichts");
        g.Server.SetBatteryForTest(battery, 1);
        g.Wait(() => g.In(chest, stew) + g.In(fridge, stew) == 4, "mit Strom geht es weiter", 60000);
    }

    [Test]
    public static void WindowsOpenWithText()
    {
        using var g = new Game();
        g.Server.SetBlocks((g.At.Offset(0, -1, 2), BlockIds.Stone));
        g.Stand(g.At.Offset(0, 0, 2));
        g.Hold(ItemStack.Empty);
        foreach (var (id, kind) in new[]
                 {
                     (BlockIds.Dynamo, ContainerKind.Generator), (BlockIds.SteamGenerator, ContainerKind.Generator), (BlockIds.Battery, ContainerKind.Battery),
                     (BlockIds.ElectricMotor, ContainerKind.Motor), (BlockIds.ElectricFurnace, ContainerKind.ElectricFurnace), (BlockIds.Fridge, ContainerKind.Fridge),
                     (BlockIds.Charger, ContainerKind.Charger), (BlockIds.ElectricStove, ContainerKind.Stove),
                 })
        {
            string name = BlockRegistry.Get(id).Name;
            g.Server.SetBlocks((g.At, BlockIds.Air));
            g.Wait(() => g.Block(g.At) == BlockIds.Air && g.Anna.Container is null, "Platz frei");
            g.Server.SetBlocks((g.At, id));
            g.Wait(() => g.Server.GridAt(g.At) is not null, $"{name} im Netz");
            if (kind == ContainerKind.Battery) g.Server.SetBatteryForTest(g.At, 0.5);
            g.Anna.UseBlock(g.At);
            g.Wait(() => g.Anna.Container is { } c && c.Kind == kind && c.Info.Length > 0, $"{name}: Fenster mit Text");
            var open = g.Anna.Container!;
            Assert.True(kind == ContainerKind.Stove || open.Info.Split('\n').Length == 2, $"{name}: zwei Zeilen ({open.Info})");
            if (kind == ContainerKind.Battery) Assert.True(open.Progress is > 0.45f and < 0.55f, $"Balken zeigt die Ladung ({open.Progress})");
            if (kind == ContainerKind.Stove) Assert.True(open.Gauges.Incomplete, "Elektroherd ohne Strom");
        }
    }

    // ---------------- Werkzeuge ----------------

    /// <summary>Blick nach Osten (+X), wie ihn der Server versteht.</summary>
    private static readonly double East = Enumerable.Range(0, 4).Select(i => i * Math.PI / 2).First(yaw => Hunting.Direction(yaw, 0).X > 0.9);

    [Test]
    public static void DrillGoesThroughGrownRockOnly()
    {
        using var g = new Game();
        // Gewachsener Fels: unter der Erde fünf gleiche Blöcke hintereinander, davor Platz für Anna
        var feet = g.Anna.StartPosition.ToBlockPos();
        g.Anna.SendChat(FormattableString.Invariant($"/tp {feet.X + 0.5} {feet.Y - 14} {feet.Z + 0.5}"));
        var spots = new List<BlockPos>();
        bool Same(BlockPos first, int n) => BlockRegistry.IsRock(g.Block(first)) && Enumerable.Range(1, n - 1).All(i => g.Block(first.Offset(i, 0, 0)) == g.Block(first));
        g.Wait(() =>
        {
            spots.Clear();
            for (int dy = -20; dy <= -10; dy += 3)
            for (int dz = -6; dz <= 6; dz += 3)
            for (int dx = -8; dx <= 4 && spots.Count < 4; dx++)
            {
                var p = feet.Offset(dx, dy, dz);
                if (!g.Anna.World.HasChunk(p.Chunk) || !g.Anna.World.HasChunk(p.Offset(8, 0, 0).Chunk) || !Same(p.Offset(1, 1, 0), 5) || spots.Any(s => s.Y == p.Y && s.Z == p.Z)) continue;
                spots.Add(p);
            }
            return spots.Count == 4;
        }, "vier Stellen im Fels");

        BlockPos Face(int spot, bool sneak = false)
        {
            var p = spots[spot];
            g.Server.SetBlocks((p, BlockIds.Air), (p.Offset(0, 1, 0), BlockIds.Air), (p.Offset(0, -1, 0), BlockIds.Stone));
            g.Stand(p, East, sneak);
            return p.Offset(1, 1, 0);
        }
        bool[] Gone(BlockPos first, int n) => Enumerable.Range(0, n).Select(i => g.Block(first.Offset(i, 0, 0)) == BlockIds.Air).ToArray();

        var rock = Face(0);
        g.Hold(S(ItemIds.PowerDrill));
        g.Break(rock);
        g.Wait(() => Gone(rock, 3) is [true, true, true], "drei Blöcke tief"); // der erste Schlag fragt die Welterzeugung, was hier gewachsen ist
        g.Idle(150);
        Assert.True(!Gone(rock, 4)[3], "drei Blöcke tief, nicht mehr");
        g.Wait(() => g.Anna.Inventory[0] == S(ItemIds.PowerDrill, 1, 3), "jeder kostet einen Schlag Ladung");

        rock = Face(1, sneak: true);
        g.Break(rock);
        Assert.True(Gone(rock, 2) is [true, false], "mit Schleichen nur der eine");

        // Gebaut: anderer Fels, als dort gewachsen ist, bleibt stehen
        rock = Face(2);
        ushort other = g.Block(rock) == BlockIds.Stone ? BlockIds.Granite : BlockIds.Stone;
        g.Server.SetBlocks((rock, other), (rock.Offset(1, 0, 0), other), (rock.Offset(2, 0, 0), other));
        g.Wait(() => g.Block(rock.Offset(2, 0, 0)) == other, "Mauer im Fels");
        g.Break(rock);
        Assert.True(Gone(rock, 3) is [true, false, false], "die Mauer dahinter bleibt stehen");

        // Fast leer: ein Schlag für den getroffenen, dann ist Schluss, und danach prallt er ab wie die Hand
        rock = Face(3);
        int full = ElectricItems.FullCharge(ItemIds.PowerDrill);
        g.Hold(S(ItemIds.PowerDrill, 1, full - 1));
        g.Break(rock);
        Assert.True(Gone(rock, 2) is [true, false], "die Ladung reichte für einen");
        g.Wait(() => g.Anna.Inventory[0] == S(ItemIds.PowerDrill, 1, full), "leer, aber nicht zerbrochen");
        ushort stone = g.Block(rock.Offset(1, 0, 0));
        int Rocks() => BlockDrops.Roll(stone, ItemRegistry.Tool(ItemIds.PowerDrill), new Random(1)).Sum(d => g.Server.LooseItemCount(d.Id) + g.Anna.Inventory.CountOf(d.Id));
        int before = Rocks();
        g.Bounce(rock.Offset(1, 0, 0));
        Assert.True(Gone(rock, 3) is [true, false, false] && Rocks() == before, "leer: der Fels hält, kein Stein");
        Assert.True(g.Anna.Inventory[0] == S(ItemIds.PowerDrill, 1, full), "und er bleibt ganz");

        // Über der Erde ist nichts gewachsen
        for (int i = 0; i < 4; i++) g.Server.SetBlocks((g.At.Offset(1 + i, 1, 0), BlockIds.Stone));
        g.Server.SetBlocks((g.At.Offset(0, -1, 0), BlockIds.Stone));
        g.Hold(S(ItemIds.PowerDrill));
        g.Stand(g.At, East);
        g.Wait(() => g.Block(g.At.Offset(4, 1, 0)) == BlockIds.Stone, "Mauer in der Luft");
        g.Break(g.At.Offset(1, 1, 0));
        Assert.True(Gone(g.At.Offset(1, 1, 0), 4) is [true, false, false, false], "gebaute Mauern bleiben");
    }

    [Test]
    public static void ChainsawFellsNeighborsButNoPosts()
    {
        using var g = new Game();
        var o = g.At.Offset(2, 0, 2);
        BlockPos[] trunks = [o, o.Offset(4, 0, 0), o.Offset(0, 0, 4), o.Offset(5, 0, 5)];
        var post = o.Offset(-3, 0, 0);
        void Plant()
        {
            var set = new Dictionary<BlockPos, ushort>();
            foreach (var t in trunks)
            {
                foreach (var b in Trees.Shape(TreeKind.Birch, 6, (_, _, _) => 0.9))
                    if (!set.TryGetValue(t.Offset(b.Dx, b.Dy, b.Dz), out ushort old) || !Trees.IsLog(old)) set[t.Offset(b.Dx, b.Dy, b.Dz)] = b.Id;
                set[t.Offset(0, -1, 0)] = BlockIds.Dirt;
            }
            for (int y = 0; y < 4; y++) set[post.Offset(0, y, 0)] = BlockIds.BirchLogPlaced;
            set[post.Offset(0, -1, 0)] = BlockIds.Dirt;
            set[o.Offset(-1, -1, -1)] = BlockIds.Stone;
            g.Server.SetBlocks(set.Select(e => (e.Key, e.Value)).ToArray());
            g.Wait(() => trunks.All(t => g.Block(t.Offset(0, 5, 0)) == BlockIds.BirchLog), "Bäume stehen");
        }
        int Standing() => trunks.Count(t => Trees.IsLog(g.Block(t)));

        Plant();
        g.Stand(o.Offset(-1, 0, -1), sneak: true);
        g.Hold(S(ItemIds.Chainsaw));
        g.Break(o);
        Assert.Equal(3, Standing(), "mit Schleichen nur der eine");

        Plant();
        g.Stand(o.Offset(-1, 0, -1));
        g.Hold(S(ItemIds.Chainsaw));
        g.Break(o);
        Assert.Equal(1, Standing(), "zwei Nachbarn fallen mit, der dritte nicht");
        Assert.True(Trees.IsLog(g.Block(trunks[3])), "die nächsten zuerst");
        Assert.True(Enumerable.Range(0, 4).All(y => g.Block(post.Offset(0, y, 0)) == BlockIds.BirchLogPlaced), "gesetzte Stämme bleiben");
        g.Wait(() => g.Anna.Inventory[0] == S(ItemIds.Chainsaw, 1, 18), "ein Schlag je Stamm");

        Plant();
        g.Hold(S(ItemIds.Chainsaw, 1, ElectricItems.FullCharge(ItemIds.Chainsaw) - 8));
        g.Break(o);
        Assert.Equal(3, Standing(), "für einen zweiten Baum reicht die Ladung nicht, dann fängt sie ihn nicht an");

        Plant();
        g.Hold(S(ItemIds.Chainsaw, 1, ElectricItems.FullCharge(ItemIds.Chainsaw)));
        g.Bounce(o);
        Assert.Equal(4, Standing(), "leer ist sie wie die bloße Hand: kein Baum fällt");
    }

    // ---------------- Spielstand ----------------

    [Test]
    public static void EverythingSurvivesARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos furnace, fridge, charger, stove, battery;
            int meat;
            using (var g = new Game(dir))
            {
                battery = g.Battery(1, 0, 0, 1);
                fridge = g.Place(0, 0, 0, BlockIds.Fridge);
                furnace = g.Place(3, 0, 0, BlockIds.ElectricFurnace);
                charger = g.Place(3, 0, 3, BlockIds.Charger);
                stove = g.Place(6, 0, 0, BlockIds.ElectricStove);
                g.Put(fridge, 7, S(ItemIds.RawMeat, 4));
                g.Put(furnace, ContainerRules.MachineInSlot, S(ItemIds.Cassiterite, 33));
                g.Put(charger, 1, S(ItemIds.Chainsaw, 1, 123));
                g.Put(stove, Stoves.PotInputA, S(ItemIds.CookingPot));
                g.Put(stove, Stoves.ContentFirstA, S(ItemIds.Carrot, 2));
                g.Wait(() => g.Slots(fridge)[7].Data > 0 && Electrics.IsOn(g.Block(fridge)), "gekühlt");
                meat = g.Slots(fridge)[7].Data;
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => Electrics.PartOf(g.Block(fridge)) == ElectricPart.Fridge && Electrics.PartOf(g.Block(stove)) == ElectricPart.Stove, "Geräte stehen");
                Assert.True(g.Slots(fridge)[7] is { Id: ItemIds.RawMeat, Count: 4 } s && Math.Abs(s.Data - meat) < 300, "Kühlschrank");
                Assert.True(g.Slots(furnace)[ContainerRules.MachineInSlot] == S(ItemIds.Cassiterite, 33), "Elektroofen");
                Assert.True(g.Slots(charger)[1] == S(ItemIds.Chainsaw, 1, 123), "Ladestation");
                Assert.True(g.Slots(stove)[Stoves.PotInputA] == S(ItemIds.CookingPot) && g.Slots(stove)[Stoves.ContentFirstA] is { Id: ItemIds.Carrot, Count: 2 }, "Elektroherd");
                g.Server.SetBatteryForTest(battery, 1);
                g.Wait(() => Electrics.IsOn(g.Block(fridge)) && g.Info(fridge).Contains("Kühlt auf"), "kühlt weiter");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
