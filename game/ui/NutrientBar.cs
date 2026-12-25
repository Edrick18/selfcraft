using Godot;
using Selfcraft.Core.Items;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Ein Balken für einen Nährstoff im Acker (0–100, auf Pflanzerde 0–200) mit einem Kreidestrich beim natürlichen Niveau,
/// bis zu dem sich der Acker von selbst erholt.
/// </summary>
public partial class NutrientBar : Control
{
    private readonly Color _color;
    private float _value, _natural;

    public NutrientBar(Color color)
    {
        _color = color;
        CustomMinimumSize = new Vector2(110, 12);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(float value, float natural)
    {
        if (value == _value && natural == _natural) return;
        _value = value;
        _natural = natural;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawStyleBox(UiTheme.Trough, new Rect2(Vector2.Zero, Size));
        var bar = new Rect2(Vector2.Zero, Size).Grow(-PaintedBox.Pixel);
        float full = (float)(_natural > Nutrients.Max ? Nutrients.MadeMax : Nutrients.Max);
        UiTheme.DrawPaint(this, bar, Mathf.Clamp(_value / full, 0, 1), _color);
        UiTheme.DrawNeed(this, Mathf.Round(bar.Position.X + bar.Size.X * Mathf.Clamp(_natural / full, 0, 1)), -2, Size.Y + 4, false);
    }
}
