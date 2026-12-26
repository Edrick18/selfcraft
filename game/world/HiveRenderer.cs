using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Bienenhaltung, soweit sie sich bewegt: die Bienen vor den Fluglöchern (so viele, wie das Volk stark ist) und in der Honigschleuder der Korb mit seinen
/// Rähmchen und die Kurbel. Was der Server meldet, steht in <see cref="GameClient.Displays"/>; alles Feste zeichnet <see cref="DisplayRenderer"/>.
/// </summary>
public partial class HiveRenderer : Node3D
{
    private const double LookSeconds = 0.5;

    /// <summary>So weit (Blöcke) sieht man den Korb der Schleuder und die Bienen.</summary>
    private const float CageSeenFrom = 64, BeesSeenFrom = 40;

    /// <summary>Der Korb läuft so viel schneller als die Kurbel; so schnell kommt er in Fahrt und zur Ruhe (Bogenmaß je Sekunde und Sekunde).</summary>
    private const float CageGear = 2.6f, SpinUp = 6, SpinDown = 3.5f;

    /// <summary>So viele Bienen schwirren je Stufe des Volks vor dem Flugloch.</summary>
    private static readonly int[] Flying = [0, 5, 12, 22, 36];
    private static readonly float[] Loud = [0, 0.4f, 0.65f, 0.95f, 1.25f];

    private sealed class Spinner
    {
        public required Node3D Root;
        public required MeshInstance3D Cage, Crank;
        public (int Looks, int Sky, int Block, ushort Id) Built = (-1, -1, -1, 0);
        public float Angle, Speed;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Spinner> _spinners = new();
    private readonly Dictionary<BlockPos, (int Strength, ushort Block, Node3D Node)> _swarms = new();
    private double _look;

    public HiveRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Tageshelligkeit: Nachts bleiben die Bienen im Stock.</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Regnet oder schneit es gerade? Dann fliegt keine.</summary>
    public bool Wet { get; set; }

    /// <summary>Summende Stöcke mit ihrer Lautstärke, für die Dauerklänge.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Humming =>
        _swarms.Select(s => (Sound.LoopBees, s.Key.Center, Loud[s.Value.Strength] * (s.Value.Node.Visible ? 1 : 0.5f)));

    /// <summary>Für den Probelauf: wie viele Bienen dort fliegen und wie weit und wie schnell der Korb der Schleuder gedreht ist.</summary>
    public int BeesAt(BlockPos pos) => _swarms.TryGetValue(pos, out var s) && s.Node.Visible ? Flying[s.Strength] : 0;
    public (float Angle, float Speed)? CageAt(BlockPos pos) => _spinners.TryGetValue(pos, out var s) ? (s.Angle, s.Speed) : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, s) in _spinners) s.Root.Position = Foot(pos);
        foreach (var (pos, s) in _swarms) s.Node.Position = _renderer.ToLocal(pos);
    }

    private Vector3 Foot(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    public override void _Process(double delta)
    {
        _look -= delta;
        bool look = _look <= 0;
        if (look)
        {
            _look = LookSeconds;
            LookForSwarms();
        }
        foreach (var pos in _spinners.Keys.Where(p => !_rotors.Extractors.Contains(p)).ToList())
        {
            _spinners[pos].Root.QueueFree();
            _spinners.Remove(pos);
        }
        foreach (var pos in _rotors.Extractors) Turn(pos, delta);
    }

    // ---------------- Honigschleuder ----------------

    private void Turn(BlockPos pos, double delta)
    {
        if (!_spinners.TryGetValue(pos, out var s))
        {
            s = new Spinner { Root = new Node3D { Position = Foot(pos) }, Cage = Part(), Crank = Part() };
            s.Crank.Position = new Vector3(0, Models.ExtractorCrankY / 16, 0);
            s.Root.AddChild(s.Cage);
            s.Root.AddChild(s.Crank);
            AddChild(s.Root);
            _spinners[pos] = s;
        }
        ushort id = _client.World.GetBlock(pos);
        var view = Extracting.View(_client.Displays.GetValueOrDefault(pos));
        var (sky, block) = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        var now = (view.Looks, sky, block, id);
        if (now != s.Built)
        {
            if (id != s.Built.Id) s.Root.Basis = new Basis(Vector3.Up, -Modern.FacingOf(id) * Mathf.Pi / 2);
            s.Built = now;
            s.Cage.Mesh = Build(Models.ExtractorCage(view), sky, block);
            s.Crank.Mesh = Build(Models.ExtractorCrank(), sky, block);
        }
        float want = _rotors.SpeedAt(pos) ?? 0, step = (float)delta;
        s.Speed = Mathf.MoveToward(s.Speed, want, (want > s.Speed ? SpinUp : SpinDown) * step);
        s.Angle = Mathf.PosMod(s.Angle + s.Speed * step, Mathf.Tau * 10);
        s.Cage.Basis = new Basis(Vector3.Up, s.Angle * CageGear);
        s.Crank.Basis = new Basis(Vector3.Right, s.Angle);
    }

    private static MeshInstance3D Part() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = CageSeenFrom };

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes, int sky, int block)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, sky / 15f, block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    // ---------------- Bienen ----------------

    private void LookForSwarms()
    {
        var seen = new HashSet<BlockPos>();
        bool fly = Daylight > 0.35f && !Wet;
        bool cold = _client.Stats is { } felt && felt.Temperature <= Selfcraft.Core.Items.Bees.SleepTemperature;
        foreach (var node in GetTree().GetNodesInGroup(BeeParticles.Loose))
            if (node is Node3D bees) bees.Visible = fly && !cold;
        foreach (var (pos, shown) in _client.Displays)
        {
            if (shown.Length == 0 || !Hives.Is(shown[0].Id) && !AutoHives.Is(shown[0].Id)) continue;
            ushort block = _client.World.GetBlock(pos);
            var view = Hives.View(shown);
            if (!Hives.IsInhabited(block) || view.Strength <= 0) continue;
            seen.Add(pos);
            int strength = Math.Min(view.Strength, Flying.Length - 1);
            if (!_swarms.TryGetValue(pos, out var s) || s.Strength != strength || s.Block != block)
            {
                if (s.Node is not null) s.Node.QueueFree();
                var node = Bees(block, strength);
                node.Position = _renderer.ToLocal(pos);
                AddChild(node);
                _swarms[pos] = s = (strength, block, node);
            }
            s.Node.Visible = fly && !view.Resting;
        }
        foreach (var pos in _swarms.Keys.Where(p => !seen.Contains(p)).ToList())
        {
            _swarms[pos].Node.QueueFree();
            _swarms.Remove(pos);
        }
    }

    /// <summary>Vor dem Flugloch fliegen sie an und ab, ein Teil kreist über dem Stock; steht er offen, mehr davon.</summary>
    private static Node3D Bees(ushort block, int strength)
    {
        bool open = Hives.IsOpen(block);
        int n = Flying[strength], above = open ? n / 2 : n / 4;
        float top = Hives.IsLog(block) || AutoHives.Is(block) ? 0.95f : (Hives.FloorHeight + Hives.Magazines(block) * Hives.MagazineHeight) / 16f;
        int facing = Modern.FacingOf(block);
        var ahead = new Vector3(0, 0, 1).Rotated(Vector3.Up, -facing * Mathf.Pi / 2);
        var root = new Node3D();
        var middle = new Vector3(0.5f, 0, 0.5f);
        root.AddChild(BeeParticles.Swarm(middle + ahead * 0.72f + new Vector3(0, AutoHives.Is(block) ? 0.62f : 0.34f, 0), 0.62f, Math.Max(1, n - above), BeesSeenFrom));
        if (above > 0) root.AddChild(BeeParticles.Swarm(middle + new Vector3(0, top + 0.12f, 0), 0.95f, above, BeesSeenFrom));
        return root;
    }
}
