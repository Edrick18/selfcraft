using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet die Freileitungen: je Draht ein eigenes Netz zwischen seinen beiden Enden, auch wenn eines davon in einem Chunk liegt, den das
/// Spiel nicht hat. Spannt der Spieler gerade, läuft ein Draht vom gewählten Ende zu seiner Hand, rot, sobald es zu weit ist.
/// </summary>
public partial class WireRenderer : Node3D
{
    private const double RelightSeconds = 2;
    private const float SeenFrom = 220;
    /// <summary>Halbe Dicke des Drahts an der Hand (Blöcke).</summary>
    private const float HandHalf = 0.18f / 16;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<Wire, MeshInstance3D> _shown = new();
    private readonly MeshInstance3D _hand = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    private int _version = -1;
    private double _relight = RelightSeconds;

    /// <summary>Wo die Hand des Spielers gerade ist (Weltkoordinaten).</summary>
    public required Func<Vec3d> Hand { get; init; }

    public WireRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Für den Probelauf: so viele Drähte sind gezeichnet, und läuft gerade einer zur Hand?</summary>
    public (int Wires, bool Hand) Drawn => (_shown.Count, _hand.Visible);

    public override void _Ready()
    {
        AddChild(_hand);
        _renderer.OriginShifted += Reposition;
    }

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public override void _Process(double delta)
    {
        ShowHand();
        var wires = _client.World.Wires;
        _relight -= delta;
        if (wires.Version == _version && _relight > 0) return;
        bool relight = _relight <= 0;
        _relight = RelightSeconds;
        if (wires.Version != _version)
        {
            _version = wires.Version;
            var gone = new List<Wire>();
            foreach (var w in _shown.Keys)
                if (wires.Between(w.A, w.B) != w) gone.Add(w);
            foreach (var w in gone)
            {
                _shown[w].QueueFree();
                _shown.Remove(w);
            }
        }
        foreach (var w in wires.All)
        {
            bool known = _shown.TryGetValue(w, out var node);
            if (known && !relight) continue;
            if (!known)
            {
                _shown[w] = node = new MeshInstance3D
                {
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom, Position = _renderer.ToLocal(w.A),
                };
                AddChild(node);
            }
            node!.Mesh = Build(w);
        }
    }

    private ArrayMesh Build(Wire w)
    {
        var m = new MeshData();
        var strands = Overheads.Strands(w);
        // Beide Drähte hängen fast an derselben Stelle: das Licht einmal je Knoten, an den Enden gleich dem daneben (in den Blöcken der Enden wäre es zu dunkel)
        var (from, to) = strands[0];
        int steps = Models.WireSteps((to - from).Length);
        var lights = new (float, float)[steps + 1];
        for (int i = 0; i <= steps; i++) lights[i] = LightAt(Overheads.Point(from, to, Math.Clamp(i / (double)steps, 0.5 / steps, 1 - 0.5 / steps)));
        foreach (var (a, b) in strands)
        {
            double length = Math.Max(1e-6, (b - a).Length);
            Models.EmitWire(m, a, b, w.A, p => lights[Math.Clamp((int)Math.Round((p - a).Length / length * steps), 0, steps)], Electrics.TileCopperWire);
        }
        return ToMesh(m);
    }

    private (float Sky, float Block) LightAt(Vec3d p)
    {
        var b = p.ToBlockPos();
        if (!_client.World.IsLoaded(b.X, b.Y, b.Z)) return (1, 0);
        var (sky, block) = LightSpots.Of(_client.World).At(b.X, b.Y, b.Z);
        return (sky / 15f, block / 15f);
    }

    internal static ArrayMesh ToMesh(MeshData m)
    {
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
        mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
        return mesh;
    }

    private void ShowHand()
    {
        if (_client.WireStart is not { } start)
        {
            _hand.Visible = false;
            return;
        }
        var (first, second) = Overheads.Knobs(start.Form);
        var corner = new Vec3d(start.Pos.X, start.Pos.Y, start.Pos.Z);
        var to = Hand();
        var from = corner + ((corner + first - to).Length < (corner + second - to).Length ? first : second);
        bool far = (to - from).Length > Overheads.MaxSpan;
        var light = LightAt(to);
        var m = new MeshData();
        Models.EmitWire(m, from, to, start.Pos, _ => light, far ? BlockRegistry.TileRedClay : Electrics.TileCopperWire, HandHalf);
        _hand.Mesh = ToMesh(m);
        _hand.Position = _renderer.ToLocal(start.Pos);
        _hand.Visible = true;
    }

    private void Reposition()
    {
        foreach (var (w, node) in _shown) node.Position = _renderer.ToLocal(w.A);
    }
}
