using Selfcraft.Core.Client;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Eine Vorlage im Ordner. <paramref name="Size"/> fehlt, wenn die Datei keine lesbare Vorlage ist.</summary>
public sealed record TemplateFile(string Name, (int X, int Y, int Z)? Size, DateTime Saved);

/// <summary>
/// Der Ordner mit den Vorlagen eines Spielers. Er liegt neben den Spielständen und gilt für alle Welten und Server. Jede Datei wird beim Laden ganz geprüft;
/// was nicht geht, steht als Satz für den Spieler in der Ausnahme (<see cref="InvalidDataException"/>).
/// </summary>
public sealed class TemplateStore(string directory)
{
    public const string Ending = ".scbau";

    public const string BadName = "Ein Name hat höchstens 40 Zeichen: Buchstaben, Ziffern, Leerzeichen, - und _.";

    public string Directory => directory;

    private string PathOf(string name) => Path.Combine(directory, (BuildRules.CleanName(name) ?? throw new InvalidDataException(BadName)) + Ending);

    /// <summary>Alle Vorlagen nach Namen. Dateien mit unmöglichem Namen stehen nicht dabei: Sie ließen sich auch nicht laden.</summary>
    public List<TemplateFile> List()
    {
        if (!System.IO.Directory.Exists(directory)) return [];
        var all = new List<TemplateFile>();
        Span<byte> head = stackalloc byte[32];
        foreach (string path in System.IO.Directory.EnumerateFiles(directory, "*" + Ending))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (BuildRules.CleanName(name) != name) continue;
            try
            {
                using var f = File.OpenRead(path);
                int n = f.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
                all.Add(new TemplateFile(name, f.Length > Cutout.MaxPacked ? null : Cutout.SizeOf(head[..n]), File.GetLastWriteTime(path)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { all.Add(new TemplateFile(name, null, default)); }
        }
        return [.. all.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public bool Has(string name) => BuildRules.CleanName(name) is not null && File.Exists(PathOf(name));

    /// <summary>Erst daneben schreiben, dann tauschen: Bricht das Spiel dabei ab, bleibt die alte Vorlage ganz.</summary>
    public void Save(string name, byte[] data) => Try(() =>
    {
        string path = PathOf(name), fresh = path + ".neu";
        System.IO.Directory.CreateDirectory(directory);
        File.WriteAllBytes(fresh, data);
        File.Move(fresh, path, overwrite: true);
    }, "Die Vorlage ließ sich nicht speichern.");

    /// <summary>Der geprüfte Inhalt der Datei.</summary>
    public byte[] Load(string name)
    {
        byte[] data = [];
        string path = PathOf(name);
        if (!File.Exists(path)) throw new InvalidDataException($"Eine Vorlage „{name}“ gibt es nicht.");
        Try(() => data = new FileInfo(path).Length <= Cutout.MaxPacked ? File.ReadAllBytes(path) : throw new InvalidDataException("Die Vorlage ist zu groß."), "Die Vorlage ließ sich nicht lesen.");
        Cutout.FromBytes(data);
        return data;
    }

    public void Delete(string name)
    {
        if (!Has(name)) throw new InvalidDataException($"Eine Vorlage „{name}“ gibt es nicht.");
        Try(() => File.Delete(PathOf(name)), "Die Vorlage ließ sich nicht löschen.");
    }

    private static void Try(Action act, string failed)
    {
        try { act(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new InvalidDataException(failed, e); }
    }
}

/// <summary>
/// Speichern, laden, löschen und auflisten, gleich ob aus dem Fenster oder als Befehl. Gespeichert wird die Zwischenablage; kommt sie gerade erst vom
/// Server, wartet das Speichern auf sie. Geladen und geprüft wird im Hintergrund.
/// </summary>
public sealed class TemplateDesk(GameClient client, TemplateStore store)
{
    private string? _saving;
    private Task<(string Name, byte[] Data)>? _loading;
    private int _not; // die Zwischenablage mit dieser Nummer ist noch die alte
    private long _until;

    /// <summary>So lange (Millisekunden) wartet das Speichern auf die Kopie vom Server.</summary>
    private const int Patience = 30_000;

    public TemplateStore Store => store;

    public bool Busy => _saving is not null || _loading is not null;

    /// <summary>Ein Auftrag; gibt zurück, was dem Spieler zu sagen ist, oder null, wenn es später kommt (<see cref="Poll"/>).</summary>
    public string? Do(TemplateAct act, string name)
    {
        try
        {
            switch (act)
            {
                case TemplateAct.Save:
                    if (client.Build.Stamp == 0) return "Die Zwischenablage ist leer. Kopiere erst etwas.";
                    _saving = BuildRules.CleanName(name) ?? throw new InvalidDataException(TemplateStore.BadName);
                    (_not, _until) = (0, Environment.TickCount64 + Patience);
                    return Poll();
                case TemplateAct.Load:
                    if (_loading is not null) return "Es wird gerade eine Vorlage geladen.";
                    _loading = Task.Run(() => (name, store.Load(name)));
                    return null;
                case TemplateAct.Delete:
                    store.Delete(name);
                    return $"Vorlage „{name}“ gelöscht.";
                default:
                    var all = store.List();
                    return all.Count == 0 ? "Noch keine Vorlagen." : "Vorlagen: " + string.Join(", ", all.Select(t => t.Name));
            }
        }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>Die Auswahl kopieren und gleich speichern.</summary>
    public string? SaveSelection(string name)
    {
        if (BuildRules.CleanName(name) is not { } clean) return TemplateStore.BadName;
        if (client.Build.Box is null) return "Wähle erst einen Bereich aus.";
        client.SendContent(new BuildMsg(BuildAct.Copy));
        (_saving, _not) = (clean, client.Build.Stamp);
        _until = Environment.TickCount64 + Patience;
        return null;
    }

    /// <summary>In jedem Bild: Ist etwas fertig geworden? Dann der Satz dazu.</summary>
    public string? Poll()
    {
        if (_loading is { IsCompleted: true } done)
        {
            _loading = null;
            if (done.Exception?.InnerException is { } e) return e is InvalidDataException ? e.Message : "Die Vorlage ließ sich nicht lesen.";
            client.UploadTemplate(done.Result.Data);
            return $"Vorlage „{done.Result.Name}“ geladen.";
        }
        if (_saving is null) return null;
        if (client.Build.Stamp == _not || client.ClipBytes is not { } bytes)
        {
            if (Environment.TickCount64 < _until) return null;
            _saving = null;
            return "Die Vorlage ließ sich nicht speichern.";
        }
        string name = _saving;
        _saving = null;
        try { store.Save(name, bytes); }
        catch (InvalidDataException e) { return e.Message; }
        return $"Vorlage „{name}“ gespeichert.";
    }
}
