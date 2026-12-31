using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game;

/// <summary>
/// Die Tasten des Spiels: Jede Abfrage geht über die Tabelle (<see cref="KeyActions"/>) und die Belegungen des Spielers, nie direkt auf eine Taste.
/// Fest bleiben Esc und die Gesten der Maus in den Fenstern.
/// </summary>
public static class KeyMap
{
    /// <summary>Ein Druck: eine Taste ohne Wiederholung oder eine Maustaste.</summary>
    public static bool IsPress(InputEvent e) => e is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true };

    /// <summary>Ist dieser Druck die Aktion? <paramref name="at"/>: wo gedrückt wird, wenn es darauf ankommt (<see cref="KeyBindings.Matches"/>).</summary>
    public static bool Pressed(GameAction action, InputEvent e, BindWhere? at = null) => e switch
    {
        InputEventKey { Pressed: true, Echo: false } key => Matches(action, key, at),
        InputEventMouseButton { Pressed: true } button => GameSettings.Binds.Matches(action, true, (int)button.ButtonIndex, Down(button), at),
        _ => false,
    };

    /// <summary>Wie <see cref="Pressed"/>, aber die Wiederholung einer gehaltenen Taste (Wegwerfen geht Stück für Stück weiter). Maustasten wiederholen sich nicht.</summary>
    public static bool Repeated(GameAction action, InputEvent e, BindWhere? at = null) =>
        e is InputEventKey { Pressed: true, Echo: true } key && Matches(action, key, at);

    /// <summary>
    /// Eine Taste gilt nach ihrem Platz. Schreibt sie ein Zeichen, auf dem eine Aktion liegt („/“, „.“, „+“, „−“), zählt das Zeichen: Auf der deutschen
    /// Tastatur ist „/“ Umschalt+7 und darf dann nicht auch noch den siebten Leistenplatz wählen.
    /// </summary>
    private static bool Matches(GameAction action, InputEventKey key, BindWhere? at)
    {
        int code = (int)key.PhysicalKeycode;
        if (PadCodes.Is(code)) return PadCodes.Matches(code, action, GameSettings.PadBinds); // ein Knopf des Gamepads (game/pad/)
        var where = at ?? KeyActions.Of(action).Where;
        if (Sign(key) is { } sign && Taken(sign, where) && !OwnKey(code, where)) code = sign;
        return GameSettings.Binds.Matches(action, false, code, Down(key), at);
    }

    /// <summary>Das Zeichen, das diese Taste gerade schreibt, als Tastennummer (<see cref="KeyCodes.Char"/>).</summary>
    private static int? Sign(InputEventKey key)
    {
        long sign = key.Unicode;
        if (sign == '=' && key.PhysicalKeycode == Key.Equal) sign = '+'; // amerikanische Tastatur: näher heran ohne Umschalt
        return sign is > 32 and < 127 ? KeyCodes.Char((char)sign) : null;
    }

    private static bool Taken(int sign, BindWhere at)
    {
        foreach (var a in KeyActions.All)
            if (GameSettings.Binds[a.Action] is { Mouse: false } bind && bind.Code == sign && (a.Where & at) != 0) return true;
        return false;
    }

    /// <summary>Hat der Spieler diesen Platz selbst belegt (Ziffernblock, „-“)? Dann gilt seine Belegung und nicht das Zeichen.</summary>
    private static bool OwnKey(int code, BindWhere at)
    {
        foreach (var a in KeyActions.All)
            if (GameSettings.Binds[a.Action] is { Mouse: false } bind && bind.Code == code && (a.Where & at) != 0 && !GameSettings.Binds.IsDefault(a.Action)) return true;
        return false;
    }

    /// <summary>Ist eine Alt-Taste unten? Dann wechselt Tab am Rechner das Fenster.</summary>
    public static bool AltDown => Input.IsPhysicalKeyPressed(Key.Alt);

    /// <summary>Linke oder rechte Taste der Maus: die Gesten in den Fenstern und auf der Leiste. 0 links, 1 rechts, sonst −1.</summary>
    public static int LeftRight(InputEventMouseButton mouse) => mouse.ButtonIndex switch { MouseButton.Left => 0, MouseButton.Right => 1, _ => -1 };

    /// <summary>Die Belegung, die dieser Druck wäre; null für Strg, Umschalt, Alt und die Windows-Taste allein, sie gehören zur nächsten Taste.</summary>
    public static KeyBind? Caught(InputEvent e)
    {
        if (e is InputEventMouseButton button) return KeyBind.Button((int)button.ButtonIndex, Down(button));
        if (e is not InputEventKey key) return null;
        int code = KeyCodes.Normal((int)key.PhysicalKeycode);
        return KeyCodes.ModOf(code) != BindMods.None || code == KeyCodes.Meta || PadCodes.Is(code) ? null : KeyBind.Key(code, Down(key));
    }

    /// <summary>Das Makro, das auf diesem Druck liegt, sonst null.</summary>
    public static Macro? MacroOn(InputEvent e, IEnumerable<Macro> macros) => e switch
    {
        InputEventKey { Pressed: true, Echo: false } key => Macros.OnKey(macros, false, (int)key.PhysicalKeycode, Down(key)),
        InputEventMouseButton { Pressed: true } button => Macros.OnKey(macros, true, (int)button.ButtonIndex, Down(button)),
        _ => null,
    };

    /// <summary>Umschalt gehört fest zu den Gesten der Maus in den Fenstern (ziehen, Rezept mit vielen Portionen).</summary>
    public static bool ShiftDown => Input.IsKeyPressed(Key.Shift) || PadDriver.Shift;

    /// <summary>Schließt dieser Druck ein Fenster? Esc oder die Taste des Inventars, bei <paramref name="tool"/> auch die für Werkzeugmodus und Umbau.</summary>
    public static bool Closes(InputEvent e, bool tool = false) =>
        e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } || Pressed(GameAction.Inventory, e) || tool && Pressed(GameAction.ToolMode, e);

    /// <summary>„Schleichen per Antippen“: Solange es gilt, zählt diese Stellung statt der gehaltenen Taste (<see cref="Player.PlayerController.SneakOn"/>).</summary>
    public static bool? SneakLatch { get; set; }

    /// <summary>Ist die Aktion gerade gehalten?</summary>
    public static bool Held(GameAction action) => PadDriver.Holds(action) || KeyHeld(action);

    private static bool KeyHeld(GameAction action)
    {
        if (action == GameAction.Sneak && SneakLatch is { } sneaks) return sneaks;
        var bind = GameSettings.Binds[action];
        if (!bind.Mouse && KeyCodes.IsChar(bind.Code)) return false; // ein Zeichen lässt sich nicht gedrückt halten
        if (bind.Mouse ? !Input.IsMouseButtonPressed((MouseButton)bind.Code) : !Input.IsPhysicalKeyPressed((Key)bind.Code)) return false;
        return (!bind.Mods.HasFlag(BindMods.Shift) || Input.IsPhysicalKeyPressed(Key.Shift))
            && (!bind.Mods.HasFlag(BindMods.Ctrl) || Input.IsPhysicalKeyPressed(Key.Ctrl))
            && (!bind.Mods.HasFlag(BindMods.Alt) || Input.IsPhysicalKeyPressed(Key.Alt));
    }

    /// <summary>+1, −1 oder 0, je nachdem, welche der beiden gehalten ist; am Gamepad auch alles dazwischen.</summary>
    public static double Axis(GameAction plus, GameAction minus) => System.Math.Clamp((KeyHeld(plus) ? 1 : 0) - (KeyHeld(minus) ? 1 : 0) + PadDriver.Axis(plus), -1, 1);

    /// <summary>Der Platz der Schnellleiste (0 bis 9), den dieser Druck meint; sonst −1.</summary>
    public static int Slot(InputEvent e, BindWhere? at = null)
    {
        for (int i = 0; i < 10; i++)
            if (Pressed(GameAction.Slot1 + i, e, at)) return i;
        return -1;
    }

    /// <summary>Die Zusatztasten, die bei diesem Druck unten sind.</summary>
    public static BindMods Down(InputEventWithModifiers e) =>
        (e.ShiftPressed || PadDriver.Shift || Input.IsPhysicalKeyPressed(Key.Shift) ? BindMods.Shift : BindMods.None)
        | (e.CtrlPressed || Input.IsPhysicalKeyPressed(Key.Ctrl) ? BindMods.Ctrl : BindMods.None)
        | (e.AltPressed || Input.IsPhysicalKeyPressed(Key.Alt) ? BindMods.Alt : BindMods.None);

    /// <summary>Was auf der Tastatur des Spielers an diesem Platz steht (<see cref="KeyTexts.Layout"/>).</summary>
    public static string? Label(int code)
    {
        var key = DisplayServer.KeyboardGetKeycodeFromPhysical((Key)code);
        return key == Key.None ? null : OS.GetKeycodeString(key);
    }
}
