using System;
using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Balken, dessen Stand sich dauernd ändern darf: Die Farbe ist einmal in voller Länge gemalt, gezeigt wird davon nur das Stück bis zum Stand. Neu gezeichnet
/// wird erst, wenn ein ganzer gemalter Bildpunkt dazukommt oder wegfällt.
/// </summary>
public partial class PaintedBar : Control
{
    private readonly StyleBox? _back;
    private readonly Rect2I _room;
    private readonly ImageTexture _paint;
    private int _shown;
    private Color _tint = Colors.White;

    /// <param name="size">Größe in Bildschirmpunkten.</param>
    /// <param name="room">Wo die Farbe liegt, in gemalten Bildpunkten.</param>
    /// <param name="back">Brett oder Rinne dahinter.</param>
    public PaintedBar(Vector2 size, Rect2I room, Stuff paint, StyleBox? back, uint seed = 1)
    {
        (_room, _back) = (room, back);
        _paint = PaintedBox.Texture(Carvings.Paint(room.Size.X, room.Size.Y, paint, seed, 0), false);
        CustomMinimumSize = Size = size;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Färbt die gemalte Farbe ein, siehe <see cref="UiTheme.Dyed"/>.</summary>
    public Color Tint
    {
        set
        {
            if (value == _tint) return;
            _tint = value;
            QueueRedraw();
        }
    }

    /// <summary>Stand von 0 bis 1; ein Rest bleibt immer als ein Bildpunkt zu sehen.</summary>
    public void Set(double share)
    {
        int shown = share <= 0 || double.IsNaN(share) ? 0 : Math.Clamp((int)Math.Round(share * _room.Size.X), 1, _room.Size.X);
        if (shown == _shown) return;
        _shown = shown;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_back is not null) DrawStyleBox(_back, new Rect2(Vector2.Zero, Size));
        for (int y = 0; y < _room.Size.Y; y++)
        {
            int run = _shown - (_shown > 1 && (y * 7 + _shown) % 5 < 2 ? 1 : 0); // das Ende ist ausgefranst
            if (run <= 0) continue;
            var at = (_room.Position + new Vector2I(0, y)) * PaintedBox.Pixel;
            DrawTextureRectRegion(_paint, new Rect2(at, new Vector2(run, 1) * PaintedBox.Pixel), new Rect2(0, y, run, 1), _tint);
        }
    }
}
