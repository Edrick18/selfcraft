using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Freileitung: Masten und Isolatoren, Drähte spannen und abnehmen, Verlust auf der Strecke, Spielstand, und das Land an der Leitung bleibt wach.</summary>
public static class ElectricLineTests
{
    private const int West = 1, Top = 2;

    /// <summary>Blöcke und Drähte im Speicher; unter y = 100 ist Stein.</summary>
    private sealed class Land : IBlockAccess, IWireAccess
    {
        public readonly Dictionary<BlockPos, ushort> Set = new();
        public readonly WireMap Wires = new();
        public int LoadedTo = int.MaxValue;
        public ushort GetBlock(int x, int y, int z) => IsLoaded(x, y, z) ? Set.GetValueOrDefault(new BlockPos(x, y, z), y < 100 ? BlockIds.Stone : BlockIds.Air) : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => x <= LoadedTo;
        public IReadOnlyList<Wire> WiresAt(BlockPos p) => Wires.At(p);

        public BlockPos Pole(int x, int z = 0, int axis = 1)
        {
            for (int i = 0; i < Overheads.PoleHeight; i++) Set[new BlockPos(x, 100 + i, z)] = Overheads.PoleAt(i, axis);
            return new BlockPos(x, 100 + Overheads.PoleHeight - 1, z);
        }

        public void Span(BlockPos a, BlockPos b) => Wires.Add(Wire.Of(a, GetBlock(a.X, a.Y, a.Z), b, GetBlock(b.X, b.Y, b.Z)));
    }

    [Test]
    public static void PolesAndInsulatorsAreElectricPartsWithOneItemEach()
    {
        for (ushort id = BlockIds.PowerPole; id < BlockIds.OverheadEnd; id++)
        {
            Assert.True(Electrics.Is(id) && Electrics.Conducts(id) && !Electrics.IsDevice(id), $"{id} leitet");
            Assert.Equal(Overheads.IsPole(id) ? BlockIds.PowerPole : BlockIds.Insulator, Electrics.ItemOf(id), "Gegenstand");
            Assert.Equal(Electrics.ItemOf(id), BlockRegistry.Get(id).Drop, "fällt als sein Gegenstand");
            Assert.True(ItemCatalog.Listed.Any(e => e.Id == id) == (id == Electrics.ItemOf(id)), "nur der Gegenstand steht im Verzeichnis");
        }
        for (int d = 0; d < 6; d++) Assert.Equal(d, Electrics.MountDir(Overheads.InsulatorOn(d)), "Befestigung");
        Assert.True(Overheads.IsHead(Overheads.PoleAt(4, 1)) && Overheads.PolePart(Overheads.PoleAt(0, 1)) == 0 && Overheads.PolePart(Overheads.PoleAt(2, 0)) == 1, "Fuß, Stange, Kopf");
        Assert.True(Recipes.All.Count(r => r.Output.Id is ItemIds.OverheadWire or BlockIds.PowerPole or BlockIds.Insulator) == 3, "drei Rezepte");
    }

    [Test]
    public static void TheSameWireIsTheSameFromBothEnds()
    {
        var land = new Land();
        BlockPos a = land.Pole(0), b = land.Pole(20);
        Assert.Equal(Wire.Of(a, land.Set[a], b, land.Set[b]), Wire.Of(b, land.Set[b], a, land.Set[a]), "gleich");
        land.Span(a, b);
        land.Span(b, a);
        Assert.Equal(1, land.Wires.All.Count, "nur einmal");
        Assert.True(land.Wires.At(a).Count == 1 && land.Wires.At(b).Count == 1 && land.Wires.Between(b, a) is not null, "an beiden Enden");
        land.Wires.Remove(land.Wires.At(b)[0]);
        Assert.True(land.Wires.All.Count == 0 && land.Wires.Ends.Count == 0, "wieder leer");
        Assert.True(Overheads.Pieces(8) == 1 && Overheads.Pieces(8.5) == 2 && Overheads.Pieces(1) == 1 && Overheads.Pieces(32) == 4, "ein Stück je acht Blöcke");
    }

    [Test]
    public static void PowerCrossesTheLineAndLosesLittle()
    {
        var land = new Land();
        ushort copper = Cables.Kinds[0].First;
        var heads = Enumerable.Range(0, 5).Select(i => land.Pole(i * 30)).ToArray();
        for (int i = 0; i + 1 < heads.Length; i++) land.Span(heads[i], heads[i + 1]);
        BlockPos source = new(-2, 100, 0), lamp = new(122, 100, 0);
        land.Set[source] = BlockIds.Battery;
        land.Set[new(-1, 100, 0)] = land.Set[new(121, 100, 0)] = copper;
        land.Set[lamp] = ElectricLamps.Kinds[0].First;

        var net = PowerGrid.Component(land, source, []);
        Assert.True(net.Contains(lamp), "über 120 Blöcke verbunden");
        var flow = PowerGrid.Solve(land, net, [new(source, 1000)], [new(lamp, 50)]);
        Assert.True(System.Math.Abs(flow.Got[lamp] - 50) < 0.01, "kommt an");
        double kept = System.Math.Pow(1 - Cables.Kinds[0].Loss, 2) * System.Math.Pow(1 - Overheads.LossPerBlock, 120);
        Assert.True(System.Math.Abs(flow.Given[source] - 50 / kept) < 0.01, $"Verlust aus zwei Kabeln und 120 Blöcken Draht: {flow.Given[source]:0.###} statt {50 / kept:0.###}");
        Assert.True(Overheads.Loss(120) is > 0.01 and < 0.04, "wenig, aber nicht nichts");
        Assert.True(1 - System.Math.Pow(1 - Cables.Kinds[Cables.Early - 1].Loss, 120) > 3 * Overheads.Loss(120), "weniger als das beste Kabel");

        // Mehr als der Draht trägt, geht nicht hindurch; mehr als das Kabel davor auch nicht
        var heavy = PowerGrid.Solve(land, net, [new(source, 99_999)], [new(lamp, 99_999)]);
        Assert.True(heavy.Given[source] <= Cables.Kinds[0].MaxWatts + 0.01, "das Kupferkabel am Mast begrenzt");
        Assert.True(Cables.MaxWatts(BlockIds.PowerPole) > Cables.Kinds.Max(k => k.MaxWatts), "der Mast trägt mehr als jedes Kabel");

        // Ein Ende in Land, das nicht geladen ist: dort hört das Netz auf, ohne Fehler
        land.LoadedTo = 70;
        Assert.True(!PowerGrid.Component(land, source, []).Contains(lamp), "nicht geladen: nicht verbunden");
        land.LoadedTo = int.MaxValue;
        land.Set[heads[2]] = BlockIds.Air;
        Assert.True(!PowerGrid.Component(land, source, []).Contains(lamp), "ohne den mittleren Kopf ist die Leitung unterbrochen");
    }

    [Test]
    public static void CablesJoinThePoleOnlyAtItsFoot()
    {
        ushort copper = Cables.Kinds[0].First, foot = Overheads.PoleAt(0, 0), shaft = Overheads.PoleAt(1, 0), head = Overheads.PoleAt(4, 0);
        foreach (int d in (int[])[0, 1, 4, 5])
        {
            Assert.True(Cables.Touches(foot, d, copper), "Fuß");
            Assert.True(!Cables.Touches(shaft, d, copper) && !Cables.Touches(head, d, copper), "darüber nicht");
        }
        Assert.True(Cables.Touches(foot, 2, shaft) && Cables.Touches(shaft, 2, shaft) && Cables.Touches(shaft, 2, head), "innen durchgehend");
        Assert.True(!Cables.Touches(head, 2, foot), "ein Mast auf einem Mast ist nicht verbunden");
        ushort wall = Overheads.InsulatorOn(0);
        Assert.True(Enumerable.Range(0, 6).All(d => Cables.Touches(wall, d, copper)) && Cables.Touches(wall, 0, BlockIds.CableDuct), "der Isolator von allen Seiten, auch durch die Wand");
    }

    [Test]
    public static void TheWireSagsAndNeedsAClearWay()
    {
        var land = new Land();
        BlockPos a = land.Pole(0), b = land.Pole(32);
        var wire = Wire.Of(a, land.Set[a], b, land.Set[b]);
        var strands = Overheads.Strands(wire);
        Assert.Equal(2, strands.Length, "zwei Drähte");
        var (from, to) = strands[0];
        Assert.True((Overheads.Point(from, to, 0) - from).Length < 1e-9 && (Overheads.Point(from, to, 1) - to).Length < 1e-9, "fest an beiden Enden");
        double sag = from.Y - Overheads.Point(from, to, 0.5).Y;
        Assert.True(sag is > 1 and < 2.5, $"hängt in der Mitte durch ({sag:0.##})");
        Assert.True(strands[0].From.Z != strands[1].From.Z && strands.All(s => System.Math.Abs(s.From.Z - s.To.Z) < 1e-9), "nebeneinander, nicht gekreuzt");
        Assert.True(Overheads.Blocked(land, wire) is null, "frei");
        land.Set[new(16, 101, 0)] = BlockIds.Stone;
        Assert.True(Overheads.Blocked(land, wire) is null, "weit genug darunter stört nichts");
        foreach (int z in (int[])[-1, 0, 1]) land.Set[new(16, 103, z)] = BlockIds.Stone;
        Assert.True(Overheads.Blocked(land, wire) is { X: 16 }, "eine Mauer schon");

        // Die Drähte sitzen auf den Glocken des Modells
        foreach (ushort form in (ushort[])[Overheads.PoleAt(4, 0), Overheads.PoleAt(4, 1), .. Enumerable.Range(0, 6).Select(Overheads.InsulatorOn)])
        {
            var (k0, k1) = Overheads.Knobs(form);
            foreach (var k in (Vec3d[])[k0, k1])
                Assert.True(Models.Block(form)!.Any(q => q.Tile == Electrics.TileCopperWire && q.X0 <= k.X * 16 && k.X * 16 <= q.X1 && q.Y0 <= k.Y * 16 && k.Y * 16 <= q.Y1
                    && q.Z0 <= k.Z * 16 && k.Z * 16 <= q.Z1), $"Schlinge der Glocke bei {k} an {BlockRegistry.Get(form).Key}");
        }
        var mesh = new MeshData();
        Models.EmitWire(mesh, from, to, a, _ => (1, 0), Electrics.TileCopperWire);
        Assert.Equal(Models.WireSteps(32) * 16, mesh.VertexCount, "vier Seiten je Stück");
        Assert.True(mesh.Positions.All(float.IsFinite), "auch das Netz ist heil");
        Models.EmitWire(mesh, from, from - new Vec3d(0, 5, 0), a, _ => (1, 0), Electrics.TileCopperWire);
        Assert.True(mesh.Positions.All(float.IsFinite), "senkrecht geht auch");
    }

    [Test]
    public static void MessagesKeepTheWires()
    {
        var land = new Land();
        BlockPos a = land.Pole(0), b = land.Pole(9, 5, 0);
        var wire = Wire.Of(a, land.Set[a], b, land.Set[b]);
        foreach (IMessage m in (IMessage[])[new WiresMsg(true, [wire], []), new WiresMsg(false, [], [wire]), new WireStartMsg(true, a, land.Set[a]), new WireStartMsg(false, default, 0)])
        {
            var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            m.Write(w);
            ms.Position = 0;
            var back = Protocol.Read(m.Type, new BinaryReader(ms));
            if (m is WiresMsg x && back is WiresMsg y) Assert.True(x.Reset == y.Reset && x.Added.SequenceEqual(y.Added) && x.Removed.SequenceEqual(y.Removed), "Drähte");
            else Assert.Equal(m, back, "Anfang");
        }
    }

    /// <summary>Steinboden von x0 bis x1 in der Reihe z, eins unter dem Ursprung.</summary>
    private static (BlockPos, ushort)[] Floor(Rig rig, int x0, int x1, int z = 0) => [.. Enumerable.Range(x0, x1 - x0 + 1).Select(x => (rig.At(x, -1, z), BlockIds.Stone))];

    [Test]
    public static void APoleIsFiveBlocksAndOneItem()
    {
        using var rig = new Rig();
        rig.Build([.. Floor(rig, 1, 3), (rig.At(3, 4), BlockIds.Stone)]);
        rig.Hold(BlockIds.PowerPole, 4);
        rig.Client.RequestPlace(rig.At(3), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("fünf") || c.Contains("5 freie")), rig.Pump, "braucht Höhe");
        rig.Place(rig.At(2), Top, Overheads.PoleAt(0, 1), "Fuß, der Träger quer zum Blick nach Osten");
        Assert.Eventually(() => Enumerable.Range(0, 5).All(i => rig.Block(rig.At(2, i)) == Overheads.PoleAt(i, 1)) && rig.Client.Inventory[0].Count == 3, rig.Pump, "ganz, einer verbraucht");

        bool Gone() => Enumerable.Range(0, 5).All(i => rig.Block(rig.At(2, i)) == BlockIds.Air);
        foreach (int part in (int[])[0, 2])
        {
            int before = rig.Settled(BlockIds.PowerPole);
            rig.Client.RequestBreak(rig.At(2, part));
            Assert.Eventually(Gone, rig.Pump, $"Teil {part} abgebaut: der ganze Mast ist weg");
            Assert.Equal(before + 1, rig.Settled(BlockIds.PowerPole), "genau ein Mast zurück");
            rig.Place(rig.At(2), Top, Overheads.PoleAt(0, 1), "wieder gesetzt");
            Assert.Eventually(() => Overheads.IsHead(rig.Block(rig.At(2, 4))), rig.Pump, "mit Kopf");
        }
        int total = rig.Settled(BlockIds.PowerPole);
        rig.Server.SetBlocks((rig.At(2, -1), BlockIds.Air));
        Assert.Eventually(Gone, rig.Pump, "Boden weg: er fällt");
        Assert.Equal(total + 1, rig.Settled(BlockIds.PowerPole), "Boden weg: genau ein Mast zurück");
    }

    [Test]
    public static void ThePlayerStringsAWireAndTakesItDown()
    {
        using var rig = new Rig();
        // zwei Masten in Reichweite, ein Isolator an einer Wand
        rig.Build([.. Floor(rig, -3, 3), (rig.At(3, 0, 2), BlockIds.Stone)]);
        rig.Server.SetPoleForTest(rig.At(-3), 1);
        rig.Server.SetPoleForTest(rig.At(3), 1);
        rig.Hold(BlockIds.Insulator, 1);
        ushort insulator = Overheads.InsulatorOn(0);
        rig.Place(rig.At(2, 0, 2), West, insulator, "Isolator an der Wand im Osten");
        BlockPos a = rig.At(-3, 4), b = rig.At(3, 4), c = rig.At(2, 0, 2);
        Assert.Eventually(() => Overheads.IsHead(rig.Block(a)) && Overheads.IsHead(rig.Block(b)), rig.Pump, "Masten stehen");

        rig.Hold(ItemIds.OverheadWire, 5);
        rig.Client.UseBlock(rig.At(-3, 1));
        Assert.Eventually(() => rig.Client.WireStart?.Pos == a, rig.Pump, "ein Klick auf die Stange meint den Kopf");
        rig.Client.UseBlock(rig.At(3));
        Assert.Eventually(() => rig.Client.World.Wires.Between(a, b) is not null && rig.Client.Inventory[0].Count == 4, rig.Pump, "gespannt, ein Stück verbraucht");
        Assert.Eventually(() => rig.Client.WireStart?.Pos == b, rig.Pump, "es geht vom zweiten Mast weiter");
        rig.Client.UseBlock(c);
        Assert.Eventually(() => rig.Client.World.Wires.Between(b, c) is not null && rig.Client.Inventory[0].Count == 3, rig.Pump, "zum Isolator");

        // noch einmal dieselben Enden: abnehmen
        Assert.Eventually(() => rig.Client.WireStart?.Pos == c, rig.Pump, "Ende am Isolator");
        rig.Client.UseBlock(rig.At(3));
        Assert.Eventually(() => rig.Client.World.Wires.Between(b, c) is null && rig.Client.Inventory[0].Count == 4 && rig.Client.WireStart is null, rig.Pump, "abgenommen, das Stück ist zurück");

        // weglegen vergisst das Ende
        rig.Client.UseBlock(rig.At(3));
        Assert.Eventually(() => rig.Client.WireStart?.Pos == b, rig.Pump, "gewählt");
        rig.Client.SelectSlot(3);
        Assert.Eventually(() => rig.Client.WireStart is null, rig.Pump, "andere Hand: vergessen");

        // Mast weg: der Draht fällt als Gegenstand
        int before = rig.Settled(ItemIds.OverheadWire);
        rig.Client.RequestBreak(rig.At(3, 1));
        Assert.Eventually(() => rig.Client.World.Wires.All.Count == 0, rig.Pump, "ohne Mast kein Draht");
        Assert.Equal(before + 1, rig.Settled(ItemIds.OverheadWire), "nichts geht verloren");
    }

    [Test]
    public static void TheServerRefusesWiresThatDoNotFit()
    {
        using var rig = new Rig();
        var o = new BlockPos(rig.O.X, 180, rig.O.Z);
        BlockPos P(int x, int z = 0) => o.Offset(x, 0, z);
        void Pole(int x, int z = 0)
        {
            rig.Server.SetBlocks((P(x, z).Offset(0, -1, 0), BlockIds.Stone));
            rig.Server.SetPoleForTest(P(x, z), 1);
        }
        foreach (int x in (int[])[0, 10, 33]) Pole(x);
        for (int i = 1; i <= Overheads.MaxWires; i++) Pole(0, i * 3);
        Assert.True(rig.Server.SetWireForTest(P(0), P(33))?.Contains("Zu weit") == true, "33 Blöcke sind zu weit");
        Assert.True(rig.Server.SetWireForTest(P(10), P(33)) is null, "23 nicht");
        rig.Server.SetBlocks([.. Enumerable.Range(-1, 3).SelectMany(z => Enumerable.Range(0, 6).Select(y => (P(5, z).Offset(0, y, 0), BlockIds.Stone)))]);
        Assert.True(rig.Server.SetWireForTest(P(0), P(10))?.Contains("im Weg") == true, "eine Mauer dazwischen");
        for (int i = 1; i <= Overheads.MaxWires; i++) Assert.Equal(null, rig.Server.SetWireForTest(P(0), P(0, i * 3)), $"Draht {i}");
        Pole(-10);
        Assert.True(rig.Server.SetWireForTest(P(0), P(-10))?.Contains("schon") == true, "mehr als vier hält kein Mast");
    }

    [Test]
    public static void AWireWithoutItsPoleComesDownByItself()
    {
        using var rig = new Rig();
        rig.Build(Floor(rig, 1, 3));
        rig.Stand();
        rig.Server.SetPoleForTest(rig.At(2), 1);
        BlockPos head = rig.At(2, 4), nothing = rig.At(2, 4, 6);
        Assert.Eventually(() => Overheads.IsHead(rig.Block(head)), rig.Pump, "Mast steht");
        rig.Server.AddLooseWireForTest(Wire.Of(head, Overheads.PoleAt(4, 1), nothing, Overheads.PoleAt(4, 1)));
        Assert.Eventually(() => rig.Client.World.Wires.All.Count == 0 && rig.Total(ItemIds.OverheadWire) == 1, rig.Pump, "der Draht fällt als Gegenstand herunter");
        Assert.True(Overheads.IsHead(rig.Block(head)), "der Mast bleibt stehen");
    }

    [Test]
    public static void AFarPowerStationKeepsRunningAndSurvivesARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos home, plant;
            const int spans = 9, step = 30; // 270 Blöcke: weit außerhalb dessen, was um den Spieler geladen bleibt
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var o = MechanicsTests.Area(a, Pump);
                home = new BlockPos(o.X, 190, o.Z);
                plant = home.Offset(spans * step, 0, 0);
                for (int i = 0; i <= spans; i++)
                {
                    server.SetBlocks((home.Offset(i * step, -1, 0), BlockIds.Stone));
                    server.SetPoleForTest(home.Offset(i * step, 0, 0), 1);
                    if (i > 0) Assert.Equal(null, server.SetWireForTest(home.Offset((i - 1) * step, 0, 0), home.Offset(i * step, 0, 0)), $"Feld {i}");
                }
                // am fernen Ende ein Akku, zu Hause eine Lampe
                server.SetBlocks((plant.Offset(1, -1, 0), BlockIds.Stone), (plant.Offset(1, 0, 0), BlockIds.Battery), (home.Offset(-1, -1, 0), BlockIds.Stone),
                    (home.Offset(-1, 0, 0), ElectricLamps.Kinds[0].First));
                server.SetBatteryForTest(plant.Offset(1, 0, 0), 1);
                Assert.Eventually(() => ElectricLamps.IsOn(a.World.GetBlock(home.Offset(-1, 0, 0))), Pump, "die Lampe leuchtet mit Strom aus 270 Blöcken Entfernung");
                Assert.True(!a.World.HasChunk(plant.Chunk) && a.World.Wires.All.Count == spans, "das Spiel kennt die Drähte, auch wo es kein Land hat");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < 11) { Pump(); Thread.Sleep(20); } // zweimal Aufräumen (alle fünf Sekunden)
                Assert.True(server.IsLoadedForTest(plant) && server.WiresForTest().Awake is > spans and <= GameServer.MaxAwakeColumns, "das Kraftwerk bleibt geladen");
                Assert.True(ElectricLamps.IsOn(a.World.GetBlock(home.Offset(-1, 0, 0))), "sie leuchtet noch");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.Wires.All.Count == spans, Pump, "nach dem Neustart hängen alle Drähte noch");
                Assert.Eventually(() => server.IsLoadedForTest(plant) && server.BatteryAt(plant.Offset(1, 0, 0)) > 0.5, Pump, "das ferne Land wird von selbst geladen", 30_000);
                Assert.Eventually(() => ElectricLamps.IsOn(a.World.GetBlock(home.Offset(-1, 0, 0))), Pump, "und die Lampe leuchtet wieder", 30_000);
                // Zwei Masten auf halber Strecke weg: Was dahinter liegt, hängt an keinem Spieler mehr und darf wieder schlafen
                server.SetBlocks((home.Offset(3 * step, 4, 0), BlockIds.Air), (home.Offset(4 * step, 4, 0), BlockIds.Air));
                Assert.Eventually(() => a.World.Wires.All.Count == spans - 3, Pump, "die drei Drähte an ihnen sind weg");
                Assert.Eventually(() => !server.IsLoadedForTest(plant), Pump, "ohne Leitung bleibt das ferne Land nicht geladen", 15_000);
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
