using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Ein Schild beschriften: vier Zeilen auf einem Brett, mittig wie später in der Welt. Enter geht eine Zeile weiter, in der letzten ist man
/// fertig; Escape lässt alles, wie es war.
/// </summary>
public partial class SignWindow : CanvasLayer
{
    private Control _root = null!;
    private readonly LineEdit[] _lines = new LineEdit[Signs.Lines];

    public SignWindow() => Layer = 6;

    public bool IsOpen => _root.Visible;

    /// <summary>Das Schild, das gerade beschriftet wird.</summary>
    public BlockPos Sign { get; private set; }

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    public event Action<BlockPos, string>? Written;
    public event Action? Closed;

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

        var board = new PanelContainer();
        board.AddThemeStyleboxOverride("panel", UiTheme.SignBoard(22));
        box.AddChild(board);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 4);
        board.AddChild(rows);
        for (int i = 0; i < _lines.Length; i++)
        {
            int at = i;
            var line = _lines[i] = new LineEdit
            {
                MaxLength = Signs.PerLine, Alignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(372, 0), CaretBlink = true, ContextMenuEnabled = false,
            };
            UiTheme.WriteOnSign(line, 22);
            line.TextSubmitted += _ =>
            {
                if (at + 1 < _lines.Length) Focus(at + 1);
                else Finish();
            };
            rows.AddChild(line);
        }

        box.AddChild(new Label
        {
            Text = "Mit Farbpulver in der Hand wird die Schrift farbig, mit Holzkohle wieder dunkel.", AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center,
        });
        var last = new HBoxContainer();
        last.AddThemeConstantOverride("separation", 8);
        box.AddChild(last);
        last.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        foreach (var (text, act) in new (string, Action)[] { ("Abbrechen", RequestClose), ("Fertig", Finish) })
        {
            var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
            b.Pressed += act;
            last.AddChild(b);
        }
    }

    public void Open(BlockPos sign, string text)
    {
        Sign = sign;
        string[] lines = text.Split('\n');
        for (int i = 0; i < _lines.Length; i++) _lines[i].Text = i < lines.Length ? lines[i] : "";
        _root.Visible = true;
        Focus(0);
    }

    /// <summary>Farbe der Schrift; null: eingebrannt.</summary>
    public void WriteIn(Color? ink)
    {
        foreach (var l in _lines) UiTheme.SignInk(l, ink);
    }

    private void Focus(int i)
    {
        _lines[i].GrabFocus();
        _lines[i].CaretColumn = _lines[i].Text.Length;
    }

    private void Finish()
    {
        Written?.Invoke(Sign, string.Join('\n', _lines.Select(l => l.Text)));
        RequestClose();
    }

    public void RequestClose()
    {
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    public void Close()
    {
        _root.Visible = false;
        foreach (var l in _lines) l.ReleaseFocus();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        int at = Array.FindIndex(_lines, l => l.HasFocus());
        if (key.PhysicalKeycode == Key.Escape) RequestClose();
        else if (key.Keycode is Key.Up or Key.Down && at >= 0) Focus(Math.Clamp(at + (key.Keycode == Key.Up ? -1 : 1), 0, _lines.Length - 1));
        else return;
        GetViewport().SetInputAsHandled();
    }
}
