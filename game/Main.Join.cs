using System;
using System.Threading.Tasks;
using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>Beitreten: Die Verbindung entsteht im Hintergrund, solange bleibt das Menü bedienbar und der Beitritt lässt sich abbrechen.</summary>
public partial class Main
{
    private Task<GameClient>? _joining;
    private (string Host, int Port, string Player) _joinTo;

    /// <summary>Tritt der Welt eines anderen bei. Verlangt sie ein Passwort, fragt das Menü danach.</summary>
    public void Join(string host, int port, string playerName, string? password = null)
    {
        if (_joining is not null) return;
        var (look, identity) = (GameSettings.Look, Identity());
        _joinTo = (host, port, playerName);
        _joining = Task.Run(() => GameClient.Connect(host, port, playerName, TimeSpan.FromSeconds(10), look, password, identity));
        _menu?.ShowJoining(true);
    }

    /// <summary>Doch nicht: Was die Verbindung noch bringt, wird gleich wieder geschlossen.</summary>
    public void CancelJoin()
    {
        if (_joining is not { } old) return;
        _joining = null;
        _menu?.ShowJoining(false);
        old.ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully) t.Result.Dispose();
            else _ = t.Exception;
        }, TaskScheduler.Default);
    }

    private void FinishJoin()
    {
        if (_joining is not { IsCompleted: true } done) return;
        if (_session is not null) { CancelJoin(); return; } // inzwischen läuft eine andere Welt
        _joining = null;
        _menu?.ShowJoining(false);
        if (done.IsCompletedSuccessfully)
        {
            EnterWorld(done.Result, null);
            return;
        }
        var e = done.Exception?.InnerException ?? new OperationCanceledException();
        if (e is JoinPasswordException asks) _menu?.ShowPassword(_joinTo.Host, _joinTo.Port, _joinTo.Player, asks.Missing ? "" : "Beitreten fehlgeschlagen: " + e.Message);
        else _menu?.ShowMessage("Beitreten fehlgeschlagen: " + e.Message);
    }
}
