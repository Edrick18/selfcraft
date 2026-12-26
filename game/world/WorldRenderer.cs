using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeigt die Chunks der Client-Welt an. Flächen und Licht werden auf Hintergrund-Threads berechnet
/// und hier pro Bild in begrenzter Zahl hochgeladen.
///
/// Ein Chunk wird erst gebaut, wenn die 3 × 3 Säulen um ihn da sind: Licht reicht 15 Blöcke weit,
/// sonst würde Licht aus noch fehlenden Nachbarn falsch hereinfallen.
///
/// Schwebender Ursprung: Godot rechnet mit einfacher Genauigkeit. Damit Blöcke 512.000 m vom
/// Weltursprung nicht zittern, liegt der Godot-Nullpunkt immer in der Nähe des Spielers (<see cref="Origin"/>).
/// </summary>
public partial class WorldRenderer : Node3D
{
    private static readonly int MaxJobs = Math.Clamp(System.Environment.ProcessorCount / 3, 4, 10);
    private static readonly int MaxUrgentJobs = MaxJobs + 6;

    private readonly ChunkMap _world;
    private readonly Dictionary<ChunkPos, Piece> _meshes = new();
    /// <summary>Alle gebauten Chunks, auch solche ohne eine einzige Fläche (reine Luft).</summary>
    private readonly HashSet<ChunkPos> _built = new();
    private readonly HashSet<ChunkPos> _dirty = new();
    /// <summary>Müsste neu gebaut werden, ist aber gerade nicht zu sehen (WorldRenderer.Sight.cs).</summary>
    private readonly HashSet<ChunkPos> _asleep = new();
    private readonly List<ChunkPos> _urgent = new();
    /// <summary>Nummer des zuletzt begonnenen Auftrags; je Chunk die des Netzes, das zu sehen ist.</summary>
    private int _stamp;
    private readonly Dictionary<ChunkPos, int> _shown = new();
    private readonly Dictionary<ChunkPos, Run> _running = new();
    private readonly ConcurrentQueue<Job> _done = new();
    private readonly Dictionary<ChunkPos, Job> _ready = new();
    private readonly Dictionary<ChunkPos, List<(ChunkPos Other, int Stamp)>> _together = new();
    private readonly Dictionary<ChunkPos, LightRegion> _light = new();
    private int _jobs;

    /// <summary>Ein fertiges Netz; <see cref="Result"/> ist null, wenn der Bau scheiterte.</summary>
    private sealed record Job(ChunkPos Pos, int Version, bool Built, LightRegion? Light, ArrayMesh? Mesh, ArrayMesh? Thin, ArrayMesh? Tufts)
    {
        /// <summary>Kam zu spät: gibt alles gleich wieder frei.</summary>
        public void Drop()
        {
            Light?.Recycle();
            Mesh?.Dispose();
            Thin?.Dispose();
            Tufts?.Dispose();
        }

        public ulong Since { get; init; }
    }

    /// <summary>Ein laufender Auftrag. Ändert sich ein Block, ehe er seine Umgebung kopiert hat, zeigt er vielleicht schon halb das Neue: Dann gilt er nicht.</summary>
    private sealed class Run(int version)
    {
        public readonly int Version = version;
        public volatile bool Copied;
        public bool Void;
    }

    // So lange (ms) wartet ein Netz höchstens auf das des Nachbarn, mit dem zusammen es erscheinen soll
    private const ulong MostWait = 250;

    public WorldRenderer(ChunkMap world)
    {
        _world = world;
    }

    /// <summary>Weltposition, die in Godot bei (0, 0, 0) liegt. Immer ein Vielfaches von 32.</summary>
    public BlockPos Origin { get; private set; }

    public int MeshCount => _meshes.Count;

    /// <summary>So viele Chunks warten auf ihr Netz. Am Rand der geladenen Welt fehlen immer Nachbarn; diese Chunks zählen nicht, sie kommen nie dran.</summary>
    public int DirtyCount => _dirty.Count(IsReady) + _urgent.Count;

    /// <summary>Was wartet, gerade gebaut wird oder fertig ist und noch nicht zu sehen; 0 heißt: Das Bild ist vollständig.</summary>
    public int UnfinishedForTest => DirtyCount + _running.Count + _ready.Count;

    /// <summary>Wird aufgerufen, wenn sich der Ursprung verschiebt (andere Spieler, Auswahlrahmen).</summary>
    public event Action? OriginShifted;

    public Vector3 ToLocal(Vec3d world) =>
        new((float)(world.X - Origin.X), (float)(world.Y - Origin.Y), (float)(world.Z - Origin.Z));

    public Vector3 ToLocal(BlockPos world) => new(world.X - Origin.X, world.Y - Origin.Y, world.Z - Origin.Z);

    /// <summary>Hält den Ursprung in der Nähe des Spielers.</summary>
    public void FollowPlayer(Vec3d playerPos)
    {
        var p = playerPos.ToBlockPos();
        if (Math.Abs(p.X - Origin.X) < 512 && Math.Abs(p.Z - Origin.Z) < 512 && _meshes.Count > 0) return;
        Origin = new BlockPos(p.X & ~WorldConstants.ChunkMask, 0, p.Z & ~WorldConstants.ChunkMask);
        foreach (var (pos, piece) in _meshes) piece.Node.Position = ToLocal(pos.Origin);
        MoveLeft();
        OriginShifted?.Invoke();
    }

    public void OnChunkLoaded(ChunkPos pos)
    {
        Arrived(pos);
        _shown[pos] = _stamp; // was für seinen Vorgänger noch gebaut wird, gilt nicht mehr
        _ready.Remove(pos);
        // Der neue Chunk und alle Nachbarn, deren Licht von ihm abhängt.
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            MarkDirty(pos.Offset(dx, dy, dz));
    }

    /// <param name="stays">Sein Netz bleibt noch stehen, bis das Fernland die Säule zeigt (<see cref="Clear"/>).</param>
    public void OnChunkUnloaded(ChunkPos pos, bool stays = false)
    {
        Left(pos);
        _dirty.Remove(pos);
        _asleep.Remove(pos);
        _urgent.Remove(pos);
        _shown.Remove(pos);
        _ready.Remove(pos);
        _together.Remove(pos);
        _light.Remove(pos);
        _built.Remove(pos);
        if (!_meshes.Remove(pos, out var piece)) return;
        if (stays) Leave(pos, piece);
        else piece.Node.QueueFree();
    }

    /// <summary>
    /// Ein Block hat sich geändert: alle Chunks neu bauen, deren Licht sich ändern kann (15 Blöcke im Umkreis),
    /// den Chunk mit dem Block zuerst.
    /// </summary>
    public void OnBlockChanged(BlockPos pos)
    {
        const int r = 16;
        var own = pos.Chunk;
        if (_world.HasChunk(own)) Survey(own);
        var list = new List<ChunkPos>();
        for (int cy = (pos.Y - r) >> WorldConstants.ChunkShift; cy <= (pos.Y + r) >> WorldConstants.ChunkShift; cy++)
        for (int cz = (pos.Z - r) >> WorldConstants.ChunkShift; cz <= (pos.Z + r) >> WorldConstants.ChunkShift; cz++)
        for (int cx = (pos.X - r) >> WorldConstants.ChunkShift; cx <= (pos.X + r) >> WorldConstants.ChunkShift; cx++)
        {
            var p = new ChunkPos(cx, cy, cz);
            if (!_world.HasChunk(p)) continue;
            if (!Wanted(p)) _asleep.Add(p); // niemand sieht es: erst bauen, wenn jemand hineinblickt
            else if (_meshes.ContainsKey(p) || IsReady(p)) list.Add(p);
        }
        list.Sort((a, b) => Dist(a, own).CompareTo(Dist(b, own)));
        foreach (var p in list)
        {
            _dirty.Remove(p);
            if (!_urgent.Contains(p)) _urgent.Add(p);
            if (_running.TryGetValue(p, out var run) && !run.Copied) run.Void = true;
        }
        // Am Rand eines Chunks gehört die Fläche des Nachbarn dazu: Beide Netze erscheinen im selben Bild, sonst klafft dort kurz ein Loch
        foreach (var next in new[] { pos.Offset(1, 0, 0), pos.Offset(-1, 0, 0), pos.Offset(0, 1, 0), pos.Offset(0, -1, 0), pos.Offset(0, 0, 1), pos.Offset(0, 0, -1) })
            if (next.Chunk != own && list.Contains(next.Chunk) && list.Contains(own))
            {
                Join(own, next.Chunk);
                Join(next.Chunk, own);
            }
    }

    private void Join(ChunkPos a, ChunkPos b)
    {
        if (!_together.TryGetValue(a, out var links)) _together[a] = links = [];
        links.RemoveAll(l => l.Other == b && l.Stamp == _stamp);
        links.Add((b, _stamp));
    }

    private static int Dist(ChunkPos a, ChunkPos b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z);

    /// <summary>Einmal pro Bild: fertige Flächen hochladen und neue Aufträge verteilen.</summary>
    public void Update(Vec3d playerPos)
    {
        ulong began = Time.GetTicksUsec();
        LookAround(playerPos);
        ShowFinished();
        StartNext(playerPos);
        UpdateForTest = (Time.GetTicksUsec() - began) / 1000.0;
    }

    /// <summary>Bisher gezeigte Netze und wie lange (ms) das letzte <see cref="Update"/> gebraucht hat.</summary>
    public int ShownForTest { get; private set; }

    public double UpdateForTest { get; private set; }

    /// <summary>So oft wurde ein Netz neu gebaut, nur weil es genauer oder gröber sein sollte.</summary>
    public int RestagedForTest { get; private set; }

    private void ShowFinished()
    {
        while (_done.TryDequeue(out var job))
        {
            _running.Remove(job.Pos, out var run);
            if (!job.Built || run is { Void: true } || !_world.HasChunk(job.Pos) || job.Version <= _shown.GetValueOrDefault(job.Pos))
            {
                job.Drop();
                continue;
            }
            bool early = _ready.TryGetValue(job.Pos, out var held);
            if (early) held!.Drop();
            _ready[job.Pos] = job with { Since = early ? held!.Since : Time.GetTicksMsec() };
        }
        if (_ready.Count > 0)
        {
            ulong from = Time.GetTicksUsec();
            foreach (var pos in _ready.Values.OrderBy(j => j.Version).Select(j => j.Pos).ToList())
            {
                if (!_ready.ContainsKey(pos) || Group(pos) is not { } group) continue;
                foreach (var p in group) Show(p);
                if (Time.GetTicksUsec() - from > RenderTuning.UploadTime * 1000) break; // mindestens eines kommt immer
            }
        }
        foreach (var pos in _light.Keys.ToList())
            if (!LitChunks.Contains(pos)) _light.Remove(pos);
    }

    private void StartNext(Vec3d playerPos)
    {
        // Änderungen durch Spieler zuerst.
        for (int i = 0; i < _urgent.Count && _jobs < MaxUrgentJobs;)
        {
            var pos = _urgent[i];
            // Je Chunk nur ein Auftrag: Ändert sich dauernd etwas, erscheint so trotzdem jedes fertige Netz. Was zusammen erscheinen soll, beginnt auch zusammen
            if (_running.ContainsKey(pos) || _together.TryGetValue(pos, out var links) && links.Any(l => _running.TryGetValue(l.Other, out var other) && other.Version <= l.Stamp))
            {
                i++;
                continue;
            }
            _urgent.RemoveAt(i);
            if (IsReady(pos)) StartJob(pos);
        }

        if (_jobs >= MaxJobs || _dirty.Count == 0) return;
        var center = playerPos.ToBlockPos().Chunk;
        for (int free = MaxJobs - _jobs; free > 0; free--)
        {
            var nearest = Follower();
            int best = nearest is null ? int.MaxValue : 0;
            foreach (var p in _dirty)
            {
                if (best == 0) break;
                int far = (p.X - center.X) * (p.X - center.X) + (p.Z - center.Z) * (p.Z - center.Z) + (p.Y - center.Y) * (p.Y - center.Y);
                if (far < best && !_running.ContainsKey(p) && IsReady(p)) (nearest, best) = (p, far);
            }
            if (nearest is not { } pos) break;
            _dirty.Remove(pos);
            StartJob(pos);
            if (!_together.TryGetValue(pos, out var links)) continue;
            foreach (var (other, _) in links)
                if (_dirty.Contains(other)) _followers.Enqueue(other);
        }
    }

    /// <summary>Was zusammen mit einem schon begonnenen Netz erscheinen soll: Es kommt als Nächstes dran, sonst wartete das andere fertig auf es.</summary>
    private readonly Queue<ChunkPos> _followers = new();

    private ChunkPos? Follower()
    {
        while (_followers.TryDequeue(out var p))
            if (_dirty.Contains(p) && !_running.ContainsKey(p) && IsReady(p)) return p;
        return null;
    }

    /// <summary>Das Netz und alle, die mit ihm zusammen erscheinen müssen; null, solange eines davon noch gebaut wird.</summary>
    private List<ChunkPos>? Group(ChunkPos first)
    {
        var group = new List<ChunkPos> { first };
        for (int i = 0; i < group.Count; i++)
        {
            var job = _ready[group[i]];
            if (!_together.TryGetValue(job.Pos, out var links)) continue;
            foreach (var (other, stamp) in links)
            {
                if (stamp >= job.Version || _shown.GetValueOrDefault(other) > stamp) continue;
                if (_ready.TryGetValue(other, out var there) && there.Version > stamp)
                {
                    if (!group.Contains(other)) group.Add(other);
                }
                else if (Time.GetTicksMsec() - job.Since < MostWait && (_urgent.Contains(other) || _running.ContainsKey(other) || _dirty.Contains(other))) return null;
            }
        }
        return group;
    }

    private void Show(ChunkPos pos)
    {
        ShownForTest++;
        _ready.Remove(pos, out var job);
        _shown[pos] = job!.Version;
        if (_together.TryGetValue(pos, out var links) && links.RemoveAll(l => l.Stamp < job.Version) > 0 && links.Count == 0) _together.Remove(pos);
        if (job.Light is { } fresh) Lit?.Invoke(pos, fresh);
        if (LitChunks.Contains(pos) && job.Light is { } light) _light[pos] = light;
        else job.Light?.Recycle();
        Apply(job.Pos, job.Mesh, job.Thin, job.Tufts);
    }

    /// <summary>Stand der Netze gerade jetzt; damit fragt man später <see cref="Shows"/>.</summary>
    public int Stamp => _stamp;

    /// <summary>Zeigt das Netz an dieser Stelle schon, was sich bis zu diesem <see cref="Stamp"/> geändert hat?</summary>
    public bool Shows(BlockPos pos, int stamp) => _shown.GetValueOrDefault(pos.Chunk) > stamp || Settled(pos.Chunk);

    /// <summary>Das neue Netz dieses Chunks erscheint, mit diesem Licht. Den Ausschnitt nur während des Aufrufs lesen, danach dient er dem nächsten Bau.</summary>
    public event Action<ChunkPos, LightRegion>? Lit;

    /// <summary>Für diese Chunks bleibt das Licht des letzten Netzes erhalten, damit <see cref="LightAt"/> es nennen kann.</summary>
    public HashSet<ChunkPos> LitChunks { get; } = new();

    /// <summary>Licht (0–15) an einer Stelle nach dem zuletzt gebauten Netz; null, wenn es dort nicht bekannt ist oder etwas Dichtes steht.</summary>
    public (int Sky, int Block)? LightAt(BlockPos p)
    {
        if (!_light.TryGetValue(p.Chunk, out var region)) region = _light.Values.FirstOrDefault(r => r.Contains(p.X, p.Y, p.Z));
        if (region is null || BlockRegistry.IsOpaque(region.BlockAt(p.X, p.Y, p.Z))) return null;
        return (region.SkyAt(p.X, p.Y, p.Z), region.BlockLightAt(p.X, p.Y, p.Z));
    }

    private Stuff? _stuff;

    private void StartJob(ChunkPos pos)
    {
        int version = ++_stamp;
        var run = _running[pos] = new Run(version);
        // Die Chunks der Umgebung hier auf dem Haupt-Thread einsammeln; das Wörterbuch der Welt ist nicht threadsicher.
        var set = ChunkSet.Columns(_world, pos.X, pos.Z, 1);
        int stage = StageOf(pos);
        if (_built.Contains(pos) && _stages.GetValueOrDefault(pos) != stage) RestagedForTest++;
        _stages[pos] = stage;
        var firm = stage == ChunkMesher.StageHorizon ? BlockMaterials.FirmAtHorizon : BlockMaterials.FirmTiles;
        var stuff = _stuff ??= new Stuff(BlockMaterials.Firm, BlockMaterials.BothSides, BlockMaterials.Opaque, BlockMaterials.Liquid, BlockMaterials.Glass);
        System.Threading.Interlocked.Increment(ref _jobs);
        Task.Run(() =>
        {
            try
            {
                var region = ChunkMesher.Region(set, pos);
                run.Copied = true;
                var r = ChunkMesher.Build(pos, region, set, stage);
                var parts = MeshParts.Of(r.Opaque, firm, stage == ChunkMesher.StageNear); // einfache Netze stehen weiter weg, als Gras Schatten wirft
                var (mesh, thin, tufts) = Upload(ToArrays(r.Opaque, parts.Firm), ToArrays(r.Opaque, parts.Both), ToArrays(r.Opaque, parts.Tufts), ToArrays(r.Opaque, parts.Loose), ToArrays(r.Liquid), ToArrays(r.Glass), stuff);
                _done.Enqueue(new Job(pos, version, true, r.Light, mesh, thin, tufts));
                r.Opaque.Recycle();
                r.Liquid.Recycle();
            }
            catch (Exception e)
            {
                GD.PushError($"Chunk {pos} konnte nicht gebaut werden: {e.Message}");
                _done.Enqueue(new Job(pos, version, false, null, null, null, null));
            }
            finally
            {
                System.Threading.Interlocked.Decrement(ref _jobs);
            }
        });
    }

    /// <summary>Ist der Chunk an dieser Stelle fertig gebaut? Auch reine Luft zählt, sie hat nur keine Flächen.</summary>
    public bool IsMeshed(ChunkPos pos) => _built.Contains(pos) || Settled(pos);

    private void MarkDirty(ChunkPos pos)
    {
        if (_world.HasChunk(pos)) (Wanted(pos) ? _dirty : _asleep).Add(pos);
    }

    /// <summary>Hängt ein fertiges Netz ein. Seine Ecken liegen da schon auf der Grafikkarte oder sind unterwegs (<see cref="Upload"/>).</summary>
    private void Apply(ChunkPos pos, ArrayMesh? mesh, ArrayMesh? thin, ArrayMesh? tufts)
    {
        _built.Add(pos);
        BuiltRound++;
        if (_meshes.Remove(pos, out var old)) old.Node.QueueFree();
        if (mesh is null && thin is null && tufts is null) return;
        // Blätter und hohes Gras als eigene Stücke, damit sie weiter weg keinen Schatten werfen
        var piece = new Piece(new MeshInstance3D { Mesh = mesh, Position = ToLocal(pos.Origin) }, Part(thin), Part(tufts));
        if (piece.Leaves is { } leaves) piece.Node.AddChild(leaves.Node);
        if (piece.Tufts is { } grass) piece.Node.AddChild(grass.Node);
        Place(pos, piece);
        AddChild(piece.Node);
        _meshes[pos] = piece;
        // Die Knoten halten ihre Netze selbst; so muss die Speicherbereinigung sie nicht erst finden
        mesh?.Dispose();
        thin?.Dispose();
        tufts?.Dispose();

        static Thin? Part(ArrayMesh? mesh) => mesh is null ? null : new Thin(new MeshInstance3D { Mesh = mesh });
    }

    /// <summary>Die Stoffe der Netze; der Haupt-Thread legt sie an.</summary>
    private sealed record Stuff(Material Firm, Material Both, Material Opaque, Material Liquid, Material Glass);

    /// <summary>
    /// Baut auf dem Hintergrund-Thread aus den Flächen das Netz der Grafikkarte. Das Umrechnen großer Netze dauerte auf dem Haupt-Thread bis zu
    /// 20 ms, das Spiel blieb so lange stehen. Netze darf Godot von jedem Thread aus anlegen, nur Knoten nicht.
    /// </summary>
    private static (ArrayMesh? Mesh, ArrayMesh? Thin, ArrayMesh? Tufts) Upload(Arrays firm, Arrays both, Arrays grass, Arrays opaque, Arrays liquid, Arrays glass, Stuff stuff)
    {
        ArrayMesh? mesh = null, thin = null, tufts = null;
        void Add(ref ArrayMesh? to, Arrays part, Material material)
        {
            if (part.Empty) return;
            to ??= new ArrayMesh();
            int surface = to.GetSurfaceCount();
            using var a = part.ToGodot();
            to.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
            to.SurfaceSetMaterial(surface, material);
        }
        Add(ref mesh, firm, stuff.Firm);
        // Für Schatten und Tiefe genügt die Lage der Ecken; gemeinsame zählen einmal. Festes steht darum an erster Stelle, Godot nimmt gleiche Nummern
        if (mesh is not null && Outline(firm) is { } o)
        {
            using var a = new Godot.Collections.Array();
            a.Resize((int)Mesh.ArrayType.Max);
            Arrays.Put(a, Mesh.ArrayType.Vertex, o.At);
            Arrays.Put(a, Mesh.ArrayType.Index, o.Indices);
            using var shadow = new ArrayMesh();
            shadow.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
            mesh.ShadowMesh = shadow;
        }
        Add(ref mesh, opaque, stuff.Opaque);
        Add(ref mesh, liquid, stuff.Liquid);
        Add(ref mesh, glass, stuff.Glass);
        Add(ref thin, both, stuff.Both);
        Add(ref tufts, grass, stuff.Both);
        return (mesh, thin, tufts);
    }

    /// <summary>Flächendaten als Godot-Felder; wird auf dem Hintergrund-Thread erzeugt.</summary>
    internal sealed record Arrays(Vector3[] Vertices, Vector3[] Normals, Vector2[] Uvs, Vector2[] Uv2, Color[] Colors, int[] Indices, byte[]? Custom0)
    {
        public bool Empty => Indices.Length == 0;

        public Godot.Collections.Array ToGodot()
        {
            var a = new Godot.Collections.Array();
            a.Resize((int)Mesh.ArrayType.Max);
            Put(a, Mesh.ArrayType.Vertex, Vertices);
            Put(a, Mesh.ArrayType.Normal, Normals);
            Put(a, Mesh.ArrayType.TexUV, Uvs);
            Put(a, Mesh.ArrayType.TexUV2, Uv2);
            Put(a, Mesh.ArrayType.Color, Colors);
            Put(a, Mesh.ArrayType.Index, Indices);
            if (Custom0 is not null) Put(a, Mesh.ArrayType.Custom0, Custom0); // Rgba8Unorm, das ist Godots Vorgabe ohne weitere Angabe
            return a;
        }

        /// <summary>Legt ein Feld hinein und gibt die Zwischenkopie sofort wieder frei, sie ist mehrere Megabyte groß.</summary>
        public static void Put(Godot.Collections.Array a, Mesh.ArrayType at, Variant values)
        {
            a[(int)at] = values;
            values.Dispose();
        }
    }

    /// <summary>
    /// Anteil kühlen Lichts je Ecke im ersten von vier Bytes (im Shader <c>CUSTOM0.x</c>), elektrischen Lichts im zweiten
    /// (<c>CUSTOM0.y</c>), im dritten und vierten die Nummer der Auflage (Erz auf Gestein, <see cref="MeshData.Covers"/>); null ohne all das. Dann hat das
    /// Netz das Fach gar nicht, und der Shader liest 0.
    /// </summary>
    private static byte[]? ToneBytes(MeshData m)
    {
        if (m.Cool.Count == 0 && m.Steady.Count == 0 && m.Covers.Count == 0) return null;
        var data = new byte[m.VertexCount * 4];
        for (int i = 0; i < m.Cool.Count; i++) data[i * 4] = (byte)MathF.Round(m.Cool[i] * 255);
        for (int i = 0; i < m.Steady.Count; i++) data[i * 4 + 1] = (byte)MathF.Round(m.Steady[i] * 255);
        for (int i = 0; i < m.Covers.Count; i++) (data[i * 4 + 2], data[i * 4 + 3]) = ((byte)((int)m.Covers[i] & 255), (byte)((int)m.Covers[i] >> 8));
        return data;
    }

    /// <summary>Nur die Lage der Ecken, jede einmal; dieselben Dreiecke in derselben Reihenfolge.</summary>
    private static (Vector3[] At, int[] Indices)? Outline(Arrays m)
    {
        if (m.Empty) return null;
        var known = _known ??= new Dictionary<Vector3, int>(20000);
        known.Clear();
        var map = new int[m.Vertices.Length];
        for (int i = 0; i < map.Length; i++)
            if (!known.TryGetValue(m.Vertices[i], out map[i])) known[m.Vertices[i]] = map[i] = known.Count;
        var at = new Vector3[known.Count];
        for (int i = 0; i < map.Length; i++) at[map[i]] = m.Vertices[i];
        var indices = new int[m.Indices.Length];
        for (int i = 0; i < indices.Length; i++) indices[i] = map[m.Indices[i]];
        return (at, indices);
    }

    [ThreadStatic] private static Dictionary<Vector3, int>? _known;

    /// <summary>Ein Teil eines Netzes (<see cref="MeshParts"/>) als Godot-Felder.</summary>
    private static Arrays ToArrays(MeshData m, MeshParts.Part part)
    {
        int n = part.Vertices.Length;
        var v = new Vector3[n];
        var normals = new Vector3[n];
        var uv = new Vector2[n];
        var uv2 = new Vector2[n];
        var colors = new Color[n];
        byte[]? tones = null;
        for (int k = 0; k < n; k++)
        {
            int i = part.Vertices[k];
            v[k] = new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
            normals[k] = new Vector3(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]);
            uv[k] = new Vector2(m.Uvs[i * 2], m.Uvs[i * 2 + 1]);
            uv2[k] = new Vector2(m.Layers[i], m.Tints[i]);
            colors[k] = new Color(m.Shades[i], m.SkyLight[i], m.BlockLight[i], i < m.Wind.Count ? 1 - m.Wind[i] : 1);
            float cool = i < m.Cool.Count ? m.Cool[i] : 0, steady = i < m.Steady.Count ? m.Steady[i] : 0;
            int cover = i < m.Covers.Count ? (int)m.Covers[i] : 0;
            if (cool == 0 && steady == 0 && cover == 0) continue;
            tones ??= new byte[n * 4];
            (tones[k * 4], tones[k * 4 + 1], tones[k * 4 + 2], tones[k * 4 + 3]) = ((byte)MathF.Round(cool * 255), (byte)MathF.Round(steady * 255), (byte)(cover & 255), (byte)(cover >> 8));
        }
        return new Arrays(v, normals, uv, uv2, colors, part.Indices, tones);
    }

    internal static Arrays ToArrays(MeshData m)
    {
        int n = m.VertexCount;
        var v = new Vector3[n];
        var normals = new Vector3[n];
        var uv = new Vector2[n];
        var uv2 = new Vector2[n];
        var colors = new Color[n];
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
            normals[i] = new Vector3(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]);
            uv[i] = new Vector2(m.Uvs[i * 2], m.Uvs[i * 2 + 1]);
            uv2[i] = new Vector2(m.Layers[i], m.Tints[i]);
            colors[i] = new Color(m.Shades[i], m.SkyLight[i], m.BlockLight[i], i < m.Wind.Count ? 1 - m.Wind[i] : 1); // Alpha: 1 − Windanteil
        }
        return new Arrays(v, normals, uv, uv2, colors, m.Indices.ToArray(), ToneBytes(m));
    }
}
