using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Spinnrad, Webstühle und Textilmaschinen, soweit sie sich bewegen: Räder drehen, Schäfte und Lade gehen hin und her, der Schützen fliegt, das Tuch wächst.
/// Dazu die Wolldecken auf den Betten.
/// </summary>
public partial class WoolRenderer : Node3D
{
    private const float SeenFrom = 48;

    /// <summary>Takte je Sekunde: von Hand, und an der Welle bei einer Umdrehung je Sekunde.</summary>
    private const float HandBeats = 0.8f, ShaftBeats = 1;

    private sealed class Machine
    {
        public required Node3D Root;
        public readonly List<(MeshInstance3D Node, WoolMove Move)> Parts = [];
        public (ushort Id, WoolLook Look, int Sky, int Block) Built;
        public double Idle, Beats; // Takte des Leerlaufs und der Arbeit
        public double Sound;
        public float Pace;
    }

    private sealed class Blanket
    {
        public required MeshInstance3D Node;
        public (byte Hue, ushort Bed, int Sky, int Block) Built = (255, 0, -1, -1);
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Machine> _machines = [];
    private readonly Dictionary<BlockPos, Blanket> _blankets = [];

    public WoolRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Ein Gerät arbeitet hörbar: Ort, Klang, Tonhöhe.</summary>
    public event Action<Vec3d, Sound, float>? Beat;

    /// <summary>Für den Probelauf: so viele Takte hat das Gerät gearbeitet, oder null.</summary>
    public double? BeatsAt(BlockPos pos) => _machines.TryGetValue(pos, out var m) ? m.Beats : null;

    public int Blankets => _blankets.Count;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, m) in _machines) m.Root.Position = Foot(pos);
        foreach (var b in _blankets.Values) b.Built.Bed = 0; // im nächsten Bild neu hingelegt
    }

    private Vector3 Foot(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    public override void _Process(double delta)
    {
        foreach (var pos in _machines.Keys.Where(p => !_rotors.Wools.Contains(p)).ToList())
        {
            _machines[pos].Root.QueueFree();
            _machines.Remove(pos);
        }
        foreach (var pos in _rotors.Wools) Step(pos, (float)delta);
        StepBlankets();
    }

    private void Step(BlockPos pos, float delta)
    {
        ushort id = _client.World.GetBlock(pos);
        if (!WoolIds.IsMain(id)) return;
        var kind = WoolIds.Of(id).Kind;
        if (!_machines.TryGetValue(pos, out var m))
        {
            _machines[pos] = m = new Machine { Root = new Node3D { Position = Foot(pos) } };
            AddChild(m.Root);
        }
        var view = WoolWorks.View(_client.Displays.GetValueOrDefault(pos));
        var light = LightSpots.Of(_client.World);
        var (sky, block) = light.At(pos.X, pos.Y, pos.Z);
        if (kind.High > 1 && light.At(pos.X, pos.Y + 1, pos.Z) is var up) (sky, block) = (Math.Max(sky, up.Sky), Math.Max(block, up.Block));
        var now = (id, WoolLook.Of(view), sky, block);
        if (now != m.Built) Build(m, kind.Part, now);
        bool ready = WoolWorks.Running(kind.Part, view.In, view.Out) is not null;
        float shaft = kind.HasShaft ? (_rotors.SpeedAt(pos) ?? 0) / Mathf.Tau * ShaftBeats : 0;
        float want = kind.HasShaft ? shaft : ready && (view.Works || _rotors.HandTurning == pos) ? HandBeats : 0;
        m.Pace = Mathf.MoveToward(m.Pace, want, delta * 1.6f);
        if (m.Pace <= 0) return;
        m.Idle += m.Pace * delta;
        bool works = kind.HasShaft ? ready : true;
        if (works) m.Beats += m.Pace * delta;
        Pose(m);
        var (sound, every, pitch) = WoolWorks.Beat(kind.Part);
        if (!works || (m.Sound += delta * Mathf.Min(1, m.Pace / HandBeats)) < every) return;
        m.Sound = 0;
        Beat?.Invoke(pos.Center + new Vec3d(0, kind.High > 1 ? 0.6 : 0, 0), sound, pitch);
    }

    private static void Build(Machine m, WoolPart part, (ushort Id, WoolLook Look, int Sky, int Block) now)
    {
        m.Built = now;
        foreach (var (node, _) in m.Parts) node.QueueFree();
        m.Parts.Clear();
        m.Root.Basis = new Basis(Vector3.Up, -WoolIds.Of(now.Id).Facing * Mathf.Pi / 2);
        foreach (var move in Models.WoolMoving(part, now.Look))
        {
            var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom, Mesh = Mesh(move.Boxes, now.Sky, now.Block) };
            m.Root.AddChild(node);
            m.Parts.Add((node, move));
        }
        Pose(m);
    }

    private static void Pose(Machine m)
    {
        foreach (var (node, move) in m.Parts)
        {
            var (angle, way) = move.At(move.Idle ? m.Idle : m.Beats);
            var axis = move.Axis switch { 0 => Vector3.Right, 1 => Vector3.Up, _ => Vector3.Back };
            node.Transform = new Transform3D(angle == 0 ? Basis.Identity : new Basis(axis, Mathf.DegToRad(angle)), (new Vector3(move.X - 8, move.Y, move.Z - 8) + axis * way) / 16);
        }
    }

    // ---------------- Decken auf Betten ----------------

    private void StepBlankets()
    {
        if (_blankets.Count == 0 && _client.BedBlankets.Count == 0) return;
        foreach (var pos in _blankets.Keys.Where(p => !_client.BedBlankets.ContainsKey(p) || !Sleeping.IsFoot(_client.World.GetBlock(p))).ToList())
        {
            _blankets[pos].Node.QueueFree();
            _blankets.Remove(pos);
        }
        foreach (var (pos, hue) in _client.BedBlankets)
        {
            ushort bed = _client.World.GetBlock(pos);
            if (!Sleeping.IsFoot(bed) || Sleeping.Partner(pos, bed) is not { } head) continue;
            if (!_blankets.TryGetValue(pos, out var b))
            {
                _blankets[pos] = b = new Blanket { Node = new MeshInstance3D { VisibilityRangeEnd = SeenFrom } };
                AddChild(b.Node);
            }
            var (sky, block) = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
            if (b.Built == (hue, bed, sky, block)) continue;
            b.Built = (hue, bed, sky, block);
            b.Node.Mesh = Mesh(Models.BedBlanket(hue), sky, block);
            var to = new Vector3(head.Pos.X - pos.X, 0, head.Pos.Z - pos.Z); // −Z zeigt zum Kopfende
            b.Node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-to.X, -to.Z)), Foot(pos) + new Vector3(0, Sleeping.Of(bed)!.Surface / 16, 0));
        }
    }

    private static ArrayMesh Mesh(IReadOnlyList<ModelBox> boxes, int sky, int block)
    {
        var data = new MeshData();
        Models.Emit(data, boxes, 0, 0, 0, sky / 15f, block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return mesh;
    }
}
