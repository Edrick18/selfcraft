using System.Linq;
using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet alles, was sich im Kraftnetz dreht, als bewegte 3D-Modelle: Wasserräder und Windrotoren (Vintage-Treue 4), Achsen,
/// Winkelgetriebe und den Läuferstein der Handmühle (Vintage-Treue 5). Die Formen kommen aus <see cref="Models.Spinning"/>; das Netz
/// eines Teils wird einmal gebaut, je Bild ändert sich nur die Drehung. Wie schnell sich ein Netz dreht, rechnet das Spiel mit
/// denselben Regeln wie der Server aus der Welt (<see cref="PowerNet"/>), deshalb braucht es dafür keine Nachricht.
/// </summary>
public partial class RotorRenderer : Node3D
{
    private const double RecheckSeconds = 0.5;

    private readonly ChunkMap _world;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Spinner> _spinners = new();
    private HashSet<BeltLane> _lanes = new();
    private double _recheck;
    private int _lit; // Stand von LightSpots.Version, mit dem zuletzt gezeichnet wurde

    public RotorRenderer(ChunkMap world, WorldRenderer renderer)
    {
        _world = world;
        _renderer = renderer;
    }

    public int Count => _spinners.Count;

    /// <summary>Die Handmühle oder Honigschleuder, die der Spieler gerade von Hand dreht (sie dreht sich dann mit), oder null.</summary>
    public BlockPos? HandTurning
    {
        get => _handTurning;
        set
        {
            if (value != _handTurning) _recheck = 0; // gleich, nicht erst bei der nächsten Runde
            _handTurning = value;
        }
    }
    private BlockPos? _handTurning;

    /// <summary>Für den Probelauf: wie weit sich das Teil an dieser Stelle schon gedreht hat (Bogenmaß), oder null.</summary>
    public float? AngleAt(BlockPos pos) => _spinners.TryGetValue(pos, out var r) ? r.Angle : null;

    /// <summary>Wie weit das Teil an dieser Stelle um den Pfeil seines Anschlusses <paramref name="dir"/> gedreht ist (Bogenmaß).</summary>
    public float SpinAt(BlockPos pos, int dir) => _spinners.TryGetValue(pos, out var r) ? r.Angle * r.Turn * PowerNet.PortSign(r.Id, dir) : 0;

    /// <summary>Wie schnell sich das Teil an dieser Stelle dreht (Bogenmaß je Sekunde), oder null; danach laufen auch die Dauerklänge.</summary>
    public float? SpeedAt(BlockPos pos) => _spinners.TryGetValue(pos, out var r) ? r.Speed : null;

    /// <summary>Für den Probelauf: Drehsinn des Teils um den Pfeil seines Anschlusses <paramref name="dir"/> (±1), oder null.</summary>
    public int? TurnAt(BlockPos pos, int dir) => _spinners.TryGetValue(pos, out var r) ? r.Turn * PowerNet.PortSign(r.Id, dir) : null;

    /// <summary>Für den Probelauf: Ausschlag des Hammerstiels an dieser Stelle (Grad), oder null.</summary>
    public float? HelveAt(BlockPos pos) => _spinners.TryGetValue(pos, out var r) && PowerNet.IsHammer(r.Id) ? HelveMotion.Tilt(r.Angle) : null;

    /// <summary>Für den Probelauf: wie weit der erste angetriebene Teil an dieser Stelle gerade bewegt ist (Grad oder Pixel), oder null.</summary>
    public float? DrivenAt(BlockPos pos) => _spinners.TryGetValue(pos, out var r) && r.Driven.Count > 0 ? Drive.Value(r.Driven[0].Part, DrivenAngle(r)) : null;

    /// <summary>
    /// Förderband als Bahn: wie schnell die Bahn an dieser Stelle läuft (Drehzahl der treibenden Rolle, Bogenmaß je Sekunde; 0, wenn keine
    /// Rolle in der Reihe Kraft hat), oder null, wenn dort kein Band und keine Rolle liegt. Daraus trägt <see cref="Belt.Carry"/> den Spieler.
    /// </summary>
    public float? BeltSpeedAt(BlockPos pos) => _spinners.TryGetValue(pos, out var r) && Belt.IsLane(r.Id) ? r.Lane?.Speed ?? 0 : null;

    /// <summary>Für den Probelauf: wie weit die Bahn an dieser Stelle gelaufen ist (Bogenmaß, an allen Stücken der Reihe gleich), oder null.</summary>
    public float? BeltAngleAt(BlockPos pos) => _spinners.TryGetValue(pos, out var r) && Belt.IsLane(r.Id) ? r.Lane?.Angle ?? 0 : null;

    /// <summary>Wie weit die angetriebenen Teile des Blocks sind: bei Band und Rolle der Winkel der ganzen Bahn, sonst der des Blocks.</summary>
    private static float DrivenAngle(Spinner r) => Belt.IsLane(r.Id) ? r.Lane?.Angle ?? 0 : r.Angle;

    /// <summary>Ein von Hand getretener Blasebalg: je Stoß eine Umdrehung (Bogenmaß je Sekunde).</summary>
    private const float BellowsSpin = (float)(Math.PI * 2 / Blowing.StrokeSeconds);

    /// <summary>Tritt gerade jemand anders diesen Blasebalg?</summary>
    public Func<BlockPos, bool>? Trodden { get; set; }

    /// <summary>Hat dieser Block hier ein eigenes Teil (dreht oder wird bewegt)? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => PowerNet.Spins(id) || Metalwork.IsHandBellows(id) || Meadow.IsChurn(id) || Selfcraft.Core.Content.Wool.WoolIds.IsMain(id) || FieldMachines.IsSheave(id) || Selfcraft.Core.Content.SpanIds.IsStation(id);

    /// <summary>
    /// Eine Bahn aus Bändern und Rollen in einer Reihe: Alle Stücke teilen sich diesen Winkel und diese Drehzahl, damit die Leisten über die
    /// Nahtstellen hinweg im Takt bleiben, auch wenn die Bahn steht oder ein Stück dazukommt.
    /// </summary>
    private sealed class BeltLane
    {
        public float Angle { get; set; }
        public float Speed { get; set; }
    }

    private sealed class Spinner
    {
        public BeltLane? Lane { get; set; } // nur Band und Rolle: die Bahn, zu der das Stück gehört
        public ushort Id { get; set; }
        public int Mask { get; set; } // nur Bandrolle: welche Nachbarn sie hat (BandPath.Mask), davon hängt ab, welche Stücke des Riemens gerade sind
        public List<(MeshInstance3D Node, SpinPart Part)> Parts { get; } = new();
        public float Angle { get; set; }
        public float Speed { get; set; }
        public int Turn { get; set; } = 1; // Teil 3: Drehsinn aus dem Netz (PowerNet.Turning)
        public List<(MeshInstance3D Node, DrivenPart Part)> Driven { get; } = new(); // Teil 4/5: Stiel, Sägeblatt, Kolben, Rollen …
        public (int Sky, int Block) Light { get; set; } = (-1, -1);
        public bool Mirrored { get; set; } // Rad oder Rotor läuft andersherum: Schaufeln und Segel gespiegelt gebaut
        public int Beat { get; set; } = -1; // Teil G: welcher Schlag des Hammerstiels zuletzt fiel
        public float Puff { get; set; }     // Handmühle: Drehung seit dem letzten Mehlstaub
        public double Rub { get; set; }     // Handmühle: so lange klingt der letzte Reibelaut noch
        public MeshInstance3D? Frame { get; set; } // Lagerböcke eines Wasserrads (stehen still)
        public int Legs { get; set; } = -1; // wie tief ihre Beine reichen (Pixel)
        public double Spin { get; set; } = double.NaN; // Drehung im letzten Bild, für das Eintauchen der Schaufeln
    }

    /// <summary>Amboss-Umbau, Teil G: wie weit der Kopf eines Hammerwerks tiefer fallen darf, damit er aufliegt (Grad).</summary>
    public Func<BlockPos, ushort, float>? HelveDrop { get; set; }

    /// <summary>Amboss-Umbau, Teil G: Der Kopf eines Hammerwerks ist gerade aufgeschlagen (Ort und Kennung des Hammerwerks).</summary>
    public event Action<BlockPos, ushort>? HelveStruck;

    /// <summary>Ein Stempel eines Pochwerks ist gerade in den Trog gefallen (Ort der unteren Hälfte, Nummer des Stempels).</summary>
    public event Action<BlockPos, int>? StampFell;

    /// <summary>Alle Schöpfräder und Pochwerke (untere Hälfte), für ihr Wasser und das Erz im Trog.</summary>
    public IReadOnlyCollection<BlockPos> Works => _works;
    private readonly HashSet<BlockPos> _works = new();

    /// <summary>Alle Walzwerke (untere Hälfte); was sich an ihnen bewegt, zeichnet <see cref="RollingRenderer"/>.</summary>
    public IReadOnlyCollection<BlockPos> Mills => _mills;
    private readonly HashSet<BlockPos> _mills = new();

    /// <summary>Alle Honigschleudern; Korb und Kurbel zeichnet <see cref="HiveRenderer"/>.</summary>
    public IReadOnlySet<BlockPos> Extractors => _extractors;
    private readonly HashSet<BlockPos> _extractors = new();

    /// <summary>Alle Feldwinden und Umlenkrollen; Trommel, Seil und Mähmaschine zeichnet <see cref="FieldWinchRenderer"/>.</summary>
    public IReadOnlySet<BlockPos> Ropeways => _ropeways;
    private readonly HashSet<BlockPos> _ropeways = new();

    /// <summary>Alle Brückenwinden und Stationen der Seilbahn; Trommel und Seilscheibe zeichnet <see cref="SpanRenderer"/>.</summary>
    public IReadOnlySet<BlockPos> Spans => _spans;
    private readonly HashSet<BlockPos> _spans = new();

    /// <summary>Dreht dort gerade irgendjemand von Hand (Dreschmaschine)?</summary>
    public Func<BlockPos, ushort, bool>? Cranked { get; set; }

    /// <summary>Alle Butterfässer; ihren Stößel zeichnet <see cref="ChurnRenderer"/>.</summary>
    public IReadOnlySet<BlockPos> Churns => _churns;
    private readonly HashSet<BlockPos> _churns = new();

    /// <summary>Alle Spinnräder, Webstühle und Textilmaschinen (das Feld unten links); was sich an ihnen bewegt, zeichnet <see cref="WoolRenderer"/>.</summary>
    public IReadOnlySet<BlockPos> Wools => _wools;
    private readonly HashSet<BlockPos> _wools = new();

    /// <summary>Eine drehende Handmühle hat sich ein Stück weiter gedreht (ob sie dabei mahlt, weiß der Empfänger). Wahr: Der letzte Reibelaut klingt gerade aus.</summary>
    public event Action<BlockPos, bool>? QuernTurned;

    /// <summary>So lange (Sekunden) reicht ein Reibelaut des Läufersteins: An der schnellen Mühle lägen sonst vier und mehr übereinander.</summary>
    private const double RubSeconds = 1.05;

    /// <summary>So weit dreht der Läuferstein zwischen zwei Staubwölkchen (Bogenmaß).</summary>
    private const float QuernPuffAngle = 0.7f;

    /// <summary>Für den Probelauf: ist die Spindel dieser Handmühle zu sehen?</summary>
    public bool SpindleAt(BlockPos pos) => _spinners.TryGetValue(pos, out var r) && Selfcraft.Core.Content.Querns.Is(r.Id) && r.Parts.Count > 1 && r.Parts[1].Node.Visible;

    /// <summary>Ein laufender Blasebalg hat einen Atemzug getan.</summary>
    public event Action<BlockPos>? BellowsBlew;

    /// <summary>Alles, was sich gerade dreht, mit seiner Kennung (für die Dauerklänge).</summary>
    public IEnumerable<(BlockPos Pos, ushort Id)> Running =>
        _spinners.Where(s => s.Value.Speed > 0).Select(s => (s.Key, s.Value.Id));

    /// <summary>Eine Schaufel eines Wasserrads taucht an der Wasserfläche ein (wahr) oder auf.</summary>
    public event Action<double, double, double, bool>? PaddleCrossed;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Ein Chunk kam dazu: Antrieb oder Bahn können jetzt weiterreichen. Beim Laufen kommen viele nacheinander, darum nicht nach jedem einzelnen neu rechnen.</summary>
    public void OnChunkLoaded() => _recheck = Math.Min(_recheck, 0.2);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        var gone = new List<BlockPos>();
        foreach (var pos in _spinners.Keys)
            if (pos.Chunk == cp) gone.Add(pos);
        foreach (var pos in gone) Remove(pos);
    }

    /// <summary>Ein Block hat sich geändert: Teil anlegen, neu bauen (andere Stufe, Segel, Ausrichtung) oder entfernen.</summary>
    public void Refresh(BlockPos pos) => Refresh(pos, true);

    private void Refresh(BlockPos pos, bool neighbours)
    {
        ushort id = _world.GetBlock(pos);
        _recheck = 0; // Netz hat sich vielleicht geändert: Geschwindigkeiten gleich neu rechnen
        bool wasLane = _spinners.TryGetValue(pos, out var before) && Belt.IsLane(before.Id);
        if (!Wants(id))
        {
            Remove(pos);
            if (neighbours && wasLane) RefreshRollersAround(pos);
            return;
        }
        if (!_spinners.TryGetValue(pos, out var r))
        {
            r = new Spinner();
            _spinners[pos] = r;
        }
        // Förderband als Bahn: eine Rolle sieht anders aus, je nachdem, was neben ihr in der Bahn liegt (Ende, Schräge, waagerecht)
        int mask = Belt.IsRoller(id) ? BandPath.MaskAt(_world, pos.X, pos.Y, pos.Z, id) : 0;
        if (r.Id != id || r.Mask != mask || (r.Parts.Count == 0 && r.Driven.Count == 0))
        {
            r.Frame?.QueueFree();
            r.Frame = null;
            r.Spin = double.NaN;
            foreach (var (node, _) in r.Parts) node.QueueFree();
            r.Parts.Clear();
            foreach (var (node, _) in r.Driven) node.QueueFree();
            r.Driven.Clear();
            foreach (var part in Belt.IsRoller(id) ? Models.Driven(id, mask) : Models.Driven(id))
            {
                var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(node);
                r.Driven.Add((node, part));
            }
            foreach (var part in Models.Spinning(id))
            {
                var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(node);
                r.Parts.Add((node, part));
            }
        }
        r.Id = id;
        r.Mask = mask;
        if (Draft.HasWorksShaft(id)) _works.Add(pos);
        else _works.Remove(pos);
        if (Rolling.HasShaft(id)) _mills.Add(pos);
        else _mills.Remove(pos);
        if (Hives.IsExtractor(id)) _extractors.Add(pos);
        else _extractors.Remove(pos);
        if (Meadow.IsChurn(id)) _churns.Add(pos);
        else _churns.Remove(pos);
        if (Selfcraft.Core.Content.Wool.WoolIds.IsMain(id)) _wools.Add(pos);
        else _wools.Remove(pos);
        if (FieldMachines.IsWinch(id) || FieldMachines.IsSheave(id)) _ropeways.Add(pos);
        else _ropeways.Remove(pos);
        if (Selfcraft.Core.Content.SpanIds.IsWinch(id) || Selfcraft.Core.Content.SpanIds.IsStation(id)) _spans.Add(pos);
        else _spans.Remove(pos);
        r.Light = (-1, -1);
        Rebuild(pos, r);
        if (neighbours && (wasLane || Belt.IsLane(id))) RefreshRollersAround(pos);
    }

    /// <summary>Förderband als Bahn: Neben einem geänderten Stück der Bahn (auch einer Schräge) können Rollen liegen, deren Form von ihm abhängt; sie bauen sich neu, wenn sich ihre Nachbarn geändert haben.</summary>
    private void RefreshRollersAround(BlockPos pos)
    {
        for (int dir = 0; dir < 4; dir++)
        {
            var (dx, dz) = Facings.Dir(dir);
            for (int dy = -1; dy <= 1; dy++)
            {
                var p = pos.Offset(dx, dy, dz);
                if (_spinners.TryGetValue(p, out var n) && Belt.IsRoller(n.Id) && BandPath.MaskAt(_world, p.X, p.Y, p.Z, n.Id) != n.Mask) Refresh(p, false);
            }
        }
    }

    private void Remove(BlockPos pos)
    {
        if (!_spinners.Remove(pos, out var r)) return;
        _works.Remove(pos);
        _mills.Remove(pos);
        _extractors.Remove(pos);
        _churns.Remove(pos);
        _wools.Remove(pos);
        _ropeways.Remove(pos);
        _spans.Remove(pos);
        foreach (var (node, _) in r.Parts) node.QueueFree();
        foreach (var (node, _) in r.Driven) node.QueueFree();
        r.Frame?.QueueFree();
    }

    public override void _Process(double delta)
    {
        _recheck -= delta;
        if (_recheck <= 0)
        {
            _recheck = RecheckSeconds;
            // Rollen, deren Nachbarn jetzt (nachgeladen) andere sind: neu bauen
            foreach (var (pos, r) in _spinners.Where(s => Belt.IsRoller(s.Value.Id) && BandPath.MaskAt(_world, s.Key.X, s.Key.Y, s.Key.Z, s.Value.Id) != s.Value.Mask).ToList())
                Refresh(pos, false);
            UpdateSpeeds();
            foreach (var (pos, r) in _spinners) Rebuild(pos, r);
        }
        // nebenher ist anderes Licht herausgekommen (eine Fackel daneben, ein neues Dach): gleich zeigen, nicht erst bei der nächsten Runde
        else if (_lit != LightSpots.Of(_world).Version)
            foreach (var (pos, r) in _spinners) Rebuild(pos, r);
        _lit = LightSpots.Of(_world).Version;
        // Förderband als Bahn: jede Bahn einmal weiterdrehen, alle ihre Stücke zeichnen denselben Winkel
        foreach (var lane in _lanes) lane.Angle = (lane.Angle + lane.Speed * (float)delta) % (MathF.PI * 4);
        foreach (var (pos, r) in _spinners)
        {
            // Schritt 6: nach zwei Umdrehungen umbrechen, damit Teile mit halber Übersetzung (Greifarm, Ziehtrommel) ihren ganzen Weg gehen
            float before = r.Angle;
            r.Angle = (r.Angle + r.Speed * (float)delta) % (MathF.PI * 4);
            if (r.Speed == 0 && Metalwork.IsHandBellows(r.Id) && before % MathF.Tau > 0.01f) // losgelassen: er sinkt zusammen und bleibt zu
                r.Angle = (int)((before + BellowsSpin * (float)delta) / MathF.Tau) > (int)(before / MathF.Tau) ? 0 : before + BellowsSpin * (float)delta;
            Place(pos, r);
            Paddle(pos, r);
            if (Draft.IsStampMill(r.Id)) Stamps(pos, r);
            if (r.Rub > 0) r.Rub -= delta;
            if (Selfcraft.Core.Content.Querns.Is(r.Id) && r.Speed > 0 && (r.Puff += r.Speed * (float)delta) >= QuernPuffAngle)
            {
                r.Puff = 0;
                bool rubs = r.Rub <= 0;
                if (rubs) r.Rub = RubSeconds;
                QuernTurned?.Invoke(pos, rubs);
            }
            if (Metalwork.IsBellows(r.Id) && r.Speed > 0)
            {
                // Ton: je Atemzug einmal
                int breath = (int)(r.Angle / MathF.Tau);
                if (breath != r.Beat && r.Beat >= 0) BellowsBlew?.Invoke(pos);
                r.Beat = breath;
            }
            if (!PowerNet.IsHammer(r.Id)) continue;
            int beat = HelveMotion.Beat(r.Angle);
            if (beat != r.Beat && r.Beat >= 0 && r.Speed > 0) HelveStruck?.Invoke(pos, r.Id);
            r.Beat = beat;
        }
    }

    /// <summary>Welcher Stempel des Pochwerks ist seit dem letzten Bild im Trog aufgeschlagen?</summary>
    private void Stamps(BlockPos pos, Spinner r)
    {
        int beats = 0;
        for (int s = 0; s < StampMotion.Stamps; s++)
        {
            int beat = StampMotion.Beat(r.Angle, s), before = r.Beat >> s * 4 & 15;
            if (r.Beat >= 0 && beat != before && r.Speed > 0) StampFell?.Invoke(pos, s);
            beats |= beat << s * 4;
        }
        r.Beat = beats;
    }

    /// <summary>Taucht seit dem letzten Bild eine Schaufel (oder ein Schöpftopf) ein oder auf?</summary>
    private void Paddle(BlockPos pos, Spinner r)
    {
        var wheel = Rotors.State(r.Id);
        bool scoop = Draft.IsScoop(r.Id);
        if (!wheel.IsWater && !scoop) return;
        double spin = r.Angle * r.Turn;
        if (r.Speed > 0 && !double.IsNaN(r.Spin) && PaddleCrossed is { } crossed)
        {
            if (scoop) Draft.ScoopCrossings(_world, pos, r.Id, r.Spin, spin, crossed);
            else WaterWheels.Crossings(_world, pos, wheel, r.Spin, spin, crossed);
        }
        r.Spin = spin;
    }

    /// <summary>Jedes Netz dreht mit einer Geschwindigkeit (<see cref="PowerNet.Speeds"/>, hinter einem großen Zahnrad schneller oder langsamer); die von Hand gedrehte Mühle mindestens so schnell wie die Hand.</summary>
    private void UpdateSpeeds()
    {
        var seen = new HashSet<BlockPos>();
        foreach (var (pos, s) in _spinners)
        {
            if (Metalwork.IsHandBellows(s.Id))
            {
                s.Speed = HandTurning == pos || Trodden?.Invoke(pos) == true ? BellowsSpin : 0;
                continue;
            }
            if (seen.Contains(pos)) continue;
            if (Belt.IsBand(s.Id)) // das Band hat keinen Anschluss: es läuft mit der Rolle seiner Bahn (UpdateLanes)
            {
                s.Speed = 0;
                continue;
            }
            var net = PowerNet.Network(_world, pos, seen);
            var turning = PowerNet.Turning(_world, net); // Teil 3: Drehrichtung durchs Netz weitergegeben
            WaterWheels.FollowStream(_world, net, turning); // Wasserräder laufen mit dem Strom
            Draft.FollowGins(_world, net, turning); // Göpel: das Tier geht rechtsherum
            foreach (var (p, speed) in PowerNet.Speeds(_world, net))
                if (_spinners.TryGetValue(p, out var r))
                {
                    r.Speed = Draft.IsScoop(r.Id) && Draft.ScoopCheck(_world, p, r.Id, out _) == ScoopTrouble.Blocked ? 0 : speed;
                    r.Turn = turning[p];
                }
            MeshSpurs(net);
        }
        if (HandTurning is { } hand && _spinners.TryGetValue(hand, out var mill) && !Metalwork.IsHandBellows(mill.Id)) mill.Speed = MathF.Max(mill.Speed, PowerNet.HandSpin);
        if (Cranked is { } cranked)
            foreach (var (p, s) in _spinners)
                if (FieldMachines.IsThresher(s.Id) && cranked(p, s.Id)) s.Speed = MathF.Max(s.Speed, PowerNet.HandSpin);
        UpdateLanes();
    }

    /// <summary>Stirnräder greifen nur ineinander, wenn alle im Netz denselben Winkel haben: Ein später gesetztes übernimmt ihn von denen, die schon laufen.</summary>
    private void MeshSpurs(IReadOnlyCollection<BlockPos> net)
    {
        float angle = 0;
        foreach (var p in net)
            if (_spinners.TryGetValue(p, out var r) && PowerNet.IsSpur(r.Id)) angle = MathF.Max(angle, r.Angle);
        foreach (var p in net)
            if (_spinners.TryGetValue(p, out var r) && PowerNet.IsSpur(r.Id)) r.Angle = angle;
    }

    /// <summary>
    /// Förderband als Bahn: Jede Rolle mit Drehzahl lässt ihre ganze Reihe laufen (<see cref="Belt.LaneSpeeds"/>, dieselbe Regel wie auf dem
    /// Server); alle Stücke einer Reihe teilen sich eine <see cref="BeltLane"/> und damit den Winkel. Eine Bahn, die schon da war,
    /// behält ihren Winkel, wenn Stücke dazukommen oder wegfallen.
    /// </summary>
    private void UpdateLanes()
    {
        var speeds = Belt.LaneSpeeds(_world, _spinners.Where(s => Belt.IsRoller(s.Value.Id)).Select(s => (s.Key, s.Value.Speed)).ToList());
        var seen = new HashSet<BlockPos>();
        var lanes = new HashSet<BeltLane>();
        foreach (var pos in _spinners.Where(s => Belt.IsLane(s.Value.Id)).Select(s => s.Key).OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Z))
        {
            if (seen.Contains(pos)) continue;
            var cells = Belt.Lane(_world, pos).Where(c => seen.Add(c) && _spinners.ContainsKey(c)).ToList();
            var lane = cells.Select(c => _spinners[c].Lane).FirstOrDefault(l => l is not null && !lanes.Contains(l)) ?? new BeltLane();
            lane.Speed = cells.Max(c => speeds.GetValueOrDefault(c));
            foreach (var c in cells) _spinners[c].Lane = lane;
            lanes.Add(lane);
        }
        _lanes = lanes;
    }

    /// <summary>Netze der Teile neu bauen, wenn sich das Licht am Block geändert hat.</summary>
    private void Rebuild(BlockPos pos, Spinner r)
    {
        var light = LightSpots.Of(_world).At(pos.X, pos.Y, pos.Z);
        BuildFrame(pos, r, light);
        if (Selfcraft.Core.Content.Querns.Is(r.Id) && r.Parts.Count > 1)
            r.Parts[1].Node.Visible = PowerNet.Links(_world.GetBlock(pos.Offset(0, 1, 0)), 3, r.Id);
        // Schaufeln und Segel haben eine Laufrichtung: läuft das Rad andersherum, wird es gespiegelt gebaut
        bool mirrored = (Rotors.Is(r.Id) || Draft.IsScoop(r.Id)) && r.Parts.Count > 0 && r.Turn * PowerNet.PortSign(r.Id, r.Parts[0].Part.Dir) < 0;
        if (light == r.Light && mirrored == r.Mirrored) return;
        r.Light = light;
        r.Mirrored = mirrored;
        foreach (var (node, part) in r.Parts) node.Mesh = PartMesh(part.Boxes, part.Dir, mirrored, light);
        foreach (var (node, part) in r.Driven) node.Mesh = PartMesh(part.Boxes, part.Dir, false, light);
        Place(pos, r);
    }

    // Gleiche Teile bei gleichem Licht teilen sich ein Netz: Wird es daneben heller oder dunkler, baut nicht jedes Teil sein eigenes.
    private readonly Dictionary<(IReadOnlyList<ModelBox> Boxes, int Dir, bool Mirrored, (int Sky, int Block) Light), ArrayMesh> _meshes = new();

    private ArrayMesh PartMesh(IReadOnlyList<ModelBox> boxes, int dir, bool mirrored, (int Sky, int Block) light)
    {
        if (_meshes.TryGetValue((boxes, dir, mirrored, light), out var mesh)) return mesh;
        var m = new MeshData();
        Models.Emit(m, mirrored ? Models.Mirrored(boxes) : boxes, 0, 0, 0, light.Sky / 15f, light.Block / 15f, dir);
        mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return _meshes[(boxes, dir, mirrored, light)] = mesh;
    }

    /// <summary>Lagerböcke eines Wasserrads: neu bauen, wenn sich Licht oder Grund geändert haben.</summary>
    private void BuildFrame(BlockPos pos, Spinner r, (int Sky, int Block) light)
    {
        bool scoop = Draft.IsScoop(r.Id);
        var wheel = scoop ? Draft.ScoopRotor(r.Id) : Rotors.State(r.Id);
        if (!wheel.IsWater) return;
        int legs = WaterWheels.LegLength(_world, pos, wheel);
        if (r.Frame is not null && legs == r.Legs && light == r.Light) return;
        if (r.Frame is null)
        {
            r.Frame = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(r.Frame);
        }
        r.Legs = legs;
        var m = new MeshData();
        Models.Emit(m, scoop ? Models.ScoopFrame(legs) : Models.WheelFrame(legs, wheel.Kind == RotorKind.WaterLarge), 0, 0, 0, light.Sky / 15f, light.Block / 15f,
            scoop ? PowerNet.FacingDir(Facings.Of(r.Id)) : wheel.Axis == 0 ? 0 : 4);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        r.Frame.Mesh = mesh;
        r.Frame.Position = _renderer.ToLocal(pos) + new Vector3(0.5f, 0.5f, 0.5f);
    }

    /// <summary>Jeder Teil ist schon in seine Richtung gedreht gebaut und dreht sich nur noch um diese Richtung.</summary>
    private void Place(BlockPos pos, Spinner r)
    {
        var origin = _renderer.ToLocal(pos) + new Vector3(0.5f, 0.5f, 0.5f);
        if (r.Frame is not null) r.Frame.Position = origin;
        foreach (var (node, part) in r.Parts)
        {
            var (x, y, z) = PowerNet.Dirs[part.Dir];
            // Jeder Teil dreht um den Pfeil seines Anschlusses, in der Richtung, die das Netz an dieser Seite vorgibt
            node.Transform = new Transform3D(new Basis(new Vector3(x, y, z), r.Angle * r.Turn * PowerNet.PortSign(r.Id, part.Dir) + (PowerNet.IsSpur(r.Id) ? PowerNet.SpurPhase(pos) : 0)), origin);
        }
        foreach (var (node, part) in r.Driven)
        {
            // Teil 4/5: Achse und Drehpunkt aus dem lokalen Rahmen in die Welt drehen; gleiten heißt verschieben, sonst drehen
            var (ax, ay, az) = Models.Turn(part.Dir, part.Axis);
            var (px, py, pz) = Models.Turn(part.Dir, part.Pivot);
            var axis = new Vector3(ax, ay, az).Normalized();
            float value = Drive.Value(part, Drive.Signed(part, r.Id) ? r.Angle * r.Turn : DrivenAngle(r));
            // Teil G: in der Ruhelage sinkt der Kopf, bis er aufliegt; je höher gehoben, desto weniger
            if (part.Kind == DriveKind.Helve && HelveDrop is { } drop) value += drop(pos, r.Id) * (1 - HelveMotion.Lift(r.Angle));
            if (part.Kind is DriveKind.Slide or DriveKind.Run or DriveKind.Stamp)
            {
                node.Transform = new Transform3D(Basis.Identity, origin + axis * value / 16f);
                continue;
            }
            var pivot = new Vector3(px, py, pz) / 16f;
            var basis = new Basis(axis, value * MathF.PI / 180f);
            node.Transform = new Transform3D(basis, origin + pivot - basis * pivot);
        }
    }

    private void Reposition()
    {
        foreach (var (pos, r) in _spinners) Place(pos, r);
    }
}
