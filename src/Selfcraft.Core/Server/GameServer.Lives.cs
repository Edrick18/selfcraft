using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

/// <summary>
/// Regel „Leben“: Wer so oft gestorben ist, wie die Welt Leben gibt, steht nicht mehr auf, bis ihm ein Admin wieder welche gibt. Solange die Leben
/// unbegrenzt sind, zählt kein Tod.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Leben hat der Spieler noch; −1: unbegrenzt.</summary>
    private int LivesLeft(PlayerSession s) => LivesLeft(s.Deaths);

    private int LivesLeft(int deaths) => _info.Settings.PlayerLives is > 0 and var lives ? System.Math.Max(0, lives - deaths) : -1;

    private void SendDeath(PlayerSession s) => s.Conn.Send(new DeathMsg(s.DeathText, LivesLeft(s)));

    /// <summary>/leben sagt, wie viele Leben jeder noch hat; Admins geben mit /leben 3 [Spieler] welche, auch jemandem, der gerade nicht da ist.</summary>
    private string LivesCommand(PlayerSession? sender, bool admin, string[] parts)
    {
        if (_info.Settings.PlayerLives <= 0) return "In dieser Welt hat jeder unbegrenzt viele Leben.";
        if (parts.Length < 2)
            return _players.Count == 0 ? "Niemand ist da." : "Noch übrige Leben: " + string.Join(", ", _players.Values.Select(p => $"{p.Name} {LivesLeft(p)}"));
        if (!admin) return "Dazu fehlen dir die Rechte.";
        if (!int.TryParse(parts[1], out int lives) || lives is < 1 or > 1000) return "So geht es: /leben <Zahl> [Spieler]";
        int deaths = _info.Settings.PlayerLives - lives;
        string name = parts.Length > 2 ? parts[2] : sender?.Name ?? "";
        if (FindPlayer(name) is { } s)
        {
            s.Deaths = deaths;
            if (s.Dead) SendDeath(s);
            name = s.Name;
        }
        else if (NamePattern.IsMatch(name) && _world.Storage.LoadPlayer(name) is { } data)
        {
            data.Deaths = deaths;
            _world.Storage.SavePlayer(name, data);
        }
        else return name.Length == 0 ? "Wem? So geht es: /leben <Zahl> <Spieler>" : $"{name} war noch nie hier.";
        return $"{name} hat jetzt {lives} Leben.";
    }
}
