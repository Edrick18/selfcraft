using Selfcraft.Core.Language;
using Selfcraft.Core.Lettering;

namespace Selfcraft.Core.Client;

/// <summary>Welche Knopfzeichen gezeigt werden; <see cref="None"/>: Tastatur und Maus.</summary>
public enum PadStyle : byte { None, Xbox, PlayStation }

/// <summary>
/// Solange mit dem Gamepad gespielt wird, stehen in allen Hinweisen seine Knöpfe. Jeder ist ein Zeichen der eigenen Schrift (<see cref="PadGlyphs"/>) und steht
/// deshalb überall, wo auch ein Tastenname stehen kann.
/// </summary>
public static partial class KeyTexts
{
    public static PadBindings PadBindings { get; private set; } = new();

    /// <summary>Was gerade benutzt wird; ändern nur über <see cref="UsePad"/>.</summary>
    public static PadStyle Pad { get; private set; }

    private static PadStyle _padLast = PadStyle.Xbox; // für Texte, die auch ohne Gamepad seine Knöpfe zeigen (Belegung, Lexikon)

    /// <summary>Umschalten zwischen Tastatur (<see cref="PadStyle.None"/>) und Gamepad.</summary>
    public static void UsePad(PadStyle style)
    {
        if (style == Pad) return;
        Pad = style;
        if (style != PadStyle.None) _padLast = style;
        Version++;
    }

    public static void Use(PadBindings bindings)
    {
        PadBindings = bindings;
        Version++;
    }

    /// <summary>Ein Knopf als Zeichen, in der Art des Gamepads, das zuletzt benutzt wurde.</summary>
    public static string Of(PadButton button) => button == PadButton.None ? "" : PadGlyphs.Char(button, _padLast == PadStyle.PlayStation).ToString();

    /// <summary>Eine Belegung: gehaltene Schultertasten mit „+“ davor. Ohne Knopf ein Strich.</summary>
    public static string Of(PadBind bind)
    {
        if (bind.Button == PadButton.None) return "–";
        var text = new System.Text.StringBuilder(); // Zeichen statt Wörter: Das ist kein Text zum Übersetzen
        if (bind.Layer.HasFlag(PadLayer.LB)) text.Append(Of(PadButton.LB)).Append('+');
        if (bind.Layer.HasFlag(PadLayer.RB)) text.Append(Of(PadButton.RB)).Append('+');
        return text.Append(Of(bind.Button)).ToString();
    }

    /// <summary>Ein Hinweis, in dem „mit Umschalt“ oder „Rechtsklick“ steht, nennt am Gamepad die Knöpfe dafür. <paramref name="text"/> ist schon übersetzt.</summary>
    public static string OnPad(string text) => Pad == PadStyle.None ? text
        : text.Replace(Lang.Say("Umschalt"), OnPad(GameAction.Sneak), StringComparison.OrdinalIgnoreCase).Replace(Lang.Say("Rechtsklick"), OnPad(GameAction.Use), StringComparison.OrdinalIgnoreCase);

    /// <summary>Wo die vier Laufrichtungen nebeneinanderstehen, ist es am Gamepad ein Stick.</summary>
    private static string Together(string text) => Pad == PadStyle.None ? text : text.Replace("~forward~ ~left~ ~back~ ~right~", "~padleftstick~");

    private static string OnPad(GameAction action)
    {
        if (PadTable.OnStick(action))
            return Of(PadButton.LeftStick) + " " + Lang.Say(action switch { GameAction.Forward => "nach vorn", GameAction.Back => "nach hinten", GameAction.Left => "nach links", _ => "nach rechts" });
        var bind = PadBindings[action];
        return bind.Button != PadButton.None ? Of(bind) : $"{Of(PadButton.View)} ({Lang.Say("Fenster „Aktionen“")})";
    }

    /// <summary>In der Ecke eines Felds ist nur Platz für einen Knopf; was eine Schultertaste braucht, steht dort nicht.</summary>
    private static string ShortOnPad(GameAction action) => PadBindings[action] is { Layer: PadLayer.None } bind && bind.Button != PadButton.None ? Of(bind) : "";

    /// <summary>„~pada~“, „~padlt~“: dieser Knopf, auch wenn gerade die Tastatur gilt. „~padmap~“ mit dem Namen einer Aktion: ihr Knopf.</summary>
    private static string? PadToken(string name)
    {
        if (!name.StartsWith("pad", StringComparison.Ordinal)) return null;
        name = name[3..];
        for (var button = PadButton.A; button <= PadButton.Cross; button++)
            if (button.ToString().ToLowerInvariant() == name) return Of(button);
        return KeyActions.All.FirstOrDefault(a => a.Id == name) is { } action ? OnPad(action.Action) : null;
    }
}
