using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Zeichen auf beiden Karten: man selbst, die Mitspieler, Windrose, Nordzeiger und Maßstab. <see cref="MarkPaint"/> malt sie wie die Marker mit Tinte und
/// Erdfarben, jede Blickrichtung einmal.
/// </summary>
public static class MapSigns
{
    private static readonly Color Dark = UiTheme.Burnt, Paper = new("f1e2bc");
    private const int Red = 0xC23A22;

    private static readonly Dictionary<(string What, int Turn, int Rgb, float Radius), ImageTexture> Pictures = new();

    /// <summary>Ein Zeichen mit seiner Mitte an diese Stelle setzen, auf ganze Bildpunkte.</summary>
    private static void Put(CanvasItem canvas, Vector2 at, string what, int turn, int rgb, float radius, int size, Func<byte[]> paint)
    {
        var key = (what, turn, rgb, radius);
        if (Pictures.Count > 1000) Pictures.Clear();
        if (!Pictures.TryGetValue(key, out var picture)) Pictures[key] = picture = MapMarkPainter.Texture(paint(), size);
        canvas.DrawTexture(picture, (at - new Vector2(size / 2f, size / 2f)).Round());
    }

    /// <summary>Der eigene Ort: ein Pfeil in Blickrichtung (Gier 0 schaut nach Norden, größer dreht nach links).</summary>
    public static void Me(CanvasItem canvas, Vector2 at, float yaw, float size)
    {
        int turn = MarkPaint.TurnOf(yaw), wide = Mathf.CeilToInt(size) * 2 + 10;
        Put(canvas, at, "ich", turn, 0, size, wide, () => MarkPaint.Me(turn, size, wide));
    }

    /// <summary>Ein Mitspieler; der Name steht nur auf der großen Karte.</summary>
    public static void Other(CanvasItem canvas, Vector2 at, float yaw, float size, string? name)
    {
        int turn = MarkPaint.TurnOf(yaw), wide = Mathf.CeilToInt(size * 1.65f) * 2 + 6;
        Put(canvas, at, "andere", turn, 0, size, wide, () => MarkPaint.Other(turn, size, wide));
        if (name is not null) Text(canvas, at + new Vector2(0, -size - 9), name, 15, true);
    }

    /// <summary>Das Reittier mit dem eigenen Medaillon (Content/Riding).</summary>
    public static void Mount(CanvasItem canvas, Vector2 at, float size)
    {
        int wide = Mathf.CeilToInt(size) * 2 + 4;
        Put(canvas, at, "mount_mark", 0, 0, size, wide, () => MarkPaint.Mount(size, wide));
    }

    /// <summary>Kleine Spitze, die in Richtung <paramref name="way"/> zeigt.</summary>
    public static void Pointer(CanvasItem canvas, Vector2 at, Vector2 way, int rgb)
    {
        int turn = MarkPaint.TurnOf(MathF.Atan2(-way.X, -way.Y));
        Put(canvas, at, "spitze", turn, rgb, 5, 16, () => MarkPaint.Pointer(turn, rgb, 5, 16));
    }

    /// <summary>Pfeil nach unten, wie er vor einer Tiefe steht.</summary>
    public static void Down(CanvasItem canvas, Vector2 at) => Put(canvas, at, "tief", 0, 0, 0, 12, () => MarkPaint.Down(12));

    /// <summary>Text mit hellem Saum, damit er auf jedem Grund zu lesen ist; <paramref name="at"/> ist die Grundlinie, wahlweise in der Mitte.</summary>
    public static void Text(CanvasItem canvas, Vector2 at, string text, int size, bool centered, int rim = 6)
    {
        var font = UiFont.Heading;
        float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        if (centered) at.X -= w / 2;
        at = at.Round();
        canvas.DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, rim, Paper);
        canvas.DrawString(font, at, text, HorizontalAlignment.Left, -1, size, Dark);
    }

    /// <summary>Eine Beschriftung im selben Aussehen wie <see cref="Text"/>.</summary>
    public static void Style(Label label, int size)
    {
        label.AddThemeFontOverride("font", UiFont.Heading);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", Dark);
        label.AddThemeColorOverride("font_outline_color", Paper);
        label.AddThemeConstantOverride("outline_size", 6);
    }

    /// <summary>Windrose der großen Karte, der Norden ist oben.</summary>
    public static void Compass(CanvasItem canvas, Vector2 at, float size)
    {
        int wide = Mathf.CeilToInt(size) * 2 + 4;
        Put(canvas, at, "rose", 0, 0, size, wide, () => MarkPaint.Rose(size, wide));
        Text(canvas, at + new Vector2(0, -size - 5), "N", (int)(size * 0.46f), true);
    }

    /// <summary>Kleiner Nordzeiger am oberen Rand der kleinen Karte.</summary>
    public static void North(CanvasItem canvas, Vector2 at)
    {
        Pointer(canvas, at + new Vector2(0, 5), Vector2.Up, Red);
        Text(canvas, at + new Vector2(0, 21), "N", 14, true);
    }

    private static readonly StyleBox Ruler = new PaintedBox(Inks.Ruler);
    private static readonly int[] Rounds = [1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000];

    /// <summary>Maßstab: ein Balken über eine runde Zahl Blöcke. <paramref name="at"/> ist sein linkes Ende.</summary>
    public static void Scale(CanvasItem canvas, Vector2 at, double pixelsPerBlock)
    {
        int blocks = Rounds[0];
        foreach (int n in Rounds)
            if (n * pixelsPerBlock <= 170) blocks = n;
        const int rim = 2; // so breit ist der helle Saum
        float w = MathF.Round((float)(blocks * pixelsPerBlock) / 2) * 2;
        canvas.DrawStyleBox(Ruler, new Rect2(at.Round() - new Vector2(rim, 10), new Vector2(w + 2 * rim, 12)));
        Text(canvas, at + new Vector2(w / 2, -15), Lang.Say(blocks == 1 ? "1 Block" : $"{blocks} Blöcke"), 14, true);
    }
}
