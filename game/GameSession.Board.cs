using System.Linq;
using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>Die Info-Tafel: was darauf steht (<see cref="InfoBoard"/>), und ob und wo sie hängt.</summary>
public partial class GameSession
{
    private int _windLevel = -1;

    private void UpdateBoard()
    {
        _windLevel = InfoBoard.WindLevel(_client.Wind.Strength, _windLevel);
        var rows = InfoBoard.Rows(_client.Calendar, _client.Stats, _client.Rules, _client.Weather, _windLevel);
        // Ausgeschaltet bleibt nur die Warnung, dass man auskühlt
        if (!GameSettings.InfoBoardShown) rows = [.. rows.Where(r => r.Any(i => i.Sign == BoardSign.Body))];
        _hud.SetBoard(rows, GameSettings.InfoBoardCorner);
    }
}
