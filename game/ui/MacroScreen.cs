using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Makros (Strg+M) wie in Vintage Story: links die Liste, rechts Name, Taste und die Befehle, einer je Zeile. Was man ändert, gilt sofort und wird beim
/// Schließen gespeichert.
/// </summary>
public partial class MacroScreen : CanvasLayer
{
    private const int ListWidth = 210, FormWidth = 440;

    private Control _root = null!;
    private VBoxContainer _list = null!, _form = null!;
    private LineEdit _name = null!;
    private Button _key = null!, _delete = null!, _run = null!;
    private TextEdit _commands = null!;
    private Label _warning = null!, _none = null!;
    private Macro? _chosen;
    private bool _waiting, _filling;

    public MacroScreen() => Layer = 6;

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    public event Action? Closed;

    /// <summary>„Ausführen“: Das Fenster ist dann schon zu.</summary>
    public event Action<Macro>? Run;

    /// <summary>Für den Probelauf.</summary>
    public (LineEdit Name, Button Key, TextEdit Commands, Button Run, Button Delete) PartsForTest => (_name, _key, _commands, _run, _delete);

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);
        box.AddChild(UiTheme.TitlePlate("Makros"));

        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(14));
        box.AddChild(sheet);
        var halves = new HBoxContainer { Theme = UiTheme.Window };
        halves.AddThemeConstantOverride("separation", 14);
        sheet.AddChild(halves);

        var left = new VBoxContainer { CustomMinimumSize = new Vector2(ListWidth, 0) };
        left.AddThemeConstantOverride("separation", 6);
        halves.AddChild(left);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(ListWidth, 260), SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        left.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_list);
        left.AddChild(Press("Neues Makro", Add));

        var right = new VBoxContainer { CustomMinimumSize = new Vector2(FormWidth, 0) };
        halves.AddChild(right);
        _none = new Label { Text = "Noch kein Makro.", Theme = UiTheme.Paper, HorizontalAlignment = HorizontalAlignment.Center };
        right.AddChild(_none);
        _form = new VBoxContainer();
        _form.AddThemeConstantOverride("separation", 6);
        right.AddChild(_form);

        Label Say(string text)
        {
            var label = new Label { Text = text, Theme = UiTheme.Paper };
            _form.AddChild(label);
            return label;
        }
        Say("Name");
        _name = new LineEdit { MaxLength = Macros.MaxName, CaretBlink = true, ContextMenuEnabled = false };
        _name.TextChanged += text =>
        {
            if (_chosen is null || _filling) return;
            _chosen.Name = text;
            ListMacros();
        };
        _form.AddChild(_name);
        Say("Taste");
        var keys = new HBoxContainer();
        keys.AddThemeConstantOverride("separation", 6);
        _form.AddChild(keys);
        _key = Press("", () =>
        {
            _waiting = true;
            ShowKey();
        });
        _key.CustomMinimumSize = new Vector2(220, 0);
        _key.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled; // KeyTexts übersetzt schon
        keys.AddChild(_key);
        keys.AddChild(Press("Keine Taste", () => Bind(null)));
        Say("Befehle, einer je Zeile");
        _commands = new TextEdit { CustomMinimumSize = new Vector2(FormWidth, 130), CaretBlink = true, ContextMenuEnabled = false };
        _commands.TextChanged += () =>
        {
            if (_chosen is not null && !_filling) _chosen.Commands = _commands.Text;
        };
        _form.AddChild(_commands);
        _warning = Say("");
        _warning.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _warning.CustomMinimumSize = new Vector2(FormWidth, 40);
        _warning.AddThemeColorOverride("font_color", UiTheme.Warn);

        var last = new HBoxContainer();
        last.AddThemeConstantOverride("separation", 8);
        box.AddChild(last);
        last.AddChild(_delete = Press("Löschen", Delete));
        last.AddChild(_run = Press("Ausführen", () =>
        {
            if (_chosen is not { } macro) return;
            RequestClose();
            Run?.Invoke(macro);
        }));
        last.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        last.AddChild(Press("Fertig", RequestClose));
    }

    private static Button Press(string text, Action act)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += act;
        return button;
    }

    public void Open()
    {
        _root.Visible = true;
        Choose(_chosen is not null && GameSettings.Macros.Contains(_chosen) ? _chosen : GameSettings.Macros.FirstOrDefault());
    }

    private void Add()
    {
        var all = GameSettings.Macros;
        if (all.Count >= Macros.Most) return;
        var macro = new Macro();
        all.Add(macro);
        Choose(macro);
        _name.GrabFocus();
    }

    private void Delete()
    {
        var all = GameSettings.Macros;
        if (_chosen is null) return;
        int at = all.IndexOf(_chosen);
        all.Remove(_chosen);
        Choose(all.Count == 0 ? null : all[Math.Clamp(at, 0, all.Count - 1)]);
        GameSettings.SaveMacros();
    }

    private void Choose(Macro? macro)
    {
        _chosen = macro;
        _waiting = false;
        _filling = true;
        _name.Text = macro?.Name ?? "";
        _commands.Text = macro?.Commands ?? "";
        _filling = false;
        _form.Visible = macro is not null;
        _none.Visible = macro is null;
        _delete.Disabled = _run.Disabled = macro is null;
        ShowKey();
        ListMacros();
    }

    private void ListMacros()
    {
        var all = GameSettings.Macros;
        while (_list.GetChildCount() > all.Count)
        {
            var extra = _list.GetChild(_list.GetChildCount() - 1);
            _list.RemoveChild(extra);
            extra.QueueFree();
        }
        while (_list.GetChildCount() < all.Count)
        {
            int at = _list.GetChildCount();
            var row = Press("", () => Choose(GameSettings.Macros[at]));
            (row.ToggleMode, row.ClipText, row.Alignment) = (true, true, HorizontalAlignment.Left);
            row.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
            _list.AddChild(row);
        }
        for (int i = 0; i < all.Count; i++)
        {
            var row = (Button)_list.GetChild(i);
            string name = all[i].Name.Trim().Length > 0 ? all[i].Name : Core.Language.Lang.Say("ohne Namen");
            row.Text = all[i].Bind is { } bind ? $"{name}  ({KeyTexts.Of(bind)})" : name;
            row.SetPressedNoSignal(all[i] == _chosen);
        }
    }

    private void ShowKey()
    {
        _key.Text = _waiting ? Core.Language.Lang.Say("Drücke eine Taste …") : _chosen?.Bind is { } bind ? KeyTexts.Of(bind) : "–";
        string warning = "";
        if (_chosen?.Bind is { } taken)
        {
            var clash = KeyActions.All.FirstOrDefault(a => GameSettings.Binds[a.Action] == taken);
            var other = GameSettings.Macros.FirstOrDefault(m => m != _chosen && m.Bind == taken);
            if (other is not null) warning = Core.Language.Lang.Say($"Die Taste liegt auch auf dem Makro „{other.Name}“.");
            else if (clash is not null) warning = Core.Language.Lang.Say($"Die Taste liegt auch auf „{Core.Language.Lang.Say(clash.Name)}“; das Makro geht vor.");
        }
        _warning.Text = warning;
    }

    private void Bind(KeyBind? bind)
    {
        _waiting = false;
        if (_chosen is not null) _chosen.Key = bind?.Write() ?? "";
        ShowKey();
        ListMacros();
    }

    public void RequestClose()
    {
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    public void Close()
    {
        if (!IsOpen) return;
        _waiting = false;
        _root.Visible = false;
        _name.ReleaseFocus();
        _commands.ReleaseFocus();
        GameSettings.SaveMacros();
    }

    /// <summary>Wartet das Fenster auf eine Taste, gehört ihm jeder Druck; sonst schließt Esc.</summary>
    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || Covered || !KeyMap.IsPress(e)) return;
        if (e is InputEventKey { PhysicalKeycode: Key.Escape })
        {
            if (_waiting) Bind(_chosen?.Bind);
            else RequestClose();
        }
        else if (!_waiting || e is InputEventMouseButton mouse && KeyMap.LeftRight(mouse) >= 0) return; // links und rechts bedienen das Fenster
        else if (KeyMap.Caught(e) is { } bind) Bind(bind);
        else return;
        GetViewport().SetInputAsHandled();
    }
}
