using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Ui;

/// <summary>Einen Wegweiser beschriften: je Richtung eine Zeile; was leer bleibt, hat kein Brett. Enter geht weiter, in der letzten ist man fertig.</summary>
public partial class SignpostWindow : CanvasLayer
{
    private readonly GameClient _client;
    private Control _root = null!;
    private readonly LineEdit[] _lines = new LineEdit[WritingIds.Directions];

    public SignpostWindow(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    public BlockPos Post { get; private set; }

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    public event Action<SignpostSaveMsg>? Written;
    public event Action? Closed;

    /// <summary>Für den Probelauf.</summary>
    public IReadOnlyList<LineEdit> Lines => _lines;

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
        box.AddThemeConstantOverride("separation", 8);
        frame.AddChild(box);

        box.AddChild(UiTheme.TitlePlate("Wegweiser"));
        var board = new PanelContainer();
        board.AddThemeStyleboxOverride("panel", UiTheme.SignBoard(22));
        box.AddChild(board);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 2);
        board.AddChild(grid);
        for (int i = 0; i < _lines.Length; i++)
        {
            int at = i;
            var name = new Label { Text = WritingIds.DirectionNames[i] };
            UiTheme.Burn(name, 16);
            grid.AddChild(name);
            var line = _lines[i] = new LineEdit
            {
                MaxLength = WritingText.SignMax, CustomMinimumSize = new Vector2(330, 0), CaretBlink = true, ContextMenuEnabled = false,
            };
            UiTheme.WriteOnSign(line, 18);
            line.TextSubmitted += _ =>
            {
                if (at + 1 < _lines.Length) Focus(at + 1);
                else Finish();
            };
            grid.AddChild(line);
        }

        var last = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        last.AddThemeConstantOverride("separation", 8);
        box.AddChild(last);
        foreach (var (text, act) in new (string, Action)[] { ("Abbrechen", RequestClose), ("Fertig", Finish) })
        {
            var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
            b.Pressed += act;
            last.AddChild(b);
        }
    }

    public void Open(BlockPos post, IReadOnlyList<string> texts)
    {
        Post = post;
        for (int i = 0; i < _lines.Length; i++) _lines[i].Text = i < texts.Count ? texts[i] : "";
        _root.Visible = true;
        Focus(0);
    }

    private void Focus(int i)
    {
        _lines[i].GrabFocus();
        _lines[i].CaretColumn = _lines[i].Text.Length;
    }

    private void Finish()
    {
        if (!IsOpen) return;
        Written?.Invoke(new SignpostSaveMsg(Post, _lines.Select(l => l.Text).ToArray()));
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

    public override void _Process(double delta)
    {
        if (IsOpen && !WritingIds.IsFoot(_client.World.GetBlock(Post))) RequestClose(); // abgebaut, während man schrieb
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        int at = Array.FindIndex(_lines, l => l.HasFocus());
        if (key.PhysicalKeycode == Key.Escape) RequestClose();
        else if (key.Keycode is Key.Up or Key.Down && at >= 0) Focus(System.Math.Clamp(at + (key.Keycode == Key.Up ? -1 : 1), 0, _lines.Length - 1));
        else return;
        GetViewport().SetInputAsHandled();
    }
}
