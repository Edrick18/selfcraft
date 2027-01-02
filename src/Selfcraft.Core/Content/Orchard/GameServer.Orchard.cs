using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Obstbäume (Paket Orchard): Jahreslauf, Ernte, Stecklinge, Veredeln und Fällen. Ein wilder Baum, an dem niemand etwas getan hat, wird beim Laden aus Stelle und Zeit
/// gerechnet und danach wieder vergessen. Gemerkt und gespeichert (content.json) wird nur, an wem jemand etwas getan hat. Das Laub folgt aus dem Holz
/// (<see cref="FruitShape.Leaves"/>) und wird bei jedem Wechsel neu hingestellt.
/// </summary>
public sealed partial class GameServer
{
    private sealed class FruitLimb
    {
        public FruitKind Kind;

        /// <summary>Holz relativ zur Wurzel; <see cref="FruitWood.Parent"/> zeigt in diese Liste.</summary>
        public List<FruitWood> Wood = [];

        /// <summary>Zu jedem Holz seine Stelle im Bauplan (nur am Hauptast), sonst −1.</summary>
        public List<int> Planned = [];

        public FruitState State;

        /// <summary>Abgeerntete Blöcke (nur Laub ohne Früchte) und abgeschlagenes Laub bis zur nächsten Blüte.</summary>
        public HashSet<(int X, int Y, int Z)> Picked = [], Broken = [];

        /// <summary>Maulbeerlaub, aus dem jemand Blätter gepflückt hat, und der Spieltag dazu: So lange sieht man nur Zweige (Paket Dyeing).</summary>
        public Dictionary<(int X, int Y, int Z), double> Plucked = [];

        /// <summary>Warme Stunden bis der Steckling oder das Edelreis anwächst (0 = angewachsen) und bis zum nächsten Holz.</summary>
        public float Rooting, Growth;

        /// <summary>So weit ist der Bauplan gewachsen (Hauptast), oder wie viele Äste ein Edelreis noch treibt.</summary>
        public int Next;

        /// <summary>Ein Edelreis und das Holz, auf dem es sitzt (relativ zur Wurzel).</summary>
        public bool Graft;
        public (int X, int Y, int Z) Anchor;
    }

    private sealed class FruitTree
    {
        public required BlockPos Root { get; init; }
        public ulong Dice;
        public List<FruitLimb> Limbs = [];
        public bool Planted, Touched;

        /// <summary>Jahresmittel der Stelle und letzter gerechneter Schritt (<see cref="BushClock.StepAt"/>).</summary>
        public double Mean;
        public int Step;

        /// <summary>Wie er zuletzt hingestellt wurde; bleibt das gleich, ist nichts zu tun.</summary>
        public string Shown = "";
    }

    private readonly Dictionary<BlockPos, FruitTree> _fruitTrees = new();

    /// <summary>Welcher Ast an einer Stelle steht (Holz und Laub), auch in entladenen Chunks.</summary>
    private readonly Dictionary<BlockPos, (BlockPos Root, int Limb, bool Wood)> _fruitCells = new();

    private readonly HashSet<BlockPos> _fruitDirty = [], _fruitPending = [];
    private int _fruitStep = int.MinValue;

    // ---------------- Kommen ----------------

    /// <summary>Beim Laden eines Chunks: ein Block eines Obstbaums. Der Stamm über dem Boden ist die Wurzel; alles andere gehört zu einem Baum, den man schon kennt.</summary>
    internal void FruitArrived(BlockPos pos, ushort id)
    {
        if (_fruitCells.TryGetValue(pos, out var cell)) _fruitDirty.Add(cell.Root);
        else if (FruitTrees.IsTrunk(id)) _fruitPending.Add(pos);
    }

    /// <summary>Ein unberührter wilder Stamm über dem Boden wird zum Baum: so weit in seinem Jahr, wie Stelle und Zeit sagen.</summary>
    private void FindWildRoot(BlockPos pos)
    {
        if (!_world.IsLoaded(pos.X, pos.Y, pos.Z) || _fruitCells.ContainsKey(pos)) return;
        ushort id = _world.GetBlock(pos);
        var below = pos.Offset(0, -1, 0);
        if (!FruitTrees.IsTrunk(id)) return;
        if (!_world.IsLoaded(below.X, below.Y, below.Z))
        {
            _fruitPending.Add(pos); // erst wenn der Boden da ist
            return;
        }
        if (FruitTrees.IsTrunk(_world.GetBlock(below)) || !Soil.CanPlant(_world.GetBlock(below)) && !Falling.IsLoose(_world.GetBlock(below))) return;
        var kind = FruitTrees.KindOf(id);
        var v = FruitTrees.Of(kind);
        ulong dice = FruitShape.Dice(_info.Seed, pos);
        double mean = _climate.MeanTemperature(pos.X, pos.Z);
        var plan = FruitShape.Plan(dice);
        int now = Bushes.StepAt(_calendar.TotalDays);
        var limb = new FruitLimb { Kind = kind, Wood = [.. plan], Planned = [.. Enumerable.Range(0, plan.Length)], Next = plan.Length, State = WildFruit(v, dice, mean, pos.Y, now) };
        var tree = new FruitTree { Root = pos, Dice = dice, Mean = mean, Step = now, Limbs = [limb] };
        _fruitTrees[pos] = tree;
        ShowTree(tree);
    }

    /// <summary>Der Stand eines unberührten Baums nach diesem Schritt, vom Anfang seiner Epoche gerechnet.</summary>
    private FruitState WildFruit(FruitVariety v, ulong dice, double mean, int y, int step)
    {
        int first = FloorStep(step);
        double days = Bushes.DaysAt(first);
        var s = FruitCycle.Start(v, dice, days % _calendar.DaysPerYear / _calendar.DaysPerYear, days / _calendar.DaysPerYear, _calendar.DaysPerYear, _info.Settings.Seasons);
        for (int i = first + 1; i <= step; i++) FruitCycle.Step(v, dice, mean - Climate.HeightCooling(y), ref s, FruitWeatherAt(mean, y, i, 0), Farming.StepHours);
        return s;
    }

    private int FloorStep(int step) => (step >= 0 ? step / Bushes.EpochSteps : -((-step - 1) / Bushes.EpochSteps) - 1) * Bushes.EpochSteps;

    /// <summary>Das Wetter eines Schritts; <paramref name="warmer"/> ist, was ein Gewächshaus dazugibt.</summary>
    private FruitWeather FruitWeatherAt(double mean, int y, int step, double warmer) =>
        FruitCycle.Weather(mean, y, Bushes.DaysAt(step), _calendar.DaysPerYear, _info.Settings.Seasons, _info.Settings.HarshWinters, warmer);

    // ---------------- Jahreslauf ----------------

    /// <summary>Jede Sekunde: neue Stämme, neue Schritte und alles, was neu hingestellt werden muss.</summary>
    internal void TickOrchard()
    {
        if (_tickCount % TicksPerSecond != 0) return;
        if (_fruitPending.Count > 0)
        {
            var pending = _fruitPending.ToArray();
            _fruitPending.Clear();
            foreach (var pos in pending) FindWildRoot(pos);
        }
        int now = Bushes.StepAt(_calendar.TotalDays);
        bool stepped = now != _fruitStep;
        _fruitStep = now;
        if (!stepped && _fruitDirty.Count == 0) return;
        List<BlockPos>? later = null; // ihr Raum ist noch nicht ganz geladen: in der nächsten Sekunde wieder
        foreach (var root in stepped ? _fruitTrees.Keys.ToArray() : [.. _fruitDirty])
        {
            if (!_fruitTrees.TryGetValue(root, out var tree)) continue;
            if (_world.IsLoaded(root.X, root.Y, root.Z))
            {
                ushort id = _world.GetBlock(root);
                if (!FruitTrees.IsWood(id)) DropTree(tree); // die Welt weiß es besser
                else if (AdvanceTree(tree, now)) ShowTree(tree, _fruitDirty.Contains(root));
                else if (Stands(tree)) (later ??= []).Add(root);
            }
            else if (!tree.Touched) ForgetTree(tree);
        }
        _fruitDirty.Clear();
        if (later is not null) _fruitDirty.UnionWith(later);
    }

    /// <summary>Rechnet die Schritte bis <paramref name="to"/>. Falsch, solange der Raum um ihn nicht ganz geladen ist.</summary>
    private bool AdvanceTree(FruitTree tree, int to)
    {
        bool built = tree.Touched || _world.GetChunk(tree.Root.Chunk) is { Modified: true };
        var at = tree.Root.Offset(0, 1, 0);
        if (built && tree.Step < to && ClimateRoomAt(at).Unsure) return false;
        double warmer = built ? PlantTemperature(at, past: _calendar.TotalDays - Bushes.DaysAt(tree.Step) > ClimatePastDays) - AirTemperature(at.X, at.Y, at.Z) : 0;
        double? forced = _testTemperature ?? AirTemperatureForTest;
        tree.Step = System.Math.Max(tree.Step, to - Bushes.EpochSteps);
        while (tree.Step < to)
        {
            tree.Step++;
            if (!Stands(tree)) return false;
            var weather = FruitWeatherAt(tree.Mean, tree.Root.Y, tree.Step, warmer);
            if (forced is { } t) weather = weather with { Air = t, Cold = t, Day = t };
            StepTree(tree, weather, Farming.StepHours);
        }
        return Stands(tree);
    }

    /// <summary>Gibt es den Baum noch (ein Steckling, der nicht anwächst, verschwindet beim Rechnen)?</summary>
    private bool Stands(FruitTree tree) => _fruitTrees.GetValueOrDefault(tree.Root) == tree;

    private void StepTree(FruitTree tree, in FruitWeather w, double hours)
    {
        for (int k = tree.Limbs.Count - 1; k >= 0 && Stands(tree); k--)
        {
            var limb = tree.Limbs[k];
            var v = FruitTrees.Of(limb.Kind);
            if (limb.State.Stage == FruitStage.Dead) continue;
            if (limb.Rooting > 0)
            {
                if (w.Day < v.DieBelow) FailCutting(tree, k);
                else if (w.Day + 4 >= FruitTrees.GrowTemperature && (limb.Rooting -= (float)hours) <= 0) RootCutting(tree, k);
                continue;
            }
            var was = limb.State.Stage;
            FruitCycle.Step(v, tree.Dice + (ulong)k, tree.Mean - Climate.HeightCooling(tree.Root.Y), ref limb.State, w, hours);
            // neues Jahr: das Laub ist wieder ganz
            if (limb.State.Stage != was && (limb.State.Stage == FruitStage.Blossom || was == FruitStage.Dormant))
            {
                limb.Picked.Clear();
                limb.Broken.Clear();
            }
            // gepflanzt und veredelt wächst noch, solange es mittags warm genug ist und nicht ruht
            if (!Grows(tree, limb) || limb.State.Stage is FruitStage.Dead or FruitStage.Dormant || w.Day + 4 < FruitTrees.GrowTemperature) continue;
            limb.Growth += (float)hours;
            if (limb.Growth < FruitCycle.GrowHours(tree.Dice + (ulong)k, limb.Next)) continue;
            limb.Growth = 0;
            GrowLimb(tree, k);
        }
    }

    private static bool Grows(FruitTree tree, FruitLimb limb) =>
        limb.Graft ? limb.Next > 0 : tree.Planted && limb.Next < FruitShape.Plan(tree.Dice).Length;

    /// <summary>Ein Holz mehr: beim Hauptast das nächste aus dem Bauplan, dessen Ast noch steht; beim Edelreis eines weiter hinaus.</summary>
    private void GrowLimb(FruitTree tree, int k)
    {
        var limb = tree.Limbs[k];
        if (limb.Graft)
        {
            var first = limb.Wood[0];
            var (dx, dz) = (System.Math.Sign(first.Dx - limb.Anchor.X), System.Math.Sign(first.Dz - limb.Anchor.Z));
            var next = (first.Dx + dx, first.Dy + (dx == 0 && dz == 0 ? 1 : 0), first.Dz + dz);
            limb.Next = 0;
            if (!Reachable(next) || !Free(tree, tree.Root.Offset(next.Item1, next.Item2, next.Item3))) return;
            limb.Wood.Add(new(next.Item1, next.Item2, next.Item3, dx != 0 ? FruitForm.AlongX : dz != 0 ? FruitForm.AlongZ : FruitForm.Up, 0));
            limb.Planned.Add(-1);
            return;
        }
        var plan = FruitShape.Plan(tree.Dice);
        while (limb.Next < plan.Length)
        {
            var wood = plan[limb.Next];
            int planned = limb.Next++;
            int parent = wood.Parent < 0 ? -1 : limb.Planned.IndexOf(wood.Parent);
            if (wood.Parent >= 0 && parent < 0) continue; // sein Ast ist abgeschlagen
            if (!Free(tree, tree.Root.Offset(wood.Dx, wood.Dy, wood.Dz))) continue;
            limb.Wood.Add(wood with { Parent = parent });
            limb.Planned.Add(planned);
            return;
        }
    }

    private static bool Reachable((int X, int Y, int Z) rel) =>
        System.Math.Abs(rel.X) <= FruitShape.Reach && System.Math.Abs(rel.Z) <= FruitShape.Reach && rel.Y is >= 1 and <= FruitShape.Height;

    /// <summary>Darf der Baum hier hin wachsen? In Luft, in Grünzeug und in sein eigenes Laub.</summary>
    private bool Free(FruitTree tree, BlockPos pos)
    {
        ushort id = _world.GetBlock(pos);
        if (FruitTrees.IsFoliage(id)) return !_fruitCells.TryGetValue(pos, out var cell) || cell.Root == tree.Root;
        return id == BlockIds.Air || BlockRegistry.Get(id).Replaceable && !BlockRegistry.IsLiquid(id);
    }

    private void RootCutting(FruitTree tree, int k)
    {
        var limb = tree.Limbs[k];
        limb.Rooting = 0;
        if (_rng.NextDouble() >= (limb.Graft ? FruitTrees.GraftChance : FruitTrees.RootingChance))
        {
            FailCutting(tree, k);
            return;
        }
        var v = FruitTrees.Of(limb.Kind);
        double days = _calendar.TotalDays / _calendar.DaysPerYear;
        limb.State = new FruitState { Stage = FruitStage.Leaves, Year = (int)System.Math.Floor(days - (v.Evergreen ? v.BlossomAt : 0.27)) };
        if (!limb.Graft) limb.Wood[0] = limb.Wood[0] with { Form = FruitForm.Trunk };
        limb.Next = 1;
    }

    /// <summary>Er ist nicht angewachsen: An seiner Stelle bleibt ein toter Zweig.</summary>
    private void FailCutting(FruitTree tree, int k)
    {
        var limb = tree.Limbs[k];
        var at = tree.Root.Offset(limb.Wood[0].Dx, limb.Wood[0].Dy, limb.Wood[0].Dz);
        if (limb.Graft)
        {
            RemoveLimb(tree, k);
            _fruitCells.Remove(at);
        }
        else DropTree(tree);
        if (FruitTrees.IsWood(_world.GetBlock(at))) PlaceFruit(at, FruitTrees.DeadCutting, wood: true);
    }

    private void RemoveLimb(FruitTree tree, int k)
    {
        tree.Limbs.RemoveAt(k);
        foreach (var (pos, cell) in _fruitCells.Where(c => c.Value.Root == tree.Root && c.Value.Limb >= k).ToArray())
        {
            if (cell.Limb > k) _fruitCells[pos] = (cell.Root, cell.Limb - 1, cell.Wood);
            else if (!cell.Wood) _fruitCells[pos] = (cell.Root, 0, false); // das Laub räumt das nächste Zeigen
        }
    }

    /// <summary>Der Baum ist weg: Laub fällt mit ihm, seine Stellen sind frei.</summary>
    private void DropTree(FruitTree tree)
    {
        foreach (var (pos, _) in _fruitCells.Where(c => c.Value.Root == tree.Root).ToArray())
        {
            _fruitCells.Remove(pos);
            if (_world.IsLoaded(pos.X, pos.Y, pos.Z) && FruitTrees.IsFoliage(_world.GetBlock(pos))) PlaceFruit(pos, BlockIds.Air, wood: true);
        }
        _fruitTrees.Remove(tree.Root);
    }

    private void ForgetTree(FruitTree tree)
    {
        foreach (var (pos, _) in _fruitCells.Where(c => c.Value.Root == tree.Root).ToArray()) _fruitCells.Remove(pos);
        _fruitTrees.Remove(tree.Root);
    }

    /// <summary>Stellt Holz und Laub auf den Stand des Baums. <paramref name="force"/>: auch wenn sich nichts geändert hat.</summary>
    private void ShowTree(FruitTree tree, bool force = true)
    {
        if (!Stands(tree)) return;
        var want = FruitBlocks(tree);
        string shown = string.Join(";", want.Select(w => $"{w.Key.X},{w.Key.Y},{w.Key.Z}:{w.Value.Block}"));
        if (!force && shown == tree.Shown) return;
        tree.Shown = shown;
        // was nicht mehr dazugehört, verschwindet; auch liegengebliebenes Laub im Kasten des Baums
        var gone = _fruitCells.Where(c => c.Value.Root == tree.Root && !want.ContainsKey(c.Key)).Select(c => c.Key).ToList();
        for (int x = -FruitShape.Reach; x <= FruitShape.Reach; x++)
        for (int y = 1; y <= FruitShape.Height; y++)
        for (int z = -FruitShape.Reach; z <= FruitShape.Reach; z++)
        {
            var pos = tree.Root.Offset(x, y, z);
            if (!want.ContainsKey(pos) && !_fruitCells.ContainsKey(pos) && _world.IsLoaded(pos.X, pos.Y, pos.Z) && FruitTrees.IsFoliage(_world.GetBlock(pos))) gone.Add(pos);
        }
        foreach (var pos in gone)
        {
            _fruitCells.Remove(pos);
            if (_world.IsLoaded(pos.X, pos.Y, pos.Z) && FruitTrees.IsFoliage(_world.GetBlock(pos))) PlaceFruit(pos, BlockIds.Air, wood: false);
        }
        foreach (var (pos, w) in want)
        {
            if (!_world.IsLoaded(pos.X, pos.Y, pos.Z))
            {
                _fruitCells[pos] = (tree.Root, w.Limb, w.Wood);
                continue;
            }
            ushort id = _world.GetBlock(pos);
            // Was jemand anderes hingestellt hat, bleibt stehen
            if (id != w.Block && id != BlockIds.Air && !FruitTrees.Is(id) && !(w.Wood && BlockRegistry.Get(id).Replaceable && !BlockRegistry.IsLiquid(id))) continue;
            _fruitCells[pos] = (tree.Root, w.Limb, w.Wood);
            if (id != w.Block) PlaceFruit(pos, w.Block, w.Wood && tree.Planted);
        }
    }

    /// <summary>Alle Blöcke, die der Baum jetzt braucht.</summary>
    private Dictionary<BlockPos, (ushort Block, int Limb, bool Wood)> FruitBlocks(FruitTree tree)
    {
        var want = new Dictionary<BlockPos, (ushort, int, bool)>();
        var taken = new HashSet<(int, int, int)>(tree.Limbs.SelectMany(l => l.Wood.Select(w => (w.Dx, w.Dy, w.Dz))));
        var now = FruitWeatherAt(tree.Mean, tree.Root.Y, tree.Step, 0);
        double day = _testTemperature ?? AirTemperatureForTest ?? now.Day;
        for (int k = 0; k < tree.Limbs.Count; k++)
        {
            var limb = tree.Limbs[k];
            var v = FruitTrees.Of(limb.Kind);
            for (int i = 0; i < limb.Wood.Count; i++)
            {
                var w = limb.Wood[i];
                var form = limb.Rooting <= 0 ? w.Form
                    : !limb.Graft || w.Dx == limb.Anchor.X && w.Dz == limb.Anchor.Z ? FruitForm.Cutting
                    : w.Dx != limb.Anchor.X ? FruitForm.GraftX : FruitForm.GraftZ;
                want[tree.Root.Offset(w.Dx, w.Dy, w.Dz)] = (FruitTrees.Block(limb.Kind, form), k, true);
            }
            if (limb.Rooting > 0) continue; // ein Steckling trägt sein Laub selbst
            bool young = !limb.Graft && tree.Planted && limb.Wood.Count < 4;
            var leaves = FruitShape.Leaves(limb.Wood, tree.Dice + (ulong)k, taken.Contains);
            foreach (var rel in leaves)
            {
                taken.Add(rel);
                if (limb.Broken.Contains(rel)) continue;
                var look = FruitCycle.Look(v, limb.State, day, now.Seasons, limb.Picked.Contains(rel), young);
                if (limb.Plucked.TryGetValue(rel, out double plucked) && _calendar.TotalDays - plucked < Silkworms.RegrowDays) look = FruitForm.Bare;
                want[tree.Root.Offset(rel.X, rel.Y, rel.Z)] = (FruitTrees.Block(limb.Kind, look), k, false);
            }
        }
        return want;
    }

    /// <summary>Holz gepflanzter Bäume merkt den Chunk zum Speichern vor, alles andere folgt aus dem Stand des Baums.</summary>
    private void PlaceFruit(BlockPos pos, ushort id, bool wood)
    {
        if (_world.GetChunk(pos.Chunk) is not { } chunk) return;
        if (wood) _world.SetByPlayer(pos, id);
        else _world.SetBySeason(chunk, pos.X, pos.Y, pos.Z, id);
        if (_catchingUp) _lateBlocks.Add(pos);
        else SendBlock(pos, id);
    }

    // ---------------- Abschlagen und Fällen ----------------

    /// <summary>Zuletzt abgeschlagenes Holz eines erfrorenen Asts; was es gibt, fragt <see cref="RollHarvest"/> erst danach.</summary>
    private BlockPos? _fruitFrozen;

    /// <summary>Was ein abgeschlagenes Holz liegen lässt; erfrorene Äste geben wie in Vintage Story Feuerholz statt eines Stecklings.</summary>
    private static ItemStack FruitYield(ushort block, bool frozen) =>
        frozen && !FruitTrees.IsTrunk(block) ? new(ItemIds.Firewood, 2) : new(BlockRegistry.Get(block).Drop, 1);

    /// <summary>
    /// Nach jeder Blockänderung: Ein Stück eines Baums ist weg. Alles, was daran hing, fällt mit; das Holz lässt liegen, was es beim Abschlagen gäbe (Vintage Story: ein
    /// Stamm mit dem Beil gefällt wirft den ganzen Baum um).
    /// </summary>
    private void OrchardChanged(BlockPos pos, ushort id)
    {
        if (FruitTrees.Is(id)) return;
        var above = pos.Offset(0, 1, 0);
        if (_fruitTrees.TryGetValue(above, out var stand))
            stand.Touched = true; // anderer Boden: ab jetzt gespeichert, sonst fände ihn das nächste Laden nicht wieder
        if (stand is not null && stand.Limbs[0].Rooting > 0 && !Soil.CanPlant(id) && !Falling.IsLoose(id))
        {
            // ein Steckling ohne Boden kippt um
            DropTree(stand);
            if (FruitTrees.IsWood(_world.GetBlock(above)))
            {
                DropFromBlock(above, new ItemStack(OrchardItems.Cutting(stand.Limbs[0].Kind), 1));
                PlaceFruit(above, BlockIds.Air, wood: true);
            }
        }
        if (!_fruitCells.TryGetValue(pos, out var cell) || !_fruitTrees.TryGetValue(cell.Root, out var tree)) return;
        _fruitCells.Remove(pos);
        tree.Touched = true;
        var rel = (pos.X - tree.Root.X, pos.Y - tree.Root.Y, pos.Z - tree.Root.Z);
        if (!cell.Wood)
        {
            // wie in Vintage Story fallen die Früchte mit, wenn man reifes Laub abschlägt
            var kind = tree.Limbs[cell.Limb].Kind;
            if (id == BlockIds.Air && FruitBlocks(tree).TryGetValue(pos, out var leaf) && FruitTrees.IsRipe(leaf.Block) && RipeCount(kind, pos) is > 0 and var count)
                DropFromBlock(pos, new ItemStack(OrchardItems.Fruit(kind), count));
            tree.Limbs[cell.Limb].Broken.Add(rel);
            return;
        }
        _fruitFrozen = tree.Limbs[cell.Limb].State.Stage == FruitStage.Dead ? pos : null;
        Collapse(tree, cell.Limb, rel, yields: id == BlockIds.Air);
        ShowTree(tree);
    }

    /// <summary>
    /// Nimmt das Holz an <paramref name="rel"/> aus dem Ast und alles, was daran hängt. <paramref name="yields"/>: Es wurde abgeschlagen oder gesprengt und lässt etwas
    /// liegen; was verbrennt, lässt nichts.
    /// </summary>
    private void Collapse(FruitTree tree, int k, (int X, int Y, int Z) rel, bool yields)
    {
        var fallen = new List<(FruitKind Kind, (int X, int Y, int Z) Rel, FruitForm Form, bool Frozen)>();
        var cut = new HashSet<(int, int, int)> { rel };
        var limb = tree.Limbs[k];
        var drop = new bool[limb.Wood.Count];
        for (int i = 0; i < limb.Wood.Count; i++)
        {
            var w = limb.Wood[i];
            drop[i] = (w.Dx, w.Dy, w.Dz) == rel || w.Parent >= 0 && drop[w.Parent]; // ein Holz hängt nur an früheren
            if (!drop[i]) continue;
            cut.Add((w.Dx, w.Dy, w.Dz));
            if ((w.Dx, w.Dy, w.Dz) != rel) fallen.Add((limb.Kind, (w.Dx, w.Dy, w.Dz), w.Form, limb.State.Stage == FruitStage.Dead));
        }
        var map = new int[limb.Wood.Count];
        var wood = new List<FruitWood>();
        var planned = new List<int>();
        for (int i = 0; i < limb.Wood.Count; i++)
        {
            if (drop[i]) continue;
            map[i] = wood.Count;
            var w = limb.Wood[i];
            wood.Add(w with { Parent = w.Parent < 0 ? -1 : map[w.Parent] });
            planned.Add(limb.Planned[i]);
        }
        (limb.Wood, limb.Planned) = (wood, planned);
        // Edelreiser, die auf dem abgeschlagenen Holz saßen, fallen mit, und was auf diesen saß
        for (int g = tree.Limbs.Count - 1; g >= 1; g--)
        {
            var graft = tree.Limbs[g];
            if (!graft.Graft || !cut.Contains(graft.Anchor) && graft.Wood.Count > 0) continue;
            foreach (var w in graft.Wood)
            {
                cut.Add((w.Dx, w.Dy, w.Dz));
                if ((w.Dx, w.Dy, w.Dz) != rel) fallen.Add((graft.Kind, (w.Dx, w.Dy, w.Dz), w.Form, graft.State.Stage == FruitStage.Dead));
            }
            RemoveLimb(tree, g);
            g = tree.Limbs.Count; // von vorn: ein älteres Reis kann auf diesem gesessen haben
        }
        bool whole = tree.Limbs[0].Wood.Count == 0;
        if (whole)
            foreach (var other in tree.Limbs.Skip(1))
            foreach (var w in other.Wood)
                if ((w.Dx, w.Dy, w.Dz) != rel) fallen.Add((other.Kind, (w.Dx, w.Dy, w.Dz), w.Form, other.State.Stage == FruitStage.Dead));
        foreach (var (kind, at, form, frozen) in fallen.DistinctBy(f => f.Rel))
        {
            var p = tree.Root.Offset(at.X, at.Y, at.Z);
            _fruitCells.Remove(p);
            if (!_world.IsLoaded(p.X, p.Y, p.Z) || !FruitTrees.IsWood(_world.GetBlock(p))) continue;
            PlaceFruit(p, BlockIds.Air, wood: true);
            if (yields) DropFromBlock(p, FruitYield(FruitTrees.Block(kind, form), frozen));
        }
        if (whole) DropTree(tree);
    }

    // ---------------- Ernten, pflanzen, pfropfen ----------------

    /// <summary>Was eine reife Stelle hergibt, ob gepflückt oder abgeschlagen.</summary>
    private int RipeCount(FruitKind kind, BlockPos pos)
    {
        double r = _rng.NextDouble();
        return BlockDrops.Amount(_rng, (FruitTrees.Of(kind).Yield + (int)(r * r * 4.99)) * PollinatedYield(pos));
    }

    /// <summary>Rechtsklick auf reifes Laub: Die Früchte dieses Blocks fallen in die Hand.</summary>
    internal bool PickFruit(int player, BlockPos pos, ushort block)
    {
        if (PlayerById(player) is not { } s) return false;
        if (!FruitTrees.IsRipe(block)) return DyeingIds.IsMulberry(block) && PluckMulberry(s, pos, block);
        if (s.Dead || !InReach(s, pos)) return true;
        if (!_fruitCells.TryGetValue(pos, out var cell) || !_fruitTrees.TryGetValue(cell.Root, out var tree)) return true;
        AdvanceTree(tree, Bushes.StepAt(_calendar.TotalDays));
        if (!_fruitCells.TryGetValue(pos, out cell) || !Stands(tree)) return true; // beim Nachrechnen kann ein Edelreis verdorrt sein
        var limb = tree.Limbs[cell.Limb];
        var spot = (pos.X - tree.Root.X, pos.Y - tree.Root.Y, pos.Z - tree.Root.Z);
        // schon geerntet, auch wenn ein alter Chunk dort noch Früchte zeigt
        if (limb.State.Stage != FruitStage.Ripe || limb.Picked.Contains(spot))
        {
            ShowTree(tree);
            return true;
        }
        int count = RipeCount(limb.Kind, pos);
        limb.Picked.Add(spot);
        s.Record.Harvested++;
        tree.Touched = true;
        PlaceFruit(pos, FruitTrees.Block(limb.Kind, FruitForm.Leaves), wood: false);
        EmitSound(Sound.Pluck, pos.Center);
        if (count > 0) GiveOrDrop(s, OrchardItems.Fruit(limb.Kind), count, pos.Center);
        return true;
    }

    internal void OrchardReceive(int player, ContentMsg msg)
    {
        if (PlayerById(player) is not { } s || s.Dead) return;
        if (msg is OrchardPlantMsg plant) PlantFruit(s, plant.Pos, plant.Face);
        else if (msg is OrchardAskMsg ask && InRange(s, ask.Pos) && FruitInfo(ask.Pos) is { } info) SendContent(player, info);
    }

    private void PlantFruit(PlayerSession s, BlockPos pos, byte face)
    {
        var held = s.Inventory.SelectedStack;
        if (OrchardItems.CuttingKind(held.Id) is not { } kind || face > 4 || !InReach(s, pos)) return;
        ushort block = _world.GetBlock(pos);
        var (dx, dy, dz) = OrchardPlantMsg.Step(face);
        var at = pos.Offset(dx, dy, dz);
        if (!ClaimAllows(s, at, ClaimRight.All)) return; // der Steckling stünde auf fremdem Land
        if (FruitTrees.IsWood(block))
        {
            if (Graft(s, pos, at, face, kind)) TakeCutting(s, at);
            return;
        }
        if (face != 0 || !Soil.CanPlant(block) && !Falling.IsLoose(block)) { Reply(s, "Ein Steckling braucht Erde, Sand oder Kies, oder den Ast eines Obstbaums."); return; }
        ushort there = _world.GetBlock(at);
        if (!BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there)) return;
        if (_fruitTrees.Keys.Any(r => System.Math.Abs(r.X - at.X) <= 3 && System.Math.Abs(r.Z - at.Z) <= 3 && System.Math.Abs(r.Y - at.Y) <= FruitShape.Height))
        {
            Reply(s, "Zu nah an einem anderen Obstbaum.");
            return;
        }
        NewSapling(at, kind);
        TakeCutting(s, at);
    }

    private void TakeCutting(PlayerSession s, BlockPos at)
    {
        s.Inventory.TakeOne(s.Inventory.Selected);
        EmitPlaced(at, BlockIds.Dirt);
        SendInventory(s);
    }

    private FruitTree NewSapling(BlockPos at, FruitKind kind)
    {
        var dice = FruitShape.Dice(_info.Seed + (long)_tickCount, at);
        var limb = new FruitLimb { Kind = kind, Wood = [new(0, 0, 0, FruitForm.Cutting, -1)], Planned = [0], Next = 1, Rooting = (float)FruitCycle.GrowHours(dice, 0) };
        var tree = new FruitTree
        {
            Root = at, Dice = dice, Planted = true, Touched = true, Mean = _climate.MeanTemperature(at.X, at.Z), Step = Bushes.StepAt(_calendar.TotalDays), Limbs = [limb],
        };
        _fruitTrees[at] = tree;
        ShowTree(tree);
        return tree;
    }

    /// <summary>Auf den Ast oder Stamm pfropfen: Das Edelreis sitzt an der angeklickten Seite.</summary>
    private bool Graft(PlayerSession s, BlockPos wood, BlockPos at, byte face, FruitKind kind)
    {
        if (!_fruitCells.TryGetValue(wood, out var cell) || !cell.Wood || !_fruitTrees.TryGetValue(cell.Root, out var tree))
        {
            Reply(s, "An diesem Holz wächst nichts an.");
            return false;
        }
        var main = tree.Limbs[0];
        if (tree.Limbs.Any(l => l.Rooting > 0)) { Reply(s, "Der letzte Steckling hat noch keine Wurzeln."); return false; }
        if (FruitTrees.Of(main.Kind).Evergreen != FruitTrees.Of(kind).Evergreen) { Reply(s, "Laubwerfende und immergrüne Bäume lassen sich nicht mischen."); return false; }
        var rel = (at.X - tree.Root.X, at.Y - tree.Root.Y, at.Z - tree.Root.Z);
        if (!Reachable(rel) || tree.Limbs.Count > 5) { Reply(s, "So weit wächst kein Ast mehr."); return false; }
        if (!Free(tree, at)) { Reply(s, "Dort ist kein Platz für das Edelreis."); return false; }
        var form = face is 1 or 2 ? FruitForm.AlongX : face is 3 or 4 ? FruitForm.AlongZ : FruitForm.Up;
        var limb = new FruitLimb
        {
            Kind = kind, Graft = true, Anchor = (wood.X - tree.Root.X, wood.Y - tree.Root.Y, wood.Z - tree.Root.Z),
            Wood = [new(rel.Item1, rel.Item2, rel.Item3, form, -1)], Planned = [-1],
        };
        limb.Rooting = (float)FruitCycle.GrowHours(tree.Dice + (ulong)tree.Limbs.Count, 0);
        AdvanceTree(tree, Bushes.StepAt(_calendar.TotalDays));
        tree.Limbs.Add(limb);
        tree.Touched = true;
        ShowTree(tree);
        return true;
    }

    // ---------------- Auskunft, Speichern ----------------

    private OrchardInfoMsg? FruitInfo(BlockPos pos)
    {
        if (!_fruitCells.TryGetValue(pos, out var cell) || !_fruitTrees.TryGetValue(cell.Root, out var tree)) return null;
        AdvanceTree(tree, Bushes.StepAt(_calendar.TotalDays));
        var limb = tree.Limbs[System.Math.Min(cell.Limb, tree.Limbs.Count - 1)];
        var flags = (tree.Planted ? OrchardFlags.Planted : 0) | (limb.Rooting > 0 ? OrchardFlags.Rooting : 0) | (limb.Graft ? OrchardFlags.Graft : 0)
            | (!limb.Graft && tree.Planted && limb.Wood.Count < 4 ? OrchardFlags.Young : 0);
        float hours = limb.Rooting > 0 ? limb.Rooting : limb.State.Left;
        return new OrchardInfoMsg(pos, limb.Kind, limb.State.Stage, hours, limb.State.Chill, (float)FruitCycle.ChillNeed(tree.Dice + (ulong)cell.Limb), flags);
    }

    internal JsonNode? SaveOrchard()
    {
        var trees = new JsonArray();
        foreach (var t in _fruitTrees.Values.Where(t => t.Touched))
            trees.Add(new JsonObject
            {
                ["x"] = t.Root.X, ["y"] = t.Root.Y, ["z"] = t.Root.Z, ["dice"] = t.Dice, ["planted"] = t.Planted, ["step"] = t.Step,
                ["limbs"] = new JsonArray([.. t.Limbs.Select(l => (JsonNode)new JsonObject
                {
                    ["kind"] = FruitTrees.Of(l.Kind).Key, ["stage"] = (int)l.State.Stage, ["left"] = l.State.Left, ["chill"] = l.State.Chill, ["year"] = l.State.Year,
                    ["round"] = l.State.Round, ["rooting"] = l.Rooting, ["growth"] = l.Growth, ["next"] = l.Next, ["graft"] = l.Graft,
                    ["anchor"] = new JsonArray(l.Anchor.X, l.Anchor.Y, l.Anchor.Z),
                    ["wood"] = new JsonArray([.. l.Wood.Select((w, i) => (JsonNode)new JsonArray(w.Dx, w.Dy, w.Dz, (int)w.Form, w.Parent, l.Planned[i]))]),
                    ["picked"] = new JsonArray([.. l.Picked.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]),
                    ["broken"] = new JsonArray([.. l.Broken.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]),
                    ["plucked"] = l.Plucked.Count == 0 ? null : new JsonArray([.. l.Plucked.Select(p => (JsonNode)new JsonArray(p.Key.X, p.Key.Y, p.Key.Z, p.Value))]),
                })]),
            });
        return trees.Count == 0 ? null : new JsonObject { ["trees"] = trees };
    }

    internal void LoadOrchard(JsonElement data)
    {
        if (!data.TryGetProperty("trees", out var trees)) return;
        static (int, int, int) Rel(JsonElement e) => (e[0].GetInt32(), e[1].GetInt32(), e[2].GetInt32());
        foreach (var t in trees.EnumerateArray())
        {
            var root = new BlockPos(t.GetProperty("x").GetInt32(), t.GetProperty("y").GetInt32(), t.GetProperty("z").GetInt32());
            var tree = new FruitTree
            {
                Root = root, Dice = t.GetProperty("dice").GetUInt64(), Planted = t.GetProperty("planted").GetBoolean(), Step = t.GetProperty("step").GetInt32(),
                Touched = true, Mean = _climate.MeanTemperature(root.X, root.Z),
            };
            foreach (var l in t.GetProperty("limbs").EnumerateArray())
            {
                string key = l.GetProperty("kind").GetString()!;
                if (FruitTrees.All.FirstOrDefault(v => v.Key == key) is not { } variety) continue;
                var limb = new FruitLimb
                {
                    Kind = variety.Kind,
                    State = new FruitState
                    {
                        Stage = (FruitStage)l.GetProperty("stage").GetInt32(), Left = l.GetProperty("left").GetSingle(), Chill = l.GetProperty("chill").GetSingle(),
                        Year = l.GetProperty("year").GetInt32(), Round = l.GetProperty("round").GetInt32(),
                    },
                    Rooting = l.GetProperty("rooting").GetSingle(), Growth = l.GetProperty("growth").GetSingle(), Next = l.GetProperty("next").GetInt32(),
                    Graft = l.GetProperty("graft").GetBoolean(), Anchor = Rel(l.GetProperty("anchor")),
                };
                foreach (var w in l.GetProperty("wood").EnumerateArray())
                {
                    limb.Wood.Add(new(w[0].GetInt32(), w[1].GetInt32(), w[2].GetInt32(), (FruitForm)w[3].GetInt32(), w[4].GetInt32()));
                    limb.Planned.Add(w[5].GetInt32());
                }
                foreach (var p in l.GetProperty("picked").EnumerateArray()) limb.Picked.Add(Rel(p));
                foreach (var p in l.GetProperty("broken").EnumerateArray()) limb.Broken.Add(Rel(p));
                if (l.TryGetProperty("plucked", out var plucked) && plucked.ValueKind == JsonValueKind.Array)
                    foreach (var p in plucked.EnumerateArray()) limb.Plucked[Rel(p)] = p[3].GetDouble();
                tree.Limbs.Add(limb);
            }
            if (tree.Limbs.Count == 0 || tree.Limbs[0].Wood.Count == 0) continue;
            _fruitTrees[root] = tree;
            foreach (var (pos, w) in FruitBlocks(tree)) _fruitCells[pos] = (root, w.Limb, w.Wood);
        }
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: der Ast an dieser Stelle; null, wenn hier kein Baum steht.</summary>
    public (FruitKind Kind, FruitState State, int Wood, int Limbs, bool Rooting, bool Planted, bool Touched)? FruitForTest(BlockPos pos)
    {
        (FruitKind, FruitState, int, int, bool, bool, bool)? result = null;
        RunOnTick(() =>
        {
            if (!_fruitCells.TryGetValue(pos, out var cell) || !_fruitTrees.TryGetValue(cell.Root, out var tree)) return;
            var limb = tree.Limbs[cell.Limb];
            result = (limb.Kind, limb.State, limb.Wood.Count, tree.Limbs.Count, limb.Rooting > 0, tree.Planted, tree.Touched);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: ein ausgewachsener Baum wie aus der Weltentstehung, mit allen Ästen in dieser Stufe.</summary>
    public void StandFruitTreeForTest(BlockPos root, FruitKind kind, FruitStage stage = FruitStage.Leaves) => RunOnTick(() =>
    {
        var dice = FruitShape.Dice(_info.Seed, root);
        var plan = FruitShape.Plan(dice);
        var limb = new FruitLimb
        {
            Kind = kind, Wood = [.. plan], Planned = [.. Enumerable.Range(0, plan.Length)], Next = plan.Length,
            State = new FruitState { Stage = stage, Left = 200, Year = (int)System.Math.Floor(_calendar.TotalDays / _calendar.DaysPerYear - FruitTrees.Of(kind).BlossomAt) },
        };
        var tree = new FruitTree
        {
            Root = root, Dice = dice, Touched = true, Mean = _climate.MeanTemperature(root.X, root.Z), Step = Bushes.StepAt(_calendar.TotalDays), Limbs = [limb],
        };
        _fruitTrees[root] = tree;
        ShowTree(tree);
    });

    /// <summary>Für Tests und den Probelauf: lässt so viele Spielstunden an diesem Baum vergehen, bei dieser Temperatur und Jahreszeit.</summary>
    public void AdvanceFruitForTest(BlockPos pos, double hours, double temperature, double yearFraction) => RunOnTick(() =>
    {
        if (!_fruitCells.TryGetValue(pos, out var cell) || !_fruitTrees.TryGetValue(cell.Root, out var tree)) return;
        double year = System.Math.Floor(_calendar.TotalDays / _calendar.DaysPerYear) + yearFraction;
        for (double done = 0; done + Farming.StepHours <= hours + 1e-9 && _fruitTrees.ContainsKey(tree.Root); done += Farming.StepHours)
        {
            double at = year + done / 24 / _calendar.DaysPerYear;
            StepTree(tree, new FruitWeather(temperature, temperature, temperature, at % 1, at, _info.Settings.Seasons), Farming.StepHours);
        }
        if (_fruitTrees.ContainsKey(tree.Root)) ShowTree(tree);
    });

    /// <summary>Für Tests und den Probelauf: das Anwachsen ohne Würfel, gelungen oder nicht.</summary>
    public void SettleCuttingForTest(BlockPos pos, bool success) => RunOnTick(() =>
    {
        if (!_fruitCells.TryGetValue(pos, out var cell) || !_fruitTrees.TryGetValue(cell.Root, out var tree)) return;
        var limb = tree.Limbs[cell.Limb];
        if (limb.Rooting <= 0) return;
        if (success)
        {
            limb.Rooting = 0;
            var v = FruitTrees.Of(limb.Kind);
            limb.State = new FruitState { Stage = FruitStage.Leaves, Year = (int)System.Math.Floor(_calendar.TotalDays / _calendar.DaysPerYear - (v.Evergreen ? v.BlossomAt : 0.27)) };
            if (!limb.Graft) limb.Wood[0] = limb.Wood[0] with { Form = FruitForm.Trunk };
            limb.Next = 1;
            ShowTree(tree);
        }
        else
        {
            FailCutting(tree, cell.Limb);
            if (_fruitTrees.ContainsKey(tree.Root)) ShowTree(tree);
        }
    });

    /// <summary>Für Tests: gemerkte Bäume und wie viele davon gespeichert werden.</summary>
    public (int All, int Touched) FruitCountForTest()
    {
        (int, int) result = default;
        RunOnTick(() => result = (_fruitTrees.Count, _fruitTrees.Values.Count(t => t.Touched)));
        return result;
    }
}
