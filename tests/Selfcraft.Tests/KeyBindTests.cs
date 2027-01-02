using System.Text.RegularExpressions;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Language;

namespace Selfcraft.Tests;

/// <summary>Tasten frei belegen: die Tabelle, das Speichern, welcher Druck welche Aktion ist, die Namen und dass im Spiel nichts an der Tabelle vorbei fragt.</summary>
public static class KeyBindTests
{
    private static KeyBind K(int code, BindMods mods = BindMods.None) => KeyBind.Key(code, mods);

    private static KeyBind M(int button) => KeyBind.Button(button);

    [Test]
    public static void TheTableIsSound()
    {
        var all = KeyActions.All;
        Assert.Equal(Enum.GetValues<GameAction>().Length, all.Count, "jede Aktion steht in der Tabelle");
        for (int i = 0; i < all.Count; i++) Assert.Equal((GameAction)i, all[i].Action, $"Platz {i}");
        Assert.Equal(all.Count, all.Select(a => a.Id).Distinct().Count(), "Namen in der Datei einmalig");
        Assert.Equal(all.Count, all.Select(a => a.Name).Distinct().Count(), "Namen im Fenster einmalig");
        var binds = new KeyBindings();
        foreach (var a in all)
        {
            Assert.True(a.Name.Length is > 0 and <= 24, $"{a.Action}: Name „{a.Name}“");
            Assert.True(KeyBindings.CanBind(a.Action, a.Default), $"{a.Action}: die Vorgabe darf dorthin");
            Assert.Equal("", string.Join(", ", binds.Clashes(a.Action)), $"{a.Action}: die Vorgaben stören sich nicht");
        }
        // Was zusammengehört, steht beisammen
        var runs = all.Select(a => a.Group).Aggregate(new List<string>(), (list, g) => { if (list.LastOrDefault() != g) list.Add(g); return list; });
        Assert.Equal(runs.Count, runs.Distinct().Count(), "jede Gruppe einmal am Stück");
    }

    /// <summary>Die Vorgaben sind die Tasten, die bisher fest im Spiel standen.</summary>
    [Test]
    public static void DefaultsAreTheOldKeys()
    {
        var binds = new KeyBindings();
        var old = new (GameAction, KeyBind)[]
        {
            (GameAction.Forward, K('W')), (GameAction.Back, K('S')), (GameAction.Left, K('A')), (GameAction.Right, K('D')),
            (GameAction.Jump, K(KeyCodes.Space)), (GameAction.Sneak, K(KeyCodes.Shift)), (GameAction.Sprint, K(KeyCodes.Ctrl)),
            (GameAction.Attack, M(KeyCodes.MouseLeft)), (GameAction.Use, M(KeyCodes.MouseRight)), (GameAction.PickBlock, M(KeyCodes.MouseMiddle)),
            (GameAction.ToolMode, K('F')), (GameAction.Headlamp, K('F')), (GameAction.SwapHands, K('X')), (GameAction.Mark, K('N')),
            (GameAction.Inventory, K('E')), (GameAction.Drop, K('Q')), (GameAction.DropStack, K('Q', BindMods.Ctrl)),
            (GameAction.Slot1, K('1')), (GameAction.Slot9, K('9')), (GameAction.Slot10, K('0')),
            (GameAction.NextSlot, M(KeyCodes.WheelDown)), (GameAction.PrevSlot, M(KeyCodes.WheelUp)),
            (GameAction.Bag1, K('1', BindMods.Ctrl)), (GameAction.Bag4, K('4', BindMods.Ctrl)),
            (GameAction.Sort, M(KeyCodes.MouseMiddle)), (GameAction.RepeatRecipe, K('R')),
            (GameAction.Reload, K('R')), (GameAction.Unload, K('R', BindMods.Shift)), (GameAction.FireMode, K('B')), (GameAction.GunLamp, K('V')),
            (GameAction.Hold, K('R')), (GameAction.Seat, K('C')), (GameAction.Net, K('F')), (GameAction.BoatLamp, K('L')),
            (GameAction.Map, K('M')), (GameAction.Minimap, K(KeyCodes.F6)), (GameAction.InfoBoard, K('I')), (GameAction.Lexicon, K('H')),
            (GameAction.Chat, K('T')), (GameAction.ChatAlt, K(KeyCodes.Enter)), (GameAction.Debug, K(KeyCodes.F3, BindMods.Ctrl)), // F3 gehört wie in Vintage Story der Flugart
            (GameAction.FlyMode, K(KeyCodes.F3)), (GameAction.FlySlower, K(KeyCodes.F1)), (GameAction.FlyFaster, K(KeyCodes.F2)),
            (GameAction.FlySlowerFine, K(KeyCodes.F1, BindMods.Shift)), (GameAction.FlyFasterFine, K(KeyCodes.F2, BindMods.Shift)),
        };
        foreach (var (action, bind) in old) Assert.Equal(bind, binds[action], action.ToString());
    }

    /// <summary>Die neuen Tasten liegen, wo Vintage Story sie hat; F1 bis F3 gehören dem Kreativmodus.</summary>
    [Test]
    public static void NewKeysLieWhereVintageStoryHasThem()
    {
        var binds = new KeyBindings();
        var expected = new (GameAction, KeyBind)[]
        {
            (GameAction.Sit, K('G')), (GameAction.MouseFree, K(KeyCodes.Alt)), (GameAction.ChatWindow, K(KeyCodes.Tab)), (GameAction.Command, K(KeyCodes.Char('/'))),
            (GameAction.ClientCommand, K(KeyCodes.Char('.'))), (GameAction.Macros, K('M', BindMods.Ctrl)), (GameAction.Camera, K(KeyCodes.F5)),
            (GameAction.ZoomIn, K(KeyCodes.Char('+'))), (GameAction.ZoomOut, K(KeyCodes.Char('-'))), (GameAction.HideUi, K(KeyCodes.F4)),
            (GameAction.Coordinates, K('V', BindMods.Ctrl)), (GameAction.BlockInfo, K('B', BindMods.Ctrl)), (GameAction.Hints, K('N', BindMods.Ctrl)),
            (GameAction.Fullscreen, K(KeyCodes.F11)), (GameAction.Screenshot, K(KeyCodes.F12)), (GameAction.BigScreenshot, K(KeyCodes.F12, BindMods.Ctrl)),
        };
        foreach (var (action, bind) in expected) Assert.Equal(bind, binds[action], action.ToString());
        Assert.Equal("/ . + - Strg+F3 Strg+F12", string.Join(' ', new[] { GameAction.Command, GameAction.ClientCommand, GameAction.ZoomIn, GameAction.ZoomOut, GameAction.Debug, GameAction.BigScreenshot }.Select(a => KeyTexts.Of(binds[a]))), "so stehen sie in den Einstellungen");
        foreach (var bind in new[] { K(KeyCodes.Char('/')), K(KeyCodes.Char('.')), K(KeyCodes.Alt), K(KeyCodes.Tab) })
            Assert.Equal((KeyBind?)bind, KeyBind.Read(bind.Write()), bind.Write());
        foreach (var (code, fly) in new[] { (KeyCodes.F1, GameAction.FlySlower), (KeyCodes.F2, GameAction.FlyFaster), (KeyCodes.F3, GameAction.FlyMode) })
            Assert.Equal(fly.ToString(), string.Join(", ", KeyActions.All.Where(a => a.Default == K(code)).Select(a => a.Action)), "F1 bis F3 gehören dem Kreativmodus");
        Assert.Equal(0d, GameOptions.Hints.Default, "Bedienhinweise sind ab Werk aus");
    }

    /// <summary>C öffnet zu Fuß, im Wagen und in Fenstern das Charakterfenster; im Boot bleibt es „Platz wechseln“.</summary>
    [Test]
    public static void TheCharacterKeyLeavesTheBoatSeatAlone()
    {
        var binds = new KeyBindings();
        Assert.Equal(K('C'), binds[GameAction.Character], "Vorgabe C");
        Assert.Equal(binds[GameAction.Seat], binds[GameAction.Character], "dieselbe Taste wie im Boot");
        Assert.Equal(BindWhere.Foot | BindWhere.Wagon | BindWhere.Window, KeyActions.Of(GameAction.Character).Where, "nicht im Boot");
        Assert.Equal(BindWhere.Boat, KeyActions.Of(GameAction.Seat).Where, "nur im Boot");
        Assert.Equal("", string.Join(", ", binds.Clashes(GameAction.Character)), "stört niemanden");
        Assert.Equal("", string.Join(", ", binds.Clashes(GameAction.Seat)), "und der Platz im Boot auch nicht");
    }

    [Test]
    public static void TheFileKeepsWhatWasBoundAndForgetsNonsense()
    {
        foreach (var bind in new[] { K('W'), K('Q', BindMods.Ctrl), K('R', BindMods.Shift | BindMods.Alt), M(3), KeyBind.Button(9, BindMods.Ctrl), K(KeyCodes.F6) })
            Assert.Equal((KeyBind?)bind, KeyBind.Read(bind.Write()), bind.Write());
        foreach (string broken in new[] { "", "k", "x81", "k-1", "k 81", "meta+k81", "ctrl+", "k81+ctrl", "kabc" })
            Assert.True(KeyBind.Read(broken) is null, $"„{broken}“ ist Unsinn");
        var file = new Dictionary<string, string>
        {
            ["forward"] = "k73", ["inventory"] = "m3", ["drop"] = "kaputt", ["map"] = $"k{KeyCodes.Escape}", ["attack"] = "m8", ["use"] = $"m{KeyCodes.WheelUp}",
            ["jump"] = "m99", ["gibtsnicht"] = "k70", ["chat"] = $"k{KeyCodes.KpEnter}",
        };
        var binds = KeyBindings.Read(file.GetValueOrDefault);
        Assert.Equal(K(73), binds[GameAction.Forward], "gespeicherte Taste");
        Assert.Equal(M(3), binds[GameAction.Inventory], "gespeicherte Maustaste");
        Assert.Equal(M(KeyCodes.MouseBack), binds[GameAction.Attack], "seitliche Maustaste");
        Assert.Equal(K('Q'), binds[GameAction.Drop], "Kaputtes: Vorgabe");
        Assert.Equal(K('M'), binds[GameAction.Map], "Esc ist nicht belegbar: Vorgabe");
        Assert.Equal(M(2), binds[GameAction.Use], "Gehaltenes nicht aufs Mausrad");
        Assert.Equal(K(KeyCodes.Space), binds[GameAction.Jump], "Maustaste 99 gibt es nicht");
        Assert.Equal(K(KeyCodes.Enter), binds[GameAction.Chat], "Eingabe am Ziffernblock zählt wie die große");
    }

    [Test]
    public static void OnlySensibleKeysCanBeBound()
    {
        var binds = new KeyBindings();
        Assert.True(!binds.Set(GameAction.Map, K(KeyCodes.Escape)), "Esc bleibt fest");
        Assert.True(!binds.Set(GameAction.Forward, M(KeyCodes.WheelUp)), "laufen nicht auf das Rad");
        Assert.True(binds.Set(GameAction.Drop, M(KeyCodes.WheelDown)), "wegwerfen darf aufs Rad");
        Assert.True(!binds.Set(GameAction.Drop, K(KeyCodes.Ctrl, BindMods.Ctrl)), "Strg+Strg gibt es nicht");
        Assert.True(!binds.Set(GameAction.Drop, K(0)) && !binds.Set(GameAction.Drop, M(0)), "nichts ist keine Taste");
        Assert.Equal(M(KeyCodes.WheelDown), binds[GameAction.Drop], "Abgelehntes ändert nichts");
    }

    [Test]
    public static void ModifiersPickTheAction()
    {
        var binds = new KeyBindings();
        bool Is(GameAction action, int code, BindMods down = BindMods.None, BindWhere? at = null) => binds.Matches(action, false, code, down, at);
        Assert.True(Is(GameAction.Drop, 'Q') && !Is(GameAction.DropStack, 'Q'), "Q: ein Stück");
        Assert.True(Is(GameAction.DropStack, 'Q', BindMods.Ctrl) && !Is(GameAction.Drop, 'Q', BindMods.Ctrl), "Strg+Q: der Stapel");
        Assert.True(Is(GameAction.Drop, 'Q', BindMods.Shift), "Umschalt stört nicht");
        Assert.True(Is(GameAction.Bag1, '1', BindMods.Ctrl) && !Is(GameAction.Slot1, '1', BindMods.Ctrl), "Strg+1: Taschenplatz, nicht Leiste");
        Assert.True(Is(GameAction.Slot5, '5', BindMods.Ctrl), "Strg+5: beim Rennen wählt 5 den Platz");
        Assert.True(Is(GameAction.Slot1, '1', BindMods.Ctrl, BindWhere.Window), "in einem Fenster gibt es keine Taschenplätze auf Strg+1");
        Assert.True(Is(GameAction.Unload, 'R', BindMods.Shift), "Umschalt+R entlädt");
        Assert.True(!Is(GameAction.Unload, 'R'), "R allein entlädt nicht");
        Assert.True(Is(GameAction.Hold, 'R', BindMods.Shift), "im Boot öffnet auch Umschalt+R den Laderaum");
        Assert.True(Is(GameAction.ChatAlt, KeyCodes.KpEnter), "Eingabe am Ziffernblock");
        Assert.True(!binds.Matches(GameAction.Forward, true, 'W', BindMods.None), "eine Maustaste ist keine Taste");
        Assert.True(binds.Matches(GameAction.Attack, true, KeyCodes.MouseLeft, BindMods.Shift), "Umschalt + Linksklick bleibt Schlagen");
    }

    [Test]
    public static void ClashesOnlyWhereBothApply()
    {
        var binds = new KeyBindings();
        binds.Set(GameAction.Jump, K('E'));
        Assert.Equal("Inventory", string.Join(", ", binds.Clashes(GameAction.Jump)), "Springen auf E");
        Assert.Equal("Jump", string.Join(", ", binds.Clashes(GameAction.Inventory)), "und von der anderen Seite");
        binds.ResetAll();
        binds.Set(GameAction.Map, K('R'));
        Assert.Equal("Reload, Hold", string.Join(", ", binds.Clashes(GameAction.Map)), "R zu Fuß und im Boot, nicht im Fenster");
        binds.ResetAll();
        binds.Set(GameAction.Headlamp, K('L'));
        Assert.Equal("", string.Join(", ", binds.Clashes(GameAction.Headlamp)), "L zu Fuß stört die Bootslampe nicht");
        binds.Set(GameAction.Headlamp, K('F'));
        Assert.Equal("", string.Join(", ", binds.Clashes(GameAction.ToolMode)), "Werkzeugmodus und Stirnlampe teilen sich F mit Absicht");
    }

    [Test]
    public static void ResetPutsTheDefaultsBack()
    {
        var binds = new KeyBindings();
        Assert.Equal(0, binds.Changed, "am Anfang nichts geändert");
        binds.Set(GameAction.Forward, K('I'));
        binds.Set(GameAction.Back, K('K'));
        Assert.Equal(2, binds.Changed, "zwei geändert");
        binds.Reset(GameAction.Forward);
        Assert.True(binds.IsDefault(GameAction.Forward) && !binds.IsDefault(GameAction.Back), "nur die eine zurück");
        binds.ResetAll();
        Assert.Equal(0, binds.Changed, "alle zurück");
    }

    [Test]
    public static void NamesFollowTheBindings()
    {
        var before = KeyTexts.Bindings;
        try
        {
            var binds = new KeyBindings();
            KeyTexts.Use(binds);
            Assert.Equal("Strg+Q", KeyTexts.Of(GameAction.DropStack), "Kombination");
            Assert.Equal("Linke Maustaste", KeyTexts.Of(GameAction.Attack), "Maustaste");
            Assert.Equal("Leertaste", KeyTexts.Of(GameAction.Jump), "Sondertaste");
            Assert.Equal("F6", KeyTexts.Of(GameAction.Minimap), "Funktionstaste");
            Assert.Equal("0", KeyTexts.Short(GameAction.Slot10), "Ecke eines Felds");
            Assert.Equal("W A S D", KeyTexts.Fill("~forward~ ~left~ ~back~ ~right~"), "laufen");
            Assert.Equal("1 bis 9 und 0, Mausrad", KeyTexts.Fill("~slots~, ~wheel~"), "Leiste");
            Assert.Equal("Strg+1 bis 4", KeyTexts.Fill("~bags~"), "Taschen");
            Assert.Equal("~gibtsnicht~", KeyTexts.Fill("~gibtsnicht~"), "Unbekanntes bleibt");
            int version = KeyTexts.Version;
            binds.Set(GameAction.Forward, K('I'));
            binds.Set(GameAction.Slot1, K('P'));
            KeyTexts.Changed();
            Assert.True(KeyTexts.Version > version, "Fassung steigt");
            Assert.Equal("I", KeyTexts.Fill("~forward~"), "neu belegt");
            Assert.Equal("P, 2, 3, 4, 5, 6, 7, 8, 9, 0", KeyTexts.Fill("~slots~"), "Leiste einzeln");
            binds.Set(GameAction.SwapHands, KeyBind.Button(KeyCodes.MouseBack));
            Assert.Equal("M4", KeyTexts.Short(GameAction.SwapHands), "Maustaste in der Ecke, so gezählt wie in ihrem Namen");
            Lang.Use(GameLanguage.English);
            Assert.Equal("Ctrl+Q", KeyTexts.Of(GameAction.DropStack), "englisch");
            Assert.Equal("Left mouse button", KeyTexts.Of(GameAction.Attack), "englische Maustaste");
        }
        finally
        {
            Lang.Use(GameLanguage.German);
            KeyTexts.Use(before);
        }
    }

    /// <summary>Die Seite „Steuerung“ nennt, was gerade gilt, in beiden Sprachen, und die Suche findet es.</summary>
    [Test]
    public static void TheControlsPageNamesTheCurrentKeys()
    {
        var before = KeyTexts.Bindings;
        try
        {
            var binds = new KeyBindings();
            KeyTexts.Use(binds);
            var page = Lexicon.Find("guide:steuerung")!;
            string Read() => string.Join("\n", page.Parts.SelectMany(p => p.Lines).Where(l => !l.StartsWith("guide:", StringComparison.Ordinal)).Select(l => Lexicon.Say(page, l)));
            string german = Read();
            Assert.True(!german.Contains('~'), "kein Name bleibt stehen");
            Assert.True(german.Contains("W A S D|laufen") && german.Contains("Leertaste|springen") && german.Contains("Strg+Q den ganzen Stapel"), german);
            binds.Set(GameAction.Inventory, K('I'));
            binds.Set(GameAction.Sprint, K('Z'));
            KeyTexts.Changed();
            Assert.True(Read().Contains("I|Inventar und Herstellen; I oder Esc schließt") && Read().Contains("Z halten|rennen"), "neu belegt");
            Lang.Use(GameLanguage.English);
            string english = Read();
            Assert.True(!english.Contains('~') && english.Contains("I|Inventory and crafting; I or Esc closes it") && english.Contains("Z (hold)|Sprint"), english);
            Assert.True(Lexicon.Search("crafting; I or").Any(p => p.Id == "guide:steuerung"), "die Suche liest, was auf der Seite steht");
            Lang.Use(GameLanguage.German);
            binds.Set(GameAction.Inventory, K('O'));
            KeyTexts.Changed();
            Assert.True(Lexicon.Search("Herstellen; O oder").Any(p => p.Id == "guide:steuerung"), "und sucht neu, wenn umgelegt wird");
        }
        finally
        {
            Lang.Use(GameLanguage.German);
            KeyTexts.Use(before);
        }
    }

    /// <summary>
    /// Keine Taste an der Tabelle vorbei: Im Quelltext von <c>game/</c> (ohne die Proben) fragt nur <c>KeyMap.cs</c> Tasten ab. Fest bleiben Esc, die Gesten
    /// der Maus in den Fenstern (links, rechts, Rad, auch mit Umschalt und Strg) und die Stellen unten.
    /// </summary>
    [Test]
    public static void NothingAsksForAKeyPastTheTable()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");
        var allowed = new List<(string File, string Line)>
        {
            ("game/GameSession.cs", "var code = key?.PhysicalKeycode ?? Key.None;"), // nur um Esc zu erkennen
            ("game/GameSession.cs", "ButtonIndex: MouseButton.Middle or MouseButton.Xbutton1 or MouseButton.Xbutton2 }"), // Maustasten an den Fenstern vorbei in die Tabelle
            ("game/ui/SettingsScreen.cs", "int code = (int)key.PhysicalKeycode;"), // das Umlegen selbst
            ("game/ui/SignWindow.cs", "key.Keycode is Key.Up or Key.Down"), // Texteingabe: zwischen den Zeilen eines Schilds
            ("game/content/Writing.SignpostWindow.cs", "key.Keycode is Key.Up or Key.Down"), // Texteingabe: zwischen den Zeilen eines Wegweisers
        };
        var asks = new Regex(@"(?<![\w.])(Godot\.)?(Key|MouseButton)\.[A-Z]\w*|IsPhysicalKeyPressed|IsKeyPressed|IsMouseButtonPressed|\.PhysicalKeycode\b|\bPhysicalKeycode:|\.Keycode\b");
        var found = new List<string>();
        var used = new HashSet<(string, string)>();
        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "game"), "*.cs", SearchOption.AllDirectories))
        {
            string file = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (file == "game/KeyMap.cs" || Path.GetFileName(path).StartsWith("Probe", StringComparison.Ordinal)) continue;
            if (file == "game/ui/NoteBar.cs") continue; // Klaviatur: Die Tasten liegen wie die eines Klaviers, nur solange jemand spielt
            bool window = file.StartsWith("game/ui/", StringComparison.Ordinal)
                || file is "game/content/Writing.Finder.cs" or "game/content/Writing.StudioWindows.cs" or "game/content/Hearth.Mosaic.cs" or "game/content/Games.Window.cs"; // Sucher, Druckwerkstatt, Mosaik und Spielbrett: Fenster ihres Pakets
            foreach (var (line, number) in File.ReadLines(path).Select((l, i) => (l, i + 1)))
            {
                string rest = Regex.Replace(line, @"(\.PhysicalKeycode == |PhysicalKeycode: )?\bKey\.Escape\b", "");
                if (window) rest = Regex.Replace(rest, @"\bMouseButton\.(Left|Right|WheelUp|WheelDown)\b", ""); // Gesten in den Fenstern
                if (window) rest = rest.Replace("Input.IsMouseButtonPressed(mouseButton)", "").Replace("!Input.IsMouseButtonPressed()", ""); // gedrückt gehalten beim Ziehen und auf Knöpfen
                if (!asks.IsMatch(rest)) continue;
                var pass = allowed.Find(a => a.File == file && line.Contains(a.Line));
                if (pass.File is null) found.Add($"{file}:{number} {line.Trim()}");
                else used.Add(pass);
            }
        }
        Assert.True(found.Count == 0, $"{found.Count} Abfragen an der Tabelle vorbei: {string.Join(" | ", found.Take(8))}");
        Assert.Equal(allowed.Count, used.Count, "jede Ausnahme gibt es noch");
    }
}
