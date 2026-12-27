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
/// <see cref="FarView{T}"/>; hier entstehen die Netze auf Hintergrund-Threads, hängen sich nach und nach unsichtbar ein und lösen die alten im selben Bild ab.
/// </summary>
public partial class FarRenderer : Node3D
{
    /// <summary>
    /// So groß ist eine Zelle höchstens: ihr Abstand geteilt durch diese Zahl. Bei 900 Bildpunkten Höhe und gewohntem Sichtfeld ist sie mit 128 gut vier Punkte
    /// breit, mit 256 gut zwei.
    /// </summary>
    public static int Sharpness => GameSettings.Options.Int(GameOptions.FarDetail);

    private static readonly int MaxJobs = Math.Clamp(System.Environment.ProcessorCount / 6, 1, 3);

    /// <summary>So lange (ms) je Bild hängt das Fernland fertige Kacheln ein, mindestens eine geht immer; der Rest wartet, die alten stehen so lange.</summary>
    private const double HangTime = 1;

    private readonly GameClient _client;
    private readonly WorldRenderer _world;
    private readonly FarView<Land> _view = new();
    private readonly ConcurrentQueue<(FarView<Land>.Order Order, Land? Land)> _done = new();
    private int _jobs, _round = -1;

    /// <summary>Netz einer Kachel; ohne Netz, wenn dort überall echtes Land steht.</summary>
    private sealed class Land(ArrayMesh? mesh, int triangles, FarView<Land>.Order made)
    {
        public readonly FarView<Land>.Order Made = made;
        /// <summary>So viel ist beim Kommen schon da oder beim Gehen schon weg, 1: fertig.</summary>
        public double Turned = 1;
        public bool Leaving;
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
        (_, _, _, _) = (BlockMaterials.Far, BlockMaterials.Liquid, BlockMaterials.FarFading, BlockMaterials.LiquidFading); // hier, nicht erst auf zwei Hintergrund-Threads zugleich
        world.HeldBack = _view.Holds;
        world.OriginShifted += Move;
        BlockMaterials.FarOrigin(world.Origin);
    }

    /// <summary>So weit (Blöcke) reicht das Fernland gerade, 0: aus.</summary>
    public int Distance => Math.Min(GameSettings.Options.Int(GameOptions.FarLand), _client.FarLimit);

    /// <summary>Alles da, was zu sehen sein soll?</summary>
    public bool Settled => _view.Settled && _turning.Count == 0;

    /// <summary>Nur für die Probe: Das Fernland richtet sich nach dieser Stelle statt nach dem Spieler.</summary>
    public Vec3d? AimForTest { get; set; }

    /// <summary>Nur für die Probe: nicht zeichnen, aber alles andere wie sonst; ein anderer Stoff für alles.</summary>
    public bool HiddenForTest { get; set; }
    public Material? StuffForTest { set { foreach (var (_, land) in _nodes) land.Node!.MaterialOverride = value; } }

    // Für die Probe
    public int ShownForTest => _view.ShownCount;
    public int MissingForTest => _view.Missing.Count;
    public int TurningForTest => _turning.Count;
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
    public void Update(Vec3d playerPos, double dt)
    {
        ulong began = Time.GetTicksUsec();
        var at = (AimForTest ?? playerPos).ToBlockPos();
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
        HangFinished();
        while (_jobs < MaxJobs && _view.Next() is { } order) Start(order);
        _view.Settle();
        Apply(at);
        Turn(dt);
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

    /// <summary>
    /// Hängt fertige Kacheln ein, noch unsichtbar, und meldet sie erst dann der Buchführung. Das Einhängen kostet; so fällt es nicht mit dem Ablösen zusammen,
    /// bei dem eine ganze Gruppe im selben Bild erscheinen muss.
    /// </summary>
    private void HangFinished()
    {
        ulong from = Time.GetTicksUsec();
        while (_done.TryDequeue(out var job))
        {
            _jobs--;
            if (job.Land is { Mesh: { } mesh } land)
            {
                land.Node = new MeshInstance3D { Mesh = mesh, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(land.Node);
                mesh.Dispose(); // der Knoten hält es selbst
                land.Mesh = null;
            }
            _view.Finish(job.Order, job.Land);
            if (Time.GetTicksUsec() - from >= HangTime * 1000) break;
        }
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
                land = new Land(Upload(opaque, liquid), (opaque.Indices.Count + liquid.Indices.Count) / 3, order);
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

    /// <summary>So lange (s) geht eine Fassung des Landes in die andere über: Zellen anderer Größe sprängen sonst sichtbar um.</summary>
    public double TurnTime { get; set; } = 0.6;

    /// <summary>Näher (Blöcke) am Spieler steht grobes Land nur nach einem Sprung; dort weicht es sofort.</summary>
    private const int TurnFrom = 128;

    private static readonly StringName Shown = "shown";

    /// <summary>Kacheln, die gerade kommen oder gehen.</summary>
    private readonly List<(FarKey Key, Land Land)> _turning = new();

    private void Apply(BlockPos at)
    {
        foreach (var (key, land) in _view.Hide)
        {
            if (land.Node is null) continue;
            _nodes.Remove(key);
            TrianglesForTest -= land.Triangles;
            // Dieselbe Kachel, nur um eine Seite reicher, sieht gleich aus. Gibt sie Land frei, das jetzt echt ist, geht sie darüber weich weg
            bool same = false, again = false;
            foreach (var (other, next) in _view.Show)
                if (other == key) (again, same) = (true, SameLook(next.Made, land.Made));
            bool gone = Distance == 0 || same || key.Away(at.X, at.Z) < TurnFrom && !again;
            if (gone)
            {
                _turning.RemoveAll(t => t.Land == land);
                land.Node.QueueFree();
            }
            else Begin(key, land, leaving: true);
        }
        foreach (var (key, land) in _view.Show)
        {
            BuiltForTest++;
            if (land.Node is not { } node) continue; // dort steht überall echtes Land
            node.Position = Place(key); // erst jetzt: Der Ursprung kann sich beim Warten verschoben haben
            node.Visible = true;
            _nodes[key] = land;
            TrianglesForTest += land.Triangles;
            // Eine neu gebaute Kachel steht sofort ganz da, die alte vergeht über ihr: Wo echtes Land ging, wäre sonst ein Loch
            bool anew = false;
            foreach (var (other, _) in _view.Hide) anew |= other == key;
            if (!anew && key.Away(at.X, at.Z) >= TurnFrom) Begin(key, land, leaving: false);
        }
        foreach (var land in _view.Wasted) land.Node?.QueueFree();
        foreach (var column in _view.Turned) _world.Turn(column);
        foreach (var column in _view.Gone) _world.Clear(column);
        _view.Hide.Clear();
        _view.Show.Clear();
        _view.Wasted.Clear();
        _view.Turned.Clear();
        _view.Gone.Clear();
    }

    private void Begin(FarKey key, Land land, bool leaving)
    {
        // Geht sie, ehe sie ganz da war, steht sie dafür erst ganz da: So bleibt kein Punkt leer
        _turning.RemoveAll(t => t.Land == land);
        (land.Turned, land.Leaving) = (0, leaving);
        using var mesh = land.Node!.Mesh;
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            land.Node.SetSurfaceOverrideMaterial(i, mesh.SurfaceGetMaterial(i) == BlockMaterials.Liquid ? BlockMaterials.LiquidFading : BlockMaterials.FarFading);
        _turning.Add((key, land));
        Set(land);
    }

    private static bool SameLook(FarView<Land>.Order a, FarView<Land>.Order b) => a.Tile == b.Tile && a.Coat == b.Coat && (a.Real ?? []).AsSpan().SequenceEqual(b.Real ?? []);

    private static void Set(Land land) => land.Node!.SetInstanceShaderParameter(Shown, (float)(land.Leaving ? land.Turned - 2 : land.Turned));

    private void Turn(double dt)
    {
        for (int i = _turning.Count - 1; i >= 0; i--)
        {
            var land = _turning[i].Land;
            land.Turned += TurnTime > 0 ? dt / TurnTime : 1;
            if (land.Turned < 1)
            {
                Set(land);
                continue;
            }
            _turning.RemoveAt(i);
            if (land.Leaving) land.Node!.QueueFree();
            else
                for (int k = 0; k < land.Node!.GetSurfaceOverrideMaterialCount(); k++) land.Node.SetSurfaceOverrideMaterial(k, null);
        }
    }

    private void Move()
    {
        BlockMaterials.FarOrigin(_world.Origin);
        foreach (var (key, land) in _turning) land.Node!.Position = Place(key);
        foreach (var (key, land) in _nodes) land.Node!.Position = Place(key);
    }

    private Vector3 Place(FarKey key) => _world.ToLocal(new BlockPos(key.MinX, 0, key.MinZ));

    public override void _ExitTree()
    {
        _world.HeldBack = null;
        _world.OriginShifted -= Move;
    }
}
