using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet, was das Tier am Göpel herumdreht: Zugbaum mit Zahnkranz, die beiden Zwischenräder und das Rad auf der Welle, dazu das Geschirr und die
/// Zugseile vom Baum zum Tier. Der Zugbaum zeigt in jedem Bild genau dorthin, wo das Tier gerade gezeichnet steht; er wird nicht für sich gerechnet,
/// deshalb laufen die beiden nie auseinander. Gestell und Welle stehen im Chunk-Netz und im <see cref="RotorRenderer"/>.
/// </summary>
public partial class GinRenderer : Node3D
{
    private const double RelightSeconds = 1, SearchSeconds = 0.2;
    private const float SeenFrom = 160, SmallSeenFrom = 56, RopeSeenFrom = 64;

    /// <summary>So schnell schwenkt der Zugbaum zu einem neu angespannten Tier hinüber (Bogenmaß je Sekunde).</summary>
    private const double SwingSpeed = 2.6;

    /// <summary>So weit neben dem Laufkreis nimmt das Tier den Zugbaum noch mit (Blöcke).</summary>
    private const double OnRing = 0.6;

    /// <summary>Halbe Dicke der Zugseile (Blöcke).</summary>
    private const float RopeHalf = 0.55f / 16;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly EntityRenderer _entities;
    private readonly Dictionary<BlockPos, Rig> _rigs = new();
    private double _relight, _search;

    private sealed class Rig
    {
        public MeshInstance3D Beam { get; } = Part(SeenFrom);
        public MeshInstance3D[] Wheels { get; } = [Part(SmallSeenFrom), Part(SmallSeenFrom), Part(SmallSeenFrom)]; // zwei Zwischenräder, dann das auf der Welle
        public MeshInstance3D Ropes { get; } = Part(RopeSeenFrom);
        public (int Sky, int Block) Light { get; set; } = (-1, -1);

        /// <summary>Winkel des Zugbaums auf dem Laufkreis (<see cref="Draft.GinSpot"/>).</summary>
        public double Angle { get; set; }
        public int? Animal { get; set; }

        /// <summary>Der Zugbaum ist beim Tier angekommen und hängt an ihm.</summary>
        public bool Hitched { get; set; }
        public double Walked { get; set; } // Blöcke seit dem letzten Tritt
        public int Steps { get; set; }
        public double Turned { get; set; } // Bogenmaß seit dem letzten Knarren
        public double Creaks { get; set; } = 0.5;

        public IEnumerable<MeshInstance3D> All => [Beam, .. Wheels, Ropes];
    }

    private static MeshInstance3D Part(float seen) => new() { VisibilityRangeEnd = seen };

    public GinRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors, EntityRenderer entities)
    {
        _client = client;
        _renderer = renderer;
        _rotors = rotors;
        _entities = entities;
    }

    /// <summary>Ein Tier hat am Göpel einen Schritt getan: wo, wie laut und wie hoch (kleine Tiere heller).</summary>
    public event Action<Vec3d, float, float>? Stepped;

    /// <summary>Der Zugbaum knarrt; wo.</summary>
    public event Action<Vec3d>? Creaked;

    /// <summary>Für den Probelauf: Winkel des Zugbaums (Bogenmaß) und ob ein Tier daran hängt, oder null.</summary>
    public (double Angle, bool Hitched)? BeamAt(BlockPos foot) => _rigs.TryGetValue(foot, out var r) ? (r.Angle, r.Hitched) : null;

    /// <summary>
    /// Für den Probelauf: um so viel zeigt der gezeichnete Zugbaum am gezeichneten Tier vorbei (Bogenmaß), gemessen an den fertigen Knoten im Bild, und
    /// so weit ist das Tier von der Mitte der Säule weg (Blöcke). null, wenn kein Tier daran hängt.
    /// </summary>
    public (double Angle, double Radius)? GapAt(BlockPos foot)
    {
        if (!_rigs.TryGetValue(foot, out var r) || r is not { Hitched: true, Animal: { } id } || _entities.DrawnNode(id) is not { } animal) return null;
        var arm = r.Beam.GlobalBasis.X;
        var to = animal - r.Beam.GlobalPosition;
        return (Around(Math.Atan2(to.Z, to.X) - Math.Atan2(arm.Z, arm.X)), Math.Sqrt(to.X * to.X + to.Z * to.Z));
    }

    /// <summary>Der Göpel, an dem dieses Tier zieht, oder null.</summary>
    public BlockPos? GinOf(int id)
    {
        foreach (var (foot, r) in _rigs)
            if (r.Animal == id) return foot;
        return null;
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public override void _Process(double delta)
    {
        _search -= delta;
        _relight -= delta;
        bool search = _search <= 0, relight = _relight <= 0;
        if (search)
        {
            _search = SearchSeconds;
            foreach (var foot in _rotors.Gins)
            {
                if (_rigs.ContainsKey(foot)) continue;
                var fresh = _rigs[foot] = new Rig { Angle = ((foot.X * 5 + foot.Z * 3) & 7) * Math.PI / 4 + 0.4 }; // steht nicht überall gleich
                foreach (var part in fresh.All) AddChild(part);
                relight = true;
            }
        }
        if (relight) _relight = RelightSeconds;
        foreach (var (foot, r) in _rigs)
        {
            if (!Draft.IsGinFoot(_client.World.GetBlock(foot)))
            {
                Release(r);
                foreach (var part in r.All) part.QueueFree();
                _rigs.Remove(foot);
                continue;
            }
            if (relight) Build(foot, r);
            Follow(foot, r, search, delta);
            Place(foot, r);
        }
    }

    // ---------------- Tier ----------------

    private bool Pulls(int id) => _client.Entities.TryGetValue(id, out var e) && e.Harness is { Work: DraftWork.Gin };

    private void Release(Rig r)
    {
        if (r.Animal is { } id) _entities.DropCollar(id);
        (r.Animal, r.Hitched) = (null, false);
        r.Ropes.Visible = false;
    }

    private void Follow(BlockPos foot, Rig r, bool search, double delta)
    {
        if (r.Animal is { } had && !Pulls(had)) Release(r);
        if (r.Animal is null && search)
        {
            // Zwei Göpel stehen nie so dicht, dass das nächste Tier an der Arbeit zum anderen gehören könnte (Draft.GinTooClose)
            var middle = foot.Center;
            r.Animal = _client.Entities.Values.Where(e => e.Harness is { Work: DraftWork.Gin } && (e.Position - middle).Length < Draft.GinSize && GinOf(e.Id) is null)
                .OrderBy(e => (e.Position - middle).Length).FirstOrDefault()?.Id;
        }
        if (r.Animal is not { } id || _entities.DrawnAt(id) is not { } drawn)
        {
            r.Ropes.Visible = false;
            return;
        }
        var rings = _entities.WearCollar(id);
        var (angle, radius) = Draft.GinPolar(foot, drawn.At);
        double off = Around(angle - r.Angle);
        if (Math.Abs(radius - Draft.GinRadius) > OnRing) r.Hitched = false; // unterwegs zum Zugbaum
        else if (r.Hitched || Math.Abs(off) <= SwingSpeed * delta)
        {
            if (r.Hitched) Sound(r, id, drawn.At, off, radius);
            (r.Angle, r.Hitched) = (angle, true);
        }
        else r.Angle += Math.Sign(off) * SwingSpeed * delta;
        r.Ropes.Visible = r.Hitched && rings is not null;
        if (r.Ropes.Visible) Rope(foot, r, rings!.Value, drawn.Sky, drawn.Block);
    }

    /// <summary>Vier Tritte je Schrittlänge, die Vorderhufe lauter; der Zugbaum knarrt alle Achteldrehung, mal früher, mal später.</summary>
    private void Sound(Rig r, int id, Vec3d at, double turned, double radius)
    {
        if (!_client.Entities.TryGetValue(id, out var e)) return;
        double size = Creatures.Get(e.Kind).Height;
        r.Walked += Math.Abs(turned) * radius;
        if (r.Walked > 0.24 * size)
        {
            r.Walked = 0;
            Stepped?.Invoke(at, (r.Steps++ % 2 == 0 ? 1 : 0.6f) * (size < 1.2 ? 0.55f : 1), size < 1.2 ? 1.15f : 1);
        }
        r.Turned += Math.Abs(turned);
        if (r.Turned < r.Creaks) return;
        r.Turned = 0;
        r.Creaks = 0.55 + Random.Shared.NextDouble() * 0.6;
        Creaked?.Invoke(new Vec3d(at.X, at.Y + Models.GinRopeHeight, at.Z));
    }

    /// <summary>Zwei Seile von den Schlaufen am Zugbaum zu den Ringen am Geschirr. Zieht das Tier, sind sie straff; steht es, hängen sie ein wenig durch.</summary>
    private void Rope(BlockPos foot, Rig r, (Vec3d Right, Vec3d Left, float Wide) rings, int sky, int block)
    {
        float half = Math.Min(RopeHalf, rings.Wide * 0.4f); // für Ziege und Schwein ein dünneres Seil als für ein Rind
        var m = new MeshData();
        var light = (sky / 15f, block / 15f);
        double cos = Math.Cos(r.Angle), sin = Math.Sin(r.Angle);
        Vec3d Loop(double radius) => new(foot.X + 0.5 + radius * cos, foot.Y + Models.GinRopeHeight + 0.01, foot.Z + 0.5 + radius * sin);
        var (inner, outer) = (Loop(Draft.GinRadius - Models.GinRopeApart), Loop(Draft.GinRadius + Models.GinRopeApart));
        bool right = (rings.Right - inner).Length < (rings.Left - inner).Length; // je nachdem, wie herum es geht
        double slack = Draft.GinStateOf(_client.World.GetBlock(foot)) == GinState.Pulls ? 0.015 : 0.1;
        foreach (var (from, to) in ((Vec3d, Vec3d)[])[(inner, right ? rings.Right : rings.Left), (outer, right ? rings.Left : rings.Right)])
            Models.EmitWire(m, from, to, foot, _ => light, Draft.TileOf(Draft.GinTiles + Draft.GinRope), half, half, 8,
                t => from + (to - from) * t - new Vec3d(0, slack * 4 * t * (1 - t), 0));
        r.Ropes.Mesh = WireRenderer.ToMesh(m);
    }

    // ---------------- Netze ----------------

    private void Build(BlockPos foot, Rig r)
    {
        var light = LightSpots.Of(_client.World).At(foot.X, foot.Y + 1, foot.Z);
        if (light == r.Light) return;
        r.Light = light;
        r.Beam.Mesh = Mesh(Models.GinBeam, light);
        r.Wheels[0].Mesh = r.Wheels[1].Mesh = Mesh(Models.GinPlanet, light);
        r.Wheels[2].Mesh = Mesh(Models.GinSun, light);
    }

    private static ArrayMesh Mesh(IReadOnlyList<ModelBox> parts, (int Sky, int Block) light)
    {
        var m = new MeshData();
        Models.Emit(m, parts, 0, 0, 0, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    /// <summary>
    /// Der Kranz greift innen in die Zwischenräder, sie drehen dreimal so schnell in dieselbe Richtung, das Rad auf der Welle ebenso schnell andersherum.
    /// Ein wachsender Winkel auf dem Laufkreis ist in Godot eine Drehung um −Y.
    /// </summary>
    private void Place(BlockPos foot, Rig r)
    {
        var at = _renderer.ToLocal(foot) + new Vector3(0.5f, 0, 0.5f);
        r.Beam.Transform = new Transform3D(new Basis(Vector3.Up, (float)-r.Angle), at);
        float wheel = (float)(r.Angle * Draft.GinRingTeeth / Draft.GinPlanetTeeth % Math.Tau);
        for (int i = 0; i < 2; i++)
            r.Wheels[i].Transform = new Transform3D(new Basis(Vector3.Up, -wheel), at + new Vector3((i * 2 - 1) * Models.GinPlanetAt / 16, 0, 0));
        r.Wheels[2].Transform = new Transform3D(new Basis(Vector3.Up, (float)(r.Angle * Draft.GinGear % Math.Tau)), at);
        r.Ropes.Position = _renderer.ToLocal(foot);
    }

    private void Reposition()
    {
        foreach (var (foot, r) in _rigs) Place(foot, r);
    }

    /// <summary>Winkelunterschied auf −π bis π.</summary>
    private static double Around(double a) => Math.IEEERemainder(a, Math.Tau);
}
