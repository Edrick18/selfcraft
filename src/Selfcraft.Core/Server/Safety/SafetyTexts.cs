using Selfcraft.Core.Language;

namespace Selfcraft.Core.Server;

/// <summary>Was das Menü über beschädigte Dateien und Sicherungen sagt, schon in der Sprache des Spielers.</summary>
public static class SafetyTexts
{
    private const int MostLines = 3;

    public static string Reason(BackupReason reason) => reason switch
    {
        BackupReason.Opened => "beim Öffnen der Welt",
        BackupReason.Running => "während des Spiels",
        BackupReason.BeforeRestore => "vor dem Wiederherstellen",
        _ => "auf Wunsch",
    };

    public static string Time(DateTime utc) => utc.ToLocalTime().ToString(Lang.Current == GameLanguage.English ? "yyyy-MM-dd HH:mm" : "dd.MM.yyyy HH:mm");

    public static string Day(DateTime utc) => utc.ToLocalTime().ToString(Lang.Current == GameLanguage.English ? "yyyy-MM-dd" : "dd.MM.yyyy");

    /// <summary>Leer, wenn es nichts zu melden gibt. Gleichartiges steht in einer Zeile: Bei einem Plattenfehler sind es schnell hundert Chunks.</summary>
    public static string Of(IReadOnlyCollection<StorageNote> notes)
    {
        if (notes.Count == 0) return "";
        var lines = new List<string> { Lang.Say("Beschädigte Dateien dieser Welt:") };
        var groups = notes.GroupBy(n => (What: WorldFiles.What(n.File), From: n.From is { } from ? Time(from) : null)).ToList();
        foreach (var group in groups.Take(MostLines))
        {
            string name = Lang.Say(group.Key.What), what = char.ToUpper(name[0]) + name[1..] + (group.Count() > 1 ? $" ({group.Count()}×)" : "");
            lines.Add(group.Key.From is { } time
                ? Lang.Say($"{what}: aus der Sicherung vom {time} geholt.")
                : Lang.Say($"{what}: in keiner Sicherung mehr lesbar."));
        }
        if (groups.Count > MostLines) lines.Add(Lang.Say("Und weitere."));
        lines.Add(Lang.Say("Die beschädigten Dateien liegen im Ordner der Welt unter „defekt“."));
        return string.Join("\n", lines);
    }
}
