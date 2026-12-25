using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet die großen Schwärme (<see cref="Shoals"/>) und die kleinen in Teich und Bach (<see cref="Minnows"/>): je Art ein MultiMesh, also ein einziger Auftrag an die Grafikkarte für alle ihre Fische. Dazu
/// sagt er ihnen, wovor sie ausweichen müssen: dem Betrachter und anderen Spielern im Wasser, fahrenden Booten und Raubfischen. Gerechnet wird im
/// Hintergrund, der Haupt-Thread sammelt nur ein, was dafür nötig ist, und reicht das fertige Feld weiter.
/// </summary>
public partial class ShoalRenderer : Node3D
{
    private const int Stride = 20;

    /// <summary>Öfter als so rechnet er nicht (Sekunden): Mehr sieht man den kleinen Leibern nicht an, bei 140 Bildern je Sekunde ist es jedes zweite.</summary>
    private const double Beat = 1 / 75.0;

    /// <summary>So oft sammelt er die Chunks ringsum neu ein; das Wörterbuch der Welt ist nicht threadsicher.</summary>
    private const double WorldBeat = 0.4;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Shoals _shoals = new(41);
    private readonly Minnows _minnows = new(43);
    private readonly (MultiMesh Mesh, float[] Buffer, MultiMeshInstance3D Node)[] _layers;
    private readonly int[] _count;
    private readonly List<ShoalThreat> _threats = [], _others = []; // alles, und ohne den Betrachter selbst
    private readonly Dictionary<int, Vec3d> _seen = [];
    private readonly Dictionary<Shoal, (BlockPos At, float Sky)> _light = [];
    private double _threatTurn, _worldTurn, _due;

    // Was die Rechnung im Hintergrund braucht und liefert; der Haupt-Thread fasst es nur an, wenn sie fertig ist
    private Task? _work;
    private ChunkSet _world = new();
    private BlockPos _origin, _shown;

    public ShoalRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
        renderer.OriginShifted += Shift;
        var kinds = Enum.GetValues<ShoalKind>();
        _count = new int[kinds.Length];
        _layers = new (MultiMesh, float[], MultiMeshInstance3D)[kinds.Length];
        foreach (var kind in kinds)
        {
            var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = MeshOf(kind) };
            int most = kind is ShoalKind.Minnow or ShoalKind.Fry ? Minnows.MostFish : Shoals.MostFish;
            multi.InstanceCount = most;
            multi.VisibleInstanceCount = 0;
            var node = SmallLifeRenderer.Everywhere(multi);
            node.Visible = false;
            AddChild(node);
            _layers[(int)kind] = (multi, new float[most * Stride], node);
        }
    }

    /// <summary>Augen des Spielers, wohin er blickt, und ob er mit dem Körper im Wasser ist.</summary>
    public required Func<Vec3d> Eye { get; init; }
    public required Func<Vec3d> Look { get; init; }
    public required Func<bool> Swims { get; init; }
    public bool Underwater { get; set; }

    /// <summary>Für den Probelauf: die Schwärme ringsum, und was ein Bild gerade auf dem Haupt-Thread und im Hintergrund kostet (Millisekunden, geglättet).</summary>
    public Shoals Life
    {
        get
        {
            _work?.Wait();
            return _shoals;
        }
    }

    /// <summary>Ebenso die kleinen in Teich und Bach.</summary>
    public Minnows Small
    {
        get
        {
            _work?.Wait();
            return _minnows;
        }
    }

    public double Cost { get; private set; }
    public double WorkCost { get; private set; }

    public override void _ExitTree() => _work?.Wait();

    public override void _Process(double delta)
    {
        long from = Stopwatch.GetTimestamp();
        Turn(delta);
        Cost += (Stopwatch.GetElapsedTime(from).TotalMilliseconds - Cost) * 0.05;
    }

    private void Turn(double delta)
    {
        _due += delta;
        _threatTurn -= delta;
        _worldTurn -= delta;
        if (_work is { IsCompleted: false }) return;
        if (_work is not null)
        {
            _work = null;
            Upload();
        }
        if (_due < Beat) return;

        var eye = Eye();
        var look = Look();
        double dt = _due;
        bool under = Underwater, swims = Swims();
        _due = 0;
        Threats(eye);
        if (_worldTurn <= 0)
        {
            _worldTurn = WorldBeat;
            var at = eye.ToBlockPos().Chunk;
            _world = ChunkSet.Columns(_client.World, at.X, at.Z, 2);
        }
        _origin = _renderer.Origin;
        _work = Task.Run(() =>
        {
            long from = Stopwatch.GetTimestamp();
            try
            {
                _shoals.Step(_world, dt, eye, under, MeanAt, _threats, look);
                _minnows.Step(_world, dt, eye, look, swims, _others);
                Fill();
            }
            catch (Exception e)
            {
                GD.PushError($"Schwärme: {e}");
                _shoals.Clear();
                _minnows.Clear();
                Array.Clear(_count);
            }
            WorkCost += (Stopwatch.GetElapsedTime(from).TotalMilliseconds - WorkCost) * 0.05;
        });
    }

    /// <summary>Im Hintergrund: die fertigen Felder, von <see cref="_origin"/> aus.</summary>
    private void Fill()
    {
        Array.Clear(_count);
        foreach (var s in _shoals.All.Concat(_minnows.All))
        {
            if (s.Shown <= 0) continue;
            var (_, buffer, _) = _layers[(int)s.Kind];
            float sky = LightOf(s), shown = s.Shown * (2 - s.Shown);
            foreach (ref readonly var f in s.Fish.AsSpan())
            {
                int i = _count[(int)s.Kind];
                if ((i + 1) * Stride > buffer.Length) break;
                _count[(int)s.Kind]++;
                var basis = Basis.FromEuler(new Vector3(f.Pitch, f.Yaw, f.Roll)).Scaled(Vector3.One * Math.Max(f.Size * shown, 1e-4f));
                int o = i * Stride;
                var at = new Vector3((float)(f.At.X - _origin.X), (float)(f.At.Y - _origin.Y), (float)(f.At.Z - _origin.Z));
                SmallLifeRenderer.Write(buffer, o, basis, at, Colors.White, sky, f.Flash, f.Phase, 9 + 9 * (float)Math.Min(2, f.Velocity.Length));
                buffer[o + 15] = (float)Math.Clamp((s.Top - f.At.Y) / 64, 0, 1);
            }
        }
        if (_light.Count > 64) _light.Clear();
    }

    /// <summary>Die fertigen Felder auf die Grafikkarte.</summary>
    private void Upload()
    {
        _shown = _origin;
        var veil = Underwater ? null : BlockMaterials.ShoalVeil;
        for (int k = 0; k < _layers.Length; k++)
        {
            var (multi, buffer, node) = _layers[k];
            bool any = _count[k] > 0;
            if (node.Visible != any) node.Visible = any;
            if (!any) continue;
            if (node.MaterialOverlay != veil) node.MaterialOverlay = veil;
            node.Position = _renderer.ToLocal(_shown);
            multi.Buffer = buffer;
            multi.VisibleInstanceCount = _count[k];
        }
    }

    /// <summary>Verschiebt sich der Ursprung der Welt, wandern die schon gezeichneten Fische mit.</summary>
    private void Shift()
    {
        foreach (var (_, _, node) in _layers) node.Position = _renderer.ToLocal(_shown);
    }

    private double MeanAt(int x, int z) =>
        _world.GetChunk(new BlockPos(x, WorldConstants.SeaLevel, z).Chunk)?.Climate is { Length: ColumnClimate.Size } climate
            ? ColumnClimate.At(climate, x & WorldConstants.ChunkMask, z & WorldConstants.ChunkMask).Temperature : 10;

    /// <summary>Zehnmal je Sekunde: wer ihnen gerade zu nahe kommt. Ein Boot zählt nur, solange es fährt.</summary>
    private void Threats(Vec3d eye)
    {
        if (_threatTurn > 0) return;
        double passed = 0.1 - _threatTurn;
        _threatTurn = 0.1;
        _threats.Clear();
        _others.Clear();
        if (Swims()) _threats.Add(new ShoalThreat(eye - new Vec3d(0, 0.5, 0), 2.6));
        foreach (var (id, e) in _client.Entities)
        {
            double reach = e.Kind switch
            {
                EntityKind.Fish => FishHabitat.Hunts((FishKind)Math.Min(e.ItemId, Fishes.All.Length - 1)) ? 1.3 + 0.7 * Fishes.Get((FishKind)Math.Min(e.ItemId, Fishes.All.Length - 1)).Length : 0,
                EntityKind.Boat => 3.2,
                _ => WaterCreatures.Scares(e.Kind),
            };
            if (reach <= 0 || (e.Position - eye).Length > Shoals.Gone + 6) continue;
            if (e.Kind == EntityKind.Boat)
            {
                bool moves = _seen.TryGetValue(id, out var was) && (e.Position - was).Length > 0.6 * passed;
                _seen[id] = e.Position;
                if (!moves) continue;
            }
            _others.Add(new ShoalThreat(e.Position, reach));
        }
        _threats.AddRange(_others);
        if (_seen.Count > 64) _seen.Clear();
    }

    /// <summary>Himmelslicht in der Mitte des Schwarms, neu gesucht, wenn sie den Block wechselt.</summary>
    private float LightOf(Shoal s)
    {
        var at = s.Fish[s.Fish.Length / 2].At.ToBlockPos();
        if (_light.TryGetValue(s, out var have) && (Math.Abs(have.At.Y - at.Y) < 2 && Math.Abs(have.At.X - at.X) + Math.Abs(have.At.Z - at.Z) < 6)) return have.Sky;
        if (!_world.IsLoaded(at.X, at.Y, at.Z)) return 1;
        float sky = LightRegion.At(_world, at.X, at.Y, at.Z).Sky / 15f;
        sky = Mathf.Lerp(sky, 1, sky > 0 ? 0.55f : 0); // sie schimmern heller als der Grund, wie die anderen Fische
        _light[s] = (at, sky);
        return sky;
    }

    // ---------------- Netze ----------------

    /// <summary>
    /// Ein kleiner Schwarmfisch, einen Block lang, Maul nach −Z: Kopf, Leib in zwei Teilen, Schwanzstiel, gegabelte Schwanzflosse und Rückenflosse. Die
    /// Farben laufen auf jeder Seite vom Rücken zum Bauch.
    /// </summary>
    private static ArrayMesh MeshOf(ShoalKind kind)
    {
        var (back, belly, fin, high) = kind switch
        {
            ShoalKind.Bleak => (new Color(0.36f, 0.44f, 0.34f), new Color(0.93f, 0.94f, 0.9f), new Color(0.6f, 0.62f, 0.54f), 0.23f),
            ShoalKind.Sprat => (new Color(0.24f, 0.36f, 0.44f), new Color(0.92f, 0.94f, 0.95f), new Color(0.46f, 0.52f, 0.54f), 0.24f),
            ShoalKind.Minnow => (new Color(0.34f, 0.36f, 0.22f), new Color(0.88f, 0.82f, 0.66f), new Color(0.72f, 0.42f, 0.28f), 0.24f),
            ShoalKind.Fry => (new Color(0.36f, 0.38f, 0.25f), new Color(0.8f, 0.8f, 0.68f), new Color(0.55f, 0.52f, 0.38f), 0.22f),
            ShoalKind.Fusilier => (new Color(0.27f, 0.47f, 0.6f), new Color(0.78f, 0.86f, 0.88f), new Color(0.84f, 0.7f, 0.26f), 0.3f),
            _ => (new Color(0.5f, 0.56f, 0.5f), new Color(0.95f, 0.95f, 0.92f), new Color(0.7f, 0.72f, 0.66f), 0.17f),
        };
        var peduncle = kind == ShoalKind.Fusilier ? fin : back;
        return new SmallLifeRenderer.Boxes()
            .Add(new(0, -0.005f, -0.39f), new(0.1f, high * 0.68f, 0.18f), back, belly)
            .Add(new(0, 0, -0.17f), new(0.145f, high, 0.27f), back, belly)
            .Add(new(0, 0.004f, 0.08f), new(0.115f, high * 0.8f, 0.24f), back, belly)
            .Add(new(0, 0.008f, 0.27f), new(0.06f, high * 0.42f, 0.18f), peduncle, belly)
            .Add(new(0, 0.075f, 0.42f), new(0.02f, 0.1f, 0.15f), fin, fin)
            .Add(new(0, -0.065f, 0.42f), new(0.018f, 0.1f, 0.15f), fin, fin)
            .Add(new(0, high * 0.58f, 0.0f), new(0.018f, high * 0.3f, 0.16f), fin, fin)
            .Add(new(0, 0.028f, -0.42f), new(0.112f, 0.045f, 0.045f), new Color(0.08f, 0.08f, 0.09f), new Color(0.08f, 0.08f, 0.09f)) // Augen
            .Build(BlockMaterials.Shoal);
    }
}
