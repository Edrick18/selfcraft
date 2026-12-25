using Godot;

namespace Selfcraft.Game;

/// <summary>
/// Maus einfangen oder freigeben. Im Probelauf (<see cref="Virtual"/>) fasst das Spiel die echte Maus nie an: es merkt sich nur,
/// ob sie eingefangen wäre, und hört nur auf Eingaben, die der Probelauf selbst schickt (<see cref="ProbeDevice"/>). So läuft der
/// Probelauf auf einem anderen Bildschirm, ohne dem Spieler am Rechner Maus oder Tastatur wegzunehmen.
/// </summary>
public static class MouseCapture
{
    /// <summary>Geräte-Nummer der Eingaben, die der Probelauf schickt.</summary>
    public const int ProbeDevice = 4242;

    private static bool _captured;

    /// <summary>Im Probelauf wahr: die echte Maus bleibt frei.</summary>
    public static bool Virtual { get; set; }

    public static bool Captured => Virtual ? _captured : Input.MouseMode == Input.MouseModeEnum.Captured;

    public static void Capture()
    {
        if (Virtual) _captured = true;
        else Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public static void Release()
    {
        if (Virtual) _captured = false;
        else Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Kommt die Eingabe von dem, der das Spiel gerade steuert? Im Probelauf nur die eigenen Eingaben des Probelaufs.</summary>
    public static bool Accepts(InputEvent e) => !Virtual || e.Device == ProbeDevice;
}
