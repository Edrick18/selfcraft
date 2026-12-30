using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Butterfässer, soweit sie sich bewegen: der Stößel geht auf und ab, solange jemand stampft; fertige Butter liegt auf dem Deckel.</summary>
public partial class ChurnRenderer : Node3D
{
    private const float SeenFrom = 48;

    private sealed class Churn
    {
        public required MeshInstance3D Plunger, Butter;
        public (int Butter, int Sky, int Block) Built = (-1, -1, -1);
        public float Phase; // 0 = unten, 1 = wieder unten
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Churn> _churns = new();

    public ChurnRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Der Stößel ist unten aufgestoßen.</summary>
    public event Action<BlockPos>? Struck;

    /// <summary>Für den Probelauf: wie hoch der Stößel gerade steht (Pixel), oder null.</summary>
    public float? LiftAt(BlockPos pos) => _churns.TryGetValue(pos, out var c) ? Lift(c.Phase) : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, c) in _churns) Place(pos, c);
    }

    private void Place(BlockPos pos, Churn c)
    {
        var at = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);
        c.Butter.Position = at;
        c.Plunger.Position = at + new Vector3(0, Lift(c.Phase) / 16, 0);
    }

    /// <summary>Langsam hinauf, schneller hinab.</summary>
    private static float Lift(float phase) => Models.ChurnLift * (phase < 0.6f ? Mathf.SmoothStep(0, 1, phase / 0.6f) : 1 - Mathf.Pow((phase - 0.6f) / 0.4f, 2));

    public override void _Process(double delta)
    {
        foreach (var pos in _churns.Keys.Where(p => !_rotors.Churns.Contains(p)).ToList())
        {
            _churns[pos].Plunger.QueueFree();
            _churns[pos].Butter.QueueFree();
            _churns.Remove(pos);
        }
        foreach (var pos in _rotors.Churns) Step(pos, (float)delta);
    }

    private void Step(BlockPos pos, float delta)
    {
        if (!_churns.TryGetValue(pos, out var c))
        {
            _churns[pos] = c = new Churn { Plunger = Part(), Butter = Part() };
            AddChild(c.Plunger);
            AddChild(c.Butter);
            Place(pos, c);
        }
        var view = Churning.View(_client.Displays.GetValueOrDefault(pos));
        var (sky, block) = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (c.Built != (view.Butter, sky, block))
        {
            c.Built = (view.Butter, sky, block);
            c.Plunger.Mesh = Build(Models.ChurnPlunger(), sky, block);
            c.Butter.Mesh = Models.ChurnButter(view.Butter) is { } lumps ? Build(lumps, sky, block) : null;
        }
        // ein angefangener Hub geht zu Ende, auch wenn man loslässt
        bool moving = view.Moving || _rotors.HandTurning == pos && Churning.HasWork(view);
        if (!moving && c.Phase == 0) return;
        c.Phase += delta / (float)Churning.StrokeSeconds;
        if (c.Phase >= 1)
        {
            c.Phase = moving ? c.Phase - 1 : 0;
            Struck?.Invoke(pos);
        }
        Place(pos, c);
    }

    private static MeshInstance3D Part() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom };

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes, int sky, int block)
    {
        var m = new MeshData();
        // die Knoten sitzen in der Blockmitte
        Models.Emit(m, boxes, -0.5f, 0, -0.5f, sky / 15f, block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }
}
