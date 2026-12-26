using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet, was sich im Hof von allein bewegt: die Ernte-Portale (Fahrwerke, Querträger, Katze, Arm mit Greifer, rollende Räder) und die
/// Lüfterräder der Klimageräte. Jedes Netz wird einmal gebaut, je Bild ändert sich nur seine Stellung. Die Stellung der Portale kommt vom
/// Server (<see cref="GantryView"/>), ob ein Lüfter läuft, steht in der Kennung des Blocks.
/// </summary>
public partial class EstateRenderer : Node3D
{
    private const double RelightSeconds = 1;
    private const float SeenFrom = 200, FanSeenFrom = 60;

    /// <summary>Drehzahl des Lüfters (Bogenmaß je Sekunde), und so viele Sekunden braucht er zum Anlaufen und Auslaufen.</summary>
    private const float FanSpin = 17, FanRamp = 1.6f;

    /// <summary>So schnell gehen die Backen des Greifers auf und zu (ganze Wege je Sekunde).</summary>
    private const float JawSpeed = 4.5f;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Portal> _portals = new();
    private readonly Dictionary<BlockPos, Fan> _fans = new();
    private double _relight;

    private sealed class Portal
    {
        public required GantryView View { get; init; }
        public (int Facing, int Width, bool On) Form { get; set; } = (-1, 0, false);
        public (int Sky, int Block) Light { get; set; }
        public Node3D Root { get; } = new();
        public MeshInstance3D Bridge { get; } = Part(SeenFrom, true);
        public MeshInstance3D Trolley { get; } = Part(SeenFrom, true);
        public MeshInstance3D Outer { get; } = Part(SeenFrom, true);
        public MeshInstance3D Inner { get; } = Part(SeenFrom, true);
        public MeshInstance3D[] Wheels { get; } = [Part(SeenFrom, false), Part(SeenFrom, false), Part(SeenFrom, false), Part(SeenFrom, false)];
        public MeshInstance3D[] Jaws { get; } = [Part(SeenFrom, false), Part(SeenFrom, false)];

        /// <summary>Wie weit der Greifer offen ist (0 zu bis 1).</summary>
        public float Open { get; set; }

        public IEnumerable<MeshInstance3D> All => [Bridge, Trolley, Outer, Inner, .. Wheels, .. Jaws];
    }

    private sealed class Fan
    {
        public ushort Id { get; set; }
        public (int Sky, int Block) Light { get; set; } = (-1, -1);
        public MeshInstance3D Node { get; } = Part(FanSeenFrom, false);
        public float Angle { get; set; }
        public float Speed { get; set; }
    }

    private static MeshInstance3D Part(float seen, bool shadow) => new()
    {
        CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = seen,
    };

    public EstateRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Für den Probelauf: Stellung, in der das Portal an diesem Schaltkasten gerade gezeichnet ist, oder null.</summary>
    public GantryPose? PoseAt(BlockPos core) => _portals.TryGetValue(core, out var p) ? p.View.Shown : null;

    /// <summary>Für den Probelauf: wie weit sich das Lüfterrad gedreht hat und wie schnell es dreht, oder null.</summary>
    public (float Angle, float Speed)? FanAt(BlockPos pos) => _fans.TryGetValue(pos, out var f) ? (f.Angle, f.Speed) : null;

    /// <summary>Was gerade läuft, für die Dauerklänge: fahrende Portale (dort, wo sie sind) und Lüfter.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Volume)> Sounding
    {
        get
        {
            foreach (var (core, p) in _portals)
            {
                if (!p.View.State.Moving || p.View.Pose == p.View.State.Target) continue;
                var (ax, az) = Estate.Along(p.View.State.Facing);
                double along = p.View.Shown.Along;
                yield return (Sound.LoopGears, new Vec3d(core.X + 0.5 + ax * along, core.Y + 1, core.Z + 0.5 + az * along), 0.8f);
            }
            foreach (var (pos, f) in _fans)
                if (Modern.IsOn(f.Id)) yield return (Sound.LoopHum, pos.Center, 1f);
        }
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    // ---------------- Lüfter ----------------

    /// <summary>Hat dieser Block hier ein eigenes Teil? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => Estate.IsClimateUnit(id);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _fans.Keys.Where(p => p.Chunk == cp).ToList()) RemoveFan(pos);
    }

    /// <summary>Ein Block hat sich geändert: Lüfterrad anlegen, neu bauen oder entfernen.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (!Estate.IsClimateUnit(id))
        {
            RemoveFan(pos);
            return;
        }
        if (!_fans.TryGetValue(pos, out var f))
        {
            _fans[pos] = f = new Fan();
            AddChild(f.Node);
        }
        bool same = f.Id != 0 && Estate.Standing(f.Id) == Estate.Standing(id) && Modern.FacingOf(f.Id) == Modern.FacingOf(id);
        f.Id = id;
        if (!same) f.Light = (-1, -1);
        BuildFan(pos, f);
        PlaceFan(pos, f);
    }

    private void RemoveFan(BlockPos pos)
    {
        if (_fans.Remove(pos, out var f)) f.Node.QueueFree();
    }

    private void BuildFan(BlockPos pos, Fan f)
    {
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (light == f.Light) return;
        f.Light = light;
        f.Node.Mesh = Build(Models.ClimateFan(f.Id), Modern.FacingOf(f.Id), light);
    }

    private void PlaceFan(BlockPos pos, Fan f)
    {
        int facing = Modern.FacingOf(f.Id);
        var (x, y, z, _) = Models.ClimateFanAt(f.Id);
        var (tx, ty, tz) = Models.Turn(Models.EstateDir(facing), (x - 8, y, z - 8));
        var (fx, fz) = Facings.Dir(facing);
        f.Node.Transform = new Transform3D(new Basis(new Vector3(-fx, 0, -fz), -f.Angle), _renderer.ToLocal(pos) + new Vector3(0.5f + tx / 16, ty / 16, 0.5f + tz / 16));
    }

    // ---------------- Portale ----------------

    private static ArrayMesh Build(IReadOnlyList<ModelBox> parts, int facing, (int Sky, int Block) light)
    {
        var m = new MeshData();
        Models.Emit(m, parts, 0, 0, 0, light.Sky / 15f, light.Block / 15f, Models.EstateDir(facing));
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
        mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
        return mesh;
    }

    private void BuildPortal(BlockPos core, Portal p)
    {
        var state = p.View.State;
        var form = (state.Facing, state.Width, On: Modern.IsOn(_client.World.GetBlock(core)));
        // Licht auf halber Breite in Höhe des Querträgers: das Portal ist zu groß für das Licht eines einzelnen Blocks am Boden
        var at = Estate.At(core, state.Facing, (int)System.Math.Round(p.View.Shown.Along), state.Width / 2);
        var light = LightSpots.Of(_client.World).At(at.X, at.Y + Estate.ClearHeight, at.Z);
        if (form == p.Form && light == p.Light) return;
        (p.Form, p.Light) = (form, light);
        p.Bridge.Mesh = Build(Models.GantryBridge(state.Width, form.On), state.Facing, light);
        p.Trolley.Mesh = Build(Models.GantryTrolley, state.Facing, light);
        p.Outer.Mesh = Build(Models.GantryArmOuter, state.Facing, light);
        p.Inner.Mesh = Build(Models.GantryArmInner, state.Facing, light);
        var wheel = Build(Models.GantryWheel, state.Facing, light);
        foreach (var w in p.Wheels) w.Mesh = wheel;
        for (int i = 0; i < 2; i++) p.Jaws[i].Mesh = Build(Models.GantryJaw(i * 2 - 1), state.Facing, light);
    }

    private void PlacePortal(BlockPos core, Portal p)
    {
        var state = p.View.State;
        var pose = p.View.Shown;
        var (ax, az) = Estate.Along(state.Facing);
        var (fx, fz) = Facings.Dir(state.Facing);
        Vector3 along = new(ax, 0, az), across = new(fx, 0, fz);
        p.Root.Position = _renderer.ToLocal(core) + new Vector3(0.5f, 0, 0.5f) + along * (float)pose.Along;
        var trolley = across * ((float)pose.Across + 1);
        // Der Arm läuft sanft an und aus
        float arm = (float)pose.Arm, drop = arm * arm * (3 - 2 * arm) * Models.GantryArmTravel / 16;
        p.Trolley.Position = trolley;
        p.Outer.Position = trolley + Vector3.Down * (drop / 2);
        p.Inner.Position = trolley + Vector3.Down * drop;
        for (int i = 0; i < 2; i++)
        {
            int side = i * 2 - 1;
            p.Jaws[i].Transform = new Transform3D(new Basis(across, -side * p.Open * Mathf.DegToRad(Models.GantryJawOpen)),
                p.Inner.Position + along * (side * Models.GantryJawX / 16) + Vector3.Up * (Models.GantryJawY / 16));
        }
        var roll = new Basis(across, (float)(pose.Along * 16 / Models.GantryWheelRadius % Mathf.Tau));
        for (int i = 0; i < 4; i++)
            p.Wheels[i].Transform = new Transform3D(roll, along * (((i & 1) * 2 - 1) * Models.GantryWheelX / 16) + across * ((i >> 1) * (state.Width + 1)) + Vector3.Up * (Models.GantryWheelY / 16));
    }

    public override void _Process(double delta)
    {
        foreach (var core in _portals.Keys.Where(k => !_client.Gantries.TryGetValue(k, out var v) || v != _portals[k].View).ToList())
        {
            _portals[core].Root.QueueFree();
            _portals.Remove(core);
        }
        foreach (var (core, view) in _client.Gantries)
        {
            if (_portals.ContainsKey(core)) continue;
            var p = new Portal { View = view };
            foreach (var part in p.All) p.Root.AddChild(part);
            AddChild(p.Root);
            _portals[core] = p;
        }
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        foreach (var (core, p) in _portals)
        {
            p.View.Step(delta);
            var state = p.View.State;
            if (relight || p.Form != (state.Facing, state.Width, Modern.IsOn(_client.World.GetBlock(core)))) BuildPortal(core, p);
            // Auf dem Weg hinunter offen, unten zugreifen, zu wieder hinauf
            bool reaching = state.Moving && state.Target.Arm > 0 && p.View.Pose is { Arm: > 0.02 and < 0.9 };
            p.Open = Mathf.MoveToward(p.Open, reaching ? 1 : 0, (float)delta * JawSpeed);
            PlacePortal(core, p);
        }
        foreach (var (pos, f) in _fans)
        {
            if (relight) BuildFan(pos, f);
            f.Speed = Mathf.MoveToward(f.Speed, Modern.IsOn(f.Id) ? FanSpin : 0, (float)delta * FanSpin / FanRamp);
            if (f.Speed <= 0) continue;
            f.Angle = (f.Angle + f.Speed * (float)delta) % Mathf.Tau;
            PlaceFan(pos, f);
        }
    }

    private void Reposition()
    {
        foreach (var (core, p) in _portals) PlacePortal(core, p);
        foreach (var (pos, f) in _fans) PlaceFan(pos, f);
    }
}
