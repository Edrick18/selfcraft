using System.Globalization;

namespace Selfcraft.Core.Lettering;

/// <summary>Womit ein Strich endet: Abdruck der Feder, waagerecht oder senkrecht abgeschnitten.</summary>
internal enum StrokeEnd : byte { Pen, Level, Upright }

/// <summary>Ein Punkt des Skeletts im Rahmen des Buchstabens. <paramref name="Curve"/>: die beiden Punkte davor biegen den Weg hierher.</summary>
internal readonly record struct ShapeNode(LetterPoint At, LetterPoint Bend1, LetterPoint Bend2, bool Curve);

/// <summary>Ein Zug der Feder. Ein Tupfen hat nur einen Punkt und die Größe <paramref name="Dot"/>; mit <paramref name="Solid"/> sind die Punkte Ecken einer vollen Fläche.</summary>
internal sealed record ShapeStroke(ShapeNode[] Nodes, StrokeEnd Start, StrokeEnd End, double Dot, double Weight, bool Solid = false);

/// <summary>Wo ein Zeichen oben und unten anstößt; dort liegt die Kante der Farbe, nicht die Mitte des Strichs.</summary>
internal enum LetterZone : byte { Small, Tall, Capital, Digit, Sign }

/// <summary><paramref name="Air"/>: Luft neben einem Satzzeichen, gemessen an der neben einem Stamm.</summary>
internal sealed record LetterShape(char Char, LetterZone Zone, double Width, ShapeStroke[] Strokes, double Air = 1);

/// <summary>
/// Das Skelett aller Zeichen. Jedes ist mit wenigen Zügen beschrieben, Maße in Tausendsteln der Schriftgröße, x von 0 bis zur Breite, y ab der Grundlinie:
/// <c>M x y</c> ansetzen, <c>L x y</c> gerade, <c>C a b c d x y</c> Bogen mit zwei Biegepunkten, <c>H x y</c> Viertelbogen, der waagerecht losläuft,
/// <c>V x y</c> einer, der senkrecht losläuft, <c>D x y s</c> Tupfen der Größe s, <c>T x y x y x y</c> volles Dreieck, <c>W f</c> Strichstärke der folgenden Züge.
/// <c>_</c> nach einem Punkt schneidet das Strichende waagerecht ab, <c>|</c> senkrecht; sonst endet der Strich mit dem Abdruck der Feder.
/// </summary>
public static partial class LetterShapes
{
    /// <summary>Höhe der kleinen Buchstaben ohne Oberlänge, der Oberlängen, der Großbuchstaben, der Ziffern und Tiefe der Unterlängen.</summary>
    public const double Small = 540, Tall = 750, Capital = 700, Digit = 680, Deep = -225;

    /// <summary>Wölbung der Viertelbögen: 0,55 wäre ein Kreis, mehr macht sie etwas voller.</summary>
    private const double Bow = 0.57;

    // Erst beim ersten Gebrauch: Die Tabellen stehen in anderen Dateien und müssen vorher gefüllt sein
    private static readonly Lazy<Dictionary<char, LetterShape>> Shapes = new(Read);

    /// <summary>Alle Zeichen, die gezeichnet sind.</summary>
    public static IEnumerable<char> Chars => Shapes.Value.Keys.Order();

    internal static LetterShape? Find(char c) => Shapes.Value.GetValueOrDefault(c);

    private static Dictionary<char, LetterShape> Read()
    {
        var shapes = new Dictionary<char, LetterShape>();
        foreach (var (table, zone) in new[] { (SmallLetters, LetterZone.Small), (TallLetters, LetterZone.Tall), (Capitals, LetterZone.Capital), (Digits, LetterZone.Digit) })
        foreach (var (c, width, path) in table)
            shapes.Add(c, new LetterShape(c, zone, width, ReadPath(path)));
        foreach (var (c, air, path) in Signs) shapes.Add(c, new LetterShape(c, LetterZone.Sign, air, ReadPath(path), air));
        // Umlaute: derselbe Buchstabe mit zwei Tupfen darüber
        foreach (var (c, from, middle) in Umlauts)
        {
            var plain = shapes[from];
            double y = (plain.Zone == LetterZone.Capital ? Capital : Small) + DotLift;
            shapes.Add(c, plain with { Char = c, Strokes = [.. plain.Strokes, .. ReadPath(FormattableString.Invariant($"D {middle - DotGap} {y} {DotSize} D {middle + DotGap} {y + 4} {DotSize}"))] });
        }
        return shapes;
    }

    private static ShapeStroke[] ReadPath(string path)
    {
        var strokes = new List<ShapeStroke>();
        var nodes = new List<ShapeNode>();
        StrokeEnd start = StrokeEnd.Pen, end = StrokeEnd.Pen;
        double weight = 1;
        var words = path.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int at = 0;
        double Number() => double.Parse(words[at++], CultureInfo.InvariantCulture);
        LetterPoint Point() => new(Number(), Number());
        void Finish()
        {
            if (nodes.Count > 0) strokes.Add(new ShapeStroke([.. nodes], start, end, 0, weight));
            nodes.Clear();
            start = end = StrokeEnd.Pen;
        }
        while (at < words.Length)
        {
            string word = words[at++];
            var last = nodes.Count > 0 ? nodes[^1].At : default;
            switch (word)
            {
                case "M": Finish(); nodes.Add(new(Point(), default, default, false)); break;
                case "L": nodes.Add(new(Point(), default, default, false)); break;
                case "C":
                    LetterPoint one = Point(), two = Point();
                    nodes.Add(new(Point(), one, two, true));
                    break;
                case "H":
                    var h = Point();
                    nodes.Add(new(h, new(last.X + (h.X - last.X) * Bow, last.Y), new(h.X, h.Y - (h.Y - last.Y) * Bow), true));
                    break;
                case "V":
                    var v = Point();
                    nodes.Add(new(v, new(last.X, last.Y + (v.Y - last.Y) * Bow), new(v.X - (v.X - last.X) * Bow, v.Y), true));
                    break;
                case "D":
                    Finish();
                    strokes.Add(new ShapeStroke([new(Point(), default, default, false)], StrokeEnd.Pen, StrokeEnd.Pen, Number(), weight));
                    break;
                case "T":
                    Finish();
                    strokes.Add(new ShapeStroke([.. Enumerable.Range(0, 3).Select(_ => new ShapeNode(Point(), default, default, false))], StrokeEnd.Pen, StrokeEnd.Pen, 0, weight, true));
                    break;
                case "W": Finish(); weight = Number(); break;
                case "_" or "|":
                    var cut = word == "_" ? StrokeEnd.Level : StrokeEnd.Upright;
                    if (nodes.Count == 1) start = cut; else end = cut;
                    break;
                default: throw new FormatException($"Unbekannter Zug „{word}“ in „{path}“");
            }
        }
        Finish();
        return [.. strokes];
    }
}
