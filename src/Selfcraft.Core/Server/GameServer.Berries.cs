using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Beerensträucher (<see cref="BerryBushes"/>): Jahreslauf, Ernte, Stecklinge und Dünger. Ein unberührter wilder Strauch wird beim Laden aus Stelle und Zeit gerechnet
/// (<see cref="BushClock"/>) und danach wieder vergessen. Gemerkt und gespeichert (berrybushes.json) wird nur, an wem jemand etwas getan hat: gepflückt, geschnitten,
/// gepflanzt, gefressen oder in ein Gewächshaus gestellt. War dort lange niemand, holt der Server die verpassten Schritte nach.
/// </summary>
public sealed partial class GameServer
{
    private sealed class BerryBush
    {
        public required BerryKind Kind { get; init; }
        public BushState State;

        /// <summary>Der letzte gerechnete Schritt (<see cref="BushClock.StepAt"/>).</summary>
        public int Step;

        /// <summary>Jahresmittel der Stelle in °C.</summary>
        public double Mean;

        /// <summary>Sein Stand folgt nicht mehr aus Stelle und Zeit und wird gespeichert.</summary>
        public bool Touched;

        /// <summary>Gepflanzt: Er lebt vom Boden unter ihm. Seit wann (Spieltage).</summary>
        public bool Planted;
        public double PlantedAt;

        /// <summary>Ab dann (Spieltage) kann man wieder einen Steckling schneiden.</summary>
        public double CutFrom;
    }

    /// <summary>Alle Sträucher in geladenen Chunks und die berührten überall.</summary>
    private readonly Dictionary<BlockPos, BerryBush> _bushes = new();

    private BushClock? _bushClock;
    private WorldSettings? _bushClockFor;
    private int _bushStep = int.MinValue;

    /// <summary>
    /// Wer noch auf den neuen Schritt wartet, nach Chunks geordnet. Bei einem Kälteeinbruch schalten alle im selben Schritt um; verteilt über einige Sekunden bekommt der
    /// Spieler die Änderungen nach und nach.
    /// </summary>
    private readonly Queue<BlockPos> _bushQueue = new();

    /// <summary>In so vielen Takten zu einer Sekunde kommt die Schlange durch, mindestens so viele Sträucher je Takt.</summary>
    private const int BushTurns = 20, BushesPerTurn = 16;
    private int _bushTurn;

    /// <summary>Der Strauch, der zuletzt verschwand: Was er fallen lässt, hängt an seinen Eigenschaften.</summary>
    private (BlockPos Pos, BerryBush Bush)? _bushGone;

    private BushClock Bushes
    {
        get
        {
            if (_bushClock is null || !ReferenceEquals(_bushClockFor, _info.Settings))
                (_bushClock, _bushClockFor) = (new BushClock(_calendar, _info.Settings, _info.Seed), _info.Settings);
            return _bushClock;
        }
    }

    // ---------------- Kommen und Gehen ----------------

    /// <summary>Beim Laden eines Chunks (<see cref="ScanChunk"/>): Der Strauch bekommt den Stand von heute, bevor ihn jemand sieht.</summary>
    private void BushArrived(Chunk chunk, BlockPos pos, ushort id)
    {
        var kind = BerryBushes.KindOf(id)!;
        if (_bushes.TryGetValue(pos, out var known) && known.Touched && known.Kind == kind)
        {
            _bushQueue.Enqueue(pos); // holt gleich nach, was er verpasst hat
            return;
        }
        int now = Bushes.StepAt(_calendar.TotalDays);
        double mean = _climate.MeanTemperature(pos.X, pos.Z);
        var bush = new BerryBush { Kind = kind, Mean = mean, Step = now, State = Bushes.WildAt(kind, pos, mean, now) };
        _bushes[pos] = bush;
        ushort block = BerryBushes.BlockOf(kind, bush.State.Stage, bush.State.Health);
        if (block != id) _world.SetBySeason(chunk, pos.X, pos.Y, pos.Z, block);
    }

    /// <summary>Nach jeder Blockänderung (aus <see cref="BroadcastBlock"/>): Ein Strauch ist weg oder jemand hat einen hingesetzt.</summary>
    private void BushChanged(BlockPos pos, ushort id)
    {
        if (BerryBushes.KindOf(id) is not { } kind)
        {
            if (_bushes.Remove(pos, out var gone)) _bushGone = (pos, gone);
            return;
        }
        if (_bushes.TryGetValue(pos, out var known) && BerryBushes.BlockOf(known.Kind, known.State.Stage, known.State.Health) == id) return;
        var (_, stage, health) = BerryBushes.Read(id);
        PutBush(pos, kind, stage, health, BushTraits.None);
    }

    /// <summary>Merkt sich einen gepflanzten Strauch oder Steckling.</summary>
    private BerryBush PutBush(BlockPos pos, BerryKind kind, BushStage stage, BushHealth health, BushTraits traits)
    {
        var state = new BushState(BushStage.Empty, 0, health, traits, _rng.Next(1 << 20));
        BerryBushes.Enter(ref state, stage, _info.Seed, pos, Bushes.MonthHours);
        return _bushes[pos] = new BerryBush
        {
            Kind = kind, State = state, Step = Bushes.StepAt(_calendar.TotalDays), Mean = _climate.MeanTemperature(pos.X, pos.Z),
            Touched = true, Planted = true, PlantedAt = _calendar.TotalDays,
        };
    }

    // ---------------- Jahreslauf ----------------

    /// <summary>Jede Sekunde: Ist ein neuer Schritt um, gehen alle geladenen Sträucher nach und nach weiter; unberührte in entladenen Chunks werden vergessen.</summary>
    private void TickBushes()
    {
        int now = Bushes.StepAt(_calendar.TotalDays);
        if (now != _bushStep)
        {
            _bushStep = now;
            _bushQueue.Clear();
            foreach (var pos in _bushes.Keys.OrderBy(p => (p.Chunk.X, p.Chunk.Z, p.Chunk.Y))) _bushQueue.Enqueue(pos);
            _bushTurn = System.Math.Max(BushesPerTurn, _bushQueue.Count / BushTurns + 1);
        }
        for (int n = System.Math.Min(System.Math.Max(_bushTurn, BushesPerTurn), _bushQueue.Count); n > 0; n--)
        {
            var pos = _bushQueue.Dequeue();
            if (!_bushes.TryGetValue(pos, out var bush)) continue;
            if (!_world.IsLoaded(pos.X, pos.Y, pos.Z))
            {
                if (!bush.Touched) _bushes.Remove(pos);
            }
            else if (BerryBushes.KindOf(_world.GetBlock(pos)) != bush.Kind) _bushes.Remove(pos); // die Welt weiß es besser
            else if (!AdvanceBush(pos, bush, now)) _bushQueue.Enqueue(pos); // sein Raum ist noch nicht ganz geladen
        }
    }

    /// <summary>Rechnet die Schritte bis <paramref name="to"/>. Falsch, wenn der Raum um ihn noch nicht ganz geladen ist: Sonst erfröre er im Gewächshaus beim Laden.</summary>
    private bool AdvanceBush(BlockPos pos, BerryBush bush, int to)
    {
        // Ein Raum steht nur, wo jemand gebaut hat; draußen spart das die Suche
        bool built = bush.Touched || _world.GetChunk(pos.Chunk) is { Modified: true };
        if (built && bush.Step < to && ClimateRoomAt(pos).Unsure) return false;
        var ground = pos.Offset(0, -1, 0);
        ushort groundId = _world.GetBlock(ground);
        var soil = bush.Planted && Soil.CanPlant(groundId) ? _soil.GetValueOrDefault(ground) ?? (_soil[ground] = NewSoil(ground, groundId)) : null;
        bush.Step = System.Math.Max(bush.Step, to - Bushes.EpochSteps);
        while (bush.Step < to)
        {
            bush.Step++;
            double time = Bushes.DaysAt(bush.Step), air = _testTemperature ?? AirTemperatureForTest ?? Bushes.Temperature(bush.Mean, pos.Y, bush.Step), temp = air;
            if (built)
            {
                temp = PlantTemperature(pos, air, past: _calendar.TotalDays - time > ClimatePastDays);
                bush.Touched |= temp != air;
            }
            if (soil is not null) CatchUpSoil(ground, soil, groundId, time);
            StepBush(pos, bush, soil, temp, time);
        }
        ShowBush(pos, bush);
        return true;
    }

    private void StepBush(BlockPos pos, BerryBush bush, SoilState? soil, double temp, double time)
    {
        if (soil is not null) bush.State.Health = BerryBushes.HealthOn(soil.Values);
        bool ripe = BerryBushes.Step(bush.Kind, ref bush.State, temp, Farming.StepHours, Bushes.MonthHours, _info.Seed, pos);
        if (soil is null) return;
        soil.LastBush = time;
        if (!ripe) return;
        double drain = BerryBushes.Drain(bush.Kind, bush.State.Health, bush.State.Traits, (time - bush.PlantedAt) / _calendar.DaysPerYear);
        foreach (var n in Nutrients.All) soil.Values = Nutrients.Consume(soil.Values, n, drain);
    }

    /// <summary>Stellt den Block auf den Stand des Strauchs. Der Chunk gilt dadurch nicht als verändert, der Stand steht ja hier.</summary>
    private void ShowBush(BlockPos pos, BerryBush bush)
    {
        ushort want = BerryBushes.BlockOf(bush.Kind, bush.State.Stage, bush.State.Health);
        if (_world.GetBlock(pos) == want || _world.GetChunk(pos.Chunk) is not { } chunk) return;
        _world.SetBySeason(chunk, pos.X, pos.Y, pos.Z, want);
        if (_catchingUp) _lateBlocks.Add(pos);
        else SendBlock(pos, want);
    }

    private BerryBush? BushAt(BlockPos pos)
    {
        if (!_bushes.TryGetValue(pos, out var bush) || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) return null;
        AdvanceBush(pos, bush, Bushes.StepAt(_calendar.TotalDays));
        return bush;
    }

    /// <summary>Beeren ab: Er fängt wieder bei „ohne Früchte“ an.</summary>
    private void EmptyBush(BlockPos pos, BerryBush bush)
    {
        bush.Touched = true;
        BerryBushes.Enter(ref bush.State, BushStage.Empty, _info.Seed, pos, Bushes.MonthHours);
        ShowBush(pos, bush);
    }

    // ---------------- Pflücken, schneiden, pflanzen, düngen ----------------

    /// <summary>Halten auf einem Strauch: Mit dem Messer wird ein Steckling geschnitten, sonst gepflückt. Der Server prüft, ob lange genug gehalten wurde.</summary>
    private void HandleTendBush(PlayerSession s, BlockPos pos, bool finish)
    {
        if (s.Dead || !InReach(s, pos) || BushAt(pos) is not { } bush) return;
        bool cut = BerryBushes.Cuts(s.Inventory.SelectedStack.Id);
        double now = (double)_tickCount / TicksPerSecond;
        if (!finish)
        {
            s.BushTarget = null;
            if (cut && CutRefusal(bush) is { } why) Reply(s, why);
            else if (cut || bush.State.Stage == BushStage.Ripe) (s.BushTarget, s.BushCut, s.BushStart) = (pos, cut, now);
            return;
        }
        double need = cut ? BerryBushes.CutSeconds : BerryBushes.PickSeconds * BerryBushes.PickFactor(bush.State.Traits);
        if (s.BushTarget != pos || s.BushCut != cut || now - s.BushStart < need * 0.8 - 0.1) return; // etwas Spielraum für die Laufzeit der Nachrichten
        s.BushTarget = null;
        if (cut)
        {
            if (CutRefusal(bush) is not null) return;
            bush.Touched = true;
            bush.CutFrom = _calendar.TotalDays + BerryBushes.CuttingYears * _calendar.DaysPerYear;
            EmitSound(Sound.Pluck, pos.Center, 1, 0.8f);
            WearSelected(s);
            GiveOrDrop(s, BerryItems.CuttingOf(bush.Kind, bush.State.Traits), pos.Center);
        }
        else if (bush.State.Stage == BushStage.Ripe)
        {
            int count = BlockDrops.Amount(_rng, BerryBushes.Harvest(bush.Kind, bush.State.Health, bush.State.Traits) * PollinatedYield(pos) * ClassFactor(s, Content.Classes.ClassStat.Forage));
            EmptyBush(pos, bush);
            EmitSound(Sound.Pluck, pos.Center);
            if (count > 0) GiveOrDrop(s, BerryItems.BerryOf(bush.Kind), count, pos.Center);
            else Reply(s, "An dem Strauch hing nichts Brauchbares.");
        }
        SendBushInfo(s, pos, bush);
    }

    private string? CutRefusal(BerryBush bush) => bush.State.Stage switch
    {
        BushStage.Cutting => "Der Steckling hat noch keine Wurzeln.",
        BushStage.Young => "Der Strauch ist noch zu jung für einen Steckling.",
        _ => CuttingMonths(bush) is > 0 and var months ? $"Von diesem Strauch geht der nächste Steckling erst in {BerryBushes.MonthsText(months)}." : null,
    };

    private double CuttingMonths(BerryBush bush) => System.Math.Max(0, (bush.CutFrom - _calendar.TotalDays) / _calendar.DaysPerMonth);

    /// <summary>Rechtsklick mit einem Steckling oben auf Erde, Gras, Acker oder den Boden einer Klimazone: Er kommt in den Boden.</summary>
    private bool PlantCutting(PlayerSession s, BlockPos ground, ushort block)
    {
        var held = s.Inventory.SelectedStack;
        if (BerryItems.CuttingKind(held.Id) is not { } kind || !BerryBushes.Roots(block)) return false;
        var above = ground.Offset(0, 1, 0);
        if (!BlockRegistry.Get(_world.GetBlock(above)).Replaceable || BlockRegistry.IsLiquid(_world.GetBlock(above))) return true;
        s.Inventory.TakeOne(s.Inventory.Selected);
        PutBush(above, kind, BushStage.Cutting, BushHealth.Healthy, BerryItems.TraitsOf(held));
        SetPlant(above, BerryBushes.BlockOf(kind, BushStage.Cutting));
        EmitPlaced(above, BlockIds.Dirt);
        SendInventory(s);
        return true;
    }

    /// <summary>Das Beet unter einem gepflanzten Strauch, auf dem man düngen kann; null, wenn hier keiner steht.</summary>
    private BlockPos? BushField(BlockPos pos, ushort id)
    {
        var bush = BerryBushes.Is(id) ? pos : pos.Offset(0, 1, 0);
        return _bushes.TryGetValue(bush, out var b) && b.Planted && Soil.CanPlant(_world.GetBlock(bush.Offset(0, -1, 0))) ? bush.Offset(0, -1, 0) : null;
    }

    /// <summary>Merkt sich dieser Boden noch etwas von einem gepflanzten Strauch? Ohne Acker ein Jahr lang nach dem letzten.</summary>
    private bool KeepsBushSoil(BlockPos pos, SoilState st, ushort ground) =>
        Soil.CanPlant(ground) && st.LastBush > 0 && (_calendar.TotalDays - st.LastBush < _calendar.DaysPerYear || BushField(pos, ground) is not null);

    // ---------------- Was fällt, wer frisst ----------------

    /// <summary>Was ein abgeschlagener Strauch hergibt (<see cref="BerryBushes.Drops"/>), mit seinen Eigenschaften und den Bienen in der Nähe.</summary>
    private List<ItemStack> BushDrops(BlockPos pos, ushort id) =>
        BerryBushes.Drops(id, _bushGone is { } gone && gone.Pos == pos ? gone.Bush.State.Traits : BushTraits.None, PollinatedYield(pos), _rng);

    /// <summary>Fällt ein Steckling, weil ihm der Boden fehlt, behält er seine Eigenschaften.</summary>
    private ItemStack WithTraits(BlockPos pos, ItemStack drop) =>
        BerryItems.CuttingKind(drop.Id) is not null && _bushGone is { } gone && gone.Pos == pos ? BerryItems.CuttingOf(gone.Bush.Kind, gone.Bush.State.Traits) : drop;

    /// <summary>
    /// Zu welchem Strauch mit reifen Beeren will dieses hungrige Tier? Es merkt sich ihn, bis er leer ist, damit nicht jeder Takt alle Sträucher durchsucht. Tiere laufen
    /// geradeaus: Kommt es ihm nicht näher (Zaun, Wasser, Absatz), gibt es nach <see cref="FoodPatience"/> auf und sieht eine Weile keinen mehr an, wie beim losen Futter.
    /// </summary>
    private BlockPos? RipeBushFor(CreatureBrain b, Vec3d pos)
    {
        double clock = _tickCount * Dt;
        if (clock < b.NoBushUntil) return null;
        bool Good(BlockPos p, BerryBush bush) => bush.State.Stage == BushStage.Ripe && bush.State.Health != BushHealth.Barren
            && (p.Center - pos).Length < Entities.Chickens.GroundFoodRange && _world.IsLoaded(p.X, p.Y, p.Z);
        var best = b.Bush;
        if (best is not { } known || !_bushes.TryGetValue(known, out var same) || !Good(known, same))
        {
            best = null;
            foreach (var (p, bush) in _bushes)
                if (Good(p, bush) && (best is not { } old || (p.Center - pos).Length < (old.Center - pos).Length)) best = p;
        }
        if (best is not { } goal)
        {
            b.Bush = null;
            b.NoBushUntil = clock + BushLookSeconds;
            return null;
        }
        double far = (goal.Center - pos).Length;
        if (b.Bush != goal || far < b.BushNear - 0.25 || far > b.BushNear + 2 || clock - b.BushSeen > 1) (b.Bush, b.BushNear, b.BushSince) = (goal, far, clock);
        b.BushSeen = clock;
        if (clock - b.BushSince <= FoodPatience) return goal;
        b.Bush = null;
        b.NoBushUntil = clock + FoodRefusal;
        return null;
    }

    /// <summary>So oft sieht sich ein hungriges Tier nach einem neuen Strauch um (Sekunden).</summary>
    private const double BushLookSeconds = 5;

    // ---------------- Auskunft, Speichern ----------------

    private void SendBushInfo(PlayerSession s, BlockPos pos, BerryBush bush)
    {
        double air = AirTemperature(pos.X, pos.Y, pos.Z), late = (_calendar.TotalDays - Bushes.DaysAt(bush.Step)) * 24;
        s.Conn.Send(new BushInfoMsg(pos, (float)(System.Math.Max(0, bush.State.Left - late) / 24), bush.State.Health, bush.State.Traits, bush.Planted,
            (float)CuttingMonths(bush), bush.Touched ? (float)(PlantTemperature(pos, air) - air) : 0));
    }

    private List<SavedBush> SaveBushes() => [.. _bushes.Where(b => b.Value.Touched).Select(b => new SavedBush
    {
        X = b.Key.X, Y = b.Key.Y, Z = b.Key.Z, Kind = b.Value.Kind.Key, Stage = b.Value.State.Stage, Left = b.Value.State.Left, Health = b.Value.State.Health,
        Traits = b.Value.State.Traits, Round = b.Value.State.Round, Step = b.Value.Step, Planted = b.Value.Planted, PlantedAt = b.Value.PlantedAt, CutFrom = b.Value.CutFrom,
    })];

    private void LoadBushes(WorldStorage storage)
    {
        foreach (var b in storage.LoadBushes())
            if (BerryBushes.Kinds.FirstOrDefault(k => k.Key == b.Kind) is { } kind)
                _bushes[new BlockPos(b.X, b.Y, b.Z)] = new BerryBush
                {
                    Kind = kind, State = new BushState(b.Stage, b.Left, b.Health, b.Traits, b.Round), Step = b.Step, Mean = _climate.MeanTemperature(b.X, b.Z),
                    Touched = true, Planted = b.Planted, PlantedAt = b.PlantedAt, CutFrom = b.CutFrom,
                };
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Stand eines Strauchs; null, wenn dort keiner steht.</summary>
    public (BushState State, bool Touched, bool Planted, double CuttingMonths)? BushForTest(BlockPos pos)
    {
        (BushState, bool, bool, double)? result = null;
        RunOnTick(() => { if (BushAt(pos) is { } b) result = (b.State, b.Touched, b.Planted, CuttingMonths(b)); });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Stufe, Zustand und Eigenschaften setzen; die Dauer der Stufen folgt danach nur aus Stelle und Startzahl.</summary>
    public void SetBushForTest(BlockPos pos, BushStage stage, BushHealth health, BushTraits traits, bool planted) => RunOnTick(() =>
    {
        if (BushAt(pos) is not { } b) return;
        (b.State.Health, b.State.Traits, b.State.Round, b.Planted, b.Touched) = (health, traits, 0, planted, true);
        BerryBushes.Enter(ref b.State, stage, _info.Seed, pos, Bushes.MonthHours);
        ShowBush(pos, b);
    });

    /// <summary>Für Tests und den Probelauf: lässt so viele Spielstunden an einem Strauch vergehen, bei dieser Temperatur.</summary>
    public void AdvanceBushForTest(BlockPos pos, double hours, double temperature) => RunOnTick(() =>
    {
        if (BushAt(pos) is not { } b) return;
        var ground = pos.Offset(0, -1, 0);
        ushort groundId = _world.GetBlock(ground);
        for (double done = 0; done + Farming.StepHours <= hours + 1e-9; done += Farming.StepHours)
        {
            var soil = b.Planted ? _soil.GetValueOrDefault(ground) ?? (_soil[ground] = NewSoil(ground, groundId)) : null;
            if (soil is not null) SoilStep(ground, soil, groundId, _calendar.TotalDays);
            StepBush(pos, b, soil, temperature, _calendar.TotalDays);
        }
        ShowBush(pos, b);
    });

    /// <summary>Für Tests: Zu welchem Strauch will dieses Tier, und sieht es gerade keinen mehr an, weil es an einen nicht herankam?</summary>
    public (BlockPos? Goal, bool GaveUp) BushGoalForTest(int entityId)
    {
        (BlockPos?, bool) result = default;
        RunOnTick(() => { if (_entities.Get(entityId)?.Brain is { } b) result = (b.Bush, b.NoBushUntil - _tickCount * Dt > BushLookSeconds); });
        return result;
    }

    /// <summary>Für Tests: gemerkte Sträucher und wie viele davon gespeichert werden.</summary>
    public (int All, int Touched) BushCountForTest()
    {
        (int, int) result = default;
        RunOnTick(() => result = (_bushes.Count, _bushes.Values.Count(b => b.Touched)));
        return result;
    }
}
