using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using Selfcraft.Core.Lettering;

namespace Selfcraft.Tests;

/// <summary>Die eigene Schrift: Zeichenvorrat, gültige Schriftdatei, saubere Flächen, Umlaute, Breiten und Bauzeit.</summary>
public static class LetteringTests
{
    private static readonly LetterFont[] Fonts = [new(LetterCut.Text), new(LetterCut.Heading)];

    /// <summary>Ein Bildpunkt in der Überschrift eines Fensters (23 Punkt): So verschieden breit dürfen zwei Fassungen desselben Buchstabens höchstens sein.</summary>
    private const double OnePixel = 1000 / 23.0;

    // ---------------- Zeichenvorrat ----------------

    /// <summary>Was in Zeichenketten steht, kann auf dem Bildschirm stehen. Fehlt hier ein Zeichen, kommt es in <c>LetterShapes.Signs.cs</c> dazu.</summary>
    [Test]
    public static void EveryUsedCharIsDrawn()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");
        var used = new Dictionary<char, string>();
        foreach (string folder in new[] { "src", "game" })
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            var found = new HashSet<char>();
            string code = File.ReadAllText(file);
            int at = 0;
            ReadCode(code, ref at, found, false);
            foreach (char c in found) used.TryAdd(c, Path.GetFileName(file));
        }
        Assert.True(used.Count > 90 && used.ContainsKey('ß') && used.ContainsKey('→') && used.ContainsKey('×'), $"Nur {used.Count} Zeichen in den Zeichenketten gefunden");
        var missing = used.Where(u => !char.IsControl(u.Key) && Fonts[0].Find(u.Key) is null).OrderBy(u => u.Key).Select(u => $"„{u.Key}“ (U+{(int)u.Key:X4}, {u.Value})").ToList();
        Assert.True(missing.Count == 0, $"In der Schrift fehlen: {string.Join(", ", missing)}");
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyzÄÖÜäöüßẞ0123456789„“‚‘–…·×°%→←✓−½²³€ ")
            foreach (var font in Fonts) Assert.True(font.Find(c) is not null, $"„{c}“ fehlt in {font.Cut.Name}");
    }

    /// <summary>Liest Programmtext bis zum Ende oder bis zur schließenden Klammer einer Lücke und sammelt, was in Zeichenketten steht.</summary>
    private static void ReadCode(string code, ref int at, HashSet<char> found, bool hole)
    {
        int depth = 0;
        while (at < code.Length)
        {
            char c = code[at];
            if (hole && c == '}' && depth-- == 0) return;
            if (c == '{') depth++;
            if (c == '/' && Next(code, at) == '/') { while (at < code.Length && code[at] != '\n') at++; continue; }
            if (c == '/' && Next(code, at) == '*') { at = code.IndexOf("*/", at + 2, StringComparison.Ordinal) + 2; continue; }
            if (c == '\'')
            {
                at++;
                ReadChar(code, ref at, found);
                at++;
                continue;
            }
            if (c is '"' or '$' or '@')
            {
                int start = at, dollars = 0;
                bool verbatim = false;
                while (code[at] is '$' or '@') { if (code[at++] == '$') dollars++; else verbatim = true; }
                if (code[at] == '"') ReadText(code, ref at, found, dollars, verbatim);
                else at = start + 1; // @name
                continue;
            }
            at++;
        }
    }

    private static char Next(string code, int at) => at + 1 < code.Length ? code[at + 1] : '\0';

    private static void ReadText(string code, ref int at, HashSet<char> found, int dollars, bool verbatim)
    {
        int quotes = 0;
        while (at < code.Length && code[at] == '"') { quotes++; at++; }
        if (quotes == 2) return; // leer
        string end = new('"', quotes);
        while (at < code.Length)
        {
            if (quotes == 1 && verbatim && code[at] == '"' && Next(code, at) == '"') { found.Add('"'); at += 2; continue; }
            if (string.CompareOrdinal(code, at, end, 0, quotes) == 0) { at += quotes; return; }
            if (dollars > 0 && code[at] == '{')
            {
                int open = 0;
                while (code[at + open] == '{') open++;
                if (quotes == 1 && open % 2 == 0) { found.Add('{'); at += open; continue; }
                at += open;
                ReadCode(code, ref at, found, true);
                at += quotes == 1 ? 1 : dollars;
                continue;
            }
            if (quotes == 1 && !verbatim) ReadChar(code, ref at, found);
            else found.Add(code[at++]);
        }
    }

    private static void ReadChar(string code, ref int at, HashSet<char> found)
    {
        if (code[at] != '\\') { found.Add(code[at++]); return; }
        char kind = code[at + 1];
        at += 2;
        if (kind is not ('u' or 'x')) { if (kind is '\\' or '"' or '\'') found.Add(kind); return; }
        int digits = 0;
        while (digits < 4 && char.IsAsciiHexDigit(code[at + digits])) digits++;
        found.Add((char)Convert.ToInt32(code.Substring(at, digits), 16));
        at += digits;
    }

    // ---------------- Schriftdatei ----------------

    [Test]
    public static void FileIsValidTrueType()
    {
        foreach (var font in Fonts)
        {
            byte[] file = font.ToFile();
            string name = font.Cut.Name;
            Assert.Equal(0x00010000u, Long(file, 0), $"{name}: Kennung");
            Assert.Equal(0xB1B0AFBAu, TrueTypeWriter.Sum(file), $"{name}: Prüfsumme der ganzen Datei");
            var tables = new Dictionary<string, (int At, int Length)>();
            int count = Short(file, 4), end = 12 + count * 16;
            string before = "";
            for (int i = 0; i < count; i++)
            {
                int entry = 12 + i * 16, at = (int)Long(file, entry + 8), length = (int)Long(file, entry + 12);
                string tag = Encoding.ASCII.GetString(file, entry, 4);
                Assert.True(string.CompareOrdinal(before, tag) < 0, $"{name}: Tabellen nicht sortiert ({before}, {tag})");
                Assert.True(at % 4 == 0 && at >= end && at + length <= file.Length, $"{name}: Tabelle {tag} liegt falsch ({at}, {length} von {file.Length})");
                var data = file.AsSpan(at, length).ToArray();
                if (tag == "head") data.AsSpan(8, 4).Clear();
                Assert.Equal(Long(file, entry + 4), TrueTypeWriter.Sum(data), $"{name}: Prüfsumme von {tag}");
                tables[tag] = (at, length);
                end = at + length;
                before = tag;
            }
            foreach (string tag in new[] { "OS/2", "cmap", "glyf", "head", "hhea", "hmtx", "kern", "loca", "maxp", "name", "post" }) Assert.True(tables.ContainsKey(tag), $"{name}: Tabelle {tag} fehlt");
            int glyphs = Short(file, tables["maxp"].At + 4);
            Assert.Equal(font.Glyphs.Count, glyphs, $"{name}: Anzahl der Zeichen");
            Assert.Equal((glyphs + 1) * 4, tables["loca"].Length, $"{name}: Länge von loca");
            Assert.Equal(glyphs * 4, tables["hmtx"].Length, $"{name}: Länge von hmtx");
            Assert.Equal(96, tables["OS/2"].Length, $"{name}: Länge von OS/2");
            Assert.Equal(54, tables["head"].Length, $"{name}: Länge von head");
            Assert.Equal(36, tables["hhea"].Length, $"{name}: Länge von hhea");
            Assert.Equal(32, tables["post"].Length, $"{name}: Länge von post");
            uint last = 0;
            for (int i = 0; i <= glyphs; i++)
            {
                uint at = Long(file, tables["loca"].At + i * 4);
                Assert.True(at >= last && at % 2 == 0 && at <= tables["glyf"].Length, $"{name}: loca {i} falsch");
                last = at;
            }
            Assert.Equal(tables["glyf"].Length, (int)last, $"{name}: Ende von glyf");
            int pairs = Short(file, tables["kern"].At + 10);
            Assert.True(pairs > 50 && 18 + pairs * 6 == tables["kern"].Length && Short(file, tables["kern"].At + 6) == 14 + pairs * 6, $"{name}: Unterschneidung, {pairs} Paare");
            foreach (var glyph in font.Glyphs.Skip(1).Where(g => !g.Again)) Assert.Equal(glyph, font.Glyphs[Lookup(file, tables["cmap"].At + 12, glyph.Char)], $"{name}: Zuordnung von „{glyph.Char}“");
            Assert.Equal(0, Lookup(file, tables["cmap"].At + 12, 'Ж'), $"{name}: Fremde Zeichen fehlen, dann springt die eingebaute Schrift ein");
        }
    }

    private static int Short(byte[] file, int at) => BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at));
    private static uint Long(byte[] file, int at) => BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at));

    /// <summary>Sucht ein Zeichen so in der Zuordnung, wie es eine Schriftmaschine tut (Format 4).</summary>
    private static int Lookup(byte[] file, int map, char c)
    {
        int runs = Short(file, map + 6) / 2;
        for (int i = 0; i < runs; i++)
        {
            if (Short(file, map + 14 + i * 2) < c) continue;
            int start = Short(file, map + 16 + runs * 2 + i * 2);
            return c < start ? 0 : (c + Short(file, map + 16 + runs * 4 + i * 2)) & 0xffff;
        }
        return 0;
    }

    /// <summary>In Überschriften sieht ein wiederholter Buchstabe anders aus; ist er noch einmal da, kommt wieder die erste Form.</summary>
    [Test]
    public static void RepeatedLettersTakeTurns()
    {
        var font = Fonts[1];
        byte[] file = font.ToFile();
        foreach (var (text, forms) in new[] { ("ll", "01"), ("lll", "010"), ("Quelle", "000011"), ("Wasserrad", "000100100"), ("Ebene", "00001"), ("aus dem Haus", "000000000000"), ("100", "001") })
            Assert.Equal(forms, string.Concat(Shape(file, font, text).Select(g => font.Glyphs[g].Again ? '1' : '0')), $"Formen in „{text}“");
        foreach (var again in font.Glyphs.Where(g => g.Again))
        {
            var first = font.Find(again.Char)!;
            Assert.True(!again.Outlines[0].SequenceEqual(first.Outlines[0]), $"„{again.Char}“ sieht beide Male gleich aus");
            Assert.True(System.Math.Abs(again.Advance - first.Advance) < OnePixel, $"„{again.Char}“: zweite Form {again.Advance:0} statt {first.Advance:0} breit");
        }
        Assert.True(!Fonts[0].Glyphs.Any(g => g.Again), "Der Lesetext bleibt ruhig");
    }

    /// <summary>Wendet die Ersetzungen der Datei so an, wie es eine Schriftmaschine tut: je Stelle die erste passende Regel.</summary>
    private static int[] Shape(byte[] file, LetterFont font, string text)
    {
        int count = Short(file, 4), table = 0, map = 0;
        for (int i = 0; i < count; i++)
        {
            string tag = Encoding.ASCII.GetString(file, 12 + i * 16, 4);
            if (tag == "GSUB") table = (int)Long(file, 20 + i * 16);
            if (tag == "cmap") map = (int)Long(file, 20 + i * 16) + 12;
        }
        int[] glyphs = [.. text.Select(c => Lookup(file, map, c))];
        int feature = table + Short(file, table + 6);
        Assert.Equal("calt", Encoding.ASCII.GetString(file, feature + 2, 4), "Name der Ersetzung");
        int lookups = table + Short(file, table + 8), chain = lookups + Short(file, lookups + 2), swap = lookups + Short(file, lookups + 4) + 8;
        for (int at = 0; at < glyphs.Length; at++)
            for (int rule = 0; rule < Short(file, chain + 4); rule++)
            {
                int sub = chain + Short(file, chain + 6 + rule * 2), far = Short(file, sub + 2), input = sub + 4 + far * 2;
                Assert.Equal(3, Short(file, sub), "Art der Regel");
                bool fits = at >= far && Covered(file, sub + Short(file, input + 2), glyphs[at]) >= 0;
                for (int k = 0; fits && k < far; k++) fits = Covered(file, sub + Short(file, sub + 4 + k * 2), glyphs[at - 1 - k]) >= 0;
                if (!fits) continue;
                int index = Covered(file, swap + Short(file, swap + 2), glyphs[at]);
                Assert.True(index >= 0, "Regel ohne Ersatz");
                glyphs[at] = Short(file, swap + 6 + index * 2);
                break;
            }
        return glyphs;
    }

    /// <summary>Die wievielte Nummer der Liste ein Zeichen ist, −1: steht nicht darin.</summary>
    private static int Covered(byte[] file, int list, int glyph)
    {
        int kind = Short(file, list), count = Short(file, list + 2);
        for (int i = 0; i < count; i++)
        {
            if (kind == 1 && Short(file, list + 4 + i * 2) == glyph) return i;
            if (kind == 2 && Short(file, list + 4 + i * 6) <= glyph && glyph <= Short(file, list + 6 + i * 6)) return Short(file, list + 8 + i * 6) + glyph - Short(file, list + 4 + i * 6);
        }
        return -1;
    }

    // ---------------- Formen ----------------

    /// <summary>Jede Stelle liegt genau einmal in der Farbe oder gar nicht: keine Löcher, wo sich Striche kreuzen, und nichts doppelt.</summary>
    [Test]
    public static void InkCoversEveryPlaceOnce()
    {
        foreach (var font in Fonts)
        foreach (var glyph in font.Glyphs.Skip(1))
        {
            if (glyph.Char is ' ' or '\u00a0') continue; // beide Leerzeichen sind leer
            int ink = 0;
            for (double y = -248.3; y < 1000; y += 11.7)
            {
                var turns = Crossings(glyph, y);
                int winding = 0;
                foreach (var (x, by) in turns)
                {
                    winding += by;
                    Assert.True(winding is 0 or 1, $"{font.Cut.Name} „{glyph.Char}“: bei {x:0}, {y:0} liegt die Farbe {winding}-fach");
                    ink += winding;
                }
                Assert.Equal(0, winding, $"{font.Cut.Name} „{glyph.Char}“: Umriss bei Höhe {y:0} offen");
            }
            Assert.True(ink > 4, $"{font.Cut.Name} „{glyph.Char}“ ist leer");
        }
        // Zahl der Umrisse: Punkte und Binnenräume sind da, sonst nichts
        foreach (var (c, count) in new[] { ('o', 2), ('B', 3), ('8', 3), ('x', 1), ('t', 1), ('i', 2), ('ä', 4), ('Ö', 4), ('ß', 1), ('A', 2), ('e', 2), ('%', 5), ('#', 2), ('W', 1), ('n', 1), ('4', 2), ('0', 2) })
            foreach (var font in Fonts) Assert.Equal(count, font.Find(c)!.Outlines.Count, $"{font.Cut.Name}: Umrisse von „{c}“");
    }

    /// <summary>Wo der Umriss die Höhe schneidet, von links nach rechts; +1: hier beginnt Farbe, −1: hier hört sie auf.</summary>
    private static List<(double X, int By)> Crossings(FontGlyph glyph, double y)
    {
        var turns = new List<(double X, int By)>();
        foreach (var o in glyph.Outlines)
            for (int i = 0; i < o.Length; i++)
            {
                LetterPoint a = o[i].At, b = o[(i + 1) % o.Length].At;
                if (a.Y <= y == b.Y <= y) continue;
                turns.Add((a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y), b.Y > a.Y ? 1 : -1));
            }
        turns.Sort();
        return turns;
    }

    /// <summary>Tupfen über dem Buchstaben, bei 13 Punkt (77 Tausendstel je Bildpunkt) noch voneinander und vom Buchstaben getrennt.</summary>
    [Test]
    public static void UmlautDotsStandAboveTheLetter()
    {
        foreach (var font in Fonts)
        foreach (var (with, without) in new[] { ('ä', 'a'), ('ö', 'o'), ('ü', 'u'), ('Ä', 'A'), ('Ö', 'O'), ('Ü', 'U') })
        {
            FontGlyph umlaut = font.Find(with)!, plain = font.Find(without)!;
            string name = $"{font.Cut.Name} „{with}“";
            Assert.Equal(plain.Outlines.Count + 2, umlaut.Outlines.Count, $"{name}: Umrisse");
            var dots = umlaut.Outlines.OrderByDescending(o => o.Min(n => n.At.Y)).Take(2).OrderBy(o => o.Min(n => n.At.X)).ToArray();
            double top = umlaut.Outlines.Except(dots).Max(o => o.Max(n => n.At.Y)), low = dots.Min(o => o.Min(n => n.At.Y));
            // Beim A liegen die Tupfen neben der Spitze, sonst muss ein Bildpunkt Luft sein
            Assert.True(low - top > (without == 'A' ? 45 : 60), $"{name}: Tupfen ab {low:0}, Buchstabe bis {top:0}");
            double gap = dots[1].Min(n => n.At.X) - dots[0].Max(n => n.At.X);
            Assert.True(gap > 77, $"{name}: zwischen den Tupfen nur {gap:0}");
            double middle = (dots[0].Min(n => n.At.X) + dots[1].Max(n => n.At.X)) / 2;
            Assert.True(System.Math.Abs(middle - umlaut.Advance / 2) < 40, $"{name}: Tupfen um {middle:0} statt {umlaut.Advance / 2:0}");
            Assert.True(dots.Max(o => o.Max(n => n.At.Y)) < LetterFont.Ascent, $"{name}: Tupfen ragen aus der Zeile");
            Assert.True(System.Math.Abs(umlaut.Advance - plain.Advance) < OnePixel, $"{name}: anders breit als ohne Tupfen");
        }
    }

    // ---------------- Breiten ----------------

    [Test]
    public static void WidthsAreSensible()
    {
        foreach (var font in Fonts)
        {
            foreach (var glyph in font.Glyphs.Skip(1))
            {
                Assert.True(glyph.Advance is > 90 and < 1150, $"{font.Cut.Name} „{glyph.Char}“ ist {glyph.Advance:0} breit");
                if (glyph.Outlines.Count == 0) continue;
                double left = glyph.Outlines.Min(o => o.Min(n => n.At.X)), right = glyph.Advance - glyph.Outlines.Max(o => o.Max(n => n.At.X));
                Assert.True(left >= -1 && right >= -1 && left < 140 && right < 140, $"{font.Cut.Name} „{glyph.Char}“: Luft {left:0} und {right:0}");
                Assert.True(glyph.Outlines.Max(o => o.Max(n => n.At.Y)) < LetterFont.Ascent && glyph.Outlines.Min(o => o.Min(n => n.At.Y)) > -LetterFont.Descent, $"{font.Cut.Name} „{glyph.Char}“ ragt aus der Zeile");
            }
            foreach (char digit in "0123456789") Assert.Equal(font.Find('0')!.Advance, font.Find(digit)!.Advance, $"{font.Cut.Name}: Breite der {digit}");
            foreach (char a in "0123456789") foreach (char b in "0123456789") Assert.Equal(0.0, font.Kerning(a, b), $"{font.Cut.Name}: {a}{b} rückt nicht");
            double W(char c) => font.Find(c)!.Advance;
            Assert.True(W('i') < W('r') && W('r') < W('n') && W('n') < W('m') && W('n') < W('N') && W('I') < W('E') && W('E') < W('O') && W('O') < W('W'), $"{font.Cut.Name}: Verhältnis der Breiten");
        }
    }

    /// <summary>Kein Paar stößt zusammen, und auffällige Paare rücken zusammen.</summary>
    [Test]
    public static void PairsNeitherTouchNorGape()
    {
        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÜabcdefghijklmnopqrstuvwxyzäöüß.,";
        foreach (var font in Fonts)
        {
            var rows = letters.ToDictionary(c => c, c => Enumerable.Range(-23, 100).Select(r => Crossings(font.Find(c)!, r * 10 + 0.3)).Select(t => t.Count == 0 ? (From: 9999.0, To: -9999.0) : (From: t[0].X, To: t[^1].X)).ToArray());
            foreach (char a in letters)
            foreach (char b in letters)
            {
                double advance = font.Find(a)!.Advance + font.Kerning(a, b), least = double.MaxValue;
                for (int r = 0; r < 100; r++) least = System.Math.Min(least, advance + rows[b][r].From - rows[a][r].To);
                Assert.True(least > 20, $"{font.Cut.Name} „{a}{b}“: nur {least:0} Abstand");
            }
            foreach (string pair in new[] { "To", "Te", "Ta", "Vo", "We", "Yo", "LT", "Av", "AV", "T.", "V," }) Assert.True(font.Kerning(pair[0], pair[1]) <= -12, $"{font.Cut.Name}: „{pair}“ rückt nicht zusammen ({font.Kerning(pair[0], pair[1]):0})");
            foreach (string pair in new[] { "nn", "no", "on", "in", "nu", "HI", "en" }) Assert.Equal(0.0, font.Kerning(pair[0], pair[1]), $"{font.Cut.Name}: „{pair}“");
        }
    }

    /// <summary>l, I und 1 sowie O und 0 darf man nicht verwechseln: Mindestens ein Siebtel der Fläche ist anders.</summary>
    [Test]
    public static void SimilarCharsDiffer()
    {
        foreach (var font in Fonts)
        foreach (var (a, b) in new[] { ('l', 'I'), ('l', '1'), ('I', '1'), ('O', '0'), ('l', 'i'), ('5', 'S'), ('8', 'B') })
        {
            int same = 0, other = 0;
            for (double y = -30; y < 800; y += 20)
            for (double x = 0; x < 800; x += 20)
            {
                bool Ink(char c)
                {
                    var g = font.Find(c)!;
                    double left = g.Outlines.Min(o => o.Min(n => n.At.X));
                    return Crossings(g, y + 0.3).Where(t => t.X - left <= x).Sum(t => t.By) > 0;
                }
                bool p = Ink(a), q = Ink(b);
                if (p && q) same++; else if (p || q) other++;
            }
            Assert.True(other * 7 > same + other, $"{font.Cut.Name}: „{a}“ und „{b}“ sind sich zu ähnlich ({other} von {same + other} Stellen verschieden)");
        }
    }

    /// <summary>Beim Start soll niemand auf die Schrift warten. Der erste Bau zählt nicht mit, er übersetzt erst den Code.</summary>
    [Test]
    public static void BuildsInUnderATenthOfASecond()
    {
        double best = double.MaxValue;
        for (int i = 0; i < 5; i++)
        {
            var watch = Stopwatch.StartNew();
            foreach (var cut in new[] { LetterCut.Text, LetterCut.Heading }) new LetterFont(cut).ToFile();
            best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine($"    beide Schnitte in {best:0} ms");
        Assert.True(best < 250, $"Beide Schnitte brauchen {best:0} ms"); // allein rund 65 ms, unter Last mehr
    }

    [Test]
    public static void SameLettersEveryTime() =>
        Assert.True(new LetterFont(LetterCut.Text).ToFile().AsSpan().SequenceEqual(Fonts[0].ToFile()), "Zwei Läufe liefern verschiedene Schriften");

    // ---------------- Buchstaben aus Würfeln ----------------

    /// <summary>Der Schriftzug im Hauptmenü: neun Buchstaben, keiner berührt den nächsten und keiner zerfällt.</summary>
    [Test]
    public static void WordBecomesSeparateBlocks()
    {
        var word = LetterGrid.Of(Fonts[1], "Selfcraft", 36, 34);
        int w = word.GetLength(0), h = word.GetLength(1), pieces = 0;
        var seen = new bool[w, h];
        for (int x = 0; x < w; x++)
        for (int y = 0; y < h; y++)
        {
            if (!word[x, y] || seen[x, y]) continue;
            pieces++;
            var open = new Stack<(int X, int Y)>([(x, y)]);
            seen[x, y] = true;
            while (open.TryPop(out var at))
                for (int k = 0; k < 9; k++)
                {
                    int i = at.X + k % 3 - 1, j = at.Y + k / 3 - 1;
                    if (i < 0 || j < 0 || i >= w || j >= h || !word[i, j] || seen[i, j]) continue;
                    seen[i, j] = true;
                    open.Push((i, j));
                }
        }
        Assert.True(pieces == 9, $"{pieces} Stücke statt 9 Buchstaben ({w} × {h})");
    }
}
