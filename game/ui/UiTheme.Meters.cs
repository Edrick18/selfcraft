using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>Farben und Pinselstriche für Balken und Anzeigen in den Fenstern.</summary>
public static partial class UiTheme
{
    /// <summary>Farbe in einem Balken: gut, in Arbeit, knapp. Gedämpft wie Erdfarben, aber auf den ersten Blick verschieden.</summary>
    public static readonly Color Moss = new("86a04a"), Ochre = new("cf9a45"), Rust = new("b8482a");

    /// <summary>Was fehlt oder schiefgeht, auf dunklem Holz (auf Papier: <see cref="Warn"/>).</summary>
    public static readonly Color WarnLight = new("eb9a78");

    /// <summary>Schlichte Rinne für kleine Balken; die großen liegen in einem Brett (<see cref="BarBoard"/>).</summary>
    public static readonly StyleBox Trough = new PaintedBox(Carvings.Track, looks: 4), BarBoard = Bar;

    /// <summary>Ockerstrich um etwas, aus dem man gerade etwas nehmen soll.</summary>
    public static readonly StyleBox PickRing = new PaintedBox((w, h, seed) => Carvings.Ring(w, h, Stuff.Ochre, seed), over: 2);

    private static readonly Dictionary<Vector2I, ImageTexture> Strips = new();

    /// <summary>
    /// Malt das linke Stück eines Balkens in <paramref name="area"/>. Die Pinselzüge sind einmal für die ganze Länge gemalt und liegen fest, ein wachsender
    /// Balken deckt nur mehr davon auf.
    /// </summary>
    public static void DrawPaint(CanvasItem on, Rect2 area, float value, Color color)
    {
        var size = new Vector2I(Mathf.CeilToInt(area.Size.X / PaintedBox.Pixel), Mathf.CeilToInt(area.Size.Y / PaintedBox.Pixel));
        if (size.X < 1 || size.Y < 1 || value <= 0) return;
        if (!Strips.TryGetValue(size, out var strip)) Strips[size] = strip = PaintedBox.Texture(Carvings.Paint(size.X, size.Y, Stuff.Chalk, 1, 0), fine: false);
        var (r, g, b) = Sheet.Rgb(Stuff.Chalk, 6); // der mittlere Ton der Züge, er wird zur gewünschten Farbe
        DrawPart(on, strip, area.Position, value, new Color(color.R * 255 / r, color.G * 255 / g, color.B * 255 / b));
    }

    /// <summary>Das linke Stück eines gemalten Bilds, mindestens einen gemalten Bildpunkt breit.</summary>
    public static void DrawPart(CanvasItem on, Texture2D picture, Vector2 at, float value, Color? tint = null)
    {
        var part = new Rect2(0, 0, Mathf.Clamp(Mathf.Round(value * picture.GetWidth()), 1, picture.GetWidth()), picture.GetHeight());
        on.DrawTextureRectRegion(picture, new Rect2(at, part.Size * PaintedBox.Pixel), part, tint);
    }

    /// <summary>Wo in einem Brett (<see cref="BarBoard"/>) dieser Größe die Farbe liegt.</summary>
    public static Rect2 InBar(Rect2 bar)
    {
        const int p = PaintedBox.Pixel;
        return new Rect2(bar.Position + new Vector2(3, 2) * p, (bar.Size / p).Ceil() * p - new Vector2(6, 5) * p);
    }

    private static readonly Dictionary<int, ImageTexture> Needs = new();

    /// <summary>Der Kreidestrich bei der nötigen Menge oder Hitze, mitten über <paramref name="x"/>; grün, sobald sie erreicht ist.</summary>
    public static void DrawNeed(CanvasItem on, float x, float top, float height, bool reached)
    {
        const int wide = 4;
        int high = Mathf.CeilToInt(height / PaintedBox.Pixel);
        if (!Needs.TryGetValue(high, out var picture)) Needs[high] = picture = PaintedBox.Texture(Meters.Need(wide, high, 1), fine: false);
        on.DrawTextureRect(picture, new Rect2(x - wide, top, new Vector2(wide, high) * PaintedBox.Pixel), false, reached ? new Color("b4dc63") : Colors.White);
    }
}
