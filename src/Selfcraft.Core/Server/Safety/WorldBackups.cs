using System.Globalization;
using System.Text.Json;

namespace Selfcraft.Core.Server;

/// <summary>Warum es eine Sicherung gibt. Steht als Zahl in ihrer Datei: nur hinten ergänzen.</summary>
public enum BackupReason : byte { Opened, Running, BeforeRestore, Asked }

/// <summary>Eine Sicherung: ihr Ordner und wann und warum sie entstand.</summary>
public sealed record WorldBackup(string Directory, DateTime Time, BackupReason Reason, int Files, bool Linked)
{
    public string Name => Path.GetFileName(Directory);
}

/// <summary>
/// Sicherungen einer Welt, in ihrem Ordner unter <c>backups</c>, je Stand ein Ordner, der aussieht wie die Welt. Gelände, das sich seit der letzten nicht
/// geändert hat, liegt nur einmal auf der Platte (<see cref="WorldFiles.Link"/>); alles andere sind eigene Dateien.
///
/// <para><b>Nie halb:</b> Eine Sicherung entsteht unter einem Namen mit <c>.teil</c> und bekommt ihren richtigen erst, wenn alles auf der Platte ist.
/// Wiederherstellen schreibt zuerst auf, was es vorhat; bricht es ab, macht der nächste Zugriff auf die Welt es zu Ende (<see cref="FinishRestore"/>).</para>
/// </summary>
public static class WorldBackups
{
    public const int DefaultCount = 10, MinCount = 2, MaxCount = 100;
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(30);

    /// <summary>So viel muss auf der Platte frei bleiben: Der Spielstand selbst geht vor.</summary>
    public const long LeastFree = 256L << 20;

    /// <summary>So lange bleibt der Stand von vor einem Wiederherstellen sicher liegen, auch wenn neue dazukommen.</summary>
    private static readonly TimeSpan KeepReplaced = TimeSpan.FromDays(14);

    private const string Stand = "stand.json";

    private sealed class StandData
    {
        public DateTime Time { get; set; }
        public BackupReason Reason { get; set; }
        public int Files { get; set; }
        public bool Linked { get; set; }
    }

    private sealed class JournalData
    {
        public string From { get; set; } = "";
        public DateTime FromTime { get; set; }
        public DateTime At { get; set; }
    }

    /// <summary>Einmal wiederhergestellt: Alles, was zwischen beiden Zeiten gesichert wurde, gehört nicht zur Vorgeschichte des heutigen Stands.</summary>
    private sealed class Return
    {
        public DateTime From { get; set; }
        public DateTime At { get; set; }
    }

    // ---------------- Nachsehen ----------------

    /// <summary>Alle fertigen Sicherungen, die jüngste zuerst.</summary>
    public static List<WorldBackup> List(string world)
    {
        var found = new List<WorldBackup>();
        var folder = new DirectoryInfo(Path.Combine(world, WorldFiles.Backups));
        if (!folder.Exists) return found;
        foreach (var d in folder.EnumerateDirectories())
        {
            if (d.Name.EndsWith(WorldFiles.Part, StringComparison.OrdinalIgnoreCase)) continue;
            StandData? data = null;
            try
            {
                if (WorldFiles.Read(Path.Combine(d.FullName, Stand)) is { } bytes) data = JsonSerializer.Deserialize<StandData>(WorldFiles.Text(bytes));
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
            // ohne lesbare Angaben hilft sie immer noch, einzelne Dateien zu retten
            if (data is null && !File.Exists(Path.Combine(d.FullName, "world.json"))) continue;
            data ??= new StandData { Time = d.CreationTimeUtc, Files = -1, Linked = true };
            found.Add(new WorldBackup(d.FullName, DateTime.SpecifyKind(data.Time, DateTimeKind.Utc), data.Reason, data.Files, data.Linked));
        }
        found.Sort((a, b) => b.Time.CompareTo(a.Time));
        return found;
    }

    /// <summary>
    /// Wo nach einer lesbaren Fassung zu suchen ist, die beste zuerst: die Vorgeschichte des heutigen Stands, dann der Rest. Wer auf einen alten Stand
    /// zurückging, soll keine Kisten aus der verworfenen Zeit bekommen, solange es passende gibt.
    /// </summary>
    internal static List<WorldBackup> ForRescue(string world)
    {
        var all = List(world);
        var returns = Returns(world);
        bool Discarded(WorldBackup b) => returns.Any(r => b.Time > r.From && b.Time <= r.At);
        return [.. all.Where(b => !Discarded(b)), .. all.Where(Discarded)];
    }

    private static List<Return> Returns(string world)
    {
        try
        {
            return WorldFiles.Read(Path.Combine(world, WorldFiles.Lineage)) is { } data ? JsonSerializer.Deserialize<List<Return>>(WorldFiles.Text(data)) ?? [] : [];
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return []; }
    }

    // ---------------- Anlegen ----------------

    /// <summary>
    /// Sichert den Stand, wie er auf der Platte liegt. Solange das läuft, darf niemand hineinschreiben (<see cref="WorldStorage.Backup"/> sorgt dafür).
    /// Was seit der letzten Sicherung neu ist, wird dabei gelesen: Eine kaputte Datei kommt nicht hinein, an ihrer Stelle steht die letzte gute.
    /// </summary>
    /// <param name="keepBroken">Unlesbares unter <c>defekt</c> aufheben, weil die Datei im Stand gleich ersetzt wird.</param>
    /// <returns>Null, wenn <paramref name="cancel"/> abgebrochen hat.</returns>
    public static WorldBackup? Create(string world, BackupReason reason, bool keepBroken = false, Func<bool>? cancel = null)
    {
        string folder = Path.Combine(world, WorldFiles.Backups);
        Directory.CreateDirectory(folder);
        if (WorldFiles.FreeSpace(folder) < LeastFree) throw new IOException("Auf der Platte ist zu wenig Platz frei.");
        var time = DateTime.UtcNow;
        string name = time.ToLocalTime().ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture), unique = name;
        for (int i = 2; Directory.Exists(Path.Combine(folder, unique)); i++) unique = $"{name}_{i}";
        string final = Path.Combine(folder, unique), part = final + WorldFiles.Part;
        if (Directory.Exists(part)) Directory.Delete(part, true);

        var last = ForRescue(world).FirstOrDefault();
        var before = last is null ? [] : WorldFiles.Of(last.Directory);
        try
        {
            Directory.CreateDirectory(part);
            int count = 0, looked = 0;
            bool linked = true;
            foreach (var (relative, file) in WorldFiles.Of(world))
            {
                if (cancel?.Invoke() == true)
                {
                    Directory.Delete(part, true);
                    return null;
                }
                if (++looked % 256 == 0) Thread.Sleep(1); // die Platte gehört zuerst dem Spiel
                string from = file.FullName, to = Path.Combine(part, relative);
                // Manche Platten merken sich Zeiten nur auf zwei Sekunden: Was kurz vor der letzten Sicherung entstand, kann seither schon ein anderes sein
                bool same = before.TryGetValue(relative, out var old) && WorldFiles.Same(file, old) && last!.Time - file.LastWriteTimeUtc > TimeSpan.FromSeconds(3);
                if (!same && Unreadable(relative, from))
                {
                    if (keepBroken) SetAside(world, relative, move: false);
                    if (old is null) continue;
                    (from, same) = (old.FullName, true);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                if (WorldFiles.IsLand(relative)) linked &= WorldFiles.LinkOrCopy(from, to);
                else if (same) linked &= WorldFiles.LinkOrCopy(old!.FullName, to); // gehört nur den Sicherungen
                else WorldFiles.Copy(from, to);
                count++;
            }
            WorldFiles.Put(Path.Combine(part, Stand), JsonSerializer.SerializeToUtf8Bytes(new StandData { Time = time, Reason = reason, Files = count, Linked = linked }));
            Rename(part, final);
            return new WorldBackup(final, time, reason, count, linked);
        }
        catch
        {
            try { Directory.Delete(part, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* räumt Clean später weg */ }
            throw;
        }
    }

    private static bool Unreadable(string relative, string path)
    {
        try { return WorldFiles.Read(path) is not { } data || WorldFiles.Fault(relative, data) is not null; }
        catch (IOException e) when (!WorldFiles.IsBusy(e)) { return true; } // die Platte gibt sie nicht mehr her
    }

    /// <summary>Einen Ordner umbenennen; Virenwächter und Suchdienst haben frische Dateien darin gern noch offen.</summary>
    private static void Rename(string from, string to)
    {
        WorldFiles.StepForTest?.Invoke(to);
        for (int i = 1; ; i++)
        {
            try
            {
                Directory.Move(from, to);
                return;
            }
            catch (Exception e) when (i < 10 && (e is IOException or UnauthorizedAccessException) && Directory.Exists(from)) { Thread.Sleep(50 * i); }
        }
    }

    /// <summary>Wirft weg, was von einer abgebrochenen Sicherung übrig ist.</summary>
    public static void Clean(string world)
    {
        var folder = new DirectoryInfo(Path.Combine(world, WorldFiles.Backups));
        if (!folder.Exists) return;
        foreach (var d in folder.EnumerateDirectories("*" + WorldFiles.Part))
            try { d.Delete(true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // ---------------- Ausdünnen ----------------

    /// <summary>
    /// Behält höchstens <paramref name="count"/>. Weg kommt immer der Stand, der am wenigsten fehlt: dessen Nachbarn, gemessen an seinem Alter, am dichtesten
    /// beieinander liegen. So bleiben von heute mehrere, von letzter Woche einer und der älteste.
    /// </summary>
    public static void Prune(string world, int count, params string[] keep)
    {
        count = System.Math.Clamp(count, MinCount, MaxCount);
        var all = List(world);
        while (all.Count > count)
        {
            if (Needless(all, DateTime.UtcNow, keep) is not { } gone) return;
            all.Remove(gone);
            Remove(gone);
        }
    }

    /// <summary>Die entbehrlichste, die nicht unter <paramref name="keep"/> steht; null: Alle sollen bleiben.</summary>
    public static WorldBackup? Needless(List<WorldBackup> all, DateTime now, IReadOnlyCollection<string> keep)
    {
        WorldBackup? best = null;
        double least = double.PositiveInfinity;
        for (int i = 1; i < all.Count; i++) // die jüngste nie
        {
            var b = all[i];
            if (keep.Contains(b.Directory) || b.Reason == BackupReason.BeforeRestore && now - b.Time < KeepReplaced) continue;
            double age = System.Math.Max(1, (now - b.Time).TotalSeconds);
            // die älteste hat nur einen Nachbarn: Sie geht erst, wenn sonst keine mehr zu nehmen ist
            double gap = i == all.Count - 1 ? 1e9 : (all[i - 1].Time - all[i + 1].Time).TotalSeconds / age;
            if (gap >= least) continue;
            (best, least) = (b, gap);
        }
        return best;
    }

    /// <summary>Erst umbenennen, dann löschen: Bricht es ab, bleibt keine halbe Sicherung stehen, die wie eine ganze aussieht.</summary>
    private static void Remove(WorldBackup b)
    {
        string part = b.Directory + WorldFiles.Part;
        try
        {
            Rename(b.Directory, part);
            Directory.Delete(part, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* beim nächsten Mal */ }
    }

    // ---------------- Wiederherstellen ----------------

    /// <summary>
    /// Bringt die Welt auf einen gesicherten Stand. Der jetzige wird zuvor selbst gesichert; misslingt das, bleibt alles, wie es ist.
    /// </summary>
    /// <returns>Die Sicherung des Stands, der eben ersetzt wurde.</returns>
    public static WorldBackup Restore(string world, WorldBackup backup, int count = DefaultCount)
    {
        using var held = WorldLock.Take(world);
        var files = WorldFiles.Of(backup.Directory);
        files.Remove(Stand);
        if (!files.TryGetValue("world.json", out var info) || Unreadable("world.json", info.FullName)) throw new InvalidDataException("Diese Sicherung ist beschädigt: Ihr fehlen die Grunddaten der Welt.");
        if (backup.Files >= 0 && files.Count < backup.Files) throw new InvalidDataException("Diese Sicherung ist nicht mehr vollständig.");
        var before = Create(world, BackupReason.BeforeRestore, keepBroken: true)!;
        WorldFiles.Put(Path.Combine(world, WorldFiles.Journal),
            JsonSerializer.SerializeToUtf8Bytes(new JournalData { From = backup.Name, FromTime = backup.Time, At = before.Time }));
        FinishRestore(world);
        Prune(world, count, before.Directory, backup.Directory);
        return before;
    }

    public static bool IsRestoring(string world) => File.Exists(Path.Combine(world, WorldFiles.Journal));

    /// <summary>
    /// Führt ein Wiederherstellen aus oder zu Ende. Jeder Schritt darf doppelt kommen: Die Sicherung bleibt, wie sie ist, und das Vorhaben verschwindet erst,
    /// wenn alles steht. Wer die Welt öffnet oder verwaltet, ruft das zuerst auf und hält dabei <see cref="WorldLock"/>.
    /// </summary>
    public static void FinishRestore(string world)
    {
        string plan = Path.Combine(world, WorldFiles.Journal);
        if (WorldFiles.Read(plan) is not { } data) return;
        var journal = JsonSerializer.Deserialize<JournalData>(WorldFiles.Text(data)) ?? throw new InvalidDataException("Das Wiederherstellen brach ab und lässt sich nicht fortsetzen.");
        string from = Path.Combine(world, WorldFiles.Backups, journal.From);
        if (journal.From.Length == 0 || !Directory.Exists(from)) throw new InvalidDataException("Das Wiederherstellen brach ab, und die Sicherung dafür ist nicht mehr da.");
        var files = WorldFiles.Of(from);
        files.Remove(Stand);
        foreach (var (relative, file) in files)
        {
            string to = Path.Combine(world, relative), temp = to + WorldFiles.Temp;
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Delete(temp);
            if (WorldFiles.IsLand(relative)) WorldFiles.LinkOrCopy(file.FullName, temp);
            else WorldFiles.Copy(file.FullName, temp);
            WorldFiles.Replace(temp, to);
        }
        foreach (var (relative, file) in WorldFiles.Of(world))
            if (!files.ContainsKey(relative) && !relative.Equals(WorldFiles.Lineage, StringComparison.OrdinalIgnoreCase))
            {
                WorldFiles.StepForTest?.Invoke(file.FullName);
                file.Delete(); // steht in der Sicherung von eben
            }
        var returns = files.ContainsKey(WorldFiles.Lineage) ? Returns(from) : [];
        returns.Add(new Return { From = journal.FromTime, At = journal.At });
        WorldFiles.Put(Path.Combine(world, WorldFiles.Lineage), JsonSerializer.SerializeToUtf8Bytes(returns));
        File.Delete(plan);
    }

    // ---------------- Beiseitelegen ----------------

    /// <summary>
    /// Hebt eine unlesbare Datei unter <c>defekt</c> auf. Mit <paramref name="move"/> verschwindet sie dabei aus dem Stand, sonst bekommt sie dort nur einen
    /// zweiten Namen: Bricht das Spiel zwischendurch ab, steht sie noch an ihrem Platz und wird beim nächsten Mal wieder bemerkt.
    /// </summary>
    internal static void SetAside(string world, string relative, bool move)
    {
        string folder = Path.Combine(world, WorldFiles.Broken);
        Directory.CreateDirectory(folder);
        string name = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + "_" + relative.Replace('\\', '_').Replace('/', '_');
        string to = Path.Combine(folder, name);
        for (int i = 2; File.Exists(to); i++) to = Path.Combine(folder, $"{i}_{name}");
        string from = Path.Combine(world, relative);
        if (move)
        {
            WorldFiles.StepForTest?.Invoke(to);
            File.Move(from, to);
        }
        else WorldFiles.LinkOrCopy(from, to);
    }
}
