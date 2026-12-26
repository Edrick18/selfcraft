using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>
/// Die Tasten des Spiels: Jede Abfrage geht über die Tabelle (<see cref="KeyActions"/>) und die Belegungen des Spielers, nie direkt auf eine Taste.
/// Fest bleiben Esc, „/“ für Befehle und die Gesten der Maus in den Fenstern.
/// </summary>
public static class KeyMap
{
    /// <summary>Ein Druck: eine Taste ohne Wiederholung oder eine Maustaste.</summary>
    public static bool IsPress(InputEvent e) => e is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true };

    /// <summary>Ist dieser Druck die Aktion? <paramref name="at"/>: wo gedrückt wird, wenn es darauf ankommt (<see cref="KeyBindings.Matches"/>).</summary>
    public static bool Pressed(GameAction action, InputEvent e, BindWhere? at = null) => e switch
    {
        InputEventKey { Pressed: true, Echo: false } key => GameSettings.Binds.Matches(action, false, (int)key.PhysicalKeycode, Down(key), at),
        InputEventMouseButton { Pressed: true } button => GameSettings.Binds.Matches(action, true, (int)button.ButtonIndex, Down(button), at),
        _ => false,
    };

    /// <summary>Wie <see cref="Pressed"/>, aber die Wiederholung einer gehaltenen Taste (Wegwerfen geht Stück für Stück weiter). Maustasten wiederholen sich nicht.</summary>
    public static bool Repeated(GameAction action, InputEvent e, BindWhere? at = null) =>
        e is InputEventKey { Pressed: true, Echo: true } key && GameSettings.Binds.Matches(action, false, (int)key.PhysicalKeycode, Down(key), at);

    /// <summary>Umschalt gehört fest zu den Gesten der Maus in den Fenstern (ziehen, Rezept mit vielen Portionen).</summary>
    public static bool ShiftDown => Input.IsKeyPressed(Key.Shift);

    /// <summary>Schließt dieser Druck ein Fenster? Esc oder die Taste des Inventars, bei <paramref name="tool"/> auch die für Werkzeugmodus und Umbau.</summary>
    public static bool Closes(InputEvent e, bool tool = false) =>
        e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } || Pressed(GameAction.Inventory, e) || tool && Pressed(GameAction.ToolMode, e);

    /// <summary>Ist die Aktion gerade gehalten?</summary>
    public static bool Held(GameAction action)
    {
        var bind = GameSettings.Binds[action];
        if (bind.Mouse ? !Input.IsMouseButtonPressed((MouseButton)bind.Code) : !Input.IsPhysicalKeyPressed((Key)bind.Code)) return false;
        return (!bind.Mods.HasFlag(BindMods.Shift) || Input.IsPhysicalKeyPressed(Key.Shift))
            && (!bind.Mods.HasFlag(BindMods.Ctrl) || Input.IsPhysicalKeyPressed(Key.Ctrl))
            && (!bind.Mods.HasFlag(BindMods.Alt) || Input.IsPhysicalKeyPressed(Key.Alt));
    }

    /// <summary>+1, −1 oder 0, je nachdem, welche der beiden gehalten ist.</summary>
    public static double Axis(GameAction plus, GameAction minus) => (Held(plus) ? 1 : 0) - (Held(minus) ? 1 : 0);

    /// <summary>Der Platz der Schnellleiste (0 bis 9), den dieser Druck meint; sonst −1.</summary>
    public static int Slot(InputEvent e, BindWhere? at = null)
    {
        for (int i = 0; i < 10; i++)
            if (Pressed(GameAction.Slot1 + i, e, at)) return i;
        return -1;
    }

    /// <summary>Die Zusatztasten, die bei diesem Druck unten sind.</summary>
    public static BindMods Down(InputEventWithModifiers e) =>
        (e.ShiftPressed || Input.IsPhysicalKeyPressed(Key.Shift) ? BindMods.Shift : BindMods.None)
        | (e.CtrlPressed || Input.IsPhysicalKeyPressed(Key.Ctrl) ? BindMods.Ctrl : BindMods.None)
        | (e.AltPressed || Input.IsPhysicalKeyPressed(Key.Alt) ? BindMods.Alt : BindMods.None);

    /// <summary>Was auf der Tastatur des Spielers an diesem Platz steht (<see cref="KeyTexts.Layout"/>).</summary>
    public static string? Label(int code)
    {
        var key = DisplayServer.KeyboardGetKeycodeFromPhysical((Key)code);
        return key == Key.None ? null : OS.GetKeycodeString(key);
    }
}
