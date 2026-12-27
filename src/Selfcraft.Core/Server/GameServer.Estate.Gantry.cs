using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Hof von allein“: das Ernte-Portal. Der Kernblock (Schaltkasten auf der Schiene) hält Strom und Vorrat, das Portal ist
/// eine Stellung (<see cref="GantryPose"/>), die der Server hier fortschreibt. Es fährt Reihe für Reihe, erntet Reifes, sät dieselbe Sorte nach
/// und düngt; was es geerntet hat, bringt es an ein Ende der Schienen. Gespeichert in gantries.json.
/// </summary>
public sealed partial class GameServer
{
    private enum GantryTask : byte { None, Tend, Unload }

    private sealed class Gantry(BlockPos core)
    {
        public readonly BlockPos Core = core;
        public GantryPose Pose, Target;

        /// <summary>Fahrtrichtung, in der es die Reihen abfährt (1 oder −1).</summary>
        public int Dir = 1;
        public GantryTask Task;
        public int Row, Column;
        public BlockPos Store;

        /// <summary>So lange arbeitet es schon an dieser Stelle (Sekunden).</summary>
        public double Wait;

        public GantryField? Field;
        public GantryFault Fault;

        /// <summary>Breite, mit der es gezeichnet wird; 0, solange es keine zweite Schiene hat.</summary>
        public int Width;

        /// <summary>Hat es bei der letzten Zuteilung den Strom zum Fahren bekommen?</summary>
        public bool Granted;

        /// <summary>Woran es zuletzt lag: Reifes passt nicht mehr in die Erntefelder, oder dieses Saatgut fehlt (0: keins).</summary>
        public bool Full;
        public ushort Lacks;

        /// <summary>Was auf welchem Feld wuchs (Stelle der Pflanze, Saatgut): Danach sät es nach, auch wenn das Saatgut erst später kommt.</summary>
        public readonly Dictionary<BlockPos, ushort> Crops = new();

        /// <summary>Abladestellen, die gerade nichts nahmen, bis zu diesem Takt.</summary>
        public readonly Dictionary<BlockPos, long> Refused = new();

        public GantryMsg? Sent;
        public long SentAt;

        public bool Busy => Task != GantryTask.None || Pose != Target;
    }

    private readonly Dictionary<BlockPos, Gantry> _gantries = new();

    /// <summary>Spieler, die schon alle Portale kennen.</summary>
    private readonly HashSet<PlayerSession> _gantryWatchers = new();

    /// <summary>So lange braucht der Greifer am Boden, und so oft gibt das Portal beim Abladen einen Stapel ab (Sekunden).</summary>
    private const double GripSeconds = 0.35, UnloadSeconds = 0.3;

    /// <summary>Nach so vielen Sekunden versucht es eine volle Abladestelle wieder.</summary>
    private const int StoreRetrySeconds = 10;

    /// <summary>So oft gehen die Stellungen fahrender Portale an die Spiele (Sekunden); dazwischen rechnen sie selbst.</summary>
    private const int GantrySyncSeconds = 2;

    /// <summary>So weit um eine verwelkte Kürbispflanze wartet es, bis keine Ranke mehr grünt (Felder).</summary>
    private const int VineReach = 4;

    private Gantry GantryAt(BlockPos core)
    {
        if (!_gantries.TryGetValue(core, out var g)) _gantries[core] = g = new Gantry(core);
        return g;
    }

    private void ForgetGantry(BlockPos core)
    {
        if (_gantries.Remove(core, out var g) && g.Sent is { Width: > 0 }) AnnounceGantry(new GantryMsg(core, 0, 0, default, default, false));
    }

    // ---------------- Schienen und Setzen ----------------

    /// <summary>Achse der Schiene, an deren Ende diese Stelle liegt, −1 ohne eine.</summary>
    private int RailBeside(BlockPos p)
    {
        for (int f = 0; f < 4; f++)
            if (Estate.RailAxis(_world.GetBlock(Step(p, f))) == 1 - (f & 1)) return 1 - (f & 1);
        return -1;
    }

    /// <summary>Kennung des Ernte-Portals auf einer Schiene dieser Achse, null mit der Absage.</summary>
    private ushort? GantryPlace(BlockPos pos, int axis, int look, out string refusal)
    {
        refusal = "Ernte-Portal: gehört auf eine Feldschiene.";
        if (axis < 0) return null;
        int facing = Estate.GantryFacingFor(_world, pos, axis, look);
        refusal = "Ernte-Portal: auf diesen Schienen steht schon eines.";
        return Estate.Occupied(_world, pos, facing) ? null : Facings.Make(BlockIds.FieldGantry, facing);
    }

    /// <summary>Prellböcke an den Nachbarn neu setzen, nachdem hier eine Schiene dazukam oder wegfiel.</summary>
    private void JoinRails(BlockPos pos)
    {
        for (int f = 0; f < 4; f++)
        {
            var p = Step(pos, f);
            ushort id = _world.GetBlock(p);
            if (Estate.IsRail(id) && Estate.Rail(_world, p, Estate.RailAxis(id)) is var now && now != id) SetPlant(p, now);
        }
    }

    // ---------------- Takt ----------------

    private void TickGantries()
    {
        if (_gantries.Count == 0) return;
        foreach (var g in _gantries.Values.ToList()) TickGantry(g);
        if (_catchingUp || _tickCount % TicksPerSecond != 0) return;
        _gantryWatchers.RemoveWhere(s => !_players.ContainsValue(s));
        foreach (var s in _players.Values)
            if (_gantryWatchers.Add(s))
                foreach (var g in _gantries.Values)
                    if (g.Sent is { Width: > 0 }) s.Conn.Send(GantryState(g));
    }

    private void TickGantry(Gantry g)
    {
        if (!Loaded(g.Core)) return;
        ushort id = _world.GetBlock(g.Core);
        if (!Estate.IsGantry(id))
        {
            ForgetGantry(g.Core);
            return;
        }
        bool look = _workTick % TicksPerSecond == 0;
        if (look || g.Field is null && g.Fault == GantryFault.None) FindField(g, Modern.FacingOf(id));
        if (g.Field is { } f)
        {
            if (g.Task == GantryTask.None && look) ChooseTask(g, f);
            if (g.Granted && g.Busy) RunGantry(g, f, 1.0 / TicksPerSecond);
        }
        if (_catchingUp || _timeRate > 1 && _tickCount - g.SentAt < TicksPerSecond) return; // im Zeitraffer genügt eine Meldung je Sekunde
        var now = GantryState(g);
        // Ein neues Ziel oder ein Halt geht sofort hinaus, die Stellung unterwegs nur ab und zu
        if (g.Sent is { } sent && now with { Pose = sent.Pose } == sent && !(now.Moving && _tickCount - g.SentAt >= GantrySyncSeconds * TicksPerSecond)) return;
        if (g.Sent is null && g.Width == 0) return;
        g.Sent = now;
        g.SentAt = _tickCount;
        AnnounceGantry(now);
    }

    private GantryMsg GantryState(Gantry g) =>
        new(g.Core, (byte)Modern.FacingOf(_world.GetBlock(g.Core)), (byte)g.Width, g.Pose, g.Target, g.Granted && g.Pose != g.Target);

    private void AnnounceGantry(GantryMsg msg)
    {
        foreach (var s in _players.Values) s.Conn.Send(msg);
    }

    /// <summary>Schienen nachsehen (sie wachsen, werden abgebaut oder zugestellt).</summary>
    private void FindField(Gantry g, int facing)
    {
        if (g.Width > 0 && !Loaded(Estate.At(g.Core, facing, 0, g.Width)))
        {
            // Die Schiene gegenüber ist nur gerade nicht geladen: Es wartet dort, wo es steht
            (g.Field, g.Fault) = (null, GantryFault.None);
            StopGantry(g);
            return;
        }
        g.Field = Estate.FieldAt(_world, g.Core, facing, out g.Fault);
        if (g.Field is { } f)
        {
            if (g.Width == 0) g.Target = g.Pose = default;
            else if (g.Width != f.Width || g.Task != GantryTask.None && (g.Row < f.First || g.Row > f.Last)) StopGantry(g);
            g.Width = f.Width;
            return;
        }
        StopGantry(g);
        if (g.Fault == GantryFault.NoFarRail) g.Width = 0;
    }

    /// <summary>Aufhören und den Arm heben. Steht es außerhalb der Schienen (ein Stück fehlt), fährt es beim nächsten Auftrag zurück.</summary>
    private static void StopGantry(Gantry g)
    {
        g.Task = GantryTask.None;
        g.Wait = 0;
        g.Target = g.Pose with { Arm = 0 };
    }

    private void RunGantry(Gantry g, GantryField f, double dt)
    {
        g.Pose = Estate.Step(g.Pose, g.Target, dt);
        if (g.Pose != g.Target || g.Task == GantryTask.None) return;
        g.Wait += dt;
        if (g.Wait < (g.Task == GantryTask.Tend ? GripSeconds : UnloadSeconds)) return;
        g.Wait = 0;
        if (g.Task == GantryTask.Unload && UnloadOne(g)) return; // noch ein Stapel
        if (g.Task == GantryTask.Tend) Tend(g, f.At(g.Row, g.Column));
        ChooseTask(g, f);
    }

    /// <summary>
    /// Was als Nächstes dran ist: in der Reihe, über der es steht, das nächste Feld, dann die folgenden Reihen in Fahrtrichtung, dann zurück.
    /// Passt Reifes nicht mehr hinein, wird erst abgeladen, sonst wenn nichts mehr zu tun ist.
    /// </summary>
    private void ChooseTask(Gantry g, GantryField f)
    {
        g.Full = false;
        g.Lacks = 0;
        int at = System.Math.Clamp((int)System.Math.Round(g.Pose.Along), f.First, f.Last), dir = g.Dir;
        (int Row, int Column)? next = null;
        for (int i = 0; i < 2 && next is null; i++, dir = -dir)
            for (int row = i == 0 ? at : at + dir; row >= f.First && row <= f.Last && next is null; row += dir)
            {
                double best = double.MaxValue;
                for (int column = 0; column < f.Width; column++)
                    if (System.Math.Abs(column - g.Pose.Across) is var way && way < best && GantryNeeds(g, f.At(row, column))) (best, next) = (way, (row, column));
                if (next is not null) g.Dir = dir;
            }
        if ((next is null || g.Full) && HasHarvest(g) && StoreFor(g, f) is { } store)
        {
            (g.Task, g.Store, g.Row, g.Column) = (GantryTask.Unload, store.Pos, store.Row, store.Column);
            g.Target = new GantryPose(store.Row, System.Math.Clamp(store.Column, 0, f.Width - 1), 0);
            return;
        }
        if (next is not { } cell)
        {
            StopGantry(g);
            return;
        }
        (g.Task, g.Row, g.Column) = (GantryTask.Tend, cell.Row, cell.Column);
        g.Target = new GantryPose(cell.Row, cell.Column, 1);
    }

    // ---------------- Ernten, säen, düngen ----------------

    /// <summary>Gibt es an dieser Stelle (Höhe der Pflanzen) etwas zu tun? Merkt sich nebenbei, was dort wächst.</summary>
    private bool GantryNeeds(Gantry g, BlockPos p)
    {
        if (!Loaded(p) || ContainerAt(g.Core) is not { } c) return false;
        ushort plant = _world.GetBlock(p);
        if (plant == Pumpkins.FruitRipe) return GantryFits(g, c, [plant]);
        var ground = p.Offset(0, -1, 0);
        ushort soil = _world.GetBlock(ground);
        if (!Soil.IsFarmland(soil))
        {
            g.Crops.Remove(p);
            return false;
        }
        if (Farming.CropOf(plant) is { } crop)
        {
            g.Crops[p] = crop.Seed;
            if (plant != crop.RipeStage) return FertilizerFor(c, ground, soil, crop) >= 0;
            return crop == Farming.Pumpkin ? !VinesGrow(p) : GantryFits(g, c, Estate.Yields(crop));
        }
        return Farming.PlantedBy(g.Crops.GetValueOrDefault(p)) is { } want && plant is BlockIds.Air or BlockIds.DeadCrop or BlockIds.TallGrass && SeedFor(g, c, p, want) >= 0;
    }

    private static bool GantryFits(Gantry g, BlockContainer c, ushort[] yields)
    {
        if (Estate.FitsHarvest(c.Slots, yields)) return true;
        g.Full = true;
        return false;
    }

    /// <summary>Treibt um eine verwelkte Kürbispflanze noch eine Ranke? Mit der Pflanze stürbe sie ab.</summary>
    private bool VinesGrow(BlockPos plant)
    {
        for (int dz = -VineReach; dz <= VineReach; dz++)
            for (int dx = -VineReach; dx <= VineReach; dx++)
                if (_world.GetBlock(plant.Offset(dx, 0, dz)) is var id && Pumpkins.IsVine(id) && id != Pumpkins.VineWithered) return true;
        return false;
    }

    /// <summary>Feld mit dem Saatgut dieser Pflanze, −1, wenn es fehlt oder sie bei diesem Wetter nur Schaden nähme.</summary>
    private int SeedFor(Gantry g, BlockContainer c, BlockPos p, CropDef crop)
    {
        for (int i = 0; i < Estate.SeedSlots; i++)
            if (!c.Slots[i].IsEmpty && c.Slots[i].Id == crop.Seed)
                return !_info.Settings.SeasonalWeather() || PlantTemperature(p) is var t && Farming.CanGrow(crop, t) && !Farming.Damaging(crop, t) ? i : -1;
        g.Lacks = crop.Seed;
        return -1;
    }

    /// <summary>Feld mit einem Mittel, das dieser Acker gerade braucht, −1 ohne eins.</summary>
    private int FertilizerFor(BlockContainer c, BlockPos ground, ushort soil, CropDef crop)
    {
        SoilState? st = null;
        for (int i = Estate.SeedSlots; i < Estate.HarvestFrom; i++)
        {
            if (c.Slots[i].IsEmpty) continue;
            st ??= SoilStateAt(ground, soil);
            if (Estate.Needs(st.Values, st.Pending, crop.Main, c.Slots[i].Id)) return i;
        }
        return -1;
    }

    /// <summary>Der Greifer ist unten: ernten, dieselbe Sorte nachsäen, düngen. Alles wie von Hand mit gewöhnlichem Werkzeug.</summary>
    private void Tend(Gantry g, BlockPos p)
    {
        if (!GantryNeeds(g, p) || ContainerAt(g.Core) is not { } c) return; // unterwegs war jemand schneller
        ushort plant = _world.GetBlock(p);
        var ground = p.Offset(0, -1, 0);
        var crop = Farming.CropOf(plant);
        if (plant == Pumpkins.FruitRipe || crop is not null && plant == crop.RipeStage)
        {
            SetPlant(p, BlockIds.Air);
            foreach (var drop in RollHarvest(p, plant, null))
                if (Estate.Stow(c.Slots, drop) is { IsEmpty: false } rest) DropFromBlock(p, rest);
            EmitSound(Sounds.Break(Sounds.Ground(plant)), p.Center, 0.8f);
            plant = BlockIds.Air;
        }
        ushort soil = _world.GetBlock(ground);
        if (!Soil.IsFarmland(soil))
        {
            UpdateViewers(c);
            return;
        }
        if (plant is BlockIds.Air or BlockIds.DeadCrop or BlockIds.TallGrass && Farming.PlantedBy(g.Crops.GetValueOrDefault(p)) is { } want
            && SeedFor(g, c, p, want) is var seed and >= 0)
        {
            c.Slots[seed] = c.Slots[seed].WithCount(c.Slots[seed].Count - 1);
            SetPlant(p, want.FirstStage);
            SoilSown(ground);
            EmitSound(Sound.StepDirt, p.Center, 0.8f);
        }
        if (Farming.CropOf(_world.GetBlock(p)) is { } grows)
            while (FertilizerFor(c, ground, soil, grows) is var bag and >= 0) // endet: Jede Gabe füllt den Vorrat auf
            {
                var st = SoilStateAt(ground, soil);
                st.Pending = Nutrients.Apply(st.Pending, c.Slots[bag].Id) ?? st.Pending;
                if (c.Slots[bag].Id == ItemIds.Potash) st.PotashUsed = true;
                c.Slots[bag] = c.Slots[bag].WithCount(c.Slots[bag].Count - 1);
            }
        UpdateViewers(c);
    }

    // ---------------- Abladen ----------------

    private bool HasHarvest(Gantry g) => ContainerAt(g.Core) is { } c && c.Slots.Skip(Estate.HarvestFrom).Any(s => !s.IsEmpty);

    /// <summary>Die nächste Stelle hinter einem Schienenende, die etwas annimmt: Lagerzugang, Förderband, Rutsche oder ein Behälter.</summary>
    private (BlockPos Pos, int Row, int Column)? StoreFor(Gantry g, GantryField f)
    {
        (BlockPos Pos, int Row, int Column)? best = null;
        foreach (var s in f.Stores())
        {
            if (!Loaded(s.Pos) || g.Refused.GetValueOrDefault(s.Pos) > _workTick) continue;
            ushort id = _world.GetBlock(s.Pos);
            if (StorageParts.Base(id) != BlockIds.StoragePort && !Belt.IsLane(id) && !Chutes.Is(id) && ContainerRules.KindOf(id) is ContainerKind.None or ContainerKind.Gantry) continue;
            if (best is null || System.Math.Abs(s.Row - g.Pose.Along) < System.Math.Abs(best.Value.Row - g.Pose.Along)) best = s;
        }
        return best;
    }

    /// <summary>Einen Stapel der Ernte abgeben; false, wenn nichts mehr da ist oder die Stelle nichts mehr nimmt.</summary>
    private bool UnloadOne(Gantry g)
    {
        if (ContainerAt(g.Core) is not { } c) return false;
        bool any = false;
        for (int i = Estate.HarvestFrom; i < Estate.GantrySlots; i++)
        {
            var stack = c.Slots[i];
            if (stack.IsEmpty) continue;
            any = true;
            // Erst herausnehmen, dann abgeben (wie MoveOne)
            c.Slots[i] = ItemStack.Empty;
            c.Slots[i] = Deliver(g.Store, stack, intoAir: false);
            if (c.Slots[i].Count == stack.Count) continue;
            UpdateViewers(c);
            return true;
        }
        if (any) g.Refused[g.Store] = _workTick + StoreRetrySeconds * TicksPerSecond;
        return false;
    }

    // ---------------- Fenster, Spielstand, Tests ----------------

    private string GantryText(Gantry g)
    {
        if (g.Field is not { } f) return Estate.FaultText(g.Fault);
        string state = g.Task switch
        {
            GantryTask.Tend => "Arbeitet",
            GantryTask.Unload => "Lädt ab",
            _ => g.Full ? "Ernte voll" : g.Lacks != 0 ? $"Kein Saatgut für {Farming.PlantedBy(g.Lacks)!.Name}" : "Bereit",
        };
        return $"{f.Width} × {f.Rows} Felder{(f.Obstructed ? ", dahinter steht etwas im Weg" : "")}\n{state}";
    }

    private SavedGantries SaveGantries() => new()
    {
        Gantries = _gantries.Values.Select(g => new SavedGantries.Gantry
        {
            X = g.Core.X, Y = g.Core.Y, Z = g.Core.Z, Along = g.Pose.Along, Across = g.Pose.Across, Arm = g.Pose.Arm, Dir = g.Dir, Width = g.Width,
            Crops = g.Crops.Select(k => new[] { k.Key.X, k.Key.Y, k.Key.Z, k.Value }).ToList(),
        }).ToList(),
    };

    private void LoadGantries(WorldStorage storage)
    {
        foreach (var s in storage.LoadGantries().Gantries)
        {
            var g = new Gantry(new BlockPos(s.X, s.Y, s.Z)) { Pose = new GantryPose(s.Along, s.Across, System.Math.Clamp(s.Arm, 0, 1)), Dir = s.Dir < 0 ? -1 : 1, Width = s.Width };
            g.Target = g.Pose with { Arm = 0 };
            foreach (int[] crop in s.Crops)
                if (crop.Length == 4 && Farming.PlantedBy((ushort)crop[3]) is { } known) g.Crops[new BlockPos(crop[0], crop[1], crop[2])] = known.Seed;
            _gantries[g.Core] = g;
        }
    }

    /// <summary>Für Tests: Die Schiene gegenüber liegt in einem anderen Chunk, und der ist einen Augenblick nicht geladen. Null, wenn beide im selben liegen.</summary>
    public (GantryPose Before, GantryPose After)? GantryAtTheEdgeForTest(BlockPos core)
    {
        (GantryPose, GantryPose)? result = null;
        RunOnTick(() =>
        {
            if (!_gantries.TryGetValue(core, out var g) || g.Field is null) return;
            int facing = Modern.FacingOf(_world.GetBlock(core));
            var far = Estate.At(core, facing, 0, g.Width).Chunk;
            if (far == core.Chunk || _world.GetChunk(far) is not { } chunk) return;
            var before = g.Pose;
            _world.RemoveChunk(far);
            FindField(g, facing);
            _world.PutChunk(chunk);
            FindField(g, facing);
            result = (before, g.Pose);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Stellung, Feld und Zustand des Portals an diesem Schaltkasten.</summary>
    public (GantryPose Pose, GantryField? Field, string Text)? GantryForTest(BlockPos core)
    {
        (GantryPose, GantryField?, string)? result = null;
        RunOnTick(() => { if (_gantries.TryGetValue(core, out var g)) result = (g.Pose, g.Field, GantryText(g)); });
        return result;
    }
}
