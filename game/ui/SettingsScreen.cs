using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das Einstellungsfenster, im Hauptmenü und im Pausenmenü dasselbe. Je Reiter eine Liste aus <see cref="GameOptions.All"/>, eine neue Einstellung erscheint
/// hier von allein; rechts steht, was die gerade überfahrene bewirkt und was sie kostet. Alles gilt sofort, deshalb gibt es kein „Übernehmen“. „Bild ansehen“
/// nimmt das Fenster kurz weg, damit man sieht, was man gerade verstellt hat. Der Reiter „Tasten“ kommt aus <see cref="KeyActions"/>: Zeile anklicken, dann die
/// neue Taste oder Maustaste drücken (Esc bricht ab).
/// </summary>
public partial class SettingsScreen : Control
{
    private const int Width = 1180, Height = 740, NoteWidth = 300;
    private const int TabWidth = 112; // fünf Reiter und die Bildzeit müssen auch bei 1024 Punkten Breite nebeneinander passen

    /// <summary>Luft bis zum Bildrand: Die Hülle steht zwölf Bildpunkte über, das Schild mit der Überschrift links und rechts zwanzig.</summary>
    private const int EdgeX = 22, EdgeY = 14;

    private readonly Dictionary<OptionTab, (Button Button, Control Page)> _tabs = new();
    private readonly Dictionary<GameOption, SettingRow> _rows = new();
    private readonly Dictionary<GameAction, KeyRow> _keys = new();
    private KeyRow? _waiting; // die Zeile, deren neue Taste gedrückt werden soll
    private int _modifier; // Strg, Umschalt oder Alt, seit dem Warten gedrückt: allein belegt, wenn sie wieder losgelassen wird
    private GameAction _lookedKey;
    private Label _keyDefault = null!, _clash = null!;
    private readonly bool _ownBackdrop;

    private ColorRect _backdrop = null!;
    private Control _center = null!, _peek = null!;
    private PanelContainer _frame = null!;
    private ScrollContainer _scroll = null!;
    private SettingRow _quality = null!;
    private Control _qualityBox = null!;
    private VBoxContainer _noteColumn = null!;
    private Label _title = null!, _hint = null!, _cost = null!, _normal = null!, _note = null!, _count = null!;
    private Button _reset = null!;
    private GameOption? _looked; // null: die Qualitätsstufe
    private int _version;
    private Vector2I _window;

    /// <param name="ownBackdrop">Selbst abdunkeln, was dahinter liegt (Hauptmenü); das Pausenmenü tut es schon.</param>
    public SettingsScreen(bool ownBackdrop)
    {
        _ownBackdrop = ownBackdrop;
    }

    /// <summary>„Zurück“ oder Esc; danach nimmt sich das Fenster selbst weg.</summary>
    public event Action? Closed;

    /// <summary>„Bild ansehen“ beginnt oder endet: Auch das Menü dahinter soll so lange weg.</summary>
    public event Action<bool>? Peeked;

    /// <summary>So viele Chunks weit lässt der Server höchstens sehen; null, wenn keine Welt offen ist.</summary>
    public int? ViewLimit { get; init; }

    /// <summary>So weit (Blöcke) schickt der Server Fernland; null: im Hauptmenü.</summary>
    public int? FarLimit { get; init; }

    // ---------------- Für den Probelauf ----------------

    public OptionTab Tab { get; private set; }

    /// <summary>Der äußere Rahmen: Er muss ganz im Bild liegen.</summary>
    public Control Frame => _frame;

    public ScrollContainer Scroll => _scroll;

    public SettingRow Row(GameOption option) => _rows[option];

    public SettingRow QualityRow => _quality;

    public Button TabButton(OptionTab tab) => _tabs[tab].Button;

    public Button PeekButton { get; private set; } = null!;

    public Button ResetButton => _reset;

    public KeyRow KeyRowOf(GameAction action) => _keys[action];

    /// <summary>Wartet das Fenster auf eine neue Taste?</summary>
    public bool Waiting => _waiting is not null;

    /// <summary>Was unten über die Änderungen steht.</summary>
    public string Count => _count.Text;

    public bool Peeking => _peek.Visible;

    /// <summary>Was rechts steht: Erklärung, Wirkung auf die Bildrate und Hinweis.</summary>
    public string Explanation => $"{_title.Text}: {_hint.Text} {_cost.Text} {(Tab == OptionTab.Keys ? $"{_note.Text} {_keyDefault.Text} {_clash.Text}" : _note.Text)}";

    public FrameMeter Meter { get; private set; } = null!;

    // ---------------- Bedienung ----------------

    public void ShowTab(OptionTab tab)
    {
        EndWaiting();
        Tab = tab;
        _onOutput = false;
        _clash.AddThemeColorOverride("font_color", UiTheme.Warn);
        foreach (var (key, (button, page)) in _tabs)
        {
            button.SetPressedNoSignal(key == tab);
            page.Visible = key == tab;
        }
        _qualityBox.Visible = tab == OptionTab.Graphics;
        _scroll.ScrollVertical = 0;
        if (tab == OptionTab.Keys) _lookedKey = (PadShown ? _padRows : _keys).Keys.First();
        else _looked = tab == OptionTab.Graphics ? null : _rows.Keys.First(o => o.Tab == tab && o != GameOptions.Language);
        Refresh();
    }

    public void Peek(bool on)
    {
        if (on == Peeking) return;
        EndWaiting();
        _peek.Visible = on;
        _center.Visible = !on;
        _backdrop.Visible = !on && _ownBackdrop;
        Peeked?.Invoke(on);
        if (!on) PeekButton.GrabFocus();
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        Closed?.Invoke();
        QueueFree();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (_waiting is not null)
        {
            Take(e);
            return;
        }
        if (!Peeking || e is not (InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true })) return;
        GetViewport().SetInputAsHandled();
        Peek(false);
    }

    // ---------------- Tasten umlegen ----------------

    private void Wait(KeyRow row)
    {
        if (_waiting == row) return;
        EndWaiting();
        _waiting = row;
        _lookedKey = row.Action;
        CatchPad(); // SettingsScreen.Pad.cs
        Refresh();
    }

    private void EndWaiting()
    {
        _modifier = 0;
        if (_waiting is null) return;
        _waiting = null;
        PadDriver.Catch = null;
        Refresh();
    }

    /// <summary>Die nächste Taste oder Maustaste für die wartende Zeile; Esc bricht ab. Alles Gedrückte gehört solange dem Umlegen.</summary>
    private void Take(InputEvent e)
    {
        if (_waiting!.Pad)
        {
            TakeForPad(e); // SettingsScreen.Pad.cs
            return;
        }
        bool held = KeyActions.Of(_waiting!.Action).Held; // was man hält, liegt auf einer Taste allein
        if (e is InputEventMouseButton mouse)
        {
            GetViewport().SetInputAsHandled();
            if (mouse.Pressed) Assign(KeyBind.Button((int)mouse.ButtonIndex, held ? BindMods.None : KeyMap.Down(mouse)));
        }
        else if (e is InputEventKey key)
        {
            GetViewport().SetInputAsHandled();
            if (key.Echo) return;
            int code = (int)key.PhysicalKeycode;
            var own = KeyCodes.ModOf(code);
            if (key.Pressed && code == KeyCodes.Escape) EndWaiting();
            else if (key.Pressed && own != BindMods.None && !held) _modifier = code; // vielleicht erst der Anfang von „Strg+Q“
            else if (key.Pressed || code == _modifier) Assign(KeyBind.Key(code, held ? BindMods.None : KeyMap.Down(key) & ~own));
        }
    }

    private void Assign(KeyBind bind)
    {
        if (GameSettings.Bind(_waiting!.Action, bind)) EndWaiting();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !Visible || e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    public override void _Process(double delta)
    {
        LookAfterOutput(delta);
        // auch F am Werkstück oder ein gezogenes Fenster ändert, was hier steht
        if (_version == GameSettings.Version && _window == GetWindow().Size) return;
        Refresh();
    }

    private void Choose(GameOption option, int step) => GameSettings.Set(option, option.Steps[step].Value);

    private void ChooseQuality(int level)
    {
        // von „Eigene“ aus zuerst auf die Stufe, die am nächsten liegt
        GameSettings.SetQuality(_quality.At < 0 ? QualityPresets.Nearest(GameSettings.Options) : level);
    }

    // ---------------- Aufbau ----------------

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = UiTheme.Window;
        AddChild(_backdrop = new ColorRect { Color = MainMenu.Dim, Visible = _ownBackdrop, MouseFilter = MouseFilterEnum.Ignore });
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_center = new CenterContainer());
        _center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _center.AddChild(_frame = new PanelContainer());
        _frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 10);
        _frame.AddChild(window);
        window.AddChild(UiTheme.TitlePlate("Einstellungen"));

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 6);
        window.AddChild(top);
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 12);
        window.AddChild(body);
        BuildList(top, body);
        top.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        top.AddChild(Meter = new FrameMeter());
        BuildNote(body);
        BuildButtons(window);
        BuildPeek();

        Resized += Fit;
        Fit();
        ShowTab(OptionTab.Graphics);
        _tabs[OptionTab.Graphics].Button.GrabFocus(true);
    }

    private void Fit()
    {
        _frame.CustomMinimumSize = new Vector2(Mathf.Min(Width, Size.X - 2 * EdgeX), Mathf.Min(Height, Size.Y - 2 * EdgeY));
        // In einem niedrigen Fenster schreibt der Zettel kleiner: Sonst schöbe eine lange Erklärung das ganze Fenster auf
        bool low = Size.Y < 640;
        _noteColumn.AddThemeConstantOverride("separation", low ? 6 : 10);
        foreach (var label in _noteColumn.GetChildren().OfType<Label>().Where(l => l != _title)) label.AddThemeFontSizeOverride("font_size", low ? 13 : 15);
    }

    private void BuildList(Control top, Control body)
    {
        var sheet = new PanelContainer { Theme = UiTheme.Paper, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(12));
        body.AddChild(sheet);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        sheet.AddChild(column);

        column.AddChild(MakeRow(GameOptions.Language)); // auf jedem Reiter
        column.AddChild(PenLine());
        var quality = new VBoxContainer();
        quality.AddThemeConstantOverride("separation", 4);
        column.AddChild(_qualityBox = quality);
        quality.AddChild(_quality = new SettingRow("Qualitätsstufe", QualityPresets.Names, QualityPresets.Default));
        _quality.Chosen += ChooseQuality;
        _quality.Looked += () => Explain(null);
        quality.AddChild(PenLine());

        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(_scroll);
        var pages = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scroll.AddChild(pages);

        var together = new ButtonGroup();
        foreach (var options in GameOptions.All.Where(o => o != GameOptions.Language).GroupBy(o => o.Tab).OrderBy(g => g.Key))
        {
            var page = AddTab(options.Key);
            foreach (var part in options.GroupBy(o => o.Heading))
            {
                page.AddChild(Heading(part.Key, first: page.GetChildCount() == 0));
                foreach (var option in part) page.AddChild(MakeRow(option));
            }
            if (options.Key == OptionTab.Sound) AddOutput(page); // SettingsScreen.Sound.cs
        }

        var keys = AddTab(OptionTab.Keys);
        keys = SplitKeys(keys); // SettingsScreen.Pad.cs: die Tasten und darunter, ausgeblendet, die Knöpfe des Gamepads
        foreach (var group in KeyActions.All.GroupBy(a => a.Group))
        {
            keys.AddChild(Heading(group.Key, first: keys.GetChildCount() == 0));
            foreach (var action in group)
            {
                var row = _keys[action.Action] = new KeyRow(action.Action);
                row.Picked += Wait;
                row.Looked += r => { _lookedKey = r.Action; ExplainKey(); };
                keys.AddChild(row);
            }
        }

        VBoxContainer AddTab(OptionTab tab)
        {
            var button = Speech.Sense(new Button { Text = OptionTabs.NameOf(tab), ToggleMode = true, ButtonGroup = together, CustomMinimumSize = new Vector2(TabWidth, 38) }, "Klang");
            button.Pressed += () => ShowTab(tab);
            top.AddChild(button);
            var page = new VBoxContainer { Visible = false };
            page.AddThemeConstantOverride("separation", 0);
            pages.AddChild(page);
            _tabs[tab] = (button, page);
            return page;
        }
    }

    private SettingRow MakeRow(GameOption option)
    {
        var row = _rows[option] = new SettingRow(option.Name, [.. option.Steps.Select(s => s.Text)], option == GameOptions.Language ? -1 : option.Nearest(option.Default), option.IsSwitch, option.IsScale);
        row.Chosen += step => Choose(option, step);
        row.Looked += () => Explain(option);
        if (option.Tab == OptionTab.Sound) row.Released += () => Touch.Play(Sound.WoodTap); // eine Probe, wie laut es jetzt ist
        return row;
    }

    private static Label Heading(string text, bool first)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Bottom, CustomMinimumSize = new Vector2(0, first ? 26 : 38) };
        label.AddThemeFontOverride("font", UiFont.Heading);
        label.AddThemeFontSizeOverride("font_size", 17);
        label.AddThemeColorOverride("font_color", UiTheme.Amber);
        return label;
    }

    private static Panel PenLine()
    {
        var line = new Panel { CustomMinimumSize = new Vector2(0, 6), MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeStyleboxOverride("panel", UiTheme.PenLine);
        return line;
    }

    /// <summary>Der Zettel rechts mit der Erklärung.</summary>
    private void BuildNote(Control body)
    {
        var sheet = new PanelContainer { Theme = UiTheme.Paper, CustomMinimumSize = new Vector2(NoteWidth, 0) };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(16));
        body.AddChild(sheet);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        sheet.AddChild(_noteColumn = column);
        column.AddChild(_title = Words(UiTheme.Ink));
        _title.AddThemeFontOverride("font", UiFont.Heading);
        _title.AddThemeFontSizeOverride("font_size", 19);
        column.AddChild(_hint = Words(UiTheme.Ink));
        column.AddChild(PenLine());
        column.AddChild(_cost = Words(UiTheme.Ink));
        column.AddChild(_normal = Words(UiTheme.InkSoft));
        column.AddChild(_note = Words(UiTheme.Amber));
        column.AddChild(_keyDefault = Speech.Own(Words(UiTheme.InkSoft))); // Tastennamen, schon übersetzt
        column.AddChild(_clash = Speech.Own(Words(UiTheme.Warn)));

        static Label Words(Color color)
        {
            var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(NoteWidth - 32, 0) };
            label.AddThemeColorOverride("font_color", color);
            return label;
        }
    }

    private void BuildButtons(Control parent)
    {
        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 14);
        parent.AddChild(bottom);
        bottom.AddChild(MakeButton("Zurück", Close, 130));
        bottom.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        bottom.AddChild(_count = Speech.Own(new Label { VerticalAlignment = VerticalAlignment.Center }));
        bottom.AddChild(_reset = MakeButton("Zurücksetzen", () => Restore(), 190));
        bottom.AddChild(PeekButton = MakeButton("Bild ansehen", () => Peek(true), 170));

        static Button MakeButton(string text, Action onPressed, int width)
        {
            var b = new Button { Text = text, CustomMinimumSize = new Vector2(width, 44) };
            b.Pressed += onPressed;
            return b;
        }
    }

    /// <summary>Was vom Fenster bleibt, solange man das Bild ansieht: ein kleines Brett unten mit der Bildrate.</summary>
    private void BuildPeek()
    {
        var plank = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        plank.AddThemeStyleboxOverride("panel", UiTheme.Plank);
        AddChild(_peek = plank);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        plank.AddChild(row);
        row.AddChild(new FrameMeter());
        row.AddChild(new Label { Text = "Klick oder Taste: zurück" });
        plank.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 18);
    }

    // ---------------- Anzeigen ----------------

    private void Refresh()
    {
        (_version, _window) = (GameSettings.Version, GetWindow().Size);
        var values = GameSettings.Options;
        foreach (var (option, row) in _rows)
            row.Show(option.Nearest(values[option]), option.Applies(values), option == GameOptions.Screen ? Math.Min(DisplayServer.GetScreenCount(), GameOptions.Screens) : null);
        ShowOutput();
        _quality.Show(QualityPresets.Match(values) ?? -1, other: QualityPresets.Own);
        foreach (var row in _keys.Values) row.Show(row == _waiting);
        ShowPadRows();
        if (Tab == OptionTab.Keys && PadShown)
        {
            CountPad();
            return;
        }
        if (Tab == OptionTab.Keys)
        {
            int moved = GameSettings.Binds.Changed, doubled = _keys.Values.Count(r => r.Doubled);
            _count.Text = Lang.Say(moved switch { 0 => "Alle Tasten wie vorgegeben.", 1 => "1 Taste geändert.", _ => $"{moved} Tasten geändert." })
                + (doubled == 0 ? "" : " " + Lang.Say($"{doubled} doppelt belegt."));
            _reset.Text = "Alles zurücksetzen";
            _reset.Disabled = moved == 0;
            ExplainKey();
            return;
        }
        int changed = _rows.Keys.Count(o => o.Tab == Tab && o != GameOptions.Language && !values.IsDefault(o)) + (Tab == OptionTab.Sound && GameSettings.OutputDevice.Length > 0 ? 1 : 0);
        _count.Text = Lang.Say(changed switch { 0 => "Alles wie vorgegeben.", 1 => "1 Einstellung geändert.", _ => $"{changed} Einstellungen geändert." });
        _reset.Text = "Zurücksetzen";
        _reset.Disabled = changed == 0;
        if (_onOutput && Tab == OptionTab.Sound) ExplainOutput();
        else Explain(_looked);
    }

    /// <summary>Rechts: was die überfahrene Taste tut, wo sie gilt, ihre Vorgabe und wer sie noch hat.</summary>
    private void ExplainKey()
    {
        var info = KeyActions.Of(_lookedKey);
        _title.Text = info.Name;
        if (PadShown) _hint.Text = PadHint(info);
        else _hint.Text = info.Held
            ? "Klick auf die Belegung, dann die neue Taste oder Maustaste drücken. Esc bricht ab."
            : "Klick auf die Belegung, dann die neue Taste oder Maustaste drücken; Strg, Umschalt oder Alt dabei halten, um sie mitzubelegen. Esc bricht ab.";
        _cost.Text = info.Where switch
        {
            BindWhere.Foot => "Gilt zu Fuß.",
            BindWhere.Boat => "Gilt im Boot.",
            BindWhere.Boat | BindWhere.Wagon => "Gilt im Boot und im Wagen.",
            BindWhere.Window => "Gilt in offenen Fenstern.",
            BindWhere.Moving => "Gilt zu Fuß, im Boot und im Wagen.",
            _ => "Gilt überall, auch in Fenstern.",
        };
        _cost.AddThemeColorOverride("font_color", UiTheme.Ink);
        _note.Text = info.Note ?? "";
        (_normal.Visible, _note.Visible, _keyDefault.Visible, _clash.Visible) = (false, info.Note is not null, true, true);
        _keyDefault.Text = Lang.Say("Vorgabe:") + " " + (PadShown ? KeyTexts.Of(PadTable.Default(_lookedKey)) : KeyTexts.Of(info.Default));
        string[] others = [.. (PadShown ? GameSettings.PadBinds.Clashes(_lookedKey) : GameSettings.Binds.Clashes(_lookedKey)).Select(a => Lang.Say(KeyActions.Of(a).Name))];
        _clash.Text = others.Length == 0 ? "" : Lang.Say("Auch belegt von:") + " " + string.Join(", ", others);
    }

    private void Explain(GameOption? option)
    {
        (_looked, _onOutput) = (option, false);
        _clash.AddThemeColorOverride("font_color", UiTheme.Warn);
        (_normal.Visible, _note.Visible, _keyDefault.Visible, _clash.Visible) = (true, true, false, false);
        _title.Text = option?.Name ?? "Qualitätsstufe";
        _hint.Text = option?.Hint ?? "Stellt die ganze Grafik auf einmal um. „Hoch“ ist die Vorgabe. Verstellst du danach etwas einzeln, steht hier „Eigene“.";
        var (cost, color) = (option?.Cost ?? FrameCost.High) switch
        {
            FrameCost.None => ("keine", UiTheme.Good),
            FrameCost.Low => ("gering", UiTheme.Good),
            FrameCost.Medium => ("mittel", UiTheme.Amber),
            _ => ("hoch", UiTheme.Warn),
        };
        _cost.Text = $"Wirkung auf die Bildrate: {cost}";
        _cost.AddThemeColorOverride("font_color", color);
        _normal.Text = option == GameOptions.Language ? "" : "Vorgabe: " + (option is null ? QualityPresets.Names[QualityPresets.Default] : option.Steps[option.Nearest(option.Default)].Text);
        _note.Text = option is null ? "" : NoteOn(option);
    }

    /// <summary>Was gerade an dieser Einstellung zu wissen ist: warum sie nichts bewirkt oder was wirklich gilt.</summary>
    private string NoteOn(GameOption option)
    {
        var values = GameSettings.Options;
        var window = GetWindow().Size;
        int refresh = Mathf.RoundToInt(DisplayServer.ScreenGetRefreshRate(GetWindow().CurrentScreen));
        bool waits = values.Int(GameOptions.VSync) is GameOptions.VSyncOn or GameOptions.VSyncAdaptive;
        if (option == GameOptions.ViewDistance)
            return ViewLimit is { } limit && values.Int(option) > limit ? $"Dieser Server erlaubt höchstens {limit * Core.World.WorldConstants.ChunkSize} Blöcke." : "";
        if (option == GameOptions.FarLand)
            return FarLimit is { } far && values.Int(option) > far ? far == 0 ? "Dieser Server schickt kein Fernland." : $"Dieser Server erlaubt höchstens {far} Blöcke."
                : values.Int(option) > 0 && values.Int(option) <= values.Int(GameOptions.ViewDistance) * Core.World.WorldConstants.ChunkSize ? "So weit reicht schon die Sichtweite." : "";
        if (option == GameOptions.FarDetail && !option.Applies(values)) return "Wirkt nur mit Fernsicht.";
        if (option == GameOptions.RenderScale)
            return $"Die Welt wird mit {Mathf.RoundToInt(window.X * values.Float(option))} × {Mathf.RoundToInt(window.Y * values.Float(option))} Bildpunkten gezeichnet.";
        if (option == GameOptions.Upscaler && !option.Applies(values)) return "Wirkt nur bei einer Auflösung unter 100 %.";
        if (option == GameOptions.Sharpness && !option.Applies(values)) return "Wirkt nur mit FSR und einer Auflösung unter 100 %.";
        if (option == GameOptions.Antialiasing && values.Int(option) == GameOptions.Taa && values[GameOptions.RenderScale] < 1 && values.Int(GameOptions.Upscaler) == GameOptions.Fsr2)
            return "FSR 2 glättet schon selbst, TAA ruht so lange.";
        if (option == GameOptions.WindowSize) return option.Applies(values) ? $"Das Fenster ist jetzt {window.X} × {window.Y} groß." : "Wirkt nur im Fenster.";
        if (option == GameOptions.VSync && refresh > 0) return $"Dieser Bildschirm zeigt {refresh} Bilder je Sekunde.";
        if (option == GameOptions.MaxFps && waits && refresh > 0) return $"VSync hält das Spiel schon bei {refresh} Bildern je Sekunde.";
        if (option == GameOptions.UiScale && OptionApply.UiScale < values[option]) return $"In diesem Fenster gehen höchstens {Math.Floor(OptionApply.UiScale * 100)} %.";
        if (option == Core.Client.ComfortOptions.ColorAidStrength && !option.Applies(values)) return "Die Farbhilfe ist gerade aus.";
        if (option == GameOptions.OutlineColor && !option.Applies(values)) return "Der Rahmen ist gerade aus.";
        return "";
    }
}
