using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Maps;

/// <summary>
/// Das Gedächtnis der Karte auf diesem Rechner: ein Ordner je Welt, eine Datei je Kachel. Der Spiel-Thread trägt ein, was er sieht
/// (<see cref="Learn"/>), und holt fertige Bilder ab; gelesen, gepackt, geschrieben und gebaut wird in einem eigenen Thread. Kaputte oder fehlende
/// Dateien kosten nur ihre Kachel.
/// </summary>
public sealed class MapStore : IDisposable
{
    /// <summary>So viele ganze Kacheln und Übersichten bleiben im Speicher (etwa 13 MB und 25 MB); ältere gehen, sobald sie gespeichert sind.</summary>
    public const int MaxTiles = 48, MaxOverviews = 1024;

    /// <summary>So lange sammeln sich Änderungen, bevor sie geschrieben werden.</summary>
    public const double SaveSeconds = 20;

    private const int SavesPerStep = 2;

    /// <summary>Scheitert das Schreiben, wächst der Abstand zum nächsten Versuch von <see cref="SaveSeconds"/> bis hierher.</summary>
    public const double MaxRetrySeconds = 300;

    private readonly string _folder;
    private readonly ConcurrentDictionary<(int X, int Z), MapTile> _tiles = new();       // schreibt nur der Spiel-Thread
    private readonly ConcurrentDictionary<(int X, int Z), MapOverview> _overviews = new(); // schreibt nur der Arbeiter
    private readonly ConcurrentDictionary<(int X, int Z), int> _stamps = new();          // Stand je Kachel, schreibt nur der Spiel-Thread
    private readonly ConcurrentDictionary<(int X, int Z), byte> _onDisk = new();
    private readonly HashSet<(int X, int Z)> _awaited = []; // eingetragen, aber die Fassung von der Platte fehlt noch (nur Spiel-Thread)
    private readonly ConcurrentQueue<((int X, int Z) Key, MapTile? Tile)> _loaded = new();
    private readonly ConcurrentQueue<((int X, int Z) Key, bool Done)> _written = new();
    private readonly ConcurrentQueue<MapSheet> _sheets = new();
    private readonly HashSet<(int X, int Z)> _writing = [];                    // Kopie ist beim Arbeiter (nur Spiel-Thread)
    private readonly Dictionary<(int X, int Z), (double At, double Wait)> _retry = new(); // misslungen: wann der nächste Versuch dran ist

    private readonly object _gate = new();
    private readonly LinkedList<MapTile> _saves = new();
    private readonly Queue<(int X, int Z)> _loads = new();
    private List<SheetKey> _orders = [];
    private SheetKey? _building;
    private bool _busy, _stop;
    private readonly Thread _worker;
    private readonly MapColumn[] _columns = new MapColumn[WorldConstants.ChunkSize * WorldConstants.ChunkSize];
    private readonly Chunk?[] _layers = new Chunk?[WorldConstants.ChunkColumnHeight];
    private double _saveTimer = SaveSeconds, _time;
    private readonly Queue<(int X, int Z)> _toSave = new(); // was von der laufenden Speicherrunde noch fehlt
    private long _clock;

    public MapStore(string folder)
    {
        _folder = folder;
        try
        {
            // den Ordner selbst legt erst das Schreiben an: Verbietet die Welt die Karte, bleibt nichts zurück
            foreach (var file in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*" + Extension) : [])
                if (Parse(Path.GetFileNameWithoutExtension(file)) is { } key) _onDisk[key] = 1;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LastError = e.Message; // ohne Ordner geht die Karte trotzdem, nur bis zum Ende der Sitzung
        }
        _worker = new Thread(Work) { IsBackground = true, Name = "Karte", Priority = ThreadPriority.BelowNormal };
        _worker.Start();
    }

    private const string Extension = ".karte";

    private static (int, int)? Parse(string name)
    {
        var parts = name.Split('_');
        return parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int z) ? (x, z) : null;
    }

    private string PathOf((int X, int Z) key) => Path.Combine(_folder, $"{key.X}_{key.Z}{Extension}");

    /// <summary>
    /// Ordnername für die Kennung einer Welt. Sie kommt vom Server, vielleicht einem fremden: Nur Buchstaben und Ziffern bleiben, damit niemand
    /// aus dem Kartenordner hinauszeigt.
    /// </summary>
    public static string FolderName(string mapKey)
    {
        string clean = string.Concat(mapKey.Where(char.IsAsciiLetterOrDigit).Take(40));
        return clean.Length == 0 ? "unbekannt" : clean.ToLowerInvariant();
    }

    // ---------------- Für den Spiel-Thread ----------------

    /// <summary>Letzter Fehler beim Lesen oder Schreiben, null = keiner.</summary>
    public string? LastError { get; private set; }

    /// <summary>Kaputte Dateien, die übergangen wurden.</summary>
    public int Broken { get; private set; }

    /// <summary>Misslungene Schreibversuche dieser Sitzung.</summary>
    public int FailedWrites { get; private set; }

    /// <summary>Kacheln mit Änderungen, die noch nicht sicher auf der Platte liegen.</summary>
    public int Unsaved => _tiles.Count(t => t.Value.Dirty || _writing.Contains(t.Key));

    /// <summary>Für Tests: läuft vor jedem Lesen einer ganzen Kachel und darf werfen.</summary>
    public Action? ReadFault { get; init; }

    /// <summary>Für Tests: läuft im Hintergrund, wenn die Kacheln eines Bilds gelesen sind, bevor es abgeholt werden kann.</summary>
    public Action<SheetKey>? SheetRead { get; init; }

    public int TilesInMemory => _tiles.Count;
    public int OverviewsInMemory => _overviews.Count;
    public int TilesOnDisk => _onDisk.Count;

    /// <summary>Speicher für Kacheln und Übersichten in Bytes.</summary>
    public long BytesInMemory => _tiles.Count * (long)MapTile.Bytes + _overviews.Count * (long)MapOverview.Bytes;

    /// <summary>Zählt jede Änderung an irgendeiner Kachel.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Trägt die Chunk-Säule ein, falls sie ganz geladen ist; sonst falsch. Der oberste sichtbare Block zählt, nicht der über dem Spieler:
    /// Auch aus einer Höhle heraus steht auf der Karte die Oberfläche.
    /// </summary>
    public bool Learn(IChunkSource world, int cx, int cz)
    {
        byte[]? climate = null;
        for (int cy = 0; cy < _layers.Length; cy++)
        {
            if ((_layers[cy] = world.GetChunk(new Math.ChunkPos(cx, cy, cz))) is not { } chunk) return false;
            climate ??= chunk.Climate;
        }
        MapGround.Read(_layers, _columns);
        Array.Clear(_layers);
        var tile = TileFor(cx, cz);
        if (tile.Put(cx, cz, _columns, climate)) Touch((tile.X, tile.Z));
        return true;
    }

    /// <summary>
    /// Kann eine Änderung an dieser Stelle auf der Karte zu sehen sein? Unter dem Boden der Säule nicht (Bergbau), das spart fast alle Meldungen.
    /// </summary>
    public bool Concerns(Math.BlockPos p) =>
        !_tiles.TryGetValue((p.X >> MapTile.Shift, p.Z >> MapTile.Shift), out var tile) || tile.At(p.X, p.Z) is not { } column || p.Y >= column.Ground;

    /// <summary>Die Säule an dieser Stelle, soweit sie im Speicher ist (null auch, wenn sie erst geladen werden müsste).</summary>
    public MapColumn? ColumnAt(int x, int z) => _tiles.TryGetValue((x >> MapTile.Shift, z >> MapTile.Shift), out var tile) ? tile.At(x, z) : null;

    private MapTile TileFor(int cx, int cz)
    {
        const int shift = MapTile.Shift - WorldConstants.ChunkShift;
        var key = (cx >> shift, cz >> shift);
        if (!_tiles.TryGetValue(key, out var tile))
        {
            tile = new MapTile(key.Item1, key.Item2);
            if (_onDisk.ContainsKey(key))
            {
                _awaited.Add(key);
                lock (_gate)
                {
                    _loads.Enqueue(key);
                    Monitor.Pulse(_gate);
                }
            }
            _tiles[key] = tile;
        }
        tile.LastUsed = ++_clock;
        return tile;
    }

    // Immer erst, wenn die Kachel fertig verändert ist: Wer den neuen Stand sieht, liest dann auch den neuen Inhalt
    private void Touch((int, int) key)
    {
        _stamps[key] = _stamps.GetValueOrDefault(key) + 1;
        Version++;
    }

    /// <summary>
    /// Stand aller Kacheln, aus denen dieses Bild entsteht (mit Rand). Ändert er sich, ist das Bild veraltet.
    /// </summary>
    public int StampOf(SheetKey key)
    {
        var (x0, z0, x1, z1) = TilesOf(key);
        int sum = 0;
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++) sum += _stamps.GetValueOrDefault((x, z));
        return sum;
    }

    /// <summary>Fehlt zu einer Kachel dieses Bilds noch, was von ihr auf der Platte liegt? Jetzt gebaut, hätte es dort ein Loch.</summary>
    public bool Waits(SheetKey key)
    {
        if (_awaited.Count == 0) return false;
        var (x0, z0, x1, z1) = TilesOf(key);
        return _awaited.Any(t => t.X >= x0 && t.X <= x1 && t.Z >= z0 && t.Z <= z1);
    }

    private static (int X0, int Z0, int X1, int Z1) TilesOf(SheetKey key)
    {
        int margin = MapSheet.Border << key.Level, x0 = key.X * key.Span - margin, z0 = key.Z * key.Span - margin, span = key.Span + 2 * margin;
        return (x0 >> MapTile.Shift, z0 >> MapTile.Shift, x0 + span - 1 >> MapTile.Shift, z0 + span - 1 >> MapTile.Shift);
    }

    /// <summary>
    /// Die Bilder, die gerade gebraucht werden, das wichtigste zuerst. Ersetzt die vorige Bestellung: Was beim schnellen Verschieben schon wieder
    /// aus dem Bild ist, wird nicht mehr gebaut.
    /// </summary>
    public void Order(List<SheetKey> keys)
    {
        lock (_gate)
        {
            _orders = keys;
            if (_building is { } now) _orders.Remove(now);
            if (_orders.Count > 0) Monitor.Pulse(_gate);
        }
    }

    /// <summary>Ein fertiges Bild abholen.</summary>
    public bool TryTake(out MapSheet sheet) => _sheets.TryDequeue(out sheet!);

    /// <summary>Je Bild einmal: Geladenes übernehmen, alle <see cref="SaveSeconds"/> Sekunden Verändertes zum Schreiben geben, Altes vergessen.
    /// Nach einer Reise ist viel verändert; je Bild gehen deshalb nur <see cref="SavesPerStep"/> Kacheln hinaus, sonst ruckelt es.</summary>
    public void Step(double delta)
    {
        Collect();
        _time += delta;
        _saveTimer -= delta;
        if (_saveTimer <= 0)
        {
            _saveTimer = SaveSeconds;
            foreach (var (key, tile) in _tiles)
                if (tile.Dirty) _toSave.Enqueue(key);
            Forget();
        }
        for (int i = 0; i < SavesPerStep && _toSave.TryDequeue(out var key); i++)
            if (_tiles.TryGetValue(key, out var tile)) Save(key, tile, false);
    }

    /// <summary>Übernimmt, was der Arbeiter gemeldet hat: Geladenes und die Ausgänge des Schreibens.</summary>
    private void Collect()
    {
        while (_loaded.TryDequeue(out var arrived)) Arrive(arrived.Key, arrived.Tile);
        while (_written.TryDequeue(out var result))
        {
            _writing.Remove(result.Key);
            if (result.Done)
            {
                _retry.Remove(result.Key);
                continue;
            }
            // Nicht auf der Platte: Die Kachel bleibt ungespeichert (und damit im Speicher), der nächste Versuch kommt später
            FailedWrites++;
            if (_tiles.TryGetValue(result.Key, out var tile)) tile.Dirty = true;
            double wait = _retry.TryGetValue(result.Key, out var last) ? System.Math.Min(last.Wait * 2, MaxRetrySeconds) : SaveSeconds;
            _retry[result.Key] = (_time + wait, wait);
        }
    }

    private void Arrive((int X, int Z) key, MapTile? older)
    {
        bool awaited = _awaited.Remove(key);
        if (_tiles.TryGetValue(key, out var mine))
        {
            if (awaited && older is not null)
            {
                mine.FillFrom(older);
                Touch(key);
            }
        }
        else if (older is not null)
        {
            older.LastUsed = ++_clock;
            _tiles[key] = older;
        }
        _borrowed.TryRemove(key, out _); // ab jetzt gilt die eigene Fassung; die geliehene würde veralten
    }

    /// <summary>Eine veränderte Kachel zum Schreiben geben.</summary>
    private void Save((int X, int Z) key, MapTile tile, bool retryNow)
    {
        if (!tile.Dirty || _awaited.Contains(key)) return; // erst wenn die alte Fassung da ist, sonst ginge sie verloren
        if (_writing.Contains(key) || !retryNow && _retry.TryGetValue(key, out var retry) && _time < retry.At) return;
        tile.Dirty = false; // kommt zurück, falls das Schreiben scheitert
        _writing.Add(key);
        var copy = tile.Copy();
        lock (_gate)
        {
            _saves.AddLast(copy);
            Monitor.Pulse(_gate);
        }
    }

    /// <summary>Lange nicht gebrauchte Kacheln aus dem Speicher nehmen. Veränderte bleiben, bis sie geschrieben sind.</summary>
    private void Forget()
    {
        if (_tiles.Count <= MaxTiles) return;
        foreach (var (key, tile) in _tiles.Where(t => !t.Value.Dirty && !_writing.Contains(t.Key) && !_awaited.Contains(t.Key))
                     .OrderBy(t => t.Value.LastUsed).Take(_tiles.Count - MaxTiles).ToList())
            _tiles.TryRemove(new KeyValuePair<(int X, int Z), MapTile>(key, tile));
    }

    /// <summary>
    /// Alles Veränderte jetzt schreiben und darauf warten (beim Verlassen der Welt). Hält gerade ein anderes Programm eine Datei fest, folgen nach
    /// kurzen Pausen noch drei Versuche.
    /// </summary>
    public void Flush()
    {
        WaitIdle();
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0) Thread.Sleep(150 * attempt);
            foreach (var (key, tile) in _tiles) Save(key, tile, true);
            WaitIdle();
            if (Unsaved == 0) return;
        }
    }

    /// <summary>Wartet, bis der Hintergrund nichts mehr zu tun hat, und übernimmt das Geladene.</summary>
    public void WaitIdle()
    {
        lock (_gate)
            while (_worker.IsAlive && (_busy || _saves.Count > 0 || _loads.Count > 0 || _orders.Count > 0)) Monitor.Wait(_gate, 100);
        Collect();
    }

    public void Dispose()
    {
        if (_stop) return;
        lock (_gate) _orders = [];
        Flush();
        lock (_gate)
        {
            _stop = true;
            Monitor.PulseAll(_gate);
        }
        _worker.Join(2000);
    }

    // ---------------- Hintergrund ----------------

    private void Work()
    {
        MapGround.Prepare();
        var work = new MapSheet.Work();
        while (true)
        {
            MapTile? save = null;
            (int X, int Z)? load = null;
            SheetKey? build = null;
            lock (_gate)
            {
                _busy = false;
                _building = null;
                Monitor.PulseAll(_gate);
                while (!_stop && _saves.Count == 0 && _loads.Count == 0 && _orders.Count == 0) Monitor.Wait(_gate);
                if (_loads.Count > 0) load = _loads.Dequeue();
                else if (_orders.Count > 0 && _saves.Count < 8)
                {
                    build = _building = _orders[0];
                    _orders.RemoveAt(0);
                }
                else if (_saves.Count > 0)
                {
                    save = _saves.First!.Value;
                    _saves.RemoveFirst();
                }
                else return; // Ende, alles ist geschrieben
                _busy = true;
            }
            // Jeder Auftrag endet mit einer Meldung, auch wenn etwas Unerwartetes schiefgeht: Sonst wartete der Spiel-Thread für immer darauf
            if (load is { } key) _loaded.Enqueue((key, ReadTile(key)));
            else if (save is not null) _written.Enqueue(((save.X, save.Z), WriteTile(save)));
            else if (build is { } sheet)
            {
                int stamp = StampOf(sheet); // vor dem ersten Blick in die Kacheln
                try
                {
                    var built = MapSheet.Build(sheet, stamp, TileHere, OverviewHere, work);
                    SheetRead?.Invoke(sheet);
                    _sheets.Enqueue(built);
                }
                catch (Exception e)
                {
                    LastError = e.Message;
                    _sheets.Enqueue(new MapSheet(sheet, [], true, stamp));
                }
            }
        }
    }

    // Kacheln, die der Arbeiter für ein Bild selbst geladen hat, bis der Spiel-Thread sie übernimmt
    private readonly ConcurrentDictionary<(int X, int Z), MapTile> _borrowed = new();

    private MapTile? TileHere(int x, int z)
    {
        var key = (x, z);
        if (_tiles.TryGetValue(key, out var tile))
        {
            _borrowed.TryRemove(key, out _);
            return tile;
        }
        if (_borrowed.TryGetValue(key, out tile)) return tile;
        if (!_onDisk.ContainsKey(key) || ReadTile(key) is not { } read) return null;
        if (_borrowed.Count > MaxTiles) _borrowed.Clear();
        _borrowed[key] = read;
        _loaded.Enqueue((key, read));
        return read;
    }

    private MapOverview? OverviewHere(int x, int z)
    {
        var key = (x, z);
        _overviews.TryGetValue(key, out var known);
        if (_tiles.TryGetValue(key, out var tile) && tile.Explored != 0)
        {
            // Eine Kachel, deren alte Fassung noch von der Platte kommt, ergibt später noch einmal eine Übersicht
            if (known is null || known.Version != tile.Version) _overviews[key] = known = MapOverview.Of(tile);
        }
        else if (known is null && _onDisk.ContainsKey(key))
        {
            try
            {
                using var file = File.OpenRead(PathOf(key));
                _overviews[key] = known = MapTile.ReadOverview(file);
            }
            catch (Exception e)
            {
                Skip(key, e);
            }
        }
        if (known is null) return null;
        known.LastUsed = ++_overviewClock;
        if (_overviews.Count > MaxOverviews)
            foreach (var (old, _) in _overviews.OrderBy(o => o.Value.LastUsed).Take(MaxOverviews / 8).ToList()) _overviews.TryRemove(old, out _);
        return known;
    }

    private long _overviewClock;

    private void Skip((int, int) key, Exception e)
    {
        _onDisk.TryRemove(key, out _);
        Broken++;
        LastError = e.Message;
    }

    /// <summary>
    /// Die ganze Kachel, null = kaputt oder nicht zu lesen (gleich, warum: Eine verdrehte Datei kann alles Mögliche werfen). Klemmt nur das Lesen, etwa
    /// weil ein anderes Programm die Datei festhält, folgen zwei weitere Versuche; sonst überschriebe das neu Erkundete eine heile Datei.
    /// </summary>
    private MapTile? ReadTile((int X, int Z) key)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                ReadFault?.Invoke();
                using var file = new BufferedStream(File.OpenRead(PathOf(key)), 1 << 16);
                return MapTile.Deserialize(key.X, key.Z, file);
            }
            catch (Exception e)
            {
                if (attempt < 2 && e is IOException and not (EndOfStreamException or FileNotFoundException) or UnauthorizedAccessException)
                {
                    Thread.Sleep(100);
                    continue;
                }
                Skip(key, e);
                return null;
            }
        }
    }

    /// <summary>
    /// Erst daneben schreiben, dann umbenennen: Bricht das Spiel mittendrin ab, bleibt die alte Datei heil. Falsch, wenn es misslang; erst nach
    /// dem Umbenennen gilt die Kachel als abgelegt.
    /// </summary>
    private bool WriteTile(MapTile tile)
    {
        string path = PathOf((tile.X, tile.Z)), part = path + ".neu";
        try
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(part, tile.Serialize());
            File.Move(part, path, overwrite: true);
            _onDisk[(tile.X, tile.Z)] = 1;
            // Die Übersicht entstand vielleicht, bevor hier zuletzt etwas dazukam. Ist die Kachel vergessen, fiele das nie mehr auf
            _overviews.TryRemove((tile.X, tile.Z), out _);
            return true;
        }
        catch (Exception e)
        {
            LastError = e.Message;
            return false;
        }
    }
}
