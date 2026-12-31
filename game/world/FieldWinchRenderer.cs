using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Feldwinden, soweit sie sich bewegen: die Seiltrommel, das Seil bis zur Umlenkrolle und zurück, die Mähmaschine daran und das Rad der Rolle. Der Server meldet, wie weit
/// die Maschine draußen ist (<see cref="FieldMachines.Winch"/>); dazwischen fährt sie hier gleichmäßig weiter.
/// </summary>
public partial class FieldWinchRenderer : Node3D
{
    private const float SeenFrom = 96;

    private sealed class Part
    {
        public required MeshInstance3D Turning;
        public ushort Id;
        public (int Sky, int Block) Light = (-1, -1);
        public float Angle;

        // nur bei der Winde
        public MeshInstance3D? Rope;
        public FieldGear? Mower;
        public double At = double.NaN;
        public (double At, int Length, bool Mower, int Sky) Drawn;
        public (int Sky, int Block) MowerLight;
        public double Look;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Part> _parts = new();
    private readonly Dictionary<(ushort Id, int Sky, int Block), ArrayMesh> _meshes = new();

    public FieldWinchRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Für den Probelauf: wie weit die Mähmaschine an dieser Winde draußen ist, oder null ohne eine.</summary>
    public double? MowerAt(BlockPos winch) => _parts.TryGetValue(winch, out var p) && p.Mower is not null ? p.At : null;

    /// <summary>Für den Probelauf: wie weit Trommel oder Rolle gedreht sind (Bogenmaß).</summary>
    public float? TurnAt(BlockPos pos) => _parts.TryGetValue(pos, out var p) ? p.Angle : null;

    public override void _Ready() => _renderer.OriginShifted += Redraw;

    public override void _ExitTree() => _renderer.OriginShifted -= Redraw;

    private void Redraw()
    {
        foreach (var p in _parts.Values) p.Drawn = default;
    }

    public override void _Process(double delta)
    {
        foreach (var pos in _parts.Keys.Where(p => !_rotors.Ropeways.Contains(p)).ToList()) Remove(pos);
        foreach (var pos in _rotors.Ropeways) Known(pos);
        foreach (var (pos, p) in _parts)
            if (FieldMachines.IsWinch(p.Id)) Run(pos, p, delta);
        foreach (var (pos, p) in _parts)
        {
            var axis = Models.Turn(Models.BodyDir(p.Id), (1, 0, 0));
            p.Turning.Transform = new Transform3D(new Basis(new Vector3(axis.X, axis.Y, axis.Z), p.Angle), _renderer.ToLocal(pos) + new Vector3(0.5f, 0.5f, 0.5f));
        }
    }

    private void Remove(BlockPos pos)
    {
        var p = _parts[pos];
        _parts.Remove(pos);
        p.Turning.QueueFree();
        p.Rope?.QueueFree();
        p.Mower?.QueueFree();
    }

    private void Known(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (FieldMachines.FacingBase(id) == 0) return;
        if (_parts.TryGetValue(pos, out var p) && p.Id != id)
        {
            Remove(pos);
            p = null;
        }
        if (p is null)
        {
            _parts[pos] = p = new Part { Id = id, Turning = new MeshInstance3D { VisibilityRangeEnd = SeenFrom } };
            AddChild(p.Turning);
        }
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (light == p.Light) return;
        p.Light = light;
        if (!_meshes.TryGetValue((id, light.Sky, light.Block), out var mesh))
        {
            var m = new MeshData();
            Models.Emit(m, Models.FieldTurning(id)!, 0, 0, 0, light.Sky / 15f, light.Block / 15f, Models.BodyDir(id));
            _meshes[(id, light.Sky, light.Block)] = mesh = new ArrayMesh();
            BlockMaterials.AddSurfaces(mesh, m);
        }
        p.Turning.Mesh = mesh;
        p.Drawn = default;
    }

    private void Run(BlockPos pos, Part p, double delta)
    {
        var view = FieldMachines.Winch(_client.Displays.GetValueOrDefault(pos));
        var (dx, dz) = Facings.Dir(Facings.Of(p.Id));
        // Gleichmäßig hinterher: Der Server meldet Achtelblöcke, das Bild gleitet
        if (double.IsNaN(p.At) || Math.Abs(view.At - p.At) > 3) p.At = view.At;
        double before = p.At;
        p.At += Math.Clamp((view.At - p.At) * 2.5, -FieldMachines.HaulSpeed * 1.3, FieldMachines.HaulSpeed * 1.3) * Math.Min(delta, 0.1);
        float turn = (float)((p.At - before) * 16 / Models.RopeRadius);
        p.Angle = (p.Angle - turn) % MathF.Tau;
        if (view.Length > 0 && _parts.TryGetValue(pos.Offset(dx * view.Length, 0, dz * view.Length), out var sheave) && FieldMachines.IsSheave(sheave.Id))
        {
            // Steht die Rolle andersherum, zählt ihr Winkel auch andersherum
            float way = Facings.Of(sheave.Id) == Facings.Of(p.Id) ? 1 : -1;
            sheave.Angle = (sheave.Angle - turn * way) % MathF.Tau;
        }

        var foot = pos.Center + new Vec3d(dx * p.At, -0.5, dz * p.At);
        if (view.Mower != p.Mower is not null)
        {
            p.Mower?.QueueFree();
            p.Mower = view.Mower ? new FieldGear(FieldItems.Reaper, rope: true) : null;
            if (p.Mower is not null) AddChild(p.Mower);
        }
        if (p.Mower is { } mower)
        {
            if ((p.Look -= delta) <= 0)
            {
                p.Look = 0.3;
                var at = foot.ToBlockPos();
                p.MowerLight = LightSpots.Of(_client.World).At(at.X, at.Y + 1, at.Z);
            }
            // der Ursprung der Maschine liegt hinter ihrem Messer
            var origin = foot - new Vec3d(dx, 0, dz) * (Models.KnifeAhead / 16.0);
            mower.Transform = new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-dx, -dz)), _renderer.ToLocal(origin) + new Vector3(0, 0.4f / 16, 0));
            var load = view.Crop >= 0 && view.Table > 0 ? new ItemStack(FieldItems.Sheaf(view.Crop), view.Table) : ItemStack.Empty;
            mower.Step(p.At, view.Run == WinchRun.Out ? 0 : 1, load, p.MowerLight.Sky, p.MowerLight.Block);
        }
        var drawn = (Math.Round(p.At, 3), view.Length, view.Mower, p.Light.Sky * 16 + p.Light.Block);
        if (drawn == p.Drawn) return;
        p.Drawn = drawn;
        DrawRope(pos, p, view, dx, dz);
    }

    /// <summary>Oben läuft das Seil von der Trommel zur Rolle, unten zurück; am unteren Trum hängt die Mähmaschine mit ihren beiden Haken.</summary>
    private void DrawRope(BlockPos pos, Part p, WinchView view, int dx, int dz)
    {
        if (p.Rope is null) AddChild(p.Rope = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom });
        p.Rope.Visible = view.Length > 0;
        if (view.Length <= 0) return;
        const float half = 0.026f;
        double r = Models.RopeRadius / 16;
        int tile = Draft.TileOf(Draft.PlowTiles + 8);
        var m = new MeshData();
        var middle = pos.Center;
        Vec3d Point(double along, double up) => middle + new Vec3d(dx * along, up, dz * along);
        var lights = LightSpots.Of(_client.World);
        (float, float) Light(Vec3d at)
        {
            var (sky, block) = lights.At((int)Math.Floor(at.X), (int)Math.Floor(at.Y), (int)Math.Floor(at.Z));
            return (sky / 15f, block / 15f);
        }
        void Rope(Vec3d a, Vec3d b, double sag, int steps) =>
            Models.EmitWire(m, a, b, pos, Light, tile, half, half, steps, k => a + (b - a) * k - new Vec3d(0, sag * 4 * k * (1 - k), 0));
        int Steps(double length) => Math.Max(1, (int)Math.Ceiling(length / 2));
        Rope(Point(0, r), Point(view.Length, r), 0.02 + view.Length * 0.002, Steps(view.Length));
        if (view.Mower)
        {
            // Haken der Maschine: vorn 14, hinten 9,4 Pixel um ihren Ursprung
            double origin = p.At - Models.KnifeAhead / 16.0, low = -0.5 + 3.9 / 16;
            Rope(Point(0, -r), Point(origin - 10.8 / 16, low), 0.01, Steps(origin));
            Rope(Point(origin + 15.4 / 16, low), Point(view.Length, -r), 0.01, Steps(view.Length - origin));
        }
        else Rope(Point(0, -r), Point(view.Length, -r), 0.02 + view.Length * 0.002, Steps(view.Length));
        const int arc = 8; // um die Umlenkrolle
        for (int i = 0; i < arc; i++)
        {
            double a = Math.PI * i / arc, b = Math.PI * (i + 1) / arc;
            Rope(Point(view.Length + r * Math.Sin(a), r * Math.Cos(a)), Point(view.Length + r * Math.Sin(b), r * Math.Cos(b)), 0, 1);
        }
        p.Rope.Mesh = WireRenderer.ToMesh(m);
        p.Rope.Position = _renderer.ToLocal(pos);
    }
}
