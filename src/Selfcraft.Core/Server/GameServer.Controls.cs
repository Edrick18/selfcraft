using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Steuerungen“ (<see cref="Controls"/>). Aufgerufen wird alles aus GameServer.Modern.cs.
///
/// <para><b>Steuerkasten:</b> ein Schalter in der Leitung, den eine Regel umlegt (<see cref="ControlRule"/>). Er braucht selbst Strom, auch
/// während er die Leitung trennt; darum hängt er dann als Endstück an dem Netz, das ihn speist (<see cref="AttachOpenRelays"/>). Ohne Strom
/// fällt er ab. Geprüft wird gestaffelt: jeder Kasten einmal je Sekunde, der Bewegungsmelder öfter.</para>
///
/// <para><b>Beregner:</b> hängt am Wassernetz und am Strom. Wasser nimmt er nur, wenn der Kopf Strom hat, Strom nur, wenn Wasser ankommt und
/// nichts friert; so hält einer, der steht, nichts zurück.</para>
/// </summary>
public sealed partial class GameServer
{
    private const int ControlTicks = TicksPerSecond, MotionTicks = 5;

    /// <summary>So lange (Takte) gilt eine Temperatur an einer Stelle; die Suche nach dem Raum ist teuer.</summary>
    private const int PlaceClimateTicks = 3 * TicksPerSecond;

    /// <summary>So oft (Takte) sieht ein Beregner nach, welche Äcker er erreicht, und so lange ruht er, wenn ihm das Wasser ausging.</summary>
    private const int SprinklerLookTicks = 5 * TicksPerSecond, SprinklerRestTicks = 5 * TicksPerSecond;

    private sealed class ControlState
    {
        /// <summary>Was der Fühler zuletzt gemessen hat; null, wenn es nichts zu messen gibt (kein Acker, kein Lager, kein Gegenstand).</summary>
        public double? Value;
        public bool Powered;

        /// <summary>Bewegungsmelder: wann zuletzt jemand da war.</summary>
        public long Seen = long.MinValue / 2;
    }

    private sealed class SprinklerRun
    {
        /// <summary>Hatte der Kopf beim letzten Mal Strom? Nur dann nimmt er Wasser.</summary>
        public bool Powered;
        public long RestUntil, LookAt;
        public List<BlockPos> Fields = [], Farms = [], Racks = []; // Pilzzucht: angelegte Stellen und Regale
        /// <summary>So lange lief er, seit er zuletzt die Regale genässt hat.</summary>
        public double RackSeconds;
    }

    private readonly Dictionary<BlockPos, ControlState> _controls = new();
    private readonly List<BlockPos> _openRelays = [];
    private readonly Dictionary<BlockPos, SprinklerRun> _sprinklers = new();
    private readonly Dictionary<BlockPos, (long At, double Temperature)> _placeClimate = new();

    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseControls(PlayerSession s, BlockPos pos, ushort id, bool sneak) => false; // das Fenster des Steuerkastens öffnet UseContainer

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceControls(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) => false;

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void ControlsPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void ControlsRemoved(BlockPos pos, ushort removed)
    {
        _sprinklers.Remove(pos);
        if (_controls.Remove(pos) || Controls.IsBox(removed)) DropContainerContents(pos); // die Regel geht mit
    }

    /// <summary>In jedem Takt.</summary>
    private void TickControls()
    {
        if (_controls.Count == 0) return;
        foreach (var p in _controls.Keys.Where(ControlIsDue).ToList()) RunControl(p);
        if (_workTick % (10 * TicksPerSecond) != 0) return;
        foreach (var p in _placeClimate.Where(c => _workTick - c.Value.At > 10 * PlaceClimateTicks).Select(c => c.Key).ToList()) _placeClimate.Remove(p);
    }

    /// <summary>Jeder Kasten hat seinen eigenen Takt in der Sekunde, damit nie alle auf einmal messen.</summary>
    private bool ControlIsDue(BlockPos p)
    {
        int every = Loaded(p) && _world.GetBlock(p) is var id && Controls.IsBox(id) && Controls.ConditionOf(id) == ControlCondition.Motion ? MotionTicks : ControlTicks;
        return (_workTick + (uint)(p.X * 7 + p.Y * 13 + p.Z * 3)) % every == 0;
    }

    /// <summary>So viele Watt will das Gerät (<see cref="ElectricPart.Device"/>) oder gibt der Erzeuger (<see cref="ElectricPart.Solar"/>).</summary>
    private double ControlsWatts(BlockPos p, ushort id)
    {
        if (Controls.IsBox(id)) return Controls.BoxWatts;
        return SprinklerSupply(p) > 0 && !Freezes(p) && _workTick >= SprinklerAt(p).RestUntil ? Controls.SprinklerWatts : 0;
    }

    /// <summary>Das Gerät bekommt seinen Strom, zweimal je Sekunde.</summary>
    private void ServeControls(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (Controls.IsSprinkler(id)) RunSprinkler(p, id, share, dt);
    }

    /// <summary>Erste Zeile im Fenster; null nimmt die gewöhnliche („Braucht 60 W“).</summary>
    private string? ControlsText(BlockPos p, ushort id, GridShare g) => null;

    // ---------------- Der Kasten im Netz ----------------

    /// <summary>Vor jeder Netzrechnung: welche Schaltkästen es gibt und welche davon die Leitung gerade trennen.</summary>
    private void FindRelays()
    {
        _openRelays.Clear();
        foreach (var p in _active)
        {
            ushort id = _world.GetBlock(p);
            if (Electrics.PartOf(id) != ElectricPart.Relay) continue;
            if (!Electrics.IsOn(id)) _openRelays.Add(p);
            if (Controls.IsBox(id)) _controls.TryAdd(p, new ControlState());
        }
    }

    /// <summary>
    /// Ein offener Kasten gehört zu keinem Netz (<see cref="PowerGrid.Component"/>), braucht aber Strom. Er hängt sich als Endstück an jedes,
    /// das ihn berührt, bis ihn eines versorgt; Strom geht durch ihn nicht.
    /// </summary>
    private void AttachOpenRelays(List<BlockPos> net)
    {
        if (_openRelays.Count == 0) return;
        var there = net.ToHashSet();
        foreach (var p in _openRelays)
            if (!(_grid.TryGetValue(p, out var g) && g.Enough) && PowerGrid.Links(_world, p, _world.GetBlock(p)).Any(there.Contains)) net.Add(p);
    }

    // ---------------- Die Regel ----------------

    /// <summary>Messen, das Lämpchen stellen, die Leitung schalten und bewegen, was daneben hängt.</summary>
    /// <param name="fresh">Die Regel ist neu: Was vorher galt, zählt an ihrer Grenze nicht.</param>
    private void RunControl(BlockPos p, bool fresh = false)
    {
        ushort id = Loaded(p) ? _world.GetBlock(p) : BlockIds.Air;
        if (!Controls.IsBox(id) || ContainerAt(p) is not { } c)
        {
            _controls.Remove(p);
            return;
        }
        if (!_controls.TryGetValue(p, out var state)) _controls[p] = state = new ControlState();
        var rule = ControlRule.Of(c.Setting, c.Setting2);
        state.Powered = _grid.TryGetValue(p, out var g) && g.Enough;
        state.Value = state.Powered ? Sense(p, rule, state) : null;
        bool met = state.Value is { } value && Controls.Holds(rule, value, !fresh && Controls.IsMet(id));
        bool on = state.Value is not null && met != rule.ThenOff;
        ushort now = Controls.Box(rule.Condition, met, on, Modern.FacingOf(id));
        if (on != Electrics.IsOn(id)) EmitSound(Sound.SwitchClick, p.Center, 0.6f, on ? 1.25f : 1.1f); // ein kleiner Schaltschütz
        SetElectricBlock(p, id, now);
        if (state.Value is not null) PullAround(p, c, on);
        // Das offene Fenster bekommt den neuen Messwert jede Sekunde. Der Bewegungsfühler misst öfter; alle anderen kommen nur einmal je Sekunde
        // hierher, in ihrem eigenen Takt (ControlIsDue), der überall in der Sekunde liegen kann
        if (now != id || fresh || rule.Condition != ControlCondition.Motion || _workTick % TicksPerSecond < MotionTicks) UpdateViewers(c);
    }

    /// <summary>
    /// Beim Umschalten wirkt der Kasten wie ein Hebel auf Türen, Falltüren, Zauntore und Hubtore um ihn und rückt Kupplungen ein (an) oder aus.
    /// Danach lässt er sie in Ruhe, bis er wieder umschaltet. Steht jemand im Weg, versucht er es beim nächsten Blick noch einmal.
    /// </summary>
    private void PullAround(BlockPos p, BlockContainer c, bool on)
    {
        // Phase: 0 frisch gesetzt, 1 aus und 2 an sind erledigt, 3 und 4 dasselbe, aber noch ist nicht alles so weit
        int want = on ? 2 : 1;
        if (c.Phase == want) return;
        bool settled = true;
        if (c.Phase != 0 || on) // frisch gesetzt und aus: nichts anfassen
        {
            foreach (var portal in PortalsAround(p))
            {
                if (PortalOpen(portal) != on && !(on && portal.Kind == PortalKind.Hatch && OnHatch(portal.At))) // nie unter jemandem
                {
                    MovePortal(portal, on);
                    DoorByHand(portal.At, on);
                }
                settled &= PortalOpen(portal) == on && (portal.Gate is null || MoveOf(portal.Gate) is null);
            }
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var q = p.Offset(dx, dy, dz);
                if (Loaded(q) && _world.GetBlock(q) is var id && PowerNet.IsClutch(id) && id == BlockIds.ClutchEngaged != on) ToggleClutch(q, id);
            }
        }
        c.Phase = settled ? want : want + 2;
    }

    /// <summary>Was der Fühler für diese Regel misst (<see cref="Controls.Holds"/>), null, wenn es nichts zu messen gibt.</summary>
    private double? Sense(BlockPos p, ControlRule rule, ControlState state)
    {
        switch (rule.Condition)
        {
            case ControlCondition.Light:
                return SkyLightAt(p) * _calendar.Daylight;
            case ControlCondition.Moisture:
                return SoilMoistureAround(p);
            case ControlCondition.Temperature:
                return PlaceTemperature(p);
            case ControlCondition.Stock:
                return rule.Item == 0 ? null : StockBeside(p, rule.Item);
            case ControlCondition.Clock:
                return _calendar.HourOfDay * 2;
            default:
                if (SomethingMoves(p)) state.Seen = _workTick;
                return System.Math.Min(999, (double)(_workTick - state.Seen) / TicksPerSecond);
        }
    }

    /// <summary>Tageslicht (0–15), das diese Stelle erreicht, wenn die Sonne hoch steht; Lampen zählen nicht.</summary>
    private int SkyLightAt(BlockPos p)
    {
        WorldLight(p); // hält den Ausschnitt frisch
        return _lightPatches.TryGetValue((p.X >> LightCoreShift, p.Y >> LightCoreShift, p.Z >> LightCoreShift), out var patch) ? patch.Region.SkyAt(p.X, p.Y, p.Z) : 0;
    }

    /// <summary>Feuchte des mittleren Ackers im Umkreis: Die Hälfte ist trockener, die andere feuchter. Null ohne Acker.</summary>
    private double? SoilMoistureAround(BlockPos p)
    {
        var all = new List<double>();
        for (int dy = -Controls.SoilHeight; dy <= Controls.SoilHeight; dy++)
        for (int dz = -Controls.SoilRadius; dz <= Controls.SoilRadius; dz++)
        for (int dx = -Controls.SoilRadius; dx <= Controls.SoilRadius; dx++)
        {
            var q = p.Offset(dx, dy, dz);
            if (!Loaded(q) || !Soil.IsFarmland(_world.GetBlock(q))) continue;
            all.Add(_soil.TryGetValue(q, out var st) ? st.Moisture : Farming.MoistureFromWater(Farming.WaterDistance(_world, q)));
        }
        if (all.Count == 0) return null;
        all.Sort();
        return all[all.Count / 2];
    }

    /// <summary>
    /// Temperatur an einer Stelle (°C): draußen die Luft; in einem Raum zieht der Keller sie gegen <see cref="Farming.CellarTemperature"/>,
    /// ein Herd heizt auf <see cref="Vitals.HeatedHouseMinimum"/>, und kälter als <see cref="Vitals.RoomMinimum"/> wird es darin nie.
    /// Gilt <see cref="PlaceClimateTicks"/> lang.
    /// </summary>
    private double PlaceTemperature(BlockPos p)
    {
        if (_placeClimate.TryGetValue(p, out var known) && _workTick - known.At < PlaceClimateTicks) return known.Temperature;
        double t = AirTemperature(p.X, p.Y, p.Z);
        // Klimagerät und Gewächshaus (GameServer.Estate.Climate.cs) gehen vor, auch unter den Mindestwert eines Raums
        if (KeptClimate(RoomWith(p), t) is { } kept)
        {
            _placeClimate[p] = (_workTick, kept);
            return kept;
        }
        var cells = new HashSet<BlockPos>();
        var room = Rooms.Find(_world, p, cells);
        if (room.IsRoom) t = UnkeptRoomAir(t, room, cells);
        _placeClimate[p] = (_workTick, t);
        return t;
    }

    /// <summary>
    /// Luft in einem Raum, den weder Klimagerät, Heizkörper, Feuer, Eis noch Glasdach anders halten (<see cref="KeptClimate"/>), bei
    /// <paramref name="air"/> draußen: Fühler am Steuerkasten und Info-Tafel rechnen damit.
    /// </summary>
    private double UnkeptRoomAir(double air, RoomInfo room, HashSet<BlockPos> cells)
    {
        if (room.IsCellar) air = System.Math.Min(air, air + (Farming.CellarTemperature - air) * room.SoilWeight);
        return System.Math.Max(air, cells.Any(HeatsRoom) ? Vitals.HeatedHouseMinimum : Vitals.RoomMinimum);
    }

    /// <summary>
    /// So viele Stück liegen in Truhen direkt am Kasten und, wenn eine davon oder ein Lagerteil daneben an Leitungen hängt, in deren ganzem
    /// Lager. Null, wenn nichts davon daneben ist.
    /// </summary>
    private long? StockBeside(BlockPos p, ushort item)
    {
        var counted = new HashSet<BlockPos>();
        var nodes = new HashSet<BlockPos>();
        long n = 0;
        for (int d = 0; d < 6; d++)
        {
            var q = PowerNet.Step(p, d);
            if (!Loaded(q) || nodes.Contains(q)) continue;
            var kind = ContainerRules.KindOf(_world.GetBlock(q));
            if (kind == ContainerKind.AutoHive && AutoHives.Unit(item) is not null && ContainerAt(q) is { } hive && counted.Add(q)) n += AutoHives.Count(hive, item);
            if (ContainerRules.IsPantry(kind) || kind is ContainerKind.BedChest or ContainerKind.Desk) Count(ContainerAt(q));
            if (!IsNode(q)) continue;
            var net = NetworkAt(q);
            nodes.UnionWith(net.Nodes);
            foreach (var c in net.Chests.Concat(net.Inputs).Concat(net.Outputs)) Count(c);
        }
        return counted.Count > 0 ? n : null;

        void Count(BlockContainer? c)
        {
            if (c is not null && counted.Add(c.Pos)) n += c.CountOf(item);
        }
    }

    /// <summary>Ist ein wacher Spieler oder ein Tier in Reichweite des Fühlers? Monster löst er nicht aus.</summary>
    private bool SomethingMoves(BlockPos p)
    {
        const double range2 = Controls.MotionRange * Controls.MotionRange;
        bool Near(Vec3d feet, double height) => (feet + new Vec3d(0, height / 2, 0) - p.Center) is var d && d.X * d.X + d.Y * d.Y + d.Z * d.Z <= range2;
        return _players.Values.Any(s => !s.Dead && s.SleepPos is null && Near(s.Position, Physics.PlayerBody.Height))
               || _entities.All.Any(e => !e.Removed && e.Def is { Category: not CreatureCategory.Monster } && Near(e.Body.Position, e.Body.Height));
    }

    /// <summary>Eine Stelle der Regel ändern. Was nicht passt, ändert nichts; das Fenster bekommt in jedem Fall den Stand des Servers.</summary>
    private void HandleControlEdit(PlayerSession s, ControlEditMsg m)
    {
        if (Opened(s) is not { Kind: ContainerKind.ControlBox } c) return;
        if (ControlRule.Of(c.Setting, c.Setting2).With(m.Field, m.Value) is { } rule)
        {
            c.Setting = rule.Setting;
            c.Setting2 = rule.Setting2;
            RunControl(c.Pos, fresh: true);
        }
        else UpdateViewers(c);
    }

    /// <summary>Zeile im Fenster: was der Fühler gerade misst.</summary>
    private string ControlInfo(BlockContainer c)
    {
        var rule = ControlRule.Of(c.Setting, c.Setting2);
        if (!_controls.TryGetValue(c.Pos, out var state) || !state.Powered) return "Kein Strom";
        double value = state.Value ?? 0;
        return rule.Condition switch
        {
            ControlCondition.Light => $"Tageslicht: {value:0} von {LightRegion.MaxLight}",
            ControlCondition.Moisture => state.Value is null ? "Kein Acker in der Nähe" : $"Acker: {value * 100:0} % feucht",
            ControlCondition.Temperature => $"Hier: {value:0.0} °C",
            ControlCondition.Stock => rule.Item == 0 ? "Kein Gegenstand gewählt" : state.Value is null ? "Keine Truhe und kein Lager daneben" : $"Da: {value:0} {HiveUnitBeside(c.Pos, rule.Item) ?? "Stück"}",
            ControlCondition.Clock => $"Uhr: {_calendar.ClockText}",
            _ => value <= Controls.MotionSeconds ? "Jemand ist da" : "Niemand da",
        };
    }

    // ---------------- Beregner ----------------

    private SprinklerRun SprinklerAt(BlockPos p)
    {
        if (!_sprinklers.TryGetValue(p, out var run)) _sprinklers[p] = run = new SprinklerRun();
        return run;
    }

    /// <summary>So viel fördern die Pumpen seines Wassernetzes (l/min); 0 ohne Pumpe.</summary>
    private double SprinklerSupply(BlockPos p) => _water.TryGetValue(p, out var w) ? w.Supply : 0;

    private bool Freezes(BlockPos p) => PlaceTemperature(p) <= Controls.SprinklerFrost;

    /// <summary>So viel Wasser braucht dieser Abnehmer gerade (Liter je Minute); ein Beregner ohne Strom oder im Frost nichts.</summary>
    private double WaterUse(BlockPos p, ushort id) =>
        OnPipedSteam(p) ? 0 : !Controls.IsSprinkler(id) || SprinklerAt(p).Powered ? WaterNet.Use(id) : 0;

    private void RunSprinkler(BlockPos p, ushort id, GridShare share, double dt)
    {
        var run = SprinklerAt(p);
        bool frost = Freezes(p), water = SprinklerSupply(p) > 0, before = run.Powered;
        run.Powered = share.Enough;
        // Das Wasser wird vor dem Strom gerechnet: Bekommt der Kopf eben erst Strom, kommt es beim nächsten Mal
        bool on = share.Enough && before && _wet.Contains(p);
        if (Modern.IsOn(id) && !on && !water) run.RestUntil = _workTick + SprinklerRestTicks; // sonst ginge er an einer knappen Pumpe im Takt an und aus
        var want = frost ? SprinklerWant.Warmth : !water ? SprinklerWant.Water : share.Enough && before ? SprinklerWant.MoreWater : SprinklerWant.Power;
        SetElectricBlock(p, id, Controls.SprinklerState(on, want));
        if (!on) return;
        if (_workTick >= run.LookAt)
        {
            run.LookAt = _workTick + SprinklerLookTicks;
            run.Fields = Controls.Watered(_world, p);
            (run.Farms, run.Racks) = RainsOn(p); // GameServer.ShroomFarm.Bags.cs
        }
        SprinkleFarms(run.Farms, dt);
        if ((run.RackSeconds += dt) >= 5)
        {
            SprinkleRacks(run.Racks, run.RackSeconds);
            run.RackSeconds = 0;
        }
        foreach (var field in run.Fields)
        {
            ushort soil = _world.GetBlock(field);
            if (!Soil.IsFarmland(soil)) continue;
            var st = SoilStateAt(field, soil);
            st.Moisture = System.Math.Min(1, st.Moisture + dt / Controls.SprinklerSeconds);
            st.Sprinkled = _calendar.TotalDays;
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: die Regel des Steuerkastens an dieser Stelle.</summary>
    public ControlRule ControlRuleForTest(BlockPos pos)
    {
        ControlRule rule = default;
        RunOnTick(() => { if (ContainerAt(pos) is { Kind: ContainerKind.ControlBox } c) rule = ControlRule.Of(c.Setting, c.Setting2); });
        return rule;
    }

    /// <summary>Für Tests und den Probelauf: dem Steuerkasten an dieser Stelle eine Regel geben.</summary>
    public void SetControlRuleForTest(BlockPos pos, ControlRule rule) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.ControlBox } c) return;
        c.Setting = rule.Setting;
        c.Setting2 = rule.Setting2;
        RunControl(pos, fresh: true);
    });

    /// <summary>Für Tests: Temperatur an einer Stelle, frisch gerechnet.</summary>
    public double PlaceTemperatureForTest(BlockPos pos)
    {
        double t = 0;
        RunOnTick(() => { _placeClimate.Remove(pos); t = PlaceTemperature(pos); });
        return t;
    }

    /// <summary>Für Tests und den Probelauf: Feuchte eines Ackers setzen.</summary>
    public void SetMoistureForTest(BlockPos pos, double moisture) => RunOnTick(() =>
    {
        if (Soil.IsFarmland(_world.GetBlock(pos))) SoilStateAt(pos, _world.GetBlock(pos)).Moisture = moisture;
    });
}
