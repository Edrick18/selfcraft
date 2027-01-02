using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Räume und ihre Wärme (<see cref="Thermal"/>, wie in RimWorld). Der Server merkt sich zu jedem gefragten Block seinen Raum (<see cref="Rooms"/>), damit
/// nicht jede Pflanze ihn neu sucht; ändert sich eine Wand oder geht etwas auf oder zu, sucht er neu, sonst nach <see cref="ClimateRoomSeconds"/>
/// Sekunden. Die Temperatur eines Raums wird nur nachgerechnet, wenn jemand danach fragt, dann für die ganze Zeit seither. Sie steht in
/// <see cref="_roomStates"/> und übersteht so das Neusuchen, das Speichern und lange Abwesenheit.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Wie warm ein Raum ist und bis wann (Spieltag) das gerechnet ist; NaN: noch nie.</summary>
    private sealed class RoomState
    {
        public double T = double.NaN, Day;
        public long Tick = -1;
    }

    /// <summary>Womit ein Raum Wärme tauscht, nach der Art zusammengezählt (Gewichte, siehe <see cref="Thermal"/>).</summary>
    private sealed class RoomFaces
    {
        /// <summary>Geschlossene Flächen nach draußen (Wände, Decke, Boden, zugemachte Türen); Fels darüber.</summary>
        public double Walls, Rock;

        /// <summary>Offen Stehendes und Löcher im Dach nach draußen.</summary>
        public double Air;

        /// <summary>Undichte Fenster und Läden: so viel Luft zieht bei mittlerem Wind durch ihre Ritzen (<see cref="EpochWindows.Draft"/>).</summary>
        public double Leaks;

        /// <summary>Was nach draußen geht, je Art (<see cref="HeatLoss"/>), für die Raumauskunft.</summary>
        public readonly double[] Losses = new double[(int)HeatLoss.Shutter + 1];

        /// <summary>Geschlossene Fläche nach draußen.</summary>
        public void Shut(HeatLoss kind, double weight, double leak = 0)
        {
            Walls += weight;
            Leaks += leak;
            Losses[(int)kind] += weight + leak;
        }

        /// <summary>Offenes nach draußen.</summary>
        public void Gap(HeatLoss kind, double weight)
        {
            Air += weight;
            Losses[(int)kind] += weight;
        }

        /// <summary>So viele geschlossene Blockflächen hat der Raum ringsum (für den Keller), davon so viele an gewachsener Erde oder Fels.</summary>
        public int Closed, Buried;

        /// <summary>Liegt der Raum überwiegend in der Erde (und nicht bloß auf ihr)?</summary>
        public bool Dug => Buried * 2 >= Closed;

        /// <summary>Räume daneben: durch Wände und durch Offenes.</summary>
        public readonly Dictionary<ClimateRoom, double> Rooms = new(), Open = new();

        public IEnumerable<ClimateRoom> Neighbors => Rooms.Keys.Concat(Open.Keys);
    }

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

        /// <summary>Kleinste freie Stelle: Unter ihr ist die Temperatur gemerkt, und dort wird die Luft draußen gemessen.</summary>
        public BlockPos Anchor;

        /// <summary>Säulen ohne Dach, und ob irgendetwas offen steht (dann zieht der Rauch hinaus).</summary>
        public int Holes;
        public bool Open;

        public RoomState State = new();
        public RoomFaces? Faces;

        /// <summary>Klimageräte darin; das erste gibt die Wunschtemperatur für alle.</summary>
        public List<BlockPos> Units = [];

        public List<BlockPos> Radiators = [];

        /// <summary>Läden, Vorhänge und Jalousien darin.</summary>
        public List<BlockPos> Covers = [];

        /// <summary>Feuer darin oder in seinen Wänden, auch kalte Herde (GameServer.RoomHeat.cs).</summary>
        public List<BlockPos> Heaters = [];

        /// <summary>Fässer und stehende Eimer darin, auch ohne Eis (<see cref="IceVessels"/>).</summary>
        public List<BlockPos> Vessels = [];

        /// <summary>Was darin raucht, ohne was unter einem eigenen Schornstein steht; die übrigen Schornsteine; Blöcke voller Rauch (GameServer.RoomSmoke.cs).</summary>
        public List<BlockPos> Smokers = [], Flues = [];
        public double Smoke;
        public long Smoked = -1;
        public int Top;
        public int[] Levels = [];
    }

    /// <summary>Freier Block → sein Raum (oder die Auskunft, dass dort keiner ist).</summary>
    private readonly Dictionary<BlockPos, ClimateRoom> _climateRooms = new();

    /// <summary>Temperatur je Raum, unter seiner kleinsten Stelle.</summary>
    private readonly Dictionary<BlockPos, RoomState> _roomStates = new();

    /// <summary>So lange gilt ein gefundener Raum, solange sich nichts rührt; am Rand des Geladenen kürzer.</summary>
    private const int ClimateRoomSeconds = 10, UnsureRoomSeconds = 1;

    /// <summary>Schritte eines Ackers, die weiter zurückliegen (Spieltage), sind nachgeholt: Dann war niemand da.</summary>
    private const double ClimatePastDays = 0.5;

    /// <summary>So viele Spieltage behält die Welt die Temperatur eines Raums, nach dem niemand mehr fragt.</summary>
    private const double RoomKeptDays = 30;

    private bool _airingNeighbor;

    /// <summary>Für Tests und den Probelauf: wie viele Räume gesucht wurden und wie lange das zusammen gedauert hat (ms).</summary>
    public (int Searches, double Milliseconds) RoomCostForTest { get; private set; }

    private void TickClimateRooms()
    {
        if (_climateRooms.Count == 0 || _tickCount % (3 * ClimateRoomSeconds * TicksPerSecond) != 0) return;
        // eine Weile länger als nötig: Ein Raum, der gleich wieder gefragt wird, bleibt gemerkt
        long old = _tickCount - 3 * ClimateRoomSeconds * TicksPerSecond;
        foreach (var p in _climateRooms.Where(kv => kv.Value.Until <= old).Select(kv => kv.Key).ToList()) _climateRooms.Remove(p);
    }

    /// <summary>Nach jeder Blockänderung: Räume neu suchen lassen, wenn hier eine Wand aufging oder zuging, etwas auf- oder zugemacht wurde oder ein Gerät dazukam.</summary>
    private void ClimateBlockChanged(BlockPos pos, ushort id)
    {
        if (_climateRooms.Count == 0) return;
        bool wall = Rooms.IsWall(id), cut = Chiseled.Is(id);
        HeaterChanged(pos, id);
        if (_climateRooms.TryGetValue(pos, out var room))
        {
            if (wall || cut || Estate.IsClimateUnit(id) != room.Units.Contains(pos) || Steam.IsRadiator(id) != room.Radiators.Contains(pos) || IceVessels.Of(id) is not null != room.Vessels.Contains(pos) || EpochWindows.IsCover(id) || room.Covers.Contains(pos)) room.Stale = true;
        }
        // Auch die Räume daneben neu: Eine andere Wand, eine Tür oder eine geschlossene Lücke ändern, was für sie gilt
        for (int d = 0; d < 6; d++)
        {
            var n = PowerNet.Step(pos, d);
            if (_climateRooms.TryGetValue(n, out var beside) && beside != room) beside.Stale = true;
            // ein Laden außen vor dem Fenster, auch einer, der eben abgenommen wurde
            if (Glazing.IsGlazed(_world.GetBlock(n)) && _climateRooms.TryGetValue(PowerNet.Step(n, d), out var behind)) behind.Stale = true;
        }
    }

    /// <summary>Der Raum um einen freien Block, gemerkt.</summary>
    private ClimateRoom ClimateRoomAt(BlockPos p)
    {
        bool before = _climateRooms.TryGetValue(p, out var known);
        if (before && !known!.Stale && known.Until > _tickCount) return known;
        // In einer offenen Tür oder Klappe: der Raum daneben
        if (Thermal.Shuts(_world.GetBlock(p)))
            foreach (int d in (int[])[0, 1, 4, 5])
                if (PowerNet.Step(p, d) is var side && !Thermal.Shuts(_world.GetBlock(side)) && !Rooms.IsWall(_world.GetBlock(side)) && ClimateRoomAt(side) is { IsRoom: true } next)
                    return next;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var room = new ClimateRoom();
        var scan = new RoomOpenings();
        // Unter freiem Himmel ist kein Raum: Das spart die Suche auf jedem offenen Acker
        bool? roof = RoofNear(p);
        if (roof == true && !Thermal.Shuts(_world.GetBlock(p))) room.Info = Rooms.Find(_world, p, room.Cells, room.Flues, scan);
        else room.Cells.Add(p);
        room.Unsure = roof is null || !room.IsRoom && room.Cells.Any(c => !Loaded(c));
        room.Until = _tickCount + (room.Unsure ? UnsureRoomSeconds : ClimateRoomSeconds) * TicksPerSecond;
        if (room.IsRoom)
        {
            room.Anchor = room.Cells.OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z).First();
            (room.Holes, room.Open) = (scan.Holes, scan.Holes > 0 || scan.Openings > 0);
            room.Greenhouse = Estate.IsGreenhouse(_world, room.Cells, GlassForTest);
            room.Units = room.Cells.Where(c => Estate.IsClimateUnit(_world.GetBlock(c))).OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z).ToList();
            room.Covers = [.. room.Cells.Where(c => EpochWindows.IsCover(_world.GetBlock(c)))];
            room.Radiators = [.. room.Cells.Where(c => Steam.IsRadiator(_world.GetBlock(c)))];
            FindHeaters(room, before ? known : null);
            room.State = StateOf(room, before ? known : null);
        }
        // Die Auskunft gilt für alles, was die Suche erfasst hat: So merkt es der ganze Platz, wenn sich eine Lücke schließt
        foreach (var c in room.Cells) _climateRooms[c] = room;
        RoomCostForTest = (RoomCostForTest.Searches + 1, RoomCostForTest.Milliseconds + System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        return room;
    }

    /// <summary>
    /// Die gemerkte Temperatur zu diesem Raum. Ein Raum, der eben erst zugebaut wurde, beginnt so warm wie draußen; einer, den der Server zum ersten
    /// Mal sieht, so warm, wie er auf Dauer ist.
    /// </summary>
    private RoomState StateOf(ClimateRoom room, ClimateRoom? before)
    {
        if (!_roomStates.TryGetValue(room.Anchor, out var state))
        {
            // Hat sich der Raum verändert, steht seine Temperatur unter einer anderen Stelle darin
            foreach (var c in room.Cells)
                if (_roomStates.Remove(c, out state)) break;
            if (state is null && before is { IsRoom: true }) state = new RoomState { T = before.State.T, Day = before.State.Day };
            if (state is null)
            {
                state = new RoomState();
                if (before is { Unsure: false }) (state.T, state.Day) = (Outdoor(room), _calendar.TotalDays);
            }
            _roomStates[room.Anchor] = state;
        }
        return state;
    }

    /// <summary>Liegt über dem Block oder ein paar Schritte daneben etwas, das einen Raum abschließt? Null, wenn dort nicht alles geladen ist.</summary>
    private bool? RoofNear(BlockPos p)
    {
        bool? here = RoofAbove(p);
        if (here != false) return here;
        foreach (int d in (int[])[0, 1, 4, 5])
            for (int k = 1; k <= 3; k++)
            {
                var n = new BlockPos(p.X + PowerNet.Dirs[d].X * k, p.Y, p.Z + PowerNet.Dirs[d].Z * k);
                if (Rooms.IsWall(_world.GetBlock(n))) break;
                if (RoofAbove(n) == true) return true;
            }
        return false;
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

    // ---------------- Flächen ----------------

    /// <summary>
    /// Höhe der natürlichen Oberfläche je Säule, gemerkt: Sie ändert sich nie, ist aber teuer, wenn die Gegend aus dem Spielstand kommt und nicht
    /// frisch erzeugt wurde. Ohne das kostete ein großer Saal bei jedem Neusuchen ein Zehntel einer Sekunde.
    /// </summary>
    private readonly Dictionary<(int X, int Z), int> _naturalSurface = new();

    private int NaturalSurface(int x, int z)
    {
        if (!_naturalSurface.TryGetValue((x, z), out int height)) _naturalSurface[(x, z)] = height = _world.Generator.SurfaceHeight(x, z);
        return height;
    }

    /// <summary>Liegt hier Gestein oder Erde unter der natürlichen Oberfläche?</summary>
    private bool Buried(BlockPos p) => Thermal.IsGround(_world.GetBlock(p)) && p.Y <= NaturalSurface(p.X, p.Z);

    private RoomFaces FacesOf(ClimateRoom room)
    {
        if (room.Faces is { } known) return known;
        var faces = new RoomFaces();
        if (room.Holes > 0) faces.Gap(HeatLoss.RoofHole, room.Holes * Thermal.Hole);
        foreach (var p in room.Cells)
        {
            ushort own = _world.GetBlock(p);
            for (int d = 0; d < 6; d++)
            {
                var n = PowerNet.Step(p, d);
                if (room.Cells.Contains(n)) continue;
                ushort id = _world.GetBlock(n);
                var beyond = PowerNet.Step(n, d);
                // Fensterladen vor einem Loch ohne Scheibe oder vor einem offenen Fenster: zu hält er etwa wie eine Tür, offen ist es ein offenes Fenster
                int shutter = EpochWindows.ShutterBetween(own, id, d);
                bool away = EpochWindows.Shuttered(_world, n, id, d);
                if (shutter > 0 && !Rooms.IsWall(id) || away)
                {
                    var far = Thermal.Shuts(id) ? beyond : n;
                    if (room.Cells.Contains(far) || Rooms.IsWall(_world.GetBlock(far))) continue;
                    if (shutter == 2 || away)
                    {
                        faces.Closed++;
                        if (!Neighbor(faces.Rooms, room, far, EpochWindows.ShutterHeat + EpochWindows.ShutterLeak, shutter: true)) faces.Shut(HeatLoss.Shutter, EpochWindows.ShutterHeat, EpochWindows.ShutterLeak);
                        continue;
                    }
                    if (!Thermal.Shuts(id))
                    {
                        if (!Neighbor(faces.Open, room, far, Thermal.OpenWindow, shutter: true)) faces.Gap(HeatLoss.OpenWindow, Thermal.OpenWindow);
                        continue;
                    }
                }
                if (Thermal.Shuts(id))
                {
                    double open = EpochWindows.OpenWeight(id);
                    if (room.Cells.Contains(beyond) || Rooms.IsWall(_world.GetBlock(beyond))) continue;
                    if (!Neighbor(faces.Open, room, beyond, open, shutter: true)) faces.Gap(Glazing.IsOpenVent(id) ? HeatLoss.Vent : Glazing.IsOpen(id) ? HeatLoss.OpenWindow : HeatLoss.OpenDoor, open);
                    continue;
                }
                bool ownFace = Shapes.Is(own) && Shapes.GapTo(_world, p, own, d) == 0;
                if (!ownFace && !Rooms.Closes(_world, n, id, new BlockPos(PowerNet.Dirs[d].X, PowerNet.Dirs[d].Y, PowerNet.Dirs[d].Z)) && !(Shapes.Is(id) && (Shapes.GapTo(_world, p, own, d) & Shapes.GapTo(_world, n, id, d ^ 1)) == 0)) continue; // ein Loch im Dach: zählt als Säule
                if (ownFace) beyond = n; // das Bauteil in der Zelle selbst ist die Wand
                else if (room.Cells.Contains(beyond)) continue; // Pfeiler, Zaunpfosten, Gerät mitten im Raum: dahinter ist derselbe Raum
                faces.Closed++;
                if (Buried(n)) faces.Buried++;
                // Zäune und Gatter halten keine Wärme; steht einer nur vor einer Wand oder auf dem Boden, zählt, was dahinter ist
                if ((Fences.Is(id) || Gates.IsFenceGate(id) || Content.JoineryIds.IsBars(id)) && !Rooms.IsWall(_world.GetBlock(beyond))) { faces.Gap(HeatLoss.Fence, Thermal.Fence); continue; }
                if (Doors.IsDoor(id) || Gates.Is(id) || BigGates.Is(id))
                {
                    if (!room.Cells.Contains(beyond) && !Rooms.IsWall(_world.GetBlock(beyond)) && !Neighbor(faces.Rooms, room, beyond, Thermal.ShutDoor, shutter: true)) faces.Shut(HeatLoss.Door, Thermal.ShutDoor);
                    continue;
                }
                bool thick = !ownFace && Rooms.IsWall(_world.GetBlock(beyond));
                if (!ownFace && EpochWindows.IsSheet(id) && PaneFace(faces, room, own, id, n, beyond, d, thick)) continue;
                var kind = !ownFace && EpochWindows.IsSheet(id) ? HeatLoss.Window : d == 2 ? HeatLoss.Roof : d == 3 ? HeatLoss.Floor : HeatLoss.Walls;
                if (d == 2) Ceiling(faces, room, n, thick, kind);
                else if (d == 3)
                {
                    if (!thick && !Neighbor(faces.Rooms, room, beyond, Thermal.Roof) && !DeepDown(beyond)) faces.Shut(kind, Thermal.Roof);
                }
                else if (thick)
                {
                    if (!Buried(n) && !Buried(beyond)) faces.Shut(EpochWindows.IsSheet(_world.GetBlock(beyond)) ? HeatLoss.Window : kind, Thermal.DoubleWall);
                }
                else if (!Neighbor(faces.Rooms, room, beyond, Thermal.Wall) && !DeepDown(beyond)) faces.Shut(kind, Thermal.Wall);
            }
        }
        return room.Faces = faces;
    }

    /// <summary>
    /// Ein geschlossenes Fenster mit eigenen Werten (<see cref="EpochWindows.Heat"/>, <see cref="EpochWindows.Leak"/>), allein oder hinter einer zweiten Lage, mit dem, was davor
    /// hängt. Falsch: gewöhnliches Glas ohne etwas davor, das rechnet wie eine einfache Wand.
    /// </summary>
    private bool PaneFace(RoomFaces faces, ClimateRoom room, ushort own, ushort id, BlockPos n, BlockPos beyond, int d, bool thick)
    {
        ushort next = _world.GetBlock(beyond);
        var inner = EpochWindows.CoverAt(own, d);
        var outer = thick ? (Heat: 1.0, Leak: 1.0, Name: "") : EpochWindows.CoverAt(next, d ^ 1);
        if (!EpochWindows.Is(id) && !(thick && EpochWindows.IsSheet(next) && EpochWindows.Is(next)) && inner.Name.Length + outer.Name.Length == 0) return false;
        // im Dach und im Boden zählt jede Fläche etwas weniger, wie bei Dach und Wand (Thermal)
        double lying = d is 2 or 3 ? Thermal.Roof / Thermal.Wall : 1, heat = EpochWindows.Heat(id), leak = EpochWindows.Leak(id);
        if (thick)
        {
            if (Buried(beyond)) return true;
            (heat, leak) = (EpochWindows.Behind(heat, EpochWindows.IsSheet(next) ? EpochWindows.Heat(next) : Thermal.Wall), System.Math.Min(leak, EpochWindows.IsSheet(next) ? EpochWindows.Leak(next) : 0));
            beyond = PowerNet.Step(beyond, d);
        }
        (heat, leak) = (heat * lying * inner.Heat * outer.Heat, leak * inner.Leak * outer.Leak);
        if (!Neighbor(faces.Rooms, room, beyond, heat + leak) && !DeepDown(beyond)) faces.Shut(HeatLoss.Window, heat, leak);
        return true;
    }

    /// <summary>Wodurch der Raum nach draußen am meisten Wärme verliert und welchen Anteil daran es hat (0 bis 1); im Keller und rundum im Warmen nichts.</summary>
    private (HeatLoss Kind, double Share) WorstLoss(ClimateRoom room)
    {
        if (!room.IsRoom || CellarNow(room) > 0) return default;
        var losses = FacesOf(room).Losses;
        double draft = DraftAt(room), leaks = FacesOf(room).Leaks, all = losses.Sum() + leaks * (draft - 1);
        int worst = 0;
        for (int i = 1; i < losses.Length; i++)
            if (losses[i] > losses[worst]) worst = i;
        return all <= 0 || losses[worst] <= 0 ? default : ((HeatLoss)worst, System.Math.Min(1, losses[worst] / System.Math.Max(all, losses[worst])));
    }

    /// <summary>Wie stark es gerade durch Ritzen zieht, 1 bei mittlerem Wind.</summary>
    private double DraftAt(ClimateRoom room) => EpochWindows.Draft(Rotors.WindAt(_world, room.Anchor.X, room.Anchor.Z));

    /// <summary>Weit unter der Oberfläche ist hinter einer Wand kein Wetter, außer in einer offenen Grube.</summary>
    private bool DeepDown(BlockPos p) => p.Y < NaturalSurface(p.X, p.Z) - 3 && !Rooms.SeesSky(_world, p);

    /// <summary>
    /// Was der Körper an einer Stelle spürt, die kein Raum ist oder in der er sich verkriecht: tief unter Fels und ohne Himmel etwa 15 °C, auch in Höhlen
    /// und Gängen; ab 3 Blöcken unter der gewachsenen Oberfläche allmählich, ab 8 ganz. Nur für den Körper: Vorräte in offenen Gängen stehen wie in
    /// RimWorld in der Luft von draußen (und Blauschimmel braucht die kalte Höhle).
    /// </summary>
    private double RockAir(BlockPos p, double air)
    {
        double deep = System.Math.Clamp((NaturalSurface(p.X, p.Z) - p.Y - 3) / 5.0, 0, 1);
        return deep > 0 && !Rooms.SeesSky(_world, p) ? air + (Thermal.RockTemperature - air) * deep : air;
    }

    /// <summary>Die Decke: Fels, ein Raum darüber oder das Dach.</summary>
    private void Ceiling(RoomFaces faces, ClimateRoom room, BlockPos n, bool thick, HeatLoss kind)
    {
        if (Buried(n) && Buried(n.Offset(0, 1, 0)) && Buried(n.Offset(0, 2, 0)))
        {
            faces.Rock += Thermal.Rock;
            return;
        }
        var over = n.Offset(0, 1, 0);
        for (int i = 0; i < 2 && Rooms.IsWall(_world.GetBlock(over)); i++) over = over.Offset(0, 1, 0);
        if (!Neighbor(faces.Rooms, room, over, thick ? Thermal.Roof / 2 : Thermal.Roof)) faces.Shut(kind, Thermal.Roof);
    }

    /// <summary>Liegt dort ein anderer Raum? Dann geht die Wärme dorthin. An Türen und Klappen (<paramref name="shutter"/>) wird immer gesucht.</summary>
    private bool Neighbor(Dictionary<ClimateRoom, double> into, ClimateRoom room, BlockPos p, double weight, bool shutter = false)
    {
        if (Rooms.IsWall(_world.GetBlock(p)) || room.Cells.Contains(p)) return false;
        // Hinter einer Wand unter freiem Himmel liegt kein Raum: Das spart bei einem großen Saal Hunderte Suchen draußen. Einen Raum mit halbem Dach
        // nebenan findet man an seiner Tür und an seinen überdachten Stellen.
        if (!shutter && !_climateRooms.ContainsKey(p) && RoofAbove(p) != true) return false;
        if (ClimateRoomAt(p) is not { IsRoom: true } other || other.State == room.State) return false;
        into[other] = into.GetValueOrDefault(other) + weight;
        return true;
    }

    // ---------------- Wärme ----------------

    /// <summary>Die Luft draußen am Raum.</summary>
    private double Outdoor(ClimateRoom room) => _testTemperature ?? AirTemperature(room.Anchor.X, room.Anchor.Y, room.Anchor.Z);

    /// <summary>Was ein Feuer oder die Glut an dieser Stelle gerade abgibt (Watt).</summary>
    private double HeaterWatts(BlockPos p)
    {
        ushort id = _world.GetBlock(p);
        if (Content.HearthIds.IsMass(id)) return TileStoveWatts(p);
        double watts = RoomHeat.Watts(id);
        return watts <= 0 && Stoves.Of(id) is { } stove && EmbersAt(p) ? RoomHeat.StoveWatts(stove) * RoomHeat.EmberShare : watts;
    }

    /// <summary>
    /// Wie gut der Raum gerade ein Keller ist, 0 bis 1: klein, ringsum Erde und Stein, ohne Himmelslicht (<see cref="RoomInfo.SoilWeight"/>: ein
    /// Holzverschlag hat 0,5 und ist keiner, ab 0,8 ist er ein ganzer – eine Holzdecke oder Tür macht ihn nicht unbrauchbar). Mit Feuer oder warmem
    /// Heizkörper darin ist er ein geheizter Raum wie jeder andere.
    /// </summary>
    private double CellarNow(ClimateRoom room) =>
        !room.Info.IsCellar || room.Greenhouse || room.Heaters.Any(p => HeaterWatts(p) > 0) || room.Radiators.Any(_steamed.Contains)
        || room.Units.Any(u => ClimateRuns(u) && ContainerAt(u) is { } c && ClimateTarget(c) > Farming.CellarTemperature) ? 0
        : System.Math.Clamp((room.Info.SoilWeight - 0.5) / 0.3, 0, 1);

    private List<HeatLink> LinksOf(ClimateRoom room, double outdoor, bool past = false)
    {
        var f = FacesOf(room);
        var links = new List<HeatLink>(4 + f.Rooms.Count);
        if (f.Air > 0) links.Add(new(f.Air, outdoor));
        if (f.Leaks > 0) links.Add(new(f.Leaks * (past ? 1 : DraftAt(room)), outdoor)); // durch Ritzen, mit dem Wind; für Vergangenes der mittlere
        foreach (var (other, weight) in f.Open) links.Add(new(weight, double.IsNaN(other.State.T) ? outdoor : other.State.T));
        bool warm = outdoor > Farming.CellarTemperature;
        if ((warm || f.Dug) && CellarNow(room) is > 0 and var cellar)
        {
            // Die Erde ringsum hält ihn: je besser gebaut, desto näher an 5 °C, nie wärmer als draußen, auch nicht unter einem geheizten Haus.
            // Kühlung wirkt obendrauf. Ist es draußen kälter und steht er nur auf dem Boden, ist er ein Haus aus Stein wie jedes andere.
            double ground = warm ? outdoor + (Farming.CellarTemperature - outdoor) * cellar : outdoor;
            links.Add(new(f.Closed * Thermal.Earth, ground));
            return links;
        }
        if (f.Walls > 0) links.Add(new(f.Walls, outdoor + (room.Greenhouse ? Estate.GreenhouseWarmth : 0))); // unter Glas heizt die Sonne
        if (f.Rock > 0) links.Add(new(f.Rock, Thermal.RockTemperature)); // tief im Fels etwa 15 °C, im Sommer wie im Winter
        foreach (var (other, weight) in f.Rooms) links.Add(new(weight, double.IsNaN(other.State.T) ? outdoor : other.State.T));
        return links;
    }

    /// <summary>
    /// Was den Raum heizt und kühlt. Für Vergangenes (<paramref name="past"/>) zählen nur Heizkörper und Klimageräte: Die laufen von allein weiter.
    /// </summary>
    private List<HeatSource> SourcesOf(ClimateRoom room, double outdoor, bool past)
    {
        var list = new List<HeatSource>();
        if (past) // ein Kachelofen wärmt weiter, wenn niemand da ist
            foreach (var p in room.Heaters)
                if (Content.HearthIds.IsMass(_world.GetBlock(p)) && HeaterWatts(p) is > 0 and var kept) list.Add(new(kept * Thermal.PowerPerWatt, Thermal.StoveTarget));
        if (!past)
        {
            foreach (var p in room.Heaters)
                if (HeaterWatts(p) is > 0 and var watts) list.Add(new(watts * Thermal.PowerPerWatt, Stoves.Of(_world.GetBlock(p)) is { HeatsHouse: true } || Content.HearthIds.IsMass(_world.GetBlock(p)) ? Thermal.StoveTarget : Thermal.FireMax));
            double ice = IceWatts(room);
            if (ice > 0) list.Add(new(-ice * Thermal.PowerPerWatt, RoomHeat.IceTarget));
            int players = _players.Values.Count(s => !s.Dead && !Spectating(s) && room.Cells.Contains(s.Position.ToBlockPos()));
            int animals = _entities.CountWhere(e => !e.Removed && e.Def is not null && room.Cells.Contains(e.Body.Position.ToBlockPos()));
            if (players + animals > 0) list.Add(new(players * Thermal.BodyHeat + animals * Thermal.AnimalHeat, Thermal.BodyHeatUpTo));
        }
        int steamed = room.Radiators.Count(_steamed.Contains);
        if (steamed > 0) list.Add(new(steamed * Thermal.HeaterPower, Steam.RadiatorTarget));
        int units = room.Units.Count(ClimateRuns);
        if (units > 0 && ContainerAt(room.Units[0]) is { } lead)
        {
            int target = ClimateTarget(lead);
            list.Add(new(units * Estate.ClimatePower, target));
            double hot = HotSideTemperature(room, outdoor);
            list.Add(new(-units * Estate.ClimatePower * System.Math.Clamp(1 - (hot - target) / Thermal.CoolerSpan, 0, 1), target));
        }
        list.Sort((a, b) => a.Target.CompareTo(b.Target));
        return list;
    }

    /// <summary>Die Luft des Raums bis jetzt nachrechnen, höchstens einmal je Takt.</summary>
    private void AirRoom(ClimateRoom room)
    {
        if (!room.IsRoom) return;
        var state = room.State;
        if (state.Tick == _tickCount && !double.IsNaN(state.T)) return;
        state.Tick = _tickCount;
        double outdoor = Outdoor(room), now = _calendar.TotalDays;
        if (double.IsNaN(state.T))
        {
            // So warm, wie er auf Dauer ist: Die Feuer brennen schon länger
            state.T = Thermal.Step(outdoor, 240, room.Info.Cells, LinksOf(room, outdoor), SourcesOf(room, outdoor, past: false));
            state.Day = now;
            return;
        }
        double hours = System.Math.Max(0, now - state.Day) * 24 * _options.FireSpeed;
        state.Day = now;
        if (hours <= 0) return;
        // Die Nachbarn zuerst, damit sie nicht stehen bleiben
        if (!_airingNeighbor)
        {
            _airingNeighbor = true;
            foreach (var other in FacesOf(room).Neighbors) AirRoom(other);
            _airingNeighbor = false;
        }
        var sources = SourcesOf(room, outdoor, past: false);
        var used = new double[sources.Count];
        double was = state.T;
        state.T = Thermal.Step(state.T, hours, room.Info.Cells, LinksOf(room, outdoor), sources, used);
        WasteHeat(room, sources, used, System.Math.Min(hours, 0.5), was);
    }

    /// <summary>Die Luft im Raum, null ohne Raum. Für Vergangenes (<paramref name="past"/>) die, die er bei der Luft draußen von damals auf Dauer hätte.</summary>
    private double? KeptClimate(ClimateRoom? room, double air, bool past = false)
    {
        if (room is not { IsRoom: true }) return null;
        AirRoom(room);
        if (!past) return room.State.T;
        return Thermal.Step(air, 240, room.Info.Cells, LinksOf(room, air, past: true), SourcesOf(room, air, past: true));
    }

    /// <summary>Temperatur an einer Pflanze: draußen die Luft, im Raum die des Raums.</summary>
    private double PlantTemperature(BlockPos plant, double? outside = null, bool past = false)
    {
        double air = outside ?? _testTemperature ?? AirTemperature(plant.X, plant.Y, plant.Z);
        return KeptClimate(RoomWith(plant), air, past) ?? air;
    }

    // ---------------- Speichern ----------------

    private List<double[]> SaveRoomTemperatures()
    {
        double now = _calendar.TotalDays;
        foreach (var p in _roomStates.Where(kv => double.IsNaN(kv.Value.T) || now - kv.Value.Day > RoomKeptDays).Select(kv => kv.Key).ToList()) _roomStates.Remove(p);
        return [.. _roomStates.Select(kv => new double[] { kv.Key.X, kv.Key.Y, kv.Key.Z, System.Math.Round(kv.Value.T, 3), kv.Value.Day })];
    }

    private void LoadRoomTemperatures(List<double[]> saved)
    {
        foreach (var r in saved)
            if (r is [var x, var y, var z, var t, var day] && double.IsFinite(t))
                _roomStates[new BlockPos((int)x, (int)y, (int)z)] = new RoomState { T = t, Day = day };
    }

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
            AirRoom(r);
            result = (r.IsRoom, r.Greenhouse, r.Units.Count, r.IsRoom ? r.State.T : 0, PlantTemperature(p));
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: die Luft des Raums setzen.</summary>
    public void SetRoomTemperatureForTest(BlockPos p, double t) => RunOnTick(() =>
    {
        if (RoomWith(p) is not { } room) return;
        (room.State.T, room.State.Day) = (t, _calendar.TotalDays);
    });

    /// <summary>Für Tests: womit der Raum an dieser Stelle Wärme tauscht.</summary>
    public (double Walls, double Air, double Rock, double Rooms, double Cellar)? RoomFacesForTest(BlockPos p)
    {
        (double, double, double, double, double)? result = null;
        RunOnTick(() =>
        {
            if (ClimateRoomAt(p) is not { IsRoom: true } room) return;
            var f = FacesOf(room);
            result = (f.Walls, f.Air, f.Rock, f.Rooms.Values.Sum() + f.Open.Values.Sum(), CellarNow(room));
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: wie viel durch Ritzen zieht (bei mittlerem Wind), was nach draußen geht und was davon am meisten.</summary>
    public (double Leaks, double Shut, HeatLoss Worst, double Share)? RoomLossForTest(BlockPos p)
    {
        (double, double, HeatLoss, double)? result = null;
        RunOnTick(() =>
        {
            if (ClimateRoomAt(p) is not { IsRoom: true } room) return;
            var (worst, share) = WorstLoss(room);
            result = (FacesOf(room).Leaks, FacesOf(room).Walls, worst, share);
        });
        return result;
    }

    /// <summary>Für Tests: freie Blöcke des Raums, wie sie die Heizung rechnet; 0 ohne Raum.</summary>
    public int RoomCellsForTest(BlockPos p)
    {
        int cells = 0;
        RunOnTick(() => cells = ClimateRoomAt(p) is { IsRoom: true } room ? room.Info.Cells : 0);
        return cells;
    }
}
