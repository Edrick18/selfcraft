using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Mechanik und Industrie (Meilenstein 5): Kraftnetze aus Wasserrad, Windrad und Dampfmaschine, Achsen und Maschinen;
/// Wassernetze aus Pumpe, Rohren, Rieselrohren und Dampfmaschine; Hochofen; Hebel. Der Server merkt sich alle Blöcke,
/// die er von sich aus laufen lassen muss, und rechnet Kraft und Wasser zweimal je Sekunde neu.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Alle so viele Takte werden Kraft, Wasser und Fördern gerechnet (zweimal je Sekunde).</summary>
    private const int MechanicsInterval = 10;

    /// <summary>Höchstens so viele Blöcke je Kraft- oder Wassernetz.</summary>
    private const int MaxMachineNet = 4096;

    /// <summary>Blöcke, die der Server von sich aus laufen lässt (<see cref="Mechanics.IsTicked"/>).</summary>
    private readonly HashSet<BlockPos> _active = new();

    /// <summary>Kraft je Block eines Kraftnetzes: erzeugt, gebraucht, Anteil (0..1), mit dem die Maschinen laufen.</summary>
    private readonly Dictionary<BlockPos, (int Supply, double Demand, double Ratio)> _power = new();

    /// <summary>Wie schnell der Teil gegenüber den Quellen dreht (großes Zahnrad, Vintage-Treue 6); fehlt er, 1.</summary>
    private readonly Dictionary<BlockPos, double> _gearing = new();

    /// <summary>Teil 4: Drehzahl der Welle an jedem Hammerwerk und (Schritt 6) jeder Bandrolle (wie im Spiel aus <see cref="PowerNet.Speeds"/>); an jedem Stück einer Bahn die Drehzahl der Bahn (<see cref="Belt.LaneSpeeds"/>).</summary>
    private readonly Dictionary<BlockPos, float> _spin = new();

    /// <summary>Blöcke eines Wassernetzes, in dem gerade Wasser läuft.</summary>
    private readonly HashSet<BlockPos> _wet = new();
    private readonly Dictionary<BlockPos, WaterShare> _water = new(); // Schritt 6, Teil 4: Mengen je Block eines Netzes mit Pumpe

    private static readonly bool[] TickedIds = BuildTicked();

    private static bool[] BuildTicked()
    {
        var t = new bool[ushort.MaxValue + 1];
        foreach (var d in BlockRegistry.All) t[d.Id] = Mechanics.IsTicked(d.Id);
        return t;
    }

    /// <summary>Ein neu geladener Chunk: laufende Blöcke darin merken.</summary>
    private void ScanChunk(Chunk chunk)
    {
        if (chunk.IsUniform) return;
        const int n = WorldConstants.ChunkSize;
        var o = chunk.Pos.Origin;
        for (int y = 0; y < n; y++)
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            ushort id = chunk.Get(x, y, z);
            if (TickedIds[id]) _active.Add(new BlockPos(o.X + x, o.Y + y, o.Z + z));
            if (Content.PipeIds.IsPost(id)) PostArrived(new BlockPos(o.X + x, o.Y + y, o.Z + z), id); // Content/Pipeline/GameServer.Tubes.cs
            if (BerryBushes.Is(id)) BushArrived(chunk, new BlockPos(o.X + x, o.Y + y, o.Z + z), id); // GameServer.Berries.cs
            if (Content.Orchard.FruitTrees.IsPart(id)) FruitArrived(new BlockPos(o.X + x, o.Y + y, o.Z + z), id); // Content/Orchard
            if (Content.PantryIds.IsPlant(id)) PantryArrived(new BlockPos(o.X + x, o.Y + y, o.Z + z)); // Content/Pantry
            if (Gates.IsLift(id)) _liftChecks.Add(new BlockPos(o.X + x, o.Y + y, o.Z + z)); // stand es beim Speichern halb offen?
            if (BigGates.Is(id)) _gateChecks.Add(new BlockPos(o.X + x, o.Y + y, o.Z + z)); // ist das Tor noch ganz?
            // Ein Herd, der brennt, aber keinen Zustand hat (Welt von vor dem Neunummerieren), bekommt einen und geht damit aus
            if (Stoves.IsLit(id))
            {
                var pos = new BlockPos(o.X + x, o.Y + y, o.Z + z);
                _containers.TryAdd(pos, new BlockContainer(pos, ContainerKind.Stove) { Station = Stoves.Of(id) });
            }
        }
    }

    /// <summary>Nach jeder Blockänderung (aus <see cref="BroadcastBlock"/>).</summary>
    private void TrackActive(BlockPos pos, ushort id)
    {
        if (TickedIds[id]) _active.Add(pos);
        else _active.Remove(pos);
        PostChanged(pos, id); // Rohrpost (Content/Pipeline/GameServer.Tubes.cs)
        QueueLiftChecks(pos);
        QueueGateChecks(pos);
        if (KeepsWaterMoving(id)) // die Strömung bricht das Eis ringsum gleich auf
            SettleSeasonsIn(pos.Offset(-CurrentKeepsOpen, -CurrentKeepsOpen, -CurrentKeepsOpen), pos.Offset(CurrentKeepsOpen, CurrentKeepsOpen, CurrentKeepsOpen));
    }

    private BlockPos Step(BlockPos p, int facing, int dy = 0)
    {
        var (dx, dz) = Facings.Dir(facing);
        return new BlockPos(p.X + dx, p.Y + dy, p.Z + dz);
    }

    private bool Loaded(BlockPos p) => WorldConstants.IsInsideHeight(p.Y) && _world.IsLoaded(p.X, p.Y, p.Z);

    /// <summary>Der Takt der Mechanik: Kraft, Wasser, Maschinen, Fördern, Lagerhaus.</summary>
    private void TickMechanics()
    {
        if (_active.Count == 0) return;
        TickConveyors();
        TickChutes();
        if (!_catchingUp) TickAutoDoors(); // Türen gehören zu den Leuten, nicht zur Arbeit
        if (_workTick % MechanicsInterval != 0) return;

        var gone = _active.Where(p => !Loaded(p)).ToList();
        foreach (var p in gone) _active.Remove(p);

        CheckSails();
        ComputePower();
        ComputeWater();
        ShowWorksRates(); // Schöpfrad und Pochwerk (GameServer.Draft.Works.cs)
        double dt = _options.FireSpeed * MechanicsInterval / TicksPerSecond;
        ComputeSteam(dt); // Dampfkessel und Leitungen (GameServer.Steam.cs)
        ComputeElectricity(dt);
        foreach (var p in _active.ToList())
        {
            ushort id = _world.GetBlock(p);
            if (Chutes.Is(id) && _containers.Remove(p, out var oldChute)) SpillOldChute(p, oldChute); // Schritt 6
            switch (ContainerRules.KindOf(id))
            {
                case ContainerKind.TripHammer: // Amboss-Umbau, Teil E; Alles bewegt sich, Teil 4: so oft, wie die Nocken den Stiel heben
                    if (ContainerAt(p) is { } th) TickTripHammer(th, dt * HelveMotion.StrikesPerSecond(_spin.GetValueOrDefault(p)));
                    break;
                case ContainerKind.SteamHammer: // Industrie: unter Dampf statt an der Welle
                    if (ContainerAt(p) is { } sh)
                    {
                        TickSteamHammer(sh, dt);
                        if (_workTick % TicksPerSecond == 0) UpdateViewers(sh);
                    }
                    break;
                case ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.WireDrawer or ContainerKind.StampMill:
                    if (ContainerAt(p) is { } m && TickMachine(m, dt * System.Math.Max(RatioAt(p) * GearingAt(p), HandTurned(p) ? 1 : 0) * SideLoss(p, id))) UpdateViewers(m);
                    break;
                case ContainerKind.RollingMill: // GameServer.Rolling.cs
                    if (ContainerAt(p) is { } mill) TickRollingMill(mill, dt * WorksRate(p));
                    break;
                case Content.SteelIds.PuddlingKind or Content.SteelIds.ConverterKind or Content.SteelIds.MoldKind when Content.SteelIds.IsMain(id): // Paket Steel
                    if (ContainerAt(p) is { } works) TickSteel(works, dt);
                    break;
                case Content.HearthIds.FireKind: // Paket Hearth
                    if (ContainerAt(p) is { } tiled) TickTileStove(tiled);
                    break;
                case Content.KilnIds.FurnaceKind or Content.KilnIds.LehrKind when Content.KilnIds.IsMain(id): // Paket Kiln
                    if (ContainerAt(p) is { } hot) TickKilnware(hot, dt);
                    break;
                case Content.PantryIds.Kind: // Paket Pantry
                    TickPantry(p, id, dt);
                    break;
                case ContainerKind.Extractor: // Kurbel oder Welle (GameServer.Extractor.cs)
                    if (ContainerAt(p) is { } spun) TickExtractor(spun, dt * System.Math.Max(WorksRate(p), HandTurned(p) ? 1 : 0));
                    break;
                case ContainerKind.Churn: // von Hand oder mit der Kurbelscheibe an der Welle (GameServer.Churn.cs)
                    if (ContainerAt(p) is { } churn) TickChurn(churn, dt * System.Math.Max(WorksRate(p), HandTurned(p) ? 1 : 0));
                    break;
                case ContainerKind.Thresher: // Kurbel oder Welle (GameServer.Threshing.cs)
                    if (ContainerAt(p) is { } drum) TickThresher(drum, dt * System.Math.Max(WorksRate(p), HandTurned(p) ? 1 : 0));
                    break;
                case ContainerKind.FieldWinch: // GameServer.FieldWinch.cs
                    if (ContainerAt(p) is { } winch) TickWinch(winch, id, dt, WorksRate(p));
                    break;
                case ContainerKind.SpinningWheel or ContainerKind.Loom or ContainerKind.TextileMachine when Content.Wool.WoolIds.IsMain(id): // Paket Wool (GameServer.Wool.cs)
                    TickWool(p, id, dt);
                    break;
                case Content.StudioIds.WorksKind when Content.StudioIds.HasShaft(id) && Content.StudioIds.IsMain(id): // Paket Writing: Schnellpresse
                    TickRapidPress(p, dt);
                    break;
                case Content.PreserveIds.SeamerKind: // Paket Preserves: Falzmaschine
                    if (ContainerAt(p) is { } seamer) TickSeamer(seamer, dt * WorksRate(p));
                    break;
                case ContainerKind.Bellows: // von Hand (GameServer.Bellows.cs)
                    TickBellows(p, id, dt);
                    break;
                case ContainerKind.Lathe or ContainerKind.CasePress when MachineTools.IsMain(id): // GameServer.MachineTools.cs
                    if (ContainerAt(p) is { } lathe)
                    {
                        RunMachineTool(lathe, MachineTools.ToolOf(id)!.Value, dt, WorksRate(p));
                        if (_workTick % TicksPerSecond == 0) UpdateViewers(lathe); // die Zeile zur Welle im Fenster
                    }
                    break;
                case ContainerKind.Hopper:
                    TickHopper(p, id);
                    break;
                case ContainerKind.Grabber:
                    TickGrabber(p, id);
                    break;
                case ContainerKind.ScrewLift: // Content/Thrown
                    TickScrewLift(p, id);
                    break;
                case ContainerKind.Stove: // Bratenwender an der Welle, Dampfherd und Elektroherd (nur die stehen in _active)
                    if (ContainerAt(p) is { } range) TickStoveRange(range);
                    break;
                case ContainerKind.PowerSource or ContainerKind.Pump or ContainerKind.SteamEngine or ContainerKind.Generator or ContainerKind.Battery or ContainerKind.SolarPanel:
                    if (_containers.TryGetValue(p, out var shown) && _workTick % TicksPerSecond == 0) UpdateViewers(shown);
                    break;
            }
        }
        if (_workTick % TicksPerSecond == 0) TickWarehouse();
    }

    private double RatioAt(BlockPos p) => _power.TryGetValue(p, out var v) ? v.Ratio : 0;

    private double GearingAt(BlockPos p) => _gearing.GetValueOrDefault(p, 1);

    /// <summary>Handmühle: Blöcke an den Seiten bremsen (Vintage Story); andere Maschinen nicht.</summary>
    private double SideLoss(BlockPos p, ushort id) => Content.Querns.Is(id) ? Mechanics.MillEfficiency(_world, p) : 1;

    // ---------------- Handmühle von Hand (Vintage-Treue 5) ----------------

    /// <summary>Solange ein Spieler die rechte Maustaste auf dem Läuferstein hält, meldet das Spiel das alle <see cref="PowerNet.HandPingSeconds"/> Sekunden.</summary>
    private readonly Dictionary<BlockPos, long> _handTurned = new();

    /// <summary>Dreht gerade jemand die Handmühle von Hand (letzte Meldung höchstens 0,75 s her)?</summary>
    private bool HandTurned(BlockPos p) => _handTurned.TryGetValue(p, out long tick) && _workTick - tick <= TicksPerSecond * 3 / 4;

    private void HandleGrind(PlayerSession s, GrindMsg m)
    {
        if (s.Dead || !InReach(s, m.Pos)) return;
        ushort block = _world.GetBlock(m.Pos);
        if (ContainerRules.KindOf(block) == ContainerKind.FruitPress) { CrankPress(m.Pos); return; } // Getränke: Spindel drehen
        if (Content.KilnIds.IsWheel(block)) { PressWheel(s, m.Pos); return; } // Töpferscheibe: der Blick führt die Hand
        bool stirs = Content.SteelIds.IsHearth(block) && s.Inventory.SelectedStack.Id == Content.SteelIds.Rabble; // Puddelofen: rühren
        if (Content.Wool.WoolIds.Is(block)) // Spinnrad und Webstühle: gearbeitet wird am ganzen Gerät
        {
            if (Content.Wool.WoolIds.Of(block).Kind.HasShaft) return;
            m = m with { Pos = Content.Wool.WoolIds.Main(m.Pos, block) };
        }
        else if (!stirs && !Content.DyeingIds.IsReel(block) && !Content.Querns.Is(block) && !Hives.IsExtractor(block) && !Meadow.IsChurn(block) && !Metalwork.IsHandBellows(block) && !FieldMachines.IsThresher(block) && !Content.PantryIds.Is(block, Content.PantryGear.DrumLit) && !Content.PantryIds.Is(block, Content.PantryGear.Cauldron)) return;
        _handTurned[m.Pos] = _workTick;
        _active.Add(m.Pos);
    }

    /// <summary>Winkelgetriebe neben einer Änderung richten sich nach den neuen Nachbarn aus (Vintage Story: das Getriebe greift ein).</summary>
    private void ResnapGears(BlockPos pos)
    {
        for (int d = 0; d < 6; d++)
        {
            var n = PowerNet.Step(pos, d);
            if (!Loaded(n)) continue;
            ushort id = _world.GetBlock(n);
            if (PowerNet.Resnap(_world, n, id) is not { } snapped) continue;
            _world.SetByPlayer(n, snapped);
            BroadcastBlock(n, snapped);
        }
    }

    // ---------------- Kraft ----------------

    private void ComputePower()
    {
        _power.Clear();
        _gearing.Clear();
        _spin.Clear();
        _spareForce.Clear();
        _motorWants.Clear();
        var seen = new HashSet<BlockPos>();
        foreach (var start in _active)
        {
            if (seen.Contains(start) || !Mechanics.IsMechanical(_world.GetBlock(start))) continue;
            var nodes = PowerNet.Network(_world, start, seen, MaxMachineNet);
            // Vintage-Treue 6: hinter einem großen Zahnrad dreht es schneller oder langsamer als an der Quelle; eine Maschine dort
            // arbeitet entsprechend schneller und braucht entsprechend mehr Kraft. Achsen und Getriebe haben immer etwas Widerstand,
            // eine angezogene Bremse hält alles an.
            var factors = PowerNet.Factors(_world, nodes);
            double source = 0;
            foreach (var p in nodes)
                if (Mechanics.IsSource(_world.GetBlock(p))) source = System.Math.Max(source, factors[p]);
            int supply = 0, motors = 0;
            double demand = 0;
            bool braked = false;
            foreach (var p in nodes)
            {
                ushort id = _world.GetBlock(p);
                if (Mechanics.IsSource(id))
                {
                    int force = SourcePower(p, id);
                    supply += force;
                    if (Electrics.PartOf(id) == ElectricPart.Motor) motors += force;
                    continue;
                }
                braked |= PowerNet.BrakeEngaged(id);
                demand += PowerNet.Resistance(id);
                double gearing = source > 0 ? factors[p] / source : 1;
                if (gearing != 1) _gearing[p] = gearing;
                if (WantsPower(p, id)) demand += Mechanics.Demand(id) * gearing;
            }
            double ratio = supply <= 0 || braked ? 0 : demand <= 0 ? 1 : System.Math.Min(1, supply / demand);
            foreach (var p in nodes) _power[p] = (supply, System.Math.Round(demand, 2), ratio);
            ShareShaft(nodes, supply, motors, demand, braked); // Dynamos nehmen den Rest, Motoren geben, was fehlt
            if (nodes.Any(p => SpinTracked(_world.GetBlock(p))))
                foreach (var (p, speed) in PowerNet.Speeds(_world, nodes))
                    if (SpinTracked(_world.GetBlock(p))) _spin[p] = speed;
            NoteGins(nodes, braked); // GameServer.Draft.Gin.cs
        }
        // Förderband als Bahn: jede Rolle mit Kraft lässt ihre ganze Reihe aus Bändern und Rollen mit ihrer Drehzahl laufen (die
        // schnellste gewinnt); Stücke ohne Rolle mit Kraft bekommen keinen Eintrag und stehen. Die Reihe wird nur hier, zweimal je
        // Sekunde, und höchstens Belt.MaxLane Stücke weit von der Rolle gesucht; dazwischen liest der Takt nur _spin.
        var driving = _spin.Where(s => Belt.IsRoller(_world.GetBlock(s.Key))).Select(s => (s.Key, s.Value)).ToList();
        foreach (var (cell, speed) in Belt.LaneSpeeds(_world, driving)) _spin[cell] = speed;
    }

    /// <summary>Wessen Drehzahl der Server kennen muss: Hammerwerk (Schläge), Bandrolle (Riemen, Schritt 6; das Band bekommt die der Bahn) und Göpel (Schritt des Tiers).</summary>
    private static bool SpinTracked(ushort id) => PowerNet.IsHammer(id) || Belt.IsRoller(id) || Draft.IsGinFoot(id);

    /// <summary>Alles, was mit <paramref name="start"/> über passende Blöcke verbunden ist (Breitensuche).</summary>
    private List<BlockPos> Flood(BlockPos start, Func<ushort, bool> member, HashSet<BlockPos> seen)
    {
        var list = new List<BlockPos> { start };
        seen.Add(start);
        for (int i = 0; i < list.Count && list.Count < MaxMachineNet; i++)
        {
            var p = list[i];
            foreach (var d in Faces)
            {
                var n = new BlockPos(p.X + d.X, p.Y + d.Y, p.Z + d.Z);
                if (seen.Contains(n) || !Loaded(n) || !member(_world.GetBlock(n))) continue;
                seen.Add(n);
                list.Add(n);
            }
        }
        return list;
    }

    /// <summary>So viel Kraft gibt die Quelle gerade her.</summary>
    private int SourcePower(BlockPos p, ushort id)
    {
        if (Rotors.Is(id)) return Rotors.Power(_world, p, id);
        if (Electrics.PartOf(id) == ElectricPart.Motor) return MotorForce(p);
        if (Draft.IsGinFoot(id)) return Draft.GinForce(id);
        switch (Facings.Base(id))
        {
            case BlockIds.SteamEngineLit:
                return HasWater(p) || OnPipedSteam(p) ? Mechanics.SteamEnginePower : 0;
            default:
                return 0;
        }
    }

    /// <summary>Hat die Dampfmaschine Wasser: daneben oder über ein Wassernetz mit laufender Pumpe?</summary>
    private bool HasWater(BlockPos p) => _wet.Contains(p) || NextToLiquid(p);

    /// <summary>Für Tests: Zieht eine Pumpe an dieser Stelle Wasser, und hält es Feuer ab?</summary>
    public (bool Pump, bool Fire) WaterBesideForTest(BlockPos p)
    {
        (bool, bool) now = default;
        RunOnTick(() => now = (NextToLiquid(p), AtWater(p)));
        return now;
    }

    private bool NextToLiquid(BlockPos p)
    {
        foreach (var d in Faces)
            if (Waters.IsWet(_world, new BlockPos(p.X + d.X, p.Y + d.Y, p.Z + d.Z))) return true; // bei Ebbe liegt sie trocken
        return false;
    }

    /// <summary>Will der Block gerade arbeiten (und braucht dafür Kraft)?</summary>
    private bool WantsPower(BlockPos p, ushort id)
    {
        if (Mechanics.Demand(id) == 0) return false;
        if (Meadow.IsElevatorWinch(id)) return WinchWorks(p);
        if (Content.SpanIds.HasShaft(id)) return Content.SpanIds.IsDrive(id) ? DriveWorks(p) : FlapWorks(p); // Paket Spans
        var kind = ContainerRules.KindOf(id);
        if (kind == ContainerKind.TripHammer) return TripHammerState(p) == TripState.Works;
        if (ContainerRules.IsMachine(kind))
            return _containers.TryGetValue(p, out var c) && MachineRecipeNow(c) is not null;
        if (kind == ContainerKind.RollingMill) return _containers.TryGetValue(p, out var mill) && MillState(mill) == RollState.Works; // leer läuft es ohne Bedarf
        if (kind == ContainerKind.Extractor) return _containers.TryGetValue(p, out var spun) && Extracting.HasWork(spun.Slots);
        if (kind == ContainerKind.TextileMachine) return WoolWorksAt(p, id);
        if (kind == Content.StudioIds.WorksKind) return StudioWantsPower(p); // Paket Writing
        if (kind == Content.PreserveIds.SeamerKind) return _containers.TryGetValue(p, out var seamer) && Content.CanLine.HasWork(seamer.Slots); // Paket Preserves
        if (kind == ContainerKind.Churn) return _containers.TryGetValue(p, out var churn) && Churning.HasWork(churn.Slots, Creamy(churn));
        if (kind == ContainerKind.FruitPress) return _containers.TryGetValue(p, out var press) && Drinks.ShaftPresses(press.Slots[Drinks.FruitSlot], press.Slots[Drinks.BucketSlot]) > 0;
        if (kind == ContainerKind.Thresher) return _containers.TryGetValue(p, out var drum) && FieldMachines.Threshes(drum.Slots);
        if (kind == ContainerKind.FieldWinch) return WinchRuns(p);
        if (kind is ContainerKind.Lathe or ContainerKind.CasePress)
            return _containers.TryGetValue(p, out var t) && MachineTools.ToolOf(id) is { } tool && ToolStateOf(t, tool) == ToolState.Works;
        if (Mechanics.IsBlower(id) && ConverterOfBlower(p) is { } vessel) return WantsWind(vessel); // Paket Steel
        if (Mechanics.IsBlower(id)) // Hochofen-Weg B, Teil 2: das Gebläse, solange der Herd, in den es bläst, brennt und Erz hat
            return HearthOfBlower(p) is { } h && _containers.TryGetValue(h, out var b) && b.Lit && !b.InputEmpty;
        if (kind == ContainerKind.Pump) return NextToLiquid(p);
        if (Draft.IsScoop(id)) return Draft.ScoopCheck(_world, p, id, out _) == ScoopTrouble.None;
        return true; // Förderbänder und Greifer laufen immer
    }

    // ---------------- Wasser ----------------

    /// <summary>
    /// Schritt 6, Teil 4: Wassernetze. Von jeder Pumpe und jedem Schöpfrad aus über die Anschlüsse (<see cref="WaterNet.Connects"/>) das Netz sammeln;
    /// alle darin fördern zusammen, jede nach ihrer Kraft und nur, wenn sie am Wasser steht (<see cref="WaterGiven"/>). Dann bekommen die Abnehmer der Reihe nach
    /// ihr Wasser, die den Pumpen am nächsten zuerst (bei gleichem Abstand die Dampfmaschine vor dem Rieselrohr), bis es nicht mehr reicht.
    /// </summary>
    private void ComputeWater()
    {
        var seen = new HashSet<BlockPos>();
        var wet = new HashSet<BlockPos>();
        _water.Clear();
        _flumeRuns.Clear();
        foreach (var start in _active)
        {
            if (seen.Contains(start) || !GivesWater(_world.GetBlock(start))) continue;
            var net = WaterFlood([start], seen);
            var pumps = net.Where(p => GivesWater(_world.GetBlock(p))).ToList();
            double supply = pumps.Sum(p => WaterGiven(p, _world.GetBlock(p)));
            // Reihenfolge nach Abstand zu den Pumpen: noch einmal von allen Pumpen zugleich ausbreiten, nur innerhalb des Netzes
            var inNet = net.ToHashSet();
            var order = WaterFlood(pumps, new HashSet<BlockPos>(), inNet);
            var rank = new Dictionary<BlockPos, int>();
            for (int i = 0; i < order.Count; i++) rank[order[i].Pos] = order[i].Dist;
            var consumers = net.Where(p => rank.ContainsKey(p) && WaterNet.IsConsumer(_world.GetBlock(p)))
                .OrderBy(p => rank.GetValueOrDefault(p, int.MaxValue))
                .ThenBy(p => Facings.Base(_world.GetBlock(p)) is BlockIds.SteamEngine or BlockIds.SteamEngineLit ? 0 : 1)
                .ToList();
            double demand = consumers.Sum(p => WaterUse(p, _world.GetBlock(p))), left = supply;
            foreach (var p in consumers)
            {
                double use = WaterUse(p, _world.GetBlock(p));
                bool gets = supply > 0 && use <= left + 1e-9;
                if (gets)
                {
                    left -= use;
                    wet.Add(p);
                    if (Draft.IsFlume(_world.GetBlock(p))) _flumeRuns[p] = FlumeRuns(p, rank);
                }
                _water[p] = new WaterShare(supply, demand, gets ? use : 0);
            }
            ShareTaps(pumps, supply - left); // was aus dem Lager kam (Content/Pipeline)
            foreach (var p in net)
                _water.TryAdd(p, new WaterShare(supply, demand, 0));
        }
        _wet.Clear();
        _wet.UnionWith(wet);

        // Rieselrohre und Holzrinnen zeigen, ob Wasser darin ist.
        foreach (var p in _active.ToList())
        {
            ushort id = _world.GetBlock(p);
            if (id is not (BlockIds.Irrigator or BlockIds.IrrigatorWet) && !Draft.IsFlume(id)) continue;
            ushort want = Draft.IsFlume(id) ? _wet.Contains(p) ? (ushort)(BlockIds.FlumeWet + _flumeRuns.GetValueOrDefault(p)) : BlockIds.Flume
                : _wet.Contains(p) ? BlockIds.IrrigatorWet : BlockIds.Irrigator;
            if (want == id) continue;
            _world.SetByPlayer(p, want);
            BroadcastBlock(p, want);
        }
    }

    /// <summary>
    /// Wasserblöcke ab <paramref name="starts"/> über passende Anschlüsse, mit Abstand. Mit <paramref name="within"/> nur darin und nur, wohin das
    /// Wasser wirklich läuft (<see cref="RunsUp"/>).
    /// </summary>
    private List<BlockPos> WaterFlood(IEnumerable<BlockPos> starts, HashSet<BlockPos> seen) => WaterFlood(starts, seen, null).Select(n => n.Pos).ToList();

    private List<(BlockPos Pos, int Dist)> WaterFlood(IEnumerable<BlockPos> starts, HashSet<BlockPos> seen, HashSet<BlockPos>? within)
    {
        var list = new List<(BlockPos Pos, int Dist)>();
        foreach (var s in starts)
            if (seen.Add(s)) list.Add((s, 0));
        bool pressed = within is null || list.Exists(s => Facings.Base(_world.GetBlock(s.Pos)) == BlockIds.Pump);
        for (int i = 0; i < list.Count && list.Count < MaxMachineNet; i++)
        {
            var (p, dist) = list[i];
            ushort id = _world.GetBlock(p);
            foreach (var j in Draft.WaterJumps(_world, p, id)) // vom Schöpfrad in die Rinne schräg darüber
                if (!seen.Contains(j) && (within is null || within.Contains(j) && Draft.IsScoop(id)) && Loaded(j))
                {
                    seen.Add(j);
                    list.Add((j, dist + 1));
                }
            for (int d = 0; d < 6; d++)
            {
                if (d == 2 && within is not null && !RunsUp(id, pressed)) continue;
                var n = PowerNet.Step(p, d);
                if (seen.Contains(n) || !Loaded(n) || within is not null && !within.Contains(n)) continue;
                if (!WaterNet.Connects(id, d, _world.GetBlock(n))) continue;
                seen.Add(n);
                list.Add((n, dist + 1));
            }
        }
        return list;
    }

    /// <summary>Schritt 6, Teil 4: Wasser im Netz an diesem Block (nur Netze mit Pumpe), für Fenster und Tests.</summary>
    public WaterShare? WaterAt(BlockPos pos)
    {
        WaterShare? result = null;
        RunOnTick(() => result = _water.TryGetValue(pos, out var w) ? w : null);
        return result;
    }

    private static string Litres(double l) => $"{l:0.#} l/min";

    // ---------------- Maschinen ----------------

    /// <summary>Was die Maschine gerade herstellen kann (Eingang passt und reicht, Platz im Ergebnisfeld); sonst null.</summary>
    private static MachineRecipe? MachineRecipeNow(BlockContainer c)
    {
        foreach (int i in ContainerRules.InputSlots(c.Kind)) // der Elektroofen hat drei Eingänge, das erste Feld, das reicht, kommt dran
            if (!c.Slots[i].IsEmpty && Mechanics.RecipeFor(c.Kind, c.Slots[i].Id) is { } r && c.InputOf(r.Input) >= r.InputCount && ExtraIn(c, r) >= r.ExtraCount
                && Fits(c.Slots[ContainerRules.MachineOutSlot], r.Output, r.OutputCount)) return r;
        return null;
    }

    /// <summary>So viel liegt von der zweiten Zutat des Rezepts darin (0, wenn es keine hat).</summary>
    private static int ExtraIn(BlockContainer c, MachineRecipe r) =>
        r.ExtraCount > 0 && c.Slots[ContainerRules.MachineExtraSlot] is var extra && extra.Id == r.Extra ? extra.Count : 0;

    /// <summary>Mühle, Sägewerk, Drahtzieherei, Elektroofen: <paramref name="work"/> sind Sekunden bei voller Kraft oder vollem Strom.</summary>
    private static bool TickMachine(BlockContainer c, double work)
    {
        if (MachineRecipeNow(c) is not { } r)
        {
            bool had = c.Progress > 0;
            c.Progress = 0;
            return had;
        }
        if (work <= 0) return false;
        c.Progress += work / r.Seconds;
        if (c.Progress < 1) return true;
        c.Progress = 0;
        c.TakeInput(r.Input, r.InputCount);
        if (r.ExtraCount > 0) c.Slots[ContainerRules.MachineExtraSlot] = c.Slots[ContainerRules.MachineExtraSlot].WithCount(ExtraIn(c, r) - r.ExtraCount);
        PutOutput(c, ContainerRules.MachineOutSlot, r.Output, r.OutputCount);
        return true;
    }

    // ---------------- Bremse und Kupplung (Vintage-Treue 6) ----------------

    /// <summary>Bremse anziehen oder lösen.</summary>
    private void ToggleBrake(BlockPos pos, ushort id)
    {
        ushort now = PowerNet.Brake(PowerNet.BrakeAxis(id), !PowerNet.BrakeEngaged(id));
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
    }

    /// <summary>Kupplung ein- oder ausrücken; die Übertragungen daneben verbinden oder trennen.</summary>
    private void ToggleClutch(BlockPos pos, ushort id)
    {
        ushort now = id == BlockIds.Clutch ? BlockIds.ClutchEngaged : BlockIds.Clutch;
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
    }

    /// <summary>Übertragungen um diese Stelle (und an ihr) nach den Kupplungen daneben stellen.</summary>
    private void UpdateTransmissions(BlockPos pos)
    {
        for (int d = -1; d < 6; d++)
        {
            var n = d < 0 ? pos : PowerNet.Step(pos, d);
            if (!Loaded(n)) continue;
            ushort id = _world.GetBlock(n);
            if (!PowerNet.IsTransmission(id)) continue;
            ushort want = PowerNet.TransmissionFor(_world, n, id);
            if (want == id) continue;
            _world.SetByPlayer(n, want);
            BroadcastBlock(n, want);
        }
    }

    // ---------------- Hebel ----------------

    /// <summary>Hebel umlegen: öffnet oder schließt alle Türen, Falltüren, Zauntore und Hubtore im Würfel 3 × 3 × 3 um ihn.</summary>
    private void UseLever(PlayerSession s, BlockPos pos, ushort id)
    {
        bool on = id == BlockIds.Lever;
        ushort now = on ? BlockIds.LeverOn : BlockIds.Lever;
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
        foreach (var portal in PortalsAround(pos).Where(p => PlayerMayPass(s, p))) // ein verschlossenes Tor stellt nur, wer hindurch darf
        {
            MovePortal(portal, on);
            DoorByHand(portal.At, on); // der Türantrieb lässt sie vorerst so
        }
    }

    // ---------------- Anzeige im Fenster ----------------

    private string PowerText(BlockPos p)
    {
        if (!_power.TryGetValue(p, out var v)) return "Keine Verbindung zu einem Kraftnetz.";
        string text = $"Kraft: {v.Supply} erzeugt, {v.Demand:0.##} gebraucht";
        if (v.Supply <= 0) return text + " · steht still";
        if (v.Ratio <= 0) return text + " · gebremst";
        return v.Ratio < 1 ? text + $" · läuft mit {v.Ratio * 100:0} %" : text;
    }

    private string MechanicsInfo(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        switch (c.Kind)
        {
            case ContainerKind.PowerSource:
                return RotorInfo(c.Pos, id);
            case ContainerKind.Generator or ContainerKind.Battery or ContainerKind.Motor or ContainerKind.ElectricFurnace or ContainerKind.Fridge or ContainerKind.Charger
                or ContainerKind.SolderRobot or ContainerKind.SolarPanel
                or ContainerKind.Gantry or ContainerKind.Climate or ContainerKind.CellDrive or ContainerKind.Crafter:
                return ElectricInfo(c.Pos, id);
            case Content.PipeIds.TapBox:
                return TapInfo(c); // Content/Pipeline
            case Content.PipeIds.SenderBox or Content.PipeIds.ReceiverBox:
                return PostInfo(c);
            case ContainerKind.Freezer:
                return FreezerInfo(c);
            case ContainerKind.Lathe or ContainerKind.CasePress or ContainerKind.MillingMachine or ContainerKind.MachiningCenter:
                return MachineToolInfo(c);
            case ContainerKind.IceChest or ContainerKind.IceCabinet:
                return IceboxInfo(c);
            case ContainerKind.Barrel:
                return VesselInfo(c);
            case ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.WireDrawer:
                return PowerText(c.Pos); // was die Maschine macht, zeigt das Fenster als Bilder
            case ContainerKind.SteamHammer:
                return SteamHammerInfo(c);
            case ContainerKind.SteamBoiler:
                return BoilerInfo(c);
            case ContainerKind.BlastFurnace:
                return BlastInfo(c);
            case ContainerKind.SteamEngine when OnPipedSteam(c.Pos):
                return JoinInfo($"Gibt {SourcePower(c.Pos, id)} Kraft", $"{Steam.EngineSteam:0} Dampf aus der Leitung", PowerText(c.Pos));
            case ContainerKind.SteamEngine:
            {
                string water = NextToLiquid(c.Pos) ? "Wasser: daneben"
                    : _water.TryGetValue(c.Pos, out var w) && _wet.Contains(c.Pos) ? (c.Lit ? $"Wasser: {Litres(w.Got)} über Rohre" : "Wasser: über Rohre bereit")
                    : _water.TryGetValue(c.Pos, out w) ? $"Wasser fehlt: das Netz gibt {Litres(w.Supply)}, alle bräuchten {Litres(w.Demand)}"
                    : "Wasser fehlt";
                return JoinInfo(c.Lit ? $"Gibt {SourcePower(c.Pos, id)} Kraft" : "", water, PowerText(c.Pos));
            }
            case ContainerKind.Pump:
            {
                string flow = _water.TryGetValue(c.Pos, out var w) && w.Supply > 0
                    ? $"Das Netz fördert {Litres(w.Supply)}, die Abnehmer brauchen {Litres(w.Demand)}" + (w.Demand > w.Supply + 1e-9 ? " (zu wenig)" : "")
                    : "pumpt nicht";
                return (NextToLiquid(c.Pos) ? "Steht am Wasser" : "Kein Wasser daneben") + $" · Auslauf nach {Facings.Name(Facings.Of(id))} · " +
                       flow + " · " + PowerText(c.Pos);
            }
            case ContainerKind.Grabber:
                return $"Legt nach {Facings.Name(Facings.Of(id))} ab · " +
                       (c.Setting != 0 && ItemRegistry.Exists((ushort)c.Setting) ? $"Nur: {ItemRegistry.Get((ushort)c.Setting).Name}" : "Nimmt alles") +
                       " · " + PowerText(c.Pos);
            case ContainerKind.StoragePort:
                return WarehouseText(c.Pos) + (c.Setting != 0 && ItemRegistry.Exists((ushort)c.Setting)
                    ? $"\nHält in Behältern daneben {c.Setting2} × {ItemRegistry.Get((ushort)c.Setting).Name} vorrätig"
                    : "\nHält nichts vorrätig");
            case ContainerKind.StorageAlarm:
                return WarehouseText(c.Pos) + (c.Setting != 0 && ItemRegistry.Exists((ushort)c.Setting)
                    ? $"\nMeldet, wenn weniger als {c.Setting2} × {ItemRegistry.Get((ushort)c.Setting).Name} im Lager sind"
                    : "\nKeine Sorte gewählt");
            case ContainerKind.ControlBox:
                return ControlInfo(c);
            default:
                return "";
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: Kraft an dieser Stelle (erzeugt, gebraucht, Anteil).</summary>
    public (int Supply, double Demand, double Ratio) PowerAt(BlockPos pos)
    {
        (int, double, double) result = default;
        RunOnTick(() => result = _power.GetValueOrDefault(pos));
        return result;
    }

    /// <summary>Für Tests: ein Feld eines Blocks mit Inhalt füllen.</summary>
    public void PutInContainerForTest(BlockPos pos, int slot, ItemStack stack) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { } c && slot < c.Slots.Length) c.Slots[slot] = stack;
    });

    /// <summary>Für Tests: Inhalt eines Blocks mit Inhalt.</summary>
    public ItemStack[] ContainerSlotsForTest(BlockPos pos)
    {
        ItemStack[] result = [];
        RunOnTick(() => { if (ContainerAt(pos) is { } c) result = (ItemStack[])c.Slots.Clone(); });
        return result;
    }

    /// <summary>Für Tests: Einstellungen eines Blocks mit Inhalt setzen.</summary>
    public void SetContainerSettingForTest(BlockPos pos, int setting, int setting2) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { } c) { c.Setting = setting; c.Setting2 = setting2; }
    });

    /// <summary>Für Tests: einen Gegenstand fallen lassen; mit <paramref name="sinks"/> geht er im Wasser unter und bleibt am Grund.</summary>
    public void DropItemForTest(Vec3d at, ItemStack stack, double pickupAfter = 0) => RunOnTick(() => _entities.SpawnItem(at, stack, Vec3d.Zero, pickupAfter));

    /// <summary>Für den Probelauf: alles Lose wegräumen.</summary>
    public void ClearItemsForTest() => RunOnTick(() =>
    {
        foreach (var e in _entities.All.Where(e => e.Kind == Entities.EntityKind.Item && !e.Removed).ToList()) _entities.Remove(e);
    });

    /// <summary>Für Tests: wie viele Gegenstände dieser Sorte lose herumliegen.</summary>
    public int LooseItemCount(ushort id)
    {
        int n = 0;
        RunOnTick(() => n = _entities.All.Where(e => e.Kind == Entities.EntityKind.Item && !e.Removed && e.Item.Id == id).Sum(e => e.Item.Count));
        return n;
    }

    /// <summary>Für Tests: wo die losen Gegenstände dieser Sorte gerade liegen (Mitte, in Blöcken).</summary>
    public Vec3d[] LooseItemPositions(ushort id)
    {
        Vec3d[] at = [];
        RunOnTick(() => at = _entities.All.Where(e => e.Kind == Entities.EntityKind.Item && !e.Removed && e.Item.Id == id).Select(e => e.Body.Position).ToArray());
        return at;
    }

    /// <summary>Für Tests: mit welcher Drehzahl (Bogenmaß je Sekunde) die Bahn an diesem Band oder dieser Rolle läuft; 0, wenn sie steht.</summary>
    public float BeltSpeedForTest(BlockPos pos)
    {
        float speed = 0;
        RunOnTick(() => speed = _spin.GetValueOrDefault(pos));
        return speed;
    }

    /// <summary>Für Tests: einen Block mit Feuer anzünden (ohne Feuerbohrer).</summary>
    public void LightForTest(BlockPos pos) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c || c.Lit) return;
        if (c.Kind == ContainerKind.Bloomery)
        {
            StartBloomery(c);
            UpdateViewers(c);
            return;
        }
        if (c.Kind == ContainerKind.Stove)
        {
            if (LightStove(c)) UpdateViewers(c);
            return;
        }
        var fuel = c.Slots[ContainerRules.FuelSlot];
        if (fuel.IsEmpty) return;
        if (c.Kind == ContainerKind.Oven)
        {
            c.Lit = true;
            BurnWood(c);
            SetContainerBlock(c, BlockIds.ClayOvenLit);
            UpdateViewers(c);
            return;
        }
        c.Slots[ContainerRules.FuelSlot] = fuel.WithCount(fuel.Count - 1);
        c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(fuel.Id);
        if (c.Kind == ContainerKind.Campfire) c.BurningFuel = fuel.Id; // wie von Hand angezündet: Das erste Stück heizt schon wie sein Brennstoff
        c.Lit = true;
        SetContainerBlock(c, LitBlock(c, true));
    });
}
