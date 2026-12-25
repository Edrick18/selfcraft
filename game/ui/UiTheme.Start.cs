using System;
using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>Was nur der Startbildschirm und die Fenster davor brauchen: Bretter aus einem Stück, Vorlagen mit Zettel, Farbkleckse.</summary>
public static partial class UiTheme
{
    private static readonly (string Name, Press Look)[] ButtonStates =
        [("normal", Press.Normal), ("hover", Press.Hover), ("pressed", Press.Chosen), ("hover_pressed", Press.Chosen), ("disabled", Press.Off)];

    /// <summary>Höhe des Namens über dem Zettel einer Vorlage, in Bildschirmpunkten.</summary>
    public const int NoticeHead = 38;

    private static Theme? _planks, _notices;

    /// <summary>Knöpfe, die auch in großen Fenstern ein einziges Brett sind; gehört unter <see cref="Window"/>.</summary>
    public static Theme Planks => _planks ??= Buttons((w, h, state, seed) => Carvings.Button(w, h, state, seed, true));

    /// <summary>Knöpfe mit einem angenagelten Zettel unter dem Namen; gehört unter <see cref="Window"/>.</summary>
    public static Theme Notices => _notices ??= Buttons((w, h, state, seed) => Core.Painting.Notices.Board(w, h, NoticeHead / PaintedBox.Pixel, state, seed));

    /// <summary>Dasselbe Brett wie in <see cref="Planks"/>, aber nichts zum Drücken.</summary>
    public static readonly StyleBox Plank = new PaintedBox((w, h, seed) => Carvings.Button(w, h, Press.Normal, seed, true), over: Carvings.ButtonOver, looks: 8).Inset(16, 10, 12);

    /// <summary>Rötelstrich um den gewählten Farbklecks.</summary>
    public static readonly StyleBox DabRing = new PaintedBox((w, h, seed) => Carvings.Ring(w, h, Stuff.RedChalk, seed), looks: 6, fine: true);

    private static Theme Buttons(Func<int, int, Press, uint, Sheet> paint)
    {
        var t = new Theme();
        foreach (var (name, look) in ButtonStates)
            t.SetStylebox(name, "Button", new PaintedBox((w, h, seed) => paint(w, h, look, seed), over: Carvings.ButtonOver, looks: 8, fine: true).Inset(12, look == Press.Chosen ? 6 : 4, look == Press.Chosen ? 4 : 6));
        return t;
    }

    /// <summary>Ein Klecks in der Farbe <paramref name="rgb"/>, <paramref name="size"/> Bildschirmpunkte groß.</summary>
    public static ImageTexture Dab(Vector2I size, int rgb, uint seed)
    {
        var cells = size / PaintedBox.Pixel;
        using var image = Image.CreateFromData(cells.X, cells.Y, false, Image.Format.Rgba8, Core.Painting.Notices.Dab(cells.X, cells.Y, rgb, seed));
        image.Resize(size.X, size.Y, Image.Interpolation.Nearest);
        return ImageTexture.CreateFromImage(image);
    }
}
