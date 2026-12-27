using System;

namespace Selfcraft.Game;

/// <summary>Weitergehen bei offenem Inventar: Laufen, Schwimmen und Springen bleiben an; Umsehen, Abbauen und Setzen gehören der Maus im Fenster.</summary>
public sealed partial class GameSession
{
    private bool HasSideWindows => Array.Exists(_client.Sides, c => c is not null);

    /// <summary>In jedem Bild: Darf der Spieler trotz offenem Fenster gehen? Nicht, solange er schreibt oder etwas anderes darüber liegt.</summary>
    private void LetWalk() => _player.WalksBehindWindow = _loaded && _inventory.IsOpen && !_inventory.Typing && !_pause.Visible && !_hud.ChatOpen && !_hud.DeathVisible
        && !_lexicon.IsOpen && !_map.IsOpen && !_work.IsOpen && !_smith.IsOpen && !_workModes.IsOpen && !_core.IsOpen && !_signWindow.IsOpen && !TradeOpen && !WritingOpen && !GunWindowsOpen && !_macros.IsOpen && _client.Sleeping is null;
}
