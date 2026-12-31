using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Dreschmaschine und Feldwinde (<see cref="FieldMachines"/>).</summary>
public static class FieldMachineTests
{
    private static ItemStack S(ushort id, int count = 1, int worn = 0) => new(id, count, worn);

    private static readonly ushort Wheat = FieldItems.Sheaf(0);

    private static ItemStack[] Slots(params ItemStack[] first) => [.. first, .. new ItemStack[FieldMachines.ThresherSlots - first.Length]];

    private static int Count(IEnumerable<ItemStack> slots, ushort id) => slots.Where(s => s.Id == id).Sum(s => s.Count);

    [Test]
    public static void ThresherRulesAndMarker()
    {
        Assert.True(!FieldMachines.Threshes(Slots()) && FieldMachines.Threshes(Slots(S(Wheat))), "nur mit Garben");
        int full = ItemRegistry.MaxStack(ItemIds.DryGrass);
        ushort alien = BlockIds.Stone;
        Assert.True(!FieldMachines.Threshes(Slots(S(Wheat), S(alien), S(alien), S(alien), S(ItemIds.DryGrass, full))), "ohne Platz läuft nichts durch");
        foreach (var crop in FieldItems.Crops)
            Assert.True(FieldMachines.ThreshedFrom(crop).Length <= FieldMachines.ThresherSlots - 1, $"{crop.Name}: alles hat sein Feld");
        Assert.True(ItemCatalog.ProcessesFor(Farming.Rye.Seed).Any(p => p.Station == ContainerKind.Thresher && p is { NeedsFire: false, Verb: "dreschen", StationBlock: BlockIds.Thresher }), "das Nachschlagewerk nennt sie");
        for (int crop = 0; crop < FieldItems.Crops.Count; crop++)
        {
            var v = FieldMachines.Thresher(FieldMachines.ThresherMarker(Slots(S(FieldItems.Sheaf(crop), FieldMachines.SheavesIn), S(FieldItems.Crops[crop].Seed, 3), S(ItemIds.DryGrass, 64)), true));
            Assert.True(v is { Sheaves: FieldMachines.SheavesIn, Grain: 1, Straw: 4, Work: true, Cranked: true } && v.Crop == crop, "das Bild sagt, was darin ist");
        }
        Assert.True(FieldMachines.ThresherMarker(Slots()).Length == 0 && FieldMachines.Thresher(null) is { Crop: -1, Work: false }, "leer ohne Meldung");
    }

    /// <summary>Gedroschen kommt im Schnitt genau so viel heraus wie beim Ernten von Hand, dazu Stroh.</summary>
    [Test]
    public static void ThreshingGivesWhatTheHandGives()
    {
        using var g = new Game(flowers: 0);
        g.Set((g.At, BlockIds.Thresher));
        const int rounds = 40, each = 10;
        ushort grain = Estate.Yields(Farming.Wheat)[0];
        int got = 0, most = 0;
        for (int i = 0; i < rounds; i++)
        {
            for (int k = 0; k < FieldMachines.ThresherSlots; k++) g.Server.PutInContainerForTest(g.At, k, default);
            g.Server.PutInContainerForTest(g.At, FieldMachines.SheafSlot, S(Wheat, each));
            var slots = g.Server.ThreshForTest(g.At, FieldMachines.ThreshSeconds * each + 0.01);
            Assert.True(slots[FieldMachines.SheafSlot].IsEmpty && Count(slots, ItemIds.DryGrass) == each, "alle durch, je Garbe ein Bund Stroh");
            got += Count(slots, grain);
        }
        double hand = 0;
        var rng = new Random(5);
        for (int i = 0; i < 4000; i++)
        {
            var drops = BlockDrops.Roll(Farming.Wheat.RipeStage, null, rng);
            hand += Count(drops, grain) / 4000.0;
            most = System.Math.Max(most, drops.Max(d => d.Count));
        }
        Assert.True(System.Math.Abs(got / (double)(rounds * each) - hand) < 0.35 * System.Math.Max(1, hand / 3), $"im Schnitt {got / (double)(rounds * each):0.00} gegen {hand:0.00} von Hand");
        Assert.True(FieldItems.Crops.All(c => Enumerable.Range(0, 400).All(_ => BlockDrops.Roll(c.RipeStage, null, rng).All(d => d.Count <= FieldMachines.MostFromSheaf))), "nie mehr als eingeplant");
    }

    [Test]
    public static void HandFeedsCranksAndEmptiesTheThresher()
    {
        using var g = new Game(flowers: 0);
        g.Set((g.At, BlockIds.Thresher));
        g.Hold(S(Wheat, 3));
        g.Anna.UseBlock(g.At);
        g.Wait(() => g.Anna.Inventory[0].IsEmpty && FieldMachines.Thresher(g.Anna.Displays.GetValueOrDefault(g.At)) is { Sheaves: 3, Work: true }, "aufgelegt, alle sehen es");
        g.Hold(S(FieldItems.Sheaf(1), 2));
        g.Anna.UseBlock(g.At);
        g.Wait(() => g.Server.ContainerSlotsForTest(g.At)[0].Count == 3 && g.Anna.Inventory[0].Count == 2, "die andere Sorte wartet");
        Thread.Sleep(900);
        Assert.Equal(3, g.Server.ContainerSlotsForTest(g.At)[0].Count, "von allein dreht sich nichts");
        g.Server.ClearInventoryForTest("Anna");
        double ping = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        g.Wait(() =>
        {
            if (watch.Elapsed.TotalSeconds > ping)
            {
                g.Anna.Grind(g.At);
                ping = watch.Elapsed.TotalSeconds + PowerNet.HandPingSeconds;
            }
            return g.Server.ContainerSlotsForTest(g.At)[0].IsEmpty;
        }, "drei Garben an der Kurbel");
        Assert.True(watch.Elapsed.TotalSeconds > FieldMachines.ThreshSeconds * 2, "zwei Sekunden je Garbe");
        g.Wait(() => FieldMachines.Thresher(g.Anna.Displays.GetValueOrDefault(g.At)) is { Sheaves: 0, Grain: > 0, Straw: > 0, Cranked: false }, "Korn im Kasten, Stroh dahinter, die Kurbel steht");
        g.Anna.UseBlock(g.At);
        g.Wait(() => !g.Anna.Inventory[0].IsEmpty && Estate.Yields(Farming.Wheat).Contains(g.Anna.Inventory[0].Id), "zuerst das Korn");
    }

    [Test]
    public static void ThresherRunsOnTheShaftBetweenHoppers()
    {
        using var g = new Game(flowers: 0);
        var at = g.P(2, 4, 0);
        ushort thresher = Facings.Make(BlockIds.Thresher, 0); // Blick nach Norden: die Welle geht von West nach Ost
        Assert.Equal(0, FieldMachines.ShaftDir(thresher), "Welle quer");
        Assert.True(PowerNet.Links(thresher, 0, BlockIds.Axle) && PowerNet.Links(thresher, 1, BlockIds.Axle) && !PowerNet.Links(thresher, 4, BlockIds.Axle), "links und rechts, nicht vorn");
        g.Set((at.Offset(0, -1, 0), BlockIds.Hopper), (at.Offset(0, -2, 0), BlockIds.Chest), (at, thresher), (at.Offset(0, 1, 0), BlockIds.Hopper), (at.Offset(1, 0, 0), BlockIds.Axle),
            (at.Offset(2, 0, 0), Rotors.Make(RotorKind.WindSmall, 0, 2)));
        g.Wait(() => g.Server.PowerAt(at).Supply > 0, "die Welle dreht");
        double idle = g.Server.PowerAt(at).Demand;
        g.Server.PutInContainerForTest(at.Offset(0, 1, 0), 0, S(Wheat, 6));
        g.Wait(() => g.Server.PowerAt(at).Demand > idle, "sie braucht Kraft, solange es etwas zu dreschen gibt");
        g.Wait(() => Count(g.Server.ContainerSlotsForTest(at.Offset(0, -2, 0)), ItemIds.DryGrass) == 6, "Korn und Stroh unten in der Truhe", 90);
        Assert.Equal(0, Count(g.Server.ContainerSlotsForTest(at.Offset(0, -2, 0)), Wheat), "ungedroschen kommt nichts heraus");
        g.Wait(() => g.Server.PowerAt(at).Demand <= idle, "danach läuft sie leer");
    }

    // ---------------- Feldwinde ----------------

    /// <summary>Eine Winde an einem reifen Streifen nach Osten, neun Blöcke bis zur Rolle; die Welle geht nach Norden und Süden.</summary>
    private static BlockPos Field(Game g, out BlockPos sheave)
    {
        var at = g.P(-2, 4, -4);
        sheave = at.Offset(9, 0, 0);
        ushort winch = Facings.Make(BlockIds.FieldWinch, 1);
        Assert.True(Facings.Dir(1) == (1, 0) && FieldMachines.ShaftDir(winch) == 4, "Blick nach Osten, Welle quer");
        var blocks = new List<(BlockPos, ushort)> { (at, winch), (sheave, Facings.Make(BlockIds.RopeSheave, 3)) };
        for (int row = 1; row < 9; row++)
            foreach (var p in FieldMachines.Across(at, 1, row)) blocks.AddRange([(p.Offset(0, -1, 0), BlockIds.Farmland), (p, Farming.Wheat.RipeStage)]);
        g.Set([.. blocks]);
        return at;
    }

    [Test]
    public static void StripTellsWhatIsWrong()
    {
        using var g = new Game(flowers: 0);
        var at = Field(g, out var sheave);
        ushort id = g.Block(at);
        Assert.Equal((9, WinchTrouble.None), (FieldMachines.Strip(g.Anna.World, at, id).Length, FieldMachines.Strip(g.Anna.World, at, id).Trouble), "frei bis zur Rolle");
        g.Set((at.Offset(4, 0, 1), BlockIds.Stone));
        Assert.True(FieldMachines.Strip(g.Anna.World, at, id) is { Trouble: WinchTrouble.Blocked } s && s.At == at.Offset(4, 0, 1), "ein Stein im Weg");
        g.Set((at.Offset(4, 0, 1), BlockIds.Air), (at.Offset(5, -1, -1), BlockIds.Air));
        Assert.True(FieldMachines.Strip(g.Anna.World, at, id) is { Trouble: WinchTrouble.Gap }, "ein Loch im Boden");
        g.Set((sheave, Facings.Make(BlockIds.RopeSheave, 0)));
        Assert.True(FieldMachines.Strip(g.Anna.World, at, id) is { Trouble: WinchTrouble.NoSheave }, "quer gestellt führt die Rolle kein Seil");
        g.Set((sheave, BlockIds.Air), (at.Offset(3, 0, 0), Facings.Make(BlockIds.RopeSheave, 1)));
        Assert.True(FieldMachines.Strip(g.Anna.World, at, id) is { Trouble: WinchTrouble.NoSheave }, "zu nah");
        Assert.True(FieldMachines.Line(g.Anna.World, at, id, null, false)!.Contains("Osten") && FieldMachines.Line(g.Anna.World, at, id, null, false)!.Contains("Umlenkrolle"), "und der Blick sagt es");
        for (int row = 1; row < 9; row++) Assert.True(FieldMachines.CutAt(row, 9) is >= FieldMachines.StartAt and <= 9 - FieldMachines.StopBefore, "jede Reihe liegt auf dem Weg des Messers");
        var slots = new ItemStack[FieldMachines.WinchSlots];
        (slots[0], slots[3]) = (S(FieldItems.Reaper), S(FieldItems.Sheaf(6), 200));
        for (double x = FieldMachines.StartAt; x <= FieldMachines.LongestStrip; x += 0.125)
            Assert.Equal(new WinchView(true, x, WinchRun.Back, FieldMachines.LongestStrip, 6, 200, 6), FieldMachines.Winch(FieldMachines.WinchMarker(slots, x, WinchRun.Back, FieldMachines.LongestStrip, 9)), "Bild hin und zurück");
    }

    [Test]
    public static void WinchMowsTheStripAndBringsTheReaperHome()
    {
        using var g = new Game(flowers: 0);
        var at = Field(g, out _);
        g.Hold(S(FieldItems.Reaper, 1, 10));
        g.Anna.UseBlock(at);
        g.Wait(() => g.Anna.Inventory[0].IsEmpty && FieldMachines.Winch(g.Anna.Displays.GetValueOrDefault(at)) is { Mower: true, Run: WinchRun.Out, Length: 9 }, "am Seil; reif ist es auch");
        Thread.Sleep(1200);
        g.Pump();
        Assert.Equal(Farming.Wheat.RipeStage, g.Block(at.Offset(2, 0, 0)), "ohne Kraft bleibt alles stehen");
        Drive(g, at);
        g.Wait(() => Enumerable.Range(1, 8).All(row => FieldMachines.Across(at, 1, row).All(p => g.Block(p) == BlockIds.Air)), "alle drei Reihen gemäht", 120);
        Assert.Equal(24, Count(g.Server.ContainerSlotsForTest(at), Wheat), "24 Garben im Gestell");
        g.Wait(() => FieldMachines.Winch(g.Anna.Displays.GetValueOrDefault(at)) is { Run: WinchRun.Waits, At: FieldMachines.StartAt, Sheaves: 24, Crop: 0 }, "die Maschine steht wieder vor der Winde", 60);
        Assert.Equal(34, g.Server.ContainerSlotsForTest(at)[0].Data, "je Feld ein Punkt Abnutzung");
        Assert.True(g.Heard.Contains(Sound.WinchRattle) && g.Heard.Contains(Sound.ReaperCut), "man hört beides");
        // die leere Hand nimmt die Garben, dann die Mähmaschine
        g.Server.ClearInventoryForTest("Anna");
        g.Anna.UseBlock(at);
        g.Wait(() => g.Anna.Inventory[0].Id == Wheat, "Garben");
    }

    /// <summary>Kraft von der Seite: eine Achse und ein großes Windrad.</summary>
    private static void Drive(Game g, BlockPos winch)
    {
        g.Set((winch.Offset(0, 0, 1), PowerNet.Axle(2)), (winch.Offset(0, 0, 2), Rotors.Make(RotorKind.WindLarge, 1, 2)));
        g.Wait(() => g.Server.PowerAt(winch).Supply >= FieldMachines.WinchDemand, "Kraft");
    }

    [Test]
    public static void WinchStopsWhenTheRackIsFullOrTheReaperBreaks()
    {
        using var g = new Game(flowers: 0);
        var at = Field(g, out _);
        int stack = ItemRegistry.MaxStack(Wheat);
        for (int i = FieldMachines.FirstSheaf; i < FieldMachines.WinchSlots; i++) g.Server.PutInContainerForTest(at, i, S(Wheat, i == 1 ? stack - 5 : stack));
        g.Server.PutInContainerForTest(at, 0, S(FieldItems.Reaper));
        Drive(g, at);
        g.Wait(() => FieldMachines.Winch(g.Anna.Displays.GetValueOrDefault(at)).Run == WinchRun.Back, "voll: sie kehrt um", 60);
        g.Wait(() => FieldMachines.Winch(g.Anna.Displays.GetValueOrDefault(at)).Run == WinchRun.Waits, "und wartet", 60);
        int left = Enumerable.Range(1, 8).Sum(row => FieldMachines.Across(at, 1, row).Count(p => g.Block(p) == Farming.Wheat.RipeStage));
        Assert.True(left is 20 or 19, $"nichts ging verloren, der Rest steht noch ({left})");
        for (int i = FieldMachines.FirstSheaf; i < FieldMachines.WinchSlots; i++) g.Server.PutInContainerForTest(at, i, default);
        g.Server.PutInContainerForTest(at, 0, S(FieldItems.Reaper, 1, FieldMachines.ReaperUses - 3));
        g.Wait(() => g.Server.ContainerSlotsForTest(at)[0].IsEmpty, "nach drei Feldern zerbrochen", 60);
        Assert.Equal(3, Count(g.Server.ContainerSlotsForTest(at), Wheat), "drei Garben noch");
    }

    /// <summary>Trommel, Kurbel und Sieb bleiben im Block, die Welle geht durch die Mitte.</summary>
    [Test]
    public static void ShapesFit()
    {
        for (int f = 0; f < 4; f++)
        {
            ushort thresher = Facings.Make(BlockIds.Thresher, f), winch = Facings.Make(BlockIds.FieldWinch, f), sheave = Facings.Make(BlockIds.RopeSheave, f);
            foreach (ushort id in new[] { thresher, winch })
                Assert.True(Models.Spinning(id).Count == 1 && PowerNet.AxisOf(Models.Spinning(id)[0].Dir) == PowerNet.AxisOf(FieldMachines.ShaftDir(id)), "dreht um die Achse der Anschlüsse");
            Assert.True(Models.Driven(thresher).Count == 1 && Models.FieldTurning(winch) is { Count: > 0 } && Models.FieldTurning(sheave) is { Count: > 0 }, "Sieb, Trommel, Rolle");
            foreach (ushort id in new[] { thresher, winch, sheave })
            {
                var body = Models.Block(id)!;
                Assert.True(body.Where(b => b.RotX == 0 && b.RotY == 0 && b.RotZ == 0).All(b => b.X0 > -0.6f && b.X1 < 16.6f && b.Z0 > -0.6f && b.Z1 < 16.6f && b.Y0 > -0.1f && b.Y1 < 16.6f), $"{BlockRegistry.Get(id).Name} bleibt in seinem Block");
            }
            Assert.True(Models.Spinning(thresher)[0].Boxes.Max(b => System.Math.Max(MathF.Abs(b.Y0), MathF.Abs(b.Y1))) < 8, "das Schwungrad streift nicht am Boden");
        }
        var items = FieldMachines.ThresherMarker(Slots(S(Wheat, 32), S(Farming.Wheat.Seed, 60), S(ItemIds.DryGrass, 30)));
        Assert.True(Models.Shown(BlockIds.Thresher, items).Count > Models.Shown(BlockIds.Thresher, FieldMachines.ThresherMarker(Slots(S(Wheat)))).Count, "Garben, Korn und Stroh sind zu sehen");
    }
}
