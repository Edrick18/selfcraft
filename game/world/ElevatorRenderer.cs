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

/// <summary>Plattformen der Aufzüge mit Hebel und Kurbel. Sie stehen genau dort, wo der Körper des Spielers sie im selben Bild fand, deshalb ruckt nichts.</summary>
public partial class ElevatorRenderer : Node3D
{
    private const float SeenFrom = 128, Tilt = 0.45f, CrankTurns = 3.2f;

    private sealed class Shown
    {
        public required Node3D Root;
        public required MeshInstance3D Deck, Lever, Crank;
        public (int Sky, int Block) Light = (-1, -1);
        public float Lean;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<ElevatorView, Shown> _shown = new();

    public ElevatorRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Fahrende Plattformen für die Dauerklänge: Kette und Zahnräder.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Running =>
        _client.Lifts.Values.Where(e => e.V != 0).Select(e => (Sound.LoopGears, e.Deck.Center(e.Y + 0.5), 0.45f + 0.2f * (float)Math.Min(2, Math.Abs(e.V))));

    /// <summary>Für den Probelauf: wo die Plattform gezeichnet ist (Oberkante), oder null.</summary>
    public double? TopOf(int id) => _client.Lifts.TryGetValue(id, out var e) && _shown.ContainsKey(e) ? e.Body.Top : null;

    public override void _Process(double delta)
    {
        foreach (var gone in _shown.Keys.Where(e => _client.Lifts.GetValueOrDefault(e.Id) != e).ToList())
        {
            _shown[gone].Root.QueueFree();
            _shown.Remove(gone);
        }
        foreach (var e in _client.Lifts.Values) Show(e, (float)delta);
    }

    private void Show(ElevatorView e, float delta)
    {
        if (!_shown.TryGetValue(e, out var s))
        {
            var root = new Node3D();
            _shown[e] = s = new Shown { Root = root, Deck = Part(root), Lever = Part(root), Crank = Part(root) };
            AddChild(root);
        }
        var d = e.Deck;
        s.Root.Position = _renderer.ToLocal(new Vec3d(d.X0 + 1, e.Y, d.Z0 + 1));
        // das hellste der vier Felder über der Platte: unter dem Dach des einen soll sie nicht schwarz sein
        int y = (int)Math.Floor(e.Body.Top + 0.3);
        var spots = LightSpots.Of(_client.World);
        (int Sky, int Block) light = (0, 0);
        for (int k = 0; k < 4; k++)
        {
            var (sky, block) = spots.At(d.X0 + (k & 1), y, d.Z0 + (k >> 1));
            light = (Math.Max(light.Sky, sky), Math.Max(light.Block, block));
        }
        if (s.Light != light)
        {
            s.Light = light;
            s.Deck.Mesh = Build(Models.ElevatorPlatform(d.Facing, d.Side), light, -0.5f);
            s.Lever.Mesh = Build(Models.ElevatorLever, light, 0);
            s.Crank.Mesh = Build(Models.ElevatorCrank, light, 0);
        }
        s.Lean = Mathf.MoveToward(s.Lean, e.V > 0.02 ? 1 : e.V < -0.02 ? -1 : 0, delta * 5);
        var facing = new Basis(Vector3.Up, -d.Facing * Mathf.Pi / 2);
        s.Lever.Transform = new Transform3D(facing * new Basis(Vector3.Right, -s.Lean * Tilt), facing * Pivot(true, d.Side));
        s.Crank.Transform = new Transform3D(facing * new Basis(Vector3.Right, (float)(e.Y * CrankTurns % Math.Tau)), facing * Pivot(false, d.Side));
    }

    private static Vector3 Pivot(bool lever, int side)
    {
        var (x, y, z) = Models.ElevatorPivot(lever, side);
        return new Vector3(x - 8, y, z - 8) / 16;
    }

    private static MeshInstance3D Part(Node3D root)
    {
        var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom };
        root.AddChild(node);
        return node;
    }

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes, (int Sky, int Block) light, float shift)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, shift, 0, shift, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }
}
