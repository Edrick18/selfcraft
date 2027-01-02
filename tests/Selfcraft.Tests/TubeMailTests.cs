using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Rohrpost: Rohre setzen, Wege, Druck, Stau, Umbau, Abbauen, Neustart und die Zeit je Takt mit hundert Büchsen.</summary>
public static class TubeMailTests
{
    private const ushort Brass = PipeIds.Tubes;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ushort T(int a, int b, TubeStuff stuff = TubeStuff.Brass) => PipeIds.Tube(stuff, a, b);

    /// <summary>Gerät, dessen Rückseite nach dieser Seite zeigt.</summary>
    private static ushort Back(ushort machine, int dir) => PipeIds.Turned(machine, Enumerable.Range(0, 4).First(f => PowerNet.FacingDir(f) == dir));

    /// <summary>Sendestation links, Empfangsstation rechts, acht Rohre dazwischen, in der Mitte eine Weiche mit elektrischem Gebläse und Akku darüber.</summary>
    private static (BlockPos From, BlockPos To, BlockPos Switch) Line(PipelineRig g, int y = 1, string name = "Küche")
    {
        var parts = new List<(BlockPos, ushort)> { (g.P(-3, y), Back(PipeIds.Sender, 0)), (g.P(4, y), Back(PipeIds.Receiver, 1)) };
        for (int x = -2; x <= 3; x++) parts.Add((g.P(x, y), x == 0 ? PipeIds.Switch : T(0, 1, x % 2 == 0 ? TubeStuff.Glass : TubeStuff.Brass)));
        parts.Add((g.P(0, y + 1), Back(PipeIds.ElectricBlower, 0)));
        parts.Add((g.P(1, y + 1), BlockIds.Battery));
        g.Build([.. parts]);
        g.Server.SetBatteryForTest(g.P(1, y + 1), 1);
        g.Server.NameStationForTest(g.P(4, y), name);
        return (g.P(-3, y), g.P(4, y), g.P(0, y));
    }

    private static int Flying(PipelineRig g, ushort id) => g.Server.CapsulesForTest().Where(c => c.Load.Id == id).Sum(c => c.Load.Count);

    // ---------------- Regeln ----------------

    [Test]
    public static void TubesKnowTheirEndsAndLoads()
    {
        foreach (var (a, b) in PipeIds.Ways)
            foreach (var stuff in Enum.GetValues<TubeStuff>())
            {
                ushort id = T(a, b, stuff);
                Assert.True(PipeIds.IsTube(id) && PipeIds.WayOf(id) == (a, b) && PipeIds.StuffOf(id) == stuff && Tubes.PortsOf(id) == (1 << a | 1 << b) && T(b, a, stuff) == id, $"{stuff} {a}-{b}");
                Assert.Equal(PipeIds.TubeItem(stuff), BlockRegistry.Get(id).Drop, "gibt das Rohr zurück");
            }
        for (int f = 0; f < 4; f++)
            foreach (ushort machine in new[] { PipeIds.Sender, PipeIds.Receiver, PipeIds.Blower, PipeIds.ElectricBlower })
            {
                ushort id = PipeIds.Turned(machine, f);
                Assert.True((Tubes.PortsOf(id) >> PipeIds.FrontOf(id) & 1) == 0 && PipeIds.ItemOf(id) == machine, "vorn kein Rohr");
                Assert.Equal(PipeIds.IsBlower(id) ? 4 : 5, System.Numerics.BitOperations.PopCount((uint)Tubes.PortsOf(id)), "Anschlüsse");
            }
        Assert.True(Tubes.LoadOf(BlockIds.Stone) is > 4 and <= 16 && Tubes.LoadOf(ItemIds.FlintAxe) == 1, "ein kleiner Stapel oder ein einzelnes Stück");
        Assert.True(Tubes.Pressure(128, 1) == 1 && Tubes.Pressure(256, 1) == 0.5 && Tubes.Pressure(10, 0) == 0 && Tubes.Pressure(256, 2) == 1, "Druck");

        // Der Weg ist ohne Sprünge und bleibt in den Blöcken, durch die er führt
        byte[] way = [0, 0, 2, 4, 1, 3, 3];
        var last = Tubes.Place(new BlockPos(0, 0, 0), way, 0).At;
        for (double d = 0.02; d <= way.Length; d += 0.02)
        {
            var (at, dir) = Tubes.Place(new BlockPos(0, 0, 0), way, d);
            Assert.True((at - last).Length < 0.035 && System.Math.Abs(dir.Length - 1) < 0.01, $"stetig bei {d:0.00} ({(at - last).Length:0.000})");
            last = at;
        }
    }

    [Test]
    public static void TubesBendToTheirNeighbours()
    {
        using var g = new PipelineRig();
        g.Stand(g.Anna, "Anna", g.P(0, 1, -2));
        g.Build((g.P(0, 0, 0), BlockIds.Stone), (g.P(1, 0, 0), BlockIds.Stone), (g.P(1, 0, 1), BlockIds.Stone), (g.P(1, 1, 2), Back(PipeIds.Receiver, 5)));
        g.Give("Anna", 0, S(Brass, 8));
        g.Anna.SelectSlot(0);
        void Place(BlockPos on, int nx, int ny, int nz)
        {
            var at = on.Offset(nx, ny, nz);
            g.Anna.RequestPlace(at, StorageParts.FaceOf(nx, ny, nz));
            g.Wait(() => PipeIds.IsTube(g.Block(at)), "Rohr gesetzt");
        }
        Place(g.P(0, 0, 0), 0, 1, 0);
        Place(g.P(0, 1, 0), 1, 0, 0);
        Place(g.P(1, 0, 1), 0, 1, 0);
        g.Ticks(3);
        Assert.True(g.Block(g.P(1, 1, 1)) == T(4, 5), $"gerade zur Station ({PipeIds.WayOf(g.Block(g.P(1, 1, 1)))})");
        Assert.True(g.Block(g.P(1, 1, 0)) == T(1, 4), $"um die Ecke ({PipeIds.WayOf(g.Block(g.P(1, 1, 0)))})");
        Assert.True((Tubes.PortsOf(g.Block(g.P(0, 1, 0))) & 1) != 0, "das erste zeigt zum zweiten");
    }

    // ---------------- Post ----------------

    [Test]
    public static void ACapsuleArrivesAtItsNamedStation()
    {
        using var g = new PipelineRig();
        var (from, to, _) = Line(g);
        // zweite Station an der Weiche, näher, aber mit anderem Namen
        g.Build((g.P(0, 1, 1), T(4, 5)), (g.P(0, 1, 2), Back(PipeIds.Receiver, 5)));
        g.Server.NameStationForTest(g.P(0, 1, 2), "Keller");
        g.Server.NameStationForTest(from, "Küche");
        g.Put(from, 0, S(BlockIds.Dirt, 40));
        bool seen = false;
        g.Wait(() =>
        {
            int all = g.In(from, BlockIds.Dirt) + Flying(g, BlockIds.Dirt) + g.In(to, BlockIds.Dirt);
            seen |= g.Anna.Capsules.Count > 0;
            return g.In(to, BlockIds.Dirt) == 40 && all == 40;
        }, "alles in der Küche");
        Assert.True(seen, "das Spiel hat Büchsen gezeigt");
        Assert.Equal(0, g.In(g.P(0, 1, 2), BlockIds.Dirt), "nichts im Keller");
        g.Wait(() => g.Anna.Capsules.Count == 0, "keine Büchse bleibt übrig");
        g.Server.NameStationForTest(from, "Keller");
        g.Put(from, 0, S(ItemIds.Stick, 3));
        g.Wait(() => g.In(g.P(0, 1, 2), ItemIds.Stick) == 3, "anderes Ziel, andere Station");
        g.Server.NameStationForTest(from, "Dachboden");
        g.Put(from, 0, S(ItemIds.Stick, 3));
        g.Ticks(50);
        Assert.True(g.In(from, ItemIds.Stick) == 3 && g.Server.FurnaceInfoForTest(from)!.Contains("Dachboden"), "ein Ziel, das es nicht gibt: alles bleibt liegen");
    }

    [Test]
    public static void AFullStationHoldsTheMailBack()
    {
        using var g = new PipelineRig();
        var (from, to, _) = Line(g);
        int stack = ItemRegistry.MaxStack(BlockIds.Dirt);
        for (int i = 0; i < PipeIds.ReceiverSlots; i++) g.Put(to, i, S(BlockIds.Dirt, i == 0 ? stack - 10 : stack));
        int before = g.In(to, BlockIds.Dirt);
        g.Put(from, 0, S(BlockIds.Dirt, 40));
        g.Ticks(160);
        Assert.Equal(before + 40, g.In(from, BlockIds.Dirt) + Flying(g, BlockIds.Dirt) + g.In(to, BlockIds.Dirt), "nichts verloren, nichts doppelt");
        Assert.True(g.In(from, BlockIds.Dirt) >= 30 && Flying(g, BlockIds.Dirt) == 0, $"der Rest wartet in der Sendestation ({g.In(from, BlockIds.Dirt)})");
        Assert.True(g.Server.FurnaceInfoForTest(from)!.Contains("kein Platz"), "und das Fenster sagt warum");
        g.Put(to, 3, ItemStack.Empty);
        g.Put(to, 4, ItemStack.Empty);
        g.Wait(() => g.In(from, BlockIds.Dirt) == 0 && Flying(g, BlockIds.Dirt) == 0, "Platz gemacht, es geht weiter");
        Assert.Equal(before + 40 - 2 * stack, g.In(to, BlockIds.Dirt), "alles angekommen");
    }

    [Test]
    public static void OppositeTrafficTakesTurns()
    {
        using var g = new PipelineRig();
        var (from, to, _) = Line(g);
        // an beiden Enden über eine Weiche je eine Sende- und eine Empfangsstation
        g.Build((g.P(-2, 1), PipeIds.Switch), (g.P(3, 1), PipeIds.Switch), (g.P(-2, 1, 1), Back(PipeIds.Receiver, 5)), (g.P(3, 1, 1), Back(PipeIds.Sender, 5)));
        g.Server.NameStationForTest(g.P(-2, 1, 1), "West");
        g.Server.NameStationForTest(from, "Küche");
        g.Server.NameStationForTest(g.P(3, 1, 1), "West");
        g.Put(from, 0, S(BlockIds.Dirt, 64));
        g.Put(from, 1, S(BlockIds.Dirt, 64));
        g.Put(g.P(3, 1, 1), 0, S(ItemIds.Stick, 64));
        int sticks = g.In(g.P(3, 1, 1), ItemIds.Stick), dirt = g.In(from, BlockIds.Dirt);
        g.Wait(() => g.In(to, BlockIds.Dirt) == dirt && g.In(g.P(-2, 1, 1), ItemIds.Stick) == sticks, "beide Richtungen kommen an", 90000);
    }

    [Test]
    public static void WithoutAirNothingMoves()
    {
        using var g = new PipelineRig();
        var (from, to, _) = Line(g);
        g.Wait(() => g.Server.FurnaceInfoForTest(from)!.Contains("Druck 100"), "erst voller Druck"); // sonst steht hier noch die Null vom Anfang, und der Strom kommt danach
        g.Server.SetBlocks((g.P(1, 2), BlockIds.Air)); // Akku weg
        g.Wait(() => g.Server.FurnaceInfoForTest(from)!.Contains("Druck 0"), "kein Druck");
        g.Put(from, 0, S(BlockIds.Dirt, 4));
        g.Ticks(60);
        Assert.Equal(4, g.In(from, BlockIds.Dirt), "nichts fliegt ab");
        // das Gebläse an der Welle tut es auch
        g.Build((g.P(0, 2), T(2, 3)), (g.P(0, 3), T(2, 3)), (g.P(0, 4), Back(PipeIds.Blower, 0)), (g.P(1, 4), BlockIds.Axle), (g.P(2, 4), Rotors.Make(RotorKind.WindSmall, 0, 2)));
        g.Wait(() => g.Server.PowerAt(g.P(0, 4)) is { Supply: > 0 }, "Kraft an der Welle");
        g.Wait(() => g.In(to, BlockIds.Dirt) == 4, $"kommt an ({g.Server.FurnaceInfoForTest(from)})", 60000);
    }

    [Test]
    public static void BreakingTheTubeDropsTheLoadAndRebuildingFindsAnotherWay()
    {
        using var g = new PipelineRig();
        var (from, to, _) = Line(g);
        g.Put(from, 0, S(BlockIds.Dirt, 8));
        g.Wait(() => g.Server.CapsulesForTest().Count == 1, "unterwegs");
        g.Server.SetBlocks((g.P(1, 2), BlockIds.Air)); // ohne Strom bleibt sie stehen
        g.Wait(() => g.Server.FurnaceInfoForTest(from)!.Contains("Druck 0"), "kein Druck");
        g.Ticks(25);
        if (g.Server.CapsulesForTest() is [var c])
        {
            int load = c.Load.Count;
            int items = g.Server.DroppedForTest(BlockIds.Dirt);
            g.Server.SetBlocks((c.At, BlockIds.Air));
            g.Wait(() => g.Server.CapsulesForTest().Count == 0 && g.Server.DroppedForTest(BlockIds.Dirt) == items + load, "der Inhalt liegt da");
        }
        // neu gebaut, mit Umweg über die Weiche
        g.Build((g.P(1, 1), BlockIds.Stone), (g.P(0, 1, 1), T(5, 0)), (g.P(1, 1, 1), T(1, 0)), (g.P(2, 1, 1), T(1, 5)), (g.P(2, 1), PipeIds.Switch), (g.P(-2, 1), T(0, 1)), (g.P(-1, 1), T(0, 1)), (g.P(1, 2), BlockIds.Battery));
        g.Server.SetBatteryForTest(g.P(1, 2), 1);
        int there = g.In(to, BlockIds.Dirt);
        g.Put(from, 0, S(BlockIds.Dirt, 4));
        g.Wait(() => g.In(to, BlockIds.Dirt) == there + 4, $"der Umweg geht ({g.Server.FurnaceInfoForTest(from)})");
    }

    [Test]
    public static void CapsulesSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new PipelineRig(dir) { Keep = true })
            {
                at = g.At;
                var (from, _, _) = Line(g);
                g.Server.NameStationForTest(from, "Küche");
                g.Put(from, 0, S(BlockIds.Dirt, 8));
                g.Wait(() => g.Server.CapsulesForTest().Count > 0, "unterwegs");
            }
            using (var g = new PipelineRig(dir, at) { Keep = true })
            {
                var (from, to) = (g.P(-3, 1), g.P(4, 1));
                g.Wait(() => g.In(to, BlockIds.Dirt) == 8, $"kommt nach dem Laden an ({string.Join(", ", g.Server.CapsulesForTest())}; {g.Server.FurnaceInfoForTest(from)})", 60000);
                g.Ticks(20);
                Assert.Equal(8, g.In(from, BlockIds.Dirt) + Flying(g, BlockIds.Dirt) + g.In(to, BlockIds.Dirt), "und nicht doppelt");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TheStationsWorkWithTheStore()
    {
        using var g = new PipelineRig();
        var (from, to, _) = Line(g);
        // zwei Lager ohne Leitung dazwischen
        g.Build((from.Offset(0, -1, 0), BlockIds.StoragePipe), (from.Offset(0, -1, 1), BlockIds.Terminal3), (from.Offset(0, -1, -1), BlockIds.Chest),
            (to.Offset(0, -1, 0), BlockIds.StoragePipe), (to.Offset(0, -1, 1), BlockIds.Terminal3), (to.Offset(0, -1, -1), BlockIds.Chest));
        var (here, there) = (from.Offset(0, -1, -1), to.Offset(0, -1, -1));
        g.Server.SetContainerSettingForTest(from, BlockIds.Dirt, 16);
        g.Put(here, 0, S(BlockIds.Dirt, 60));
        g.Put(here, 1, S(ItemIds.Stick, 5));
        g.Wait(() => g.In(there, BlockIds.Dirt) == 60, "die Erde wandert ins andere Lager", 60000);
        Assert.True(g.In(here, ItemIds.Stick) == 5 && g.In(from, BlockIds.Dirt) + g.In(to, BlockIds.Dirt) + Flying(g, BlockIds.Dirt) == 0, "nur die gewählte Sorte, nichts bleibt hängen");
    }

    // ---------------- Last ----------------

    /// <summary>Hundert Büchsen zugleich: Der Takt merkt davon nichts, und gerechnet werden Netze nur beim Umbau.</summary>
    [Test]
    public static void AHundredCapsulesCostNextToNothing()
    {
        using var g = new PipelineRig();
        // zehn Schlangen aus je 128 Rohren, hochkant hintereinander: Jede Büchse ist bei vollem Druck fast dreizehn Sekunden unterwegs
        var parts = new List<(BlockPos, ushort)>();
        var ends = new List<(BlockPos From, BlockPos To)>();
        for (int lane = 0; lane < 10; lane++)
        {
            int z = lane * 2 - 9;
            for (int y = 1; y <= 8; y++)
                for (int x = -4; x <= 11; x++)
                {
                    bool right = y % 2 == 1;
                    int into = right ? 1 : 0, to = right ? 0 : 1;
                    if (x == (right ? -4 : 11) && y > 1) into = 3;
                    if (x == (right ? 11 : -4) && y < 8) to = 2;
                    parts.Add((g.P(x, y, z), y == 8 && x == 4 ? PipeIds.Switch : T(into, to)));
                }
            parts.Add((g.P(-5, 1, z), Back(PipeIds.Sender, 0)));
            parts.Add((g.P(-5, 8, z), Back(PipeIds.Receiver, 0)));
            parts.Add((g.P(4, 9, z), Back(PipeIds.ElectricBlower, 0)));
            parts.Add((g.P(5, 9, z), BlockIds.Battery));
            ends.Add((g.P(-5, 1, z), g.P(-5, 8, z)));
        }
        g.Server.SetBlocks([.. parts]);
        for (int lane = 0; lane < 10; lane++) g.Server.SetBatteryForTest(g.P(5, 9, lane * 2 - 9), 1);
        g.Wait(() => ends.All(e => g.Server.FurnaceInfoForTest(e.From)!.Contains("Druck 100")), $"alle Gebläse laufen ({g.Server.FurnaceInfoForTest(ends[0].From)})");
        foreach (var (from, _) in ends)
            for (int i = 0; i < PipeIds.SenderSlots; i++) g.Put(from, i, S(BlockIds.Dirt, ItemRegistry.MaxStack(BlockIds.Dirt)));
        int all = ends.Count * PipeIds.SenderSlots * ItemRegistry.MaxStack(BlockIds.Dirt);
        g.Wait(() => g.Server.CapsulesForTest().Count >= 100, "hundert Büchsen", 60000);
        var m = g.Server.MeasurePostForTest(100);
        Console.WriteLine($"Rohrpost: mindestens {m.Least} Büchsen auf {ends.Count * 130} Blöcken, {m.TickMs * 1000:0} µs je Takt im Mittel, höchstens {m.WorstMs:0.00} ms; alle Netze neu: {m.RebuildMs:0.0} ms");
        Assert.True(m.Least >= 100 && m.Rebuilds == 0, $"hundert unterwegs ({m.Least}), und ohne Umbau rechnet niemand Wege ({m.Rebuilds})");
        Assert.True(m.TickMs < 1, $"im Mittel unter einer Millisekunde je Takt ({m.TickMs:0.000} ms)");
        // Mitten im Betrieb neu gerechnet, in jeder Lage der Büchsen, auch kurz vor der Station: keine bleibt stehen
        for (int i = 0; i < 20; i++) g.Server.MeasurePostForTest(1);
        g.Wait(() =>
        {
            for (int lane = 0; lane < 10; lane++) g.Server.SetBatteryForTest(g.P(5, 9, lane * 2 - 9), 1); // ein Akku hält die Gebläse nur eine halbe Minute
            return ends.Sum(e => g.In(e.To, BlockIds.Dirt)) == all && Flying(g, BlockIds.Dirt) == 0;
        }, "am Ende ist alles angekommen", 120000);
    }
}
