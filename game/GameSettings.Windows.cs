using Godot;

namespace Selfcraft.Game;

/// <summary>Wohin der Spieler seine Fenster geschoben hat.</summary>
public static partial class GameSettings
{
    /// <summary>
    /// Lage eines Fensters als Anteil des freien Platzes (0 bis 1 von links und von oben): So stimmt sie auch bei anderer Bildgröße. Null, solange es
    /// niemand verschoben hat.
    /// </summary>
    public static Vector2? WindowPlace(string window) => File.HasSectionKey("windows", window) ? (Vector2)File.GetValue("windows", window) : null;

    public static void PlaceWindow(string window, Vector2 share)
    {
        File.SetValue("windows", window, share);
        Save();
    }
}
