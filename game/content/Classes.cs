using Selfcraft.Core.Content;
using Selfcraft.Core.Net;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Spielseite des Pakets Classes: das Fenster zur Klassenwahl.</summary>
public partial class GameSession
{
    private ClassWindow? _classWindow;

    /// <summary>Das Wahlfenster, sobald es einmal gebraucht wurde (Probelauf).</summary>
    public ClassWindow? ClassWindow => _classWindow;

    private bool ClassWindowOpen => _classWindow?.IsOpen == true;

    partial void ClassesNews(ContentMsg msg)
    {
        if (msg is not ClassMsg news) return;
        if (!news.Choosing)
        {
            _classWindow?.Withdraw();
            return;
        }
        // Im Probelauf ginge sonst bei jedem neuen Spieler das Fenster auf; dort nur, wenn der Schritt es sehen will
        if (MouseCapture.Virtual && !Probe.ClassWindowWanted) return;
        if (_classWindow is null)
        {
            // erst, wenn nichts anderes offen ist; stirbt man beim Wählen, macht es dem Todesbildschirm Platz
            _classWindow = new ClassWindow(() => _loaded && !_hud.ChatOpen && !WindowOpen, () => _hud.DeathVisible);
            _classWindow.Chosen += _client.ChooseClass;
            _classWindow.Closed += () => { if (!WindowOpen) MouseCapture.Capture(); };
            AddChild(_classWindow);
        }
        _classWindow.Offer();
    }
}
