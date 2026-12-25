using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Painting;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Teil des Inventarfensters: der Steuerkasten. Auf einem Blatt steht seine Regel als ein Satz mit Lücken („Wenn [es dunkel ist], dann
/// [an], sonst aus.“). Ein Klick auf eine Lücke zeigt darunter, was hineinpasst; Zahlen haben − und + und laufen beim Halten weiter. Den
/// Gegenstand für den Vorrat nimmt man aus dem Rucksack oder aus der Liste rechts. Darunter, was der Fühler gerade misst.
/// </summary>
public partial class InventoryScreen
{
    private enum ControlGap { None, Condition, Then, Item }

    private const int ControlWidth = 660, ControlFont = 19;

    // Ocker auf dem Papier: eine Lücke im Satz, unter der Maus und offen oder gewählt
    private static readonly StyleBox GapFill = Swipe(10), GapHover = Swipe(9), GapOpen = Swipe(7, true);

    private PanelContainer _controlSheet = null!, _controlChoices = null!;
    private HFlowContainer _controlSentence = null!;
    private VBoxContainer _controlChoiceBox = null!;
    private LampGauge _controlLamp = null!;
    private Panel _pickRing = null!; // um die Liste rechts, solange man dort den Gegenstand für den Satz nimmt
    private Label _controlReading = null!, _controlState = null!;
    private Label? _controlNumber, _controlUntil;
    private ControlGap _controlGap;
    private BlockPos? _controlAt;
    private string _controlKey = "";
    private Timer _controlRepeat = null!;
    private Action<int>? _controlHeld;
    private int _controlRepeats;

    private bool ControlOpen => _client.Container is { Kind: ContainerKind.ControlBox };
    private ControlRule ControlShown => _client.Container is { } c ? ControlRule.Of(c.Setting, c.Setting2) : default;

    private void BuildControls(Control parent)
    {
        _controlSheet = new PanelContainer { Theme = UiTheme.Paper, Visible = false, CustomMinimumSize = new Vector2(ControlWidth, 0) };
        _controlSheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(18));
        parent.AddChild(_controlSheet);
        var sheet = new VBoxContainer();
        sheet.AddThemeConstantOverride("separation", 14);
        _controlSheet.AddChild(sheet);

        _controlSentence = new HFlowContainer();
        _controlSentence.AddThemeConstantOverride("h_separation", 6);
        _controlSentence.AddThemeConstantOverride("v_separation", 10);
        sheet.AddChild(_controlSentence);

        _controlChoices = new PanelContainer { Visible = false };
        _controlChoices.AddThemeStyleboxOverride("panel", UiTheme.Card(12));
        sheet.AddChild(_controlChoices);
        _controlChoiceBox = new VBoxContainer();
        _controlChoiceBox.AddThemeConstantOverride("separation", 6);
        _controlChoices.AddChild(_controlChoiceBox);

        var line = new Panel { CustomMinimumSize = new Vector2(0, 6), MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddThemeStyleboxOverride("panel", new PaintedBox(Meters.Line));
        sheet.AddChild(line);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        sheet.AddChild(row);
        _controlLamp = new LampGauge { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        row.AddChild(_controlLamp);
        _controlReading = ControlText("");
        _controlReading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(_controlReading);
        _controlState = ControlText("");
        _controlState.AddThemeFontOverride("font", UiFont.Heading);
        row.AddChild(_controlState);

        _controlRepeat = new Timer { OneShot = false };
        _controlRepeat.Timeout += () =>
        {
            if (_controlHeld is null || !_root.Visible || !Input.IsMouseButtonPressed(MouseButton.Left)) { StopHolding(); return; }
            _controlRepeat.WaitTime = 0.09;
            // Beim Vorrat erst einzeln, dann in Zehnern und Hundertern
            _controlRepeats++;
            _controlHeld(ControlShown.Condition != ControlCondition.Stock || _controlRepeats < 10 ? 1 : _controlRepeats < 28 ? 10 : 100);
        };
        AddChild(_controlRepeat);
    }

    private void StopHolding()
    {
        _controlHeld = null;
        _controlRepeat.Stop();
    }

    private void RefreshControls(ContainerMsg? c)
    {
        bool open = c is { Kind: ContainerKind.ControlBox };
        _controlSheet.Visible = open;
        // Der Rucksack hat hier nichts zu tun
        bool pack = !open && !_terminalLayout;
        _bagRow.Visible = _hotbarHeading.Visible = pack;
        _packRow.Visible = _inv[0].Panel.GetParent<Control>().Visible = !open;
        if (!open)
        {
            _controlAt = null;
            _controlKey = "";
            _controlGap = ControlGap.None;
            if (_controlHeld is not null) StopHolding();
            _pickRing.Visible = false;
            return;
        }
        _containerInfo.Visible = false; // steht auf dem Blatt
        var rule = ControlRule.Of(c!.Setting, c.Setting2);
        if (_controlAt != c.Pos)
        {
            _controlAt = c.Pos;
            _controlKey = "";
            _controlGap = ControlGap.None;
        }
        if (rule is { Condition: ControlCondition.Stock, Item: 0 } && _controlGap == ControlGap.None) _controlGap = ControlGap.Item; // ohne ihn ist der Satz nicht fertig
        else if (rule.Condition != ControlCondition.Stock && _controlGap == ControlGap.Item) _controlGap = ControlGap.None;
        string key = $"{rule.Condition}:{rule.More}:{rule.ThenOff}:{rule.Item}:{_controlGap}:{(_controlGap == ControlGap.Item ? string.Join(",", Carried()) : "")}";
        if (key != _controlKey) // nur dann neu bauen: sonst verschwände der gehaltene Knopf unter der Maus
        {
            _controlKey = key;
            BuildSentence(rule);
            BuildChoices(rule);
        }
        if (_controlNumber is not null)
            _controlNumber.Text = rule.Condition switch { ControlCondition.Clock => ControlRule.Time(rule.Number), ControlCondition.Temperature => $"{rule.Number} °C", _ => $"{rule.Number}" };
        if (_controlUntil is not null) _controlUntil.Text = ControlRule.Time(rule.Until);
        _pickRing.Visible = _controlGap == ControlGap.Item;

        ushort block = _client.World.GetBlock(c.Pos);
        bool met = Controls.IsBox(block) && Controls.IsMet(block), on = Controls.IsBox(block) && Modern.IsOn(block);
        _controlLamp.Set(met);
        _controlReading.Text = c.Info;
        _controlState.Text = on ? "An" : "Aus";
        _controlState.AddThemeColorOverride("font_color", on ? UiTheme.Good : UiTheme.Warn);
    }

    // ---------------- Der Satz ----------------

    private void BuildSentence(ControlRule rule)
    {
        foreach (var child in _controlSentence.GetChildren()) { _controlSentence.RemoveChild(child); child.QueueFree(); }
        _controlNumber = _controlUntil = null;
        void Text(string t) => _controlSentence.AddChild(ControlText(t));
        Text("Wenn");
        _controlSentence.AddChild(Gap(ControlRule.Head(rule.Condition, rule.More), ControlGap.Condition));
        string tail = ControlRule.Tail(rule.Condition);
        switch (rule.Condition)
        {
            case ControlCondition.Temperature:
                _controlSentence.AddChild(Number(ControlField.Number, 74, out _controlNumber));
                break;
            case ControlCondition.Stock:
                _controlSentence.AddChild(Number(ControlField.Number, 66, out _controlNumber));
                Text("×");
                _controlSentence.AddChild(Gap(rule.Item == 0 ? "…" : ItemRegistry.Get(rule.Item).Name, ControlGap.Item, rule.Item));
                break;
            case ControlCondition.Clock:
                _controlSentence.AddChild(Number(ControlField.Number, 62, out _controlNumber));
                Text("und");
                _controlSentence.AddChild(Number(ControlField.Until, 62, out _controlUntil));
                break;
        }
        if (tail.Length > 0) Text($"{tail}, dann");
        else Comma(_controlSentence.GetChild<Control>(-1), "dann");
        var then = Gap(rule.ThenOff ? "aus" : "an", ControlGap.Then);
        _controlSentence.AddChild(then);
        Comma(then, rule.ThenOff ? "sonst an." : "sonst aus.");
    }

    /// <summary>Komma dicht hinter der Lücke, dann geht der Satz weiter.</summary>
    private static void Comma(Control gap, string text)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 2);
        gap.ReplaceBy(row);
        row.AddChild(gap);
        row.AddChild(ControlText($", {text}"));
    }

    private static Label ControlText(string text)
    {
        var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(0, 34) };
        l.AddThemeFontSizeOverride("font_size", ControlFont);
        return l;
    }

    private static StyleBox Swipe(int tone, bool open = false) => new PaintedBox((w, h, seed) => Meters.Swipe(w, h, tone, open, seed), looks: 6, fine: true).Inset(9, 2, 2);

    private static void Inked(Button b, bool open)
    {
        b.AddThemeStyleboxOverride("normal", open ? GapOpen : GapFill);
        b.AddThemeStyleboxOverride("hover", open ? GapOpen : GapHover);
        b.AddThemeStyleboxOverride("pressed", GapOpen);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) b.AddThemeColorOverride(state, UiTheme.Ink);
        b.AddThemeFontSizeOverride("font_size", ControlFont);
    }

    /// <summary>Eine Lücke im Satz: Klick öffnet oder schließt die Auswahl darunter.</summary>
    private Button Gap(string text, ControlGap gap, ushort item = 0)
    {
        var b = new Button { Text = $"{text} ▾", FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34) };
        Inked(b, _controlGap == gap);
        b.AddThemeFontOverride("font", UiFont.Heading);
        if (item != 0)
        {
            b.ShowIcon(BlockMaterials.Icon(item));
            b.AddThemeConstantOverride("icon_max_width", 26);
        }
        b.Pressed += () =>
        {
            _controlGap = _controlGap == gap ? ControlGap.None : gap;
            Refresh();
        };
        return b;
    }

    /// <summary>Eine Zahl mit − und +; halten läuft weiter, das Mausrad geht auch.</summary>
    private Control Number(ControlField field, int width, out Label number)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 2);
        Button Step(string text, int sign)
        {
            var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(34, 34) };
            Inked(b, false);
            b.AddThemeFontOverride("font", UiFont.Heading);
            b.ButtonDown += () =>
            {
                _client.ControlEdit(field, sign);
                _controlHeld = k => _client.ControlEdit(field, sign * k);
                _controlRepeats = 0;
                _controlRepeat.Start(0.4);
            };
            b.ButtonUp += StopHolding;
            return b;
        }
        row.AddChild(Step("−", -1));
        var label = ControlText("");
        label.CustomMinimumSize = new Vector2(width, 34);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.AddThemeFontOverride("font", UiFont.Heading);
        label.MouseFilter = Control.MouseFilterEnum.Stop;
        label.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } mb) return;
            _client.ControlEdit(field, mb.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
            label.AcceptEvent();
        };
        row.AddChild(label);
        row.AddChild(Step("+", 1));
        number = label;
        return row;
    }

    // ---------------- Was in eine Lücke passt ----------------

    private void BuildChoices(ControlRule rule)
    {
        foreach (var child in _controlChoiceBox.GetChildren()) { _controlChoiceBox.RemoveChild(child); child.QueueFree(); }
        _controlChoices.Visible = _controlGap != ControlGap.None;
        Button Choice(string text, bool chosen, Action pick)
        {
            var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 34) };
            Inked(b, chosen);
            b.AddThemeFontSizeOverride("font_size", 17);
            b.Pressed += () =>
            {
                _controlGap = ControlGap.None;
                pick();
                Refresh();
            };
            return b;
        }
        switch (_controlGap)
        {
            case ControlGap.Condition:
            {
                var grid = new GridContainer { Columns = 2 };
                grid.AddThemeConstantOverride("h_separation", 8);
                grid.AddThemeConstantOverride("v_separation", 6);
                _controlChoiceBox.AddChild(grid);
                foreach (var condition in Enum.GetValues<ControlCondition>())
                    foreach (bool more in condition is ControlCondition.Clock or ControlCondition.Motion ? [false] : new[] { false, true })
                    {
                        int value = (int)condition * 2 + (more ? 1 : 0);
                        string dots = condition == ControlCondition.Clock ? " … und … " : ControlRule.Tail(condition).Length > 0 ? " … " : "";
                        grid.AddChild(Choice(ControlRule.Head(condition, more) + dots + ControlRule.Tail(condition), rule.Condition == condition && rule.More == more,
                            () => _client.ControlEdit(ControlField.Condition, value)));
                    }
                break;
            }
            case ControlGap.Then:
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                _controlChoiceBox.AddChild(row);
                row.AddChild(Choice("an, sonst aus", !rule.ThenOff, () => _client.ControlEdit(ControlField.ThenOff, 0)));
                row.AddChild(Choice("aus, sonst an", rule.ThenOff, () => _client.ControlEdit(ControlField.ThenOff, 1)));
                break;
            }
            case ControlGap.Item:
            {
                var flow = new HFlowContainer();
                flow.AddThemeConstantOverride("h_separation", 4);
                flow.AddThemeConstantOverride("v_separation", 4);
                _controlChoiceBox.AddChild(flow);
                foreach (ushort id in Carried())
                {
                    var b = new Button
                    {
                        Icon = BlockMaterials.Icon(id), TooltipText = ItemRegistry.Get(id).Name, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(46, 46),
                        IconAlignment = HorizontalAlignment.Center, TextureFilter = BlockMaterials.IconFilter(BlockMaterials.Icon(id)),
                    };
                    b.AddThemeStyleboxOverride("normal", rule.Item == id ? CellSelectedStyle : CellStyle);
                    b.AddThemeStyleboxOverride("hover", CellHoverStyle);
                    b.AddThemeStyleboxOverride("pressed", CellHoverStyle);
                    b.AddThemeConstantOverride("icon_max_width", 34);
                    b.Pressed += () => PickForControl(id);
                    flow.AddChild(b);
                }
                _controlChoices.Visible = flow.GetChildCount() > 0;
                break;
            }
        }
    }

    /// <summary>Was der Spieler bei sich trägt, jede Sorte einmal.</summary>
    private IEnumerable<ushort> Carried() => _client.Inventory.Snapshot().Where(s => !s.IsEmpty && ItemRegistry.Exists(s.Id)).Select(s => s.Id).Distinct();

    /// <summary>Ein Gegenstand wurde angeklickt (auch in der Liste rechts): Ist gerade die Lücke für den Vorrat offen, kommt er hinein.</summary>
    private bool PickForControl(ushort item)
    {
        if (!ControlOpen || _controlGap != ControlGap.Item) return false;
        _controlGap = ControlGap.None;
        _client.ControlEdit(ControlField.Item, item);
        if (ControlShown.Item == item) Refresh();
        return true;
    }

    /// <summary>Für den Probelauf: eine Lücke öffnen (0 keine, 1 Bedingung, 2 an oder aus, 3 Gegenstand).</summary>
    public void OpenControlGap(int gap)
    {
        _controlGap = (ControlGap)gap;
        Refresh();
    }

    /// <summary>Für den Probelauf: der Satz, wie er auf dem Blatt steht.</summary>
    public string ControlSentence
    {
        get
        {
            static string Read(Node n) => n switch
            {
                Label l => l.Text,
                Button { Text: "−" or "+" } => "",
                Button b => b.Text.TrimEnd('▾', ' '),
                _ => string.Concat(n.GetChildren().Select(Read)),
            };
            return string.Join(" ", _controlSentence.GetChildren().Select(Read));
        }
    }
}
