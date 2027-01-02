using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Legetisch für Mosaike: links das Feld aus 16 × 16 Steinen, rechts die Steine, darunter fertige Muster und was das Bild kostet. Der Entwurf bleibt, bis man einen anderen macht; gelegt
/// wird er draußen mit der rechten Taste.
/// </summary>
public partial class MosaicWindow(GameClient client) : StudioWindow
{
    private const int Side = Mosaics.Side, Undoes = 32;

    private readonly byte[] _picture = new byte[Mosaics.Cells];
    private readonly List<byte[]> _before = [];
    private readonly List<(int Color, Button Button, Label Many)> _stones = [];
    private Control _canvas = null!;
    private ImageTexture? _face;
    private Button _undo = null!, _take = null!;
    private Label _name = null!, _bill = null!;
    private byte[]? _under;
    private int _color = 1, _cell = 26;
    private bool _filling, _stale = true;
    private Button _fill = null!;
    private int? _stroke; // läuft ein Strich: welcher Stein, 0 nimmt weg
    private Vector2 _last;
    private string _billNow = "";

    /// <summary>Beim Schließen: das Bild, das man legen will.</summary>
    public event Action<byte[]>? Designed;
    public event Action? Clicked;

    /// <summary>Für den Probelauf.</summary>
    public (Control Canvas, byte[] Picture, int Cell) ForTest => (_canvas, _picture, _cell);

    protected override void Build()
    {
        Heading.Text = "Mosaik";
        var halves = Row(Box, BoxContainer.AlignmentMode.Center);
        halves.AddThemeConstantOverride("separation", 14);

        var left = new VBoxContainer();
        halves.AddChild(left);
        var pit = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(5));
        left.AddChild(pit);
        _canvas = new Control { CustomMinimumSize = Vector2.One * Side * _cell, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        _canvas.Draw += Draw;
        _canvas.GuiInput += CanvasInput;
        _canvas.MouseExited += () => _canvas.QueueRedraw();
        pit.AddChild(_canvas);
        var tools = Row(left, BoxContainer.AlignmentMode.Center);
        tools.AddThemeConstantOverride("separation", 4);
        _undo = Small(tools, "Zurück", Undo, "Den letzten Schritt zurücknehmen");
        _fill = Small(tools, "Füllen", () => _filling = _fill.ButtonPressed, "Die ganze zusammenhängende Fläche auf einmal");
        _fill.ToggleMode = true;
        Small(tools, "Drehen", () => Change(p => Mosaics.Turned(p)), "Eine Vierteldrehung");
        Small(tools, "Spiegeln", () => Change(p => Mosaics.Mirrored(p)), "Links und rechts vertauschen");
        Small(tools, "Leeren", () => Change(_ => new byte[Mosaics.Cells]), "Alle Steine wegnehmen");

        var right = new VBoxContainer();
        right.AddThemeConstantOverride("separation", 6);
        halves.AddChild(right);
        foreach (var group in Enumerable.Range(1, Mosaics.Colors).GroupBy(c => Mosaics.Of(c).Stuff))
        {
            var grid = new GridContainer { Columns = 10 };
            grid.AddThemeConstantOverride("h_separation", 3);
            grid.AddThemeConstantOverride("v_separation", 3);
            right.AddChild(grid);
            foreach (int color in group) grid.AddChild(StoneButton(color));
        }
        _name = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(330, 0) };
        _name.AddThemeColorOverride("font_color", UiTheme.Gold);
        right.AddChild(_name);

        var ready = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        ready.AddThemeConstantOverride("separation", 5);
        right.AddChild(ready);
        for (int i = 0; i < MosaicPatterns.All.Length; i++)
        {
            int pattern = i;
            var b = new Button { TooltipText = MosaicPatterns.All[i].Name, CustomMinimumSize = new Vector2(50, 50), FocusMode = Control.FocusModeEnum.None, ExpandIcon = true, IconAlignment = HorizontalAlignment.Center };
            b.Icon = Texture(MosaicArt.Picture(MosaicPatterns.Picture(i)), MosaicArt.Wide);
            b.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
            b.Pressed += () => Use(MosaicPatterns.Picture(pattern));
            ready.AddChild(b);
        }
        _bill = Speech.Own(new Label { CustomMinimumSize = new Vector2(330, 74), AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Top, SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        _bill.AddThemeFontSizeOverride("font_size", 14);
        _bill.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        right.AddChild(_bill);

        var row = Row(right);
        _take = Small(row, "Von der Wand", () => { if (_under is not null) Use(_under); }, "Das Mosaik, das man gerade ansah");
        Small(row, "Fertig", RequestClose);
    }

    private Button StoneButton(int color)
    {
        var b = new Button { CustomMinimumSize = new Vector2(31, 31), FocusMode = Control.FocusModeEnum.None, ToggleMode = true, ExpandIcon = true, IconAlignment = HorizontalAlignment.Center, TooltipText = Mosaics.Of(color).Name };
        b.Icon = Texture(MosaicArt.Swatch(color), MosaicArt.Dots);
        b.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        foreach (string state in (string[])["normal", "hover", "pressed"]) b.AddThemeStyleboxOverride(state, Edge(state));
        b.Pressed += () => Pick(color);
        var many = new Label { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, MouseFilter = Control.MouseFilterEnum.Ignore };
        many.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        many.AddThemeFontSizeOverride("font_size", 11);
        many.AddThemeConstantOverride("outline_size", 4);
        many.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
        b.AddChild(many);
        _stones.Add((color, b, many));
        return b;
    }

    private static StyleBoxFlat Edge(string state)
    {
        var box = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.35f), BorderColor = state == "pressed" ? UiTheme.Gold : state == "hover" ? UiTheme.LightSoft : new Color(0, 0, 0, 0.5f) };
        box.SetBorderWidthAll(2);
        box.SetContentMarginAll(3);
        return box;
    }

    private static ImageTexture Texture(byte[] data, int wide)
    {
        var image = Image.CreateFromData(wide, wide, false, Image.Format.Rgba8, data);
        if (wide > 64) image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <param name="now">Der Entwurf von zuletzt.</param>
    /// <param name="under">Das Mosaik, das man gerade ansieht.</param>
    public void Open(byte[]? now, byte[]? under)
    {
        if (now is not null) now.CopyTo(_picture, 0);
        else if (under is not null) under.CopyTo(_picture, 0);
        else Array.Clear(_picture);
        _under = under;
        _before.Clear();
        (_stroke, _stale) = (null, true);
        Pick(HearthIds.StoneColor(client.Inventory.SelectedStack.Id));
        Appear();
        _canvas.QueueRedraw();
    }

    public override void Close()
    {
        if (IsOpen) Designed?.Invoke([.. _picture]);
        base.Close();
    }

    protected override bool StillThere() => HearthIds.IsStone(client.Inventory.SelectedStack.Id);

    protected override void Fit(bool low)
    {
        _cell = low ? 20 : 26;
        _canvas.CustomMinimumSize = Vector2.One * Side * _cell;
        _canvas.QueueRedraw();
    }

    protected override void Step()
    {
        _undo.Disabled = _before.Count == 0;
        _take.Disabled = _under is null;
        if (_stroke is not null && !Input.IsMouseButtonPressed(MouseButton.Left) && !Input.IsMouseButtonPressed(MouseButton.Right) && !MouseCapture.Virtual && !PadDriver.Active) _stroke = null;
        foreach (var (color, button, many) in _stones)
        {
            int have = client.Inventory.CountOf(HearthIds.StoneItem(color));
            many.Text = have > 0 ? $"{have}" : "";
            button.Modulate = have > 0 || client.Creative ? Colors.White : new Color(1, 1, 1, 0.45f);
        }
        string bill = BillText();
        if (bill != _billNow) _bill.Text = _billNow = bill;
    }

    private string BillText()
    {
        var bill = Mosaics.Bill(_picture);
        if (bill.Count == 0) return Lang.Say($"Links legen, rechts wegnehmen.");
        return string.Join("\n", bill.Select(b =>
        {
            string name = Lang.Say(ItemRegistry.Get(HearthIds.StoneItem(b.Key)).Name);
            int have = client.Inventory.CountOf(HearthIds.StoneItem(b.Key));
            return client.Creative || have >= b.Value ? $"{b.Value} × {name}" : $"{b.Value} × {name} ({Lang.Say($"es fehlen {b.Value - have}")})";
        }));
    }

    private void Pick(int color)
    {
        _color = color;
        foreach (var (c, button, _) in _stones) button.SetPressedNoSignal(c == color);
        _name.Text = Mosaics.Of(color).Name;
    }

    /// <summary>Ein fertiges Muster oder das Bild von der Wand in den Entwurf (auch für den Probelauf).</summary>
    public void Use(byte[] picture) => Change(_ => picture);

    private void Keep()
    {
        _before.Add([.. _picture]);
        if (_before.Count > Undoes) _before.RemoveAt(0);
    }

    private void Change(Func<byte[], byte[]> how)
    {
        Keep();
        how(_picture).CopyTo(_picture, 0);
        Clicked?.Invoke();
        Renew();
    }

    private void Undo()
    {
        if (_before.Count == 0) return;
        _before[^1].CopyTo(_picture, 0);
        _before.RemoveAt(_before.Count - 1);
        Renew();
    }

    private void Renew()
    {
        _stale = true;
        _canvas.QueueRedraw();
    }

    private void CanvasInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } b:
                if (!b.Pressed) { _stroke = null; break; }
                int stone = b.ButtonIndex == MouseButton.Left ? _color : 0;
                if (_filling)
                {
                    if (At(b.Position) is { } from) Flood(from, (byte)stone);
                    break;
                }
                Keep();
                _stroke = stone;
                _last = b.Position;
                Stroke(b.Position);
                Clicked?.Invoke();
                break;
            case InputEventMouseMotion m:
                if (_stroke is not null) Stroke(m.Position);
                else _canvas.QueueRedraw();
                break;
        }
    }

    private int? At(Vector2 p) => (Mathf.FloorToInt(p.X / _cell), Mathf.FloorToInt(p.Y / _cell)) is var (x, y) && x is >= 0 and < Side && y is >= 0 and < Side ? y * Side + x : null;

    /// <summary>Vom letzten Punkt bis hierher, lückenlos.</summary>
    private void Stroke(Vector2 to)
    {
        int steps = Math.Max(1, (int)(_last.DistanceTo(to) / _cell * 3));
        for (int i = 0; i <= steps; i++)
            if (At(_last.Lerp(to, (float)i / steps)) is { } at) _picture[at] = (byte)_stroke!.Value;
        _last = to;
        Renew();
    }

    private void Flood(int from, byte stone)
    {
        byte old = _picture[from];
        if (old == stone) return;
        Keep();
        var open = new Queue<int>([from]);
        _picture[from] = stone;
        while (open.TryDequeue(out int at))
            foreach (int next in (ReadOnlySpan<int>)[at % Side > 0 ? at - 1 : -1, at % Side < Side - 1 ? at + 1 : -1, at - Side, at + Side])
                if (next is >= 0 and < Mosaics.Cells && _picture[next] == old)
                {
                    _picture[next] = stone;
                    open.Enqueue(next);
                }
        Clicked?.Invoke();
        Renew();
    }

    private void Draw()
    {
        if (_stale || _face is null)
        {
            _stale = false;
            _face = Texture(MosaicArt.Picture(_picture), MosaicArt.Wide);
        }
        var whole = new Rect2(Vector2.Zero, _canvas.Size);
        _canvas.DrawRect(whole, new Color("b9ab93"));
        for (int i = 1; i < Side; i++)
        {
            var line = new Color(0.35f, 0.28f, 0.2f, i % 8 == 0 ? 0.55f : i % 4 == 0 ? 0.35f : 0.16f);
            _canvas.DrawLine(new Vector2(i * _cell, 0), new Vector2(i * _cell, whole.Size.Y), line);
            _canvas.DrawLine(new Vector2(0, i * _cell), new Vector2(whole.Size.X, i * _cell), line);
        }
        _canvas.DrawTextureRect(_face, whole, false);
        if (At(_canvas.GetLocalMousePosition()) is { } at) _canvas.DrawRect(new Rect2(at % Side * _cell, at / Side * _cell, _cell, _cell), UiTheme.Gold, false, 2);
    }
}
