using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Strom (Epoche 7): Zweimal je Sekunde, nach Kraft und Wasser, sammelt der Server jedes Netz, verteilt den Strom
/// (<see cref="PowerGrid.Solve"/>), lädt und leert die Akkus und schaltet, was versorgt ist. Dynamo und Dampfgenerator geben, was
/// <see cref="ComputePower"/> an der Welle übrig gelassen hat; der Motor meldet dort an, wie viel Kraft fehlt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Zahlen eines ganzen Netzes, für die Fenster.</summary>
    public sealed class GridTotals
    {
        /// <summary>Was die Erzeuger geben könnten, was Geräte bekommen und wollen, was in die Akkus geht und aus ihnen kommt, was verloren geht.</summary>
        public double Made, Used, Wanted, Charging, FromBattery, Lost;

        /// <summary>Akkus im Netz und ihre Ladung in Wattsekunden.</summary>
        public int Batteries;
        public double Stored;
    }

    /// <summary>Anteil eines Blocks am Netz: Bedarf, Erhaltenes, Abgegebenes und was durch ihn hindurchgeht (Watt).</summary>
    public readonly record struct GridShare(double Want, double Got, double Given, double Carried, GridTotals Net)
    {
        /// <summary>Wie gut versorgt (0–1); ohne Bedarf 0.</summary>
        public double Ratio => Want <= 0 ? 0 : System.Math.Min(1, Got / Want);

        public bool Enough => Want > 0 && Got >= Want * Electrics.EnoughShare;
    }

    private readonly Dictionary<BlockPos, GridShare> _grid = new();

    /// <summary>Kraft, die für den Dynamo oder Dampfgenerator an dieser Stelle übrig ist, und Kraft, die der Motor hier geben soll.</summary>
    private readonly Dictionary<BlockPos, double> _spareForce = new(), _motorWants = new();

    /// <summary>Leere Akkus geben erst wieder etwas ab, wenn sie ein wenig geladen haben.</summary>
    private readonly HashSet<BlockPos> _drained = new();

    // ---------------- An der Welle (aus ComputePower) ----------------

    /// <summary>
    /// Nach der Rechnung eines Kraftnetzes: Was Maschinen und Widerstand übrig lassen, geht an Dampfgeneratoren und Dynamos (sie bremsen
    /// also nie eine Maschine). Was fehlt, sollen die Motoren geben.
    /// </summary>
    private void ShareShaft(IReadOnlyList<BlockPos> nodes, double supply, double motors, double demand, bool braked)
    {
        double spare = braked ? 0 : System.Math.Max(0, supply - demand);
        double missing = braked ? 0 : System.Math.Max(0, demand - (supply - motors));
        foreach (var part in (ElectricPart[])[ElectricPart.SteamGenerator, ElectricPart.Dynamo, ElectricPart.Motor])
            foreach (var p in nodes)
            {
                ushort id = _world.GetBlock(p);
                if (Electrics.PartOf(id) != part) continue;
                if (part == ElectricPart.Motor)
                {
                    // Der Widerstand leerer Achsen (ein paar Hundertstel) weckt den Motor nicht
                    double give = missing < 0.5 ? 0 : System.Math.Min(Electrics.MotorMaxForce, System.Math.Ceiling(missing));
                    missing -= give;
                    _motorWants[p] = give;
                    continue;
                }
                double max = part == ElectricPart.Dynamo ? Electrics.DynamoMaxForce : SteamForceAt(p, id);
                double take = System.Math.Min(spare, max);
                spare -= take;
                _spareForce[p] = take;
            }
    }

    /// <summary>Der Dampfgenerator arbeitet nur direkt an einer Dampfmaschine, die brennt und Wasser hat.</summary>
    private int SteamForceAt(BlockPos p, ushort id)
    {
        var engine = PowerNet.Step(p, PowerNet.FacingDir(Facings.Of(id)));
        return Facings.Base(_world.GetBlock(engine)) == BlockIds.SteamEngineLit && (HasWater(engine) || OnPipedSteam(engine)) ? Mechanics.SteamEnginePower : 0;
    }

    /// <summary>
    /// Kraft, die der Motor gerade an die Welle gibt: aus dem Strom, den er im letzten Durchgang bekam (die Kraft wird vor dem Strom
    /// gerechnet). Der Leerlauf zählt nicht.
    /// </summary>
    private int MotorForce(BlockPos p) => _grid.TryGetValue(p, out var g) ? (int)System.Math.Round(g.Got / Electrics.MotorWattsPerForce) : 0;

    // ---------------- Das Netz ----------------

    private void ComputeElectricity(double dt)
    {
        _grid.Clear();
        FindRelays();
        var seen = new HashSet<BlockPos>();
        foreach (var start in _active.ToList())
        {
            if (seen.Contains(start) || !Electrics.IsDevice(_world.GetBlock(start))) continue;
            RunGrid(PowerGrid.Component(_world, start, seen), dt);
        }
        ShowTransformers();
    }

    private void RunGrid(List<BlockPos> net, double dt)
    {
        var sources = new List<GridSource>();
        var loads = new List<GridLoad>();
        var totals = new GridTotals();
        AttachOpenRelays(net);
        Dictionary<BlockPos, double>? panels = null;
        foreach (var p in net)
        {
            ushort id = _world.GetBlock(p);
            switch (Electrics.PartOf(id))
            {
                case ElectricPart.Dynamo or ElectricPart.SteamGenerator or ElectricPart.Solar:
                    double watts = GeneratorWatts(p, id);
                    totals.Made += watts;
                    if (Chips.IsSolar(id)) (panels ??= new())[p] = watts;
                    else sources.Add(new GridSource(p, watts));
                    break;
                case ElectricPart.Battery when ContainerAt(p) is { } c:
                    double charge = c.Progress * Electrics.BatteryCapacity;
                    totals.Batteries++;
                    totals.Stored += charge;
                    if (!_drained.Contains(p)) sources.Add(new GridSource(p, System.Math.Min(Electrics.BatteryGiveWatts, charge / dt), Battery: true));
                    loads.Add(new GridLoad(p, System.Math.Min(Electrics.BatteryChargeWatts, (Electrics.BatteryCapacity - charge) / dt), Charging: true));
                    break;
                case ElectricPart.Relay:
                    loads.Add(new GridLoad(p, ModernWatts(p, id)));
                    break;
                default:
                    if (Electrics.IsDevice(id) && WantsWatts(p, id) is var want and > 0) loads.Add(new GridLoad(p, want));
                    break;
            }
        }
        if (panels is not null) sources.AddRange(PowerGrid.SolarFields(_world, panels));
        var flow = PowerGrid.Solve(_world, net, sources, loads);
        NoteTransformers(net, flow.High);
        foreach (var l in loads)
        {
            double got = flow.Got.GetValueOrDefault(l.Pos);
            if (l.Charging) totals.Charging += got;
            else { totals.Used += got; totals.Wanted += l.Watts; }
        }
        foreach (var s in sources)
            if (s.Battery) totals.FromBattery += flow.Given.GetValueOrDefault(s.Pos);
        totals.Lost = flow.Lost;
        foreach (var p in net) _grid[p] = new GridShare(0, 0, flow.Given.GetValueOrDefault(p), flow.Carried.GetValueOrDefault(p), totals);
        foreach (var l in loads) _grid[l.Pos] = _grid[l.Pos] with { Want = l.Watts, Got = flow.Got.GetValueOrDefault(l.Pos) };
        foreach (var p in net)
        {
            ushort id = _world.GetBlock(p);
            if (Electrics.PartOf(id) == ElectricPart.Battery) TickBattery(p, id, dt);
            else if (Electrics.IsDevice(id) && !Electrics.IsGenerator(id)) ServeDevice(p, id, _grid[p], dt);
        }
    }

    /// <summary>So viele Watt kann der Erzeuger gerade geben.</summary>
    private double GeneratorWatts(BlockPos p, ushort id) => Modern.Is(id) ? ModernWatts(p, id) : _spareForce.GetValueOrDefault(p)
        * (Electrics.PartOf(id) == ElectricPart.Dynamo ? Electrics.DynamoWattsPerForce : Electrics.SteamWattsPerForce);

    private void TickBattery(BlockPos p, ushort id, double dt)
    {
        if (ContainerAt(p) is not { } c) return;
        var share = _grid[p];
        double charge = System.Math.Clamp(c.Progress * Electrics.BatteryCapacity + (share.Got - share.Given) * dt, 0, Electrics.BatteryCapacity);
        if (charge < 1) charge = 0;
        c.Progress = charge / Electrics.BatteryCapacity;
        if (charge <= 0) _drained.Add(p);
        else if (c.Progress >= Electrics.BatteryWakeShare) _drained.Remove(p);
        SetElectricBlock(p, id, (ushort)(BlockIds.Battery + Electrics.BatteryLevel(charge)));
    }

    /// <summary>So viele Watt will dieses Gerät gerade.</summary>
    private double WantsWatts(BlockPos p, ushort id) => Electrics.PartOf(id) switch
    {
        _ when Modern.Is(id) => ModernWatts(p, id),
        _ when Content.Explore.ExploreIds.IsVersetzer(id) => VersetzerDraw(p, id), // Content/Explore
        _ when Content.HouseIds.IsPowered(id) => HouseWatts(p, id), // Paket House
        _ when Content.KilnIds.IsPowered(id) => WheelWatts(p), // Paket Kiln
        _ when Content.MusicIds.IsPowered(id) => DeckDraw(p), // Paket Music
        _ when Content.GameIds.IsPowered(id) => SetterUse(p), // Paket Games
        _ when Content.PantryIds.IsBrewer(id) => BrewerWatts(p, id), // Paket Pantry: Kaffeemaschine
        _ when Content.PipeIds.IsPowered(id) => Content.Tubes.Watts, // Paket Pipeline
        ElectricPart.Lamp => ElectricLamps.Placement(id).Top || ElectricLamps.IsSwitchedOff(id) ? 0 : ElectricLamps.Of(id)!.Watts,
        ElectricPart.Motor => System.Math.Max(Electrics.MotorIdleWatts, _motorWants.GetValueOrDefault(p) * Electrics.MotorWattsPerForce),
        ElectricPart.DoorDrive => Electrics.DoorDriveWatts,
        ElectricPart.Furnace => ElectricFurnaceWatts(p),
        ElectricPart.Fridge => Electrics.FridgeWatts,
        ElectricPart.Charger => ChargerWatts(p),
        ElectricPart.RadioBoard => Electrics.RadioWatts,
        ElectricPart.Stove => ElectricStoveWatts(p, id),
        _ => 0,
    };

    /// <summary>Das Gerät bekommt seinen Strom: schalten und arbeiten.</summary>
    private void ServeDevice(BlockPos p, ushort id, GridShare share, double dt)
    {
        switch (Electrics.PartOf(id))
        {
            case ElectricPart.Lamp:
                if (ElectricLamps.Placement(id).Top || ElectricLamps.IsSwitchedOff(id)) break; // schaltet der Fuß; von Hand aus bleibt aus
                SetElectric(p, id, share.Enough);
                if (ElectricLamps.OtherHalf(p, id) is { } head && ElectricLamps.Is(_world.GetBlock(head))) SetElectric(head, _world.GetBlock(head), share.Enough);
                break;
            case ElectricPart.Motor:
                SetElectric(p, id, share.Got >= Electrics.MotorIdleWatts * Electrics.EnoughShare);
                break;
            case ElectricPart.DoorDrive:
                SetElectric(p, id, share.Enough);
                TickDoorDrive(p, id, share.Enough);
                break;
            case ElectricPart.Furnace: ServeElectricFurnace(p, id, share, dt); break;
            case ElectricPart.Fridge: ServeFridge(p, id, share); break;
            case ElectricPart.Charger: ServeCharger(p, id, share, dt); break;
            case ElectricPart.Stove: ServeElectricStove(p, id, share, dt); break;
            case ElectricPart.Device when Content.Explore.ExploreIds.IsVersetzer(id): ServeVersetzer(p, id, share, dt); break;
            case ElectricPart.Device when Content.HouseIds.IsPowered(id): ServeHouse(p, id, share, dt); break;
            case ElectricPart.Device when Content.KilnIds.IsPowered(id): ServeWheel(p, share); break;
            case ElectricPart.Device when Content.MusicIds.IsPowered(id): ServeDeck(p, share); break;
            case ElectricPart.Device when Content.GameIds.IsPowered(id): ServeSetter(p, share); break;
            case ElectricPart.Device when Content.PantryIds.IsBrewer(id): ServeBrewer(p, id, share, dt); break;
            case ElectricPart.Device when Content.PipeIds.IsPowered(id): ServeBlower(p, id, share); break;
            case ElectricPart.Device: ServeModern(p, id, share, dt); break;
            default: SetElectric(p, id, share.Enough); break; // Funkbrett
        }
        if (_workTick % TicksPerSecond == 0 && _containers.TryGetValue(p, out var c)) UpdateViewers(c);
    }

    private void SetElectric(BlockPos p, ushort id, bool on) => SetElectricBlock(p, id, Electrics.With(id, on));

    private void SetElectricBlock(BlockPos p, ushort id, ushort now)
    {
        if (now == id) return;
        _world.SetByPlayer(p, now);
        BroadcastBlock(p, now);
    }

    // ---------------- Schalter, Halt, Setzen ----------------

    /// <summary>Schalter umlegen: Er trennt die Leitung oder schließt sie.</summary>
    private void TogglePowerSwitch(BlockPos pos, ushort id)
    {
        bool on = !Electrics.IsOn(id);
        SetElectric(pos, id, on);
        EmitSound(Audio.Sound.SwitchClick, pos.Center, 1, on ? 1.05f : 0.92f); // an klackt etwas heller
    }

    /// <summary>
    /// Kennung für Kabel, Lampen, Schalter und Türantrieb an dieser Stelle; null, wenn hier nichts hält (dann steht der Grund in
    /// <paramref name="refusal"/>). Andere Teile bleiben, wie sie sind.
    /// </summary>
    private ushort? ElectricPlaceFor(BlockPos pos, ushort item, int look, byte face, out string refusal)
    {
        refusal = "";
        switch (Electrics.PartOf(item))
        {
            case ElectricPart.Cable:
                refusal = "Das Kabel braucht Halt: Boden, Wand oder Decke.";
                return Cables.Place(_world, pos, item, look, face);
            case ElectricPart.Lamp:
                refusal = ElectricLamps.Refusal(item);
                if (ElectricLamps.Of(item) is { Tall: true })
                {
                    var above = pos.Offset(0, 1, 0);
                    if (!WorldConstants.IsInsideHeight(above.Y) || !BlockRegistry.Get(_world.GetBlock(above)).Replaceable) return null;
                }
                return ElectricLamps.Place(_world, pos, item, look, face);
            case ElectricPart.Pole:
                refusal = $"Der Strommast braucht {Overheads.PoleHeight} freie Blöcke übereinander auf festem Boden.";
                return PolePlaceFor(pos, look);
            case ElectricPart.Insulator:
                refusal = "Der Isolator braucht Halt: Wand, Decke oder Boden.";
                return InsulatorPlaceFor(pos, look, face);
            case ElectricPart.Switch or ElectricPart.DoorDrive:
                refusal = $"{BlockRegistry.Get(item).Name}: braucht eine feste Wand.";
                int clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
                foreach (int f in (int[])[clicked, look, look + 1, look + 3, look + 2])
                    if (f >= 0 && Cables.Carries(_world, PowerNet.Step(pos, PowerNet.FacingDir(f)), side: true, PowerNet.FacingDir(f))) return Facings.Make(Electrics.ItemOf(item), f);
                return null;
            default:
                return item;
        }
    }

    /// <summary>Der Kopf der Hoflampe kommt über den Fuß.</summary>
    private void PlaceElectricLampTop(BlockPos pos, ushort id)
    {
        if (ElectricLamps.Of(id) is not { Tall: true } kind || ElectricLamps.Placement(id).Top) return;
        ushort top = ElectricLamps.Make(kind, Mount.Floor, top: true);
        _world.SetByPlayer(pos.Offset(0, 1, 0), top);
        BroadcastBlock(pos.Offset(0, 1, 0), top);
    }

    /// <summary>Wird ein Teil der Hoflampe abgebaut, verschwindet der andere mit, ohne eigenen Fund.</summary>
    private void RemoveElectricLampPartner(BlockPos pos, ushort removed)
    {
        if (ElectricLamps.OtherHalf(pos, removed) is not { } other || ElectricLamps.Of(_world.GetBlock(other)) != ElectricLamps.Of(removed)) return;
        _world.SetByPlayer(other, BlockIds.Air);
        BroadcastBlock(other, BlockIds.Air);
    }

    /// <summary>Ohne Halt fallen Kabel, Schalter, Türantrieb, Lampen, Isolatoren und Masten als Gegenstand herunter.</summary>
    private void CheckElectricHold(BlockPos pos, ushort id)
    {
        if (Electrics.Holds(_world, pos, id)) return;
        // Hoflampe: Fehlt nur der Boden, fallen Fuß und Kopf als eine Lampe; fehlt der andere Teil, kam der Gegenstand schon aus ihm
        bool halved = ElectricLamps.OtherHalf(pos, id) is { } other && ElectricLamps.Of(_world.GetBlock(other)) != ElectricLamps.Of(id);
        RemoveElectricLampPartner(pos, id);
        RemovePole(pos, id);
        ModernRemoved(pos, id);
        _world.SetByPlayer(pos, BlockIds.Air);
        BroadcastBlock(pos, BlockIds.Air);
        if (!halved) DropFromBlock(pos, new ItemStack(Electrics.ItemOf(id), 1));
    }

    // ---------------- Anzeige ----------------

    private static string Watts(double w) => $"{w:0} W";

    /// <summary>Text im Fenster eines Strom-Teils: was er selbst tut, dann das Netz.</summary>
    private string ElectricInfo(BlockPos p, ushort id)
    {
        if (!_grid.TryGetValue(p, out var g)) return "Kein Strom.";
        string own = (Modern.Is(id) ? ModernText(p, id, g) : null) ?? Electrics.PartOf(id) switch
        {
            ElectricPart.Solar => $"Macht {Watts(GeneratorWatts(p, id))}",
            ElectricPart.Dynamo => _spareForce.GetValueOrDefault(p) is var f and > 0
                ? $"Macht {Watts(GeneratorWatts(p, id))} aus {f:0.#} Kraft" : "Steht still: an der Welle ist keine Kraft übrig",
            ElectricPart.SteamGenerator => _spareForce.GetValueOrDefault(p) > 0
                ? $"Macht {Watts(GeneratorWatts(p, id))}" : "Steht still: braucht direkt daneben eine Dampfmaschine mit Feuer und Wasser",
            ElectricPart.Battery => BatteryText(p, g),
            ElectricPart.Motor => MotorForce(p) is var m and > 0 ? $"Gibt {m} Kraft und braucht {Watts(g.Got)}" : g.Enough ? "Läuft leer" : "Kein Strom",
            ElectricPart.Furnace or ElectricPart.Fridge or ElectricPart.Charger => DeviceText(p, id, g),
            _ => g.Want <= 0 ? "Bereit" : g.Enough ? $"Braucht {Watts(g.Want)}" : $"Zu wenig Strom: {Watts(g.Got)} von {Watts(g.Want)}",
        };
        var n = g.Net;
        string net = $"Netz: {Watts(n.Made)} erzeugt, {Watts(n.Used)} verbraucht"
                     + (n.Charging >= 0.5 ? $", {Watts(n.Charging)} in Akkus" : n.FromBattery >= 0.5 ? $", {Watts(n.FromBattery)} aus Akkus" : "")
                     + (n.Lost >= 0.5 ? $", {Watts(n.Lost)} verloren" : "")
                     + (n.Wanted > n.Used + 0.5 ? $" · es fehlen {Watts(n.Wanted - n.Used)}" : "");
        return own + "\n" + net;
    }

    private string BatteryText(BlockPos p, GridShare g)
    {
        double share = _containers.TryGetValue(p, out var c) ? c.Progress : 0;
        double flow = g.Got - g.Given, charge = share * Electrics.BatteryCapacity;
        string text = $"Ladung: {share * 100:0} %";
        if (flow > 0.5) return text + $" · lädt mit {Watts(flow)}, voll in {Span((Electrics.BatteryCapacity - charge) / flow)}";
        if (flow < -0.5) return text + $" · gibt {Watts(-flow)}, reicht noch {Span(charge / -flow)}";
        return text;
    }

    private static string Span(double seconds) => seconds < 90 ? $"{seconds:0} s" : $"{seconds / 60:0} min";

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: Anteil dieses Blocks am Stromnetz, null ohne Netz.</summary>
    public GridShare? GridAt(BlockPos pos)
    {
        GridShare? result = null;
        RunOnTick(() => result = _grid.TryGetValue(pos, out var g) ? g : null);
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Ladung eines Akkus (0–1) setzen.</summary>
    public void SetBatteryForTest(BlockPos pos, double share) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.Battery } c) c.Progress = share;
        if (share >= Electrics.BatteryWakeShare) _drained.Remove(pos);
    });

    /// <summary>Für Tests und den Probelauf: Ladung eines Akkus (0–1), −1 ohne Akku.</summary>
    public double BatteryAt(BlockPos pos)
    {
        double result = -1;
        RunOnTick(() => { if (ContainerAt(pos) is { Kind: ContainerKind.Battery } c) result = c.Progress; });
        return result;
    }
}
