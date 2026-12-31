using Selfcraft.Core.Client;

namespace Selfcraft.Core.Lettering;

/// <summary>
/// Die Knöpfe eines Gamepads als Zeichen der eigenen Schriften: So stehen sie in jedem Text, ohne dass jemand Bilder einsetzen muss. Sie liegen im privaten
/// Bereich von Unicode, erst alle wie auf einem Xbox-Gamepad, dann alle wie auf einem von PlayStation. Gezeichnet sind sie hier: volle Flächen, aus denen
/// Buchstaben und Zeichen ausgespart sind, damit sie auch klein in der Ecke eines Felds lesbar bleiben.
/// </summary>
public static class PadGlyphs
{
    private const int First = 0xE000, PerStyle = 32, Styles = 2;

    /// <summary>Halbe Größe eines Knopfs, Höhe seiner Mitte über der Grundlinie, Luft daneben.</summary>
    private const double R = 430, Mid = 355, Air = 45;

    /// <summary>Die Buchstaben auf den Knöpfen: ruhig und kräftig, für beide Schnitte dieselben.</summary>
    private static readonly LetterCut Plain = LetterCut.Text with { NibWidth = 142, NibDepth = 104, Uneven = 0, Rough = 0, Flare = 0 };

    private static readonly Lazy<FontGlyph[]> Drawn = new(DrawAll);

    public static char Char(PadButton button, bool playStation) => (char)(First + (playStation ? PerStyle : 0) + (int)button);

    public static bool Is(char c) => c is >= (char)First and < (char)(First + PerStyle * Styles);

    /// <summary>Alle Zeichen, aufsteigend.</summary>
    internal static IReadOnlyList<FontGlyph> All => Drawn.Value;

    private static FontGlyph[] DrawAll()
    {
        var all = new List<FontGlyph>();
        var field = new StrokeField();
        foreach (bool station in new[] { false, true })
            for (var button = PadButton.A; button <= PadButton.Cross; button++)
            {
                var ink = Draw(button, station, field);
                double left = ink.Min(o => o.Min(n => n.At.X)), right = ink.Max(o => o.Max(n => n.At.X));
                all.Add(new FontGlyph(Char(button, station), [.. ink.Select(o => Move(o, Air - left))], right - left + Air * 2));
            }
        return [.. all];
    }

    private static OutlineNode[] Move(OutlineNode[] outline, double x) => [.. outline.Select(n => n with { At = n.At with { X = n.At.X + x } })];

    private static List<OutlineNode[]> Draw(PadButton button, bool station, StrokeField field) => button switch
    {
        PadButton.A when station => [Disc(R), .. Holes(XCross())],
        PadButton.B when station => [Disc(R), Hole(Disc(255)), Disc(165)],
        PadButton.X when station => [Disc(R), Hole(Box(-215, -215, 215, 215)), Box(-130, -130, 130, 130)],
        PadButton.Y when station => [Disc(R), Hole(Tip(290)), Tip(135)],
        PadButton.A or PadButton.B or PadButton.X or PadButton.Y => [Disc(R), .. Holes(Word(button.ToString(), 500, 0, field))],
        PadButton.Up or PadButton.Down or PadButton.Left or PadButton.Right => Arrows(button),
        PadButton.Cross => [Plus(R, 150)],
        PadButton.LB or PadButton.RB => [Round(-480, -300, 480, 330, 210, 90), .. Holes(Word(station ? $"{button.ToString()[0]}1" : button.ToString(), 420, 0, field))],
        PadButton.LT or PadButton.RT => [Round(-440, -R, 440, R, 390, 70), .. Holes(Word(station ? $"{button.ToString()[0]}2" : button.ToString(), 420, -70, field))],
        PadButton.L3 or PadButton.R3 => [Disc(R + 40), Hole(Disc(R - 30)), Disc(R - 100), .. Holes(Word(button.ToString()[..1], 390, 0, field))],
        PadButton.LeftStick or PadButton.RightStick => [Disc(R + 40), Hole(Disc(R - 30)), .. Word(button == PadButton.LeftStick ? "L" : "R", 460, 0, field)],
        // View: zwei Blätter übereinander. Create: eine Taste mit Strahlen
        PadButton.View when !station => [Disc(R), Hole(Box(-235, -60, 105, 230)), Box(-160, 15, 30, 155), Hole(Box(-30, -230, 250, -110)), Hole(Box(155, -110, 250, 60))],
        PadButton.View => [Round(-120, -R, 120, 120, 115, 115), Poly((-45, 200), (-45, 440), (45, 440), (45, 200)), Poly((-150, 170), (-300, 350), (-230, 405), (-80, 225)), Poly((80, 225), (230, 405), (300, 350), (150, 170))],
        PadButton.Menu when !station => [Disc(R), Hole(Box(-225, 110, 225, 200)), Hole(Box(-225, -45, 225, 45)), Hole(Box(-225, -200, 225, -110))],
        PadButton.Menu => [Round(-120, -R, 120, 40, 115, 115), Box(-220, 110, 220, 190), Box(-220, 240, 220, 320), Box(-220, 370, 220, 450)],
        _ => throw new ArgumentOutOfRangeException(nameof(button)),
    };

    // ---------------- Formen, alle außen mit dem Uhrzeiger, die Mitte des Knopfs bei (0, 0) ----------------

    private static OutlineNode N(double x, double y, bool sharp = true) => new(new LetterPoint(x, y + Mid), sharp);

    private static OutlineNode[] Poly(params (double X, double Y)[] corners) => [.. corners.Select(c => N(c.X, c.Y))];

    private static OutlineNode[] Box(double x0, double y0, double x1, double y1) => Poly((x0, y0), (x0, y1), (x1, y1), (x1, y0));

    /// <summary>Ein Kreis aus Bögen: Die Ecken liegen außen, die Rundung berührt den Kreis dazwischen.</summary>
    private static OutlineNode[] Disc(double radius)
    {
        const int corners = 16;
        double far = radius / System.Math.Cos(System.Math.PI / corners);
        return [.. Enumerable.Range(0, corners).Select(i => -(i + 0.5) * 2 * System.Math.PI / corners).Select(a => N(System.Math.Cos(a) * far, System.Math.Sin(a) * far, false))];
    }

    /// <summary>Ein Rechteck mit runden Ecken, oben und unten verschieden rund.</summary>
    private static OutlineNode[] Round(double x0, double y0, double x1, double y1, double top, double bottom) =>
    [
        N(x0, y0 + bottom), N(x0, y1 - top), N(x0, y1, false), N(x0 + top, y1), N(x1 - top, y1), N(x1, y1, false), N(x1, y1 - top),
        N(x1, y0 + bottom), N(x1, y0, false), N(x1 - bottom, y0), N(x0 + bottom, y0), N(x0, y0, false),
    ];

    /// <summary>Gleichseitiges Dreieck, Spitze oben; <paramref name="size"/>: von der Mitte zu den Ecken.</summary>
    private static OutlineNode[] Tip(double size) => Poly((-size * 0.866, -size / 2 + 20), (0, size + 20), (size * 0.866, -size / 2 + 20));

    private static List<OutlineNode[]> XCross()
    {
        const double far = 215, half = 62; // half: wie weit eine Ecke des Balkens neben seiner Mittellinie liegt
        return [Poly((-far - half + 30, -far + 30), (-half, 0), (-far - half + 30, far - 30), (-far + 30, far + half - 30), (0, half), (far - 30, far + half - 30), (far + half - 30, far - 30),
            (half, 0), (far + half - 30, -far + 30), (far - 30, -far - half + 30), (0, -half), (-far + 30, -far - half + 30))];
    }

    /// <summary>Das Steuerkreuz: <paramref name="arm"/> ist die halbe Breite der Arme.</summary>
    private static OutlineNode[] Plus(double far, double arm) =>
        Poly((-far, -arm), (-far, arm), (-arm, arm), (-arm, far), (arm, far), (arm, arm), (far, arm), (far, -arm), (arm, -arm), (arm, -far), (-arm, -far), (-arm, -arm));

    /// <summary>Das Steuerkreuz hohl, nur der gemeinte Arm ist voll.</summary>
    private static List<OutlineNode[]> Arrows(PadButton button)
    {
        const double arm = 155, line = 72;
        double inner = arm - line, far = R - line;
        // Der hohle Teil für „oben“: alles innen ohne den oberen Arm; die anderen drei sind gedreht
        (double X, double Y)[] hollow = [(-far, -inner), (-far, inner), (far, inner), (far, -inner), (inner, -inner), (inner, -far), (-inner, -far), (-inner, -inner)];
        int turns = button switch { PadButton.Up => 0, PadButton.Right => 1, PadButton.Down => 2, _ => 3 };
        for (int t = 0; t < turns; t++) hollow = [.. hollow.Select(p => (p.Y, -p.X))]; // eine Vierteldrehung mit dem Uhrzeiger
        return [Plus(R, arm), Hole(Poly(hollow))];
    }

    /// <summary>Andersherum gezeichnet wird aus einer Fläche ein Loch und aus dem Auge eines Buchstabens wieder Farbe.</summary>
    private static OutlineNode[] Hole(OutlineNode[] outline) => [.. outline.Reverse()];

    private static IEnumerable<OutlineNode[]> Holes(List<OutlineNode[]> outlines) => outlines.Select(Hole);

    /// <summary>Ein oder zwei Buchstaben, <paramref name="height"/> hoch und um die Mitte des Knopfs gesetzt.</summary>
    private static List<OutlineNode[]> Word(string text, double height, double lift, StrokeField field)
    {
        const double gap = 70;
        var word = new List<OutlineNode[]>();
        double x = 0;
        foreach (char c in text)
        {
            var letter = LetterDrawing.Draw(LetterShapes.Find(c)!, Plain, field, false);
            double left = letter.Min(o => o.Min(n => n.At.X)), right = letter.Max(o => o.Max(n => n.At.X));
            double low = letter.Min(o => o.Min(n => n.At.Y)), scale = height / (letter.Max(o => o.Max(n => n.At.Y)) - low);
            if (text.Length == 1) scale = System.Math.Min(scale, height / (right - left));
            double at = x;
            word.AddRange(letter.Select(o => o.Select(n => n with { At = new LetterPoint(at + (n.At.X - left) * scale, (n.At.Y - low) * scale) }).ToArray()));
            x += (right - left) * scale + gap;
        }
        double width = x - gap, high = word.Max(o => o.Max(n => n.At.Y));
        return [.. word.Select(o => o.Select(n => n with { At = new LetterPoint(n.At.X - width / 2, n.At.Y - high / 2 + Mid + lift) }).ToArray())];
    }
}
