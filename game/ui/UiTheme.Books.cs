using System.Linq;
using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>Aussehen von allem, was man liest und beschriftet: Zeilen einer Tabelle oder Liste, Striche mit der Feder, das Brett eines Schilds.</summary>
public static partial class UiTheme
{
    // ---------------- Zeilen ----------------

    /// <summary>Tabelle auf Pergament: Kopf, jede zweite Zeile, die übrigen.</summary>
    public static readonly StyleBox TableHead = TableRow(new PaintedBox((w, h, seed) => Inks.Wash(w, h, Stuff.Paper, 7, seed), looks: 6)),
        TableDark = TableRow(new PaintedBox((w, h, seed) => Inks.Wash(w, h, Stuff.Paper, 8, seed), looks: 6)), TableLight = TableRow(new StyleBoxEmpty());

    private static StyleBox TableRow(StyleBox box)
    {
        box.ContentMarginLeft = box.ContentMarginRight = 10;
        box.ContentMarginTop = box.ContentMarginBottom = 4;
        return box;
    }

    /// <summary>
    /// Pinselzüge hinter den Zeilen einer Liste, die ein einziges Element zeichnet: Zeile i nimmt Nummer i % <see cref="Strokes"/>, so sehen Nachbarn verschieden aus.
    /// Auf Pergament jede zweite Zeile und die unter der Maus, auf dunklem Holz nur die unter der Maus.
    /// </summary>
    public static readonly StyleBox[] ListDark = Brushed(Stuff.Paper, 8), ListHover = Brushed(Stuff.Ochre, 10), WallHover = Brushed(Stuff.Wood, 6);

    public const int Strokes = 5;

    private static StyleBox[] Brushed(Stuff paint, int tone) =>
        [.. Enumerable.Range(1, Strokes).Select(k => (StyleBox)new PaintedBox((w, h, _) => Inks.Wash(w, h, paint, tone, (uint)k)))];

    /// <summary>Waagerechter Strich mit der Feder, etwa unter der Überschrift einer Seite.</summary>
    public static readonly StyleBox PenLine = new PaintedBox(Inks.Line, looks: 6);

    // ---------------- Schild ----------------

    /// <summary>Das Brett, auf das man schreibt.</summary>
    public static StyleBox SignBoard(int margin) => new PaintedBox(Inks.Board, margin, Inks.BoardOver);

    /// <summary>Eine Zeile darauf: eingebrannte Schrift auf einem angerissenen Strich; die, in der man schreibt, ist mit Ocker unterstrichen.</summary>
    public static void WriteOnSign(LineEdit line, int size)
    {
        line.AddThemeStyleboxOverride("normal", SignLine(false));
        line.AddThemeStyleboxOverride("focus", SignLine(true));
        line.AddThemeFontOverride("font", UiFont.Heading);
        line.AddThemeFontSizeOverride("font_size", size);
        foreach (string color in (string[])["font_color", "font_selected_color"]) line.AddThemeColorOverride(color, Burnt);
        line.AddThemeColorOverride("font_outline_color", new Color("6b4a2a", 0.4f));
        line.AddThemeConstantOverride("outline_size", 6);
        line.AddThemeColorOverride("caret_color", new Color("7a2c12"));
        line.AddThemeConstantOverride("caret_width", 2);
        line.AddThemeColorOverride("selection_color", new Color("b0793a", 0.6f));
    }

    /// <summary>Farbe der Schrift auf dem Schild; null: eingebrannt.</summary>
    public static void SignInk(LineEdit line, Color? ink)
    {
        foreach (string color in (string[])["font_color", "font_selected_color"]) line.AddThemeColorOverride(color, ink ?? Burnt);
        line.AddThemeColorOverride("font_outline_color", ink is { } c ? new Color(c.R * 0.35f, c.G * 0.35f, c.B * 0.35f, 0.55f) : new Color("6b4a2a", 0.4f));
    }

    private static StyleBox SignLine(bool chosen) => new PaintedBox((w, h, seed) => Inks.Rule(w, h, chosen, seed), looks: 4).Inset(6, 4, 6);
}
