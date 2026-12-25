using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Server;

/// <summary>Karte: was der Server dazu weiß. Das Erkundete zeichnet und behält jedes Spiel für sich, die Marker liegen hier.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Kennung der Welt für die Karte auf dem Rechner des Spielers: aus Startzahl und Zeitpunkt der Erschaffung, ohne die Startzahl zu verraten.
    /// </summary>
    private string MapKey()
    {
        long made = _info.Created.ToUniversalTime().Ticks;
        return Hashing.Hash(_info.Seed ^ made, (int)(made >> 32), 4177, (int)made).ToString("x16");
    }

    /// <summary>
    /// /karte zeigt, was gilt; Admins stellen mit an, aus, farbig oder pergament um. Das gilt sofort für alle und steht im Spielstand. Das
    /// Erkundete bleibt auf den Rechnern der Spieler liegen, auch solange die Karte aus ist.
    /// </summary>
    private string MapCommand(bool admin, string[] parts)
    {
        var settings = _info.Settings;
        if (parts.Length > 1)
        {
            if (!admin) return "Dazu fehlen dir die Rechte.";
            switch (parts[1].ToLowerInvariant())
            {
                case "an" or "on": ChangeRule("karte", 1); break;
                case "aus" or "off": ChangeRule("karte", 0); break;
                case "farbig" or "farbe" or "color": ChangeRule("kartenfarbe", 1); break;
                case "pergament" or "parchment": ChangeRule("kartenfarbe", 0); break;
                default: return "So geht es: /karte an|aus oder /karte farbig|pergament";
            }
        }
        return $"Die Karte ist {(settings.AllowMap ? "an" : "aus")}, gezeichnet {(settings.ColorAccurateWorldMap ? "in den Farben der Welt" : "wie auf Pergament")}.";
    }
}
