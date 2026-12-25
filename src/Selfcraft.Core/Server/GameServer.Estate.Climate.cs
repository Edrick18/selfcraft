using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Hof von allein“: Klimagerät und Gewächshaus. Der Server merkt sich zu jedem gefragten Block seinen Raum
/// (<see cref="Rooms"/>), damit nicht jede Pflanze ihn neu sucht. Ändert sich eine Wand oder eine Tür, sucht er neu, sonst nach
/// <see cref="ClimateRoomSeconds"/> Sekunden. Die Luft eines Raums mit Klimagerät steht im Behälter des Geräts (Temperature, Wunsch in Setting).
/// </summary>
public sealed partial class GameServer
{
    private sealed class ClimateRoom
    {
        public bool IsRoom => Info.IsRoom;
        public RoomInfo Info;

        /// <summary>Ein Teil der Umgebung ist nicht geladen: Ob hier ein Raum ist, weiß man noch nicht.</summary>
        public bool Unsure;
        public bool Greenhouse;
        public bool Stale;
        public long Until;
        public readonly HashSet<BlockPos> Cells = new();

        /// <summary>Klimageräte darin; das erste gibt die Wunschtemperatur für alle.</summary>
        public List<BlockPos> Units = [];

        /// <summary>Luft im Raum, solange ein Klimagerät darin steht.</summary>
        public double Temperature;
        public long Stepped = -1;

        /// <summary>Heizkörper darin (<see cref="Steam"/>) und um wie viel Grad sie die Luft erwärmt haben.</summary>
        public List<BlockPos> Radiators = [];
        public double Warmth;
        public long Heated = -1;

        /// <summary>Feuer darin oder in seinen Wänden, auch kalte Herde, und um wie viel Grad sie die Luft erwärmt haben (GameServer.RoomHeat.cs).</summary>
        public List<BlockPos> Heaters = [];

        /// <summary>Fässer und stehende Eimer darin, auch ohne Eis (<see cref="IceVessels"/>).</summary>
        public List<BlockPos> Vessels = [];
        public double Heat, Chill;
        public long Aired = -1;

        /// <summary>Was darin raucht, ohne was unter einem eigenen Schornstein steht; die übrigen Schornsteine; Blöcke voller Rauch (GameServer.RoomSmoke.cs).</summary>
        public List<BlockPos> Smokers = [], Flues = [];
        public double Smoke;
        public long Smoked = -1;
        public int Top;
        public int[] Levels = [];
    }

    /// <summary>Freier Block → sein Raum (oder die Auskunft, dass dort keiner ist).</summary>
    private readonly Dictionary<BlockPos, ClimateRoom> _climateRooms = new();

    /// <summary>So lange gilt ein gefundener Raum, solange sich nichts rührt; am Rand des Geladenen kürzer.</summary>
    private const int ClimateRoomSeconds = 10, UnsureRoomSeconds = 1;

    /// <summary>Schritte eines Ackers, die weiter zurückliegen (Spieltage), sind nachgeholt: Dann war niemand da.</summary>
    private const double ClimatePastDays = 0.5;

    private void TickClimateRooms()
    {
        if (_climateRooms.Count == 0 || _tickCount % (3 * ClimateRoomSeconds * TicksPerSecond) != 0) return;
        // eine Weile länger als nötig: Ein Raum, der gleich wieder gefragt wird, behält seine Wärme
        long old = _tickCount - 3 * ClimateRoomSeconds * TicksPerSecond;
        foreach (var p in _climateRooms.Where(kv => kv.Value.Until <= old).Select(kv => kv.Key).ToList()) _climateRooms.Remove(p);
    }

    /// <summary>Nach jeder Blockänderung: Räume neu suchen lassen, wenn hier eine Wand aufging oder zuging oder ein Klimagerät dazukam.</summary>
    private void ClimateBlockChanged(BlockPos pos, ushort id)
    {
        if (_climateRooms.Count == 0) return;
        bool wall = Rooms.IsWall(id), cut = Chiseled.Is(id);
        HeaterChanged(pos, id);
        if (_climateRooms.TryGetValue(pos, out var room))
        {
            if (wall || cut || Estate.IsClimateUnit(id) != room.Units.Contains(pos) || Steam.IsRadiator(id) != room.Radiators.Contains(pos) || IceVessels.Of(id) is not null != room.Vessels.Contains(pos)) room.Stale = true;
        }
        if (wall && !cut) return;
        // Eine Tür, die schon einmal offen stand, ist noch von damals gemerkt: Der Raum, der sich seither gebildet hat, ist ein anderer
        for (int d = 0; d < 6; d++)
            if (_climateRooms.TryGetValue(PowerNet.Step(pos, d), out var beside) && beside != room) beside.Stale = true;
    }

    /// <summary>Der Raum um einen freien Block, gemerkt.</summary>
    private ClimateRoom ClimateRoomAt(BlockPos p)
    {
        bool before = _climateRooms.TryGetValue(p, out var known);
        if (before && !known!.Stale && known.Until > _tickCount) return known;
        var room = new ClimateRoom();
        // Unter freiem Himmel ist kein Raum: Das spart die Suche auf jedem offenen Acker
        bool? roof = RoofAbove(p);
        if (roof == true) room.Info = Rooms.Find(_world, p, room.Cells, room.Flues);
        else room.Cells.Add(p);
        room.Unsure = roof is null || !room.IsRoom && room.Cells.Any(c => !Loaded(c));
        room.Until = _tickCount + (room.Unsure ? UnsureRoomSeconds : ClimateRoomSeconds) * TicksPerSecond;
        if (room.IsRoom)
        {
            room.Greenhouse = Estate.IsGreenhouse(_world, room.Cells, GlassForTest);
            room.Units = room.Cells.Where(c => Estate.IsClimateUnit(_world.GetBlock(c))).OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z).ToList();
            room.Radiators = [.. room.Cells.Where(c => Steam.IsRadiator(_world.GetBlock(c)))];
            room.Warmth = room.Radiators.Select(c => _containers.GetValueOrDefault(c)?.Timer ?? 0).DefaultIfEmpty(0).Max();
            FindHeaters(room, p, before ? known : null);
            var set = room.Units.Select(ContainerAt).FirstOrDefault(c => c is { Phase: 1 });
            room.Temperature = set?.Temperature ?? WarmedClimate(room, AirTemperature(p.X, p.Y, p.Z));
        }
        foreach (var c in room.Cells) _climateRooms[c] = room;
        return room;
    }

    /// <summary>Liegt über dem Block in Reichweite eines Raums etwas, das ihn abschließt? Null, wenn dort nicht alles geladen ist.</summary>
    private bool? RoofAbove(BlockPos p)
    {
        for (int y = p.Y + 1; y <= p.Y + Rooms.MaxSize && y < WorldConstants.WorldHeight; y++)
        {
            if (!_world.IsLoaded(p.X, y, p.Z)) return null;
            if (_world.GetBlock(p.X, y, p.Z) is var id && (Rooms.IsWall(id) || Chiseled.Is(id))) return true;
        }
        return Flues.LowestOver(_world, p) is not null; // gleich unter einem gemauerten Schacht: auch er schließt den Raum ab
    }

    /// <summary>Raum, in dem dieser Block steht oder an den er grenzt (eine Truhe ist für die Raumsuche selbst Wand); null ohne einen.</summary>
    private ClimateRoom? RoomWith(BlockPos p)
    {
        if (!Rooms.IsWall(_world.GetBlock(p))) return ClimateRoomAt(p) is { IsRoom: true } own ? own : null;
        for (int d = 0; d < 6; d++)
            if (PowerNet.Step(p, d) is var n && !Rooms.IsWall(_world.GetBlock(n)) && ClimateRoomAt(n) is { IsRoom: true } room) return room;
        return null;
    }

    /// <summary>
    /// Luft, die der Raum ohne Klimagerät hat, wenn draußen <paramref name="air"/> herrscht: unter Glas wärmer, im Keller zu 5 °C gezogen
    /// (<see cref="StoreClimate"/>), sonst wie draußen.
    /// </summary>
    private static double NaturalClimate(ClimateRoom room, double air) => room.Greenhouse ? air + Estate.GreenhouseWarmth
        : room.Info.IsCellar ? System.Math.Min(air + (Farming.CellarTemperature - air) * room.Info.SoilWeight, air) : air;

    /// <summary>
    /// Luft im Raum, wenn ihn ein Klimagerät, ein Heizkörper oder ein Glasdach anders hält als gewöhnlich, sonst null. Für Vergangenes
    /// (<paramref name="past"/>) zählt das Gerät nur, wenn es zuletzt lief: Dann gilt, dass es die ganze Zeit gelaufen ist; Feuer und Eis zählen dann
    /// nicht. Für einen Vorrat (<paramref name="store"/>) bleibt ein geheizter Keller so kühl, wie er mit dem Feuer eben noch ist; für Menschen und
    /// Pflanzen ist ein geheizter Raum nie kälter als draußen.
    /// </summary>
    private double? KeptClimate(ClimateRoom? room, double air, bool past = false, bool store = false)
    {
        if (room is null) return null;
        if (!past) AirRoom(room, air);
        if (room.Units.Count > 0 && (!past || room.Units.Any(ClimateRuns))) return room.Temperature;
        double warmed = WarmedClimate(room, air, past);
        if (room.Greenhouse || room.Units.Count > 0) return warmed;
        if (!past && IsIced(room, air)) return warmed;
        bool fire = !past && room.Heat > 0 && air < RoomHeat.FireTarget;
        if (!fire && !(room.Warmth > 0 && air < Steam.RadiatorTarget)) return null;
        return store && room.Warmth <= 0 ? warmed : System.Math.Max(air, warmed);
    }

    /// <summary>Temperatur an einer Pflanze: die Luft dort, unter Glas oder beim Klimagerät die des Raums.</summary>
    private double PlantTemperature(BlockPos plant, double? outside = null, bool past = false)
    {
        double air = outside ?? _testTemperature ?? AirTemperature(plant.X, plant.Y, plant.Z);
        return KeptClimate(RoomWith(plant), air, past) ?? air;
    }

    // ---------------- Klimagerät ----------------

    private bool ClimateRuns(BlockPos unit) => ContainerAt(unit) is { Kind: ContainerKind.Climate, Lit: true };

    private double ClimateUnitWatts(BlockPos p)
    {
        if (ContainerAt(p) is not { } c || ClimateRoomAt(p) is not { IsRoom: true } room) return Estate.ClimateIdleWatts;
        return Estate.ClimateWatts(WarmedClimate(room, AirTemperature(p.X, p.Y, p.Z)), ClimateTarget(c), room.Info.Cells, room.Units.Count);
    }

    /// <summary>Wunschtemperatur; ein frisch gesetztes Gerät weiß noch keine.</summary>
    private static int ClimateTarget(BlockContainer c) => c.Phase == 1 ? c.Setting : Estate.StartTarget;

    /// <summary>
    /// Das Gerät bekommt seinen Strom: Die Luft im Raum geht auf die Wunschtemperatur zu, ohne Strom langsam zurück, ohne geschlossenen Raum
    /// schnell. Mehrere Geräte in einem Raum helfen sich und haben denselben Wunsch.
    /// </summary>
    private void ServeClimate(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (ContainerAt(p) is not { } c) return;
        double air = AirTemperature(p.X, p.Y, p.Z);
        var room = ClimateRoomAt(p);
        if (c.Phase == 0) // frisch gesetzt: übernimmt den Wunsch eines Geräts, das schon im Raum steht
            (c.Phase, c.Setting, c.Temperature) = (1, room.Units.Select(ContainerAt).FirstOrDefault(o => o is { Phase: 1 })?.Setting ?? Estate.StartTarget, room.IsRoom ? room.Temperature : air);
        c.Lit = share.Enough;
        int facing = Modern.FacingOf(id);
        if (!room.IsRoom)
        {
            if (!room.Unsure) c.Temperature = Estate.Regulate(c.Temperature, air, Estate.OpenRate, dt);
            SetElectricBlock(p, id, Estate.ClimateBlock(facing, Estate.Standing(id), Estate.Heats(id), on: false));
            return;
        }
        if (ContainerAt(room.Units[0]) is { Phase: 1 } lead) c.Setting = lead.Setting;
        double natural = WarmedClimate(room, air), goal = Estate.ClimateGoal(natural, c.Setting, room.Info.Cells, room.Units.Count);
        if (room.Stepped != _workTick)
        {
            room.Stepped = _workTick;
            int runs = room.Units.Count(ClimateRuns);
            room.Temperature = Estate.Regulate(room.Temperature, Estate.ClimateGoal(natural, c.Setting, room.Info.Cells, runs), runs > 0 ? Estate.RegulateRate : Estate.DriftRate, dt);
        }
        c.Temperature = room.Temperature;
        bool works = System.Math.Abs(goal - natural) >= Estate.ClimateSlack;
        SetElectricBlock(p, id, Estate.ClimateBlock(facing, Estate.Standing(id), works ? goal > natural : Estate.Heats(id), share.Enough && works));
    }

    /// <summary>Wunschtemperatur aus dem Fenster, für alle Geräte im Raum.</summary>
    private void SetClimateTarget(BlockContainer c, int value)
    {
        value = System.Math.Clamp(value, Estate.MinTarget, Estate.MaxTarget);
        (c.Phase, c.Setting) = (1, value);
        foreach (var unit in ClimateRoomAt(c.Pos).Units)
            if (ContainerAt(unit) is { Kind: ContainerKind.Climate, Phase: 1 } other) other.Setting = value;
    }

    private string ClimateText(BlockPos p)
    {
        if (ContainerAt(p) is not { } c) return "";
        double air = AirTemperature(p.X, p.Y, p.Z);
        var room = ClimateRoomAt(p);
        if (!room.IsRoom) return "Kein geschlossener Raum";
        double target = ClimateTarget(c), goal = Estate.ClimateGoal(WarmedClimate(room, air), target, room.Info.Cells, room.Units.Count);
        string kind = room.Greenhouse ? "Gewächshaus" : "Raum";
        return $"{kind}, {room.Info.Cells} Blöcke: {Degrees(room.Temperature)}, draußen {Degrees(air)}"
            + (System.Math.Abs(goal - target) >= 1 ? $"\nSchafft hier höchstens {Degrees(goal)}" : "");
    }

    /// <summary>„−4 °C“, ohne „−0“.</summary>
    private static string Degrees(double t) => $"{System.Math.Round(t) + 0.0:0} °C".Replace('-', '−');

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: was als Glas gilt; null nimmt <see cref="Glazing.IsGlass"/>.</summary>
    public Func<ushort, bool>? GlassForTest { get; set; }

    /// <summary>Für Tests: Raum an dieser Stelle mit seiner Luft und was eine Pflanze dort spürt.</summary>
    public (bool IsRoom, bool Greenhouse, int Units, double Air, double Plant) ClimateAtForTest(BlockPos p)
    {
        (bool, bool, int, double, double) result = default;
        RunOnTick(() =>
        {
            var r = ClimateRoomAt(p);
            result = (r.IsRoom, r.Greenhouse, r.Units.Count, r.Temperature, PlantTemperature(p));
        });
        return result;
    }
}
