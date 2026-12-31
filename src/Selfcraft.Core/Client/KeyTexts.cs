using System.Text.RegularExpressions;
using Selfcraft.Core.Language;

namespace Selfcraft.Core.Client;

/// <summary>
/// Wie die Belegungen heißen, in der eingestellten Sprache: im Reiter „Tasten“, an den Feldern der Leiste und im Lexikon. Dort steht statt eines Buchstabens
/// der Name der Aktion zwischen Tilden („~inventory~“), den <see cref="Fill"/> erst beim Anzeigen durch die Belegung ersetzt.
/// </summary>
public static partial class KeyTexts
{
    /// <summary>Die Belegungen, die gelten. Setzt das Spiel.</summary>
    public static KeyBindings Bindings { get; private set; } = new();

    /// <summary>Was auf einer Taste an diesem Platz steht (deutsche Tastatur: an der Stelle des Y steht Z). Setzt das Spiel; ohne gilt die amerikanische.</summary>
    public static Func<int, string?>? Layout { get; set; }

    /// <summary>Steigt mit jeder Änderung.</summary>
    public static int Version { get; private set; }

    public static void Use(KeyBindings bindings)
    {
        Bindings = bindings;
        Version++;
    }

    /// <summary>An <see cref="Bindings"/> wurde etwas umgelegt.</summary>
    public static void Changed() => Version++;

    public static string Of(GameAction action) => Pad != PadStyle.None ? OnPad(action) : Of(Bindings[action]);

    public static string Of(KeyBind bind)
    {
        var parts = new List<string>(4);
        if (bind.Mods.HasFlag(BindMods.Ctrl)) parts.Add(Lang.Say("Strg"));
        if (bind.Mods.HasFlag(BindMods.Shift)) parts.Add(Lang.Say("Umschalt"));
        if (bind.Mods.HasFlag(BindMods.Alt)) parts.Add(Lang.Say("Alt"));
        parts.Add(bind.Mouse ? Button(bind.Code) : Key(bind.Code));
        return string.Join("+", parts);
    }

    /// <summary>So kurz, dass es in die Ecke eines Felds passt.</summary>
    public static string Short(GameAction action)
    {
        if (Pad != PadStyle.None) return ShortOnPad(action); // KeyTexts.Pad.cs
        var bind = Bindings[action];
        var text = new System.Text.StringBuilder(); // Zeichen statt Wörter: Das ist kein Text zum Übersetzen
        if (bind.Mods.HasFlag(BindMods.Ctrl)) text.Append('C');
        if (bind.Mods.HasFlag(BindMods.Shift)) text.Append('S');
        if (bind.Mods.HasFlag(BindMods.Alt)) text.Append('A');
        int mods = text.Length;
        if (mods > 0) text.Append('+');
        if (bind.Mouse) return text.Append('M').Append(Sign(bind.Code)).ToString();
        // Höchstens fünf Zeichen mit allem davor; ein Name, der so gerade passt („Space“), bleibt ganz, ein längerer wird auf vier gekürzt („Leer“)
        string name = Key(bind.Code);
        int fits = mods == 0 ? 5 : System.Math.Max(1, 4 - mods), cut = System.Math.Min(fits, 4);
        return text.Append(name.Length <= fits ? name : name[..cut]).ToString();
    }

    /// <summary>Die Maus in der Ecke: „M4“ ist die Maustaste 4 wie in ihrem Namen, das Rad zeigt seine Richtung.</summary>
    private static char Sign(int button) => button switch
    {
        KeyCodes.WheelUp => '^',
        KeyCodes.WheelDown => 'v',
        KeyCodes.WheelLeft => '<',
        KeyCodes.WheelRight => '>',
        KeyCodes.MouseBack => '4',
        KeyCodes.MouseForward => '5',
        _ => (char)('0' + button),
    };

    private static string Button(int button) => button switch
    {
        KeyCodes.MouseLeft => Lang.Say("Linke Maustaste"),
        KeyCodes.MouseRight => Lang.Say("Rechte Maustaste"),
        KeyCodes.MouseMiddle => Lang.Say("Mittlere Maustaste"),
        KeyCodes.WheelUp => Lang.Say("Mausrad hoch"),
        KeyCodes.WheelDown => Lang.Say("Mausrad runter"),
        KeyCodes.WheelLeft => Lang.Say("Mausrad links"),
        KeyCodes.WheelRight => Lang.Say("Mausrad rechts"),
        KeyCodes.MouseBack => Lang.Say("Maustaste 4"),
        _ => Lang.Say("Maustaste 5"),
    };

    private static string Key(int code) => code switch
    {
        KeyCodes.Space => Lang.Say("Leertaste"),
        KeyCodes.Shift => Lang.Say("Umschalt"),
        KeyCodes.Ctrl => Lang.Say("Strg"),
        KeyCodes.Alt => Lang.Say("Alt"),
        KeyCodes.Meta => Lang.Say("Windows-Taste"),
        KeyCodes.Menu => Lang.Say("Menütaste"),
        KeyCodes.Enter => Lang.Say("Enter"),
        KeyCodes.Tab => Lang.Say("Tab"),
        KeyCodes.Backspace => Lang.Say("Rücktaste"),
        KeyCodes.Insert => Lang.Say("Einfg"),
        KeyCodes.Delete => Lang.Say("Entf"),
        KeyCodes.Home => Lang.Say("Pos1"),
        KeyCodes.End => Lang.Say("Ende-Taste"),
        KeyCodes.PageUp => Lang.Say("Bild auf"),
        KeyCodes.PageDown => Lang.Say("Bild ab"),
        KeyCodes.Left => Lang.Say("Pfeil links"),
        KeyCodes.Up => Lang.Say("Pfeil hoch"),
        KeyCodes.Right => Lang.Say("Pfeil rechts"),
        KeyCodes.Down => Lang.Say("Pfeil runter"),
        KeyCodes.CapsLock => Lang.Say("Feststelltaste"),
        KeyCodes.KpMultiply => Lang.Say("Ziffernblock *"),
        KeyCodes.KpDivide => Lang.Say("Ziffernblock /"),
        KeyCodes.KpSubtract => Lang.Say("Ziffernblock -"),
        KeyCodes.KpPeriod => Lang.Say("Ziffernblock ,"),
        KeyCodes.KpAdd => Lang.Say("Ziffernblock +"),
        >= KeyCodes.Kp0 and <= KeyCodes.Kp9 => Lang.Say($"Ziffernblock {code - KeyCodes.Kp0}"),
        >= KeyCodes.F1 and <= KeyCodes.F35 => 'F' + (code - KeyCodes.F1 + 1).ToString(),
        >= KeyCodes.CharFirst => ((char)(code - KeyCodes.CharFirst)).ToString(),
        _ => Layout?.Invoke(code) is { Length: > 0 } label ? label : code is > 32 and < 127 ? ((char)code).ToString() : Lang.Say($"Taste {code}"),
    };

    /// <summary>Ersetzt die Namen zwischen Tilden durch das, was gerade darauf liegt. Unbekannte bleiben stehen.</summary>
    public static string Fill(string text) => text.Contains('~') ? Tokens().Replace(Together(text), m => Token(m.Groups[1].Value) ?? m.Value) : text;

    private static string? Token(string name) => name switch
    {
        "slots" when Pad != PadStyle.None => $"{Of(PadButton.LB)}+{Of(PadButton.RB)}+{Of(PadButton.Cross)}",
        "bags" when Pad != PadStyle.None => OnPad(GameAction.Bag1),
        "wheel" when Pad != PadStyle.None => $"{OnPad(GameAction.PrevSlot)} {OnPad(GameAction.NextSlot)}",
        "slots" => Together(GameAction.Slot1, 10) ?? Lang.Say("1 bis 9 und 0"),
        "bags" => Together(GameAction.Bag1, 4) ?? Lang.Say("Strg+1 bis 4"),
        "wheel" => Together(GameAction.NextSlot, 2) ?? Lang.Say("Mausrad"),
        _ => KeyActions.All.FirstOrDefault(a => a.Id == name) is { } action ? Of(action.Action) : PadToken(name),
    };

    /// <summary>Die Belegungen mehrerer Aktionen hintereinander; null, wenn alle noch die Vorgabe sind (dafür gibt es einen kürzeren Text).</summary>
    private static string? Together(GameAction first, int count)
    {
        var actions = Enumerable.Range(0, count).Select(i => first + i).ToArray();
        return actions.All(Bindings.IsDefault) ? null : string.Join(", ", actions.Select(a => Of(a)));
    }

    [GeneratedRegex("~([a-z0-9]+)~")]
    private static partial Regex Tokens();
}
