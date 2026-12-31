using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Denkendes Lager: Speicherzellen, Fertiger mit Aufträgen, Handterminal.</summary>
public static class CellsTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

    private const ushort Cell = ItemIds.StorageCell;

    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos At;
        public readonly List<string> Chats = [];
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, BlockPos? at = null)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            // Nach dem Laden steht Anna woanders: Der Bauplatz bleibt, wo er war
            At = at ?? MechanicsTests.Area(Anna, Pump);
            Wait(() => Anna.World.HasChunk(At.Chunk) && Anna.World.HasChunk(P(3, 3, 3).Chunk) && Anna.World.HasChunk(P(-3, -1, -4).Chunk), "Bauplatz geladen");
        }

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) Chats.Add(c.Text); });
        public void Wait(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, Pump, what, ms);

        /// <summary>So viele Servertakte laufen lassen.</summary>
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

        public void Stand(BlockPos feet)
        {
            var to = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - to).Length < 0.01, "steht dort");
            Anna.SendMove(to, 0, 0, false);
            Ticks(3);
        }

        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);
        public bool On(BlockPos pos) => Electrics.IsOn(Block(pos));
        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);
        public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);
        public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);
        public string Info(BlockPos pos) => Server.FurnaceInfoForTest(pos) ?? "";

        public void Give(int slot, ItemStack stack)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Wait(() => Assert.Placed(Anna.Inventory[slot], stack), "im Gepäck");
        }

        public void OpenBoard(BlockPos board)
        {
            Anna.UseBlock(board);
            Wait(() => Anna.Terminal is not null, "Lagerfenster offen");
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    /// <summary>
    /// Ein kleines Lager: Akku in der Mitte, links Laufwerk, rechts und hinten je ein Fertiger, darüber Brett und zwei Truhen, alles
    /// Wand an Wand (Strom und Lager brauchen so keine Leitung). Anna steht davor.
    /// </summary>
    private static (BlockPos Battery, BlockPos Drive, BlockPos Crafter, BlockPos Crafter2, BlockPos Board, BlockPos Chest) Yard(Game g, bool second = false)
    {
        var y = (Battery: g.P(1), Drive: g.P(0), Crafter: g.P(2), Crafter2: g.P(1, 0, 1), Board: g.P(1, 1), Chest: g.P(2, 1));
        g.Build((y.Battery, BlockIds.Battery), (y.Drive, Cells.Drive), (y.Crafter, Cells.Crafter), (y.Board, BlockIds.Terminal3), (y.Chest, BlockIds.Chest),
            (g.P(0, 1), BlockIds.StoragePipe), (g.P(1, 0, -3), BlockIds.Stone));
        if (second) g.Build((y.Crafter2, Cells.Crafter), (g.P(1, 1, 1), BlockIds.StoragePipe));
        g.Server.SetBatteryForTest(y.Battery, 1);
        g.Stand(g.P(1, 1, -3));
        g.Wait(() => g.On(y.Drive) && g.On(y.Crafter), "Laufwerk und Fertiger haben Strom");
        return y;
    }

    private static CraftPlanner Planner(params (ushort Id, long Count)[] stock) => new(stock.Select(s => new KeyValuePair<ushort, long>(s.Id, s.Count)), new HashSet<ToolKind>());

    private static CraftPlanner Planner(ToolKind tool, params (ushort Id, long Count)[] stock) =>
        new(stock.Select(s => new KeyValuePair<ushort, long>(s.Id, s.Count)), new HashSet<ToolKind> { tool });

    private static ushort Birch => Trees.LogOf(TreeKind.Birch);
    private const ushort Door = BlockIds.WoodDoor; // braucht nur Bretter
    private static ushort BirchBoard => Boards.OfLog(Birch);
    private static ItemStack Saw => S(Boards.SawOf(Metal.Copper));

    // ---------------- Regeln ----------------

    [Test]
    public static void ACellHoldsManyPiecesOfUpToSixtyFourKinds()
    {
        var slots = Enumerable.Repeat(ItemStack.Empty, Cells.CellKinds).ToArray();
        Assert.True(Cells.Insert(slots, S(BlockIds.Stone, 4000)).IsEmpty, "4000 Steine passen");
        Assert.Equal(50, Cells.Insert(slots, S(BlockIds.Dirt, 146)).Count, "zusammen 4096 Stück, der Rest bleibt draußen");
        Assert.Equal(1, Cells.Insert(slots, S(BlockIds.Stone, 1)).Count, "voll ist voll");

        System.Array.Fill(slots, ItemStack.Empty);
        var kinds = ItemRegistry.All.Where(d => d.Id != Cell && !Farming.IsPerishable(d.Id)).Take(Cells.CellKinds + 1).ToArray();
        foreach (var d in kinds.Take(Cells.CellKinds)) Assert.True(Cells.Insert(slots, S(d.Id)).IsEmpty, d.Name);
        Assert.Equal(1, Cells.Insert(slots, S(kinds[^1].Id)).Count, "die 65. Sorte passt nicht");
        Assert.True(Cells.Insert(slots, S(kinds[0].Id, 100)).IsEmpty, "von den vorhandenen schon");
        Assert.Equal(1, Cells.Insert(slots, S(Cell)).Count, "keine Zelle in der Zelle");

        // Werkzeuge behalten ihre Abnutzung: verschieden abgenutzt sind sie verschiedene Sorten
        System.Array.Fill(slots, ItemStack.Empty);
        Cells.Insert(slots, S(ItemIds.FlintAxe, 1, 3));
        Cells.Insert(slots, S(ItemIds.FlintAxe, 1, 7));
        Cells.Insert(slots, S(ItemIds.FlintAxe, 1, 3));
        Assert.True(slots[0] == S(ItemIds.FlintAxe, 2, 3) && slots[1] == S(ItemIds.FlintAxe, 1, 7), "je Abnutzung ein Feld");

        var cell = S(Cell, 1, Cells.PackFill(4096, 64), 5);
        Assert.True(Cells.PiecesOf(cell) == 4096 && Cells.KindsOf(cell) == 64 && Cells.LevelOf(cell) == 3, "Füllstand hin und zurück");
        Assert.True(Cells.LevelOf(S(Cell)) == 0 && Cells.LevelOf(S(Cell, 1, Cells.PackFill(1, 1))) == 1 && Cells.LevelOf(S(Cell, 1, Cells.PackFill(1, 40))) == 2, "Lämpchen");
        Assert.Equal("Speicherzelle (4096 von 4096 Stück, 64 von 64 Sorten)", ItemRegistry.Describe(cell), "Name");
        Assert.Equal("Speicherzelle (leer)", ItemRegistry.Describe(S(Cell)), "leere Zelle");
    }

    [Test]
    public static void RecipesAreAffordableAndEveryDeviceHasAControlBoard()
    {
        var made = CellsItems.Recipes().ToDictionary(r => r.Output.Id);
        foreach (ushort id in new[] { Cells.Drive, Cells.Crafter, ItemIds.HandTerminal })
            Assert.True(made[id].Inputs.Contains(ItemIds.ControlBoard), $"{ItemRegistry.Get(id).Name} hat eine Steuerplatine");
        Assert.True(made[Cell].Inputs.Contains(ItemIds.Chip) && !made[Cell].Inputs.Contains(ItemIds.ControlBoard), "in der Zelle stecken Chips");
        foreach (ushort id in new[] { Cells.Drive, Cells.Crafter, ItemIds.HandTerminal, Cell })
            Assert.True(ItemCatalog.Source(id).Length > 40 && made[id].Id is >= 1460 and < 1500, $"Kurztext zu {ItemRegistry.Get(id).Name}");
    }

    [Test]
    public static void MessagesSurviveTheTripAndNonsenseIsRejected()
    {
        IMessage[] all =
        [
            new CraftActionMsg(CraftAction.Keep, ItemIds.Stick, 64, 7), new HandTerminalMsg(), new CraftableMsg([ItemIds.Stick, BlockIds.Planks]),
            new CraftStateMsg(3, 2, [new(1, ItemIds.Stick, 64, 8, false, "Es fehlt: Stamm"), new(2, BlockIds.Planks, 10, 12, true, "")], ItemIds.Stick, 128),
        ];
        foreach (var m in all)
        {
            var back = Protocol.Decode(Protocol.Encode(m).AsSpan(4));
            Assert.True(m is CraftableMsg c ? c.Items.SequenceEqual(((CraftableMsg)back).Items) : m.Equals(back), $"{m.Type} hin und zurück");
        }
        void Rejected(MessageType type, params byte[] body)
        {
            bool thrown = false;
            try { Protocol.Decode([(byte)type, .. body]); }
            catch (InvalidDataException) { thrown = true; }
            catch (EndOfStreamException) { thrown = true; }
            Assert.True(thrown, $"{type} mit Unsinn");
        }
        Rejected(MessageType.CraftAction, [9, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        Rejected(MessageType.CraftAction, [1, 0]);
        Rejected(MessageType.CraftState, [.. new byte[14], 0xFF, 0xFF, 0xFF, 0xFF]);
    }

    // ---------------- Planen ----------------

    [Test]
    public static void ThePlannerWorksOutIntermediateSteps()
    {
        // Birkenstämme → Birkenbretter (mit der Säge) → was aus Brettern wird; am Ende bleibt nur der Rest
        var steps = new List<CraftStep>();
        var door = CraftBook.For(Door)[0];
        long planks = door.Needs.Sum(n => n.Amount);
        var p = Planner(ToolKind.Saw, (Birch, 100));
        Assert.True(p.Make(Door, 3, steps), "drei Türen aus Stämmen");
        Assert.True(steps[0].Recipe.Output == BirchBoard && steps[^1].Recipe.Output == Door && steps[^1].Runs == 3, "erst Bretter, dann Türen");
        long logs = steps[0].Runs, made = steps[0].Runs * steps[0].Recipe.Count;
        Assert.True(made >= 3 * planks && made < 3 * planks + steps[0].Recipe.Count, "nicht mehr Bretter als nötig");
        Assert.True(p.Stock(Birch) == 100 - logs && p.Stock(BirchBoard) == made - 3 * planks, "der gedachte Vorrat stimmt");

        // Ein Fehlschlag lässt den Vorrat, wie er ist
        p = Planner(ToolKind.Saw, (Birch, 1));
        steps.Clear();
        Assert.True(!p.Make(Door, 3, steps) && steps.Count == 0 && p.Stock(Birch) == 1, "ein Stamm reicht nicht für drei");
        Assert.True(!Planner((Birch, 100)).Fits(Door, 1), "ohne Säge keine Bretter und keine Tür");
    }

    [Test]
    public static void ThePlannerKnowsHowManyItCanMakeAndWhatIsMissing()
    {
        var door = CraftBook.For(Door)[0];
        int perDoor = door.Needs.Sum(n => n.Amount);
        int perSaw = CraftBook.For(BirchBoard)[0].Count;
        Assert.Equal(20L * perSaw / perDoor, Planner(ToolKind.Saw, (Birch, 20)).Most(Door, 1000), "zwanzig Stämme");
        Assert.Equal(2L, Planner(ToolKind.Saw, (Birch, 1000)).Most(Door, 2), "nicht mehr als gewollt");

        // Gemischte Hölzer: In einem Feld liegt eine Sorte, verschiedene Felder dürfen verschiedene haben
        Assert.Equal((long)perSaw * 4, Planner(ToolKind.Saw, (Birch, 2), (Trees.LogOf(TreeKind.Oak), 2)).Most(BirchBoard, 100) + Planner(ToolKind.Saw, (Trees.LogOf(TreeKind.Oak), 2)).Most(ItemIds.Board0, 100),
            "Birkenbretter nur aus Birke, Eichenbretter aus Eiche");

        var gap = Planner(ToolKind.Saw).Missing(Door, 1);
        Assert.True(gap.Text.Contains("Stamm (beliebig)") && gap.Tools.Count == 0, $"ohne alles fehlen Stämme ({gap.Text})");
        gap = Planner(ToolKind.Saw, (BirchBoard, perDoor - 1)).Missing(BirchBoard, 1);
        Assert.True(gap.Text.Contains(ItemRegistry.Get(Birch).Name), $"für Birkenbretter fehlen Birkenstämme ({gap.Text})");
        // die Truhe mit genug Holz, aber ohne Nägel: genau die Nägel fehlen, jedes Metall ist recht
        gap = Planner(ToolKind.Saw, (Birch, 20)).Missing(BlockIds.Chest, 1);
        Assert.Equal("Nägel und Bänder (beliebig)", gap.Text, "nur die Nägel fehlen");
        // Bretter gehen aus jeder Holzart: Reicht eine, fehlt kein Stamm, auch wenn von einer anderen zu wenig da ist
        gap = Planner(ToolKind.Saw, (Birch, 1), (Trees.LogOf(TreeKind.Pine), 20)).Missing(BlockIds.Chest, 4);
        Assert.Equal("4 × Nägel und Bänder (beliebig)", gap.Text, "vier Truhen aus Kiefer");
        gap = Planner(ToolKind.Saw, (Birch, 1), (Nails.Of(Metal.Iron), 9)).Missing(BlockIds.Chest, 3);
        Assert.Equal("Stamm (beliebig)", gap.Text, "ein Stamm ist da, für drei Truhen fehlt noch einer");
        foreach (ushort nails in Nails.All)
            Assert.Equal(1L, Planner(ToolKind.Saw, (Birch, 20), (nails, 1)).Most(BlockIds.Chest, 10), $"mit einem Satz ({ItemRegistry.Get(nails).Name}) wird eine Truhe fertig");
        gap = Planner((ItemIds.ControlBoard, 1), (ItemIds.Glass, 1), (ItemIds.CopperWire, 4)).Missing(Cells.Drive, 1);
        Assert.Equal("4 × Stahlblech", gap.Text, "nur das, was wirklich fehlt");
    }

    [Test]
    public static void CirclesNeverCountAsAWay()
    {
        // Jedes Ding, das sich über andere wieder in sich selbst verwandeln ließe: aus ihm selbst darf keines werden
        foreach (var r in CraftBook.All)
        {
            var p = Planner((r.Output, 1000));
            Assert.True(!p.Fits(r.Output, 1), $"{ItemRegistry.Get(r.Output).Name} aus sich selbst");
            Assert.True(p.Nodes <= CraftPlanner.CheckNodes + 1, "die Suche hört auf");
        }
    }

    [Test]
    public static void ToolsAreNeededButNotConsumed()
    {
        var firewood = CraftBook.All.First(r => r.Recipe.Tool == ToolKind.Axe && r.Output == ItemIds.Firewood);
        ushort log = firewood.Needs[0].Variants[0];
        Assert.True(!Planner((log, 64)).Fits(ItemIds.Firewood, 1), "ohne Beil kein Feuerholz");
        Assert.Equal("Beil", Planner((log, 64)).Missing(ItemIds.Firewood, 1).Text, "das Beil fehlt");
        Assert.True(Planner(ToolKind.Axe, (log, 64)).Fits(ItemIds.Firewood, 4), "mit Beil schon");
        // Ausrüstung wird nicht zu Werkstoff zerlegt
        Assert.True(CraftBook.All.All(r => ItemRegistry.Get(r.Output).Durability > 0 || r.Needs.All(n => n.Variants.All(v => ItemRegistry.Get(v).Durability == 0))), "nichts wird zerlegt");
        // Bretter fehlen mit Absicht: Blöcke zersägt niemand nebenbei wieder (CraftBook.Dismantles)
        int listed = Recipes.All.Count(r => !Boards.Is(r.Output.Id));
        Assert.True(CraftBook.All.Count > listed * 0.9, $"fast alle Rezepte stehen im Buch ({CraftBook.All.Count} von {listed})");
    }

    [Test]
    public static void ALargeStoreStaysCheap()
    {
        // 500 Sorten zu je 200 Stück: Jede Frage bleibt im festen Rahmen, die Vorauswahl lässt nichts aus
        var stock = ItemRegistry.All.Where(d => d.Durability == 0).Take(500).Select(d => (d.Id, 200L)).ToArray();
        var tools = Enum.GetValues<ToolKind>().ToHashSet();
        var planner = new CraftPlanner(stock.Select(s => new KeyValuePair<ushort, long>(s.Id, s.Item2)), tools);
        var reach = CraftBook.Reachable(stock.Select(s => s.Id), tools).ToHashSet();
        int worst = 0;
        foreach (ushort id in CraftBook.All.Select(r => r.Output).Distinct())
        {
            int before = planner.Nodes;
            bool fits = planner.Fits(id, 1);
            worst = Math.Max(worst, planner.Nodes - before);
            Assert.True(!fits || reach.Contains(id), $"{ItemRegistry.Get(id).Name} geht, fehlt aber in der Vorauswahl");
        }
        Assert.True(worst <= CraftPlanner.CheckNodes + 1, $"höchstens {CraftPlanner.CheckNodes} Schritte je Frage ({worst})");
        Assert.True(planner.Nodes < 60_000, $"die ganze Liste in {planner.Nodes} Schritten");
    }

    // ---------------- Laufwerk und Zellen ----------------

    [Test]
    public static void CellsBelongToTheStoreOnlyWithPowerAndNeverLoseAnything()
    {
        using var g = new Game();
        var y = Yard(g);
        g.Put(y.Drive, 0, S(Cell));
        g.Wait(() => g.Slots(y.Drive)[0].Extra > 0, "die Zelle bekommt ihre Kennung");
        int key = g.Slots(y.Drive)[0].Extra;
        for (int i = 0; i < ContainerRules.ChestSlots; i++) g.Put(y.Chest, i, S(ItemIds.Coal, 64));

        Luggage.Wear(g.Server, g.Anna, g.Pump);
        g.OpenBoard(y.Board);
        g.Give(Inventory.FirstContent, S(BlockIds.Dirt, 60));
        g.Give(Inventory.FirstContent + 1, S(ItemIds.FlintAxe, 1, 5));
        g.Anna.TerminalStoreAll();
        g.Wait(() => g.Server.CellForTest(key).Length == 2, "die Truhe ist voll, also kommt beides in die Zelle");
        g.Wait(() => g.Anna.Terminal!.Entries.Any(e => e.ItemId == BlockIds.Dirt && e.Count == 60) && g.Anna.Terminal.Entries.Any(e => e is { ItemId: ItemIds.FlintAxe, Data: 5 }),
            "das Lagerfenster zeigt es, das Beil mit seiner Abnutzung");
        g.Wait(() => g.Anna.Crafting is { Cells: 1, Crafters: 1 } && g.Anna.Terminal!.Chests == 1, "eine Zelle, ein Fertiger, eine Truhe");
        Assert.True(g.Slots(y.Drive)[0].Data == Cells.PackFill(61, 2), "die Zelle zeigt, wie voll sie ist");
        Assert.True(g.Server.GridAt(y.Drive) is { Want: Cells.DriveWatts + Cells.WattsPerCell }, "Grundverbrauch und eine Zelle");

        // Herausnehmen
        g.Anna.TerminalClick(BlockIds.Dirt, 0, 1);
        g.Wait(() => g.Anna.Cursor is { Id: BlockIds.Dirt, Count: 30 } && g.Server.StoredForTest(y.Board, BlockIds.Dirt) == 30, "die Hälfte in der Hand");
        g.Anna.TerminalClick(0, 0, 0);
        g.Wait(() => g.Server.StoredForTest(y.Board, BlockIds.Dirt) == 60, "und wieder hinein");

        // Strom weg: nicht erreichbar, aber noch da
        g.Server.SetBatteryForTest(y.Battery, 0);
        g.Wait(() => !g.On(y.Drive) && g.Anna.Terminal!.Entries.All(e => e.ItemId == ItemIds.Coal), "ohne Strom fehlt es im Fenster");
        Assert.True(g.Server.StoredForTest(y.Board, BlockIds.Dirt) == 0 && g.Server.CellForTest(key).Sum(s => s.Count) == 61, "der Inhalt ist nicht weg");
        Assert.True(g.Server.StoreForTest(y.Board, S(BlockIds.Dirt, 5)) == 5, "hinein geht auch nichts");
        g.Server.SetBatteryForTest(y.Battery, 1);
        g.Wait(() => g.Server.StoredForTest(y.Board, BlockIds.Dirt) == 60, "mit Strom ist alles wieder da");
    }

    [Test]
    public static void ACellKeepsItsContentsInAnotherDriveAndAfterLoading()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            int key;
            BlockPos at;
            using (var g = new Game(dir))
            {
                var y = Yard(g);
                var other = g.P(1, 0, -1);
                at = g.At;
                g.Build((other, Cells.Drive));
                g.Put(y.Drive, 0, S(Cell));
                g.Wait(() => g.Slots(y.Drive)[0].Extra > 0, "Kennung");
                key = g.Slots(y.Drive)[0].Extra;
                g.Server.SetBlocks((y.Chest, BlockIds.Air)); // nur die Zelle ist das Lager
                Assert.Equal(0, g.Server.StoreForTest(y.Board, S(BlockIds.Dirt, 64)) + g.Server.StoreForTest(y.Board, S(ItemIds.FlintAxe, 1, 9)), "eingelagert");

                // Mit der Hand herausziehen: Der Inhalt geht mit, das Lager hat ihn nicht mehr
                g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
                g.Anna.SelectSlot(0);
                g.Anna.UseBlock(y.Drive);
                g.Wait(() => g.Anna.Container?.Kind == ContainerKind.CellDrive, "Fenster des Laufwerks");
                Assert.True(g.Anna.Container!.Info.StartsWith($"65 von {Cells.CellPieces} Stück in einer Zelle"), g.Anna.Container.Info);
                g.Anna.ClickSlot(SlotArea.Container, 0, 0);
                g.Wait(() => g.Anna.Cursor is { Id: Cell } c && c.Extra == key && c.Data == Cells.PackFill(65, 2), "die Zelle am Mauszeiger, mit ihrem Füllstand");
                Assert.True(g.Server.StoredForTest(y.Board, BlockIds.Dirt) == 0, "das Lager hat sie nicht mehr");
                g.Anna.ClickSlot(SlotArea.Inventory, 5, 0);
                g.Anna.CloseInventory();
                g.Wait(() => g.Anna.Inventory[5].Extra == key, "im Gepäck");

                // In das andere Laufwerk
                g.Anna.UseBlock(other);
                g.Wait(() => g.Anna.Container?.Pos == other, "das andere Laufwerk");
                g.Anna.ClickSlot(SlotArea.Inventory, 5, 0);
                g.Wait(() => g.Anna.Cursor.Id == Cell, "Zelle in der Hand");
                g.Anna.ClickSlot(SlotArea.Container, 3, 0);
                g.Wait(() => g.Slots(other)[3].Extra == key && g.Server.StoredForTest(other, BlockIds.Dirt) == 64, "dort ist alles wieder da");
                g.Anna.CloseInventory();
                // Ein zweites Stück mit derselben Kennung (etwa aus einem alten Stand) verdoppelt nichts
                g.Put(y.Drive, 7, S(Cell, 1, 0, key));
                g.Put(other, 4, S(Cell, 1, 0, key));
                g.Ticks(12);
                Assert.Equal(64L, g.Server.StoredForTest(other, BlockIds.Dirt), "der Inhalt zählt nur einmal");
                g.Put(y.Drive, 7, ItemStack.Empty);
                g.Put(other, 4, ItemStack.Empty);

                // Die Zelle kommt ins Gepäck, dann wird gespeichert
                g.Put(other, 3, ItemStack.Empty);
                g.Give(6, S(Cell, 1, Cells.PackFill(65, 2), key));
                g.Server.Stop();
            }
            using (var g = new Game(dir, at))
            {
                var drive = g.P(0);
                g.Wait(() => g.Anna.Inventory[6].Extra == key && g.On(drive), "Gepäck und Strom sind noch da");
                Assert.True(g.Server.CellForTest(key).Sum(s => s.Count) == 65, "der Inhalt ist gespeichert, auch ohne Laufwerk");
                g.Put(drive, 0, g.Anna.Inventory[6]);
                g.Give(6, ItemStack.Empty);
                Assert.Equal(64L, g.Server.StoredForTest(drive, BlockIds.Dirt), "und im Laufwerk wieder zu haben");
                Assert.True(g.Server.CellForTest(key).Any(s => s == S(ItemIds.FlintAxe, 1, 9)), "das Beil mit seiner Abnutzung");
                g.Server.Stop();
            }
            using (var g = new Game(dir, at))
            {
                g.Wait(() => g.On(g.P(0)), "Strom");
                Assert.Equal(64L, g.Server.StoredForTest(g.P(0), BlockIds.Dirt), "auch mit der Zelle im Laufwerk gespeichert");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void BreakingADriveDropsTheCellsWithTheirContents()
    {
        using var g = new Game();
        var y = Yard(g);
        g.Server.SetBlocks((y.Chest, BlockIds.Air));
        g.Put(y.Drive, 0, S(Cell));
        g.Put(y.Drive, 1, S(Cell));
        g.Wait(() => g.Slots(y.Drive).Take(2).All(s => s.Extra > 0), "Kennungen");
        int[] keys = [.. g.Slots(y.Drive).Take(2).Select(s => s.Extra)];
        Assert.True(keys[0] != keys[1], "jede ihre eigene");
        Assert.Equal(0, g.Server.StoreForTest(y.Board, S(BlockIds.Dirt, 5000)), "5000 Stück in zwei Zellen");
        g.Build([.. from x in Enumerable.Range(-3, 7) from z in Enumerable.Range(-3, 7) select (g.P(x, -1, z), BlockIds.Stone)]);
        g.Server.ClearInventoryForTest("Anna");
        g.Stand(g.P(0, 0, -1));
        g.Anna.RequestBreak(y.Drive);
        g.Wait(() => g.Block(y.Drive) == BlockIds.Air, "abgebaut");
        g.Stand(y.Drive);
        g.Wait(() => g.Anna.Inventory.CountOf(Cell) == 2 && g.Anna.Inventory.CountOf(Cells.Drive) == 1, "beide Zellen und das Laufwerk aufgesammelt");
        var held = g.Anna.Inventory.Snapshot().Where(s => s.Id == Cell).ToArray();
        Assert.True(held.Select(s => s.Extra).Order().SequenceEqual(keys.Order()) && held.Sum(Cells.PiecesOf) == 5000, "mit Kennung und Füllstand");
        Assert.Equal(5000, keys.Sum(k => g.Server.CellForTest(k).Sum(s => s.Count)), "der Inhalt ist noch da");

        // Neu aufgestellt und eingesteckt: alles wieder erreichbar
        g.Build((y.Drive, Cells.Drive));
        foreach (var (c, i) in held.Select((c, i) => (c, i))) g.Put(y.Drive, i, c);
        g.Wait(() => g.Server.StoredForTest(y.Board, BlockIds.Dirt) == 5000, "alles wieder im Lager");
    }

    [Test]
    public static void FoodInACellSpoilsAndHotMetalCools()
    {
        using var g = new Game();
        var y = Yard(g);
        g.Server.SetBlocks((y.Chest, BlockIds.Air));
        g.Put(y.Drive, 0, S(Cell));
        g.Wait(() => g.Slots(y.Drive)[0].Extra > 0, "Kennung");
        int key = g.Slots(y.Drive)[0].Extra;
        g.Server.AirTemperatureForTest = 15; // 60 Tage später friert es sonst am Bauplatz, und Gefrorenes hält
        g.Server.StoreForTest(y.Board, S(ItemIds.RawMeat, 200));
        g.Wait(() => g.Server.CellForTest(key) is [{ Id: ItemIds.RawMeat, Count: 200, Data: > 0 }], "das Fleisch bekommt ein Datum");
        g.Server.PassDaysForTest(60);
        g.Wait(() => g.Server.CellForTest(key).All(s => s.Id != ItemIds.RawMeat), "und verdirbt wie in der Truhe");
        Assert.Equal(200, g.Server.CellForTest(key).Sum(s => s.Count), "die Stückzahl bleibt");
    }

    // ---------------- Fertiger und Aufträge ----------------

    [Test]
    public static void ACrafterWorksThroughIntermediateStepsAndCanBeOrderedFromTheWindow()
    {
        using var g = new Game();
        var y = Yard(g);
        g.Put(y.Chest, 0, S(Birch, 10));
        g.Put(y.Chest, 1, Saw);
        g.OpenBoard(y.Board);
        g.Anna.Craft(CraftAction.Watch, count: 1);
        g.Wait(() => g.Anna.Craftable is { } can && can.Contains(Door) && can.Contains(BirchBoard) && !can.Contains(ItemIds.Board0), "„Herstellbar“ kennt auch die Zwischenschritte");
        var door = CraftBook.For(Door)[0];
        int planks = door.Needs.Sum(n => n.Amount), perSaw = CraftBook.For(BirchBoard)[0].Count;
        g.Anna.Craft(CraftAction.Ask, Door);
        g.Wait(() => g.Anna.Crafting is { Asked: Door } c && c.Most == 10 * perSaw / planks, "so viele Türen gehen");

        g.Anna.Craft(CraftAction.Order, Door, 3);
        g.Wait(() => g.Anna.Crafting.Orders is [{ Item: Door, Wanted: 3, Have: 0, Keep: false, Info: "" }], "der Auftrag steht in der Liste");
        g.Wait(() => g.Server.BusyCraftersForTest() == 1 && g.Server.GridAt(y.Crafter) is { Want: Cells.CrafterWatts }, "der Fertiger arbeitet");
        g.Wait(() => g.In(y.Chest, Door) == 3, "drei Türen liegen im Lager");
        g.Wait(() => g.Anna.Crafting.Orders.Length == 0 && g.Server.GridAt(y.Crafter) is { Want: Cells.CrafterIdleWatts }, "der Auftrag ist aus der Liste, der Fertiger ruht");
        int runs = (3 * planks + perSaw - 1) / perSaw;
        Assert.True(g.In(y.Chest, Birch) == 10 - runs && g.In(y.Chest, BirchBoard) == runs * perSaw - 3 * planks, "verbraucht ist genau das Nötige, der Rest liegt im Lager");
        Assert.True(g.Slots(y.Chest).Single(s => s.Id == Saw.Id).Data == runs, "die Säge nutzt sich je Stamm einmal ab");
    }

    [Test]
    public static void MissingThingsAreNamedAndTheOrderGoesOnWhenTheyArrive()
    {
        using var g = new Game();
        var y = Yard(g);
        g.OpenBoard(y.Board);
        g.Put(y.Chest, 0, S(Birch, 1));
        g.Put(y.Chest, 1, Saw);
        g.Anna.Craft(CraftAction.Order, Door, 3);
        g.Wait(() => g.Anna.Crafting.Orders is [{ Info: { Length: > 0 } info }] && info.StartsWith("Es fehlt: ") && info.Contains("Stamm"), "die Liste sagt, was fehlt");
        g.Put(y.Chest, 5, S(Birch, 20));
        g.Wait(() => g.In(y.Chest, Door) == 3 && g.Anna.Crafting.Orders.Length == 0, "mit neuem Holz geht es von selbst weiter");

        // Holz ist noch da, für eine Truhe fehlen nur die Nägel; mit einem Satz wird sie fertig
        string nails = Recipes.IngredientName(Recipes.AnyNails);
        g.Anna.Craft(CraftAction.Order, BlockIds.Chest, 1);
        g.Wait(() => g.Anna.Crafting.Orders is [var order] && order.Info == $"Es fehlt: {nails}", "die Liste nennt die Nägel und sonst nichts");
        g.Put(y.Chest, 6, S(Nails.Of(Metal.Iron), 1));
        g.Wait(() => g.In(y.Chest, BlockIds.Chest) == 1 && g.Anna.Crafting.Orders.Length == 0, "mit Nägeln wird die Truhe fertig");
        Assert.Equal(0, g.In(y.Chest, Nails.Of(Metal.Iron)), "der Satz ist verbraucht");
    }

    [Test]
    public static void CancellingReturnsTheIngredients()
    {
        using var g = new Game();
        var y = Yard(g);
        g.Put(y.Chest, 0, S(Birch, 40));
        g.Put(y.Chest, 1, Saw);
        g.OpenBoard(y.Board);
        g.Anna.Craft(CraftAction.Order, BirchBoard, 200);
        g.Wait(() => g.In(y.Crafter, Birch) == 1 && g.Anna.Crafting.Orders.Length == 1, "ein Stamm ist im Fertiger");
        g.Anna.Craft(CraftAction.Cancel, order: g.Anna.Crafting.Orders[0].Id);
        g.Wait(() => g.Anna.Crafting.Orders.Length == 0 && g.Server.BusyCraftersForTest() == 0 && g.Slots(y.Crafter).All(s => s.IsEmpty), "abgebrochen, der Fertiger ist leer");
        int perSaw = CraftBook.For(BirchBoard)[0].Count;
        g.Ticks(40);
        Assert.Equal(40 * perSaw, g.In(y.Chest, Birch) * perSaw + g.In(y.Chest, BirchBoard), "nichts ging verloren");
        Assert.True(g.In(y.Chest, Saw.Id) == 1 && g.In(y.Chest, BirchBoard) < 200 && g.Server.BusyCraftersForTest() == 0, "und es geht nicht weiter");
    }

    [Test]
    public static void ToolsComeFromTheStoreAndWearOut()
    {
        using var g = new Game();
        var y = Yard(g);
        var firewood = CraftBook.All.First(r => r.Recipe.Tool == ToolKind.Axe && r.Output == ItemIds.Firewood);
        ushort log = firewood.Needs[0].Variants[0];
        int max = ItemRegistry.Get(ItemIds.FlintAxe).Durability;
        g.Put(y.Chest, 0, S(log, 30));
        g.Put(y.Chest, 1, S(ItemIds.FlintAxe, 1, max - 2)); // hält noch zweimal
        g.Put(y.Chest, 2, S(ItemIds.FlintAxe, 1, 0));
        g.Server.OrderForTest(y.Crafter, ItemIds.Firewood, 3 * firewood.Count);
        g.Wait(() => g.In(y.Chest, ItemIds.Firewood) == 3 * firewood.Count && g.Server.OrdersForTest().Length == 0, "dreimal gespalten");
        g.Wait(() => g.Slots(y.Crafter).All(s => s.IsEmpty), "der Fertiger ist leer");
        var axes = g.Slots(y.Chest).Where(s => s.Id == ItemIds.FlintAxe).ToArray();
        Assert.True(axes is [{ Data: 1 }], $"erst das fast stumpfe Beil, bis es zerbricht, dann das neue ({string.Join(", ", axes)})");

        // Ohne Beil steht das in der Liste
        g.Put(y.Chest, System.Array.FindIndex(g.Slots(y.Chest), s => s.Id == ItemIds.FlintAxe), ItemStack.Empty);
        g.Server.OrderForTest(y.Crafter, ItemIds.Firewood, 1);
        g.Wait(() => g.Server.OrdersForTest() is [{ Info: "Es fehlt: Beil" }], "das Beil fehlt");
    }

    /// <summary>Frischer Käse: Quark und Salz sind verbraucht, das Leinen ist nur Hilfsmittel und liegt danach wieder im Lager.</summary>
    [Test]
    public static void TheCheeseclothComesBackIntoTheStore()
    {
        using var g = new Game();
        var y = Yard(g);
        g.Put(y.Chest, 0, S(ItemIds.Quark, 9));
        g.Put(y.Chest, 1, S(ItemIds.Salt, 21));
        g.Put(y.Chest, 2, S(ItemIds.Linen, 2));
        g.Server.OrderForTest(y.Crafter, ItemIds.CheeseYoung, 8);
        g.Wait(() => g.In(y.Chest, ItemIds.CheeseYoung) == 8 && g.Server.OrdersForTest().Length == 0 && g.Slots(y.Crafter).All(s => s.IsEmpty), "acht frische Käse");
        Assert.True(g.In(y.Chest, ItemIds.Linen) == 2 && g.In(y.Chest, ItemIds.Quark) == 1 && g.In(y.Chest, ItemIds.Salt) == 1,
            $"übrig: {g.In(y.Chest, ItemIds.Linen)} Leinen, {g.In(y.Chest, ItemIds.Quark)} Quark, {g.In(y.Chest, ItemIds.Salt)} Salz");
    }

    [Test]
    public static void AFullStoreWaitsWithoutLosingTheResult()
    {
        using var g = new Game();
        var y = Yard(g);
        ushort wax = ItemIds.Beeswax;
        for (int i = 0; i < ContainerRules.ChestSlots; i++) g.Put(y.Chest, i, i == 0 ? S(wax, 10) : S(ItemIds.Coal, 64));
        g.Server.OrderForTest(y.Crafter, ItemIds.WaxSheet, 4);
        g.Wait(() => g.In(y.Crafter, ItemIds.WaxSheet) == 2 && g.Server.BusyCraftersForTest() == 0, "die Wachsplatten passen nicht hinein und bleiben im Fertiger");
        g.Wait(() => g.Info(y.Crafter).StartsWith("Wartet: Lager voll"), "das Fenster sagt es");
        g.Ticks(40);
        Assert.True(g.In(y.Crafter, ItemIds.WaxSheet) == 2 && g.In(y.Chest, wax) == 9, "er wartet");
        g.Put(y.Chest, 5, ItemStack.Empty);
        g.Wait(() => g.In(y.Chest, ItemIds.WaxSheet) == 4 && g.Server.OrdersForTest().Length == 0, "mit Platz geht es weiter");
        Assert.True(g.In(y.Chest, wax) == 8 && g.Slots(y.Crafter).All(s => s.IsEmpty), "genau zwei Wachs verbraucht");
    }

    [Test]
    public static void TwoCraftersShareTheWorkAndTheOrderOutlivesACrafter()
    {
        using var g = new Game();
        var y = Yard(g, second: true);
        g.Wait(() => g.On(y.Crafter2), "auch der zweite hat Strom");
        g.Put(y.Chest, 0, S(Birch, 60));
        g.Put(y.Chest, 1, Saw);
        g.Put(y.Chest, 2, Saw); // je Fertiger eine
        int perSaw = CraftBook.For(BirchBoard)[0].Count;
        g.OpenBoard(y.Board);
        g.Wait(() => g.Anna.Crafting.Crafters == 2, "zwei Fertiger am Lager");
        g.Anna.Craft(CraftAction.Order, BirchBoard, 20 * perSaw);
        g.Wait(() => g.Server.BusyCraftersForTest() == 2, "beide arbeiten zugleich");
        // Der Fertiger, an dem der Auftrag gemerkt ist, verschwindet: der andere macht weiter
        g.Server.SetBlocks((y.Crafter2, BlockIds.Air));
        g.Wait(() => g.Anna.Crafting is { Crafters: 1, Orders.Length: 1 }, "der Auftrag bleibt");
        g.Wait(() => g.In(y.Chest, BirchBoard) >= 20 * perSaw && g.Anna.Crafting.Orders.Length == 0, "und wird fertig");
        // Der letzte geht: Der Auftrag verfällt
        g.Anna.Craft(CraftAction.Order, BlockIds.Chest, 50);
        g.Wait(() => g.Server.OrdersForTest().Length == 1, "neuer Auftrag");
        g.Server.SetBlocks((y.Crafter, BlockIds.Air));
        g.Wait(() => g.Server.OrdersForTest().Length == 0 && g.Server.BusyCraftersForTest() == 0, "ohne Fertiger gibt es keinen Auftrag");
    }

    [Test]
    public static void AStockIsKeptAndOrdersSurviveLoading()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new Game(dir))
            {
                var y = Yard(g);
                at = g.At;
                g.Put(y.Chest, 0, S(ItemIds.Beeswax, 20));
                g.OpenBoard(y.Board);
                g.Anna.Craft(CraftAction.Keep, ItemIds.WaxSheet, 5);
                g.Wait(() => g.In(y.Chest, ItemIds.WaxSheet) == 6 && g.Server.BusyCraftersForTest() == 0, "mindestens fünf: dreimal zwei");
                g.Wait(() => g.Anna.Crafting.Orders is [{ Keep: true, Wanted: 5, Have: 6 }], "der Vorrat steht in der Liste");
                g.Ticks(60);
                Assert.Equal(6, g.In(y.Chest, ItemIds.WaxSheet), "mehr macht er nicht");
                g.Anna.TerminalClick(ItemIds.WaxSheet, 0, 0);
                g.Wait(() => g.Anna.Cursor.Count == 6 && g.In(y.Chest, ItemIds.WaxSheet) == 6, "herausgenommen und nachgefüllt");
                g.Anna.Craft(CraftAction.Keep, ItemIds.WaxSheet, 10);
                g.Wait(() => g.In(y.Chest, ItemIds.WaxSheet) == 10 && g.Anna.Crafting.Orders is [{ Wanted: 10 }], "dieselbe Regel, neue Menge");
                g.Anna.Craft(CraftAction.Order, Door, 4);
                g.Wait(() => g.Anna.Crafting.Orders.Length == 2, "dazu ein Auftrag, für den alles fehlt");
                g.Server.Stop();
            }
            using (var g = new Game(dir, at))
            {
                var chest = g.P(2, 1);
                g.Wait(() => g.Server.OrdersForTest() is [{ Item: Door, Wanted: 4, Done: 0, Keep: false }, { Item: ItemIds.WaxSheet, Wanted: 10, Keep: true }]
                    or [{ Item: ItemIds.WaxSheet, Wanted: 10, Keep: true }, { Item: Door, Wanted: 4, Done: 0, Keep: false }], "beides ist wieder da");
                g.Put(chest, System.Array.FindIndex(g.Slots(chest), s => s.Id == ItemIds.WaxSheet), ItemStack.Empty);
                g.Put(chest, 14, S(Birch, 40));
                g.Put(chest, 15, Saw);
                g.Wait(() => g.In(chest, ItemIds.WaxSheet) == 10 && g.In(chest, Door) == 4, "und es geht weiter");
                g.Stand(g.P(1, 1, -3));
                g.OpenBoard(g.P(1, 1));
                g.Anna.Craft(CraftAction.Keep, ItemIds.WaxSheet, 0);
                g.Wait(() => g.Anna.Crafting.Orders.Length == 0 && g.Server.OrdersForTest().Length == 0, "Menge 0 hebt den Vorrat auf");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void ACrafterLoadedInMidWorkPutsEverythingBack()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new Game(dir))
            {
                var y = Yard(g);
                at = g.At;
                g.Server.SetBatteryForTest(y.Battery, 0);
                g.Put(y.Crafter, 0, S(Birch, 2)); // wie mitten in der Arbeit gespeichert
                g.Put(y.Crafter, Cells.CrafterToolSlot, S(ItemIds.FlintAxe, 1, 4));
                g.Server.Stop();
            }
            using (var g = new Game(dir, at))
            {
                var chest = g.P(2, 1);
                g.Wait(() => g.In(chest, Birch) == 2 && g.Slots(chest).Any(s => s == S(ItemIds.FlintAxe, 1, 4)), "Zutaten und Werkzeug liegen wieder im Lager, auch ohne Strom");
                Assert.True(g.Slots(g.P(2)).All(s => s.IsEmpty), "der Fertiger ist leer");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void InvalidRequestsAreIgnored()
    {
        using var g = new Game();
        var y = Yard(g);
        // Ohne offenes Fenster
        g.Anna.Craft(CraftAction.Order, ItemIds.WaxSheet, 1);
        g.OpenBoard(y.Board);
        g.Anna.Craft(CraftAction.Order, ItemIds.WaxSheet, 0);
        g.Anna.Craft(CraftAction.Order, ItemIds.WaxSheet, -5);
        g.Anna.Craft(CraftAction.Order, ItemIds.WaxSheet, Cells.MaxAmount + 1);
        g.Anna.Craft(CraftAction.Order, ItemIds.Beeswax, 3); // dafür gibt es kein Rezept
        g.Anna.Craft(CraftAction.Order, 0, 3);
        g.Anna.Craft(CraftAction.Order, ushort.MaxValue, 3);
        g.Anna.Craft(CraftAction.Ask, ushort.MaxValue);
        g.Anna.Craft(CraftAction.Keep, ItemIds.WaxSheet, -1);
        g.Anna.Craft(CraftAction.Keep, ItemIds.WaxSheet, 0);
        g.Anna.Craft(CraftAction.Cancel, order: 12345);
        g.Anna.Craft(CraftAction.Order, ItemIds.WaxSheet, 7);
        g.Wait(() => g.Server.OrdersForTest().Length > 0, "der gültige kommt an");
        Assert.True(g.Server.OrdersForTest() is [{ Item: ItemIds.WaxSheet, Wanted: 7 }], "und nur er");

        // An einem Lager ohne Fertiger geht nichts, und ein fremder Auftrag lässt sich dort nicht abbrechen
        int id = 0;
        g.Wait(() => g.Anna.Crafting.Orders is [{ } o] && (id = o.Id) > 0, "Nummer des Auftrags");
        g.Anna.CloseInventory();
        g.Build((g.P(-2, 1), BlockIds.Terminal3), (g.P(-3, 1), BlockIds.Chest));
        g.Anna.UseBlock(g.P(-2, 1));
        g.Wait(() => g.Anna.Terminal?.Pos == g.P(-2, 1), "das andere Brett");
        g.Anna.Craft(CraftAction.Cancel, order: id);
        g.Anna.Craft(CraftAction.Order, ItemIds.WaxSheet, 2);
        g.Ticks(10);
        Assert.True(g.Server.OrdersForTest().Length == 1 && g.Anna.Crafting.Crafters == 0, "nichts geschehen");

        // In die Felder des Fertigers legt niemand etwas
        g.Anna.CloseInventory();
        g.Give(3, S(BlockIds.Dirt, 5));
        g.Anna.UseBlock(y.Crafter);
        g.Wait(() => g.Anna.Container?.Kind == ContainerKind.Crafter, "sein Fenster");
        g.Anna.ClickSlot(SlotArea.Inventory, 3, 0);
        g.Anna.ClickSlot(SlotArea.Container, 2, 0);
        g.Ticks(10);
        Assert.True(g.Slots(y.Crafter).All(s => s.IsEmpty) && g.Anna.Cursor.Count == 5, "nur Anzeige");
    }

    // ---------------- Handterminal ----------------

    [Test]
    public static void TheHandTerminalOpensTheStoreWithinRadioRange()
    {
        using var g = new Game();
        BlockPos battery = g.P(0), board = g.P(1), chest = g.P(0, 3), drive = g.P(-1), crafter = g.P(0, -1);
        g.Build((battery, BlockIds.Battery), (board, BlockIds.RadioBoard), (chest, BlockIds.Chest), (drive, Cells.Drive), (crafter, Cells.Crafter),
            (g.P(0, -1, -12), BlockIds.Stone), (g.P(0, -1, -18), BlockIds.Stone));
        g.Server.SetBatteryForTest(battery, 1);
        g.Put(chest, 0, S(ItemIds.Beeswax, 8));
        g.Put(drive, 0, S(Cell));
        g.Wait(() => g.On(board) && g.On(drive) && g.On(crafter), "alles hat Strom");
        int full = ElectricItems.FullCharge(ItemIds.HandTerminal);
        Assert.Equal(Cells.TerminalSeconds, full, "Ladung in Sekunden");

        g.Stand(g.P(0, 0, -18));
        g.Give(0, S(ItemIds.HandTerminal));
        g.Anna.SelectSlot(0);
        g.Anna.OpenHandTerminal();
        g.Wait(() => g.Chats.Any(c => c.Contains("kein Funkbrett in Reichweite")), "zu weit weg");
        Assert.True(g.Anna.Terminal is null, "nichts geht auf");

        g.Stand(g.P(0, 0, -12)); // weiter als acht Blöcke, aber im Umkreis des Funkbretts
        g.Anna.OpenHandTerminal();
        g.Wait(() => g.Anna.Terminal?.Pos == board && g.Anna.Terminal.Entries.Any(e => e is { ItemId: ItemIds.Beeswax, Count: 8 }), "das Lager per Funk");
        g.Wait(() => g.Anna.Crafting is { Cells: 1, Crafters: 1 }, "samt Zellen und Fertiger, die der Funk findet");
        g.Anna.Craft(CraftAction.Order, ItemIds.WaxSheet, 4);
        g.Wait(() => g.Server.StoredForTest(board, ItemIds.WaxSheet) == 4, "auch Aufträge gehen von hier");
        g.Wait(() => g.Anna.Inventory[0].Data >= 2 && g.Anna.Terminal is not null, "offen kostet es Ladung, zu geht das Fenster nicht");
        int used = g.Anna.Inventory[0].Data;
        g.Anna.CloseInventory();
        g.Ticks(50);
        Assert.True(g.Anna.Inventory[0].Data <= used + 1, "geschlossen kostet es nichts");

        // Hinausgehen schließt das Fenster
        g.Anna.OpenHandTerminal();
        g.Wait(() => g.Anna.Terminal is not null, "wieder offen");
        g.Stand(g.P(0, 0, -18));
        g.Wait(() => g.Anna.Terminal is null, "außer Reichweite geht es zu");

        // Leer: erst schließt es sich, dann öffnet es nicht mehr; die Ladestation füllt es
        g.Stand(g.P(0, 0, -12));
        g.Give(0, S(ItemIds.HandTerminal, 1, full - 1));
        g.Anna.OpenHandTerminal();
        g.Wait(() => g.Anna.Terminal is not null, "ein letztes Mal");
        g.Wait(() => g.Anna.Terminal is null && ElectricItems.IsEmpty(g.Anna.Inventory[0]), "leer und zu");
        g.Chats.Clear();
        g.Anna.OpenHandTerminal();
        g.Wait(() => g.Chats.Any(c => c.Contains("Handterminal: leer")), "leer öffnet es nichts");
        g.Build((g.P(0, 0, 1), BlockIds.Charger));
        g.Put(g.P(0, 0, 1), 0, S(ItemIds.HandTerminal, 1, 40));
        g.Wait(() => g.Slots(g.P(0, 0, 1))[0] is { Id: ItemIds.HandTerminal, Data: 0 }, "die Ladestation lädt es");

        // Funkbrett ohne Strom: kein Lager
        g.Give(0, S(ItemIds.HandTerminal));
        g.Server.SetBatteryForTest(battery, 0);
        g.Wait(() => !g.On(board), "Strom weg");
        g.Chats.Clear();
        g.Anna.OpenHandTerminal();
        g.Wait(() => g.Chats.Any(c => c.Contains("kein Funkbrett in Reichweite")), "ohne Strom findet es nichts");
    }

    // ---------------- Was man sieht ----------------

    [Test]
    public static void TheDriveShowsItsCellsAndTheCrafterItsWork()
    {
        using var g = new Game();
        var y = Yard(g);
        ItemStack[] Shown(BlockPos p) => g.Anna.Displays.GetValueOrDefault(p) ?? [];
        g.Wait(() => Shown(y.Drive).Length == 0 && Shown(y.Crafter).Length == Cells.CrafterSlots && Shown(y.Crafter).All(s => s.IsEmpty), "leer, der Fertiger ruht");
        g.Put(y.Drive, 2, S(Cell));
        g.Wait(() => Shown(y.Drive).Length == Cells.DriveSlots && Shown(y.Drive)[2].Id == Cell && Cells.LevelOf(Shown(y.Drive)[2]) == 0, "die leere Zelle steckt im dritten Schacht");
        g.Server.SetBlocks((y.Chest, BlockIds.StoragePipe)); // nur die Zelle ist das Lager
        g.Server.StoreForTest(y.Board, S(ItemIds.Beeswax, 40));
        g.Wait(() => Cells.LevelOf(Shown(y.Drive)[2]) == 1, "ein Lämpchen");
        g.Server.OrderForTest(y.Crafter, ItemIds.WaxSheet, 30);
        g.Wait(() => Shown(y.Crafter) is { Length: Cells.CrafterSlots } s && s[Cells.CrafterToolSlot].Id == ItemIds.WaxSheet && s.Take(Cells.CrafterToolSlot).Any(i => i.Id == ItemIds.Beeswax),
            "auf der Werkplatte liegt das Wachs, dahinter steht das Ergebnis");
        g.Server.StoreForTest(y.Board, S(BlockIds.Dirt, 4096));
        g.Wait(() => Cells.LevelOf(Shown(y.Drive)[2]) == 3, "voll");
    }

    [Test]
    public static void ModelsStayInTheirBlockAndLampsFollowTheLevel()
    {
        static ItemStack Filled(int pieces) => S(Cell, 1, Cells.PackFill(pieces, pieces == 0 ? 0 : 1), 7);
        ItemStack[] cells = [Filled(0), Filled(100), Filled(3000), Filled(4096), Filled(1), Filled(4096), Filled(0), Filled(2500)];
        int Lit(ushort block, params ItemStack[] items) => Models.Shown(block, items).Count(b => Models.TileGlows(b.Tile));
        ushort on = Modern.With(Cells.Drive, true);
        Assert.True(Lit(on, Filled(0)) == 0 && Lit(on, Filled(9)) == 1 && Lit(on, Filled(3000)) == 2 && Lit(on, Filled(4096)) == 3, "ein, zwei, drei Lämpchen");
        Assert.Equal(0, Lit(Cells.Drive, cells), "ohne Strom ist alles dunkel");
        for (int facing = 0; facing < 4; facing++)
        {
            ushort drive = (ushort)(on + facing);
            foreach (var b in Models.Shown(drive, cells).Concat(Models.Block(drive)!).Concat(Models.Block((ushort)(Cells.Crafter + facing))!))
            {
                var (x0, y0, z0, x1, y1, z1) = Models.Bounds([b]);
                Assert.True(System.Math.Min(x0, System.Math.Min(y0, z0)) >= -0.002f && System.Math.Max(x1, System.Math.Max(y1, z1)) <= 1.002f, $"ragt aus dem Block: {b}");
            }
            var (gantry, carriage, head) = Models.CrafterParts(facing);
            Assert.True(!gantry.IsEmpty && !carriage.IsEmpty && !head.IsEmpty, "Portal, Schlitten, Werkzeug");
        }
    }

    // ---------------- Große Lager ----------------

    [Test]
    public static void ManyKindsAndOrdersRunSideBySide()
    {
        using var g = new Game();
        var y = Yard(g, second: true);
        for (int i = 0; i < Cells.DriveSlots; i++) g.Put(y.Drive, i, S(Cell));
        g.Wait(() => g.Slots(y.Drive).All(s => s.Extra > 0), "acht Zellen");
        // 500 Sorten, zuerst alles, was in Rezepten steckt (damit es viel zu rechnen gibt), ohne Stämme, Bretter und Wachs (damit die
        // Zahlen unten stimmen)
        var parts = CraftBook.All.SelectMany(r => r.Needs).SelectMany(n => n.Variants).ToHashSet();
        var kinds = ItemRegistry.All.OrderBy(d => !parts.Contains(d.Id)).Where(d => d.Durability == 0 && d.Id != Cell && !Farming.IsPerishable(d.Id) && !Trees.IsAnyLog(d.Id) && !Trees.IsPlanks(d.Id) && !Boards.Is(d.Id) && !LaidLogs.IsPeeled(d.Id)
            && d.Id is not (ItemIds.Beeswax or ItemIds.WaxSheet or BlockIds.Chest)).Take(500).ToArray();
        Assert.Equal(500, kinds.Length, "genug Sorten");
        foreach (var d in kinds) Assert.Equal(0, g.Server.StoreForTest(y.Board, S(d.Id, 20)), d.Name);
        g.Put(y.Chest, 15, S(ItemIds.Beeswax, 60));
        g.Put(y.Chest, 14, S(Birch, 60));
        g.Put(y.Chest, 13, Saw);
        g.Put(y.Chest, 12, Saw);
        g.Put(y.Chest, 11, S(Nails.Of(Metal.Copper), 18)); // je Truhe eine Lage Nägel und Bänder
        g.OpenBoard(y.Board);
        g.Server.StateForTest("Anna"); // setzt den längsten Takt zurück
        g.Server.LongestCellsTickForTest();
        g.Anna.Craft(CraftAction.Watch, count: 1);
        g.Wait(() => g.Anna.Craftable is not null, "die Liste kommt, über Takte verteilt");
        Assert.True(g.Anna.Craftable!.Length > 60, $"viel Herstellbares ({g.Anna.Craftable.Length} von {CraftBook.All.Select(r => r.Output).Distinct().Count()})");
        string list = g.Server.StateForTest("Anna").Split(", ")[^1];
        for (int i = 0; i < 12; i++) g.Anna.Craft(CraftAction.Order, i % 2 == 0 ? ItemIds.WaxSheet : BlockIds.Chest, i % 2 == 0 ? 4 : 3);
        g.Anna.Craft(CraftAction.Keep, BirchBoard, 12);
        g.Wait(() => g.Server.OrdersForTest().Length >= 12, "zwölf Aufträge und ein Vorrat");
        g.Wait(() =>
        {
            g.Server.SetBatteryForTest(y.Battery, 1); // ein Akku allein hält das nicht durch
            return g.Server.OrdersForTest() is [{ Keep: true }] && g.Server.StoredForTest(y.Board, BirchBoard) >= 12;
        }, "alle werden fertig", 120_000);
        Assert.True(g.Server.StoredForTest(y.Board, ItemIds.WaxSheet) == 24 && g.Server.StoredForTest(y.Board, BlockIds.Chest) == 18, "jeder genau einmal");
        Console.WriteLine($"        großes Lager, längster Takt: Liste {list["längster ".Length..]}, Aufträge {g.Server.StateForTest("Anna").Split(", ")[^1]["längster ".Length..]}, davon das denkende Lager höchstens {g.Server.LongestCellsTickForTest():0.0} ms");
    }
}
