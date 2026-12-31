using System.Linq;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;

namespace Selfcraft.Game;

/// <summary>Die Info-Tafel: was darauf steht (<see cref="InfoBoard"/>), und ob und wo sie hängt.</summary>
public partial class GameSession
{
    private int _windLevel = -1;

    private void UpdateBoard()
    {
        _windLevel = InfoBoard.WindLevel(_client.Wind.Strength, _windLevel);
        var rows = InfoBoard.Rows(_client.Calendar, _client.Stats, _client.Rules, _client.Weather, _windLevel);
        // Ausgeschaltet bleibt nur die Warnung, dass man auskühlt, und mit einer Armbanduhr die Uhrzeit
        if (!GameSettings.InfoBoardShown)
        {
            bool watch = LateJewels.TellsTime(_client.Inventory.SelectedStack.Id, _client.Armor);
            rows = [.. rows.Where(r => r.Any(i => i.Sign == BoardSign.Body || watch && i.Sign == BoardSign.Clock))];
        }
        _hud.SetBoard(rows, GameSettings.InfoBoardCorner);
    }
}
