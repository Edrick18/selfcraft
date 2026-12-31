using Selfcraft.Core.Client;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Zusammen spielen: Spielerliste (halten), Auswahlrad der Gesten, Gesten an den Figuren und Privatnachrichten im Chat.</summary>
public partial class GameSession
{
    /// <summary>So oft (Sekunden) fragt die offene Spielerliste nach; ohne sie wird nichts gefragt.</summary>
    private const double PlayerListEvery = 1;

    private GestureWheel _gestures = null!;
    private PlayerListView _playerList = null!;
    private double _playerListWait;

    public GestureWheel GestureWheel => _gestures;
    public PlayerListView PlayerListView => _playerList;

    private void ConnectTogether()
    {
        AddChild(_gestures = new GestureWheel(_client));
        _gestures.Chosen += _client.DoGesture;
        _gestures.Closed += RecaptureAfterWindows;
        AddChild(_playerList = new PlayerListView(_client));
    }

    private void OpenGestures()
    {
        _gestures.Open();
        MouseCapture.Release();
    }

    private void StepTogether(double delta)
    {
        bool shown = _loaded && !WindowOpen && !_hud.ChatOpen && KeyMap.Held(GameAction.PlayerList);
        _playerListWait -= delta;
        if (shown && _playerListWait <= 0)
        {
            _playerListWait = PlayerListEvery;
            _client.AskPlayerList();
        }
        _playerList.Shown = shown;
    }

    private void TogetherEvent(ClientEvent e)
    {
        if (e is ClientEvent.PrivateChat chat) _hud.AddPrivate(chat.Name, chat.Mine, chat.Text);
        else if (e is ClientEvent.PlayerGesture g) (g.PlayerId == _client.PlayerId ? _mirror : _others).ShowGesture(g.PlayerId, g.Gesture, g.Aim);
    }
}
