using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Wo die beiden Hände am Griff eines Pflugs liegen.</summary>
public readonly record struct PlowGrip(Vec3d Right, Vec3d Left)
{
    public Vec3d Middle => (Right + Left) * 0.5;
}

/// <summary>
/// Gespanne: das Geschirr am Tier, dahinter der Hakenpflug oder der Karren an zwei Zugseilen. Wo der Pflug ist, sagt der Server nicht; er läuft dem
/// Tier nach derselben Regel nach wie dort (<see cref="Draft.Trail"/>). Gemeldet wird nur, ob die Schar im Boden geht und hinter welchem Tier ein
/// Karren rollt.
/// </summary>
public partial class EntityRenderer
{
    private const float TeamSeenFrom = 80;

    private sealed class Team
    {
        public required AnimalRig Rig { get; init; }
        public required BoneAttachment3D Harness { get; init; }
        public required MeshInstance3D Leather { get; init; }

        /// <summary>Ring rechts und die Mitte des Rückens, von der stehenden Figur aus.</summary>
        public required Vector3 Ring { get; init; }
        public required Vector3 Back { get; init; }

        public MeshInstance3D? Plow { get; set; }
        public MeshInstance3D? Bar { get; set; }
        public MeshInstance3D? Ropes { get; set; }

        public double Heading { get; set; }
        public Vec3d At { get; set; }

        /// <summary>0: die Schar geht im Boden, 1: der Pflüger hat sie angehoben. Dazu Höhe, Neigung und der Weg, nach dem der Pflug ruckt.</summary>
        public float Lift { get; set; } = 1;
        public double GroundY { get; set; } = double.NaN;
        public float Pitch { get; set; }
        public double Way { get; set; }
        public double Crumbs { get; set; }
    }

    private readonly Dictionary<int, Team> _teams = new();
    private readonly Dictionary<int, int> _carts = new(); // Tier → Karren
    private readonly List<int> _unhitched = new();
    private static readonly Dictionary<(EntityKind, byte, byte), (ArrayMesh Mesh, Vector3 Ring, Vector3 Back)> HarnessMeshes = new();
    private static ArrayMesh? _plowMesh, _barMesh;

    /// <summary>Die Schar reißt an dieser Stelle Erde auf und wirft sie zur Seite (Ort, Richtung, Boden darunter).</summary>
    public event Action<Vec3d, double, ushort>? SoilThrown;

    /// <summary>Für den Probelauf: wo der Pflug hinter diesem Tier geht und ob die Schar im Boden steckt.</summary>
    public (Vec3d At, bool InSoil)? PlowSeen(int animal) => _teams.TryGetValue(animal, out var t) && t.Plow is not null
        ? (t.At - Draft.Ahead(t.Heading) * Draft.ShareBehind(HalfOf(animal)), t.Lift < 0.3f) : null;

    /// <summary>Für den Probelauf: Hängt der Karren sichtbar an diesem Tier?</summary>
    public bool CartHitched(int animal) => _teams.TryGetValue(animal, out var t) && t.Bar is not null && t.Ropes?.Mesh is not null;

    /// <summary>Der Griff des Pflugs, den dieser Spieler gerade führt; null ohne Pflug.</summary>
    public PlowGrip? GripOf(int player)
    {
        foreach (var (id, t) in _teams)
        {
            if (t.Plow is null || !_client.Entities.TryGetValue(id, out var e) || e.Harness is not { Work: DraftWork.Plow } h || h.LedBy != player) continue;
            var origin = t.At.ToBlockPos();
            var corner = _renderer.ToLocal(origin);
            Vec3d Hand(float side)
            {
                var at = t.Plow.Transform * new Vector3(side * 0.2f, Models.PlowGripUp, Models.PlowGripBehind) - corner;
                return new Vec3d(origin.X + (double)at.X, origin.Y + (double)at.Y, origin.Z + (double)at.Z);
            }
            return new PlowGrip(Hand(1), Hand(-1));
        }
        return null;
    }

    /// <summary>Der nächste Pflug auf einem Blickstrahl, als das Tier, das ihn zieht: So nimmt man ihn auch vom Griff aus ab.</summary>
    public int? PlowOnRay(Vec3d eye, Vec3d dir, double reach)
    {
        (int Id, double Far)? best = null;
        foreach (var (id, t) in _teams)
        {
            if (t.Plow is null || double.IsNaN(t.GroundY)) continue;
            // in den Rahmen des Pflugs gedreht: vorn −Z, der Ursprung unter der Schar
            var from = eye - (t.At - Draft.Ahead(t.Heading) * Draft.ShareBehind(HalfOf(id))) with { Y = t.GroundY };
            double s = Math.Sin(t.Heading), c = Math.Cos(t.Heading);
            Vec3d Turned(Vec3d v) => new(v.X * c - v.Z * s, v.Y, v.X * s + v.Z * c);
            if (GameClient.RayBox(Turned(from), Turned(dir), new Vec3d(-0.4, -0.1, -1.1), new Vec3d(0.4, 1.15, 1.2)) is { } d && d <= reach && (best is null || d < best.Value.Far)) best = (id, d);
        }
        return best?.Id;
    }

    private double HalfOf(int id) => _visuals.TryGetValue(id, out var v) && v.Species is { } s ? Breeds.Def(s.Kind, s.Breed).HalfWidth : 0.5;

    private void ShowTeams(double delta, Vector3 eye)
    {
        _carts.Clear();
        foreach (var id in _visuals.Keys)
            if (_client.Entities.TryGetValue(id, out var c) && c.Kind == EntityKind.Cart && c.BehindAnimal != 0) _carts[c.BehindAnimal] = id;
        _unhitched.Clear();
        foreach (var (id, t) in _teams)
            if (!_visuals.TryGetValue(id, out var v) || v.Animal != t.Rig || !Pulls(id)) _unhitched.Add(id);
        foreach (int id in _unhitched) Unhitch(id);
        foreach (var (id, v) in _visuals)
            if (v.Animal is { } rig && v.Species is { } species && Pulls(id)) ShowTeam(id, v, rig, species, delta, eye);
    }

    private bool Pulls(int id) => _carts.ContainsKey(id) || _client.Entities.TryGetValue(id, out var e) && e.Harness is { Work: DraftWork.Plow };

    private void Unhitch(int id)
    {
        var t = _teams[id];
        _teams.Remove(id);
        t.Rig.Pulling = false;
        if (IsInstanceValid(t.Harness)) t.Harness.QueueFree();
        t.Plow?.QueueFree();
        t.Bar?.QueueFree();
        t.Ropes?.QueueFree();
    }

    private void ShowTeam(int id, Visual v, AnimalRig rig, (EntityKind Kind, byte Variant, byte Breed) species, double delta, Vector3 eye)
    {
        if (!_teams.TryGetValue(id, out var t)) _teams[id] = t = Hitch(v, rig, species);
        ItemMeshes.SetLight(t.Leather, v.SkyLight, v.BlockLight);
        double moved = Math.Sqrt((v.Current.X - t.At.X) * (v.Current.X - t.At.X) + (v.Current.Z - t.At.Z) * (v.Current.Z - t.At.Z));
        t.At = v.Current;
        t.Way += moved;
        bool near = (v.Node.GlobalPosition - eye).Length() < TeamSeenFrom;

        // Woran die Seile hängen: rechte und linke Kappe der Zugwaage
        Transform3D bar;
        if (_carts.TryGetValue(id, out int cartId) && _visuals.TryGetValue(cartId, out var cart))
        {
            Drop(t.Plow);
            t.Plow = null;
            if (t.Bar is null) AddChild(t.Bar = new MeshInstance3D { Mesh = _barMesh ??= MeshOf(Models.CartBar) });
            bar = new Transform3D(new Basis(Vector3.Up, cart.Yaw), _renderer.ToLocal(cart.Current + Draft.Ahead(cart.Yaw) * Models.CartPoleAhead + new Vec3d(0, Models.CartPoleUp, 0)));
            t.Bar.Transform = bar;
            t.Bar.Visible = near;
            ItemMeshes.SetLight(t.Bar, cart.SkyLight, cart.BlockLight);
        }
        else
        {
            Drop(t.Bar);
            t.Bar = null;
            if (t.Plow is null) AddChild(t.Plow = new MeshInstance3D { Mesh = _plowMesh ??= MeshOf(Models.PlowParts) });
            t.Plow.Transform = PlacePlow(id, t, moved, delta, near);
            t.Plow.Visible = near;
            ItemMeshes.SetLight(t.Plow, v.SkyLight, v.BlockLight);
            bar = t.Plow.Transform * new Transform3D(Basis.Identity, new Vector3(0, Models.PlowBarUp, -Models.PlowBarAhead));
        }

        if (t.Ropes is null) AddChild(t.Ropes = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        t.Ropes.Visible = near;
        if (!near) return;
        var origin = v.Current.ToBlockPos();
        var corner = _renderer.ToLocal(origin);
        var light = (v.SkyLight / 15f, v.BlockLight / 15f);
        var m = new MeshData();
        void Rope(Vector3 from, Vector3 to, double sag, float half, int tile)
        {
            Vec3d a = InWorld(from), b = InWorld(to);
            Models.EmitWire(m, a, b, origin, _ => light, tile, half, half, sag > 0 ? 5 : 1, k => a + (b - a) * k - new Vec3d(0, sag * 4 * k * (1 - k), 0));
        }
        Vec3d InWorld(Vector3 local) => new(origin.X + local.X - (double)corner.X, origin.Y + local.Y - (double)corner.Y, origin.Z + local.Z - (double)corner.Z);
        var body = rig.BodyTransform;
        int rope = Draft.TileOf(Draft.PlowTiles + 8), strap = Draft.TileOf(Draft.PlowTiles + 6);
        double slack = t.Bar is null && t.Lift > 0.5f ? 0.05 : 0.015;
        foreach (int s in (int[])[-1, 1])
        {
            Rope(body * (t.Ring with { X = s * t.Ring.X }), bar * new Vector3(s * Models.PlowBarHalf, 0, 0), slack, 0.028f, rope);
            // Lenkleinen über den Rücken zum Griff
            if (t.Plow is { } plow) Rope(body * (t.Back with { X = s * 0.07f }), plow.Transform * new Vector3(s * 0.07f, Models.PlowGripUp, Models.PlowGripBehind), 0.06, 0.014f, strap);
        }
        t.Ropes.Mesh = WireRenderer.ToMesh(m);
        t.Ropes.Position = corner;
    }

    private static void Drop(Node? node) => node?.QueueFree();

    private Team Hitch(Visual v, AnimalRig rig, (EntityKind Kind, byte Variant, byte Breed) species)
    {
        if (!HarnessMeshes.TryGetValue(species, out var shape))
        {
            var figure = AnimalFigures.Of(species.Kind, species.Variant, species.Breed)!;
            var h = Models.DraftHarness(figure, yoke: species.Kind == EntityKind.Cattle);
            HarnessMeshes[species] = shape = (MeshOf(h.Boxes), AnimalMeshes.ToGodot(h.Ring), AnimalMeshes.ToGodot(h.Back));
        }
        // Der Rumpf dreht sich um sein Gelenk; das Geschirr ist wie die Figur vom Boden zwischen den Füßen aus gemessen
        var harness = new BoneAttachment3D { BoneName = nameof(Joint.Body) };
        var leather = new MeshInstance3D { Mesh = shape.Mesh, Position = -rig.BodyPivot, VisibilityRangeEnd = TeamSeenFrom };
        rig.Node.AddChild(harness);
        rig.Pulling = true;
        harness.AddChild(leather);
        return new Team { Rig = rig, Harness = harness, Leather = leather, Ring = shape.Ring, Back = shape.Back, Heading = v.Yaw, At = v.Current };
    }

    private static ArrayMesh MeshOf(IReadOnlyList<ModelBox> parts)
    {
        var m = new MeshData();
        Models.Emit(m, parts, 0, 0, 0, 1, 0);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    /// <summary>Der Pflug hinter dem Tier: Er folgt dem Boden, die Schar sinkt ein oder wird angehoben, und beim Ziehen ruckt er im Erdreich.</summary>
    private Transform3D PlacePlow(int id, Team t, double moved, double delta, bool near)
    {
        t.Heading = Draft.Trail(t.Heading, _visuals[id].Yaw, moved);
        double half = HalfOf(id);
        var at = t.At - Draft.Ahead(t.Heading) * Draft.ShareBehind(half);
        double ground = GroundUnder(at, t.At.Y);
        t.GroundY = double.IsNaN(t.GroundY) ? ground : t.GroundY + (ground - t.GroundY) * Math.Min(1, delta * 9);
        bool down = _client.Entities.TryGetValue(id, out var e) && e.PlowDown;
        t.Lift = Mathf.MoveToward(t.Lift, down ? 0 : 1, (float)delta * 4);
        // Steht das Tier höher oder tiefer als der Pflug, zeigt der Baum dorthin
        float slope = (float)Math.Atan2(t.At.Y - t.GroundY, Draft.ShareBehind(half));
        t.Pitch += (Math.Clamp(slope, -0.35f, 0.35f) - t.Pitch) * (float)Math.Min(1, delta * 8);
        double speed = moved / Math.Max(delta, 1e-4);
        float work = (1 - t.Lift) * (float)Math.Min(1, speed);
        float jolt = work * (0.6f * MathF.Sin((float)(t.Way * 5.3)) + 0.4f * MathF.Sin((float)(t.Way * 12.7)));
        if (work > 0.5f && near) Throw(id, t, at, speed, delta);
        var basis = new Basis(Vector3.Up, (float)t.Heading) * new Basis(Vector3.Right, t.Pitch + 0.02f * jolt - 0.05f * t.Lift) * new Basis(Vector3.Back, 0.03f * work * MathF.Sin((float)(t.Way * 3.1)));
        var pos = _renderer.ToLocal(at with { Y = t.GroundY }) + new Vector3(0, t.Lift * (Models.PlowDeep + 0.05f) + 0.012f * jolt, 0);
        return new Transform3D(basis, pos);
    }

    private void Throw(int id, Team t, Vec3d at, double speed, double delta)
    {
        t.Crumbs += Math.Min(speed, 5) * delta;
        if (t.Crumbs < 0.16) return;
        t.Crumbs = 0;
        ushort soil = _client.World.GetBlock((at with { Y = t.GroundY - 0.4 }).ToBlockPos());
        if (Soil.GroundTier(soil) >= 0) SoilThrown?.Invoke(at with { Y = t.GroundY + 0.08 }, t.Heading, soil);
    }

    /// <summary>Oberkante des Bodens an dieser Stelle, etwas über bis zwei Blöcke unter den Füßen des Tiers.</summary>
    private double GroundUnder(Vec3d at, double feet)
    {
        int x = (int)Math.Floor(at.X), z = (int)Math.Floor(at.Z), from = (int)Math.Floor(feet + 1.2);
        for (int y = from; y > from - 4; y--)
            if (BlockRegistry.IsSolid(_client.World.GetBlock(x, y - 1, z)) && !Gates.HoldsAnimals(_client.World.GetBlock(x, y - 1, z))) return y;
        return feet;
    }
}
