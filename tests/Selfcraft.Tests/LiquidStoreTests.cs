using Selfcraft.Core.Content;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Flüssigkeiten im Lagersystem: zählen, zapfen, gießen, Ein- und Auslass, Aufträge. Kein Liter darf doppelt sein oder verschwinden.</summary>
public static class LiquidStoreTests
{
    private const ushort Up = PipeIds.Link + 2; // der Anschluss sitzt auf der Leitung, das Gefäß steht darüber

    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

    private static ItemStack Bucket(ushort liquid, int liters = 10) => Barrels.Bucket(liquid, liters);

    /// <summary>Lagerkontor, Truhe, Leitung und zwei Fässer über ihren Anschlüssen; Anna (und Ben) davor.</summary>
    private static (BlockPos Board, BlockPos Chest, BlockPos A, BlockPos B) Yard(PipelineRig g, bool ben = false)
    {
        var y = (Board: g.P(0, 1), Chest: g.P(1, 1), A: g.P(2, 2), B: g.P(3, 2));
        g.Build((g.P(0), BlockIds.StoragePipe), (g.P(1), BlockIds.StoragePipe), (g.P(2), BlockIds.StoragePipe), (g.P(3), BlockIds.StoragePipe), (y.Board, BlockIds.Terminal3), (y.Chest, BlockIds.Chest),
            (g.P(2, 1), Up), (g.P(3, 1), Up), (y.A, BlockIds.Barrel), (y.B, BlockIds.Barrel));
        g.Stand(g.Anna, "Anna", g.P(0, 1, -2));
        if (ben)
        {
            g.Ben = g.Join("Ben");
            g.Wait(() => g.Ben.World.HasChunk(g.At.Chunk) && g.Server.PositionForTest("Ben") is not null, "Ben ist da");
            g.Stand(g.Ben, "Ben", g.P(1, 1, -2));
            g.Wait(() => g.Ben.World.GetBlock(y.Board) != BlockIds.Air, "Ben sieht das Brett");
        }
        return y;
    }

    private static long Stored(PipelineRig g, BlockPos board, ushort liquid) => g.Server.LiquidsForTest(board).GetValueOrDefault(liquid);

    private static long Shown(PipelineRig g, ushort liquid) => g.Anna.Terminal?.Entries.Where(e => e.ItemId == liquid).Sum(e => e.Count) ?? -1;

    /// <summary>Ein Ding aus dem Gepäck an den Mauszeiger.</summary>
    private static void Grab(PipelineRig g, string name, int slot, ItemStack stack)
    {
        var who = name == "Anna" ? g.Anna : g.Ben!;
        g.Give(name, slot, stack);
        who.ClickSlot(SlotArea.Inventory, slot, 0);
        g.Wait(() => who.Cursor.Id == stack.Id, $"{name} hat es am Mauszeiger");
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void EveryLiquidFitsEveryVesselAndComesBackWhole()
    {
        var liquids = ItemRegistry.All.Where(d => Barrels.IsLiquid(d.Id) && Barrels.Bucket(d.Id, 1).Id is not (0 or ItemIds.Bucket)).Select(d => d.Id).ToList();
        Assert.True(liquids.Count >= 8 && liquids.Contains(ItemIds.WaterLiquid) && liquids.Contains(ItemIds.MilkLiquid), $"Flüssigkeiten ({liquids.Count})");
        foreach (ushort liquid in liquids)
        {
            var full = Bottles.Of(liquid, 1, 3);
            Assert.True(Bottles.IsFull(full.Id) && Bottles.Liquid(full) == liquid && full.Hue == 3, $"{ItemRegistry.Get(liquid).Name}: in der Flasche ({full})");
            var back = Scoops.AsBucket(full);
            Assert.True(Barrels.LiquidIn(back.Id) == liquid && Barrels.LitersIn(back) == 1, $"{ItemRegistry.Get(liquid).Name}: wieder heraus ({back})");
            Assert.True(Scoops.Back(full, Barrels.Bucket(0, 0)) is { Id: KilnIds.Bottle, Hue: 3 }, "die leere Flasche behält ihre Farbe");
            Assert.Equal(liquid, LiquidBook.CrafterRecipes().Single(r => r.Needs[1].Variants[0] == liquid).Recipe.Inputs[1], "ein Auftrag kann sie zapfen");
            Assert.Equal(ItemCategory.Liquid, ItemCategories.Of(liquid), "steht im Reiter der Flüssigkeiten");
        }
        Assert.True(!ItemCategories.Tabs.Contains(ItemCategory.Liquid), "keine Regel für Truhen");
        Assert.True(Scoops.Liters(ItemIds.Bucket) == 10 && Scoops.Liters(KilnIds.Bottle) == 1 && Scoops.Liters(Stowage.Jug) == Stowage.JugLiters && Scoops.Liters(ItemIds.Stick) == 0, "was sie fassen");
        Assert.True(!Scoops.Is(S(KilnIds.Bottle, 1, 900)), "eine heiße Flasche nicht");
    }

    [Test]
    public static void ThePlannerDrawsTheBucketItNeeds()
    {
        static CraftPlanner Planner(params (ushort Id, long Count)[] stock) => new(stock.Select(s => new KeyValuePair<ushort, long>(s.Id, s.Count)), new HashSet<ToolKind>());
        var steps = new List<CraftStep>();
        Assert.True(Planner((ItemIds.Flour, 2), (ItemIds.Bucket, 1), (ItemIds.WaterLiquid, 50)).Make(ItemIds.Dough, 1, steps), "Teig aus Mehl, leerem Eimer und Wasser im Fass");
        Assert.True(steps.Any(s => LiquidBook.IsDraw(s.Recipe.Recipe)), "erst zapfen");
        Assert.True(!Planner((ItemIds.Flour, 2), (ItemIds.Bucket, 1), (ItemIds.WaterLiquid, 9)).Fits(ItemIds.Dough, 1), "neun Liter sind kein Eimer");
        Assert.True(!Planner((ItemIds.Flour, 2), (ItemIds.WaterLiquid, 50)).Fits(ItemIds.Dough, 1), "ohne Eimer nicht");
        Assert.True(!Recipes.All.Any(LiquidBook.IsDraw), "im Raster gibt es das Rezept nicht");
    }

    // ---------------- Am Brett ----------------

    [Test]
    public static void TheBoardCountsPoursAndDraws()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 30);
        g.OpenBoard(g.Anna, y.Board);
        g.Wait(() => Shown(g, ItemIds.WaterLiquid) == 30, "30 l Wasser im Lager");

        // ein voller Eimer Milch läuft in das leere Fass, nicht ins Wasser
        Grab(g, "Anna", 0, Bucket(ItemIds.MilkLiquid));
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 3);
        g.Wait(() => Shown(g, ItemIds.MilkLiquid) == 10 && g.Anna.Cursor.Id == ItemIds.Bucket, "10 l Milch, der Eimer ist leer");
        Assert.True(g.Server.VesselForTest(y.A) is { Id: ItemIds.WaterLiquid, Count: 30 } && g.Server.VesselForTest(y.B) is { Id: ItemIds.MilkLiquid, Count: 10 }, "nichts gemischt");

        // ein Liter heraus, dann der Rest, dann wieder hinein
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 4);
        g.Wait(() => Shown(g, ItemIds.WaterLiquid) == 29 && Barrels.LitersIn(g.Anna.Cursor) == 1, "ein Liter im Eimer");
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 3);
        g.Wait(() => Shown(g, ItemIds.WaterLiquid) == 30 && g.Anna.Cursor.Id == ItemIds.Bucket, "zurückgegossen");
        g.Anna.ClickSlot(SlotArea.Inventory, 0, 0);
        g.Wait(() => g.Anna.Cursor.IsEmpty, "Eimer im Gepäck");

        // freier Zeiger: Das leere Gefäß kommt aus dem Gepäck, der größte zuerst
        g.Give("Anna", 1, S(KilnIds.Bottle) with { Hue = 2 });
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 2);
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.BucketWater) == 1 && Shown(g, ItemIds.WaterLiquid) == 20, "ein Eimer Wasser im Gepäck");
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 0);
        g.Wait(() => g.Anna.Cursor is { Id: PipeIds.BottleFull, Hue: 2 } && Shown(g, ItemIds.WaterLiquid) == 19, "dann die Flasche am Mauszeiger");
        g.Anna.TerminalClick(0, 0, 3);
        g.Wait(() => g.Anna.Cursor is { Id: KilnIds.Bottle, Hue: 2 } && Shown(g, ItemIds.WaterLiquid) == 20, "auch auf die leere Fläche gegossen");
        Assert.Equal(30L, Stored(g, y.Board, ItemIds.WaterLiquid) + PipelineRig.Carried(ItemIds.WaterLiquid, g.Anna), "kein Liter fehlt");

        // ohne jedes leere Gefäß geschieht nichts
        g.Server.ClearInventoryForTest("Anna");
        g.Anna.ClickSlot(SlotArea.Inventory, 5, 0);
        g.Wait(() => g.Anna.Cursor.IsEmpty, "Zeiger frei");
        g.Server.ClearInventoryForTest("Anna");
        g.Wait(() => g.Anna.Inventory.CountOf(KilnIds.Bottle) == 0, "nichts mehr da");
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 0);
        g.Ticks(10);
        Assert.True(g.Anna.Cursor.IsEmpty && Stored(g, y.Board, ItemIds.WaterLiquid) == 20, "kein Gefäß, kein Wasser");
        g.Put(y.Chest, 0, S(ItemIds.Bucket, 2));
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 0);
        g.Wait(() => g.Anna.Cursor.Id == ItemIds.BucketWater && g.In(y.Chest, ItemIds.Bucket) == 1, "der Eimer kommt aus dem Lager");
    }

    [Test]
    public static void TwoPlayersAtOnceShareTheSameLiters()
    {
        using var g = new PipelineRig();
        var y = Yard(g, ben: true);
        g.OpenBoard(g.Anna, y.Board);
        g.OpenBoard(g.Ben!, y.Board);
        for (int round = 0; round < 6; round++)
        {
            g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 10 + round);
            g.Server.FillVesselForTest(y.B, ItemIds.WaterLiquid, 0);
            Grab(g, "Anna", 0, S(ItemIds.Bucket));
            Grab(g, "Ben", 0, S(ItemIds.Bucket));
            g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 3);
            g.Ben!.TerminalClick(ItemIds.WaterLiquid, 0, 3);
            g.Wait(() => g.Anna.Cursor.Id == ItemIds.BucketWater || g.Ben.Cursor.Id == ItemIds.BucketWater, "einer hat Wasser");
            g.Ticks(6);
            Assert.Equal(10L + round, Stored(g, y.Board, ItemIds.WaterLiquid) + PipelineRig.Carried(ItemIds.WaterLiquid, g.Anna, g.Ben), $"Runde {round}: gleich viel Wasser");
            // und beide gleichzeitig zurück
            g.Anna.TerminalClick(0, 0, 3);
            g.Ben.TerminalClick(0, 0, 3);
            g.Wait(() => Stored(g, y.Board, ItemIds.WaterLiquid) == 10 + round, "alles wieder im Fass");
            g.Ticks(4);
            Assert.Equal(0L, PipelineRig.Carried(ItemIds.WaterLiquid, g.Anna, g.Ben), "beide Eimer leer");
            g.Anna.ClickSlot(SlotArea.Inventory, 0, 0);
            g.Ben.ClickSlot(SlotArea.Inventory, 0, 0);
            g.Wait(() => g.Anna.Cursor.IsEmpty && g.Ben.Cursor.IsEmpty, "Eimer weggelegt");
        }
    }

    [Test]
    public static void AFullStoreTakesOnlyWhatFits()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 47);
        g.Server.FillVesselForTest(y.B, ItemIds.MilkLiquid, 50);
        g.OpenBoard(g.Anna, y.Board);
        Grab(g, "Anna", 0, Bucket(ItemIds.WaterLiquid));
        g.Anna.TerminalClick(0, 0, 3);
        g.Wait(() => g.Server.VesselForTest(y.A).Count == 50 && Barrels.LitersIn(g.Anna.Cursor) == 7, "drei Liter gehen hinein, sieben bleiben im Eimer");
        g.Anna.TerminalClick(0, 0, 3);
        g.Wait(() => g.Chats.Any(c => c.Contains("hat Platz für")), "voll: Meldung");
        Assert.True(g.Server.VesselForTest(y.A).Count == 50 && Barrels.LitersIn(g.Anna.Cursor) == 7, "und nichts verschüttet");
        // Ein angesetztes Fass rührt das Lager nicht an
        g.Server.FillVesselForTest(y.B, ItemIds.WaterLiquid, 20);
        g.Put(y.B, Barrels.InputSlot, S(ItemIds.Wheat, 8));
        g.Ticks(3);
        Assert.Equal(50L, Stored(g, y.Board, ItemIds.WaterLiquid), "das Fass mit Zutat zählt nicht");
        // ein Stapel Flaschen bei vollem Gepäck
        g.Anna.ClickSlot(SlotArea.Inventory, 0, 0);
        g.Wait(() => g.Anna.Cursor.IsEmpty, "weg");
        Grab(g, "Anna", 0, S(KilnIds.Bottle, 2));
        for (int i = 0; i < g.Anna.Inventory.Size; i++) g.Server.SetSlotForTest("Anna", i, S(BlockIds.Stone, ItemRegistry.MaxStack(BlockIds.Stone)));
        g.Wait(() => Enumerable.Range(0, 10).All(i => g.Anna.Inventory[i].Id == BlockIds.Stone), "Gepäck voll");
        g.Anna.TerminalClick(ItemIds.WaterLiquid, 0, 3);
        g.Ticks(6);
        Assert.True(g.Anna.Cursor is { Id: KilnIds.Bottle, Count: 2 } && Stored(g, y.Board, ItemIds.WaterLiquid) == 50, "für das volle Gefäß ist kein Platz, also fließt nichts");
    }

    [Test]
    public static void BreakingTheLinkLeavesTheLiquidInTheBarrel()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 30);
        g.Server.FillVesselForTest(y.B, ItemIds.WaterLiquid, 12);
        Assert.Equal(42L, Stored(g, y.Board, ItemIds.WaterLiquid), "beide Fässer");
        g.Server.SetBlocks((g.P(2, 1), BlockIds.Air));
        g.Wait(() => g.Block(g.P(2, 1)) == BlockIds.Air, "Anschluss weg");
        Assert.True(Stored(g, y.Board, ItemIds.WaterLiquid) == 12 && g.Server.VesselForTest(y.A).Count == 30, "das Wasser ist noch im Fass");
        g.Server.SetBlocks((g.P(2, 1), BlockIds.StoragePipe));
        g.Ticks(3);
        Assert.Equal(12L, Stored(g, y.Board, ItemIds.WaterLiquid), "eine bloße Leitung schließt kein Fass an");
        // zwei Anschlüsse am selben Fass zählen es einmal
        g.Server.SetBlocks((g.P(2, 1), Up), (g.P(2, 0, 1), BlockIds.StoragePipe), (g.P(2, 1, 1), BlockIds.StoragePipe), (g.P(2, 2, 1), (ushort)(PipeIds.Link + 5)));
        g.Wait(() => PipeIds.IsTap(g.Block(g.P(2, 2, 1))), "zweiter Anschluss");
        Assert.Equal(42L, Stored(g, y.Board, ItemIds.WaterLiquid), "einmal gezählt");
    }

    [Test]
    public static void RestartKeepsLitersAndSettings()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos at;
        var tap = new BlockPos();
        try
        {
            using (var g = new PipelineRig(dir) { Keep = true })
            {
                at = g.At;
                var y = Yard(g);
                tap = g.P(0, 0, 1);
                g.Build((tap, (ushort)(PipeIds.Outlet + 4)));
                g.Server.SetTapForTest(tap, ItemIds.MilkLiquid, 35);
                g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 33);
                g.Server.FillVesselForTest(y.B, ItemIds.MilkLiquid, 21);
                g.Ticks(3);
            }
            using (var g = new PipelineRig(dir, at) { Keep = true })
            {
                var all = g.Server.LiquidsForTest(g.P(0, 1));
                Assert.True(all.GetValueOrDefault(ItemIds.WaterLiquid) == 33 && all.GetValueOrDefault(ItemIds.MilkLiquid) == 21, $"alles noch da ({string.Join(", ", all)})");
                Assert.Equal((ItemIds.MilkLiquid, 35), g.Server.TapForTest(tap), "die Einstellung des Auslasses");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void MilkKeepsItsDateOnEveryWay()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        g.Give("Anna", 0, Bucket(ItemIds.MilkLiquid));
        g.Wait(() => Farming.IsStamped(g.Anna.Inventory[0]), "die Milch hat ihre Frist");
        g.Server.PassDaysForTest(1); // einen Tag alt
        g.OpenBoard(g.Anna, y.Board);
        g.Anna.ClickSlot(SlotArea.Inventory, 0, 0);
        g.Wait(() => g.Anna.Cursor.Id == ItemIds.BucketMilk, "am Mauszeiger");
        var before = g.Anna.Cursor;
        g.Anna.TerminalClick(0, 0, 3);
        g.Wait(() => Shown(g, ItemIds.MilkLiquid) == 10, "im Lager");
        g.Anna.TerminalClick(ItemIds.MilkLiquid, 0, 3);
        g.Wait(() => g.Anna.Cursor.Id == ItemIds.BucketMilk, "wieder im Eimer");
        Assert.Equal(Barrels.SpoilStamp(before), Barrels.SpoilStamp(g.Anna.Cursor), "dieselbe Frist");
        g.Anna.TerminalClick(0, 0, 3);
        g.Wait(() => Shown(g, ItemIds.MilkLiquid) == 10, "wieder im Lager");
        g.Server.PassDaysForTest(12);
        // Im Fass wird Milch wie bisher nur sauer und bleibt stehen; gezapft ist sie sofort verdorben, das Lager macht sie nicht wieder frisch
        g.Ticks(30);
        Assert.Equal(10L, Stored(g, y.Board, ItemIds.MilkLiquid), "saure Milch steht noch im Fass");
        g.Anna.TerminalClick(ItemIds.MilkLiquid, 0, 3);
        g.Wait(() => !g.Anna.Cursor.IsEmpty, "gezapft");
        g.Anna.ClickSlot(SlotArea.Inventory, 1, 0);
        g.Wait(() => g.Anna.Cursor.IsEmpty && g.Anna.Inventory[1] is { IsEmpty: false } old && old.Id != ItemIds.BucketMilk, "verdorben");
    }

    // ---------------- Einlass, Auslass, Rezepte, Aufträge ----------------

    [Test]
    public static void IntakeAndOutletMoveWithoutLoss()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        var (into, tank) = (g.P(-2, 0), g.P(0, 0, 2));
        g.Build((g.P(-1), (ushort)(PipeIds.Outlet + 1)), (into, BlockIds.Barrel), (g.P(0, 0, 1), (ushort)(PipeIds.Intake + 4)), (tank, BlockIds.Barrel));
        g.Server.FillVesselForTest(tank, ItemIds.WaterLiquid, 50);
        g.Server.SetTapForTest(g.P(-1), ItemIds.WaterLiquid, 25);
        long All() => g.Server.LitersForTest(y.Board, ItemIds.WaterLiquid, into, tank);
        g.Wait(() => { Assert.Equal(50L, All(), "unterwegs fehlt nichts"); return g.Server.VesselForTest(into).Count == 25 && g.Server.VesselForTest(tank).IsEmpty; }, "25 l ins Fass, der Rest ins Lager");
        g.Ticks(40);
        Assert.True(Stored(g, y.Board, ItemIds.WaterLiquid) == 25 && g.Server.VesselForTest(into).Count == 25, "mehr als eingestellt gibt er nicht");
        // Saft, der noch gären will, lässt der Einlass stehen, bis man genau ihn wählt
        ushort juice = Barrels.LiquidIn(ItemIds.BucketGrapeJuice);
        g.Server.FillVesselForTest(tank, juice, 20);
        g.Ticks(50);
        Assert.Equal(20, g.Server.VesselForTest(tank).Count, "der Saft darf gären");
        g.Server.SetTapForTest(g.P(0, 0, 1), juice, 0);
        g.Wait(() => g.Server.VesselForTest(tank).IsEmpty && Stored(g, y.Board, juice) == 20, "gewählt: geholt");
        // ohne Lagerkontor steht alles still
        g.Server.SetBlocks((y.Board, BlockIds.Terminal2));
        g.Server.FillVesselForTest(tank, juice, 10);
        g.Ticks(50);
        Assert.Equal(10, g.Server.VesselForTest(tank).Count, "nur mit Lagerkontor");
    }

    [Test]
    public static void TheStoreFeedsAndTakesPipedWater()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        // Auslass → Rohr → Einlass eines zweiten Lagers: Was hier fehlt, kommt dort an
        var (other, far) = (g.P(-2, 1, 3), g.P(-3, 1, 3));
        g.Build((g.P(-1), (ushort)(PipeIds.Outlet + 1)), (g.P(-2), BlockIds.WaterPipe), (g.P(-2, 0, 1), BlockIds.WaterPipe), (g.P(-2, 0, 2), (ushort)(PipeIds.Intake + 5)),
            (g.P(-2, 0, 3), BlockIds.StoragePipe), (g.P(-3, 0, 3), Up), (other, BlockIds.Terminal3), (far, BlockIds.Barrel));
        g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 40);
        g.Server.SetTapForTest(g.P(-1), ItemIds.WaterLiquid, 0);
        long least = 40, most = 0;
        g.Wait(() =>
        {
            long now = g.Server.LitersForTest(y.Board, ItemIds.WaterLiquid, far);
            (least, most) = (System.Math.Min(least, now), System.Math.Max(most, now));
            return g.Server.VesselForTest(far).Count >= 39;
        }, "das Wasser ist im anderen Lager", 120000);
        g.Ticks(60);
        Assert.True(least >= 39 && most <= 40, $"unterwegs höchstens ein angebrochener Liter ({least} bis {most} l)");
        Assert.True(Stored(g, y.Board, ItemIds.WaterLiquid) + Stored(g, other, ItemIds.WaterLiquid) is >= 39 and <= 40, "am Ende stimmt die Summe");
    }

    [Test]
    public static void ARecipeAtTheBoardDrawsItsBucket()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 15);
        g.Put(y.Chest, 0, S(ItemIds.Flour, 4));
        g.Put(y.Chest, 1, S(ItemIds.Bucket, 1));
        g.OpenBoard(g.Anna, y.Board);
        var dough = Recipes.All.First(r => r.Output.Id == ItemIds.Dough && r.Inputs.Contains(ItemIds.Flour));
        g.Anna.FillRecipe(dough.Id);
        g.Wait(() => g.Server.VesselForTest(y.A).Count == 5 && g.In(y.Chest, ItemIds.Bucket) == 0 && g.In(y.Chest, ItemIds.Flour) == 3, "Mehl und ein gezapfter Eimer liegen im Raster");
        g.Anna.ClickSlot(SlotArea.Output, 0, 0);
        g.Wait(() => g.Anna.Cursor.Id == ItemIds.Dough, "Teig");
        g.Anna.FillRecipe(dough.Id);
        g.Ticks(10);
        Assert.Equal(5, g.Server.VesselForTest(y.A).Count, "der angebrochene Eimer reicht noch, es wird nichts nachgezapft");
    }

    [Test]
    public static void AnOrderTakesLiquidFromTheBarrel()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        g.Build((g.P(0, 2), Cells.Crafter), (g.P(1, 2), BlockIds.Battery));
        g.Server.SetBatteryForTest(g.P(1, 2), 1);
        g.Wait(() => Electrics.IsOn(g.Block(g.P(0, 2))), "der Fertiger hat Strom");
        g.Server.FillVesselForTest(y.A, ItemIds.WaterLiquid, 15);
        g.Put(y.Chest, 0, S(ItemIds.Flour, 4));
        g.Put(y.Chest, 1, S(ItemIds.Bucket, 1));
        g.Server.OrderForTest(g.P(0, 2), ItemIds.Dough, 4);
        g.Wait(() => g.In(y.Chest, ItemIds.Dough) == 4, "viermal Teig", 60000);
        g.Wait(() => g.Slots(g.P(0, 2)).All(s => s.IsEmpty), "der Fertiger ist leer");
        int inBuckets = g.Slots(y.Chest).Where(s => s.Id == ItemIds.BucketWater).Sum(s => Barrels.LitersIn(s) * s.Count), buckets = g.In(y.Chest, ItemIds.BucketWater) + g.In(y.Chest, ItemIds.Bucket);
        Assert.Equal(1, buckets, "der Eimer ist wieder da");
        Assert.Equal(11L, Stored(g, y.Board, ItemIds.WaterLiquid) + inBuckets, "vier Liter sind im Teig, sonst fehlt keiner");
    }

    [Test]
    public static void TheBottleWorksLikeASmallBucket()
    {
        using var g = new PipelineRig();
        var y = Yard(g);
        g.Server.FillVesselForTest(y.A, ItemIds.MilkLiquid, 20);
        g.Give("Anna", 0, S(KilnIds.Bottle) with { Hue = 4 });
        g.Anna.SelectSlot(0);
        g.Stand(g.Anna, "Anna", g.P(2, 2, -2));
        g.Anna.UseBlock(y.A);
        g.Wait(() => g.Anna.Inventory[0] is { Id: PipeIds.BottleMilk, Hue: 4 } && g.Server.VesselForTest(y.A).Count == 19, "ein Liter Milch");
        g.Anna.UseBlock(y.A);
        g.Wait(() => g.Anna.Inventory[0] is { Id: KilnIds.Bottle, Hue: 4 } && g.Server.VesselForTest(y.A).Count == 20, "und zurück");
        Assert.True(Lexicon.Guides.Any(p => p.Id == "guide:lagerfluessig") && Lexicon.Guides.Any(p => p.Id == "guide:rohrpost"), "zwei Seiten im Lexikon");
    }
}
