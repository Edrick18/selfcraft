using System.Collections.Generic;
using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>Einstellungen, Teil gespeicherte Server (<see cref="SavedServers"/>). Passwörter stehen nie darin.</summary>
public static partial class GameSettings
{
    private static List<SavedServer>? _servers;

    /// <summary>Die Serverliste in ihrer Reihenfolge; nach einer Änderung zuweisen, das speichert sie.</summary>
    public static IReadOnlyList<SavedServer> Servers
    {
        get => _servers ??= ReadServers();
        set
        {
            _servers = [.. value];
            File.SetValue("multiplayer", "servers", SavedServers.Write(_servers));
            Save();
        }
    }

    /// <summary>Wer früher schon einem Server beigetreten ist, findet ihn beim ersten Mal in der Liste. Der Probelauf beginnt leer.</summary>
    private static List<SavedServer> ReadServers()
    {
        if (ReadOnly) return [];
        if (File.HasSectionKey("multiplayer", "servers")) return SavedServers.Read((string)File.GetValue("multiplayer", "servers", ""));
        return File.HasSectionKey("multiplayer", "last_server") && LastServer != "127.0.0.1" && SavedServers.Clean("", LastServer) is { } last ? [last] : [];
    }
}
