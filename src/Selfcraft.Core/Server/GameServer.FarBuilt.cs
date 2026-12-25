using System.Collections.Concurrent;
using System.Diagnostics;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was Spieler bauen, graben und roden, kommt gebündelt ins Fernland: Der Takt liest die Oberfläche veränderter Chunk-Säulen, ein eigener Thread vergleicht sie
/// mit dem gewachsenen Land und legt das Ergebnis in <see cref="FarBuilt"/> ab, und erst danach erfahren die Spieler, welche Kacheln veraltet sind. Wer unter
/// der Erde gräbt, ändert an der Oberfläche nichts und löst nichts aus, außer beim ersten Mal: Dann kommen die wenigen Zellen dazu, die das Fernland aus den
/// Regeln der Erzeugung nicht ganz genau trifft (ein Findling, der Rand einer Krone).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Takte sammelt der Server Änderungen, bevor er sie weitergibt (4 Sekunden; nur Tests stellen das um).</summary>
    public int FarBundle { get; set; } = 4 * TicksPerSecond;

    /// <summary>So viele Chunk-Säulen liest ein Takt höchstens (je etwa eine Fünftelmillisekunde), so viele gehen auf einmal in den Vergleich.</summary>
    private const int FarScansPerTick = 4, FarScansAtOnce = 256;

    /// <summary>So lange darf das Beenden auf den letzten Vergleich warten. Was dann fehlt, holt der nächste Besuch der Stelle nach.</summary>
    private static readonly TimeSpan FarFinish = TimeSpan.FromSeconds(2);

    private readonly FarBuilt _farBuilt = new();
    private readonly ConcurrentQueue<HashSet<FarKey>> _farLooked = new();
    private List<FarScan> _farScans = [];
    private Thread? _farLook; // vergleicht gerade
    private int _farWait;

    private void LoadFarBuilt(WorldStorage storage)
    {
        foreach (var (x, z) in storage.FarRegions())
            try { _farBuilt.Load(x, z, storage.LoadFar(x, z)); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Write($"Fernland: Bauten der Gegend {x}, {z} sind nicht lesbar ({e.Message}). Sie kommen zurück, wenn dort wieder jemand vorbeikommt.");
            }
    }

    private void SaveFarBuilt()
    {
        foreach (var (x, z, data) in _farBuilt.TakeDirty()) _world.Storage.SaveFar(x, z, data);
    }

    /// <summary>
    /// Ein Chunk aus dem Spielstand ist da: Seine Säule wird einmal nachgesehen. So füllen sich auch Welten, die älter sind als das Fernland, und was ein
    /// Absturz verschluckt hat.
    /// </summary>
    private void FarChunkArrived(Chunk chunk)
    {
        if (chunk.Modified && _options.FarDistance > 0) _world.Touched.TryAdd((chunk.Pos.X, chunk.Pos.Z), false);
    }

    private void TickFarBuilt()
    {
        if (_farLooked.TryDequeue(out var stale))
        {
            _farLook = null;
            FarChanged(stale);
        }
        if (_options.FarDistance <= 0)
        {
            _world.Touched.Clear();
            return;
        }
        if (++_farWait < FarBundle || _farLook is not null) return;
        if (_farScans.Count < FarScansAtOnce && ScanTouched(FarScansPerTick, (_, _) => true) == FarScansPerTick) return; // es gibt noch mehr
        _farWait = 0;
        if (_farScans.Count == 0) return;
        var scans = _farScans;
        _farScans = [];
        _farLook = new Thread(() => _farLooked.Enqueue(LookAt(scans, null))) { IsBackground = true, Name = "Selfcraft Fernland Bauten", Priority = ThreadPriority.BelowNormal };
        _farLook.Start();
    }

    /// <summary>Liest die Oberfläche veränderter Säulen, die ganz geladen sind. Gibt zurück, wie viele es waren.</summary>
    private int ScanTouched(int most, Func<(int X, int Z), bool, bool> which)
    {
        if (_world.Touched.Count == 0) return 0;
        var layers = new Chunk?[WorldConstants.ChunkColumnHeight];
        var done = new List<(int, int)>();
        int read = 0;
        foreach (var (at, changed) in _world.Touched)
        {
            if (read == most) break;
            if (!which(at, changed)) continue;
            int loaded = 0;
            for (int cy = 0; cy < layers.Length; cy++)
                if ((layers[cy] = _world.GetChunk(new ChunkPos(at.X, cy, at.Z))) is not null) loaded++;
            if (loaded > 0 && loaded < layers.Length) continue; // der Rest kommt noch
            done.Add(at);
            if (loaded == 0) continue;
            _farScans.Add(FarScan.Read(at.X, at.Z, layers));
            read++;
        }
        foreach (var at in done) _world.Touched.Remove(at);
        return read;
    }

    /// <summary>
    /// Hat sich in dieser Säule etwas geändert, was noch niemand für das Fernland gelesen hat? Dann bleibt sie geladen, bis sie drankommt: Wer nach großem Umbau
    /// wegfliegt, lässt hunderte zurück, die sonst alle in einem Takt gelesen werden müssten. Eine Säule, die nicht ganz da ist, hält das nicht auf.
    /// </summary>
    private bool FarWaitsFor(ChunkPos p)
    {
        if (_options.FarDistance <= 0 || !_world.Touched.TryGetValue((p.X, p.Z), out bool changed) || !changed) return false;
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            if (!_world.HasChunk(new ChunkPos(p.X, cy, p.Z))) return false;
        return true;
    }

    /// <summary>
    /// Vergleicht gelesene Säulen mit dem gewachsenen Land und legt sie ab. Gibt die Kacheln zurück, die vorher anders aussahen. Die Reihenfolge zählt: Erst
    /// stehen die Bauten in den Daten, dann veralten die Kacheln (<see cref="FarDesk.Stale"/>). Umgekehrt entstünde dazwischen eine mit neuem Stand und altem
    /// Inhalt, nach der nie wieder jemand fragt.
    /// </summary>
    private HashSet<FarKey> LookAt(List<FarScan> scans, TimeSpan? longest)
    {
        var stale = new HashSet<FarKey>();
        long start = Stopwatch.GetTimestamp();
        foreach (var scan in scans)
        {
            if (Stopwatch.GetElapsedTime(start) > longest) break;
            try
            {
                var (cells, before) = (FarGenerator.FarDiffer(scan), _farBuilt.Of(scan.X, scan.Z) is null ? FarGenerator.FarWorksIn(scan.X, scan.Z) : []);
                FarLookForTest?.Invoke();
                _farBuilt.Put(scan.X, scan.Z, cells, before, stale);
            }
            catch (Exception e) { Write($"Fernland: Chunk-Säule {scan.X}, {scan.Z} konnte nicht verglichen werden: {e.Message}"); }
        }
        return stale;
    }

    /// <summary>Für Tests: läuft, bevor das Ergebnis eines Vergleichs in die Daten kommt.</summary>
    public Action? FarLookForTest { get; set; }

    /// <summary>Für Tests: setzt Blöcke, als hätten Spieler sie gesetzt, auch weit weg von allen.</summary>
    public void BuildForTest(IEnumerable<(BlockPos Pos, ushort Id)> blocks) => RunOnTick(() =>
    {
        foreach (var (pos, id) in blocks)
        {
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) _world.LoadNow(new ChunkPos(pos.X >> 5, cy, pos.Z >> 5));
            _world.SetByPlayer(pos, id);
        }
    });

    /// <summary>Beim Beenden, nach dem letzten Takt: was noch wartet.</summary>
    private void FinishFarBuilt()
    {
        _farLook?.Join(FarFinish);
        if (_options.FarDistance <= 0) return;
        ScanTouched(FarScansAtOnce, (_, changed) => changed);
        if (_farScans.Count > 0) LookAt(_farScans, FarFinish);
        _farScans = [];
    }
}
