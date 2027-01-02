using System.Collections.Concurrent;
using Selfcraft.Core.Items;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Die Welt auf dem Server. Fehlende Chunks werden auf Hintergrund-Threads geladen oder erzeugt
/// und im Server-Takt eingefügt. Alle anderen Zugriffe laufen nur auf dem Server-Thread.
/// </summary>
internal sealed partial class ServerWorld : ChunkMap
{
    private readonly ConcurrentQueue<Chunk> _ready = new();
    private readonly ConcurrentQueue<ChunkPos> _busy = new(); // die Datei hielt ein anderes Programm fest
    private readonly HashSet<ChunkPos> _pending = new();
    private readonly Dictionary<ChunkPos, byte[]> _packed = new();
    private readonly Action<string> _log;

    public ServerWorld(TerrainGenerator generator, WorldStorage storage, Action<string> log)
    {
        Generator = generator;
        Storage = storage;
        _log = log;
    }

    public TerrainGenerator Generator { get; }
    public WorldStorage Storage { get; }

    public int PendingCount => _pending.Count;
    public int MaxPending { get; } = System.Math.Max(4, Environment.ProcessorCount * 3);

    public bool IsPending(ChunkPos pos) => _pending.Contains(pos);

    /// <summary>
    /// Chunk-Säulen, deren Oberfläche das Fernland noch ansehen muss (<c>GameServer.FarBuilt.cs</c>): true, wenn sich darin etwas geändert hat, false, wenn sie
    /// nur aus dem Spielstand kamen.
    /// </summary>
    public Dictionary<(int X, int Z), bool> Touched { get; } = [];

    /// <summary>Wird für jeden neu übernommenen Chunk aufgerufen (auf dem Server-Thread).</summary>
    public Action<Chunk>? ChunkAdded { get; set; }

    /// <summary>Wird für jeden Chunk aus dem Speicher aufgerufen, bevor er in die Welt kommt (im Hintergrund).</summary>
    public Action<Chunk>? Restored { get; set; }

    /// <summary>Fordert einen Chunk an. Gibt false zurück, wenn gerade zu viele Aufträge laufen.</summary>
    public bool Request(ChunkPos pos)
    {
        if (HasChunk(pos) || _pending.Contains(pos)) return true;
        if (_pending.Count >= MaxPending) return false;
        _pending.Add(pos);
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Chunk? stored = null;
            try
            {
                stored = Storage.LoadChunk(pos);
            }
            catch (WorldFileBusyException)
            {
                _busy.Enqueue(pos); // neu erzeugt überschriebe es, was dort steht: später noch einmal
                return;
            }
            catch (Exception e)
            {
                _log($"Chunk {pos} konnte nicht geladen werden ({e.Message}), wird neu erzeugt.");
            }
            _ready.Enqueue(Prepared(pos, stored));
        });
        return true;
    }

    /// <summary>So lange übernimmt ein Takt höchstens neue Chunks (Millisekunden); einer geht immer.</summary>
    private const double IntegrateBudget = 12;

    /// <summary>Fertige Chunks übernehmen. Nur auf dem Server-Thread aufrufen.</summary>
    public int Integrate()
    {
        int n = 0;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_busy.TryDequeue(out var later)) _pending.Remove(later);
        while (_ready.TryDequeue(out var chunk))
        {
            _pending.Remove(chunk.Pos);
            if (HasChunk(chunk.Pos)) continue; // inzwischen mit LoadNow geladen und vielleicht schon verändert: behalten
            PutChunk(chunk);
            ChunkAdded?.Invoke(chunk);
            n++;
            // Kommt viel auf einmal (ein Beitritt, ein Sprung), wartet der Rest auf den nächsten Takt: Sonst stünde alles bis zu einer Viertelsekunde still
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds > IntegrateBudget) break;
        }
        return n;
    }

    /// <summary>Lädt oder erzeugt einen fehlenden Chunk sofort (auf dem Server-Thread), für Tests und den Probelauf.</summary>
    public void LoadNow(ChunkPos pos)
    {
        if (pos.Y < 0 || pos.Y >= WorldConstants.ChunkColumnHeight || HasChunk(pos)) return;
        var chunk = Prepared(pos, Storage.LoadChunk(pos));
        PutChunk(chunk);
        ChunkAdded?.Invoke(chunk);
    }

    /// <summary>Der Chunk, wie er gespeichert ist oder entstünde, ohne ihn in die Welt zu nehmen. Darf auch im Hintergrund laufen.</summary>
    public Chunk Peek(ChunkPos pos) => Storage.LoadChunk(pos) ?? Generator.Generate(pos);

    /// <summary>Mit Jahreszeiten: Eis und Firn richten sich nach dem Datum (<c>GameServer.Seasons.cs</c>).</summary>
    public bool Seasons { get; init; }

    /// <summary>Der gespeicherte Chunk oder ein neu erzeugter, dazu die Stellen, die mit den Jahreszeiten wechseln. Läuft im Hintergrund.</summary>
    private Chunk Prepared(ChunkPos pos, Chunk? stored)
    {
        var chunk = stored ?? Generator.Generate(pos);
        if (stored is not null) Restored?.Invoke(chunk);
        if (Seasons) chunk.Season = Generator.SeasonSpotsOf(chunk, fresh: stored is null);
        return chunk;
    }

    /// <summary>
    /// Setzt einen Block, weil es friert oder taut. Der Chunk gilt damit nicht als verändert und wird nicht gespeichert: beim nächsten Laden
    /// ergibt das Datum denselben Stand.
    /// </summary>
    public void SetBySeason(Chunk chunk, int x, int y, int z, ushort id)
    {
        const int m = WorldConstants.ChunkMask;
        chunk.Set(x & m, y & m, z & m, id);
        _packed.Remove(chunk.Pos);
    }

    /// <summary>Der Spieler sitzt im selben Programm: Er bekommt die Felder der Blöcke mit (<see cref="SharedBlocks"/>).</summary>
    public bool Shares { get; init; }

    /// <summary>Gepackte Chunk-Daten, zwischengespeichert bis zur nächsten Änderung.</summary>
    public byte[] Packed(Chunk chunk)
    {
        if (!_packed.TryGetValue(chunk.Pos, out var data))
        {
            data = chunk.Serialize();
            _packed[chunk.Pos] = data;
        }
        if (Shares) chunk.Offer();
        return data;
    }

    /// <summary>Läuft eine Aktion unter Aufsicht, steht hier jede Änderung mit dem Block davor (Content/Protection).</summary>
    public List<(BlockPos Pos, ushort Was, ushort Now)>? Journal { get; set; }

    /// <summary>Setzt einen Block durch eine Spieleraktion und merkt den Chunk zum Speichern vor.</summary>
    public bool SetByPlayer(BlockPos pos, ushort id)
    {
        var chunk = GetChunk(pos.Chunk);
        if (chunk is null) return false;
        const int m = WorldConstants.ChunkMask;
        int x = pos.X & m, y = pos.Y & m, z = pos.Z & m;
        byte inlay = chunk.InlayAt(x, y, z);
        ushort was = chunk.Get(x, y, z);
        chunk.Set(x, y, z, id);
        Journal?.Add((pos, was, id));
        chunk.Modified = true;
        chunk.Dirty = true;
        _packed.Remove(chunk.Pos);
        if (was != id && (SeenFromAfar(was) || SeenFromAfar(id))) Touched[(chunk.Pos.X, chunk.Pos.Z)] = true;
        if (inlay != 0 && chunk.InlayAt(x, y, z) == 0) InlayLost?.Invoke(pos, was, inlay);
        if (id != BlockIds.Air && (Decor.IsRug(was) && Modern.ItemOf(was) != Modern.ItemOf(id) || Content.HomeIds.IsRug(was) && Content.HomeIds.ItemOf(was) != Content.HomeIds.ItemOf(id))) RugLost?.Invoke(pos, was, id);
        return true;
    }

    /// <summary>Zählt dieser Block im Fernland? Halme, lose Steine und Schneeschichten nicht: Bei Schneefall ändern sie sich im ganzen Umkreis.</summary>
    private static bool SeenFromAfar(ushort id) => MapGround.SeenAs(id) is not (MapGround.Seen.Nothing or MapGround.Seen.Snow);

    /// <summary>Ein Konstruktionsblock verschwand mit dem, was in ihm steckte: Stelle, der Block davor, der Eintrag.</summary>
    public Action<BlockPos, ushort, byte>? InlayLost { get; set; }

    /// <summary>Ein Teppich machte einem anderen Block Platz: Stelle, der Teppich, der neue Block.</summary>
    public Action<BlockPos, ushort, ushort>? RugLost { get; set; }

    /// <summary>Setzt den Eintrag eines Konstruktionsblocks und merkt den Chunk zum Speichern vor.</summary>
    public bool SetInlayByPlayer(BlockPos pos, byte value)
    {
        var chunk = GetChunk(pos.Chunk);
        if (chunk is null || !SetInlay(pos, value)) return false;
        chunk.Modified = true;
        chunk.Dirty = true;
        _packed.Remove(chunk.Pos);
        return true;
    }

    /// <summary>Setzt die Auflagen eines Blocks und merkt den Chunk zum Speichern vor.</summary>
    public bool SetOverlaysByPlayer(BlockPos pos, ushort[]? six)
    {
        var chunk = GetChunk(pos.Chunk);
        if (chunk is null || !SetOverlays(pos, six)) return false;
        chunk.Modified = true;
        chunk.Dirty = true;
        _packed.Remove(chunk.Pos);
        return true;
    }

    /// <summary>Setzt die Form eines gemeißelten Blocks durch eine Spieleraktion und merkt den Chunk zum Speichern vor (Umbau Schritt 7).</summary>
    /// <summary>Teil 4: Wasserstufe im gemeißelten Block setzen (−1 = trocken), Chunk wird gespeichert und neu verschickt.</summary>
    public bool SetShapeWaterByPlayer(BlockPos pos, int level)
    {
        var chunk = GetChunk(pos.Chunk);
        if (chunk is null || !SetShapeWater(pos, level)) return false;
        chunk.Modified = true;
        chunk.Dirty = true;
        _packed.Remove(chunk.Pos);
        return true;
    }

    public bool SetShapeByPlayer(BlockPos pos, byte[]? bits)
    {
        var chunk = GetChunk(pos.Chunk);
        if (chunk is null || !SetShape(pos, bits)) return false;
        chunk.Modified = true;
        chunk.Dirty = true;
        _packed.Remove(chunk.Pos);
        return true;
    }

    /// <summary>
    /// Zufällige Takte wie in Minecraft: je Chunk ein paar zufällige Blöcke, die sich verändern dürfen
    /// (Beeren reifen). Gleichförmige Chunks (Luft, Stein) werden übersprungen.
    /// </summary>
    public void RandomTicks(Random rng, int perChunk, Action<BlockPos, ushort> tick)
    {
        const int S = WorldConstants.ChunkSize;
        foreach (var c in All)
        {
            if (c.IsUniform) continue;
            var o = c.Pos.Origin;
            for (int i = 0; i < perChunk; i++)
            {
                int x = rng.Next(S), y = rng.Next(S), z = rng.Next(S);
                ushort id = c.Get(x, y, z);
                if (id is BlockIds.BerryBush or BlockIds.BerryBushRipe or BlockIds.GrapeVine or BlockIds.GrapeVineRipe or BlockIds.TallGrassCut
                    || TreeSeeds.IsSapling(id) || TreeSeeds.IsSeedling(id) || Lamps.TorchState(id) == BlockIds.Torch
                    || WildStuffs.Regrows(id)
                    || Farming.CropOf(id) is not null) tick(new BlockPos(o.X + x, o.Y + y, o.Z + z), id);
            }
        }
    }

    public int SaveDirty()
    {
        int n = 0;
        foreach (var c in All)
        {
            if (!c.Dirty) continue;
            Storage.SaveChunk(c);
            c.Dirty = false;
            n++;
        }
        return n;
    }

    /// <summary>Entfernt Chunks, die niemand mehr braucht. Veränderte werden vorher gespeichert.</summary>
    public int UnloadWhere(Func<ChunkPos, bool> unused)
    {
        var remove = new List<ChunkPos>();
        foreach (var c in All)
        {
            if (!unused(c.Pos)) continue;
            if (c.Dirty)
            {
                Storage.SaveChunk(c);
                c.Dirty = false;
            }
            remove.Add(c.Pos);
        }
        foreach (var p in remove)
        {
            RemoveChunk(p);
            _packed.Remove(p);
            SharedBlocks.Withdraw(p);
        }
        return remove.Count;
    }
}
