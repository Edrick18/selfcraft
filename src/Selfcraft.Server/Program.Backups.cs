using System.Globalization;
using Selfcraft.Core.Language;
using Selfcraft.Core.Server;

namespace Selfcraft.ServerApp;

/// <summary>
/// Sicherungen am eigenen Server: anzeigen und anlegen in der Konsole, wiederherstellen beim Start, bevor die Welt offen ist
/// (<c>Selfcraft.Server [Ordner] --sicherungen</c> oder <c>--wiederherstellen &lt;Nummer&gt;</c>, englisch <c>--backups</c> und <c>--restore</c>).
/// </summary>
public static partial class Program
{
    private static bool _warned;

    /// <summary>Erledigt einen Aufruf mit <c>--sicherungen</c> oder <c>--wiederherstellen</c>; null: Der Server soll starten.</summary>
    internal static int? BackupTask(string[] args, string world, int keep)
    {
        if (args.Contains("--sicherungen") || args.Contains("--backups"))
        {
            ListBackups(world);
            return 0;
        }
        int at = Array.FindIndex(args, a => a is "--wiederherstellen" or "--restore");
        if (at < 0) return null;
        var backups = WorldBackups.List(world);
        if (at + 1 >= args.Length || !int.TryParse(args[at + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1 || number > backups.Count)
        {
            Say("Nach --wiederherstellen kommt die Nummer einer Sicherung.");
            ListBackups(world);
            return 1;
        }
        try
        {
            var chosen = backups[number - 1];
            WorldBackups.Restore(world, chosen, keep);
            Say($"Die Welt steht wieder auf dem Stand vom {SafetyTexts.Time(chosen.Time)}.");
            Say("Der Stand von eben ist selbst gesichert.");
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("Wiederherstellen fehlgeschlagen: " + e.Message);
            return 1;
        }
    }

    private static void ListBackups(string world)
    {
        var backups = WorldBackups.List(world);
        if (backups.Count == 0) Say("Es gibt noch keine Sicherungen.");
        for (int i = 0; i < backups.Count; i++) Console.WriteLine($"{i + 1,3}  {SafetyTexts.Time(backups[i].Time)}  {Lang.Say(SafetyTexts.Reason(backups[i].Reason))}");
    }

    private static void BackupCommand(GameServer server, string world, string command)
    {
        if (command.Equals("backup", StringComparison.OrdinalIgnoreCase) && server.BackupNow() is null) Say("Die Sicherung ist nicht entstanden.");
        ListBackups(world);
    }

    /// <summary>Lässt sich der Stand nicht speichern, läuft der Server weiter; ein zweites „stop“ beendet ihn trotzdem.</summary>
    private static bool MayStop(GameServer server)
    {
        if (_warned || server.SaveOrSayWhy(leaving: true) is not { } why) return true;
        _warned = true;
        Say("Die Welt ist nicht ganz gespeichert: " + why);
        Say("Noch einmal stop beendet den Server trotzdem.");
        return false;
    }
}
