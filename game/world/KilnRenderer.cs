using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Töpferscheiben, soweit sie sich bewegen: Kopf, Schwungrad und Wellen drehen sich, der Ton wächst darauf Stufe um Stufe, eiert und trägt den nassen Ring, dem die Hand folgt.
/// </summary>
public partial class KilnRenderer : Node3D
{
    private const float SeenFrom = 48;

    /// <summary>Umdrehungen je Sekunde bei Vollfahrt, und wie schnell sie anläuft und ausläuft.</summary>
    private const float FullTurns = 2.4f, SpinUp = 3.2f, SpinDown = 1.1f;

    private sealed class Wheel
    {
        public required Node3D Root;
        public ushort Id;
        public readonly List<(MeshInstance3D Node, WheelMove Move)> Parts = [];
        public required MeshInstance3D Clay, Ring;
        public (int Sky, int Block) Light = (-1, -1);
        public (int Form, WheelPhase Phase, int Step, WorkKind Kind, int Sky, int Block) ClayBuilt = (-1, 0, 0, 0, 0, 0);
        public (int R, WorkKind Kind, int Sky, int Block) RingBuilt = (-1, 0, 0, 0);
        public float Pace, Turned, Drive;
        public double LookedAt = double.NegativeInfinity;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Wheel> _wheels = [];
    private double _time;

    public KilnRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Für den Probelauf: so schnell dreht der Kopf gerade (Umdrehungen je Sekunde), oder null.</summary>
    public float? PaceAt(BlockPos pos) => _wheels.TryGetValue(pos, out var w) ? w.Pace * FullTurns : null;

    public static bool Wants(ushort id) => KilnIds.IsWheel(id);

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, w) in _wheels) w.Root.Position = Foot(pos);
    }

    private Vector3 Foot(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    /// <summary>Ein Block hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (_wheels.TryGetValue(pos, out var had) && had.Id != id)
        {
            had.Root.QueueFree();
            _wheels.Remove(pos);
            had = null;
        }
        if (had is not null || !Wants(id)) return;
        static MeshInstance3D Node() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom };
        var w = new Wheel { Root = new Node3D { Position = Foot(pos), Basis = new Basis(Vector3.Up, -Facings.Of(id) * Mathf.Pi / 2) }, Id = id, Clay = Node(), Ring = Node() };
        foreach (var move in Models.WheelMoves(KilnIds.Of(id).Kind.Part))
        {
            var node = Node();
            node.Position = new Vector3(move.X - 8, move.Y, move.Z - 8) / 16;
            w.Root.AddChild(node);
            w.Parts.Add((node, move));
        }
        w.Root.AddChild(w.Clay);
        w.Root.AddChild(w.Ring);
        AddChild(w.Root);
        _wheels[pos] = w;
    }

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _wheels.Keys.Where(p => p.Chunk == cp).ToList())
        {
            _wheels[pos].Root.QueueFree();
            _wheels.Remove(pos);
        }
    }

    public override void _Process(double delta)
    {
        _time += delta;
        foreach (var (pos, w) in _wheels) Step(pos, w, (float)delta);
    }

    private void Step(BlockPos pos, Wheel w, float delta)
    {
        if (_time - w.LookedAt > 0.25)
        {
            w.LookedAt = _time;
            var light = LightSpots.Of(_client.World);
            var (sky, block) = light.At(pos.X, pos.Y, pos.Z);
            var up = light.At(pos.X, pos.Y + 1, pos.Z);
            var now = (Math.Max(sky, up.Sky), Math.Max(block, up.Block));
            if (now != w.Light)
            {
                w.Light = now;
                foreach (var (node, move) in w.Parts) node.Mesh = Mesh(move.Boxes, now.Item1, now.Item2);
            }
        }
        var view = PotteryWheel.View(_client.Displays.GetValueOrDefault(pos));
        bool held = view is { Turns: true };
        var part = KilnIds.Of(w.Id).Kind.Part;
        // am Riemen läuft sie mit der Welle, auch ohne Ton; dreht gerade nur die Hand des Töpfers daran, zeigt die Welle fälschlich Fahrt
        float shaft = part == KilnPart.BeltWheel && (held || _rotors.HandTurning != pos) ? (_rotors.SpeedAt(pos) ?? 0) / PowerNet.HandSpin : 0;
        float want = part == KilnPart.BeltWheel ? MathF.Min(1.5f, MathF.Abs(shaft)) : held ? 1 : 0;
        w.Pace = Mathf.MoveToward(w.Pace, want, delta * (want > w.Pace ? SpinUp : SpinDown));
        w.Turned = (w.Turned + w.Pace * FullTurns * Mathf.Tau * delta) % Mathf.Tau;
        w.Drive = (w.Drive + w.Pace * FullTurns * Mathf.Tau * delta) % (Mathf.Tau * 10);
        foreach (var (node, move) in w.Parts)
            node.Basis = move.Axis == 1 ? new Basis(Vector3.Up, w.Turned) : new Basis(Vector3.Right, w.Drive * move.Rate);
        Clay(w, view);
    }

    private void Clay(Wheel w, WheelView? seen)
    {
        w.Clay.Visible = seen is not null;
        w.Ring.Visible = seen is { Phase: not WheelPhase.Done };
        if (seen is not { } v) return;
        var (sky, block) = w.Light;
        int step = v.Phase == WheelPhase.Done ? 0 : Math.Clamp((int)Math.Round(v.Progress * Models.ClaySteps), 0, Models.ClaySteps);
        var now = (v.Form, v.Phase, step, v.Clay, sky, block);
        if (now != w.ClayBuilt)
        {
            w.ClayBuilt = now;
            w.Clay.Mesh = Mesh(Models.ThrownClay(v.Form, v.Phase, step, v.Clay), sky, block);
        }
        // Eiern: das Stück läuft schief und aus der Mitte, umso mehr, je näher es am Zusammensacken ist
        float shake = (float)v.Wobble, top = PotteryWheel.HeadTop / 16;
        var tilt = new Basis(Vector3.Right, shake * 0.16f);
        w.Clay.Transform = new Transform3D(new Basis(Vector3.Up, w.Turned) * tilt, new Vector3(MathF.Sin(w.Turned) * shake * 0.03f, top, MathF.Cos(w.Turned) * shake * 0.03f));
        if (!w.Ring.Visible) return;
        var (y, r) = PotteryWheel.Ring(PotteryWheel.Forms[v.Form], v.Phase, v.Progress);
        var ring = ((int)MathF.Round(r * 5), v.Clay, sky, block);
        if (ring != w.RingBuilt)
        {
            w.RingBuilt = ring;
            w.Ring.Mesh = Mesh(Models.WetRing(ring.Item1 / 5f, v.Clay), sky, block);
        }
        float pulse = 1 + 0.02f * MathF.Sin((float)_time * 7);
        w.Ring.Transform = new Transform3D((new Basis(Vector3.Up, w.Turned) * tilt).Scaled(new Vector3(pulse, 1, pulse)), w.Clay.Position + new Vector3(0, y / 16, 0));
    }

    private static ArrayMesh Mesh(IReadOnlyList<ModelBox> boxes, int sky, int block)
    {
        var data = new MeshData();
        Models.Emit(data, boxes, 0, 0, 0, Math.Max(0, sky) / 15f, Math.Max(0, block) / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return mesh;
    }
}
