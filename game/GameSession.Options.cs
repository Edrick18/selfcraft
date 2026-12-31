using Selfcraft.Core.Items;

namespace Selfcraft.Game;

/// <summary>Was der Spieler im laufenden Spiel umstellt und die Welt betrifft: Sichtweite und Schmieden von selbst.</summary>
public partial class GameSession
{
    private int _optionsSeen;
    private bool _smithsAlone = GameSettings.AutoSmith;

    private void FollowOptions()
    {
        if (_optionsSeen != GameSettings.Version)
        {
            _optionsSeen = GameSettings.Version;
            _client.WishViewDistance(GameSettings.ViewDistance);
            _client.WishRefill(GameSettings.AutoRefill);
            _server?.KeepBackups(GameSettings.Options.Int(Selfcraft.Core.Client.GameOptions.Backups), System.TimeSpan.FromMinutes(GameSettings.Options[Selfcraft.Core.Client.GameOptions.BackupEvery]));
            if (_smithsAlone != GameSettings.AutoSmith)
            {
                _smithsAlone = GameSettings.AutoSmith;
                if (_smithsAlone) _player.SmithMode = SmithMode.Auto;
                else if (_player.SmithMode == SmithMode.Auto) _player.SmithMode = SmithMode.Hit;
            }
        }
        _sky.ViewDistance = _client.ViewDistance;
        _sky.FarSight = _far.Distance;
        _player.SightEnd = _sky.SightEnd;
    }
}
