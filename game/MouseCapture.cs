using Godot;
using Selfcraft.Game.Pad;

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
        else Switch(Input.MouseModeEnum.Captured);
    }

    public static void Release()
    {
        if (Virtual) _captured = false;
        else Switch(PadDriver.Active ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible); // am Gamepad gibt es einen eigenen Zeiger
    }

    /// <summary>Wann der Mauszeiger zuletzt eingefangen oder freigegeben wurde (Ticks in ms): Dabei versetzt ihn das Betriebssystem, das ist keine Bewegung des Spielers.</summary>
    public static ulong SwitchedAt { get; private set; }

    private static void Switch(Input.MouseModeEnum mode)
    {
        if (Input.MouseMode != mode) SwitchedAt = Time.GetTicksMsec();
        Input.MouseMode = mode;
    }

    /// <summary>Zwischen Maus und Gamepad gewechselt: Der Mauszeiger verschwindet oder kommt wieder, außer er ist ohnehin eingefangen.</summary>
    public static void Refresh()
    {
        if (!Captured) Release();
    }

    /// <summary>Kommt die Eingabe von dem, der das Spiel gerade steuert? Im Probelauf nur die eigenen Eingaben des Probelaufs.</summary>
    public static bool Accepts(InputEvent e) => !Virtual || e.Device == ProbeDevice || PadDriver.Sent(e);
}
