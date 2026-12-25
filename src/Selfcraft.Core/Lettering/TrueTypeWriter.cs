using System.Buffers.Binary;
using System.Text;

namespace Selfcraft.Core.Lettering;

/// <summary>Ein fertiges Zeichen für die Schriftdatei: Umrisse, Breite und zu welchem Buchstaben es gehört (0: keinem); <paramref name="Again"/>: dessen zweite Form.</summary>
public sealed record FontGlyph(char Char, IReadOnlyList<OutlineNode[]> Outlines, double Advance, bool Again = false);

/// <summary>Schreibt eine TrueType-Schrift: nur die Tabellen, die eine Schrift braucht, alles in Tausendsteln der Schriftgröße angegeben.</summary>
public static class TrueTypeWriter
{
    /// <summary>Einheiten je Schriftgröße in der Datei; doppelt so fein wie die Maße der Buchstaben.</summary>
    public const int Em = 2000;
    private const double Scale = Em / 1000.0;

    /// <summary>Kleiner Schreiber für Zahlen in der Reihenfolge, die TrueType verlangt (höchstes Byte zuerst).</summary>
    private sealed class Bytes
    {
        private readonly MemoryStream _to = new();
        public int Length => (int)_to.Length;
        public Bytes Byte(int v) { _to.WriteByte((byte)v); return this; }
        public Bytes Short(params ReadOnlySpan<int> values) { foreach (int v in values) Byte(v >> 8).Byte(v); return this; }
        public Bytes Long(uint v) => Short((int)(v >> 16), (int)(v & 0xffff));
        public Bytes Raw(ReadOnlySpan<byte> v) { _to.Write(v); return this; }
        public byte[] Done() => _to.ToArray();
    }

    private static int Units(double v) => (int)System.Math.Round(v * Scale);

    /// <summary>Baut die ganze Datei. <paramref name="kerning"/>: Nummern zweier Zeichen und um wie viel das zweite näher rückt.</summary>
    public static byte[] Write(string family, string style, IReadOnlyList<FontGlyph> glyphs, IReadOnlyList<(int Left, int Right, double By)> kerning, double ascent, double descent, bool bold)
    {
        var glyf = new Bytes();
        Bytes loca = new(), hmtx = new();
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue, maxPoints = 0, maxContours = 0, widest = 0, minLeft = int.MaxValue, minRight = int.MaxValue;
        long advances = 0;
        foreach (var glyph in glyphs)
        {
            loca.Long((uint)glyf.Length);
            var outlines = glyph.Outlines.Select(o => o.Select(n => (X: Units(n.At.X), Y: Units(n.At.Y), n.Sharp)).ToArray()).ToArray();
            int advance = Units(glyph.Advance), left = 0;
            if (outlines.Length > 0)
            {
                int x0 = outlines.Min(o => o.Min(p => p.X)), y0 = outlines.Min(o => o.Min(p => p.Y)), x1 = outlines.Max(o => o.Max(p => p.X)), y1 = outlines.Max(o => o.Max(p => p.Y));
                Outline(glyf, outlines, x0, y0, x1, y1);
                left = x0;
                (minX, minY, maxX, maxY) = (System.Math.Min(minX, x0), System.Math.Min(minY, y0), System.Math.Max(maxX, x1), System.Math.Max(maxY, y1));
                (minLeft, minRight) = (System.Math.Min(minLeft, x0), System.Math.Min(minRight, advance - x1));
                maxPoints = System.Math.Max(maxPoints, outlines.Sum(o => o.Length));
                maxContours = System.Math.Max(maxContours, outlines.Length);
            }
            hmtx.Short(advance, left);
            widest = System.Math.Max(widest, advance);
            advances += advance;
        }
        loca.Long((uint)glyf.Length);

        int up = Units(ascent), down = Units(descent), average = (int)(advances / glyphs.Count);
        var chars = glyphs.Select((g, i) => (g.Char, Index: i)).Where(g => g.Char != 0 && !glyphs[g.Index].Again).OrderBy(g => g.Char).ToArray();
        var head = new Bytes().Long(0x00010000).Long(0x00010000).Long(0).Long(0x5F0F3CF5).Short(0b1011, Em).Long(0).Long(0).Long(0).Long(0)
            .Short(minX, minY, maxX, maxY, bold ? 1 : 0, 8, 2, 1, 0);
        var hhea = new Bytes().Long(0x00010000).Short(up, -down, 0, widest, minLeft, minRight, maxX, 1, 0, 0, 0, 0, 0, 0, 0, glyphs.Count);
        var maxp = new Bytes().Long(0x00010000).Short(glyphs.Count, maxPoints, maxContours, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0);
        var os2 = new Bytes().Short(4, average, bold ? 700 : 500, 5, 0, Em / 2, Em / 2, 0, Em / 8, Em / 2, Em / 2, 0, Em / 3, Em / 20, Em / 4, 0)
            .Raw(new byte[10]).Long(1).Long(0).Long(0).Long(0).Raw("SELF"u8).Short(bold ? 0x20 : 0x40, chars[0].Char, chars[^1].Char, up, -down, 0, up, down)
            .Long(1).Long(0).Short(Units(LetterShapes.Small * LetterCut.Size), Units(LetterShapes.Capital * LetterCut.Size), 0, ' ', 1);
        var post = new Bytes().Long(0x00030000).Long(0).Short(-Em / 10, Em / 20).Long(0).Long(0).Long(0).Long(0).Long(0);

        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["OS/2"] = os2.Done(), ["cmap"] = Map(chars), ["glyf"] = glyf.Done(), ["head"] = head.Done(), ["hhea"] = hhea.Done(), ["hmtx"] = hmtx.Done(),
            ["loca"] = loca.Done(), ["maxp"] = maxp.Done(), ["name"] = Names(family, style), ["post"] = post.Done(),
        };
        if (kerning.Count > 0) tables["kern"] = Kern(kerning);
        if (glyphs.Any(g => g.Again)) tables["GSUB"] = Swaps(glyphs);
        return Join(tables);
    }

    private static void Outline(Bytes to, (int X, int Y, bool Sharp)[][] outlines, int x0, int y0, int x1, int y1)
    {
        to.Short(outlines.Length, x0, y0, x1, y1);
        int end = -1;
        foreach (var o in outlines) to.Short(end += o.Length);
        to.Short(0);
        var points = outlines.SelectMany(o => o).ToArray();
        Bytes flags = new(), xs = new(), ys = new();
        int lastX = 0, lastY = 0;
        foreach (var (x, y, sharp) in points)
        {
            int flag = sharp ? 1 : 0;
            flag |= Delta(x - lastX, 0x02, 0x10, xs) | Delta(y - lastY, 0x04, 0x20, ys);
            flags.Byte(flag);
            (lastX, lastY) = (x, y);
        }
        to.Raw(flags.Done()).Raw(xs.Done()).Raw(ys.Done());
        while (to.Length % 4 != 0) to.Byte(0);
    }

    /// <summary>Schritt zum nächsten Punkt: gar nicht, ein Byte mit Vorzeichen in der Flagge oder zwei Bytes.</summary>
    private static int Delta(int by, int small, int same, Bytes to)
    {
        if (by == 0) return same;
        if (by is > -256 and < 256)
        {
            to.Byte(System.Math.Abs(by));
            return by > 0 ? small | same : small;
        }
        to.Short(by);
        return 0;
    }

    /// <summary>Welcher Buchstabe welches Zeichen ist (Format 4: Strecken aufeinanderfolgender Buchstaben).</summary>
    private static byte[] Map((char Char, int Index)[] chars)
    {
        var runs = new List<(int From, int To, int Index)>();
        foreach (var (c, index) in chars)
            if (runs.Count > 0 && runs[^1].To == c - 1 && runs[^1].Index + c - runs[^1].From == index) runs[^1] = runs[^1] with { To = c };
            else runs.Add((c, c, index));
        runs.Add((0xffff, 0xffff, 0));
        int fit = System.Numerics.BitOperations.Log2((uint)runs.Count), range = 2 << fit;
        var map = new Bytes().Short(0, 1, 3, 1).Long(12).Short(4, 16 + runs.Count * 8, 0, runs.Count * 2, range, fit, runs.Count * 2 - range);
        foreach (var run in runs) map.Short(run.To);
        map.Short(0);
        foreach (var run in runs) map.Short(run.From);
        foreach (var run in runs) map.Short(run.Index - run.From + (run.From == 0xffff ? 0x10000 : 0));
        foreach (var _ in runs) map.Short(0);
        return map.Done();
    }

    private static byte[] Kern(IReadOnlyList<(int Left, int Right, double By)> pairs)
    {
        int fit = System.Numerics.BitOperations.Log2((uint)pairs.Count), range = (1 << fit) * 6;
        var kern = new Bytes().Short(0, 1, 0, 14 + pairs.Count * 6, 1, pairs.Count, range, fit, pairs.Count * 6 - range);
        foreach (var (left, right, by) in pairs.OrderBy(p => p.Left).ThenBy(p => p.Right)) kern.Short(left, right, Units(by));
        return kern.Done();
    }

    /// <summary>
    /// Ersetzung nach Nachbarschaft („calt“, in Schriftmaschinen von selbst an): Stand derselbe Buchstabe zuletzt in seiner ersten Form und höchstens drei Stellen
    /// davor, kommt die zweite. So sieht kein Doppelbuchstabe wie gestempelt aus.
    /// </summary>
    private static byte[] Swaps(IReadOnlyList<FontGlyph> glyphs)
    {
        const int reach = 3;
        var first = glyphs.Select((g, i) => (g, i)).Where(p => p.i > 0 && !p.g.Again).ToDictionary(p => p.g.Char, p => p.i);
        var pairs = glyphs.Select((g, i) => (g, i)).Where(p => p.g.Again).Select(p => (From: first[p.g.Char], To: p.i)).OrderBy(p => p.From).ToArray();

        Bytes offsets = new Bytes().Short(6, 0, pairs.Length * reach), rules = new();
        int start = 6 + pairs.Length * reach * 2;
        foreach (var (from, to) in pairs)
            for (int far = 1; far <= reach; far++)
            {
                offsets.Short(start + rules.Length);
                // Format 3: Listen der Zeichen davor (vom nächsten zum fernsten), des Zeichens selbst, danach keine; dann Ersetzung Nummer 1 anwenden
                int own = 16 + far * 2, between = own + 6;
                rules.Short(3, far);
                for (int i = 1; i < far; i++) rules.Short(between);
                rules.Short(own, 1, own, 0, 1, 0, 1).Short(1, 1, from);
                // Dazwischen darf alles stehen, nur nicht schon die zweite Form
                if (far == 1) continue;
                bool last = to == glyphs.Count - 1;
                rules.Short(2, last ? 1 : 2, 1, to - 1, 0);
                if (!last) rules.Short(to + 1, glyphs.Count - 1, to - 1);
            }
        var chain = offsets.Raw(rules.Done()).Done();
        var swap = new Bytes().Short(1, 0, 1, 8).Short(2, 6 + pairs.Length * 2, pairs.Length);
        foreach (var pair in pairs) swap.Short(pair.To);
        swap.Short(1, pairs.Length);
        foreach (var pair in pairs) swap.Short(pair.From);

        const int scripts = 10, features = scripts + 26, lookups = features + 14;
        return new Bytes().Long(0x00010000).Short(scripts, features, lookups)
            .Short(2).Raw("DFLT"u8).Short(14).Raw("latn"u8).Short(14).Short(4, 0).Short(0, 0xffff, 1, 0)
            .Short(1).Raw("calt"u8).Short(8).Short(0, 1, 0)
            .Short(2, 6, 6 + chain.Length).Raw(chain).Raw(swap.Done()).Done();
    }

    private static byte[] Names(string family, string style)
    {
        var names = new (int Id, string Text)[] { (1, family), (2, style), (3, $"{family} {style}"), (4, $"{family} {style}"), (5, "Version 1.0"), (6, $"{family}-{style}") };
        Bytes list = new Bytes().Short(0, names.Length, 6 + names.Length * 12), texts = new();
        foreach (var (id, text) in names)
        {
            var utf = Encoding.BigEndianUnicode.GetBytes(text);
            list.Short(3, 1, 0x409, id, utf.Length, texts.Length);
            texts.Raw(utf);
        }
        return list.Raw(texts.Done()).Done();
    }

    private static byte[] Join(SortedDictionary<string, byte[]> tables)
    {
        int fit = System.Numerics.BitOperations.Log2((uint)tables.Count), range = (1 << fit) * 16;
        var file = new Bytes().Long(0x00010000).Short(tables.Count, range, fit, tables.Count * 16 - range);
        int at = 12 + tables.Count * 16, head = 0;
        foreach (var (tag, data) in tables)
        {
            if (tag == "head") head = at;
            file.Raw(Encoding.ASCII.GetBytes(tag)).Long(Sum(data)).Long((uint)at).Long((uint)data.Length);
            at += data.Length + 3 & ~3;
        }
        foreach (var data in tables.Values)
        {
            file.Raw(data);
            while (file.Length % 4 != 0) file.Byte(0);
        }
        var bytes = file.Done();
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(head + 8), unchecked(0xB1B0AFBAu - Sum(bytes)));
        return bytes;
    }

    /// <summary>Prüfsumme einer Tabelle: alle Viererblöcke zusammengezählt.</summary>
    public static uint Sum(ReadOnlySpan<byte> data)
    {
        uint sum = 0;
        for (int i = 0; i < data.Length; i++) unchecked { sum += (uint)data[i] << 24 - i % 4 * 8; }
        return sum;
    }
}
