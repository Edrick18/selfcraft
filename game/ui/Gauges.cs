using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>Gemalte Flamme am Brennstofffeld: je weniger vom Scheit übrig ist, desto kleiner brennt sie in ihrem Umriss.</summary>
public partial class FlameGauge : Control
{
    private const int Wide = 24, High = 28, Steps = 14;

    // Stufe 0 ist aus, −1 Glut
    private static readonly Dictionary<int, ImageTexture> Pictures = new();
    private int _step;

    public FlameGauge()
    {
        CustomMinimumSize = new Vector2(Wide, High) * PaintedBox.Pixel;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(bool lit, float level, bool embers)
    {
        int step = lit ? (int)MathF.Ceiling(Math.Clamp(level, 0, 1) * Steps) : 0;
        if (step == 0 && embers) step = -1;
        if (step == _step) return;
        _step = step;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Pictures.TryGetValue(_step, out var picture))
            Pictures[_step] = picture = PaintedBox.Texture(Meters.Flame(Wide, High, _step > 0 ? Fire.Burning : _step < 0 ? Fire.Embers : Fire.Out, 3, _step / (double)Steps), fine: false);
        DrawTextureRect(picture, new Rect2(((Size - CustomMinimumSize) / 2).Round(), CustomMinimumSize), false);
    }
}

/// <summary>Balken der Haltbarkeit unten in einem Feld: eine dunkle Kerbe, darin die Farbe – grün, ab gut der Hälfte Ocker, zuletzt Rötel.</summary>
public partial class WearBar : Control
{
    private static readonly Dictionary<Vector2I, ImageTexture> Notches = new();
    private float _left;

    /// <param name="slot">Kantenlänge des Felds, zu dem der Balken gehört.</param>
    public WearBar(int slot)
    {
        (Position, Size) = (new Vector2(6, slot - 13), new Vector2(slot - 12, 8));
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>So viel ist noch übrig, 0 bis 1.</summary>
    public void Set(float left)
    {
        if (left == _left) return;
        _left = left;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = new Vector2I((int)Size.X, (int)Size.Y) / PaintedBox.Pixel;
        if (!Notches.TryGetValue(size, out var notch)) Notches[size] = notch = PaintedBox.Texture(Meters.Notch(size.X, size.Y, 1), fine: false);
        DrawTextureRect(notch, new Rect2(Vector2.Zero, size * PaintedBox.Pixel), false);
        UiTheme.DrawPaint(this, new Rect2(Vector2.Zero, size * PaintedBox.Pixel).Grow(-PaintedBox.Pixel), _left, _left > 0.55f ? UiTheme.Moss : _left > 0.25f ? UiTheme.Ochre : UiTheme.Rust);
    }
}

/// <summary>Kontrolllampe am Steuerkasten: ein grünes Glas in einem Eisenring, dunkel, solange seine Bedingung nicht gilt.</summary>
public partial class LampGauge : Control
{
    private const int Wide = 11;
    private static ImageTexture? _ring, _glass;
    private bool _on;

    public LampGauge()
    {
        CustomMinimumSize = new Vector2(Wide, Wide) * PaintedBox.Pixel;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(bool on)
    {
        if (on == _on) return;
        _on = on;
        QueueRedraw();
    }

    public override void _Draw()
    {
        _ring ??= PaintedBox.Texture(Meters.Lamp(Wide, Wide, false, 1), fine: false);
        _glass ??= PaintedBox.Texture(Meters.Lamp(Wide, Wide, true, 1), fine: false);
        var all = new Rect2(((Size - CustomMinimumSize) / 2).Round(), CustomMinimumSize);
        DrawTextureRect(_glass, all, false, _on ? new Color("bdf060") : new Color("3d4a2c"));
        DrawTextureRect(_ring, all, false);
    }
}

/// <summary>
/// Temperaturband: gefüllt bis zur jetzigen Hitze in der Farbe, in der Metall dabei glüht, mit Strichen bei den Temperaturen,
/// auf die es ankommt („ab 1500 °C“).
/// </summary>
public partial class HeatBar : Control
{
    /// <summary>Eine Marke im Band; <paramref name="Need"/>: ist diese Temperatur nötig (dann grün, sobald erreicht), sonst nur ein Hinweis.</summary>
    public readonly record struct Mark(double At, string Text, bool Need);

    private const int FontSize = 13, BarTop = 19, BarHeight = 26;
    private double _current, _max = 100;
    private readonly List<Mark> _marks = new();

    public HeatBar()
    {
        CustomMinimumSize = new Vector2(280, BarTop + BarHeight + 5);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(double current, double max, IEnumerable<Mark> marks)
    {
        var list = marks.OrderBy(m => m.At).ToList();
        max = Math.Max(1, max);
        if (current == _current && max == _max && list.SequenceEqual(_marks)) return;
        (_current, _max) = (current, max);
        _marks.Clear();
        _marks.AddRange(list);
        QueueRedraw();
    }

    private ImageTexture? _band; // das ganze Band für diese Breite und dieses Ende
    private (int Wide, double Max) _painted;

    public override void _Draw()
    {
        float w = Size.X;
        DrawStyleBox(UiTheme.BarBoard, new Rect2(0, BarTop, w, BarHeight));
        var bar = UiTheme.InBar(new Rect2(0, BarTop, w, BarHeight));
        float Pos(double t) => bar.Position.X + (float)Math.Clamp(t / _max, 0, 1) * bar.Size.X;
        int wide = (int)bar.Size.X / PaintedBox.Pixel;
        if (wide < 1) return;
        if (_band is null || _painted != (wide, _max))
        {
            _painted = (wide, _max);
            _band = PaintedBox.Texture(Meters.Glow(wide, (int)bar.Size.Y / PaintedBox.Pixel, _max, 1), fine: false);
        }
        UiTheme.DrawPart(this, _band, bar.Position, (float)(_current / _max));
        double step = _max > 800 ? 200 : 100;
        for (double t = step; t < _max; t += step) // Kerben im Brett
            DrawRect(new Rect2(MathF.Round(Pos(t)), bar.End.Y + 2, 2, 4), UiTheme.Burnt);

        // Beschriftungen nebeneinander, ohne sich zu überdecken und ohne aus dem Band zu ragen
        var font = GetThemeDefaultFont();
        string[] texts = [.. _marks.Select(m => Lang.Say(m.Text))];
        var widths = texts.Select(t => font.GetStringSize(t, HorizontalAlignment.Left, -1, FontSize).X).ToArray();
        var at = _marks.Select((m, i) => Math.Clamp(Pos(m.At) - widths[i] / 2, 0, w - widths[i])).ToArray();
        for (int i = 1; i < at.Length; i++) at[i] = Math.Max(at[i], at[i - 1] + widths[i - 1] + 10);
        for (int i = at.Length - 1; i >= 0; i--)
            at[i] = Math.Min(at[i], (i == at.Length - 1 ? w : at[i + 1] - 10) - widths[i]);

        for (int i = 0; i < _marks.Count; i++)
        {
            var m = _marks[i];
            float x = MathF.Round(Pos(m.At));
            var color = !m.Need ? UiTheme.InkSoft : _current >= m.At ? UiTheme.Good : UiTheme.Warn;
            if (m.Need) UiTheme.DrawNeed(this, x, BarTop - 2, BarHeight + 2, _current >= m.At);
            else
                for (float y = bar.Position.Y; y < bar.End.Y; y += 6)
                    DrawRect(new Rect2(x - 1, y, 2, 4), new Color(UiTheme.Light, 0.75f));
            DrawString(font, new Vector2(at[i], BarTop - 6), texts[i], HorizontalAlignment.Left, -1, FontSize, color);
        }
    }
}

/// <summary>Füllbalken mit Text darin und wahlweise einem Strich bei der nötigen Menge (Schmelze, Backfortschritt, Vorräte an Zeit und Strom).</summary>
public partial class FillBar : Control
{
    private float _value, _mark = -1;
    private string _text = "";
    private Color _color = UiTheme.Ochre;

    /// <summary>Ab dieser Höhe liegt die Farbe in einem Brett, darunter in einer schlichten Rinne.</summary>
    private const int Board = 26;

    public FillBar(float width, float height)
    {
        CustomMinimumSize = new Vector2(width, height);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(float value, string text, Color color, float mark = -1)
    {
        if (value == _value && text == _text && color == _color && mark == _mark) return;
        (_value, _text, _color, _mark) = (value, text, color, mark);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        bool board = Size.Y >= Board;
        DrawStyleBox(board ? UiTheme.BarBoard : UiTheme.Trough, all);
        var bar = board ? UiTheme.InBar(all) : all.Grow(-PaintedBox.Pixel);
        UiTheme.DrawPaint(this, bar, _value, _color);
        if (_mark >= 0) UiTheme.DrawNeed(this, MathF.Round(bar.Position.X + Math.Clamp(_mark, 0, 1) * bar.Size.X), -2, Size.Y + 2, false);
        if (_text.Length == 0) return;
        var font = GetThemeDefaultFont();
        string text = Lang.Say(_text);
        int size = Math.Clamp((int)Size.Y - 6, 9, 14);
        var origin = new Vector2(0, MathF.Round(bar.GetCenter().Y + size * 0.36f));
        DrawStringOutline(font, origin, text, HorizontalAlignment.Center, Size.X, size, 4, UiTheme.Burnt);
        DrawString(font, origin, text, HorizontalAlignment.Center, Size.X, size, UiTheme.Light);
    }
}
