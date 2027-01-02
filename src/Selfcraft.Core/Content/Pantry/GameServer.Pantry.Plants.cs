using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Pantry: Kaffee, Zuckerrohr und Kakao (<see cref="PantryPlants"/>). Eine unberührte wilde Pflanze wird beim Laden aus Stelle und Zeit gerechnet und danach wieder
/// vergessen; gespeichert wird nur, an welcher jemand etwas getan hat. Gemerkt ist immer die Wurzel, der unterste Block.
/// </summary>
public sealed partial class GameServer
{
    private sealed class PantryGrowth
    {
        public required PantryPlant Plant { get; init; }
        public PlantState State;

        /// <summary>Der letzte gerechnete Schritt (<see cref="BushClock.StepAt"/>), Jahresmittel der Stelle.</summary>
        public int Step;
        public double Mean;
        public bool Touched;
    }

    private readonly Dictionary<BlockPos, PantryGrowth> _pantryPlants = [];
    private readonly Queue<BlockPos> _pantryQueue = new();
    private int _pantryStep = int.MinValue;

    /// <summary>Gerade räumt das Paket selbst eine Pflanze ab.</summary>
    private bool _pantryClearing;

    private double MonthHours => _calendar.DaysPerMonth * 24;

    /// <summary>Die Wurzel der Pflanze, zu der dieser Block gehört; null bei Laub und wo darunter nicht geladen ist.</summary>
    private BlockPos? PantryRoot(BlockPos pos)
    {
        if (PantryIds.PlantOf(_world.GetBlock(pos)) is not { } plant || _world.GetBlock(pos) == PantryIds.CocoaLeaves) return null;
        for (int i = 0; i < PantryPlants.Tallest(plant); i++)
        {
            var below = pos.Offset(0, -1, 0);
            if (!_world.IsLoaded(below.X, below.Y, below.Z)) return null;
            ushort id = _world.GetBlock(below);
            if (PantryIds.PlantOf(id) != plant || id == PantryIds.CocoaLeaves) return pos;
            pos = below;
        }
        return pos;
    }

    /// <summary>Beim Laden eines Chunks (<see cref="ScanChunk"/>).</summary>
    private void PantryArrived(BlockPos pos)
    {
        if (PantryRoot(pos) is not { } root) return;
        var plant = PantryIds.PlantOf(_world.GetBlock(root))!.Value;
        if (_pantryPlants.TryGetValue(root, out var known) && known.Plant == plant)
        {
            if (known.Touched) _pantryQueue.Enqueue(root);
            ShowPantry(root, known);
            return;
        }
        double mean = _climate.MeanTemperature(root.X, root.Z);
        var g = new PantryGrowth { Plant = plant, Mean = mean, Step = Bushes.StepAt(_calendar.TotalDays), State = PantryPlants.Wild(plant, _info.Seed, root, mean, _calendar.TotalDays, _calendar.DaysPerMonth) };
        _pantryPlants[root] = g;
        ShowPantry(root, g);
    }

    /// <summary>Nach jeder Blockänderung: Jemand hat eine Pflanze hingesetzt oder eine ist fort.</summary>
    private void PantryChanged(BlockPos pos, ushort id)
    {
        if (_pantryClearing) return;
        if (_pantryPlants.TryGetValue(pos, out var known))
        {
            if (PantryIds.PlantOf(id) != known.Plant) _pantryPlants.Remove(pos);
            return;
        }
        if (!PantryIds.IsPlant(id) || id == PantryIds.CocoaLeaves || PantryRoot(pos) != pos) return;
        PutPantry(pos, PantryIds.PlantOf(id)!.Value, PantryPlants.StageOf(id));
    }

    private PantryGrowth PutPantry(BlockPos root, PantryPlant plant, int stage) => _pantryPlants[root] = new PantryGrowth
    {
        Plant = plant, State = PantryPlants.Enter(plant, stage, MonthHours), Step = Bushes.StepAt(_calendar.TotalDays), Mean = _climate.MeanTemperature(root.X, root.Z), Touched = true,
    };

    /// <summary>Jede Sekunde: Ist ein neuer Schritt um, gehen alle geladenen Pflanzen weiter; unberührte in entladenen Chunks werden vergessen.</summary>
    private void TickPantryPlants()
    {
        int now = Bushes.StepAt(_calendar.TotalDays);
        if (now != _pantryStep)
        {
            _pantryStep = now;
            _pantryQueue.Clear();
            foreach (var root in _pantryPlants.Keys.OrderBy(p => (p.X, p.Z, p.Y))) _pantryQueue.Enqueue(root);
        }
        for (int n = System.Math.Min(System.Math.Max(40, _pantryQueue.Count / 10), _pantryQueue.Count); n > 0; n--)
        {
            var root = _pantryQueue.Dequeue();
            if (!_pantryPlants.TryGetValue(root, out var g)) continue;
            if (!_world.IsLoaded(root.X, root.Y, root.Z))
            {
                if (!g.Touched) _pantryPlants.Remove(root);
            }
            else if (PantryIds.PlantOf(_world.GetBlock(root)) != g.Plant) _pantryPlants.Remove(root);
            else if (!AdvancePantry(root, g, now)) _pantryQueue.Enqueue(root); // sein Raum ist noch nicht ganz geladen
        }
    }

    private bool AdvancePantry(BlockPos root, PantryGrowth g, int to)
    {
        bool built = g.Touched || _world.GetChunk(root.Chunk) is { Modified: true };
        if (built && g.Step < to && ClimateRoomAt(root).Unsure) return false;
        g.Step = System.Math.Max(g.Step, to - Bushes.EpochSteps);
        while (g.Step < to)
        {
            g.Step++;
            double time = Bushes.DaysAt(g.Step), air = _testTemperature ?? AirTemperatureForTest ?? Bushes.Temperature(g.Mean, root.Y, g.Step), temp = air;
            if (built)
            {
                temp = PlantTemperature(root, air, past: _calendar.TotalDays - time > ClimatePastDays);
                g.Touched |= temp != air;
            }
            StepPantry(root, g, temp, Farming.StepHours);
        }
        ShowPantry(root, g);
        return true;
    }

    private void StepPantry(BlockPos root, PantryGrowth g, double temperature, double hours)
    {
        int before = g.State.Stage;
        g.State = PantryPlants.Step(g.Plant, g.State, temperature, hours, MonthHours);
        if (g.Plant != PantryPlant.Cocoa || before >= PantryPlants.Empty || g.State.Stage < PantryPlants.Empty) return;
        // aus dem Setzling wird ein Baum: Er braucht Platz nach oben, sonst wartet er
        for (int up = 1; up < PantryPlants.CocoaTrunks; up++)
            if (!Free(root.Offset(0, up, 0))) { g.State = new PlantState(before, 0); return; }
        foreach (var leaf in PantryPlants.Crown(root, _info.Seed))
            if (_world.GetBlock(leaf) == BlockIds.Air && WorldConstants.IsInsideHeight(leaf.Y)) SetSteel(leaf, PantryIds.CocoaLeaves);
    }

    private bool Free(BlockPos p) => WorldConstants.IsInsideHeight(p.Y) && _world.GetBlock(p) is var id && (id == BlockIds.Air || BlockRegistry.Get(id).Replaceable && !BlockRegistry.IsLiquid(id));

    /// <summary>Stellt die Blöcke auf den Stand. Der Chunk gilt dadurch nicht als verändert, der Stand steht ja hier.</summary>
    private void ShowPantry(BlockPos root, PantryGrowth g)
    {
        for (int up = 0; up < PantryPlants.Tallest(g.Plant); up++)
        {
            var p = root.Offset(0, up, 0);
            if (!WorldConstants.IsInsideHeight(p.Y) || _world.GetChunk(p.Chunk) is not { } chunk) return;
            ushort want = PantryPlants.BlockAt(g.Plant, g.State, up), is_ = _world.GetBlock(p);
            bool own = PantryIds.PlantOf(is_) == g.Plant && is_ != PantryIds.CocoaLeaves;
            if (want == is_ || want == 0 && !own) continue;
            if (!own && is_ != PantryIds.CocoaLeaves && !Free(p)) return; // darüber ist zugebaut
            _world.SetBySeason(chunk, p.X, p.Y, p.Z, want);
            if (_catchingUp) _lateBlocks.Add(p);
            else SendBlock(p, want);
        }
    }

    // ---------------- Pflanzen und ernten ----------------

    private bool PlantPantry(PlayerSession s, BlockPos ground, PantryPlant plant)
    {
        var above = ground.Offset(0, 1, 0);
        if (!Free(above)) return true;
        s.Inventory.TakeOne(s.Inventory.Selected);
        SetPlant(above, plant switch { PantryPlant.Coffee => PantryIds.Coffee, PantryPlant.Cane => PantryIds.Cane, _ => PantryIds.Cocoa });
        PutPantry(above, plant, 0);
        EmitPlaced(above, BlockIds.Dirt);
        SendInventory(s);
        if (PlantTemperature(above, AirTemperature(above.X, above.Y, above.Z)) < PantryPlants.GrowsFrom(plant)) Reply(s, $"Hier ist es gerade zu kalt: {PantryPlants.NameOf(plant)} wächst erst ab {PantryPlants.GrowsFrom(plant):0} °C.");
        return true;
    }

    private bool HarvestPantry(PlayerSession s, BlockPos pos, ushort block)
    {
        if (PantryRoot(pos) is not { } root || !_pantryPlants.TryGetValue(root, out var g)) return true;
        ushort item;
        double yield;
        switch (g.Plant)
        {
            case PantryPlant.Coffee:
                (item, yield) = (PantryIds.Cherries, PantryPlants.CherriesPerBush * PollinatedYield(root));
                g.State = PantryPlants.Enter(g.Plant, PantryPlants.Empty, MonthHours);
                break;
            case PantryPlant.Cane:
                (item, yield) = (PantryIds.CaneStalk, StalksIn(g.State.Stage));
                g.State = PantryPlants.Enter(g.Plant, PantryPlants.CaneStubble, MonthHours);
                break;
            default:
                (item, yield) = (PantryIds.Pod, PantryPlants.PodsPerTrunk * PollinatedYield(root));
                g.State = g.State with { Picked = g.State.Picked | 1 << pos.Y - root.Y };
                if (g.State.Picked == (1 << PantryPlants.PodTrunks) - 1) g.State = PantryPlants.Enter(g.Plant, PantryPlants.Empty, MonthHours);
                break;
        }
        g.Touched = true;
        ShowPantry(root, g);
        EmitSound(g.Plant == PantryPlant.Cane ? Sound.BreakLeaves : Sound.Pluck, pos.Center, 1, g.Plant == PantryPlant.Cocoa ? 0.75f : 1);
        s.Record.Harvested++;
        if (BlockDrops.Amount(_rng, yield) is var n and > 0) GiveOrDrop(s, item, n, pos.Center);
        return true;
    }

    private static double StalksIn(int stage) => stage switch { PantryPlants.CaneRipe => PantryPlants.StalksRipe, 2 or 3 => PantryPlants.StalksGreen, _ => 0 };

    /// <summary>
    /// Ein Stück der Pflanze ist abgeschlagen: Vom Rohr fällt alles, was schon Halm war, und steht der unterste Block noch, treibt die Stoppel neu. Der Kakaobaum fällt
    /// ganz, mit Früchten und Laub.
    /// </summary>
    private void RemovePantryPlant(BlockPos pos, ushort removed)
    {
        if (_pantryClearing || removed == PantryIds.CocoaLeaves) return;
        var plant = PantryIds.PlantOf(removed)!.Value;
        var root = pos;
        while (PantryIds.PlantOf(_world.GetBlock(root.Offset(0, -1, 0))) == plant && _world.GetBlock(root.Offset(0, -1, 0)) != PantryIds.CocoaLeaves) root = root.Offset(0, -1, 0);
        bool rooted = root != pos;
        var state = _pantryPlants.TryGetValue(root, out var g) ? g.State : PantryPlants.Enter(plant, PantryPlants.StageOf(removed), MonthHours);
        void Drop(ushort id, double amount) { if (BlockDrops.Amount(_rng, amount) is var n and > 0) DropFromBlock(pos, new ItemStack(id, n)); }
        _pantryClearing = true;
        try
        {
            for (int up = plant == PantryPlant.Cane && rooted ? 1 : 0; up < PantryPlants.Tallest(plant); up++)
                if (root.Offset(0, up, 0) is var p && _world.GetBlock(p) is var id && PantryIds.PlantOf(id) == plant && id != PantryIds.CocoaLeaves) SetSteel(p, BlockIds.Air);
            if (plant == PantryPlant.Cocoa && state.Stage >= PantryPlants.Empty)
                foreach (var leaf in PantryPlants.Crown(root, _info.Seed))
                    if (_world.GetBlock(leaf) == PantryIds.CocoaLeaves) SetSteel(leaf, BlockIds.Air);
        }
        finally { _pantryClearing = false; }
        switch (plant)
        {
            case PantryPlant.Cane:
                Drop(PantryIds.CaneStalk, System.Math.Max(state.Stage == 0 || rooted ? 0 : 1, StalksIn(state.Stage)));
                break;
            case PantryPlant.Coffee:
                if (state.Stage == PantryPlants.Ripe) Drop(PantryIds.Cherries, PantryPlants.CherriesPerBush * 0.6);
                if (state.Stage >= PantryPlants.Empty) Drop(ItemIds.Stick, 1);
                break;
            default:
                if (state.Stage < PantryPlants.Empty) break;
                Drop(ItemIds.Firewood, PantryPlants.CocoaTrunks);
                if (state.Stage == PantryPlants.Ripe) Drop(PantryIds.Pod, PantryPlants.PodsPerTrunk * (PantryPlants.PodTrunks - System.Numerics.BitOperations.PopCount((uint)state.Picked)) * 0.6);
                break;
        }
        if (plant == PantryPlant.Cane && rooted)
        {
            var left = PutPantry(root, plant, PantryPlants.CaneStubble);
            ShowPantry(root, left);
        }
        else _pantryPlants.Remove(root);
    }

    // ---------------- Speichern ----------------

    internal JsonNode? SavePantry()
    {
        var rows = new JsonArray();
        foreach (var (p, g) in _pantryPlants.Where(x => x.Value.Touched).OrderBy(x => (x.Key.X, x.Key.Z, x.Key.Y)))
            rows.Add((JsonNode)new JsonArray(p.X, p.Y, p.Z, (int)g.Plant, g.State.Stage, System.Math.Round(g.State.Left, 3), g.State.Picked, g.Step));
        return rows.Count == 0 ? null : new JsonObject { ["plants"] = rows };
    }

    internal void LoadPantry(JsonElement data)
    {
        if (!data.TryGetProperty("plants", out var rows)) return;
        foreach (var r in rows.EnumerateArray())
        {
            int plant = r[3].GetInt32();
            if (plant is < 0 or > (int)PantryPlant.Cocoa) continue;
            int x = r[0].GetInt32(), z = r[2].GetInt32();
            _pantryPlants[new BlockPos(x, r[1].GetInt32(), z)] = new PantryGrowth
            {
                Plant = (PantryPlant)plant, State = new PlantState(System.Math.Clamp(r[4].GetInt32(), 0, 5), r[5].GetDouble(), r[6].GetInt32()), Step = r[7].GetInt32(), Mean = _climate.MeanTemperature(x, z), Touched = true,
            };
        }
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Stand der Pflanze, zu der dieser Block gehört.</summary>
    public (PantryPlant Plant, PlantState State, bool Touched)? PantryPlantForTest(BlockPos pos)
    {
        (PantryPlant, PlantState, bool)? found = null;
        RunOnTick(() => found = PantryRoot(pos) is { } root && _pantryPlants.TryGetValue(root, out var g) ? (g.Plant, g.State, g.Touched) : null);
        return found;
    }

    /// <summary>Für Tests und den Probelauf: eine Pflanze dieser Stufe auf den Boden darunter setzen, samt Stamm und Krone.</summary>
    public void SetPantryPlantForTest(BlockPos root, PantryPlant plant, int stage) => RunOnTick(() =>
    {
        SetSteel(root, PantryPlants.BlockAt(plant, new PlantState(stage, 0), 0));
        var g = PutPantry(root, plant, stage);
        if (plant == PantryPlant.Cocoa && stage >= PantryPlants.Empty)
            foreach (var leaf in PantryPlants.Crown(root, _info.Seed))
                if (_world.GetBlock(leaf) == BlockIds.Air) SetSteel(leaf, PantryIds.CocoaLeaves);
        ShowPantry(root, g);
    });

    /// <summary>Für Tests: so viele Spielstunden bei dieser Temperatur.</summary>
    public void AdvancePantryPlantForTest(BlockPos root, double hours, double temperature) => RunOnTick(() =>
    {
        if (!_pantryPlants.TryGetValue(root, out var g)) return;
        g.Touched = true;
        for (double done = 0; done < hours - 1e-9; done += Farming.StepHours) StepPantry(root, g, temperature, Farming.StepHours);
        ShowPantry(root, g);
    });
}
