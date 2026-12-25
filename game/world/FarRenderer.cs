using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet das Land hinter den geladenen Chunks aus groben Kacheln (<see cref="FarTile"/>), je weiter weg, desto gröber. Was wann zu sehen ist, führt
/// <see cref="FarView{T}"/>; hier entstehen die Netze auf Hintergrund-Threads und hängen sich im selben Bild ein, in dem die alten gehen.
/// </summary>
public partial class FarRenderer : Node3D
{
    /// <summary>
    /// So groß ist eine Zelle höchstens: ihr Abstand geteilt durch diese Zahl. Bei 900 Bildpunkten Höhe und gewohntem Sichtfeld ist sie dann gut vier Punkte breit.
    /// </summary>
    public static int Sharpness { get; set; } = 128;

    private static readonly int MaxJobs = Math.Clamp(System.Environment.ProcessorCount / 6, 1, 3);

    private readonly GameClient _client;
    private readonly WorldRenderer _world;
    private readonly FarView<Land> _view = new();
    private readonly ConcurrentQueue<(FarView<Land>.Order Order, Land? Land)> _done = new();
    private int _jobs, _round = -1;

    /// <summary>Netz einer Kachel; ohne Netz, wenn dort überall echtes Land steht.</summary>
    private sealed class Land(ArrayMesh? mesh, int triangles)
    {
        public ArrayMesh? Mesh = mesh;
        public MeshInstance3D? Node;
        public readonly int Triangles = triangles;
    }

    private readonly Dictionary<FarKey, Land> _nodes = new();

    /// <summary>Stand im Jahr, nach dem die Netze Schnee und Eis zeigen; ändert er sich, entstehen alle nach und nach neu.</summary>
    private SeasonFrost? _frost;

    [ThreadStatic] private static ushort[]? _today;

    public FarRenderer(GameClient client, WorldRenderer world)
    {
        (_client, _world) = (client, world);
        (_, _) = (BlockMaterials.Far, BlockMaterials.Liquid); // hier angelegt, nicht erst auf zwei Hintergrund-Threads zugleich
        world.HeldBack = _view.Holds;
        world.OriginShifted += Move;
    }

    /// <summary>So weit (Blöcke) reicht das Fernland gerade, 0: aus.</summary>
    public int Distance => Math.Min(GameSettings.Options.Int(GameOptions.FarLand), _client.FarLimit);

    /// <summary>Alles da, was zu sehen sein soll?</summary>
    public bool Settled => _view.Settled;

    /// <summary>Nur für die Probe: nicht zeichnen, aber alles andere wie sonst; ein anderer Stoff für alles.</summary>
    public bool HiddenForTest { get; set; }
    public Material? StuffForTest { set { foreach (var (_, land) in _nodes) land.Node!.MaterialOverride = value; } }

    // Für die Probe
    public int ShownForTest => _view.ShownCount;
    public int MissingForTest => _view.Missing.Count;
    public int BuiltForTest { get; private set; }
    public int TrianglesForTest { get; private set; }
    public double UpdateForTest { get; private set; }

    private (int X, int Z, int Chunks)? _realOnly;

    /// <summary>Nur für die Probe: Chunks, die weiter als so viele Chunks von dieser Stelle weg sind, zeigt das Fernland, obwohl sie da sind; null: wie sonst.</summary>
    public (int X, int Z, int Chunks)? RealOnlyForTest
    {
        set
        {
            _realOnly = value;
            _round = -1;
            if (value is not { } only) return;
            foreach (var (pos, _) in _world.ColumnsForTest)
                if (!Near(only, pos)) _view.Reopen(pos);
        }
    }

    private static bool Near((int X, int Z, int Chunks) only, (int X, int Z) column)
    {
        int dx = column.X - only.X, dz = column.Z - only.Z;
        return dx * dx + dz * dz <= only.Chunks * only.Chunks + only.Chunks;
    }

    /// <summary>Kacheln und Dreiecke je Stufe.</summary>
    public string LevelsForTest => string.Join(", ", _nodes.GroupBy(n => n.Key.Level).OrderBy(g => g.Key).Select(g => $"Stufe {g.Key}: {g.Count()} mit {g.Sum(n => n.Value.Triangles) / 1e6:0.00} Mio."));

    public void OnChunkLoaded(ChunkPos pos) => _view.ChunkCame(pos);

    /// <summary>Wahr: Das Netz des Chunks soll noch stehen bleiben.</summary>
    public bool OnChunkUnloaded(ChunkPos pos) => _view.ChunkLeft(pos);

    /// <summary>Einmal pro Bild, nach dem <see cref="WorldRenderer"/>.</summary>
    public void Update(Vec3d playerPos)
    {
        ulong began = Time.GetTicksUsec();
        var at = playerPos.ToBlockPos();
        if (_client.FarFrost is var frost && frost != _frost)
        {
            _frost = frost;
            _view.Repaint();
        }
        _view.Follow(_client, at.X, at.Z, Distance, Sharpness);
        if (_round != _world.BuiltRound)
        {
            _round = _world.BuiltRound;
            LookForWhole();
        }
        while (_done.TryDequeue(out var job))
        {
            _jobs--;
            _view.Finish(job.Order, job.Land);
        }
        while (_jobs < MaxJobs && _view.Next() is { } order) Start(order);
        _view.Settle();
        Apply();
        UpdateForTest = (Time.GetTicksUsec() - began) / 1000.0;
    }

    private readonly List<(int X, int Z)> _finished = new();

    private void LookForWhole()
    {
        _finished.Clear();
        foreach (var column in _view.Coming)
            if (_world.IsWhole(column) && (_realOnly is not { } only || Near(only, column))) _finished.Add(column);
        foreach (var column in _finished) _view.ColumnDone(column);
    }

    private void Start(FarView<Land>.Order order)
    {
        _jobs++;
        var frost = _frost;
        Task.Run(() =>
        {
            Land? land = null;
            try
            {
                var today = _today ??= new ushort[FarLand.Side * FarLand.Side];
                FarSeasons.Today(order.Tile, frost, today);
                var (opaque, liquid) = FarMesher.Build(order.Tile, order.Real, today, order.Sides);
                land = new Land(Upload(opaque, liquid), (opaque.Indices.Count + liquid.Indices.Count) / 3);
                opaque.Recycle();
                liquid.Recycle();
            }
            catch (Exception e)
            {
                GD.PushError($"Fernland {order.Key} konnte nicht gebaut werden: {e.Message}");
            }
            _done.Enqueue((order, land));
        });
    }

    private void Apply()
    {
        foreach (var (key, land) in _view.Hide)
        {
            if (land.Node is null) continue;
            land.Node.QueueFree();
            _nodes.Remove(key);
            TrianglesForTest -= land.Triangles;
        }
        foreach (var (key, land) in _view.Show)
        {
            BuiltForTest++;
            if (land.Mesh is not { } mesh) continue;
            land.Node = new MeshInstance3D { Mesh = mesh, Position = Place(key), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(land.Node);
            _nodes[key] = land;
            TrianglesForTest += land.Triangles;
            mesh.Dispose(); // der Knoten hält es selbst
            land.Mesh = null;
        }
        foreach (var land in _view.Wasted) land.Mesh?.Dispose();
        foreach (var column in _view.Turned) _world.Turn(column);
        foreach (var column in _view.Gone) _world.Clear(column);
        _view.Hide.Clear();
        _view.Show.Clear();
        _view.Wasted.Clear();
        _view.Turned.Clear();
        _view.Gone.Clear();
    }

    private void Move()
    {
        foreach (var (key, land) in _nodes) land.Node!.Position = Place(key);
    }

    private Vector3 Place(FarKey key) => _world.ToLocal(new BlockPos(key.MinX, 0, key.MinZ));

    public override void _ExitTree()
    {
        _world.HeldBack = null;
        _world.OriginShifted -= Move;
    }
}
