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
/// Zeichnet, was sich am Handbohrer ändert: die Stange mit dem Quergriff (sie dreht sich und sinkt), die Verlängerungsstangen, die noch am
/// Dreibein lehnen, und den Kern in der Kiste. Dreibein und Kiste stehen im Chunk-Netz. Den Stand schickt der Server je Schicht
/// (<see cref="DrillView"/>); dazwischen rechnet das Spiel mit dem gemeldeten Tempo weiter.
/// </summary>
public partial class DrillRenderer : Node3D
{
    private const double RelightSeconds = 1;
    private const float SeenFrom = 90, SmallSeenFrom = 40;

    /// <summary>Umdrehungen der Stange (Bogenmaß je Sekunde) und so schnell greift man am Ende eines Hubs wieder nach oben (Bildpunkte je Sekunde).</summary>
    private const float Spin = 5.2f, LiftSpeed = 62;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Rig> _rigs = new();
    private double _relight;

    private sealed class Rig
    {
        public DrillView? View { get; set; }
        public (ushort Bit, bool Hanging, int Facing, int Spares, int Sky, int Block) Form { get; set; } = (0, false, -1, 0, 0, 0);
        public (int Hole, int Count, int Facing, int Sky, int Block) Core { get; set; } = (0, 0, -1, 0, 0);
        public MeshInstance3D String { get; } = Part(SeenFrom, true);
        public MeshInstance3D Spares { get; } = Part(SmallSeenFrom, true);
        public MeshInstance3D Slices { get; } = Part(SmallSeenFrom, false);

        /// <summary>So lange ist die letzte Meldung her.</summary>
        public double Since { get; set; }
        public float Angle { get; set; }

        /// <summary>So weit ist der Griff gerade unten (Bildpunkte).</summary>
        public float Drop { get; set; }

        public float Progress => View is null ? 0 : (float)System.Math.Min(1, View.Progress + View.Speed * Since);
    }

    private static MeshInstance3D Part(float seen, bool shadow) => new()
    {
        CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = seen,
    };

    public DrillRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Für den Probelauf: wie weit sich die Stange gedreht hat und wie weit der Griff unten ist, oder null.</summary>
    public (float Angle, float Drop)? PoseAt(BlockPos foot) => _rigs.TryGetValue(foot, out var r) ? (r.Angle, r.Drop) : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Stangen, die noch nicht im Loch stecken.</summary>
    private static int SparesOf(DrillView v)
    {
        int over = v.Layers.Length + (v.Progress > 0 ? 1 : 0) - Prospecting.DrillReach;
        return System.Math.Max(0, v.Rods - System.Math.Max(0, (over + Prospecting.RodReach - 1) / Prospecting.RodReach));
    }

    public override void _Process(double delta)
    {
        foreach (var pos in _rigs.Keys.Where(p => !Stands(p)).ToList())
        {
            var r = _rigs[pos];
            foreach (var part in (MeshInstance3D[])[r.String, r.Spares, r.Slices]) part.QueueFree();
            _rigs.Remove(pos);
        }
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        foreach (var (pos, view) in _client.Drills)
        {
            if (!_rigs.TryGetValue(pos, out var r))
            {
                if (!Stands(pos)) continue;
                _rigs[pos] = r = new Rig { Drop = view.Progress * Models.DrillStroke };
                foreach (var part in (MeshInstance3D[])[r.String, r.Spares, r.Slices]) AddChild(part);
            }
            bool news = !ReferenceEquals(r.View, view);
            if (news)
            {
                r.View = view;
                r.Since = 0;
            }
            else r.Since += delta;
            if (news || relight) Build(pos, r, view);
            float want = r.Progress * Models.DrillStroke;
            r.Drop = want >= r.Drop ? want : MathF.Max(want, r.Drop - LiftSpeed * (float)delta);
            if (view.Speed > 0) r.Angle = (r.Angle + Spin * (float)delta) % Mathf.Tau;
            Place(pos, r);
        }
    }

    private bool Stands(BlockPos pos) =>
        _client.Drills.ContainsKey(pos) && _client.World.GetBlock(pos) is var id && Prospecting.IsDrill(id) && !Prospecting.IsDrillTop(id);

    private void Build(BlockPos pos, Rig r, DrillView v)
    {
        int facing = Modern.FacingOf(_client.World.GetBlock(pos));
        var (sky, block) = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        var form = (v.Bit, v.Layers.Length == 0, facing, SparesOf(v), sky, block);
        if (form != r.Form)
        {
            r.Form = form;
            r.String.Mesh = Mesh(Models.DrillString(v.Bit, v.Layers.Length == 0), sky, block);
            r.Spares.Mesh = SparesOf(v) is > 0 and var n ? Mesh(Models.DrillSpares(n, facing), sky, block) : null;
        }
        var core = (v.Hole, v.Layers.Length, facing, sky, block);
        if (core == r.Core) return;
        r.Core = core;
        var slices = Models.DrillCoreMesh(v.Layers, facing, sky / 15f, block / 15f);
        r.Slices.Mesh = slices.Indices.Count > 0 ? Mesh(slices) : null;
    }

    private static ArrayMesh Mesh(IReadOnlyList<ModelBox> parts, int sky, int block)
    {
        var m = new MeshData();
        Models.Emit(m, parts, 0, 0, 0, sky / 15f, block / 15f);
        return Mesh(m);
    }

    private static ArrayMesh Mesh(MeshData m)
    {
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
        mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
        return mesh;
    }

    private void Place(BlockPos pos, Rig r)
    {
        var at = _renderer.ToLocal(pos);
        r.Spares.Position = r.Slices.Position = at;
        var (x, z) = Models.DrillAxis(r.Form.Facing);
        r.String.Transform = new Transform3D(new Basis(Vector3.Up, -r.Angle),
            at + new Vector3(x, Models.DrillGripTop - r.Drop, z) / 16);
    }

    private void Reposition()
    {
        foreach (var (pos, r) in _rigs) Place(pos, r);
    }
}
