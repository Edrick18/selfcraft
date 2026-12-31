using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Butterfässer, soweit sie sich bewegen: der Stößel geht auf und ab, solange jemand stampft; fertige Butter liegt auf dem Deckel. Kommt von einer Seite eine Welle,
/// steht dort ein Lager mit einer Kurbelscheibe, und deren Pleuelstange hebt den Stößel.
/// </summary>
public partial class ChurnRenderer : Node3D
{
    private const float SeenFrom = 48;

    private sealed class Churn
    {
        public required MeshInstance3D Plunger, Butter;
        public (int Butter, int Sky, int Block) Built = (-1, -1, -1);
        public float Phase; // 0 = unten, 1 = wieder unten
        public int Side = -1; // Seite der Welle (Richtung wie PowerNet.Dirs)
        public MeshInstance3D[] Drive = []; // Lager, Scheibe, Stange, Arm
        public float Lift;
        public double Look;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Churn> _churns = new();

    public ChurnRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Der Stößel ist unten aufgestoßen.</summary>
    public event Action<BlockPos>? Struck;

    /// <summary>Für den Probelauf: wie hoch der Stößel gerade steht (Pixel), oder null.</summary>
    public float? LiftAt(BlockPos pos) => _churns.TryGetValue(pos, out var c) ? c.Lift : null;

    /// <summary>Für den Probelauf: an welcher Seite die Welle angreift, −1 ohne Welle.</summary>
    public int SideAt(BlockPos pos) => _churns.TryGetValue(pos, out var c) ? c.Side : -1;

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
        c.Lift = Lift(c.Phase);
        if (c.Side >= 0)
        {
            float angle = _rotors.SpinAt(pos, c.Side);
            var (lift, tilt) = Models.ChurnCrank(angle);
            c.Lift = lift;
            var frame = new Transform3D(new Basis(Vector3.Up, c.Side switch { 0 => 0, 1 => Mathf.Pi, 4 => -Mathf.Pi / 2, _ => Mathf.Pi / 2 }), at);
            var hub = new Vector3(0, 0.5f, 0);
            c.Drive[0].Transform = frame;
            c.Drive[1].Transform = frame * new Transform3D(new Basis(Vector3.Right, angle), hub);
            c.Drive[2].Transform = frame * new Transform3D(new Basis(Vector3.Right, tilt), hub + new Vector3(0, Mathf.Cos(angle), Mathf.Sin(angle)) * (Models.ChurnThrow / 16));
            c.Drive[3].Transform = frame * new Transform3D(Basis.Identity, new Vector3(0, lift / 16, 0));
        }
        c.Plunger.Position = at + new Vector3(0, c.Lift / 16, 0);
    }

    /// <summary>Kommt eine Welle dazu oder weg, entstehen oder verschwinden Lager, Scheibe, Stange und Arm.</summary>
    private void Connect(BlockPos pos, Churn c)
    {
        int side = PowerNet.ChurnShaft(_client.World, pos);
        if (side == c.Side) return;
        foreach (var part in c.Drive) part.QueueFree();
        c.Side = side;
        c.Drive = side < 0 ? [] : [Part(), Part(), Part(), Part()];
        foreach (var part in c.Drive) AddChild(part);
        c.Built = (-1, -1, -1);
    }

    /// <summary>Langsam hinauf, schneller hinab.</summary>
    private static float Lift(float phase) => Models.ChurnLift * (phase < 0.6f ? Mathf.SmoothStep(0, 1, phase / 0.6f) : 1 - Mathf.Pow((phase - 0.6f) / 0.4f, 2));

    public override void _Process(double delta)
    {
        foreach (var pos in _churns.Keys.Where(p => !_rotors.Churns.Contains(p)).ToList())
        {
            _churns[pos].Plunger.QueueFree();
            _churns[pos].Butter.QueueFree();
            foreach (var part in _churns[pos].Drive) part.QueueFree();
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
        if ((c.Look -= delta) <= 0)
        {
            c.Look = 0.4;
            Connect(pos, c);
        }
        var view = Churning.View(_client.Displays.GetValueOrDefault(pos));
        var (sky, block) = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (c.Built != (view.Butter, sky, block))
        {
            c.Built = (view.Butter, sky, block);
            c.Plunger.Mesh = Build(Models.ChurnPlunger(), sky, block);
            c.Butter.Mesh = Models.ChurnButter(view.Butter) is { } lumps ? Build(lumps, sky, block) : null;
            if (c.Side >= 0)
            {
                IReadOnlyList<ModelBox>[] forms = [Models.ChurnBearing(), Models.ChurnDisc(), Models.ChurnRod(), Models.ChurnArm()];
                for (int i = 0; i < forms.Length; i++) c.Drive[i].Mesh = Build(forms[i], sky, block, 0);
            }
            Place(pos, c);
        }
        if (c.Side >= 0) // die Welle bewegt ihn, auch wenn nichts darin ist; aufstoßen hört man ihn nur in der Milch
        {
            float before = c.Lift;
            Place(pos, c);
            bool sinks = c.Lift < before;
            if (!sinks && c.Phase > 0 && view.Liters > 0) Struck?.Invoke(pos);
            if (c.Lift != before) c.Phase = sinks ? 1 : 0;
            return;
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

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes, int sky, int block, float middle = 0.5f)
    {
        var m = new MeshData();
        // die Knoten sitzen in der Blockmitte
        Models.Emit(m, boxes, -middle, 0, -middle, sky / 15f, block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }
}
