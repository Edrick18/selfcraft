using System.Runtime.InteropServices;
using System.Text.Json;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Dateien einer Welt: schreiben, verknüpfen, prüfen. Eine Datei im Spielstand wird nie an Ort und Stelle verändert, sondern immer als Ganzes durch eine neue
/// ersetzt (<see cref="Put"/>). Deshalb darf eine Sicherung unveränderte Dateien als harten Link mitbenutzen: Wird die Datei im Spielstand ersetzt, behält die
/// Sicherung die alte.
/// </summary>
public static class WorldFiles
{
    /// <summary>Ordner und Dateien einer Welt, die nicht zum Stand selbst gehören.</summary>
    public const string Backups = "backups", Broken = "defekt", Lock = "offen.lock", Journal = "wiederherstellen.json", Lineage = "hergestellt.json";

    /// <summary>Daran erkennt man Angefangenes: Wer es findet, darf es wegwerfen.</summary>
    public const string Part = ".teil", Temp = ".tmp";

    /// <summary>Für Tests: läuft vor jedem Schritt auf der Platte und wirft, wenn dort der Strom ausfällt oder die Platte voll ist.</summary>
    public static Action<string>? StepForTest { get; set; }

    private const int Tries = 6;
    private const int SharingViolation = unchecked((int)0x80070020), LockViolation = unchecked((int)0x80070021);
    private const int DiskFull = unchecked((int)0x80070070), HandleDiskFull = unchecked((int)0x80070027);

    public static bool IsDiskFull(Exception e) => e.HResult is DiskFull or HandleDiskFull;

    /// <summary>Ein anderes Programm hält die Datei gerade fest; sie ist nicht kaputt.</summary>
    public static bool IsBusy(Exception e) => e.HResult is SharingViolation or LockViolation;

    /// <summary>Alle Dateien des Stands, ohne Sicherungen, Beiseitegelegtes und Hilfsdateien; der Pfad ist der im Weltordner.</summary>
    public static Dictionary<string, FileInfo> Of(string world)
    {
        var found = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
        var top = new DirectoryInfo(world);
        if (!top.Exists) return found;
        void Add(FileInfo f)
        {
            if (!f.Name.EndsWith(Temp, StringComparison.OrdinalIgnoreCase)) found[Path.GetRelativePath(world, f.FullName)] = f;
        }
        foreach (var f in top.EnumerateFiles())
            if (!f.Name.Equals(Lock, StringComparison.OrdinalIgnoreCase) && !f.Name.Equals(Journal, StringComparison.OrdinalIgnoreCase)) Add(f);
        foreach (var d in top.EnumerateDirectories())
            if (!d.Name.Equals(Backups, StringComparison.OrdinalIgnoreCase) && !d.Name.Equals(Broken, StringComparison.OrdinalIgnoreCase))
                foreach (var f in d.EnumerateFiles("*", SearchOption.AllDirectories)) Add(f);
        return found;
    }

    /// <summary>Gelände und Fernland: viele Dateien, die selten wechseln. Sie werden verknüpft, alles andere wird kopiert.</summary>
    public static bool IsLand(string relative) => relative.EndsWith(".chunk", StringComparison.OrdinalIgnoreCase) || relative.EndsWith(".far", StringComparison.OrdinalIgnoreCase)
        || Content.PictureFile.Is(relative); // Bilder ändern sich nie

    public static bool Same(FileInfo a, FileInfo b) => a.Length == b.Length && a.LastWriteTimeUtc == b.LastWriteTimeUtc;

    // ---------------- Schreiben ----------------

    /// <summary>
    /// Ersetzt eine Datei: erst eine Hilfsdatei ganz auf die Platte, dann umbenennen. Ob das Spiel abstürzt, der Strom ausfällt oder die Platte voll ist:
    /// Danach steht dort die alte oder die neue Datei, nie eine halbe.
    /// </summary>
    public static void Put(string path, byte[] data)
    {
        string temp = path + Temp;
        try
        {
            StepForTest?.Invoke(temp);
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            {
                file.Write(data);
                file.Flush(flushToDisk: true);
            }
            Replace(temp, path);
        }
        catch
        {
            Discard(temp); // sonst nähme sie auf einer vollen Platte Platz weg
            throw;
        }
    }

    /// <summary>Umbenennen, über eine vorhandene Datei hinweg. Virenwächter halten frisch Geschriebenes gern kurz fest: dann noch einmal.</summary>
    public static void Replace(string from, string to)
    {
        StepForTest?.Invoke(to);
        for (int i = 1; ; i++)
        {
            try
            {
                File.Move(from, to, overwrite: true);
                return;
            }
            catch (Exception e) when (i < Tries && File.Exists(from) && (e is UnauthorizedAccessException || IsBusy(e))) { Thread.Sleep(20 * i); }
        }
    }

    /// <summary>Liest eine Datei, die ein anderer gerade ersetzen darf; hält sie jemand fest, wartet es ein wenig. Null: Es gibt sie nicht.</summary>
    public static byte[]? Read(string path)
    {
        for (int i = 1; ; i++)
        {
            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
                var data = new byte[file.Length];
                file.ReadExactly(data);
                return data;
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
            catch (Exception e) when (i < Tries && (e is UnauthorizedAccessException || IsBusy(e))) { Thread.Sleep(40 * i); }
        }
    }

    /// <summary>Freier Platz auf dem Laufwerk; wo es keine Auskunft gibt (Netzlaufwerk), gilt er als reichlich.</summary>
    public static long FreeSpace(string path)
    {
        try { return new DriveInfo(Path.GetFullPath(path)).AvailableFreeSpace; }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { return long.MaxValue; }
    }

    public static void Discard(string path)
    {
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* bleibt liegen und wird beim nächsten Schreiben ersetzt */ }
    }

    // ---------------- Verknüpfen und Kopieren ----------------

    /// <summary>Ein zweiter Name für dieselbe Datei. Falsch, wo das nicht geht (FAT, exFAT, Netzlaufwerk).</summary>
    public static bool Link(string from, string to)
    {
        StepForTest?.Invoke(to);
        if (NoLinksForTest) return false;
        return OperatingSystem.IsWindows() ? CreateHardLinkW(Long(to), Long(from), 0) : link(from, to) == 0;
    }

    public static bool NoLinksForTest { get; set; }

    /// <summary>Kopie samt Zeitstempel, ganz auf der Platte.</summary>
    public static void Copy(string from, string to)
    {
        StepForTest?.Invoke(to);
        File.Copy(from, to, overwrite: true);
        using var file = new FileStream(to, FileMode.Open, FileAccess.Write, FileShare.Read, 1);
        file.Flush(flushToDisk: true);
    }

    /// <summary>Verknüpfen und nur, wo das nicht geht, kopieren. Wahr: verknüpft.</summary>
    public static bool LinkOrCopy(string from, string to)
    {
        if (Link(from, to)) return true;
        Copy(from, to);
        return false;
    }

    /// <summary>Die Funktionen von Windows kennen lange Pfade nur mit diesem Vorsatz.</summary>
    private static string Long(string path) => path.Length < 240 || path.StartsWith(@"\\", StringComparison.Ordinal) ? path : @"\\?\" + Path.GetFullPath(path);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string name, string existing, nint security);

    [DllImport("libc", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern int link(string existing, string name);

    // ---------------- Prüfen ----------------

    /// <summary>Lässt sich diese Datei der Welt lesen? Null: ja, sonst warum nicht.</summary>
    public static string? Fault(string relative, byte[] data)
    {
        try
        {
            if (relative.EndsWith(".chunk", StringComparison.OrdinalIgnoreCase)) ReadChunk(default, data);
            else if (relative.EndsWith(".far", StringComparison.OrdinalIgnoreCase)) new FarBuilt().Load(0, 0, data);
            else if (Content.PictureFile.Is(relative)) Content.PictureFile.Unpack(data);
            else if (relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                using var doc = JsonDocument.Parse(Text(data));
                if (doc.RootElement.ValueKind == JsonValueKind.Null) return "leer";
            }
            return null;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return e.Message; }
    }

    /// <summary>Ein Chunk aus einer Datei. Was über das Netz kommt, ist geprüft; hier muss auch die Länge stimmen.</summary>
    public static Chunk ReadChunk(ChunkPos pos, byte[] data)
    {
        var chunk = Chunk.Deserialize(pos, data);
        if (chunk.IsUniform && data.Length != 3) throw new InvalidDataException("Chunk-Daten zu lang");
        return chunk;
    }

    /// <summary>Der Text einer Datei, auch wenn ein Schreibprogramm ihr eine Kennung (BOM) vorangestellt hat.</summary>
    public static string Text(byte[] data)
    {
        using var reader = new StreamReader(new MemoryStream(data));
        return reader.ReadToEnd();
    }

    /// <summary>Was in einer Datei des Stands steht, in Worten.</summary>
    public static string What(string relative)
    {
        string name = Path.GetFileName(relative).ToLowerInvariant();
        if (name.EndsWith(".chunk", StringComparison.Ordinal)) return "ein Stück Land";
        if (name.EndsWith(".far", StringComparison.Ordinal)) return "Bauten in der Ferne";
        if (Path.GetDirectoryName(relative) is "players") return "ein Spieler";
        if (Content.PictureFile.Is(name)) return "ein Bild";
        return name switch
        {
            "world.json" => "Name, Startzahl und Regeln der Welt",
            "containers.json" => "Inhalt von Kisten und Öfen",
            "items.json" => "liegende Gegenstände",
            "animals.json" => "Tiere, Karren und Boote",
            "armor.json" => "Rüstungen",
            "guns.json" => "Schusswaffen",
            "farmland.json" => "Äcker",
            "berrybushes.json" => "Beerensträucher",
            "storage.json" => "Einstellungen der Lager",
            "smithing.json" => "Schmiedestücke",
            "workpieces.json" => "Werkstücke am Boden",
            "blocktimers.json" => "Fackeln und Feuer",
            "wires.json" => "Stromleitungen",
            "orders.json" => "Aufträge im Lager",
            "pumpkins.json" => "Kürbisse",
            "rooms.json" => "Wärme der Räume",
            "gantries.json" => "Portalkräne",
            "drills.json" => "Kernbohrer",
            "fish_stock.json" => "Fischbestand",
            "mycelia.json" => "Pilze",
            _ => "Zustand der Welt",
        };
    }
}
