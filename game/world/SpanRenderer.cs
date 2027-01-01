using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet alles Gespannte: Hängebrücken in Stücken von einem Block, die sich beim Schwanken nur verschieben, Klappen und Ketten der Zugbrücken, Tragseile mit Gondel und
/// Lastkorb, Seile der Wurfhaken, Laufrollen über den Köpfen; dazu Trommeln und Seilscheiben an Winden und Stationen. Nichts davon hängt an einem Chunk, es ist auch in der
/// Ferne zu sehen.
/// </summary>
public partial class SpanRenderer : Node3D
{
    private const float SeenFrom = 220, FineFrom = 96;
    private const double RelightSeconds = 2;

    private sealed class BridgeShown { public required Footbridge Bridge; public required MeshInstance3D[] Pieces; public required int[] Light; public bool Moved; }

    private sealed class FlapShown
    {
        public required Drawbridge Flap;
        public required MeshInstance3D Board;
        public MultiMeshInstance3D[] Chains = [];
        public double Built = double.NaN, ChainsAt = double.NaN;
        public byte[]? Planks;
        public (BlockPos, BlockPos, BlockPos)? Hung;
        public int Light;
    }

    private sealed class CarShown { public required Node3D Root; public required MeshInstance3D Body, Truck, Load; public ItemStack[]? Cargo; public (float, float) Light = (-1, -1); }

    private sealed class Turning { public required MeshInstance3D Node; public ushort Id; public (float, float) Light = (-1, -1); public float Angle; }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<int, BridgeShown> _bridges = new();
    private readonly Dictionary<int, FlapShown> _flaps = new();
    private readonly Dictionary<int, (Cable Cable, MeshInstance3D Node, int Light)> _cables = new();
    private readonly Dictionary<int, (HookRope Hook, MeshInstance3D Node, int Light)> _hooks = new();
    private readonly Dictionary<int, CarShown> _cars = new();
    private readonly Dictionary<BlockPos, Turning> _turning = new();
    private readonly Dictionary<HookFlight, MeshInstance3D> _flights = new();
    private readonly List<MeshInstance3D> _trolleys = [];
    private readonly MeshInstance3D _ghost = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, Transparency = 0.45f };
    private (BlockPos, BlockPos?, int)? _ghosted;
    private int _version = -1;
    private double _relight = RelightSeconds;

    public SpanRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Wer gerade mit der Laufrolle am Seil hängt: Seil, Stelle darauf und Tempo.</summary>
    public required Func<IEnumerable<(Cable Cable, double T, double Speed)>> Riders { get; init; }

    /// <summary>Hand eines Spielers, aus der sein Haken fliegt (Weltkoordinaten), oder null.</summary>
    public required Func<int, Vec3d?> Hand { get; init; }

    /// <summary>Der Block, auf den der Spieler zeigt, für das Probebild beim Spannen.</summary>
    public required Func<BlockPos?> Aim { get; init; }

    /// <summary>Für den Probelauf: gezeichnete Brücken, Klappen, Seile, Fahrzeuge, Haken.</summary>
    public (int Bridges, int Flaps, int Cables, int Cars, int Hooks) Drawn => (_bridges.Count, _flaps.Count, _cables.Count, _cars.Count, _hooks.Count);

    public bool GhostShown => _ghost.Visible;

    private SpanMap Spans => _client.World.Spans;

    /// <summary>Dauerklänge: Rollen auf dem Seil.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Running
    {
        get
        {
            foreach (var car in Spans.Cars)
                if (Math.Abs(car.Speed) > 0.05 && Spans.LineFrom(car.Home) is { } line) yield return (Sound.LoopCableway, line.At(car.D), 0.35f + 0.13f * (float)Math.Min(5, Math.Abs(car.Speed)));
            foreach (var (cable, t, speed) in Riders())
                if (Math.Abs(speed) > 0.3) yield return (Sound.LoopTrolley, cable.Point(t), (float)Math.Min(1, 0.15 + Math.Abs(speed) * 0.09));
        }
    }

    public override void _Ready()
    {
        AddChild(_ghost);
        _renderer.OriginShifted += Reposition;
    }

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var b in _bridges.Values) b.Moved = true;
        foreach (var f in _flaps.Values) f.ChainsAt = double.NaN;
        foreach (var (cable, node, _) in _cables.Values) node.Position = _renderer.ToLocal(cable.A.At);
        foreach (var (hook, node, _) in _hooks.Values) node.Position = _renderer.ToLocal(hook.Top);
        _ghosted = null;
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        if (Spans.Version != _version || relight)
        {
            _version = Spans.Version;
            ShowBridges();
            ShowCables();
            ShowHooks();
            foreach (var gone in _flaps.Keys.Where(id => Spans.Flap(id) is null).ToList()) { Free(_flaps[gone]); _flaps.Remove(gone); }
            foreach (var gone in _cars.Keys.Where(id => Spans.Car(id) is null).ToList()) { _cars[gone].Root.QueueFree(); _cars.Remove(gone); }
        }
        foreach (var b in _bridges.Values) Sway(b);
        foreach (var flap in Spans.Flaps) ShowFlap(flap, relight);
        foreach (var car in Spans.Cars) ShowCar(car);
        ShowTurning((float)delta);
        ShowFlights();
        ShowTrolleys();
        ShowGhost();
    }

    // ---------------- Helfer ----------------

    private (float Sky, float Block) LightAt(Vec3d p) => LightAt(p.ToBlockPos());

    private (float Sky, float Block) LightAt(BlockPos b)
    {
        if (!_client.World.IsLoaded(b.X, b.Y, b.Z)) return (1, 0);
        var (sky, block) = LightSpots.Of(_client.World).At(b.X, b.Y, b.Z);
        return (sky / 15f, block / 15f);
    }

    /// <summary>Hat sich das Licht längs dieser Stellen geändert? Kurz gefasst als Zahl.</summary>
    private int LightSum(IEnumerable<Vec3d> at)
    {
        var sum = new HashCode();
        foreach (var p in at) sum.Add(LightAt(p));
        return sum.ToHashCode();
    }

    private MeshInstance3D Part(Node3D root, float seen = SeenFrom)
    {
        var node = new MeshInstance3D { VisibilityRangeEnd = seen };
        root.AddChild(node);
        return node;
    }

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes, (float Sky, float Block) light)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, light.Sky, light.Block);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    private static Vector3 V(Vec3d v) => new((float)v.X, (float)v.Y, (float)v.Z);

    // ---------------- Hängebrücken ----------------

    private void ShowBridges()
    {
        foreach (var gone in _bridges.Keys.Where(id => Spans.Bridge(id) is null).ToList())
        {
            foreach (var piece in _bridges[gone].Pieces) piece.QueueFree();
            _bridges.Remove(gone);
        }
        foreach (var b in Spans.Bridges)
        {
            bool known = _bridges.TryGetValue(b.Id, out var s);
            if (!known)
            {
                _bridges[b.Id] = s = new BridgeShown { Bridge = b, Pieces = new MeshInstance3D[b.Length], Light = new int[b.Length], Moved = true };
                for (int k = 0; k < b.Length; k++) s.Pieces[k] = Part(this);
            }
            var was = s!.Bridge;
            s.Bridge = b;
            for (int k = 0; k < b.Length; k++)
            {
                double u = b.From + k;
                int light = LightSum([b.World(u + 0.25, b.Height(u) + 0.5, b.Side(u) + 0.3), b.World(u + 0.75, b.Height(u) + 0.5, b.Side(u) + b.Width - 0.3)]);
                if (known && light == s.Light[k] && was.Planks[k * 2] == b.Planks[k * 2] && was.Planks[k * 2 + 1] == b.Planks[k * 2 + 1]) continue;
                s.Light[k] = light;
                var m = new MeshData();
                Models.EmitBridge(m, b, k, p => LightAt(p + new Vec3d(0, 0.2, 0)));
                s.Pieces[k].Mesh = WireRenderer.ToMesh(m);
            }
        }
    }

    /// <summary>Beim Schwanken wandert jedes Stück mit seinem Anfang und neigt sich zu seinem Ende hin: So bleibt die Brücke ohne Lücken.</summary>
    private void Sway(BridgeShown s)
    {
        var sway = _client.SwayOf(s.Bridge.Id);
        if (sway is null && !s.Moved) return;
        s.Moved = sway is not null;
        var b = s.Bridge;
        for (int k = 0; k < b.Length; k++)
        {
            double u = b.From + k;
            var (d0, a0) = sway?.Offset(b, u) ?? (0, 0);
            var (d1, a1) = sway?.Offset(b, u + 1) ?? (0, 0);
            var basis = Basis.Identity;
            if (b.AlongX) basis.Column0 = new Vector3(1, (float)(d0 - d1), (float)(a1 - a0));
            else basis.Column2 = new Vector3((float)(a1 - a0), (float)(d0 - d1), 1);
            s.Pieces[k].Transform = new Transform3D(basis, _renderer.ToLocal(Models.BridgePieceAt(b, k) + b.World(0, -d0, a0)));
        }
    }

    // ---------------- Zugbrücken ----------------

    private static void Free(FlapShown s)
    {
        s.Board.QueueFree();
        foreach (var chain in s.Chains) chain.QueueFree();
    }

    private void ShowFlap(Drawbridge flap, bool relight)
    {
        if (!_flaps.TryGetValue(flap.Id, out var s) || s.Flap != flap)
        {
            if (s is not null) Free(s);
            _flaps[flap.Id] = s = new FlapShown { Flap = flap, Board = Part(this) };
        }
        var pivot = flap.Point(0, 0, 0);
        int light = relight || s.Planks is null ? LightSum([flap.Point(0.5, 1, 0.5), flap.Point(flap.Length - 0.5, 1, flap.Width - 0.5)]) : s.Light;
        // in Bewegung wird nur gedreht; steht sie, entsteht sie neu, damit Licht und Schatten zur Lage passen
        if (s.Planks != flap.Planks || light != s.Light || flap.Speed == 0 && s.Built != flap.Angle || double.IsNaN(s.Built))
        {
            (s.Planks, s.Built, s.Light) = (flap.Planks, flap.Angle, light);
            var m = new MeshData();
            Models.EmitFlap(m, flap, pivot, p => LightAt(p + new Vec3d(0, 0.5, 0)));
            s.Board.Mesh = WireRenderer.ToMesh(m);
            s.ChainsAt = double.NaN;
        }
        var (dx, dz) = flap.Dir;
        var turn = new Basis(new Vector3(-dz, 0, dx), 0); // Achse quer, so dass voraus nach oben dreht
        double by = flap.Angle - s.Built;
        if (by != 0) turn = new Basis(new Vector3(dx, 0, dz).Cross(Vector3.Up).Normalized(), (float)by);
        s.Board.Transform = new Transform3D(turn, _renderer.ToLocal(pivot));
        ShowChains(flap, s);
    }

    private void ShowChains(Drawbridge flap, FlapShown s)
    {
        if (s.Hung != flap.Chains)
        {
            foreach (var chain in s.Chains) chain.QueueFree();
            (s.Hung, s.Chains, s.ChainsAt) = (flap.Chains, [], double.NaN);
        }
        if (s.ChainsAt == flap.Angle) return;
        bool light = double.IsNaN(s.ChainsAt);
        s.ChainsAt = flap.Angle;
        var runs = Models.FlapChains(flap).ToList();
        if (s.Chains.Length != runs.Count)
            s.Chains = [.. runs.Select(_ =>
            {
                var node = new MultiMeshInstance3D { VisibilityRangeEnd = SeenFrom, Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D } };
                AddChild(node);
                return node;
            })];
        for (int i = 0; i < runs.Count; i++)
        {
            var (path, length, slide) = runs[i];
            var origin = path(0);
            var mesh = s.Chains[i].Multimesh;
            if (light) mesh.Mesh = Build(Models.ChainLink(false), ((double[])[0.1, 0.3, 0.5, 0.7, 0.9]).Select(t => LightAt(path(t))).MaxBy(l => l.Sky + l.Block)); // die Kette kann ein Stück durch Mauern laufen
            var links = Models.ChainLinks(path, length, false, slide).ToList();
            if (mesh.InstanceCount < links.Count) mesh.InstanceCount = links.Count + 8;
            mesh.VisibleInstanceCount = links.Count;
            for (int k = 0; k < links.Count; k++) mesh.SetInstanceTransform(k, new Transform3D(new Basis(V(links[k].Right), V(links[k].Up), V(links[k].Ahead)), V(links[k].At - origin)));
            s.Chains[i].Position = _renderer.ToLocal(origin);
            s.Chains[i].CustomAabb = new Aabb(Vector3.Zero, Vector3.Zero).Expand(V(path(1) - origin)).Grow(0.5f);
        }
    }

    // ---------------- Seilbahn ----------------

    private void ShowCables()
    {
        foreach (var gone in _cables.Keys.Where(id => Spans.CableOf(id) != _cables[id].Cable).ToList())
        {
            _cables[gone].Node.QueueFree();
            _cables.Remove(gone);
        }
        foreach (var cable in Spans.Cables)
        {
            int light = LightSum(Enumerable.Range(0, 9).Select(k => cable.Point(k / 8.0)));
            bool known = _cables.TryGetValue(cable.Id, out var s);
            if (known && s.Light == light) continue;
            var node = known ? s.Node : Part(this);
            node.VisibilityRangeEnd = SeenFrom + (float)cable.Length;
            node.Position = _renderer.ToLocal(cable.A.At);
            var m = new MeshData();
            Models.EmitCable(m, cable, cable.A.At, LightAt);
            node.Mesh = WireRenderer.ToMesh(m);
            _cables[cable.Id] = (cable, node, light);
        }
    }

    private void ShowCar(CableCar car)
    {
        if (Spans.LineFrom(car.Home) is not { } line) return;
        if (!_cars.TryGetValue(car.Id, out var s))
        {
            var root = new Node3D();
            AddChild(root);
            _cars[car.Id] = s = new CarShown { Root = root, Body = Part(root), Truck = Part(root), Load = Part(root, FineFrom) };
        }
        var rope = line.At(car.D);
        var way = line.Way(car.D);
        float yaw = (float)CableCar.Yaw(line, car.D), pitch = (float)Math.Asin(Math.Clamp(way.Y, -1, 1));
        s.Root.Transform = new Transform3D(new Basis(Vector3.Up, yaw), _renderer.ToLocal(rope));
        s.Body.Position = s.Load.Position = new Vector3(0, (float)-car.Drop, 0);
        s.Truck.Basis = new Basis(Vector3.Right, pitch);
        var light = LightAt(rope - new Vec3d(0, car.Drop - 1, 0));
        bool relit = s.Light != light;
        if (relit)
        {
            s.Light = light;
            s.Body.Mesh = Build(car.Kind == CarKind.Gondola ? Models.GondolaCar : Models.BasketCar, light);
            s.Truck.Mesh = Build(Models.CarTruck, light);
        }
        if (car.Kind != CarKind.Basket || !relit && s.Cargo == car.Cargo) return;
        s.Cargo = car.Cargo;
        s.Load.Mesh = car.Empty ? null : Build(Models.BasketLoad(car.Cargo), light);
    }

    /// <summary>Trommeln der Winden folgen ihrer Klappe, Seilscheiben drehen mit dem Fahrzeug, das an ihrer Strecke fährt.</summary>
    private void ShowTurning(float delta)
    {
        foreach (var gone in _turning.Keys.Where(p => !_rotors.Spans.Contains(p)).ToList())
        {
            _turning[gone].Node.QueueFree();
            _turning.Remove(gone);
        }
        foreach (var pos in _rotors.Spans)
        {
            ushort id = _client.World.GetBlock(pos);
            bool winch = SpanIds.IsWinch(id);
            if (!winch && !SpanIds.IsStation(id)) continue;
            if (!_turning.TryGetValue(pos, out var s)) _turning[pos] = s = new Turning { Node = Part(this, FineFrom) };
            var (dx, dz) = Facings.Dir(SpanIds.Facing(id));
            var light = LightAt(winch ? pos : pos.Offset(dx * 2, 0, dz * 2));
            if (s.Id != id || s.Light != light)
            {
                (s.Id, s.Light) = (id, light);
                s.Node.Mesh = Build(winch ? Models.SpanWinchDrum : Models.StationSheave, light);
            }
            // lokales +Z zeigt in die Richtung des Blocks
            var facing = new Basis(Vector3.Up, MathF.Atan2(dx, dz));
            if (winch)
            {
                if (Spans.FlapOfWinch(pos) is { } flap) s.Angle = (float)(flap.Angle * flap.Length * 4.4);
                s.Node.Transform = new Transform3D(facing * new Basis(Vector3.Back, s.Angle), _renderer.ToLocal(pos.Center));
            }
            else
            {
                if (Spans.LineAt(pos) is ({ } line, { Speed: not 0 } car)) s.Angle = (s.Angle + (float)(car.Speed * (line.Start.Pos == pos ? 1 : -1)) * delta * 2.6f) % MathF.Tau;
                s.Node.Transform = new Transform3D(facing * new Basis(Vector3.Up, s.Angle), _renderer.ToLocal(pos.Center) + new Vector3(dx * 2, 0.25f, dz * 2));
            }
        }
    }

    private void ShowTrolleys()
    {
        int n = 0;
        foreach (var (cable, t, _) in Riders())
        {
            if (n == _trolleys.Count) _trolleys.Add(Part(this, FineFrom));
            var node = _trolleys[n++];
            var at = cable.Point(t);
            var frame = SpanFrame.Along(at, cable.Point(Math.Min(1, t + 0.01)) - cable.Point(Math.Max(0, t - 0.01)));
            node.Visible = true;
            node.Mesh = Build(Models.TrolleyOnRope, LightAt(at));
            // der Griff hängt immer senkrecht
            var flat = (frame.Ahead with { Y = 0 }).Normalized();
            node.Transform = new Transform3D(new Basis(Vector3.Up, MathF.Atan2((float)flat.X, (float)flat.Z)) * new Basis(Vector3.Right, -(float)Math.Asin(Math.Clamp(frame.Ahead.Y, -1, 1)) * 0.8f), _renderer.ToLocal(at));
        }
        for (; n < _trolleys.Count; n++) _trolleys[n].Visible = false;
    }

    // ---------------- Wurfhaken ----------------

    private void ShowHooks()
    {
        foreach (var gone in _hooks.Keys.Where(id => Spans.Hook(id) != _hooks[id].Hook).ToList())
        {
            _hooks[gone].Node.QueueFree();
            _hooks.Remove(gone);
        }
        foreach (var hook in Spans.Hooks)
        {
            int light = LightSum(hook.Cells().Select(c => c.Center));
            bool known = _hooks.TryGetValue(hook.Id, out var s);
            if (known && s.Light == light) continue;
            var node = known ? s.Node : Part(this);
            node.Position = _renderer.ToLocal(hook.Top);
            var m = new MeshData();
            var (ox, oz) = (hook.Top.X + 0.5, hook.Top.Z + 0.5); // Licht aus der Zelle des Seils, nicht aus der Wand
            Models.EmitHookRope(m, hook, new Vec3d(hook.Top.X, hook.Top.Y, hook.Top.Z), p => LightAt(new Vec3d(ox, p.Y, oz)));
            node.Mesh = WireRenderer.ToMesh(m);
            _hooks[hook.Id] = (hook, node, light);
        }
    }

    private void ShowFlights()
    {
        foreach (var gone in _flights.Keys.Where(f => !_client.HookFlights.Contains(f)).ToList())
        {
            _flights[gone].QueueFree();
            _flights.Remove(gone);
        }
        foreach (var flight in _client.HookFlights)
        {
            if (!_flights.TryGetValue(flight, out var node)) _flights[flight] = node = Part(this);
            var hand = Hand(flight.Msg.Player) ?? flight.Msg.From;
            var (at, way) = flight.Spot(hand);
            node.Visible = (at - hand).Length > 0.7;
            if (!node.Visible) continue;
            var m = new MeshData();
            Models.EmitHookFlight(m, at, way, hand, hand, LightAt);
            node.Mesh = WireRenderer.ToMesh(m);
            node.Position = _renderer.ToLocal(hand);
        }
    }

    // ---------------- Probebild beim Spannen ----------------

    /// <summary>Was mit einem Klick auf den angeschauten Block entstünde: die Seile der Brücke oder das Tragseil; sonst nur das angebundene Ende.</summary>
    private void ShowGhost()
    {
        var held = _client.Inventory.SelectedStack;
        int make = held.IsEmpty ? -1 : SpanIds.RopeMake(held.Id);
        if (make < 0 || _client.SpanStart is not { } start)
        {
            _ghost.Visible = false;
            _ghosted = null;
            return;
        }
        _ghost.Visible = true;
        var aim = Aim();
        if (_ghosted == (start, aim, make)) return;
        _ghosted = (start, aim, make);
        var m = new MeshData();
        var origin = start.Center;
        ushort from = _client.World.GetBlock(start), to = aim is { } a ? _client.World.GetBlock(a) : BlockIds.Air;
        Func<Vec3d, (float, float)> light = p => (1, MathF.Max(LightAt(p).Block, 0.8f));
        if (aim is { } end && end != start && SpanIds.IsPost(from) && SpanIds.IsPost(to) && Footbridge.Between(0, start, end, make, p => SpanIds.IsPost(_client.World.GetBlock(p))).Bridge is { } bridge)
            for (int k = 0; k < bridge.Length; k++) Models.EmitBridge(m, bridge, k, light, origin);
        else if (aim is { } other && other != start && CableEnd.Of(start, from) is { } one && CableEnd.Of(other, to) is { } two) Models.EmitCable(m, new Cable(0, one, two, (byte)make), origin, light);
        else Models.EmitStart(m, CableEnd.Of(start, from) is { } tip ? tip.At - origin : new Vec3d(0, 0.3, 0), SpanIds.IsPost(from), make, light(origin));
        _ghost.Mesh = m.VertexCount == 0 ? null : WireRenderer.ToMesh(m);
        _ghost.Position = _renderer.ToLocal(origin);
    }
}
