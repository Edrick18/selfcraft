using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>Eine Datei der Welt war unlesbar: welche, und aus welcher Sicherung sie kam (null: aus keiner).</summary>
public sealed class StorageNote
{
    public DateTime When { get; set; }
    public string File { get; set; } = "";
    public DateTime? From { get; set; }
    public bool Seen { get; set; }
}

/// <summary>Eine Datei der Welt ist da, aber gerade nicht zu lesen, weil ein anderes Programm sie festhält. Sie gilt nicht als kaputt.</summary>
public sealed class WorldFileBusyException(string file, Exception inner) : IOException($"Die Datei {file} wird gerade von einem anderen Programm benutzt.", inner);

/// <summary>
/// Der sichere Teil des Spielstands.
///
/// <para><b>Schreiben:</b> Der Server legt fertige Dateien nur hin, ein eigener Faden bringt sie der Reihe nach auf die Platte, jede ganz und dann umbenannt
/// (<see cref="WorldFiles.Put"/>). Misslingt eine, bleibt sie im Speicher und kommt alle paar Sekunden wieder dran; gelesen wird immer der neueste Stand,
/// auch wenn er noch wartet. Sicherungen stehen in derselben Reihe: Sie enthalten genau, was davor gespeichert wurde.</para>
///
/// <para><b>Lesen:</b> Eine unlesbare Datei wird nie überschrieben. Sie kommt nach <c>defekt</c>, an ihre Stelle tritt die jüngste lesbare Fassung aus den
/// Sicherungen, und <see cref="Notes"/> sagt es weiter.</para>
///
/// Ohne <see cref="WriteBehind"/> (Tests, Werkzeuge) schreibt alles sofort und wirft selbst.
/// </summary>
public sealed partial class WorldStorage
{
    private const int MostNotes = 50;
    private static readonly TimeSpan RetryPause = TimeSpan.FromSeconds(5);

    private sealed class Job(string path)
    {
        public string Path { get; } = path;
        public byte[] Data = [];
        public Action? Work;
        public int Epoch;
        public bool Started, Failed;
    }

    private readonly object _gate = new();
    private readonly LinkedList<Job> _queue = new();
    private readonly HashSet<Job> _failed = [];
    private readonly Dictionary<string, Job> _newest = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> _written = new(StringComparer.OrdinalIgnoreCase); // Prüfsumme des zuletzt Geschriebenen
    private readonly ConcurrentDictionary<string, bool> _unread = new(StringComparer.OrdinalIgnoreCase); // unlesbar und noch nicht beiseitegelegt
    private readonly object _rescue = new();
    private Thread? _writer;
    private Job? _busy;
    private int _epoch; // zählt mit jeder Sicherung weiter: Was danach kommt, darf nicht in eine Datei von davor rutschen
    private long _retryAt;
    private bool _closing;
    private volatile string? _trouble;

    /// <summary>Was der Spielstand zu melden hat, für das Protokoll des Servers.</summary>
    public Action<string>? Log { get; set; }

    /// <summary>Warum gerade nicht alles gespeichert werden kann; null: alles in Ordnung.</summary>
    public string? Trouble => _trouble;

    /// <summary>Chunks, die unlesbar waren: Was in ihren Kisten lag, passt vielleicht nicht mehr zum Gelände (GameServer.Safety.cs).</summary>
    internal ConcurrentDictionary<ChunkPos, bool> Rescued { get; } = new();

    // ---------------- Schreiben ----------------

    /// <summary>Ab jetzt schreibt ein eigener Faden, bis <see cref="Close"/>.</summary>
    public void WriteBehind()
    {
        if (_writer is not null) return;
        _writer = new Thread(WriteLoop) { IsBackground = true, Name = "Selfcraft Speichern", Priority = ThreadPriority.BelowNormal };
        _writer.Start();
    }

    private void WriteAtomic(string path, byte[] data)
    {
        lock (_gate)
        {
            if (_writer is not null && !_closing)
            {
                if (_newest.TryGetValue(path, out var job))
                {
                    if (job.Failed) _failed.Remove(job); // das Neue ersetzt es
                    else if (!job.Started && job.Epoch == _epoch)
                    {
                        job.Data = data;
                        return;
                    }
                }
                Enqueue(_newest[path] = new Job(path) { Data = data });
                return;
            }
        }
        PutNow(path, data);
    }

    private void Enqueue(Job job)
    {
        job.Epoch = _epoch;
        _queue.AddLast(job);
        Monitor.PulseAll(_gate);
    }

    private void WriteLoop()
    {
        while (true)
        {
            Job job;
            lock (_gate)
            {
                while (_queue.Count == 0)
                {
                    long left = _retryAt - Environment.TickCount64;
                    if (_failed.Count > 0 && left <= 0)
                    {
                        foreach (var again in _failed)
                        {
                            again.Failed = false;
                            Enqueue(again);
                        }
                        _failed.Clear();
                        _retryAt = Environment.TickCount64 + (long)RetryPause.TotalMilliseconds;
                        break;
                    }
                    if (_closing) return;
                    if (_failed.Count > 0) Monitor.Wait(_gate, (int)System.Math.Max(1, left));
                    else Monitor.Wait(_gate);
                }
                job = _queue.First!.Value;
                _queue.RemoveFirst();
                job.Started = true;
                _busy = job;
            }
            Exception? error = null;
            try
            {
                if (job.Work is not null) job.Work();
                else PutNow(job.Path, job.Data);
            }
            catch (Exception e) { error = e; }
            string? news = null;
            lock (_gate)
            {
                _busy = null;
                if (_newest.GetValueOrDefault(job.Path) == job)
                {
                    if (error is null) _newest.Remove(job.Path);
                    else
                    {
                        (job.Started, job.Failed) = (false, true);
                        if (_failed.Count == 0) _retryAt = Environment.TickCount64 + (long)RetryPause.TotalMilliseconds;
                        _failed.Add(job);
                    }
                }
                if (error is null) _troubled.Remove(job.Path);
                else if (job.Failed) _troubled.Add(job.Path);
                string? now = _troubled.Count == 0 ? null : error is null ? _trouble : WorldFiles.IsDiskFull(error) ? "Die Platte ist voll." : error.Message;
                if (now != _trouble) news = now is null ? "Alles ist wieder gespeichert." : $"Speichern geht gerade nicht: {now} Der Stand bleibt im Speicher, gleich noch ein Versuch.";
                _trouble = now;
                Monitor.PulseAll(_gate);
            }
            if (news is not null) Log?.Invoke(news);
        }
    }

    private readonly HashSet<string> _troubled = new(StringComparer.OrdinalIgnoreCase); // zuletzt misslungen, auch wenn sie eben wieder in der Reihe stehen

    /// <summary>Wartet, bis alles auf der Platte ist, und versucht dabei auch, was vorhin misslang. Falsch: Es fehlt noch etwas (<see cref="Trouble"/>).</summary>
    /// <param name="timeout">So lange darf es ohne jeden Fortschritt dauern; auf einer langsamen Platte brauchen tausend Dateien ihre Zeit.</param>
    public bool Drain(TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        lock (_gate)
        {
            if (_writer is null) return true;
            if (_failed.Count > 0)
            {
                foreach (var again in _failed)
                {
                    again.Failed = false;
                    Enqueue(again);
                }
                _failed.Clear();
            }
            int waiting = _queue.Count;
            while (_queue.Count > 0 || _busy is not null)
            {
                var left = timeout - watch.Elapsed;
                if (left <= TimeSpan.Zero || !Monitor.Wait(_gate, left)) return false;
                if (_queue.Count >= waiting) continue;
                waiting = _queue.Count;
                watch.Restart();
            }
            return _failed.Count == 0;
        }
    }

    /// <summary>Schreibt den Rest und beendet den Faden. Eine laufende Sicherung bricht ab: Der Stand geht vor.</summary>
    public bool Close(TimeSpan timeout)
    {
        lock (_gate) _hurry = true;
        bool whole = Drain(timeout);
        Thread? writer;
        lock (_gate)
        {
            _closing = true;
            _failed.Clear();
            Monitor.PulseAll(_gate);
            writer = _writer;
        }
        writer?.Join(TimeSpan.FromSeconds(5));
        return whole;
    }

    private volatile bool _hurry;

    /// <summary>Eine laufende Sicherung bricht ab und keine neue beginnt, solange das gilt: Jemand will hinaus und wartet auf das Speichern.</summary>
    public bool Hurry { get => _hurry; set => _hurry = value; }

    private byte[]? Waiting(string path)
    {
        lock (_gate) return _newest.GetValueOrDefault(path)?.Data;
    }

    private bool Has(string path) => Waiting(path) is not null || File.Exists(path);

    /// <summary>
    /// Auf die Platte. Steht dort schon dasselbe, bleibt die Datei: Die meisten kleinen ändern sich von einem Speichern zum nächsten nicht, und Sicherungen
    /// teilen sich dann eine.
    /// </summary>
    private void PutNow(string path, byte[] data)
    {
        if (_unread.ContainsKey(path))
        {
            if (File.Exists(path)) WorldBackups.SetAside(Directory, Path.GetRelativePath(Directory, path), move: true);
            _unread.TryRemove(path, out _);
        }
        bool land = WorldFiles.IsLand(path);
        byte[]? sum = land ? null : SHA256.HashData(data);
        if (sum is not null)
            lock (_written)
                if (_written.TryGetValue(path, out var last) && last.AsSpan().SequenceEqual(sum) && new FileInfo(path) is { Exists: true } there && there.Length == data.Length) return;
        WorldFiles.Put(path, data);
        if (sum is not null)
            lock (_written) _written[path] = sum;
    }

    // ---------------- Sichern ----------------

    /// <summary>
    /// Sichert den Stand, sobald alles bis hierher Gespeicherte auf der Platte ist. Der Aufrufer wartet nicht; was er danach speichert, wartet im Speicher,
    /// bis die Sicherung steht.
    /// </summary>
    public void Backup(BackupReason reason, int count)
    {
        void Work()
        {
            try
            {
                if (_hurry) return;
                WorldBackups.Clean(Directory);
                if (_trouble is not null)
                {
                    Log?.Invoke("Keine Sicherung, solange sich der Stand nicht ganz speichern lässt.");
                    return;
                }
                var watch = Stopwatch.StartNew();
                if (WorldBackups.Create(Directory, reason, cancel: () => _hurry) is not { } made) return;
                WorldBackups.Prune(Directory, count);
                Log?.Invoke($"Sicherung „{made.Name}“ angelegt ({made.Files} Dateien, {watch.Elapsed.TotalSeconds:0.0} s).");
            }
            catch (Exception e)
            {
                Log?.Invoke("Sicherung fehlgeschlagen: " + (WorldFiles.IsDiskFull(e) ? "Die Platte ist voll." : e.Message));
            }
        }
        lock (_gate)
            if (_writer is not null && !_closing)
            {
                Enqueue(new Job("") { Work = Work });
                _epoch++;
                return;
            }
        Work();
    }

    // ---------------- Lesen ----------------

    private T? Load<T>(string path) where T : class => LoadFile(path, data => JsonSerializer.Deserialize<T>(WorldFiles.Text(data)));

    /// <summary>Liest eine Datei der Welt; unlesbar kommt sie aus der jüngsten Sicherung, in der sie es noch ist. Null: Es gibt sie nicht oder nirgends lesbar.</summary>
    /// <param name="needed">Ohne sie geht es nicht: Ist sie nirgends lesbar, bleibt sie liegen, und es wirft.</param>
    private T? LoadFile<T>(string path, Func<byte[], T?> parse, bool needed = false) where T : class
    {
        string relative = Path.GetRelativePath(Directory, path);
        try
        {
            if ((Waiting(path) ?? WorldFiles.Read(path)) is not { } data) return null;
            if (parse(data) is { } read) return read;
        }
        catch (Exception e) when (WorldFiles.IsBusy(e) || e is UnauthorizedAccessException) { throw new WorldFileBusyException(relative, e); }
        catch (Exception e) when (e is not OutOfMemoryException) { /* unlesbar */ }
        lock (_rescue) return Rescue(path, relative, parse, needed);
    }

    private T? Rescue<T>(string path, string relative, Func<byte[], T?> parse, bool needed) where T : class
    {
        try
        {
            if (WorldFiles.Read(path) is { } now && parse(now) is { } healed) return healed; // ein anderer Faden war schneller
        }
        catch (Exception e) when (e is not OutOfMemoryException) { }
        T? found = null;
        byte[] good = [];
        DateTime? from = null;
        foreach (var backup in WorldBackups.ForRescue(Directory))
        {
            try
            {
                if (WorldFiles.Read(Path.Combine(backup.Directory, relative)) is not { } data || parse(data) is not { } read) continue;
                (found, good, from) = (read, data, backup.Time);
                break;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { /* auch die nicht: die nächste */ }
        }
        if (found is null && needed)
            throw new InvalidDataException($"Die Datei {relative} ist unlesbar oder fehlt, und es gibt keine Sicherung davon. Es wurde nichts verändert.");
        bool there = File.Exists(path);
        try
        {
            // erst aufheben, dann ersetzen: Dazwischen darf das Spiel abstürzen
            if (there) WorldBackups.SetAside(Directory, relative, move: found is null);
            lock (_written) _written.Remove(path);
            if (found is not null) WorldFiles.Put(path, good);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (there) _unread[path] = true; // vor dem nächsten Schreiben noch einmal
            Log?.Invoke($"Die beschädigte Datei {relative} ließ sich nicht beiseitelegen: {e.Message}");
        }
        if (relative.EndsWith(".chunk", StringComparison.OrdinalIgnoreCase)
            && Path.GetFileNameWithoutExtension(relative).Split('.') is [var x, var y, var z]) Rescued[new ChunkPos(int.Parse(x), int.Parse(y), int.Parse(z))] = true;
        AddNote(new StorageNote { When = DateTime.UtcNow, File = relative.Replace('\\', '/'), From = from });
        Log?.Invoke(from is { } time
            ? $"Die Datei {relative} war beschädigt und kam aus der Sicherung vom {time.ToLocalTime():dd.MM.yyyy HH:mm}. Die beschädigte liegt im Ordner „{WorldFiles.Broken}“."
            : $"Die Datei {relative} war beschädigt und in keiner Sicherung lesbar. Sie liegt im Ordner „{WorldFiles.Broken}“.");
        return found;
    }

    /// <summary>
    /// Die Grunddaten. Fehlen sie, ist der Ordner leer und eine neue Welt darf hinein; liegt dort aber schon Gelände, kommen sie aus der Sicherung oder es wirft:
    /// Eine neue Welt mit anderer Startzahl machte den Rest unbrauchbar.
    /// </summary>
    private WorldInfo? LoadInfoText(out string text)
    {
        string read = "";
        WorldInfo? Parse(byte[] data)
        {
            read = WorldFiles.Text(data);
            return ParseInfo(read);
        }
        WorldInfo? info;
        if (Has(InfoPath)) info = LoadFile(InfoPath, Parse, needed: true);
        else if (!HoldsWorld(Directory)) info = null;
        else lock (_rescue) info = Rescue(InfoPath, "world.json", Parse, needed: true);
        text = read;
        return info;
    }

    /// <summary>Wirft oder gibt null, wenn das keine Grunddaten sind.</summary>
    internal static WorldInfo? ParseInfo(string text)
    {
        using var doc = JsonDocument.Parse(text);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty(nameof(WorldInfo.Seed), out _)) return null; // ohne Startzahl entstünde anderes Land
        return JsonSerializer.Deserialize<WorldInfo>(text);
    }

    /// <summary>Liegt in diesem Ordner schon Gelände oder eine Sicherung?</summary>
    public static bool HoldsWorld(string directory)
    {
        string chunks = Path.Combine(directory, "chunks");
        return System.IO.Directory.Exists(chunks) && System.IO.Directory.EnumerateFiles(chunks, "*.chunk").Any() || WorldBackups.List(directory).Count > 0;
    }

    // ---------------- Meldungen ----------------

    private static string NotesPath(string world) => Path.Combine(world, WorldFiles.Broken, "meldungen.json");

    private readonly List<StorageNote> _notes = [];

    /// <summary>Was seit dem Öffnen unlesbar war.</summary>
    public StorageNote[] Notes
    {
        get { lock (_notes) return [.. _notes]; }
    }

    private void AddNote(StorageNote note)
    {
        lock (_notes) _notes.Add(note);
        try { WriteNotes(Directory, [.. NotesOf(Directory), note]); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* steht noch im Protokoll und im Pausenmenü */ }
    }

    /// <summary>Alle Meldungen dieser Welt, die älteste zuerst.</summary>
    public static List<StorageNote> NotesOf(string world)
    {
        try { return WorldFiles.Read(NotesPath(world)) is { } data ? JsonSerializer.Deserialize<List<StorageNote>>(WorldFiles.Text(data)) ?? [] : []; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Der Spieler hat sie gelesen.</summary>
    public static void SeeNotes(string world)
    {
        var notes = NotesOf(world);
        if (notes.All(n => n.Seen)) return;
        foreach (var n in notes) n.Seen = true;
        try { WriteNotes(world, notes); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static void WriteNotes(string world, List<StorageNote> notes)
    {
        System.IO.Directory.CreateDirectory(Path.Combine(world, WorldFiles.Broken));
        WorldFiles.Put(NotesPath(world), JsonSerializer.SerializeToUtf8Bytes(notes.TakeLast(MostNotes)));
    }
}
