using System.Linq;
using Godot;
using Selfcraft.Core.Net;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Die eigene Welt für andere öffnen: Heimnetz oder Internet, mit der Portfreigabe im Router (<see cref="InternetShare"/>).</summary>
public partial class GameSession
{
    private InternetShare? _share;
    private string[] _homeAddresses = [];

    /// <summary>Die Portfreigabe dieser Welt, sonst null (für den Probelauf).</summary>
    public InternetShare? Share => _share;

    private void ConnectOpening()
    {
        _pause.Open += OpenWorld;
        _pause.OpenStatus = OpenState;
    }

    private void OpenWorld(bool internet, string password)
    {
        int port = _server!.OpenToNetwork(Main.NetworkPort, JoinPassword.Clean(password).Length > 0 ? password : null);
        _homeAddresses = Main.NetworkAddress.Equals(System.Net.IPAddress.Any)
            ? IP.GetLocalAddresses().Where(a => a.Contains('.') && !a.StartsWith("127.") && !a.StartsWith("169.254.")).ToArray()
            : [Main.NetworkAddress.ToString()];
        if (!internet || _share?.HoldsMapping == true) return;
        _share?.Dispose(); // nach einem Fehlschlag: noch einmal versuchen
        _share = new InternetShare(Main.Router, port, _serverLog.Enqueue);
    }

    private PauseMenu.OpenState OpenState()
    {
        if (_server is not { NetworkPort: > 0 and var port }) return new(false, false, false, "");
        string home = _homeAddresses.Length == 0 ? $"Offen auf Anschluss {port}."
            : $"Offen: {string.Join(" oder ", _homeAddresses.Select(a => InternetShare.Address(a, port)))}";
        string text = home + "\n" + (_server.HasPassword ? "Beitreten nur mit Passwort." : "Beitreten ohne Passwort.");
        if (_share is not null) text += "\n" + _share.Line;
        return new(true, _share is { } s && (s.HoldsMapping || s.Status.State == ShareState.Searching), _server.HasPassword, text);
    }

    /// <summary>Beim Schließen der Welt und beim Beenden: die Freigabe im Router wieder wegnehmen.</summary>
    private void CloseOpening()
    {
        _share?.Dispose();
        _share = null;
    }
}
