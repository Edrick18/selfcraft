using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet, was auf den Waffenbänken und Schnitzböcken liegt (<see cref="GameClient.Benches"/>): das Werkstück, wie weit es ist, und davor die Teile, die noch warten. Wie
/// ein Stück wächst, steht im Kern (<see cref="Models.SceneOf"/>), auch für Bögen und alles, was später an die Bank kommt. Solange jemand arbeitet, liegt
/// sein Werkzeug an der Stelle und bewegt sich.
/// </summary>
public partial class WeaponBenchRenderer : Node3D
{
    private const float LooseScale = 0.2f, ToolScale = 0.34f;

    /// <summary>Höhe der Platte; das Werkstück liegt auf zwei Klötzen etwas darüber.</summary>
    private const float Top = WeaponBench.Top / 16f, Lift = 1.5f / 16;

    /// <summary>
    /// Wie weit vor der Mitte das Werkstück und die wartenden Teile liegen; hinten steht der Werkzeughalter. Am Schnitzbock ist die Fläche schmaler, und der
    /// Klemmkopf hinten hält das Stück fest: Dort liegt es ohne Klötze, mit dem Griff unter dem Kopf.
    /// </summary>
    private const float WorkZ = 0.06f, FlatZ = 0.01f, LooseZ = 0.37f, HorseZ = -0.17f, HorseLooseZ = 0.22f;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly ParticleRenderer _particles;
    private readonly Dictionary<BlockPos, Bench> _benches = new();
    private double _relight;

    public WeaponBenchRenderer(GameClient client, WorldRenderer renderer, ParticleRenderer particles)
    {
        _client = client;
        _renderer = renderer;
        _particles = particles;
    }

    private sealed class Bench
    {
        public required Node3D Pivot { get; init; }
        public required MeshInstance3D Work { get; init; }
        public required MeshInstance3D Tool { get; init; }
        public List<MeshInstance3D> Loose { get; } = [];
        public BenchView? View;
        public ushort Block, ToolItem;
        public (int Sky, int Block) Light = (-1, -1);
        public bool Dirty = true;
        public int Parts;
        public Vector3 At; // wo gerade gearbeitet wird: von der Mitte nach rechts, Höhe, nach vorn (Blöcke)
        public double Phase, Dust;
    }

    /// <summary>Für den Probelauf: aus wie vielen Quadern das Werkstück besteht und wie viele Teile daneben liegen.</summary>
    public (int Work, int Loose) PartsAt(BlockPos pos) => _benches.TryGetValue(pos, out var b) ? (b.Parts, b.Loose.Count) : (0, 0);

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Der Server meldet etwas Neues an dieser Stelle.</summary>
    public void Refresh(BlockPos pos)
    {
        if (!_client.Benches.TryGetValue(pos, out var view))
        {
            if (_benches.Remove(pos, out var gone)) gone.Pivot.QueueFree();
            return;
        }
        if (!_benches.TryGetValue(pos, out var b))
        {
            b = new Bench { Pivot = new Node3D(), Work = Part(), Tool = Part() };
            b.Tool.Visible = false;
            b.Pivot.AddChild(b.Work);
            b.Pivot.AddChild(b.Tool);
            AddChild(b.Pivot);
            _benches[pos] = b;
            Place(pos, b);
        }
        b.View = view;
        b.Dirty = true;
        Rebuild(pos, b);
    }

    private static MeshInstance3D Part() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

    public override void _Process(double delta)
    {
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = 0.5;
        foreach (var (pos, b) in _benches)
        {
            if (relight || b.Dirty || _client.World.GetBlock(pos) != b.Block) Rebuild(pos, b);
            MoveTool(pos, b, delta);
        }
    }

    private void Rebuild(BlockPos pos, Bench b)
    {
        bool loaded = _client.World.IsLoaded(pos.X, pos.Y, pos.Z);
        ushort block = _client.World.GetBlock(pos);
        b.Pivot.Visible = loaded && WeaponBench.Is(block);
        if (!b.Pivot.Visible || b.View is not { } view) return;
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (!b.Dirty && block == b.Block && light == b.Light) return;
        b.Dirty = false;
        (b.Block, b.Light) = (block, light);
        b.Pivot.Rotation = new Vector3(0, -Mathf.Pi / 2 * Modern.FacingOf(block), 0);
        bool horse = WeaponBench.IsHorse(block);

        foreach (var old in b.Loose) old.QueueFree();
        b.Loose.Clear();
        var scene = Models.SceneOf(view, _client.Guns);
        b.Work.Visible = scene is { Work.Count: > 0 };
        b.Parts = scene?.Work.Count ?? 0;
        if (scene is null) return;
        if (scene.Work.Count > 0)
        {
            var m = new MeshData();
            Models.Emit(m, scene.Work, 0, 0, 0, light.Sky / 15f, light.Block / 15f);
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
            mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
            b.Work.Mesh = mesh;
            // im Rahmen der Waffen liegt sie auf der Seite: das Schloss (+X) nach oben, der Lauf (+Y) nach rechts, das Visier (+Z) nach hinten; ein Bogen liegt
            // flach, die Sehne (+X) nach vorn
            var lying = scene.Flat ? new Basis(Vector3.Back, Vector3.Right, Vector3.Up) : new Basis(Vector3.Up, Vector3.Right, Vector3.Forward);
            var box = mesh.GetAabb(); // auf die Klötze legen, egal wie dick es ist
            float thin = scene.Flat ? box.Position.Z : box.Position.X, floor = Top + (horse || scene.Stands ? 0.002f : Lift);
            float z = horse ? HorseZ : scene.Flat ? FlatZ - scene.Across / 16 * scene.Scale : WorkZ;
            b.Work.Transform = new Transform3D(lying.Scaled(Vector3.One * scene.Scale), new Vector3(-scene.Middle / 16 * scene.Scale, floor - thin * scene.Scale, z));
            b.At = new Vector3((scene.WorkAt - scene.Middle) / 16 * scene.Scale, floor + (scene.Stands ? box.Size.X * scene.Scale : 0), z);
        }

        // Was noch wartet, liegt in einer Reihe an der Vorderkante, auf der Waffenbank rechts neben dem Schraubstock
        for (int i = 0; i < scene.Loose.Count; i++)
        {
            var s = scene.Loose[i];
            var piece = ItemMeshes.Create(s, _client.Guns, LooseScale);
            var bounds = piece.Mesh.GetAabb();
            float x = (horse ? 0 : 0.17f) + (i - (scene.Loose.Count - 1) / 2f) * Mathf.Min(0.24f, (horse ? 0.86f : 0.58f) / scene.Loose.Count);
            // flach hingelegt: dünne Dinge kippen auf den Rücken
            bool lay = bounds.Size.Y > 1.4f * bounds.Size.Z;
            var turn = lay ? new Basis(Vector3.Right, -Mathf.Pi / 2) : new Basis(Vector3.Up, 0.5f);
            float low = (lay ? bounds.Position.Z : bounds.Position.Y) * LooseScale;
            var mid = turn * (bounds.GetCenter() * LooseScale);
            piece.Transform = new Transform3D(turn.Scaled(Vector3.One * LooseScale), new Vector3(x - mid.X, Top + 0.002f - low, (horse ? HorseLooseZ : LooseZ) - mid.Z));
            ItemMeshes.SetLight(piece, light.Sky, light.Block);
            b.Pivot.AddChild(piece);
            b.Loose.Add(piece);
        }
    }

    /// <summary>Womit dieser Schritt gemacht wird, als Bild an der Bank (das eigene Werkzeug sieht man zusätzlich in der Hand).</summary>
    private static ushort ToolItem(BenchTool tool) => tool switch
    {
        BenchTool.Knife => ItemIds.FlintKnife,
        BenchTool.Hammer => Metals.Tool(Metal.Iron, MetalTool.Hammer),
        BenchTool.Drill => ItemIds.SpoonBit,
        _ => ItemIds.GunFile,
    };

    private void MoveTool(BlockPos pos, Bench b, double delta)
    {
        bool works = b.View is { Working: true } && b.Pivot.Visible && WeaponBench.Plan(b.View.Plan) is { };
        b.Tool.Visible = works;
        if (!works) return;
        var plan = WeaponBench.Plan(b.View!.Plan)!;
        var tool = plan.Steps[Math.Min(b.View.Step, plan.Steps.Length - 1)].Tool;
        ushort item = ToolItem(tool);
        if (item != b.ToolItem)
        {
            b.ToolItem = item;
            b.Tool.Mesh = ItemMeshes.Get(item);
        }
        b.Phase += delta;
        float t = (float)(b.Phase / WeaponBench.SoundSeconds % 1), wave = Mathf.Sin(t * Mathf.Tau);
        // Netz der Werkzeuge: der Stiel läuft von links unten nach rechts oben; aufrecht drehen, dann so neigen, dass die Spitze an der Stelle liegt und der
        // Griff schräg nach oben zum Arbeitenden zeigt
        var upright = new Basis(Vector3.Back, Mathf.DegToRad(-Models.ToolTurn));
        var (lean, at) = tool switch
        {
            BenchTool.Hammer => (new Basis(Vector3.Right, -1.95f + 0.75f * Mathf.Max(0, wave)), new Vector3(0, 0.07f + 0.1f * Mathf.Max(0, wave), 0)),
            BenchTool.Drill => (new Basis(Vector3.Back, Mathf.Pi / 2) * new Basis(Vector3.Up, (float)b.Phase * 7), new Vector3(0.36f - 0.02f * wave, 0.02f, 0)),
            BenchTool.File => (new Basis(Vector3.Up, 0.35f) * new Basis(Vector3.Right, -1.75f), new Vector3(0.02f * wave, 0.075f, -0.05f + 0.06f * wave)),
            _ => (new Basis(Vector3.Up, 0.6f) * new Basis(Vector3.Right, -1.95f), new Vector3(-0.07f * wave, 0.07f, 0)),
        };
        var head = lean * upright;
        // die Spitze (Kopf) liegt an der Arbeitsstelle
        var box = b.Tool.Mesh.GetAabb();
        var tip = upright.Inverse() * new Vector3(0, (upright * box.GetCenter()).Y + box.Size.Length() * 0.36f, 0);
        b.Tool.Transform = new Transform3D(head.Scaled(Vector3.One * ToolScale), b.At + at - head * (tip * ToolScale));
        ItemMeshes.SetLight(b.Tool, b.Light.Sky, b.Light.Block);

        b.Dust -= delta;
        if (b.Dust > 0) return;
        b.Dust = WeaponBench.SoundSeconds / 2;
        var spot = b.Pivot.Transform * (b.At + new Vector3(0, 0.06f, 0.02f));
        var o = _renderer.Origin;
        _particles.OnBenchWork(new Vec3d(spot.X + o.X, spot.Y + o.Y, spot.Z + o.Z), tool, b.View.Laid.Length > 0 ? b.View.Laid[0] : ItemStack.Empty, _client.Guns);
    }

    private void Place(BlockPos pos, Bench b) => b.Pivot.Position = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    private void Reposition()
    {
        foreach (var (pos, b) in _benches) Place(pos, b);
    }
}
