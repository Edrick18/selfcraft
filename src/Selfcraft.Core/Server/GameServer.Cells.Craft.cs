using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Ein Auftrag oder Vorrat im Spielstand.</summary>
public sealed class SavedOrder
{
    public ushort Item { get; set; }
    public int Wanted { get; set; }
    public int Done { get; set; }
    public bool Keep { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
}

/// <summary>
/// Denkendes Lager: Fertiger und Aufträge.
///
/// <para>Ein Auftrag gehört dem Lager, gemerkt wird er an einem seiner Fertiger. Alle Fertiger desselben Lagers teilen sich die Schritte:
/// Der Plan (<see cref="CraftPlanner"/>) zerlegt die Aufträge der Reihe nach in Schritte, jeder freie Fertiger nimmt sich den vordersten
/// Auftrag, für den etwas geht, und davon den letzten möglichen Schritt, holt die Zutaten, stellt einmal her und legt das Ergebnis ins
/// Lager. So wird ein großer Auftrag Stück für Stück fertig, statt erst alle Vorarbeiten zu häufen.</para>
///
/// <para><b>Nichts geht verloren:</b> Geholtes liegt in den Feldern des Fertigers, also in der Welt und im Spielstand. Hat er keine
/// Arbeit (abgebrochen, neu geladen, Lager war voll), räumt er seine Felder zurück ins Lager.</para>
///
/// <para><b>Aufwand:</b> Das Lager wird nur abgesucht, wenn ein Auftrag, ein Vorrat oder ein belegter Fertiger daran hängt, und zwar
/// zweimal je Sekunde. Geplant wird in Stücken über die Takte (<see cref="PlanNodesPerTick"/>) und erst wieder, wenn der alte Plan
/// abgearbeitet ist und sich am Vorrat etwas geändert hat.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft holen und bringen die Fertiger (Takte); so oft kommt auch der Strom.</summary>
    private const int CrafterTicks = 10;

    /// <summary>Höchstens so viele Rechenschritte beim Planen je Takt, für alle Lager zusammen (eine angefangene Frage läuft zu Ende).</summary>
    private const int PlanNodesPerTick = 1500;

    /// <summary>So lange bleibt ein Plan mindestens stehen, auch wenn sich der Vorrat ändert.</summary>
    private const int ReplanTicks = TicksPerSecond;

    private sealed class CraftOrder
    {
        public required int Id { get; init; }
        public required ushort Item { get; init; }

        /// <summary>Bestellte Menge, beim Vorrat (<see cref="Keep"/>) die, die immer da sein soll.</summary>
        public int Wanted { get; set; }
        public int Done { get; set; }
        public bool Keep { get; init; }

        /// <summary>Der Fertiger, an dem er gemerkt ist; mit ihm zieht er in dessen Lager.</summary>
        public BlockPos Home { get; set; }

        /// <summary>Was fehlt, leer, wenn nichts.</summary>
        public string Info { get; set; } = "";

        /// <summary>Welche Maschine für ihn gerade steht, leer, wenn keine (GameServer.Cells.Machines.cs).</summary>
        public string Halt { get; set; } = "";

        public string Shown => Halt.Length > 0 ? Halt : Info;
    }

    private sealed record CraftJob(CraftRecipe Recipe, int Order, bool Final);

    private sealed class PlannedStep(CraftStep step, CraftOrder order)
    {
        public CraftStep Step => step;
        public CraftOrder Order => order;
        public bool Final => step.Recipe.Output == order.Item;
        public long Runs { get; set; } = step.Runs;
    }

    /// <summary>Der Plan eines Lagers, gemerkt unter seinem ersten Fertiger.</summary>
    private sealed class CraftPlan
    {
        public List<PlannedStep> Steps = [];
        public bool Dirty = true;
        public long At = -ReplanTicks;
        public long Stock = -1; // Prüfsumme des Vorrats, mit dem geplant wurde
        public PlanRun? Run;
    }

    /// <summary>Eine Planung, die noch läuft: der gedachte Vorrat und was noch dran ist.</summary>
    private sealed class PlanRun(CraftPlanner planner, IEnumerable<CraftOrder> orders)
    {
        public CraftPlanner Planner => planner;
        public Queue<CraftOrder> Rest { get; } = new(orders);
        public List<PlannedStep> Steps { get; } = [];
    }

    private readonly List<CraftOrder> _orders = [];
    private readonly Dictionary<BlockPos, CraftJob> _jobs = new();
    private readonly Dictionary<BlockPos, CraftPlan> _plans = new();
    private int _nextOrder = 1;

    // ---------------- Welches Lager, welcher Vorrat ----------------

    /// <summary>
    /// Das Lager dieses Fertigers und alle Fertiger darin: über die Leitung, und wenn daran kein Brett hängt, das des nächsten Funkbretts,
    /// das ihn findet. Einen Fertiger, den nur der Funk findet, der aber an seiner Leitung ein eigenes Brett hat, zählt nur dort.
    /// </summary>
    private (StorageNet Net, List<BlockPos> Crafters) CraftNetAt(BlockPos p)
    {
        var net = NetworkAt(p);
        if (net.TerminalTier == 0)
            foreach (var board in _radioBoards.Where(b => InRadioRange(b, p) && Loaded(b)).OrderBy(b => (b.Center - p.Center).Length))
                if (NetworkAt(board) is var radio && radio.Crafters.Contains(p))
                {
                    net = radio;
                    break;
                }
        net = Only(net, q => MachineMayReach(p, q)); // nicht aus fremden oder verschlossenen Truhen (Content/Protection)
        return (net, CraftersOf(net));
    }

    private List<BlockPos> CraftersOf(StorageNet net) =>
        [.. net.Crafters.Where(c => !net.ByRadio.Contains(c) || NetworkAt(c).TerminalTier == 0).OrderBy(c => (c.X, c.Y, c.Z))];

    /// <summary>
    /// Was die Fertiger verbrauchen dürfen, und welche Werkzeuge da sind. Stücke mit eigenem Innenleben (zusammengebaute Rüstung, geladene
    /// Armbrust, Mahlzeit) bleiben außen vor.
    /// </summary>
    private static (Dictionary<ushort, long> Stock, HashSet<ToolKind> Tools) StockOf(StorageNet net)
    {
        var stock = new Dictionary<ushort, long>();
        var tools = new HashSet<ToolKind>();
        foreach (var c in net.Chests)
        foreach (var s in c.Slots)
        {
            if (s.IsEmpty) continue;
            if (ItemRegistry.Tool(s) is { } tool)
            {
                tools.Add(tool.Kind);
                if (Boards.IsSaw(tool)) tools.Add(ToolKind.Saw);
            }
            if (s.Extra == 0) stock[s.Id] = stock.GetValueOrDefault(s.Id) + s.Count;
        }
        foreach (var (key, liters) in LitersIn(net)) // am Fassanschluss (Content/Pipeline)
            stock[key.Id] = System.Math.Max(stock.GetValueOrDefault(key.Id), liters); // Honig: nur eine Sorte je Eimer
        return (stock, tools);
    }

    private static long Checksum(Dictionary<ushort, long> stock, HashSet<ToolKind> tools)
    {
        long sum = tools.Sum(t => 1L << (int)t);
        foreach (var (id, n) in stock) sum += (id * 0x9E3779B97F4A7C15UL is var h ? (long)(h ^ h >> 29) : 0) * n;
        return sum;
    }

    // ---------------- Takt ----------------

    private void TickCrafters()
    {
        if (_orders.Count == 0 && _jobs.Count == 0 && _machineJobs.Count == 0 && _plans.Count == 0 && _workTick % (CrafterTicks * 10) != CrafterTicks / 2) return;
        foreach (var p in _jobs.Keys.Where(p => Loaded(p) && !Cells.IsCrafter(_world.GetBlock(p))).ToList()) _jobs.Remove(p);
        foreach (var o in _orders.ToList())
            if (Loaded(o.Home) && !Cells.IsCrafter(_world.GetBlock(o.Home))) MoveOrder(o);
        foreach (var j in _machineJobs.Values.ToList()) // sein Fertiger ist weg: Der nächste, an dessen Lager die Maschine hängt, übernimmt sie; gibt es keinen, ist sie frei
        {
            if (!Loaded(j.Home) || !Loaded(j.Pos) || Cells.IsCrafter(_world.GetBlock(j.Home))) continue;
            if (_active.Where(p => Cells.IsCrafter(_world.GetBlock(p)) && MachinesOf(CraftNetAt(p).Net).Values.Any(l => l.Contains(j.Pos))).Select(p => (BlockPos?)p).FirstOrDefault() is { } heir) j.Home = heir;
            else Forget(j);
        }

        var homes = _orders.Select(o => o.Home).Concat(_machineJobs.Values.Select(j => j.Home)).ToHashSet();
        var busy = _active.Where(p => Cells.IsCrafter(_world.GetBlock(p)) && Loaded(p)
            && (homes.Contains(p) || _jobs.ContainsKey(p) || _containers.TryGetValue(p, out var c) && !c.IsEmpty)).OrderBy(p => (p.X, p.Y, p.Z)).ToList();
        var seen = new HashSet<BlockPos>();
        var used = new HashSet<BlockPos>();
        foreach (var p in busy)
        {
            if (!seen.Add(p)) continue;
            var (net, crafters) = CraftNetAt(p);
            seen.UnionWith(crafters);
            if (crafters.Count == 0) continue;
            used.Add(crafters[0]);
            RunCrafters(net, crafters);
        }
        foreach (var gone in _plans.Keys.Where(k => !used.Contains(k)).ToList()) _plans.Remove(gone);
    }

    private void RunCrafters(StorageNet net, List<BlockPos> crafters)
    {
        var free = new List<BlockContainer>();
        foreach (var p in crafters)
        {
            if (ContainerAt(p) is not { Kind: ContainerKind.Crafter } box) continue;
            if (_jobs.TryGetValue(p, out var job))
            {
                if (box.Progress < 1) continue;
                FinishJob(net, box, job);
            }
            else if (!box.IsEmpty) Unload(net, box);
            if (box.IsEmpty && Electrics.IsOn(_world.GetBlock(p))) free.Add(box);
        }

        var machines = MachinesOf(net);
        bool powered = crafters.Any(p => Electrics.IsOn(_world.GetBlock(p)));
        if (powered) ServeMachines(net, crafters, machines);

        var at = crafters.ToHashSet();
        var orders = _orders.Where(o => at.Contains(o.Home)).OrderBy(o => o.Keep).ThenBy(o => o.Id).ToList();
        if (orders.Count == 0)
        {
            _plans.Remove(crafters[0]);
            return;
        }
        if (!_plans.TryGetValue(crafters[0], out var plan)) _plans[crafters[0]] = plan = new CraftPlan();
        if (plan.Run is not null) return; // wird gerade gerechnet
        plan.Steps.RemoveAll(s => s.Runs <= 0 || !_orders.Contains(s.Order));
        var (stock, tools) = StockOf(net);
        if (powered) AssignMachines(net, crafters[0], plan, machines, stock, tools);
        bool runs = _machineJobs.Values.Any(j => at.Contains(j.Home));
        while (!plan.Dirty && free.Count > 0 && plan.Steps.Count > 0)
        {
            var step = NextStep(plan.Steps, stock, tools);
            if (step is null)
            {
                if (!runs && !crafters.Any(_jobs.ContainsKey)) plan.Dirty = true; // jemand hat etwas herausgenommen: neu überlegen
                break;
            }
            var box = free[^1];
            free.RemoveAt(free.Count - 1);
            if (!StartJob(net, box, step, stock))
            {
                plan.Dirty = true;
                break;
            }
            if (--step.Runs <= 0) plan.Steps.Remove(step);
        }
        long sum = Checksum(stock, tools, machines);
        if (!plan.Dirty && (plan.Steps.Count > 0 || sum == plan.Stock) || _workTick - plan.At < ReplanTicks) return;
        var planner = new CraftPlanner(stock, tools, machines.Keys.ToHashSet());
        foreach (var p in crafters)
            if (_jobs.TryGetValue(p, out var job)) planner.Add(job.Recipe.Output, job.Recipe.Count);
        foreach (var j in _machineJobs.Values)
            if (at.Contains(j.Home)) planner.Add(j.Recipe.Output, InMachine(j));
        plan.Run = new PlanRun(planner, orders);
        plan.Steps = [];
        plan.Dirty = false;
        plan.At = _workTick;
        plan.Stock = sum;
    }

    /// <summary>Der vorderste Auftrag, für den etwas geht, und davon der Schritt, der dem Ergebnis am nächsten ist.</summary>
    private static PlannedStep? NextStep(List<PlannedStep> steps, Dictionary<ushort, long> stock, HashSet<ToolKind> tools)
    {
        PlannedStep? best = null;
        foreach (var s in steps)
        {
            if (s.Step.Recipe.Way is not null) continue; // den macht eine Maschine
            if (best is not null && best.Order != s.Order) break; // die Schritte eines Auftrags liegen beieinander
            if (HasAll(s.Step, stock, tools)) best = s;
        }
        return best;
    }

    private static bool HasAll(CraftStep step, Dictionary<ushort, long> stock, HashSet<ToolKind> tools)
    {
        foreach (var kind in step.Recipe.Recipe.Tools)
            if (!tools.Contains(kind)) return false;
        for (int i = 0; i < step.Items.Length; i++)
        {
            long need = 0; // dieselbe Sorte kann in mehreren Feldern liegen
            for (int k = 0; k < step.Items.Length; k++)
                if (step.Items[k] == step.Items[i]) need += step.Recipe.Needs[k].Amount;
            if (stock.GetValueOrDefault(step.Items[i]) < need) return false;
        }
        return true;
    }

    /// <summary>Zutaten und Werkzeug holen. Fehlt doch etwas, kommt alles zurück.</summary>
    private bool StartJob(StorageNet net, BlockContainer box, PlannedStep planned, Dictionary<ushort, long> stock)
    {
        var step = planned.Step;
        bool ok = true;
        for (int i = 0; i < step.Items.Length && ok; i++)
        {
            var need = step.Recipe.Needs[i];
            var got = TakePlain(net, step.Items[i], need.Amount);
            box.Slots[need.Input] = got;
            stock[step.Items[i]] = stock.GetValueOrDefault(step.Items[i]) - got.Count;
            ok = got.Count == need.Amount;
        }
        // Das erste Werkzeug liegt im Fach der Werkbank; weitere (Meißel, Säge) nutzt sie gleich im Lager ab
        if (ok && step.Recipe.Recipe.Tool != ToolKind.None) ok = !(box.Slots[Cells.CrafterToolSlot] = TakeTool(net, step.Recipe.Recipe.Tool)).IsEmpty;
        for (int k = 1; k < step.Recipe.Recipe.Tools.Length && ok; k++) ok = WearInNet(net, step.Recipe.Recipe.Tools[k]);
        if (!ok)
        {
            Unload(net, box);
            return false;
        }
        _jobs[box.Pos] = new CraftJob(step.Recipe, planned.Order.Id, planned.Final);
        box.Progress = 0;
        UpdateViewers(box);
        return true;
    }

    /// <summary>So viele Stück einer Sorte, gleich welche Abnutzung, aber nichts mit eigenem Innenleben.</summary>
    private ItemStack TakePlain(StorageNet net, ushort id, int count)
    {
        if (Barrels.IsLiquid(id)) return DrawFrom(net, id, count); // Liter aus den Gefäßen am Lager (Content/Pipeline)
        var taken = ItemStack.Empty;
        foreach (var c in net.Chests)
            while (taken.Count < count && c.Take(id, count - taken.Count, null, 0) is { IsEmpty: false } part)
            {
                taken = taken.IsEmpty ? part : taken.WithCount(taken.Count + part.Count) with { Data = Farming.MergedData(taken, part) };
                UpdateViewers(c);
            }
        return taken;
    }

    /// <summary>Ein Werkzeug dieser Art: das einfachste zuerst, davon das am meisten abgenutzte; Elektrowerkzeuge nur, wenn kein anderes da ist.</summary>
    private ItemStack TakeTool(StorageNet net, ToolKind kind)
    {
        if (BestTool(net, kind) is not { } b) return ItemStack.Empty;
        var stack = b.Chest.Slots[b.Slot];
        b.Chest.Slots[b.Slot] = stack.WithCount(stack.Count - 1);
        UpdateViewers(b.Chest);
        return stack.WithCount(1);
    }

    /// <summary>Ein Werkzeug dieser Art dort, wo es liegt, einmal abnutzen; falsch, wenn keines da ist.</summary>
    private bool WearInNet(StorageNet net, ToolKind kind)
    {
        if (BestTool(net, kind) is not { } b) return false;
        b.Chest.Slots[b.Slot] = Worn(b.Chest.Slots[b.Slot]);
        UpdateViewers(b.Chest);
        return true;
    }

    private (BlockContainer Chest, int Slot)? BestTool(StorageNet net, ToolKind kind)
    {
        (BlockContainer Chest, int Slot, (bool, int, int) Rank)? best = null;
        foreach (var c in net.Chests)
            for (int i = 0; i < c.Slots.Length; i++)
            {
                var s = c.Slots[i];
                if (ItemRegistry.Tool(s) is not { } tool || !Recipes.Serves(tool, kind)) continue;
                var rank = (ElectricItems.IsPowered(s.Id), tool.Tier, tool.Durability - s.Data);
                if (best is null || rank.CompareTo(best.Value.Rank) < 0) best = (c, i, rank);
            }
        return best is { } found ? (found.Chest, found.Slot) : null;
    }

    /// <summary>Fertig: Die Zutaten sind verbraucht, das Werkzeug ist einmal abgenutzt, das Ergebnis kommt ins Lager.</summary>
    private void FinishJob(StorageNet net, BlockContainer box, CraftJob job)
    {
        var tool = box.Slots[Cells.CrafterToolSlot];
        var left = box.Slots.Select(IceCream.Remainder).Where(b => !b.IsEmpty).ToList(); // vom Eimer Milch oder Wasser wird nur etwas gebraucht
        if (job.Recipe.Back is > 0 and var cloth) left.Add(new ItemStack(cloth, 1));
        var made = Content.Wardrobe.Crafted(Clays.Crafted(ForageCrafted(job.Recipe.Recipe.Output with { Id = job.Recipe.Output }, box.Slots), box.Slots), box.Slots); // Paket Forage: der Käse behält sein Alter
        if (Content.LiquidBook.IsDraw(job.Recipe.Recipe)) made = Content.LiquidBook.Made(job.Recipe.Recipe, box.Slots); // Content/Pipeline
        System.Array.Fill(box.Slots, ItemStack.Empty);
        for (int i = 0; i < left.Count; i++) box.Slots[1 + i] = left[i];
        box.Slots[0] = made;
        if (!tool.IsEmpty) box.Slots[Cells.CrafterToolSlot] = Worn(tool);
        _jobs.Remove(box.Pos);
        if (job.Final && _orders.Find(o => o.Id == job.Order) is { Keep: false } order)
        {
            order.Done += job.Recipe.Count;
            if (order.Done >= order.Wanted) _orders.Remove(order);
        }
        Unload(net, box);
    }

    /// <summary>Alle Felder zurück ins Lager; was nicht hineinpasst, wartet hier.</summary>
    private void Unload(StorageNet net, BlockContainer box)
    {
        for (int i = 0; i < box.Slots.Length; i++)
            if (!box.Slots[i].IsEmpty) box.Slots[i] = StoreInto(net, box.Slots[i]);
        box.Progress = 0;
        UpdateViewers(box);
    }

    // ---------------- Planen ----------------

    /// <summary>Was vom Budget dieses Takts noch übrig ist: Die Schritte des Zeitraffers teilen es sich.</summary>
    private int _planNodesLeft;

    /// <summary>In jedem Takt ein Stück: erst die Pläne, dann die Listen „Herstellbar“ offener Lagerfenster.</summary>
    private void TickPlans()
    {
        if (!_catchingUp) _planNodesLeft = PlanNodesPerTick;
        ref int left = ref _planNodesLeft;
        foreach (var plan in _plans.Values)
        {
            if (plan.Run is not { } run) continue;
            while (left > 0 && run.Rest.TryDequeue(out var order))
            {
                int before = run.Planner.Nodes;
                if (_orders.Contains(order)) PlanOrder(run, order);
                left -= run.Planner.Nodes - before + 1;
            }
            if (run.Rest.Count > 0) return;
            plan.Steps = run.Steps;
            plan.Run = null;
        }
        if (!_catchingUp) TickCraftLists(left);
    }

    private void PlanOrder(PlanRun run, CraftOrder order)
    {
        if (HasFarMachine(order)) // geplant wird, wenn sie wieder da ist: Dann zählt der Plan andere Maschinen und rechnet von selbst neu
        {
            order.Info = "";
            return;
        }
        long rest = order.Keep ? order.Wanted - run.Planner.Stock(order.Item)
            : order.Wanted - order.Done - _jobs.Values.Where(j => j.Final && j.Order == order.Id).Sum(j => (long)j.Recipe.Count)
                - _machineJobs.Values.Where(j => j.Final && j.Order == order.Id).Sum(InMachine);
        order.Info = "";
        if (rest <= 0) return;
        var steps = new List<CraftStep>();
        long most = run.Planner.Most(order.Item, rest);
        if (most > 0 && run.Planner.Make(order.Item, most, steps)) run.Steps.AddRange(steps.Select(s => new PlannedStep(s, order)));
        if (most < rest) order.Info = "Es fehlt: " + run.Planner.Missing(order.Item, rest - most).Text;
    }

    // ---------------- Aufträge ----------------

    /// <summary>Gibt es dafür einen Weg, im Raster oder an einer Maschine?</summary>
    private static bool CanOrder(ushort item) => CraftBook.CanMake(item) || MachineBook.CanMake(item);

    private void AddOrder(BlockPos home, ushort item, int count, bool keep)
    {
        _orders.Add(new CraftOrder { Id = _nextOrder++, Item = item, Wanted = count, Keep = keep, Home = home });
        ReplanAt(home);
    }

    private void CancelOrder(CraftOrder order)
    {
        _orders.Remove(order);
        RecallMachines(order.Id);
        foreach (var p in _jobs.Where(j => j.Value.Order == order.Id).Select(j => j.Key).ToList())
        {
            _jobs.Remove(p);
            if (Loaded(p) && ContainerAt(p) is { Kind: ContainerKind.Crafter } box) Unload(CraftNetAt(p).Net, box);
        }
        ReplanAt(order.Home);
    }

    private void ReplanAt(BlockPos crafter)
    {
        if (!Loaded(crafter)) return;
        if (CraftNetAt(crafter).Crafters is { Count: > 0 } all && _plans.TryGetValue(all[0], out var plan))
        {
            plan.Dirty = true;
            plan.At = -ReplanTicks;
        }
    }

    /// <summary>Der Fertiger, an dem der Auftrag gemerkt war, ist weg: Ein anderer am selben Lager übernimmt ihn, sonst verfällt er.</summary>
    private void MoveOrder(CraftOrder order)
    {
        var around = Faces.Select(d => new BlockPos(order.Home.X + d.X, order.Home.Y + d.Y, order.Home.Z + d.Z)).Where(IsNode)
            .Concat(_radioBoards.Where(b => Loaded(b) && InRadioRange(b, order.Home)));
        foreach (var p in around)
            if (CraftersOf(NetworkAt(p)) is { Count: > 0 } others)
            {
                order.Home = others[0];
                ReplanAt(order.Home);
                return;
            }
        _orders.Remove(order);
    }

    // ---------------- Speichern ----------------

    private void LoadOrders(WorldStorage storage)
    {
        CraftBook.CanMake(0); // das Rezeptbuch jetzt aufstellen, nicht erst mitten im Spiel in einem Takt
        foreach (var o in storage.LoadOrders())
            if (ItemRegistry.Known(o.Item) && CanOrder(o.Item) && o.Wanted is > 0 and <= Cells.MaxAmount)
                _orders.Add(new CraftOrder { Id = _nextOrder++, Item = o.Item, Wanted = o.Wanted, Done = System.Math.Max(0, o.Done), Keep = o.Keep, Home = new(o.X, o.Y, o.Z) });
    }

    private List<SavedOrder> SaveOrders() => [.. _orders.Select(o => new SavedOrder
        { Item = o.Item, Wanted = o.Wanted, Done = o.Done, Keep = o.Keep, X = o.Home.X, Y = o.Home.Y, Z = o.Home.Z })];

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: alle Aufträge und Vorräte (Ding, Menge, fertig, Vorrat, was fehlt).</summary>
    public (ushort Item, int Wanted, int Done, bool Keep, string Info)[] OrdersForTest()
    {
        (ushort, int, int, bool, string)[] result = [];
        RunOnTick(() => result = [.. _orders.Select(o => (o.Item, o.Wanted, o.Done, o.Keep, o.Shown))]);
        return result;
    }

    private double _longestCells;

    /// <summary>Für Tests und den Probelauf: so lange hat das denkende Lager höchstens an einem Takt gerechnet, seit zuletzt gefragt wurde (ms).</summary>
    public double LongestCellsTickForTest()
    {
        double ms = 0;
        RunOnTick(() => (ms, _longestCells) = (_longestCells, 0));
        return ms;
    }

    /// <summary>Für Tests: Zahl der Fertiger, die gerade etwas herstellen.</summary>
    public int BusyCraftersForTest()
    {
        int n = 0;
        RunOnTick(() => n = _jobs.Count);
        return n;
    }

    /// <summary>Für Tests und den Probelauf: Auftrag oder Vorrat am Lager, das an diesem Fertiger hängt.</summary>
    public void OrderForTest(BlockPos crafter, ushort item, int count, bool keep = false) => RunOnTick(() => AddOrder(crafter, item, count, keep));

    /// <summary>Für Tests: alle Aufträge abbrechen.</summary>
    public void CancelOrdersForTest() => RunOnTick(() =>
    {
        foreach (var order in _orders.ToList()) CancelOrder(order);
    });
}
