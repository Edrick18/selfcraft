namespace Selfcraft.Core.Client;

/// <summary>Alles, was man auf eine Taste oder Maustaste legen kann. In settings.cfg steht der Name kleingeschrieben, die Reihenfolge ist die im Reiter „Tasten“.</summary>
public enum GameAction
{
    Forward, Back, Left, Right, Jump, Sneak, Sprint,
    FlyMode, FlySlower, FlyFaster, FlySlowerFine, FlyFasterFine, // Kreativmodus
    Attack, Use, PickBlock, ToolMode, Headlamp, SwapHands, Mark, Sit, MouseFree,
    Inventory, Character, Drop, DropStack, Slot1, Slot2, Slot3, Slot4, Slot5, Slot6, Slot7, Slot8, Slot9, Slot10, NextSlot, PrevSlot, Bag1, Bag2, Bag3, Bag4, Sort, RepeatRecipe,
    Reload, Unload, FireMode, GunLamp,
    Hold, Seat, Net, BoatLamp,
    Map, Minimap, InfoBoard, Lexicon, Chat, ChatAlt, Debug,
    ChatWindow, Command, ClientCommand, Macros, Camera, ZoomIn, ZoomOut, HideUi, Coordinates, BlockInfo, Hints, Fullscreen, Screenshot, BigScreenshot,
    PhotoMode,
    PlayerList, Gestures, // zusammen spielen
}

/// <summary>Mit welchen Zusatztasten eine Belegung gedrückt wird.</summary>
[Flags]
public enum BindMods : byte { None = 0, Shift = 1, Ctrl = 2, Alt = 4 }

/// <summary>Wo eine Aktion gilt. Nur Aktionen, die sich hier überschneiden, kommen sich mit derselben Taste in die Quere.</summary>
[Flags]
public enum BindWhere : byte { Foot = 1, Boat = 2, Wagon = 4, Window = 8, Moving = Foot | Boat | Wagon, Everywhere = Moving | Window }

/// <summary>Tastennummern, wie Godot sie zählt (Taste nach ihrem Platz), und Maustasten.</summary>
public static class KeyCodes
{
    public const int Space = 32, Escape = 4194305, Tab = 4194306, Backspace = 4194308, Enter = 4194309, KpEnter = 4194310, Insert = 4194311, Delete = 4194312,
        Home = 4194317, End = 4194318, Left = 4194319, Up = 4194320, Right = 4194321, Down = 4194322, PageUp = 4194323, PageDown = 4194324,
        Shift = 4194325, Ctrl = 4194326, Meta = 4194327, Alt = 4194328, CapsLock = 4194329, F1 = 4194332, F2 = 4194333, F3 = 4194334, F4 = 4194335, F5 = 4194336,
        F6 = 4194337, F7 = 4194338, F11 = 4194342, F12 = 4194343, F35 = 4194366,
        Menu = 4194370, KpMultiply = 4194433, KpDivide = 4194434, KpSubtract = 4194435, KpPeriod = 4194436, KpAdd = 4194437, Kp0 = 4194438, Kp9 = 4194447;

    public const int MouseLeft = 1, MouseRight = 2, MouseMiddle = 3, WheelUp = 4, WheelDown = 5, WheelLeft = 6, WheelRight = 7, MouseBack = 8, MouseForward = 9;

    /// <summary>Über dieser Nummer steht ein Zeichen statt eines Platzes: die Taste, die es auf der Tastatur des Spielers schreibt („/“ liegt überall woanders).</summary>
    public const int CharFirst = 0x800000;

    public static int Char(char sign) => CharFirst | sign;

    public static bool IsChar(int code) => code >= CharFirst;

    /// <summary>Die Eingabetaste am Ziffernblock zählt wie die große.</summary>
    public static int Normal(int code) => code == KpEnter ? Enter : code;

    public static bool IsWheel(int button) => button is >= WheelUp and <= WheelRight;

    public static BindMods ModOf(int code) => code switch { Shift => BindMods.Shift, Ctrl => BindMods.Ctrl, Alt => BindMods.Alt, _ => BindMods.None };
}

/// <summary>Eine Belegung: eine Taste oder Maustaste, dazu vielleicht Zusatztasten („Strg+Q“).</summary>
public readonly record struct KeyBind(bool Mouse, int Code, BindMods Mods = BindMods.None)
{
    public static KeyBind Key(int code, BindMods mods = BindMods.None) => new(false, code, mods);

    public static KeyBind Button(int button, BindMods mods = BindMods.None) => new(true, button, mods);

    /// <summary>So steht sie in der Datei: „k81“, „ctrl+k81“, „m3“.</summary>
    public string Write()
    {
        var text = new System.Text.StringBuilder();
        foreach (var mod in new[] { BindMods.Ctrl, BindMods.Shift, BindMods.Alt })
            if (Mods.HasFlag(mod)) text.Append(mod.ToString().ToLowerInvariant()).Append('+');
        return text.Append(Mouse ? 'm' : 'k').Append(Code).ToString();
    }

    /// <summary>Liest <see cref="Write"/>; Unsinn gibt null.</summary>
    public static KeyBind? Read(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var parts = text.Split('+');
        var mods = BindMods.None;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            var mod = parts[i] switch { "ctrl" => BindMods.Ctrl, "shift" => BindMods.Shift, "alt" => BindMods.Alt, _ => BindMods.None };
            if (mod == BindMods.None) return null;
            mods |= mod;
        }
        string last = parts[^1];
        if (last.Length < 2 || last[0] is not ('k' or 'm') || !int.TryParse(last.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int code)) return null;
        return new KeyBind(last[0] == 'm', code, mods);
    }
}

/// <summary>
/// Eine Aktion der Tabelle. <paramref name="Held"/>: Sie wirkt, solange die Taste unten ist, sonst einmal je Druck. <paramref name="Shares"/>: Aktionen mit
/// demselben Wort dürfen auf derselben Taste liegen, das Spiel entscheidet selbst, welche gemeint ist. <paramref name="Note"/>: was sonst noch an der Taste
/// hängt, für die Erklärung der Zeile.
/// </summary>
public sealed record ActionInfo(GameAction Action, string Group, string Name, KeyBind Default, BindWhere Where, bool Held = false, string? Shares = null, string? Note = null)
{
    /// <summary>Ihr Name in settings.cfg.</summary>
    public string Id => Action.ToString().ToLowerInvariant();
}

/// <summary>Die Tabelle aller Aktionen. Das Spiel fragt jede Taste über sie ab, der Reiter „Tasten“ und das Lexikon lesen sie.</summary>
public static class KeyActions
{
    public const string Movement = "Bewegung", Doing = "Handeln", Pack = "Inventar und Leiste", Weapons = "Waffen", Vehicles = "Boot und Wagen", Views = "Anzeigen";

    public static IReadOnlyList<ActionInfo> All { get; } = Build();

    public static ActionInfo Of(GameAction action) => All[(int)action];

    private static ActionInfo[] Build()
    {
        var list = new List<ActionInfo>();
        void Add(GameAction action, string group, string name, KeyBind normal, BindWhere where, bool held = false, string? shares = null, string? note = null)
        {
            if ((int)action != list.Count) throw new InvalidOperationException($"Aktion {action} steht an der falschen Stelle der Tabelle");
            list.Add(new ActionInfo(action, group, name, normal, where, held, shares, note));
        }

        Add(GameAction.Forward, Movement, "Vorwärts", KeyBind.Key('W'), BindWhere.Moving, held: true);
        Add(GameAction.Back, Movement, "Rückwärts", KeyBind.Key('S'), BindWhere.Moving, held: true);
        Add(GameAction.Left, Movement, "Nach links", KeyBind.Key('A'), BindWhere.Moving, held: true);
        Add(GameAction.Right, Movement, "Nach rechts", KeyBind.Key('D'), BindWhere.Moving, held: true);
        Add(GameAction.Jump, Movement, "Springen, Segel", KeyBind.Key(KeyCodes.Space), BindWhere.Moving, held: true);
        Add(GameAction.Sneak, Movement, "Schleichen, aussteigen", KeyBind.Key(KeyCodes.Shift), BindWhere.Moving, held: true);
        Add(GameAction.Sprint, Movement, "Rennen", KeyBind.Key(KeyCodes.Ctrl), BindWhere.Moving, held: true,
            note: "Beim Benutzen mitgehalten: mehr auf einmal, mit dem Eimer nur ein Liter.");
        // Kreativmodus wie in Vintage Story
        Add(GameAction.FlyMode, Movement, "Flugart wechseln", KeyBind.Key(KeyCodes.F3), BindWhere.Foot, note: "Zweimal Springen schaltet das Fliegen ebenfalls an und aus.");
        Add(GameAction.FlySlower, Movement, "Kreativ: langsamer", KeyBind.Key(KeyCodes.F1), BindWhere.Foot);
        Add(GameAction.FlyFaster, Movement, "Kreativ: schneller", KeyBind.Key(KeyCodes.F2), BindWhere.Foot);
        Add(GameAction.FlySlowerFine, Movement, "Kreativ: etwas langsamer", KeyBind.Key(KeyCodes.F1, BindMods.Shift), BindWhere.Foot);
        Add(GameAction.FlyFasterFine, Movement, "Kreativ: etwas schneller", KeyBind.Key(KeyCodes.F2, BindMods.Shift), BindWhere.Foot);

        Add(GameAction.Attack, Doing, "Abbauen, schlagen", KeyBind.Button(KeyCodes.MouseLeft), BindWhere.Moving, held: true);
        Add(GameAction.Use, Doing, "Benutzen, setzen", KeyBind.Button(KeyCodes.MouseRight), BindWhere.Moving, held: true);
        Add(GameAction.PickBlock, Doing, "Block holen", KeyBind.Button(KeyCodes.MouseMiddle), BindWhere.Foot);
        Add(GameAction.ToolMode, Doing, "Werkzeugmodus, Umbau", KeyBind.Key('F'), BindWhere.Foot, shares: "f");
        Add(GameAction.Headlamp, Doing, "Stirnlampe", KeyBind.Key('F'), BindWhere.Foot, shares: "f");
        Add(GameAction.SwapHands, Doing, "Nebenhand tauschen", KeyBind.Key('X'), BindWhere.Everywhere);
        Add(GameAction.Mark, Doing, "Marker setzen", KeyBind.Key('N'), BindWhere.Moving);
        Add(GameAction.Sit, Doing, "Hinsetzen, aufstehen", KeyBind.Key('G'), BindWhere.Foot);
        Add(GameAction.MouseFree, Doing, "Mauszeiger frei", KeyBind.Key(KeyCodes.Alt), BindWhere.Moving, held: true,
            note: "Solange du sie hältst, zielt alles auf den Mauszeiger.");

        Add(GameAction.Inventory, Pack, "Inventar", KeyBind.Key('E'), BindWhere.Everywhere);
        // Im Boot wechselt C den Platz; in offenen Fenstern gilt die Taste auch dort
        Add(GameAction.Character, Pack, "Charakterfenster", KeyBind.Key('C'), BindWhere.Foot | BindWhere.Wagon | BindWhere.Window);
        Add(GameAction.Drop, Pack, "Wegwerfen", KeyBind.Key('Q'), BindWhere.Everywhere);
        Add(GameAction.DropStack, Pack, "Stapel wegwerfen", KeyBind.Key('Q', BindMods.Ctrl), BindWhere.Everywhere);
        for (int i = 0; i < 10; i++) Add(GameAction.Slot1 + i, Pack, $"Leistenplatz {i + 1}", KeyBind.Key('0' + (i + 1) % 10), BindWhere.Everywhere);
        Add(GameAction.NextSlot, Pack, "Nächster Platz", KeyBind.Button(KeyCodes.WheelDown), BindWhere.Moving);
        Add(GameAction.PrevSlot, Pack, "Voriger Platz", KeyBind.Button(KeyCodes.WheelUp), BindWhere.Moving);
        for (int i = 0; i < 4; i++) Add(GameAction.Bag1 + i, Pack, $"Taschenplatz {i + 1}", KeyBind.Key('1' + i, BindMods.Ctrl), BindWhere.Moving);
        Add(GameAction.Sort, Pack, "Sortieren", KeyBind.Button(KeyCodes.MouseMiddle), BindWhere.Window);
        Add(GameAction.RepeatRecipe, Pack, "Rezept wiederholen", KeyBind.Key('R'), BindWhere.Window);

        Add(GameAction.Reload, Weapons, "Waffe laden", KeyBind.Key('R'), BindWhere.Foot, held: true);
        Add(GameAction.Unload, Weapons, "Waffe entladen", KeyBind.Key('R', BindMods.Shift), BindWhere.Foot);
        Add(GameAction.FireMode, Weapons, "Feuerart wechseln", KeyBind.Key('B'), BindWhere.Moving);
        Add(GameAction.GunLamp, Weapons, "Waffenlampe", KeyBind.Key('V'), BindWhere.Moving);

        Add(GameAction.Hold, Vehicles, "Laderaum, Feuer, Ballast", KeyBind.Key('R'), BindWhere.Boat | BindWhere.Wagon);
        Add(GameAction.Seat, Vehicles, "Platz wechseln", KeyBind.Key('C'), BindWhere.Boat);
        Add(GameAction.Net, Vehicles, "Netz, Anker auswerfen", KeyBind.Key('F'), BindWhere.Boat);
        Add(GameAction.BoatLamp, Vehicles, "Bootslampe", KeyBind.Key('L'), BindWhere.Boat);

        Add(GameAction.Map, Views, "Karte", KeyBind.Key('M'), BindWhere.Moving);
        Add(GameAction.Minimap, Views, "Kleine Karte", KeyBind.Key(KeyCodes.F6), BindWhere.Moving);
        Add(GameAction.InfoBoard, Views, "Info-Tafel", KeyBind.Key('I'), BindWhere.Moving);
        Add(GameAction.Lexicon, Views, "Lexikon", KeyBind.Key('H'), BindWhere.Everywhere);
        Add(GameAction.Chat, Views, "Chat", KeyBind.Key('T'), BindWhere.Moving);
        Add(GameAction.ChatAlt, Views, "Chat, zweite Taste", KeyBind.Key(KeyCodes.Enter), BindWhere.Moving);
        Add(GameAction.Debug, Views, "Anzeigedaten", KeyBind.Key(KeyCodes.F3, BindMods.Ctrl), BindWhere.Moving);
        Add(GameAction.ChatWindow, Views, "Chat ein und aus", KeyBind.Key(KeyCodes.Tab), BindWhere.Moving);
        Add(GameAction.Command, Views, "Befehl tippen", KeyBind.Key(KeyCodes.Char('/')), BindWhere.Moving);
        Add(GameAction.ClientCommand, Views, "Eigener Befehl tippen", KeyBind.Key(KeyCodes.Char('.')), BindWhere.Moving);
        Add(GameAction.Macros, Views, "Makros", KeyBind.Key('M', BindMods.Ctrl), BindWhere.Moving);
        Add(GameAction.Camera, Views, "Kamera wechseln", KeyBind.Key(KeyCodes.F5), BindWhere.Moving);
        Add(GameAction.ZoomIn, Views, "Kamera näher", KeyBind.Key(KeyCodes.Char('+')), BindWhere.Moving);
        Add(GameAction.ZoomOut, Views, "Kamera weiter weg", KeyBind.Key(KeyCodes.Char('-')), BindWhere.Moving);
        Add(GameAction.HideUi, Views, "Oberfläche ausblenden", KeyBind.Key(KeyCodes.F4), BindWhere.Moving);
        Add(GameAction.Coordinates, Views, "Koordinaten", KeyBind.Key('V', BindMods.Ctrl), BindWhere.Moving);
        Add(GameAction.BlockInfo, Views, "Blockinfo", KeyBind.Key('B', BindMods.Ctrl), BindWhere.Moving);
        Add(GameAction.Hints, Views, "Bedienhinweise", KeyBind.Key('N', BindMods.Ctrl), BindWhere.Moving);
        Add(GameAction.Fullscreen, Views, "Vollbild", KeyBind.Key(KeyCodes.F11), BindWhere.Everywhere);
        Add(GameAction.Screenshot, Views, "Bildschirmfoto", KeyBind.Key(KeyCodes.F12), BindWhere.Everywhere);
        Add(GameAction.BigScreenshot, Views, "Foto doppelt so groß", KeyBind.Key(KeyCodes.F12, BindMods.Ctrl), BindWhere.Everywhere);
        Add(GameAction.PhotoMode, Views, "Fotomodus", KeyBind.Key(KeyCodes.F7), BindWhere.Moving, note: "Eine freie Kamera um dich herum; Esc beendet ihn.");
        Add(GameAction.PlayerList, Views, "Spielerliste", KeyBind.Key('P'), BindWhere.Moving, held: true, note: "Zu sehen, solange du sie hältst.");
        Add(GameAction.Gestures, Views, "Gesten", KeyBind.Key('J'), BindWhere.Moving, held: true, note: "Halten, mit der Maus auf eine Geste zeigen und loslassen.");
        return [.. list];
    }
}

/// <summary>Die Belegungen eines Spielers. Was nicht geändert wurde, ist die Vorgabe aus <see cref="KeyActions"/>.</summary>
public sealed class KeyBindings
{
    private readonly KeyBind[] _binds = [.. KeyActions.All.Select(a => a.Default)];

    public KeyBind this[GameAction action] => _binds[(int)action];

    /// <summary>Darf diese Aktion dorthin? Esc bleibt fest; was man hält, liegt nicht auf dem Mausrad.</summary>
    public static bool CanBind(GameAction action, KeyBind bind)
    {
        if ((bind.Mods & ~(BindMods.Shift | BindMods.Ctrl | BindMods.Alt)) != 0) return false;
        if (bind.Mouse) return bind.Code is >= KeyCodes.MouseLeft and <= KeyCodes.MouseForward && !(KeyActions.Of(action).Held && KeyCodes.IsWheel(bind.Code));
        return bind.Code >= KeyCodes.Space && bind.Code != KeyCodes.Escape && bind.Code <= 0xFFFFFF && (bind.Mods & KeyCodes.ModOf(bind.Code)) == 0;
    }

    /// <summary>Legt die Aktion um; falsch, wenn das nicht geht.</summary>
    public bool Set(GameAction action, KeyBind bind)
    {
        if (!bind.Mouse) bind = bind with { Code = KeyCodes.Normal(bind.Code) };
        if (!CanBind(action, bind)) return false;
        _binds[(int)action] = bind;
        return true;
    }

    public bool IsDefault(GameAction action) => this[action] == KeyActions.Of(action).Default;

    public int Changed => KeyActions.All.Count(a => !IsDefault(a.Action));

    public void Reset(GameAction action) => _binds[(int)action] = KeyActions.Of(action).Default;

    public void ResetAll()
    {
        foreach (var a in KeyActions.All) Reset(a.Action);
    }

    /// <summary>Aus der Datei: <paramref name="value"/> gibt zu einem Namen den Eintrag oder null. Unbekanntes und Kaputtes bleibt bei der Vorgabe.</summary>
    public static KeyBindings Read(Func<string, string?> value)
    {
        var binds = new KeyBindings();
        foreach (var a in KeyActions.All)
            if (KeyBind.Read(value(a.Id)) is { } bind) binds.Set(a.Action, bind);
        return binds;
    }

    /// <summary>Die Aktionen, die mit derselben Belegung im selben Zusammenhang stören.</summary>
    public IEnumerable<GameAction> Clashes(GameAction action)
    {
        var info = KeyActions.Of(action);
        var bind = this[action];
        foreach (var other in KeyActions.All)
            if (other.Action != action && (other.Where & info.Where) != 0 && this[other.Action] == bind && (info.Shares is null || other.Shares != info.Shares))
                yield return other.Action;
    }

    /// <summary>
    /// Gilt ein Druck auf diese Taste dieser Aktion? Ihre Zusatztasten müssen unten sein; weitere stören nicht, außer eine Aktion am selben Ort verlangt sie
    /// (Strg+Q wirft den Stapel und nicht auch noch ein Stück). <paramref name="at"/> ist der Ort, sonst alle, an denen die Aktion gilt.
    /// </summary>
    public bool Matches(GameAction action, bool mouse, int code, BindMods down, BindWhere? at = null)
    {
        var bind = this[action];
        if (!mouse) code = KeyCodes.Normal(code);
        if (bind.Mouse != mouse || bind.Code != code || (bind.Mods & down) != bind.Mods) return false;
        var where = at ?? KeyActions.Of(action).Where;
        foreach (var other in KeyActions.All)
        {
            var o = this[other.Action];
            if (other.Action != action && (other.Where & where) != 0 && o.Mouse == mouse && o.Code == code && o.Mods != bind.Mods && (o.Mods & down) == o.Mods && (o.Mods & bind.Mods) == bind.Mods)
                return false;
        }
        return true;
    }
}
