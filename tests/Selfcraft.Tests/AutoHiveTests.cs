using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Automatikbeute (<see cref="AutoHives"/>): Vorrat, Ablassen, Abfüllen in Eimer, Fass und Edelstahltank, Strom, Steuerkasten.</summary>
public static class AutoHiveTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

    private static ItemStack[] Full(int n) => [.. Enumerable.Repeat(Frames.Full, n), .. Enumerable.Repeat(Frames.Drawn, AutoHives.Combs - n)];

    private static ItemStack[] Slots(params ItemStack[] combs) => [.. combs, .. Enumerable.Repeat(ItemStack.Empty, AutoHives.Slots - combs.Length)];

    /// <summary>Eine bewohnte Automatikbeute; mit Strom steht rechts davon eine volle Batterie.</summary>
    private static BlockPos Stand(Game g, bool power = true, int dy = 0)
    {
        var at = g.At.Offset(0, dy, 0);
        g.Set((at, AutoHives.Make(0)));
        if (power) Battery(g, at.Offset(1, 0, 0));
        return at;
    }

    private static void Battery(Game g, BlockPos at)
    {
        g.Server.SetBlocks([(at, BlockIds.Battery)]);
        g.Wait(() => g.Block(at) != BlockIds.Air, "die Batterie steht");
        g.Server.SetBatteryForTest(at, 1);
    }

    private static int Liters(ItemStack[] slots) => slots[AutoHives.HoneySlot].Count;

    // ---------------- Regeln ----------------

    [Test]
    public static void TheReserveStaysAndTheRestRuns()
    {
        Assert.True(AutoHives.Reserve(0) == 1 && AutoHives.Reserve(12) == 2 && AutoHives.Reserve(48) == 7 && AutoHives.Reserve(108) == AutoHives.Combs - 1, "je kälter, desto mehr bleibt; eine gibt sie immer her");
        Assert.True(Wintering.ColdInYear(d => d < 10 ? -5 : 8, 108) is > 9.9 and < 10.1, "kalte Tage im Jahr");

        var slots = Slots(Full(5));
        int rest = 0;
        Assert.True(!AutoHives.Tap(slots, 5, ref rest) && slots[AutoHives.HoneySlot].IsEmpty, "bis zum Vorrat fließt nichts");
        Assert.True(AutoHives.Tap(slots, 2, ref rest) && slots.Count(Frames.IsFull) == 2 && Liters(slots) == 2 && rest == 250, $"drei Waben sind 2,25 l ({Liters(slots)}, {rest})");
        Assert.True(slots.Take(AutoHives.Combs).All(f => Frames.Of(f).Comb == 100), "die Waben bleiben ausgebaut");
        Assert.Equal(new HoneyTankView(22, 0), new HoneyTankView(Liters(slots) * 10 + rest / 100, 0), "das zeigt das Glas");

        slots = Slots([.. Enumerable.Repeat(Frames.FullOf(Honey.Heath), 8)]);
        slots[AutoHives.HoneySlot] = S(ItemIds.HoneyLiquid, 8, 0, Honey.Heath);
        rest = 500;
        Assert.True(AutoHives.Tap(slots, 1, ref rest) && Liters(slots) == 10 && rest == 0 && slots.Count(Frames.IsFull) == 6, "der Tank ist voll, die übrigen Waben bleiben");
        Assert.Equal(Honey.Heath, Honey.SortOf(slots[AutoHives.HoneySlot]), "die Sorte läuft mit");
        slots = Slots([Frames.FullOf(Honey.Heath), Frames.Full, Frames.FullOf(Honey.Lavender)]);
        slots[AutoHives.HoneySlot] = S(ItemIds.HoneyLiquid, 1, 0, Honey.Heath);
        rest = 500;
        AutoHives.Tap(slots, 1, ref rest);
        Assert.Equal(Honey.Meadow, Honey.SortOf(slots[AutoHives.HoneySlot]), "gemischt ist es Wiesenhonig");

        for (int tenths = 0; tenths <= 100; tenths += 25)
            for (int bucket = 0; bucket <= 11; bucket++)
            {
                var view = new HoneyTankView(tenths, bucket, 3, 4);
                Assert.Equal(view, HoneyTankView.Unpack(view.Pack()), "gepackt und zurück");
            }
        Assert.True(AutoHives.TankLine(new(35, 5)) == "3,5 l im Tank · 4 l im Eimer" && AutoHives.TankLine(new(100, 0)) == "10 l im Tank", AutoHives.TankLine(new(35, 5)));
    }

    [Test]
    public static void ItIsExpensiveButNotSimplyBigger()
    {
        double liters = AutoHives.MonthlyLiters;
        Console.WriteLine($"  Automatikbeute: {liters:0.0} l im Monat, {Colony.FlowersFor(AutoHives.Cap)} Blumen");
        Assert.True(liters > Colony.MonthlyYield(false, 1, true).Honey && liters < Colony.MonthlyYield(false, 3, true).Honey, "zwischen der kleinen und der großen Magazinbeute mit Schleuder");
        var recipe = Recipes.All.Single(r => r.Output.Id == BlockIds.AutoHive);
        Assert.True(recipe.Id == 3324 && recipe.Shape == "###/###/###", "füllt das ganze Raster");
        for (int facing = 0; facing < 4; facing++)
            foreach (bool on in new[] { false, true })
                foreach (bool bees in new[] { false, true })
                {
                    ushort id = AutoHives.Make(facing, on, bees);
                    Assert.True(AutoHives.Is(id) && Modern.FacingOf(id) == facing && Modern.IsOn(id) == on && Hives.IsInhabited(id) == bees && Bees.IsColony(id) == bees && Modern.ItemOf(id) == BlockIds.AutoHive,
                        $"Zustand {id - BlockIds.AutoHive}");
                    Assert.True(ContainerRules.KindOf(id) == ContainerKind.AutoHive && Swarms.IsEmptyHome(id) == !bees && !Hives.IsOpen(id) && Colony.CapOf(id) == AutoHives.Cap && Models.Block(id) is { Count: > 20 }, "Behälter und Form");
                    Assert.Equal(AutoHives.Make(facing, on, !bees), Hives.With(id, inhabited: !bees), "Ein- und Auszug ändern sonst nichts");
                }
        var page = Lexicon.Pages.First(p => p.Id == "guide:automatikbeute");
        Assert.True(page.Parts.SelectMany(p => p.Lines).Any(l => l.Contains($"{AutoHives.Watts:0} W")), "die Zahlen im Lexikon kommen aus dem Code");
    }

    // ---------------- Auf dem Server ----------------

    [Test]
    public static void HoneyRunsByItselfOnlyWithPower()
    {
        using var g = new Game();
        var at = g.At;
        g.Hold(S(BlockIds.AutoHive));
        g.Anna.RequestPlace(at);
        g.Wait(() => AutoHives.Is(g.Block(at)), "sie steht");
        Assert.True(g.Hive(at) is { Bees: 0 } empty && empty.Slots.Length == AutoHives.Slots && empty.Slots.Take(AutoHives.Combs).All(f => f == Frames.Drawn), "die Waben hängen schon");

        g.Hold(S(BlockIds.SkepBees));
        g.Anna.UseBlock(at);
        g.Wait(() => Hives.IsInhabited(g.Block(at)) && g.Have(BlockIds.Skep) == 1, "das Volk zieht um, der leere Korb bleibt");
        g.Server.SetHiveForTest(at, 30_000, Full(8));
        Assert.True(g.Hive(at) is { Note: HiveNote.NoPower } dark && dark.Slots.Count(Frames.IsFull) == 8 && Liters(dark.Slots) == 0, "ohne Strom läuft nichts ab");
        g.Wait(() => g.Line(at) == "Volk: sehr stark · 8 von 8 Waben voll · 0 l im Tank · kein Strom", g.Line(at));

        Battery(g, at.Offset(1, 0, 0));
        g.Wait(() => Modern.IsOn(g.Block(at)) && Liters(g.Hive(at).Slots) == 5, "mit Strom läuft alles über dem Vorrat in den Tank");
        var hive = g.Hive(at);
        Assert.True(hive.Slots.Count(Frames.IsFull) == 1 && hive.Slots.Take(AutoHives.Combs).All(f => Frames.Of(f).Comb == 100), "eine volle Wabe bleibt, alle sind ausgebaut");
        g.Wait(() => g.Line(at).Contains("5,2 l im Tank"), g.Line(at));

        // Eimer an den Hahn und wieder ab
        g.Hold(S(ItemIds.Bucket));
        g.Anna.UseBlock(at);
        g.Wait(() => g.Have(ItemIds.Bucket) == 0 && g.Hive(at).Slots[AutoHives.BucketSlot].Id == ItemIds.BucketHoney, "der Eimer hängt und ist nicht mehr leer");
        g.Wait(() => g.Line(at).Contains("5 l im Eimer"), g.Line(at));
        Assert.Equal(new HoneyTankView(2, 6), AutoHives.TankOf(g.Anna.Displays[at]), "alle sehen Tank und Eimer");
        g.Anna.UseBlock(at);
        g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.BucketHoney && Barrels.LitersIn(g.Anna.Inventory[0]) == 5, "mit leerer Hand abgenommen");
        Assert.True(g.Hive(at).Slots[AutoHives.BucketSlot].IsEmpty && g.Have(ItemIds.Beeswax) == 0, "kein Wachs");
        g.Hold(S(ItemIds.BucketWater));
        g.Anna.UseBlock(at);
        g.Server.PassDaysForTest(0.01);
        Assert.True(g.Hive(at).Slots[AutoHives.BucketSlot].IsEmpty && g.Have(ItemIds.BucketWater) == 1, "Wasser hängt hier niemand an");

        // abbauen: Der Eimer fällt, die Waben gehören zum Gehäuse
        g.Hold(S(ItemIds.Bucket));
        g.Anna.UseBlock(at);
        g.Wait(() => !g.Hive(at).Slots[AutoHives.BucketSlot].IsEmpty, "wieder ein Eimer");
        g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        g.Anna.RequestBreak(at);
        g.Wait(() => g.Block(at) == BlockIds.Air && g.Have(BlockIds.AutoHive) + g.Loose(BlockIds.AutoHive) == 1, "die Beute kommt als Ganzes mit");
        Assert.True(g.Have(ItemIds.HiveFrame) + g.Loose(ItemIds.HiveFrame) + g.Have(ItemIds.Honeycomb) + g.Loose(ItemIds.Honeycomb) == 0, "keine Rähmchen, keine Waben");
    }

    [Test]
    public static void HoneyFlowsIntoBarrelAndSteelTankAndIsSaved()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos at = default, tank = default, barrel = default, second = default;
        try
        {
            using (var g = new Game(dir))
            {
                // hinten hinaus über drei Rohre in den Edelstahltank
                at = Stand(g);
                tank = at.Offset(-2, 0, 0);
                g.Set((at.Offset(0, 0, -1), BlockIds.WaterPipe), (at.Offset(-1, 0, -1), BlockIds.WaterPipe), (at.Offset(-2, 0, -1), BlockIds.WaterPipe), (tank, BlockIds.Tank), (tank.Offset(0, 1, 0), BlockIds.TankTop));
                g.Server.SetHiveForTest(at, 30_000, Full(8));
                g.Hive(at);
                g.Wait(() => g.Server.ContainerSlotsForTest(tank)[0] is { Id: ItemIds.HoneyLiquid, Count: 5 }, "fünf Liter im Edelstahltank");
                // lange fort: Mit Strom sammelt sie weiter, alles läuft in den Tank
                g.Server.PassDaysForTest(27);
                var hive = g.Hive(at);
                int liters = g.Server.ContainerSlotsForTest(tank)[0].Count;
                double most = AutoHives.MonthlyLiters * 3 + 6;
                Assert.True(liters > most * 0.6 && liters <= most, $"drei Monate später sind es {liters} l (höchstens {most:0})");
                Assert.True(hive.Slots.Count(Frames.IsFull) >= 1 && Liters(hive.Slots) <= 1, "der Vorrat steht");

                // eine zweite auf einem Fass, ohne Strom, der Honig war schon im Tank
                second = g.P(4, 1, -4);
                barrel = second.Offset(0, -1, 0);
                g.Set((barrel, BlockIds.Barrel), (second, AutoHives.Make(0)));
                g.Server.SetHiveForTest(second, 30_000, [.. Full(3), S(ItemIds.HoneyLiquid, 7, 0, Honey.Heath)]);
                g.Hive(second);
                g.Wait(() => g.Server.ContainerSlotsForTest(barrel)[Barrels.LiquidSlot] is { Id: ItemIds.HoneyLiquid, Count: 7, Extra: Honey.Heath }, "läuft auch ohne Strom ins Fass darunter");
                // im Fass ist etwas anderes: Der Honig bleibt oben
                g.Server.PutInContainerForTest(barrel, Barrels.LiquidSlot, S(ItemIds.WaterLiquid, 5));
                g.Server.SetHiveForTest(second, 30_000, [.. Full(3), S(ItemIds.HoneyLiquid, 7, 0, Honey.Heath)]);
                Assert.True(Liters(g.Hive(second).Slots) == 7 && g.Server.ContainerSlotsForTest(barrel)[Barrels.LiquidSlot].Id == ItemIds.WaterLiquid, "Wasser und Honig mischen sich nicht");
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => AutoHives.Is(g.Block(at)) && AutoHives.Is(g.Block(second)), "beide stehen nach dem Laden");
                Assert.True(g.Hive(at).Bees > 25_000 && g.Hive(second) is var kept && kept.Bees > 25_000 && kept.Slots[AutoHives.HoneySlot] is { Count: 7, Extra: Honey.Heath }, "Völker und Honig sind gespeichert");
                g.Wait(() => Modern.IsOn(g.Block(at)), "der Strom auch");
            }
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }

    [Test]
    public static void FullTankWinterAndFeeding()
    {
        using var g = new Game();
        var at = Stand(g);
        g.Wait(() => g.Server.HiveForTest(at) is not null, "sie steht");
        g.Server.SetHiveForTest(at, 30_000, [.. Full(4), S(ItemIds.HoneyLiquid, 10)]);
        g.Wait(() => g.Hive(at).Note == HiveNote.TankFull, "voll und kein Eimer da");
        Assert.True(g.Hive(at).Slots.Count(Frames.IsFull) >= 4, "die Waben bleiben voll");
        g.Wait(() => g.Line(at).EndsWith("Tank voll"), g.Line(at));

        // im ewigen Frost bleibt fast alles für das Volk
        g.Server.AirTemperatureForTest = -4;
        g.Server.SetHiveForTest(at, 30_000, Full(8));
        g.Wait(() => g.Hive(at).Slots.Count(Frames.IsFull) == 7, "nur eine Wabe läuft ab");
        g.Server.SetHiveForTest(at, 30_000, Full(1));
        Assert.Equal(HiveNote.LowStores, g.Hive(at).Note, "zu wenig für den Winter");
        g.Hold(Barrels.Bucket(ItemIds.HoneyLiquid, 10));
        g.Anna.UseBlock(at);
        g.Wait(() => g.Hive(at) is var fed && fed.Slots.Sum(f => Frames.Of(f).Honey) > 700, "der Honigeimer geht in die Waben, nicht an den Hahn");
        Assert.True(g.Hive(at).Slots[AutoHives.BucketSlot].IsEmpty, "kein Eimer am Hahn");
        // Stiche gibt es hier nie
        g.Server.HiveStingForTest = 1;
        g.Wait(() => g.Anna.Stats is not null, "Leben");
        float health = g.Anna.Stats!.Health;
        g.Hold(S(ItemIds.Bucket));
        g.Anna.UseBlock(at);
        g.Wait(() => !g.Hive(at).Slots[AutoHives.BucketSlot].IsEmpty, "Eimer angehängt");
        Assert.True(g.Anna.Stats!.Health > health - 0.5f, "niemand wird gestochen");
    }

    [Test]
    public static void TheControlBoxCountsHoneyCombsAndBees()
    {
        using var g = new Game();
        var at = Stand(g, power: false);
        var box = at.Offset(-1, 0, 0);
        g.Server.SetBlocks([(box.Offset(0, 0, -1), BlockIds.Planks), (box, Controls.Box(ControlCondition.Stock, false, false, 0))]); // er hängt an der Wand
        g.Wait(() => Controls.IsBox(g.Block(box)), "der Steuerkasten steht");
        Battery(g, box.Offset(-1, 0, 0));
        g.Server.SetHiveForTest(at, 30_000, [.. Full(1), S(ItemIds.HoneyLiquid, 4), Barrels.Bucket(ItemIds.HoneyLiquid, 10)]);
        g.Hive(at);
        string? Says(ushort item)
        {
            g.Server.SetControlRuleForTest(box, new(ControlCondition.Stock, true, false, item, 8, 0));
            g.Server.HiveForTest(at);
            return g.Server.FurnaceInfoForTest(box);
        }
        g.Wait(() => Says(ItemIds.BucketHoney) == "Da: 14 l Honig", "der Kasten hat Strom und zählt Tank und Eimer");
        g.Wait(() => Controls.IsMet(g.Block(box)), "mehr als acht Liter: die Regel trifft zu");
        g.Wait(() => Says(ItemIds.Honeycomb) == "Da: 1 volle Waben", "die Waben");
        g.Wait(() => Says(BlockIds.Skep) is "Da: 30 Tausend Bienen" or "Da: 29 Tausend Bienen", "das Volk: " + Says(BlockIds.Skep));
        g.Wait(() => Controls.IsMet(g.Block(box)), "stark genug");
        g.Wait(() => Says(ItemIds.Flour) == "Keine Truhe und kein Lager daneben", "Mehl hat sie keines");
    }
}
