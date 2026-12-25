using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Gemalter Pfeil zwischen Zutaten und Ergebnis: dunkel eingebrannt und, so weit der Vorgang ist, von links mit Ocker ausgemalt. Klein und leer steht er auf
/// den Rezeptkarten.
/// </summary>
public partial class PaintedArrow : Control
{
    private static readonly Dictionary<Vector2I, (ImageTexture Burnt, ImageTexture Painted)> Pictures = new();
    private readonly Vector2I _size;
    private float _value;

    /// <summary>Maße in gemalten Bildpunkten.</summary>
    public PaintedArrow(int wide = 44, int high = 25)
    {
        _size = new Vector2I(wide, high);
        CustomMinimumSize = _size * PaintedBox.Pixel;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(float value)
    {
        value = Math.Clamp(value, 0, 1);
        if (value == _value) return;
        _value = value;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Pictures.TryGetValue(_size, out var pictures))
            Pictures[_size] = pictures = (PaintedBox.Texture(Carvings.Pointer(_size.X, _size.Y, false, 1), fine: false), PaintedBox.Texture(Carvings.Pointer(_size.X, _size.Y, true, 1), fine: false));
        var at = ((Size - CustomMinimumSize) / 2).Round();
        DrawTextureRect(pictures.Burnt, new Rect2(at, CustomMinimumSize), false);
        if (_value > 0) UiTheme.DrawPart(this, pictures.Painted, at, _value);
    }
}
