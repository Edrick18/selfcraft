using System.Text.Json;
using System.Text.Json.Nodes;

namespace Selfcraft.Core.Server;

/// <summary>Größe einer Welt in Bytes: der Stand selbst und was die Sicherungen dazu brauchen.</summary>
public readonly record struct WorldSize(long World, long Backups);

/// <summary>
/// Eine Welt, wie das Menü sie zeigt, und was es mit ihr tun kann, solange sie niemand offen hat. Ansehen verändert nichts.
/// </summary>
/// <param name="Info">Grunddaten; bei unlesbaren die aus der jüngsten Sicherung, null, wenn es auch dort keine gibt.</param>
/// <param name="Damaged">Die Grunddaten im Ordner sind unlesbar oder fehlen.</param>
public sealed record WorldEntry(string Directory, WorldInfo? Info, bool Damaged)
{
    public const int MaxName = 48;

    public string Folder => Path.GetFileName(Directory);
    public string Name => Info?.Name ?? Folder;

    /// <summary>Alle Welten in diesem Ordner, die zuletzt gespielte oben. Eine beschädigte fehlt nicht, sie steht als solche da.</summary>
    public static List<WorldEntry> All(string saves)
    {
        var found = new List<WorldEntry>();
        if (!System.IO.Directory.Exists(saves)) return found;
        foreach (string dir in System.IO.Directory.GetDirectories(saves))
            if (!dir.EndsWith(WorldFiles.Part, StringComparison.OrdinalIgnoreCase) && Look(dir) is { } world) found.Add(world);
        return [.. found.OrderByDescending(w => w.Info?.LastPlayed ?? DateTime.MinValue).ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Null: In diesem Ordner liegt keine Welt.</summary>
    public static WorldEntry? Look(string directory)
    {
        if (Read(directory) is { } info) return new(directory, info, false);
        if (!WorldStorage.Exists(directory) && !WorldStorage.HoldsWorld(directory)) return null;
        return new(directory, WorldBackups.ForRescue(directory).Select(b => Read(b.Directory)).FirstOrDefault(i => i is not null), true);
    }

    private static WorldInfo? Read(string directory)
    {
        try { return WorldFiles.Read(Path.Combine(directory, "world.json")) is { } data ? WorldStorage.ParseInfo(WorldFiles.Text(data)) : null; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NotSupportedException) { return null; }
    }

    /// <summary>Rechnet die Größe aus; das dauert bei großen Welten, also im Hintergrund. Was mehrere Sicherungen teilen, zählt einmal.</summary>
    public static WorldSize Measure(string directory)
    {
        var newer = WorldFiles.Of(directory);
        long world = newer.Values.Sum(f => f.Length), backups = 0;
        bool first = true;
        foreach (var backup in WorldBackups.List(directory))
        {
            var files = WorldFiles.Of(backup.Directory);
            foreach (var (relative, file) in files)
            {
                bool shared = backup.Linked && newer.TryGetValue(relative, out var other) && WorldFiles.Same(file, other) && (!first || WorldFiles.IsLand(relative));
                if (!shared) backups += file.Length;
            }
            (newer, first) = (files, false);
        }
        return new(world, backups);
    }

    /// <summary>So viel zählt der Papierkorb: jede Datei einzeln, auch wo sich mehrere denselben Platz teilen.</summary>
    public static long FullSize(string directory) => new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);

    /// <summary>Hat gerade jemand diese Welt offen, wirft es.</summary>
    public static void MustBeFree(string directory)
    {
        using var held = WorldLock.Take(directory);
    }

    /// <summary>Wirft weg, was von einer abgebrochenen Kopie übrig ist: Ihr fehlen noch die Grunddaten, das Vorbild ist unberührt.</summary>
    public static void CleanCopies(string saves)
    {
        if (!System.IO.Directory.Exists(saves)) return;
        foreach (var d in new DirectoryInfo(saves).EnumerateDirectories("*" + WorldFiles.Part))
            try
            {
                if (!WorldStorage.Exists(d.FullName) && DateTime.UtcNow - d.LastWriteTimeUtc > TimeSpan.FromHours(1)) d.Delete(true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Ein neuer Name; der Ordner bleibt, wie er heißt.</summary>
    public static void Rename(string directory, string name)
    {
        name = name.Trim();
        if (name.Length is 0 or > MaxName) throw new ArgumentException($"Der Name braucht 1 bis {MaxName} Zeichen.");
        using var held = WorldLock.Take(directory);
        WorldBackups.FinishRestore(directory);
        _ = new WorldStorage(directory).LoadInfo(); // holt unlesbare Grunddaten zuerst aus der Sicherung
        Change(Path.Combine(directory, "world.json"), Path.Combine(directory, "world.json"), info => info[nameof(WorldInfo.Name)] = name);
    }

    /// <summary>
    /// Schreibt eine Welt ab, ohne ihre Sicherungen. Die Kopie heißt anders und hat einen eigenen Tag der Erschaffung: Daran hängt die Karte jedes Spielers
    /// (<see cref="WorldInfo.MapKey"/>). Bis die letzte Datei da ist, trägt der Ordner einen Namen, den das Menü nicht zeigt.
    /// </summary>
    public static WorldInfo Copy(string directory, string target, string name)
    {
        if (System.IO.Directory.Exists(target)) throw new IOException("Den Ordner für die Kopie gibt es schon.");
        using var held = WorldLock.Take(directory);
        WorldBackups.FinishRestore(directory);
        _ = new WorldStorage(directory).LoadInfo();
        var files = WorldFiles.Of(directory);
        long need = files.Values.Sum(f => f.Length);
        if (WorldFiles.FreeSpace(target) < need + WorldBackups.LeastFree) throw new IOException("Auf der Platte ist zu wenig Platz frei.");
        string part = target + WorldFiles.Part;
        if (System.IO.Directory.Exists(part)) System.IO.Directory.Delete(part, true);
        try
        {
            System.IO.Directory.CreateDirectory(part);
            foreach (var (relative, file) in files)
            {
                string to = Path.Combine(part, relative);
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                if (relative != "world.json" && relative != WorldFiles.Lineage) WorldFiles.Copy(file.FullName, to);
            }
            Change(Path.Combine(directory, "world.json"), Path.Combine(part, "world.json"), info =>
            {
                info[nameof(WorldInfo.Name)] = name;
                info[nameof(WorldInfo.Created)] = DateTime.UtcNow;
            });
            WorldFiles.StepForTest?.Invoke(target);
            System.IO.Directory.Move(part, target);
        }
        catch
        {
            try { System.IO.Directory.Delete(part, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
        return Read(target) ?? throw new InvalidDataException("Die Kopie ist nicht lesbar.");
    }

    /// <summary>Nur diese Angaben ändern; was die Datei sonst enthält, auch Unbekanntes aus einer neueren Fassung, bleibt.</summary>
    private static void Change(string from, string to, Action<JsonObject> change)
    {
        var info = JsonNode.Parse(WorldFiles.Text(WorldFiles.Read(from) ?? throw new FileNotFoundException(from)))!.AsObject();
        change(info);
        WorldFiles.Put(to, JsonSerializer.SerializeToUtf8Bytes(info, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Steht dort ein Name noch einmal, bekommt der neue eine Nummer: „Seehof“, „Seehof 2“.</summary>
    public static string FreeName(string wish, IEnumerable<string> taken)
    {
        var names = taken.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; ; i++)
        {
            string tail = i == 1 ? "" : $" {i}";
            string name = wish[..System.Math.Min(wish.Length, MaxName - tail.Length)].TrimEnd() + tail;
            if (!names.Contains(name)) return name;
        }
    }

    /// <summary>„3,4 MB“</summary>
    public static string SizeText(long bytes) => bytes switch
    {
        < 1 << 20 => $"{System.Math.Max(1, bytes >> 10)} KB",
        < 100L << 20 => $"{bytes / 1048576.0:0.0} MB",
        < 1L << 30 => $"{bytes >> 20} MB",
        _ => $"{bytes / 1073741824.0:0.0} GB",
    };
}
