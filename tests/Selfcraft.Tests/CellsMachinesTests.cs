using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Denkendes Lager: Aufträge des Fertigers an Maschinen (Items/MachineBook.cs, GameServer.Cells.Machines.cs).</summary>
public static class CellsMachinesTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static readonly ushort Copper = Metals.Ingot(Metal.Copper), Iron = Metals.Ingot(Metal.Iron);
    private static ushort Birch => Trees.LogOf(TreeKind.Birch);
    private static ushort Board => Boards.OfLog(Birch);

    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos At;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, BlockPos? at = null)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 20,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            At = at ?? MechanicsTests.Area(Anna, Pump);
            Wait(() => Anna.World.HasChunk(At.Chunk) && Anna.World.HasChunk(P(3, 3, 3).Chunk) && Anna.World.HasChunk(P(-12, -2, -2).Chunk), "Bauplatz geladen");
        }

        public void Pump() => Anna.Poll(_ => { });
        public void Wait(Func<bool> condition, string what, int ms = 60000)
        {
            bool ok = false;
            long until = Environment.TickCount64 + ms;
            Assert.Eventually(() => (ok = condition()) || Environment.TickCount64 > until, Pump, what, ms + 5000);
            if (!ok) Assert.True(false, $"{what} (nach {ms / 1000} s nicht erfüllt; Aufträge: {string.Join(", ", Orders.Select(o => $"{o.Done}/{o.Wanted} {o.Item} „{o.Info}“"))}; Maschinen: {string.Join(", ", Server.StoreMachinesForTest())}; Akku {Server.BatteryAt(Battery):0.00}, Kabel {string.Join(" ", Enumerable.Range(1, 3).Select(x => Anna.World.GetBlock(P(x, 0, 1))))}, Ofen {Anna.World.GetBlock(Oven)}: {string.Join(" ", Slots(Oven).Select(s => $"{s.Count}×{s.Id}/{s.Data}"))}, Walzen {string.Join(" ", Slots(Rolls).Select(s => $"{s.Count}×{s.Id}/{s.Data}"))})");
        }


        public void Ticks(int n)
        {
            long to = Server.TickForTest + n;
            Wait(() => Server.TickForTest >= to, "Takte vergehen");
            Pump();
        }

        public BlockPos P(int x, int y = 0, int z = 0) => At.Offset(x, y, z);

        public void Build(params (BlockPos Pos, ushort Id)[] parts)
        {
            Server.SetBlocks(parts);
            Wait(() => parts.All(p => Anna.World.GetBlock(p.Pos) != BlockIds.Air || p.Id == BlockIds.Air), "aufgestellt");
        }

        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);
        public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);
        public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);

        public BlockPos Chest => P(2, 1);
        public BlockPos Crafter => P(2);
        public BlockPos Battery => P(1);
        public BlockPos Oven => P(3);
        public BlockPos Rolls => P(-8);
        public BlockPos Saw => P(-4);
        public BlockPos Drawer => P(-5, 0, 1);
        public BlockPos Engine => P(-9);
        public BlockPos[] All => [Chest, Crafter, Oven, Rolls, Saw, Drawer];

        /// <summary>So viele Stück liegen im ganzen Werk und am Boden.</summary>
        public int Everywhere(ushort id) => All.Sum(p => In(p, id)) + Server.LooseItemCount(id);

        public (ushort Item, int Wanted, int Done, bool Keep, string Info)[] Orders => Server.OrdersForTest();

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    private static ushort Turned(ushort machine, int port) => Enumerable.Range(0, 4).Select(f => Facings.Make(machine, f)).First(id => PowerNet.HasPort(id, port));

    /// <summary>
    /// Akku, Laufwerk, Fertiger, Truhe und Elektroofen Wand an Wand (zum Ofen führt ein Kabel), davon ab eine Lagerleitung zu Sägewerk, Drahtziehbank und Walzwerk. Eine Dampfmaschine treibt alle drei.
    /// </summary>
    private static void Yard(Game g, bool engine = true)
    {
        var parts = new List<(BlockPos, ushort)>
        {
            (g.Battery, BlockIds.Battery), (g.P(0), Cells.Drive), (g.Crafter, Cells.Crafter), (g.P(1, 1), BlockIds.Terminal3), (g.Chest, BlockIds.Chest), (g.Oven, BlockIds.ElectricFurnace),
            (g.P(-7), BlockIds.Axle), (g.P(-6), BlockIds.Axle), (g.P(-5), BlockIds.Distributor), (g.Saw, Turned(BlockIds.Sawmill, 1)), (g.Drawer, Turned(BlockIds.WireDrawer, 5)),
            (g.Rolls, (ushort)(Rolling.Mill + 2)), (g.P(-8, 1), (ushort)(Rolling.MillTop + 2)), (g.P(-5, 1, 1), BlockIds.StoragePipe),
        };
        for (int x = 1; x <= 3; x++) parts.AddRange([(g.P(x, -1, 1), BlockIds.Stone), (g.P(x, 0, 1), Cables.Make(Cables.Kinds[1], 3))]); // der Fertiger leitet nicht weiter
        for (int x = 0; x >= -7; x--) parts.Add((g.P(x, 1), BlockIds.StoragePipe));
        g.Build([.. parts]);
        g.Server.SetBatteryForTest(g.Battery, 1);
        g.Wait(() => Electrics.IsOn(g.Anna.World.GetBlock(g.Crafter)), "der Fertiger hat Strom");
        if (engine) Steam(g);
    }

    private static void Steam(Game g)
    {
        var at = g.Engine;
        g.Build((at.Offset(-1, -1, 0), BlockIds.Stone), (at.Offset(1, -1, 0), BlockIds.Stone), (at.Offset(0, -1, -1), BlockIds.Stone), (at.Offset(0, -1, 1), BlockIds.Stone),
            (at.Offset(0, -2, 0), BlockIds.Stone), (at.Offset(0, -1, 0), BlockIds.Water), (at, Facings.Make(BlockIds.SteamEngine, 1)));
        g.Server.PutInContainerForTest(at, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
        g.Server.LightForTest(at);
        g.Wait(() => g.Server.PowerAt(g.Rolls).Supply == Mechanics.SteamEnginePower && g.Server.PowerAt(g.Saw).Supply == Mechanics.SteamEnginePower
            && g.Server.PowerAt(g.Drawer).Supply == Mechanics.SteamEnginePower, "Kraft an allen drei");
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void TheMachineBookHoldsWhatTheMachinesCanDo()
    {
        Assert.True(MachineBook.For(ItemIds.CopperWire).Any(r => r.Way is { Machine: ContainerKind.WireDrawer } && r.Needs[0].Want == Copper), "Draht aus der Ziehbank");
        Assert.True(MachineBook.For(ItemIds.IronPlate).Any(r => r.Way is { Machine: ContainerKind.RollingMill, Hot: true, Program: (int)RollProgram.Sheet }), "Blech aus dem Walzwerk, glühend");
        Assert.True(MachineBook.For(Board).Any(r => r.Way is { Machine: ContainerKind.Sawmill }), "Bretter aus dem Sägewerk");
        Assert.True(MachineBook.For(Copper).Any(r => r.Way is { Machine: ContainerKind.ElectricFurnace }), "Barren aus dem Elektroofen");
        foreach (var kind in (ContainerKind[])[ContainerKind.Mill, ContainerKind.StampMill, ContainerKind.Lathe, ContainerKind.CasePress, ContainerKind.MillingMachine, ContainerKind.MachiningCenter])
            Assert.True(MachineBook.All.Any(r => r.Way!.Machine == kind) && MachineBook.Serves(kind), $"auch {kind}");
        foreach (var kind in (ContainerKind[])[ContainerKind.Anvil, ContainerKind.BlastFurnace, ContainerKind.TripHammer, ContainerKind.Chest, ContainerKind.Crafter])
            Assert.True(!MachineBook.Serves(kind), $"nicht {kind}");
        foreach (var r in MachineBook.All)
        {
            Assert.True(r.Way is not null && r.Count > 0 && r.Needs.All(n => n.Amount > 0 && n.Variants.Length > 0), $"{ItemRegistry.Get(r.Output).Name}: Mengen");
            Assert.True(MachineBook.Name(r.Way!.Machine).Length > 0, "die Maschine hat einen Namen");
            foreach (var need in r.Needs) Assert.True(MachineBook.Find(r.Output, r.Way.Machine, r.Way.Program, need.Want) is { Way: { } way } && way == r.Way, "nach dem Laden wiederzufinden");
        }
        Assert.True(!CraftBook.For(ItemIds.CopperWire).Any(r => r.Way is not null), "das Raster bleibt, wie es war");
    }

    [Test]
    public static void ThePlannerUsesOnlyMachinesOfTheStore()
    {
        CraftPlanner Planner(params ContainerKind[] machines) => new([new(Copper, 4)], new HashSet<ToolKind>(), new HashSet<ContainerKind>(machines));
        Assert.True(!Planner().Fits(ItemIds.CopperWire, 1), "ohne Ziehbank kein Draht");
        Assert.True(Planner(ContainerKind.WireDrawer).Fits(ItemIds.CopperWire, 1), "mit ihr schon");
    }

    [Test]
    public static void TheIngotIsMissingNotItsShavings()
    {
        ushort steel = Metals.Ingot(Metal.Steel);
        CraftPlanner Planner(params KeyValuePair<ushort, long>[] stock) => new(stock, new HashSet<ToolKind>(), new HashSet<ContainerKind> { ContainerKind.RollingMill, ContainerKind.ElectricFurnace });
        var none = Planner().Missing(ItemIds.SteelPlate, 2);
        Assert.True(none.Machines.Count == 0 && none.Items.Keys.SequenceEqual([steel]), $"für Stahlblech fehlt Stahl: {none.Text}");
        var some = Planner(KeyValuePair.Create(ItemIds.SwarfSteel, 1L)).Missing(ItemIds.SteelPlate, 1);
        Assert.True(some.Items.Keys.SequenceEqual([ItemIds.SwarfSteel]), $"liegen Späne da, fehlt der Rest davon: {some.Text}");
        Assert.True(Planner().Missing(steel, 1).Items.ContainsKey(ItemIds.SwarfSteel), "den Barren selbst bestellt: aus Spänen ginge es");
    }

    // ---------------- Im Spiel ----------------

    [Test]
    public static void WireSheetAndBoardsComeFromTheMachines()
    {
        using var g = new Game();
        Yard(g);
        g.Put(g.Chest, 0, S(Copper, 5));
        g.Put(g.Chest, 1, S(Iron, 3));
        g.Put(g.Chest, 2, S(Birch, 4));

        // Draht: Barren aus der Truhe in die Ziehbank, Draht zurück
        int wires = Mechanics.RecipeFor(ContainerKind.WireDrawer, Copper)!.OutputCount;
        g.Server.OrderForTest(g.Crafter, ItemIds.CopperWire, 2 * wires);
        g.Wait(() => g.In(g.Drawer, Copper) > 0, "Barren liegen in der Ziehbank");
        g.Wait(() => g.In(g.Chest, ItemIds.CopperWire) == 2 * wires && g.Orders.Length == 0, "Draht in der Truhe, Auftrag erledigt");
        Assert.True(g.In(g.Chest, Copper) == 3 && g.Everywhere(Copper) == 3, "zwei Barren sind verbraucht, nicht mehr");
        Assert.True(g.Server.StoreMachinesForTest().Length == 0, "die Ziehbank ist wieder frei");

        // Blech: erst im Elektroofen glühen, dann walzen
        g.Server.OrderForTest(g.Crafter, ItemIds.IronPlate, 2);
        g.Wait(() => g.In(g.Oven, Iron) > 0, "Barren glühen im Elektroofen");
        g.Wait(() => g.In(g.Rolls, Iron) > 0, "einer liegt zwischen den Walzen");
        g.Wait(() => g.In(g.Chest, ItemIds.IronPlate) == 2 && g.Orders.Length == 0, "Blech in der Truhe");
        Assert.True(g.Everywhere(Iron) == 1 && g.Everywhere(ItemIds.IronPlate) == 2, "drei Barren, zwei gewalzt");

        // Bretter: keine Säge im Lager, also macht es das Sägewerk
        int boards = Mechanics.RecipeFor(ContainerKind.Sawmill, Birch)!.OutputCount;
        g.Server.OrderForTest(g.Crafter, Board, 3 * boards);
        g.Wait(() => g.In(g.Chest, Board) == 3 * boards && g.Orders.Length == 0, "Bretter in der Truhe");
        Assert.True(g.Everywhere(Birch) == 1, "drei Stämme zersägt");
        Assert.True(g.All.Where(p => p != g.Chest).All(p => g.Slots(p).All(s => s.IsEmpty)), "alle Maschinen sind leer");
    }

    [Test]
    public static void ChainsRunFromOreToTheFinishedThing()
    {
        using var g = new Game();
        Yard(g);
        var melt = Mechanics.RecipeFor(ContainerKind.ElectricFurnace, ItemIds.MalachiteChunk)!;
        int wires = Mechanics.RecipeFor(ContainerKind.WireDrawer, Copper)!.OutputCount;
        int bars = 3, chunks = (int)System.Math.Ceiling(bars / (double)melt.OutputCount) * melt.InputCount;
        g.Put(g.Chest, 0, S(ItemIds.MalachiteChunk, chunks));
        g.Server.OrderForTest(g.Crafter, ItemIds.CopperWire, bars * wires);
        g.Wait(() => g.In(g.Oven, ItemIds.MalachiteChunk) > 0, "das Erz schmilzt");
        g.Wait(() => g.In(g.Chest, ItemIds.CopperWire) == bars * wires && g.Orders.Length == 0, "aus Erz wird Barren, aus Barren Draht");
        Assert.True(g.Everywhere(ItemIds.MalachiteChunk) == 0, "das Erz ist verbraucht");
    }

    [Test]
    public static void AStandstillIsNamedAndCancellingBringsEverythingBack()
    {
        using var g = new Game();
        Yard(g, engine: false);
        g.Put(g.Chest, 0, S(Copper, 6));
        g.Put(g.Chest, 1, S(Iron, 4));
        g.Server.OrderForTest(g.Crafter, ItemIds.CopperWire, 20);
        string drawer = BlockRegistry.Get(BlockIds.WireDrawer).Name;
        g.Wait(() => g.Orders is [{ Info: var info }] && info == $"{drawer} steht: keine Kraft", "der Auftrag sagt, dass die Ziehbank steht");
        Assert.True(g.In(g.Drawer, Copper) > 0 && g.Everywhere(Copper) == 6, "die Barren warten in ihr");
        g.Server.CancelOrdersForTest();
        g.Wait(() => g.In(g.Chest, Copper) == 6 && g.Server.StoreMachinesForTest().Length == 0, "abgebrochen: alle sechs liegen wieder im Lager");

        // Ein Auftrag am Walzwerk ohne Kraft: abgebrochen, während die Barren glühen
        g.Server.OrderForTest(g.Crafter, ItemIds.IronPlate, 3);
        g.Wait(() => g.In(g.Oven, Iron) + g.In(g.Rolls, Iron) == 3, "drei Barren unterwegs");
        g.Server.CancelOrdersForTest();
        g.Wait(() => g.In(g.Chest, Iron) == 4 && g.Everywhere(Iron) == 4 && g.Server.StoreMachinesForTest().Length == 0, "alle vier wieder da");

        // Fremdes in der Maschine: Es bleibt, und der Auftrag sagt es
        g.Put(g.Drawer, ContainerRules.MachineInSlot, S(Metals.Ingot(Metal.Gold), 2));
        g.Server.OrderForTest(g.Crafter, ItemIds.CopperWire, 4);
        g.Wait(() => g.Orders is [{ Info: var info }] && info == $"{drawer} ist belegt", "belegt");
        Assert.True(g.In(g.Drawer, Metals.Ingot(Metal.Gold)) == 2 && g.Everywhere(Copper) == 6, "nichts angerührt");
    }

    [Test]
    public static void APowerCutStopsButLosesNothing()
    {
        using var g = new Game();
        Yard(g);
        g.Put(g.Chest, 0, S(Iron, 6));
        g.Server.OrderForTest(g.Crafter, ItemIds.IronPlate, 6);
        g.Wait(() => g.In(g.Rolls, Iron) + g.In(g.Rolls, ItemIds.IronPlate) > 0, "es wird gewalzt");
        g.Server.SetBatteryForTest(g.Battery, 0);
        g.Ticks(80);
        Assert.Equal(6, g.Everywhere(Iron) + g.Everywhere(ItemIds.IronPlate), "ohne Strom: je Barren ein Blech oder der Barren selbst");
        g.Server.SetBatteryForTest(g.Battery, 1);
        g.Wait(() => g.In(g.Chest, ItemIds.IronPlate) == 6 && g.Orders.Length == 0, "mit Strom geht es weiter");
        Assert.True(g.Everywhere(Iron) == 0 && g.Everywhere(ItemIds.IronPlate) == 6, "sechs Bleche, sonst nichts");
    }

    [Test]
    public static void BrokenMachinesAndCraftersLeaveTheirGoods()
    {
        using var g = new Game();
        Yard(g, engine: false);
        g.Put(g.Chest, 0, S(Copper, 6));
        g.Server.OrderForTest(g.Crafter, ItemIds.CopperWire, 12);
        g.Wait(() => g.In(g.Drawer, Copper) > 0, "Barren in der Ziehbank");
        g.Server.SetBlocks((g.Drawer, BlockIds.Air));
        g.Wait(() => g.Server.StoreMachinesForTest().Length == 0, "die Maschine ist vergessen");
        g.Build((g.Drawer, Turned(BlockIds.WireDrawer, 5)));
        g.Server.ClearItemsForTest();
        g.Put(g.Chest, 0, S(Copper, 6));
        g.Wait(() => g.In(g.Drawer, Copper) > 0, "die neue bekommt neue Barren");
        g.Server.SetBlocks((g.Crafter, BlockIds.Air));
        g.Wait(() => g.Server.StoreMachinesForTest().Length == 0, "ohne Fertiger gehört sie niemandem mehr");
        Assert.True(g.Everywhere(Copper) == 6, "was in ihr lag, liegt noch darin");
    }

    [Test]
    public static void WorkInMachinesSurvivesLoading()
    {
        string dir = MechanicsTests.TempDir();
        int wires = Mechanics.RecipeFor(ContainerKind.WireDrawer, Copper)!.OutputCount;
        try
        {
            BlockPos at;
            using (var g = new Game(dir))
            {
                at = g.At;
                Yard(g, engine: false);
                g.Put(g.Chest, 0, S(Copper, 6));
                g.Put(g.Chest, 1, S(Iron, 5));
                g.Server.OrderForTest(g.Crafter, ItemIds.CopperWire, 2 * wires);
                g.Server.OrderForTest(g.Crafter, ItemIds.IronPlate, 5);
                g.Wait(() => g.In(g.Drawer, Copper) > 0 && g.In(g.Oven, Iron) + g.In(g.Rolls, Iron) == 5, "beide Maschinen sind beschickt");
                g.Server.Stop();
            }
            using (var g = new Game(dir, at))
            {
                g.Wait(() => g.Server.StoreMachinesForTest().Length == 2, "der Fertiger weiß noch, wem die Stücke gehören");
                Assert.True(g.Everywhere(Copper) == 6 && g.Everywhere(Iron) == 5, "nichts fehlt, nichts ist doppelt");
                Steam(g);
                g.Wait(() => g.Orders.Length == 0, "beide Aufträge werden fertig");
                Assert.True(g.In(g.Chest, ItemIds.IronPlate) == 5 && g.In(g.Chest, ItemIds.CopperWire) == 2 * wires && g.Everywhere(Copper) == 4 && g.Everywhere(Iron) == 0, "genau das Bestellte");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void GrabbersLeaveWorkForTheStoreAlone()
    {
        using var g = new Game();
        Yard(g);
        var bin = g.P(-5, 0, 3);
        g.Build((g.P(-5, 0, 2), (ushort)(BlockIds.Grabber + 2)), (bin, BlockIds.Chest)); // zieht aus der Ziehbank nach Süden; er hat keine Kraft, aber ein Trichter darunter bräuchte keine
        g.Build((g.Drawer.Offset(0, -1, 0), BlockIds.Hopper));
        g.Put(g.Chest, 0, S(Copper, 3));
        int wires = Mechanics.RecipeFor(ContainerKind.WireDrawer, Copper)!.OutputCount;
        g.Server.OrderForTest(g.Crafter, ItemIds.CopperWire, 3 * wires);
        g.Wait(() => g.In(g.Chest, ItemIds.CopperWire) == 3 * wires && g.Orders.Length == 0, "aller Draht kommt im Lager an");
        Assert.True(g.In(bin, ItemIds.CopperWire) == 0 && g.In(g.Drawer.Offset(0, -1, 0), ItemIds.CopperWire) == 0, "Trichter und Greifer nehmen ihn nicht weg");

        // Von Hand beschickt, nimmt der Trichter wieder alles
        g.Put(g.Drawer, ContainerRules.MachineInSlot, S(Copper, 1));
        g.Wait(() => g.In(g.Drawer.Offset(0, -1, 0), ItemIds.CopperWire) == wires, "wie sonst auch");
    }
}
