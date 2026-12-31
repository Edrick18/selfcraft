namespace Selfcraft.Core.Client;

/// <summary>
/// Die Knöpfe eines Gamepads, nach ihrem Platz und mit den Namen der Xbox. <see cref="View"/> und <see cref="Menu"/> sind die beiden kleinen in der Mitte.
/// Die letzten drei gibt es nur als Bild: die Sticks zum Schieben und das ganze Steuerkreuz.
/// </summary>
public enum PadButton : byte { None, A, B, X, Y, Up, Down, Left, Right, LB, RB, LT, RT, L3, R3, View, Menu, LeftStick, RightStick, Cross }

/// <summary>Welche Schultertasten gehalten sind: Sie geben jedem anderen Knopf eine zweite, dritte und vierte Bedeutung.</summary>
[Flags]
public enum PadLayer : byte { None = 0, LB = 1, RB = 2, Both = LB | RB }

/// <summary>Ein Knopf, dazu vielleicht gehaltene Schultertasten.</summary>
public readonly record struct PadBind(PadButton Button, PadLayer Layer = PadLayer.None)
{
    /// <summary>So steht sie in der Datei: „a“, „lb+a“, „lb+rb+up“.</summary>
    public string Write() => (Layer.HasFlag(PadLayer.LB) ? "lb+" : "") + (Layer.HasFlag(PadLayer.RB) ? "rb+" : "") + Button.ToString().ToLowerInvariant();

    /// <summary>Liest <see cref="Write"/>; Unsinn gibt null.</summary>
    public static PadBind? Read(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var layer = PadLayer.None;
        foreach (var (word, one) in new[] { ("lb+", PadLayer.LB), ("rb+", PadLayer.RB) })
            if (text.StartsWith(word, StringComparison.Ordinal))
            {
                layer |= one;
                text = text[word.Length..];
            }
        for (var button = PadButton.None; button <= PadButton.Menu; button++)
            if (button.ToString().ToLowerInvariant() == text) return new PadBind(button, layer);
        return null;
    }
}

/// <summary>
/// Welche Aktion ab Werk auf welchem Knopf liegt. Was hier keinen hat, steht im Fenster „Aktionen“ (View halten). Laufen und Umsehen gehören fest den Sticks,
/// der Menüknopf ist die Pause.
/// </summary>
public static class PadTable
{
    /// <summary>Diese Aktionen liegen fest auf dem linken Stick.</summary>
    public static bool OnStick(GameAction action) => action is GameAction.Forward or GameAction.Back or GameAction.Left or GameAction.Right;

    public static PadBind Default(GameAction action) => action switch
    {
        GameAction.Jump => new(PadButton.A),
        GameAction.Sneak => new(PadButton.B),
        GameAction.Reload or GameAction.Hold => new(PadButton.X),
        GameAction.Inventory => new(PadButton.Y),
        GameAction.Use => new(PadButton.LT),
        GameAction.Attack => new(PadButton.RT),
        GameAction.PrevSlot => new(PadButton.LB),
        GameAction.NextSlot => new(PadButton.RB),
        GameAction.Sprint or GameAction.RepeatRecipe => new(PadButton.L3),
        GameAction.PickBlock or GameAction.Sort => new(PadButton.R3),
        GameAction.ToolMode or GameAction.Headlamp or GameAction.Net => new(PadButton.Up),
        GameAction.Drop => new(PadButton.Down),
        GameAction.SwapHands => new(PadButton.Left),
        GameAction.Character or GameAction.Seat => new(PadButton.Right),
        GameAction.Map => new(PadButton.View),

        GameAction.Sit or GameAction.BoatLamp => new(PadButton.A, PadLayer.LB),
        GameAction.DropStack => new(PadButton.B, PadLayer.LB),
        GameAction.Unload => new(PadButton.X, PadLayer.LB),
        GameAction.Lexicon => new(PadButton.Y, PadLayer.LB),
        GameAction.ZoomIn => new(PadButton.Up, PadLayer.LB),
        GameAction.ZoomOut => new(PadButton.Down, PadLayer.LB),
        GameAction.Mark => new(PadButton.Left, PadLayer.LB),
        GameAction.InfoBoard => new(PadButton.Right, PadLayer.LB),
        GameAction.FireMode => new(PadButton.LT, PadLayer.LB),
        GameAction.GunLamp => new(PadButton.RT, PadLayer.LB),
        GameAction.MouseFree => new(PadButton.L3, PadLayer.LB),
        GameAction.Camera => new(PadButton.R3, PadLayer.LB),
        GameAction.Minimap => new(PadButton.View, PadLayer.LB),

        GameAction.Chat => new(PadButton.A, PadLayer.RB),
        GameAction.ChatWindow => new(PadButton.B, PadLayer.RB),
        GameAction.Command => new(PadButton.X, PadLayer.RB),
        GameAction.Macros => new(PadButton.Y, PadLayer.RB),
        GameAction.FlyMode => new(PadButton.Up, PadLayer.RB),
        GameAction.HideUi => new(PadButton.Down, PadLayer.RB),
        GameAction.FlySlower => new(PadButton.Left, PadLayer.RB),
        GameAction.FlyFaster => new(PadButton.Right, PadLayer.RB),
        GameAction.FlySlowerFine => new(PadButton.LT, PadLayer.RB),
        GameAction.FlyFasterFine => new(PadButton.RT, PadLayer.RB),
        GameAction.Hints => new(PadButton.L3, PadLayer.RB),
        GameAction.BlockInfo => new(PadButton.R3, PadLayer.RB),
        GameAction.Screenshot => new(PadButton.View, PadLayer.RB),

        // Beide Schultertasten: die zehn Plätze der Leiste im Uhrzeigersinn, erst das Steuerkreuz, dann die vier Knöpfe rechts, dann die Trigger
        GameAction.Slot1 => new(PadButton.Up, PadLayer.Both),
        GameAction.Slot2 => new(PadButton.Right, PadLayer.Both),
        GameAction.Slot3 => new(PadButton.Down, PadLayer.Both),
        GameAction.Slot4 => new(PadButton.Left, PadLayer.Both),
        GameAction.Slot5 => new(PadButton.Y, PadLayer.Both),
        GameAction.Slot6 => new(PadButton.B, PadLayer.Both),
        GameAction.Slot7 => new(PadButton.A, PadLayer.Both),
        GameAction.Slot8 => new(PadButton.X, PadLayer.Both),
        GameAction.Slot9 => new(PadButton.LT, PadLayer.Both),
        GameAction.Slot10 => new(PadButton.RT, PadLayer.Both),
        GameAction.PlayerList => new(PadButton.L3, PadLayer.Both),
        GameAction.Gestures => new(PadButton.R3, PadLayer.Both),
        GameAction.BigScreenshot => new(PadButton.View, PadLayer.Both),
        _ => default,
    };

    /// <summary>
    /// Die Schultertasten und View wirken allein erst beim Loslassen: Vorher weiß niemand, ob noch ein Knopf dazukommt oder View gehalten wird. Was man hält
    /// (Abbauen, Schleichen), kann dort deshalb nicht liegen.
    /// </summary>
    public static bool Late(PadBind bind) => bind.Button is PadButton.LB or PadButton.RB || bind is { Button: PadButton.View, Layer: PadLayer.None };
}

/// <summary>Die Belegungen eines Spielers am Gamepad, gebaut wie <see cref="KeyBindings"/>.</summary>
public sealed class PadBindings
{
    private readonly PadBind[] _binds = [.. KeyActions.All.Select(a => PadTable.Default(a.Action))];

    public PadBind this[GameAction action] => _binds[(int)action];

    public static bool CanBind(GameAction action, PadBind bind)
    {
        if (PadTable.OnStick(action)) return false;
        if (bind.Button is <= PadButton.None or >= PadButton.Menu) return false;
        if (bind.Button is PadButton.LB or PadButton.RB && bind.Layer != PadLayer.None) return false; // sie sind selbst die Ebene
        return !(KeyActions.Of(action).Held && action != GameAction.MouseFree && PadTable.Late(bind)); // „Mauszeiger frei“ schaltet am Gamepad um
    }

    /// <summary>Legt die Aktion um; falsch, wenn das nicht geht.</summary>
    public bool Set(GameAction action, PadBind bind)
    {
        if (!CanBind(action, bind)) return false;
        _binds[(int)action] = bind;
        return true;
    }

    public bool IsDefault(GameAction action) => this[action] == PadTable.Default(action);

    public int Changed => KeyActions.All.Count(a => !IsDefault(a.Action));

    public void Reset(GameAction action) => _binds[(int)action] = PadTable.Default(action);

    public void ResetAll()
    {
        foreach (var a in KeyActions.All) Reset(a.Action);
    }

    /// <summary>Aus der Datei: <paramref name="value"/> gibt zu einem Namen den Eintrag oder null. Unbekanntes und Kaputtes bleibt bei der Vorgabe.</summary>
    public static PadBindings Read(Func<string, string?> value)
    {
        var binds = new PadBindings();
        foreach (var a in KeyActions.All)
            if (PadBind.Read(value(a.Id)) is { } bind) binds.Set(a.Action, bind);
        return binds;
    }

    /// <summary>Die Aktionen, die mit demselben Knopf im selben Zusammenhang stören.</summary>
    public IEnumerable<GameAction> Clashes(GameAction action)
    {
        var info = KeyActions.Of(action);
        var bind = this[action];
        if (bind.Button == PadButton.None) yield break;
        foreach (var other in KeyActions.All)
            if (other.Action != action && (other.Where & info.Where) != 0 && this[other.Action] == bind && (info.Shares is null || other.Shares != info.Shares))
                yield return other.Action;
    }
}

/// <summary>
/// Ein Druck am Gamepad reist als Tastendruck mit einer eigenen Nummer durchs Spiel: So nehmen ihn alle Stellen an, die heute eine Taste nehmen, und keine
/// verwechselt ihn mit einer. Die Nummer meint einen Knopf samt Ebene oder, aus dem Fenster „Aktionen“, gleich eine Aktion.
/// </summary>
public static class PadCodes
{
    private const int Buttons = 0x600000, Actions = 0x610000, End = 0x620000;

    public static int Of(PadBind bind) => Buttons | (int)bind.Layer << 8 | (int)bind.Button;

    public static int Of(GameAction action) => Actions | (int)action;

    public static bool Is(int code) => code is >= Buttons and < End;

    /// <summary>Meint diese Nummer diese Aktion?</summary>
    public static bool Matches(int code, GameAction action, PadBindings binds) =>
        code >= Actions ? code - Actions == (int)action : binds[action].Button != PadButton.None && Of(binds[action]) == code;
}
