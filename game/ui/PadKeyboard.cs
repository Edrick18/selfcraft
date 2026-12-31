using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Tastatur auf dem Bildschirm, für alle, die mit dem Gamepad schreiben: Weltname, Schilder, Chat, Suche. Sie tippt wie eine richtige; das Textfeld merkt
/// keinen Unterschied. Sie steht unten und weicht nach oben aus, wenn das Feld dort liegt.
/// </summary>
public sealed partial class PadKeyboard : Control
{
    private const int KeySize = 44, Gap = 5, Columns = 11;

    // Jede Reihe hat elf Zeichen
    private static readonly string[] German = ["1234567890ß", "qwertzuiopü", "asdfghjklöä", "yxcvbnm,.-_"];
    private static readonly string[] English = ["1234567890'", "qwertyuiop-", "asdfghjkl:;", "zxcvbnm,.?_"];
    private static readonly string[] Signs = ["1234567890=", "!?\"§$%&/()#", "+-*=<>[]{}@", "~^°€;:'…_„“"];

    private readonly Label[,] _keys = new Label[4, Columns];
    private readonly Panel[,] _plates = new Panel[4, Columns];
    private PanelContainer _board = null!;
    private Label _help = null!;
    private int _row = 1, _column;
    private bool _capital, _signs;
    private double _wait;
    private Vector2I _push;
    private string _done = "";
    private (int, int) _written = (-1, -1);

    /// <summary>Ein Zeichen, eine Taste (Nummer aus <see cref="KeyCodes"/>) oder Schluss: wahr fertig, falsch abgebrochen.</summary>
    public event Action<char>? Typed;
    public event Action<int>? Pressed;
    public event Action<bool>? Finished;

    public PadKeyboard()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Das Textfeld, für das sie da ist.</summary>
    public Control? Field { get; private set; }

    public bool IsOpen => Visible;

    /// <summary>Für den Probelauf: das gewählte Zeichen und wo das Brett steht.</summary>
    public char Chosen => Shown(_row, _column);
    public Rect2 Board => _board.GetGlobalRect();

    private string[] Rows => _signs ? Signs : Lang.Current == GameLanguage.English ? English : German;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = UiTheme.Window;
        AddChild(_board = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore });
        _board.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 8);
        _board.AddChild(column);
        var grid = new GridContainer { Columns = Columns, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        grid.AddThemeConstantOverride("h_separation", Gap);
        grid.AddThemeConstantOverride("v_separation", Gap);
        column.AddChild(grid);
        for (int r = 0; r < 4; r++)
        for (int c = 0; c < Columns; c++)
        {
            var plate = _plates[r, c] = new Panel { CustomMinimumSize = new Vector2(KeySize + 8, KeySize), MouseFilter = MouseFilterEnum.Ignore };
            grid.AddChild(plate);
            var key = _keys[r, c] = Speech.Own(new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
            key.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            key.AddThemeFontSizeOverride("font_size", 20);
            plate.AddChild(key);
        }
        column.AddChild(_help = Speech.Own(new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore }));
        _help.AddThemeFontSizeOverride("font_size", 14);
        _help.AddThemeColorOverride("font_color", UiTheme.LightSoft);
    }

    public void Open(Control field, string done)
    {
        (Field, _done, _capital, _signs, _row, _column) = (field, done, false, false, 1, 4);
        Visible = true;
        Write();
        Place();
    }

    public void Close()
    {
        Visible = false;
        Field = null;
    }

    private void Write()
    {
        _written = (KeyTexts.Version, Lang.Version);
        for (int r = 0; r < 4; r++)
        for (int c = 0; c < Columns; c++)
        {
            _keys[r, c].Text = Shown(r, c).ToString();
            bool chosen = r == _row && c == _column;
            _plates[r, c].AddThemeStyleboxOverride("panel", chosen ? UiTheme.SlotSelected : UiTheme.Slot);
            _keys[r, c].AddThemeColorOverride("font_color", chosen ? UiTheme.Gold : UiTheme.Light);
        }
        (PadButton Button, string Text)[] help =
        [
            (PadButton.A, "Tippen"), (PadButton.X, "Löschen"), (PadButton.Y, "Leerzeichen"), (PadButton.L3, "Großschreibung"), (PadButton.LT, _signs ? "Buchstaben" : "Sonderzeichen"), (PadButton.B, "Schließen"), (PadButton.Menu, _done),
        ];
        _help.Text = string.Join("   ", Array.ConvertAll(help, h => $"{KeyTexts.Of(h.Button)} {Lang.Say(h.Text)}"));
        _board.ResetSize();
    }

    private char Shown(int row, int column) => Rows[row][column] is var c && _capital ? c == 'ß' ? 'ẞ' : char.ToUpperInvariant(c) : c;

    /// <summary>Unten in der Mitte; liegt dort das Feld, dann oben.</summary>
    private void Place()
    {
        var size = _board.GetCombinedMinimumSize();
        _board.Size = size;
        var room = GetViewportRect().Size;
        float x = (room.X - size.X) / 2, low = room.Y - size.Y - 14;
        bool blocked = Field is { } field && IsInstanceValid(field) && new Rect2(x, low, size).Grow(8).Intersects(field.GetGlobalRect());
        _board.Position = new Vector2(x, blocked ? 14 : low).Round();
    }

    // ---------------- Bedienung ----------------

    public void Press(PadPress press)
    {
        bool first = press.Phase == PadPhase.Down;
        if (press.Phase is PadPhase.Up or PadPhase.Long) return;
        switch (press.Bind.Button)
        {
            case PadButton.Up: Move(0, -1); break;
            case PadButton.Down: Move(0, 1); break;
            case PadButton.Left: Move(-1, 0); break;
            case PadButton.Right: Move(1, 0); break;
            case PadButton.A:
                Typed?.Invoke(Shown(_row, _column));
                if (first && _capital && press.Bind.Layer == PadLayer.None)
                {
                    _capital = false; // wie am Telefon: ein Großbuchstabe, dann wieder klein
                    Write();
                }
                break;
            case PadButton.X: Pressed?.Invoke(KeyCodes.Backspace); break;
            case PadButton.Y: Typed?.Invoke(' '); break;
            case PadButton.LB: Pressed?.Invoke(KeyCodes.Left); break;
            case PadButton.RB: Pressed?.Invoke(KeyCodes.Right); break;
            case PadButton.L3 when first:
                _capital = !_capital;
                Write();
                break;
            case PadButton.LT when first:
                _signs = !_signs;
                Write();
                break;
            case PadButton.Menu when first: Finished?.Invoke(true); break;
            case PadButton.B when first: Finished?.Invoke(false); break;
        }
    }

    private void Move(int x, int y)
    {
        _column = (_column + x + Columns) % Columns;
        _row = (_row + y + 4) % 4;
        Write();
    }

    /// <summary>Der linke Stick geht auch: ein Ausschlag ein Schritt, gehalten weiter.</summary>
    public void Step(double delta, PadState state)
    {
        var (x, y) = state.LeftStick;
        Vector2I push = Math.Max(Math.Abs(x), Math.Abs(y)) < 0.5 ? Vector2I.Zero : Math.Abs(x) > Math.Abs(y) ? new(Math.Sign(x), 0) : new(0, Math.Sign(y));
        _wait -= delta;
        if (push != Vector2I.Zero && (push != _push || _wait <= 0))
        {
            _wait = push != _push ? 0.35 : 0.11;
            Move(push.X, push.Y);
        }
        _push = push;
        if (_written != (KeyTexts.Version, Lang.Version)) Write();
        Place(); // das Feld kann noch wandern, während sein Fenster aufgeht
    }
}
