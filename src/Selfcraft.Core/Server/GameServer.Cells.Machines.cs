using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Denkendes Lager: Aufträge an Maschinen. Der Fertiger legt die Zutaten in eine freie Maschine, die an einer Lagerleitung oder an einem Fertiger steht, wartet und holt
/// das Ergebnis. Was es gibt, steht in <see cref="MachineBook"/>; geplant wird mit allem anderen zusammen (<see cref="CraftPlanner"/>), also auch in Ketten.
///
/// <para><b>Nichts geht verloren, nichts entsteht doppelt:</b> Alles liegt immer in den Feldern der Maschine, also in der Welt und im Spielstand, nie nur in einem
/// Merkzettel. Der Auftrag an sie (<see cref="MachineJob"/>) merkt sich nur, wessen Stücke das sind. Gezählt wird erst, was im Lager ankommt. Geht der Merkzettel
/// verloren (Leitung abgebaut, alter Spielstand), arbeitet die Maschine zu Ende, und das Fertige bleibt in ihr liegen.</para>
///
/// <para>Solange sie für das Lager arbeitet, werfen Walzwerk und Werkzeugmaschinen nichts von sich aus aus, und Greifer und Trichter holen nichts heraus: Sonst käme das
/// Ergebnis nie im Lager an, und der Auftrag begänne immer wieder von vorn.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Male legt der Fertiger höchstens auf einmal ein: So kommen auch andere Aufträge an die Maschine.</summary>
    private const int MachineBatch = 8;

    /// <summary>Barren für das Walzwerk glühen im Elektroofen auf diesen Teil ihres Schmelzpunkts durch; ab dem zweiten kommen sie zwischen die Walzen.</summary>
    private const double ReheatTo = 0.78, ReheatDone = 0.68, ReheatTau = 14;

    /// <summary>Erst nach so vielen Takten Stillstand sagt der Auftrag, dass die Maschine steht.</summary>
    private const int MachineHaltTicks = 3 * TicksPerSecond;

    private sealed class MachineJob
    {
        public required CraftRecipe Recipe { get; init; }
        public required BlockPos Pos { get; init; }

        /// <summary>Der Elektroofen, in dem die Barren für das Walzwerk glühen.</summary>
        public BlockPos? Heater { get; set; }

        /// <summary>Nummer des Auftrags; 0, wenn er abgebrochen ist.</summary>
        public int Order { get; set; }
        public bool Final { get; set; }

        /// <summary>Abgebrochen: alles zurück ins Lager, sobald Platz ist.</summary>
        public bool Recall { get; set; }

        /// <summary>Ein Fertiger des Lagers, dem die Stücke gehören.</summary>
        public BlockPos Home { get; set; }

        /// <summary>Wann sich zuletzt etwas tat, und was damals in ihr lag.</summary>
        public long MovedAt { get; set; }
        public double Stand { get; set; } = -1;
        public double Heat { get; set; }
    }

    /// <summary>Maschinen, die gerade für ein Lager arbeiten, und die Öfen, die für ein Walzwerk Barren glühen (Ofen → Walzwerk).</summary>
    private readonly Dictionary<BlockPos, MachineJob> _machineJobs = new();
    private readonly Dictionary<BlockPos, BlockPos> _heaters = new();

    private bool WorksForStore(BlockPos p) => _machineJobs.ContainsKey(p) || _heaters.ContainsKey(p);

    // ---------------- Welche Maschinen ----------------

    /// <summary>Alle Maschinen an den Lagerleitungen und Fertigern dieses Lagers. Neben einer Truhe allein zählt nicht: Dort stehen Mühlen auch, ohne dazuzugehören.</summary>
    private Dictionary<ContainerKind, List<BlockPos>> MachinesOf(StorageNet net)
    {
        var found = new Dictionary<ContainerKind, List<BlockPos>>();
        var seen = new HashSet<BlockPos>();
        foreach (var p in net.Nodes)
        {
            if (net.ByRadio.Contains(p)) continue;
            ushort id = _world.GetBlock(p);
            if (!Cells.IsCrafter(id) && !StorageParts.Is(id) && MachineFacings.Base(id) != BlockIds.StoragePipe) continue;
            foreach (var d in Faces)
            {
                var n = new BlockPos(p.X + d.X, p.Y + d.Y, p.Z + d.Z);
                if (!Loaded(n) || !MachineBook.Serves(ContainerRules.KindOf(_world.GetBlock(n))) || ContainerAt(n) is not { } c || !seen.Add(c.Pos) || !MachineMayReach(p, c.Pos)) continue;
                if (!found.TryGetValue(c.Kind, out var list)) found[c.Kind] = list = [];
                list.Add(c.Pos);
            }
        }
        foreach (var list in found.Values) list.Sort((a, b) => (a.X, a.Y, a.Z).CompareTo((b.X, b.Y, b.Z)));
        return found;
    }

    private static long Checksum(Dictionary<ushort, long> stock, HashSet<ToolKind> tools, Dictionary<ContainerKind, List<BlockPos>> machines)
    {
        long sum = Checksum(stock, tools);
        foreach (var (kind, all) in machines) sum += ((long)kind + 1) * 0x5851F42D4C957F2D + all.Count; // läuft absichtlich über; Sum würfe dabei einen Fehler
        return sum;
    }

    /// <summary>Leer und für niemanden sonst am Werk; nur Späne dürfen noch darin liegen.</summary>
    private bool IsIdle(BlockPos p) => !WorksForStore(p) && ContainerAt(p) is { } c && !c.Slots.Where((s, i) => !s.IsEmpty && !IsSwarfSlot(c, i)).Any();

    private static bool IsSwarfSlot(BlockContainer c, int slot) => slot == MachineTools.SwarfSlot && MachineTools.ToolOf(c.Kind) is not null;

    // ---------------- Vergeben ----------------

    /// <summary>Jeder freien Maschine den nächsten Schritt, für den alles da ist; ein Schritt, der viele Male nötig ist, verteilt sich auf alle, die ihn können.</summary>
    private void AssignMachines(StorageNet net, BlockPos home, CraftPlan plan, Dictionary<ContainerKind, List<BlockPos>> machines, Dictionary<ushort, long> stock, HashSet<ToolKind> tools)
    {
        foreach (var o in _orders)
            if (o.Halt.Length > 0 && !_machineJobs.Values.Any(j => j.Order == o.Id)) o.Halt = "";
        var refused = new HashSet<PlannedStep>();
        while (!plan.Dirty)
        {
            PlannedStep? next = null;
            foreach (var s in plan.Steps)
                if (s.Step.Recipe.Way is { } way && !refused.Contains(s) && FreeFor(way, machines) is not null && HasAll(s.Step, stock, tools))
                {
                    next = s;
                    break;
                }
            if (next is null) break;
            int able = machines[next.Step.Recipe.Way!.Machine].Count(IsIdle);
            long runs = System.Math.Min(MachineBatch, (next.Runs + able - 1) / able);
            long begun = BeginMachine(net, home, next, FreeFor(next.Step.Recipe.Way, machines)!.Value, runs, stock);
            if (begun == 0) refused.Add(next);
            else if ((next.Runs -= begun) <= 0) plan.Steps.Remove(next);
        }
        // Steht in allen Maschinen, die es bräuchte, etwas Fremdes, sagt es die Liste
        foreach (var s in plan.Steps)
            if (s.Step.Recipe.Way is { } way && s.Order.Halt.Length == 0 && !_machineJobs.Values.Any(j => j.Order == s.Order.Id) && HasAll(s.Step, stock, tools)
                && BusyWithOthers(way, machines) is { } busy) s.Order.Halt = $"{MachineBook.Name(busy)} ist belegt";
    }

    private (BlockPos Machine, BlockPos? Heater)? FreeFor(MachineWay way, Dictionary<ContainerKind, List<BlockPos>> machines)
    {
        if (!machines.TryGetValue(way.Machine, out var able) || able.Where(IsIdle).Select(p => (BlockPos?)p).FirstOrDefault() is not { } at) return null;
        if (!way.Hot) return (at, null);
        return machines.TryGetValue(ContainerKind.ElectricFurnace, out var ovens) && ovens.Where(IsIdle).Select(p => (BlockPos?)p).FirstOrDefault() is { } oven ? (at, oven) : null;
    }

    /// <summary>Die Art Maschine, von der keine frei ist und keine für ein Lager arbeitet; null, wenn es daran nicht liegt.</summary>
    private ContainerKind? BusyWithOthers(MachineWay way, Dictionary<ContainerKind, List<BlockPos>> machines)
    {
        foreach (var kind in way.Hot ? (ContainerKind[])[way.Machine, ContainerKind.ElectricFurnace] : [way.Machine])
            if (machines.TryGetValue(kind, out var all) && all.All(p => !WorksForStore(p) && !IsIdle(p))) return kind;
        return null;
    }

    /// <summary>Das Feld, in das die Zutat Nummer <paramref name="need"/> gehört.</summary>
    private static int MachineSlot(MachineWay way, int need) =>
        MachineTools.ToolOf(way.Machine) is not null ? need == 0 ? MachineTools.BlankSlot : MachineTools.PartSlot + need - 1
        : need == 0 ? ContainerRules.MachineInSlot : ContainerRules.MachineExtraSlot;

    /// <summary>Zutaten holen und einlegen. Gibt zurück, für wie viele Male es reichte; 0: Alles liegt wieder im Lager.</summary>
    private long BeginMachine(StorageNet net, BlockPos home, PlannedStep planned, (BlockPos Machine, BlockPos? Heater) at, long runs, Dictionary<ushort, long> stock)
    {
        var step = planned.Step;
        var way = step.Recipe.Way!;
        if (ContainerAt(at.Machine) is not { } machine) return 0;
        var into = at.Heater is { } oven ? ContainerAt(oven) : machine; // ins Walzwerk kommen die Barren erst, wenn sie glühen
        if (into is null) return 0;
        runs = System.Math.Min(runs, ItemRegistry.MaxStack(step.Recipe.Output) / step.Recipe.Count);
        for (int i = 0; i < step.Items.Length; i++)
        {
            int slot = MachineSlot(way, i);
            long same = 0; // dieselbe Sorte kann in mehreren Feldern liegen
            for (int k = 0; k < step.Items.Length; k++)
                if (step.Items[k] == step.Items[i]) same += step.Recipe.Needs[k].Amount;
            runs = System.Math.Min(runs, System.Math.Min(System.Math.Min(ItemRegistry.MaxStack(step.Items[i]), into.LimitOf(slot, step.Items[i])) / step.Recipe.Needs[i].Amount, stock.GetValueOrDefault(step.Items[i]) / same));
        }
        if (runs <= 0) return 0;

        bool ok = true;
        var taken = new ItemStack[step.Items.Length];
        System.Array.Fill(taken, ItemStack.Empty);
        for (int i = 0; i < step.Items.Length && ok; i++)
        {
            int amount = (int)runs * step.Recipe.Needs[i].Amount;
            taken[i] = TakePlain(net, step.Items[i], amount);
            ok = taken[i].Count == amount && (MachineTools.ToolOf(way.Machine) is null || !MachineTools.TooHot(taken[i])); // Heißes kühlt erst im Lager ab
        }
        if (!ok)
        {
            for (int i = 0; i < taken.Length; i++) PutBack(net, into, MachineSlot(way, i), taken[i]);
            return 0;
        }
        for (int i = 0; i < taken.Length; i++)
        {
            into.Slots[MachineSlot(way, i)] = taken[i];
            stock[step.Items[i]] = stock.GetValueOrDefault(step.Items[i]) - taken[i].Count;
        }
        if (MachineTools.ToolOf(way.Machine) is { } tool) SetProgram(machine, tool, Machining.Job(way.Program)!);
        else if (way.Machine == ContainerKind.RollingMill) machine.Setting = way.Program;
        machine.Progress = 0;
        _machineJobs[at.Machine] = new MachineJob { Recipe = step.Recipe, Pos = at.Machine, Heater = at.Heater, Order = planned.Order.Id, Final = planned.Final, Home = home, MovedAt = _workTick };
        if (at.Heater is { } hot) _heaters[hot] = at.Machine;
        UpdateViewers(machine);
        if (into != machine) UpdateViewers(into);
        return runs;
    }

    /// <summary>Eben Geholtes wieder ins Lager; was wider Erwarten nicht hineinpasst, bleibt in der Maschine liegen.</summary>
    private void PutBack(StorageNet net, BlockContainer machine, int slot, ItemStack stack)
    {
        if (stack.IsEmpty) return;
        machine.Slots[slot] = StoreInto(net, stack);
        UpdateViewers(machine);
    }

    // ---------------- Abholen ----------------

    /// <summary>Alle Maschinen dieses Lagers, die für es arbeiten: Fertiges holen, Glühendes ins Walzwerk legen, Fertiggewordene freigeben.</summary>
    private void ServeMachines(StorageNet net, List<BlockPos> crafters, Dictionary<ContainerKind, List<BlockPos>> machines)
    {
        var mine = machines.Values.SelectMany(x => x).ToHashSet();
        foreach (var job in _machineJobs.Values.Where(j => crafters.Contains(j.Home)).ToList())
        {
            if (!Loaded(job.Pos) || job.Heater is { } far && !Loaded(far)) continue;
            if (!mine.Contains(job.Pos) && (job.Heater is not { } h || !mine.Contains(h))) // die Leitung ist weg: Was in der Maschine liegt, bleibt darin
            {
                Forget(job);
                continue;
            }
            job.Home = crafters[0];
            ServeMachine(net, job, mine);
        }
    }

    private void Forget(MachineJob job)
    {
        _machineJobs.Remove(job.Pos);
        if (job.Heater is { } oven) _heaters.Remove(oven);
        if (_orders.Find(o => o.Id == job.Order) is { } order) order.Halt = "";
    }

    private void ServeMachine(StorageNet net, MachineJob job, HashSet<BlockPos> mine)
    {
        var way = job.Recipe.Way!;
        var c = ContainerAt(job.Pos);
        if (c?.Kind != way.Machine || !mine.Contains(job.Pos))
        {
            job.Recall = true; // abgebaut oder abgehängt: Was darin lag, liegt am Boden oder bleibt darin; der Ofen gibt seine Barren zurück
            c = null;
        }
        var oven = job.Heater is { } at && mine.Contains(at) ? ContainerAt(at) : null;
        if (job.Heater is not null && oven is null)
        {
            _heaters.Remove(job.Heater.Value);
            job.Heater = null;
        }
        var order = _orders.Find(o => o.Id == job.Order);

        // Fertiges und Späne
        bool full = false;
        if (c is not null)
            foreach (int slot in MachineTools.ToolOf(c.Kind) is not null ? (int[])[MachineTools.OutSlot, MachineTools.SwarfSlot] : [ContainerRules.MachineOutSlot])
            {
                var made = c.Slots[slot];
                if (made.IsEmpty) continue;
                var rest = StoreInto(net, made);
                c.Slots[slot] = rest;
                full |= !rest.IsEmpty;
                if (rest.Count == made.Count) continue;
                job.MovedAt = _workTick;
                UpdateViewers(c);
                if (c.Kind == ContainerKind.RollingMill) ShowMill(c);
                if (made.Id != job.Recipe.Output || !job.Final || order is not { Keep: false }) continue;
                order.Done += made.Count - rest.Count;
                if (order.Done >= order.Wanted) _orders.Remove(order);
            }

        if (!job.Recall && c is { Kind: ContainerKind.RollingMill }) FeedRolls(job, c, oven);
        if (job.Recall || !Goes(job, c!, oven) && !full)
        {
            if (Reclaim(net, c, oven)) Forget(job);
            else job.Recall = full = true;
        }
        if (order is null) return;
        double stand = c is null ? 0 : c.Progress + c.Slots.Sum(s => s.Count) * 2 + (oven?.Slots[0].Count ?? 0);
        double heat = oven is null || oven.Slots[0].IsEmpty || Glows(oven.Slots[0]) ? 0 : Heat.Of(oven.Slots[0]); // Abkühlen ist kein Vorankommen, und wer schon glüht, wartet auf die Walzen
        if (stand != job.Stand || heat > job.Heat) (job.Stand, job.MovedAt) = (stand, _workTick);
        job.Heat = heat;
        order.Halt = full ? "Lager voll" : _machineJobs.ContainsKey(job.Pos) && _workTick - job.MovedAt > MachineHaltTicks ? Standstill(way, job) : "";
    }

    /// <summary>„Sägewerk steht: keine Kraft“.</summary>
    private string Standstill(MachineWay way, MachineJob job)
    {
        var kind = job.Heater is { } oven && ContainerAt(oven) is { } c && !c.Slots[0].IsEmpty && !Glows(c.Slots[0]) ? ContainerKind.ElectricFurnace : way.Machine;
        bool electric = kind == ContainerKind.ElectricFurnace || MachineTools.ToolOf(kind) is { } tool && MachineTools.IsElectric(tool);
        return $"{MachineBook.Name(kind)} steht: {(electric ? "kein Strom" : "keine Kraft")}";
    }

    /// <summary>Liegt noch etwas darin, aus dem sie ein weiteres Stück machen kann?</summary>
    private bool Goes(MachineJob job, BlockContainer c, BlockContainer? oven) => c.Kind switch
    {
        ContainerKind.RollingMill => MillState(c) is RollState.Works or RollState.TooCold && (oven is not null || MillState(c) == RollState.Works)
            || oven is not null && oven.Slots[0].Count >= job.Recipe.Needs[0].Amount,
        _ when MachineTools.ToolOf(c.Kind) is { } tool => ToolStateOf(c, tool) is ToolState.Works or ToolState.Full,
        _ => MachineRecipeNow(c) is not null || !c.Slots[ContainerRules.MachineOutSlot].IsEmpty,
    };

    private static double ReheatAim(ItemStack bar, double share) => Metals.IngotMetal(bar.Id) is { } m ? Heat.MeltPoint(m) * share : 0;

    private static bool Glows(ItemStack bar) => Heat.Of(bar) >= ReheatAim(bar, ReheatDone);

    /// <summary>Glühende Barren vom Ofen zwischen die Walzen; was dort ohne Kraft kalt geworden ist, geht noch einmal in den Ofen.</summary>
    private void FeedRolls(MachineJob job, BlockContainer mill, BlockContainer? oven)
    {
        if (oven is null) return;
        ref var bars = ref oven.Slots[0];
        if (MillState(mill) == RollState.TooCold)
        {
            var cold = mill.Slots[MillIn];
            if (!bars.IsEmpty && (bars.Id != cold.Id || bars.Count + cold.Count > ItemRegistry.MaxStack(cold.Id))) return;
            double t = bars.IsEmpty ? Heat.Of(cold) : (Heat.Of(cold) * cold.Count + Heat.Of(bars) * bars.Count) / (cold.Count + bars.Count);
            bars = Heat.With(cold.WithCount(cold.Count + bars.Count), t);
            mill.Slots[MillIn] = ItemStack.Empty;
            mill.Progress = 0;
        }
        else
        {
            int need = job.Recipe.Needs[0].Amount;
            if (!mill.Slots[MillIn].IsEmpty || !mill.Slots[MillOut].IsEmpty || bars.Count < need || !Glows(bars)) return;
            if (Rolling.ProgramOf(mill.Setting) != Rolling.ProgramOf(job.Recipe.Way!.Program)) mill.Setting = job.Recipe.Way.Program; // jemand hat am Handrad gedreht
            for (int i = 0; i < need && LayInMill(mill, bars) == RollFeed.Lay; i++) bars = bars.WithCount(bars.Count - 1);
        }
        ShowMill(mill);
        UpdateViewers(oven);
    }

    /// <summary>Alles, was noch in Maschine und Ofen liegt, zurück ins Lager; falsch, solange dort kein Platz ist.</summary>
    private bool Reclaim(StorageNet net, params BlockContainer?[] from)
    {
        bool empty = true;
        foreach (var c in from)
        {
            if (c is null) continue;
            for (int i = 0; i < c.Slots.Length; i++)
            {
                if (c.Slots[i].IsEmpty) continue;
                c.Slots[i] = StoreInto(net, c.Slots[i]);
                empty &= c.Slots[i].IsEmpty;
            }
            c.Progress = 0;
            UpdateViewers(c);
            if (c.Kind == ContainerKind.RollingMill) ShowMill(c);
        }
        return empty;
    }

    /// <summary>Der Auftrag ist weg: Seine Maschinen geben beim nächsten Gang alles zurück.</summary>
    private void RecallMachines(int order)
    {
        foreach (var job in _machineJobs.Values.Where(j => j.Order == order)) (job.Order, job.Final, job.Recall) = (0, false, true);
    }

    /// <summary>Arbeitet für ihn eine Maschine, deren Gegend gerade nicht geladen ist? Dann weiß niemand, wie viel schon entsteht.</summary>
    private bool HasFarMachine(CraftOrder order) =>
        _machineJobs.Values.Any(j => j.Order == order.Id && (!Loaded(j.Pos) || j.Heater is { } oven && !Loaded(oven)));

    /// <summary>Stücke, die in den Maschinen dieses Lagers noch entstehen.</summary>
    private long InMachine(MachineJob job)
    {
        if (job.Recall || ContainerAt(job.Pos) is not { } c) return 0;
        long made = c.Slots.Where((s, i) => i == (MachineTools.ToolOf(c.Kind) is not null ? MachineTools.OutSlot : ContainerRules.MachineOutSlot) && s.Id == job.Recipe.Output).Sum(s => (long)s.Count);
        long runs = c.Kind == ContainerKind.RollingMill
            ? (c.Slots[MillIn].Count + (job.Heater is { } oven && ContainerAt(oven) is { } o ? o.Slots[0].Count : 0)) / job.Recipe.Needs[0].Amount
            : Enumerable.Range(0, job.Recipe.Needs.Length).Min(i => c.Slots[MachineSlot(job.Recipe.Way!, i)].Count / job.Recipe.Needs[i].Amount);
        return made + runs * job.Recipe.Count;
    }

    // ---------------- Barren glühen ----------------

    /// <summary>Glüht der Elektroofen gerade Barren für ein Walzwerk?</summary>
    private bool Reheats(BlockContainer c) => _heaters.ContainsKey(c.Pos) && !c.Slots[0].IsEmpty && Heat.Of(c.Slots[0]) < ReheatAim(c.Slots[0], ReheatTo) - 2;

    private bool TickReheat(BlockContainer c, double dt) =>
        dt > 0 && _heaters.ContainsKey(c.Pos) && Heat.Toward(ref c.Slots[0], ReheatAim(c.Slots[0], ReheatTo), dt, ReheatTau);

    // ---------------- Speichern ----------------

    /// <summary>Welche Maschinen gerade für welches Lager arbeiten. Die Stücke selbst stehen in den Behältern.</summary>
    internal JsonNode? SaveMachineJobs()
    {
        if (_machineJobs.Count == 0) return null;
        var list = new JsonArray();
        foreach (var j in _machineJobs.Values)
        {
            var o = _orders.Find(x => x.Id == j.Order);
            var node = new JsonObject
            {
                ["x"] = j.Pos.X, ["y"] = j.Pos.Y, ["z"] = j.Pos.Z, ["hx"] = j.Home.X, ["hy"] = j.Home.Y, ["hz"] = j.Home.Z,
                ["machine"] = (int)j.Recipe.Way!.Machine, ["program"] = j.Recipe.Way.Program, ["output"] = j.Recipe.Output, ["input"] = j.Recipe.Needs[0].Want, ["final"] = j.Final, ["recall"] = j.Recall,
            };
            if (j.Heater is { } oven) (node["ox"], node["oy"], node["oz"]) = (oven.X, oven.Y, oven.Z);
            if (o is not null) (node["item"], node["wanted"], node["keep"]) = (o.Item, o.Wanted, o.Keep);
            list.Add(node);
        }
        return list;
    }

    /// <summary>Nach den Aufträgen. Was nicht mehr passt, lässt es weg: Die Stücke liegen ja in der Maschine.</summary>
    internal void LoadMachineJobs(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Array) return;
        foreach (var j in data.EnumerateArray())
        {
            int N(string name) => j.TryGetProperty(name, out var v) && v.TryGetInt32(out int n) ? n : 0;
            bool B(string name) => j.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
            if (MachineBook.Find((ushort)N("output"), (ContainerKind)N("machine"), N("program"), (ushort)N("input")) is not { } recipe) continue;
            var home = new BlockPos(N("hx"), N("hy"), N("hz"));
            var order = j.TryGetProperty("item", out _) ? _orders.Find(o => o.Item == N("item") && o.Wanted == N("wanted") && o.Keep == B("keep")) : null;
            var job = new MachineJob
            {
                Recipe = recipe, Pos = new(N("x"), N("y"), N("z")), Home = home, Heater = j.TryGetProperty("ox", out _) ? new BlockPos(N("ox"), N("oy"), N("oz")) : null,
                Order = order?.Id ?? 0, Final = B("final") && order is not null, Recall = B("recall"), MovedAt = _workTick,
            };
            _machineJobs[job.Pos] = job;
            if (job.Heater is { } oven) _heaters[oven] = job.Pos;
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: die Maschinen, die gerade für ein Lager arbeiten.</summary>
    public BlockPos[] StoreMachinesForTest()
    {
        BlockPos[] result = [];
        RunOnTick(() => result = [.. _machineJobs.Keys]);
        return result;
    }
}
