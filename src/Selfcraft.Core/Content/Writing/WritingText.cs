using System.Globalization;
using System.Text;

namespace Selfcraft.Core.Content;

/// <summary>
/// Was Spieler schreiben, ist fremde Eingabe: Titel, Seiten und Wegweiser werden hier geprüft und gekürzt, auf dem Server und (damit niemand beim
/// Tippen etwas verliert) auch beim Schreiben. Weg kommen Steuer- und unsichtbare Zeichen (dazu die, die die Schreibrichtung umdrehen), halbe Zeichen und
/// private Zeichen, gestapelte Akzente und, in Titeln und Schildern, jeder Zeilenumbruch: Ein Text darf keine weitere Zeile der Anzeige vortäuschen.
/// </summary>
public static class WritingText
{
    /// <summary>Wie in Vintage Story: Titel bis 80 Zeichen, ein Buch bis 80 000; ein Wegweiser-Brett bis 24.</summary>
    public const int TitleMax = 80, SignMax = 24, NameMax = 32;

    /// <summary>Eine Seite: höchstens so viele Zeichen und Zeilen, wie in Vintage Story 20 (das Spiel zählt dabei auch umbrochene).</summary>
    public const int PageRunes = 1200, PageLines = 20;

    /// <summary>Seiten je Buch und je Pergament (Vintage Story: 90 und 2).</summary>
    public const int BookPages = 90, ParchmentPages = 2;

    /// <summary>Ein ganzes Buch: Zeichen und Bytes (es muss als eine Nachricht über das Netz).</summary>
    public const int BookRunes = 80_000, BookBytes = 120_000;

    private const int Marks = 2;

    /// <summary>So viele Akzente in Folge werden vor dem Zusammensetzen überhaupt gelesen.</summary>
    private const int MarksRead = 8;

    /// <summary>Eine Zeile: Titel, Name oder Brett. Mehrere Leerzeichen werden eines, Umbrüche ebenso.</summary>
    public static string Line(string? text, int max)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var into = new StringBuilder();
        int count = 0, marks = 0;
        foreach (var rune in Normalized(text, max * 4 + 256).EnumerateRunes())
        {
            if (Forbidden(rune)) continue;
            if (IsMark(rune))
            {
                if (into.Length == 0 || into[^1] == ' ' || ++marks > Marks) continue;
                into.Append(rune.ToString());
                continue;
            }
            marks = 0;
            bool space = Rune.IsWhiteSpace(rune) || Rune.IsControl(rune);
            if (space && (into.Length == 0 || into[^1] == ' ')) continue;
            if (count == max) break;
            into.Append(space ? " " : rune.ToString());
            count++;
        }
        return into.ToString().TrimEnd();
    }

    /// <summary>Eine Seite: Umbrüche bleiben, höchstens <see cref="PageLines"/> Zeilen und <see cref="PageRunes"/> Zeichen.</summary>
    public static string Page(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var into = new StringBuilder();
        int count = 0, lines = 1, marks = 0;
        bool carriage = false;
        foreach (var rune in Normalized(text, PageRunes * 4).EnumerateRunes())
        {
            int v = rune.Value;
            bool afterReturn = carriage;
            carriage = v == '\r';
            if (v == '\n' && afterReturn) continue; // „\r\n“ ist ein Umbruch
            if (v is '\n' or '\r' or 0x0B or 0x0C or 0x85 or 0x2028 or 0x2029)
            {
                if (lines == PageLines || count == PageRunes) break;
                while (into.Length > 0 && into[^1] == ' ') { into.Length--; count--; }
                into.Append('\n');
                lines++;
                count++;
                marks = 0;
                continue;
            }
            if (Forbidden(rune)) continue;
            if (IsMark(rune))
            {
                if (into.Length == 0 || into[^1] is ' ' or '\n' || ++marks > Marks) continue;
                into.Append(rune.ToString());
                continue;
            }
            marks = 0;
            bool space = Rune.IsWhiteSpace(rune) || Rune.IsControl(rune);
            if (count == PageRunes) break;
            into.Append(space ? " " : rune.ToString());
            count++;
        }
        return into.ToString().TrimEnd();
    }

    /// <summary>
    /// Alle Seiten geprüft, leere am Ende weg, höchstens <paramref name="max"/> Seiten und <see cref="BookRunes"/> Zeichen bzw. <see cref="BookBytes"/> Bytes:
    /// Was darüber geht, fällt hinten weg.
    /// </summary>
    public static List<string> Pages(IEnumerable<string?>? pages, int max)
    {
        var into = new List<string>();
        if (pages is null) return into;
        int runes = 0, bytes = 0;
        foreach (string? raw in pages)
        {
            if (into.Count == max) break;
            string page = Page(raw);
            int r = Runes(page), b = Encoding.UTF8.GetByteCount(page);
            if (runes + r > BookRunes || bytes + b > BookBytes) break;
            runes += r;
            bytes += b;
            into.Add(page);
        }
        while (into.Count > 0 && into[^1].Length == 0) into.RemoveAt(into.Count - 1);
        return into;
    }

    public static int Runes(string text)
    {
        int n = 0;
        foreach (var _ in text.EnumerateRunes()) n++;
        return n;
    }

    /// <summary>
    /// Zusammengesetzte Zeichen (aus a und Trema wird ä), damit die Grenze für Akzente echte Umlaute nicht trifft. Halbe Zeichen vorher weg. Gelesen werden
    /// höchstens <paramref name="most"/> Zeichen und von Akzenten in Folge nur wenige: Das Zusammensetzen ordnet sie um, was bei langen Reihen quadratisch
    /// lange dauert (120 000 davon hielten den Server acht Sekunden an).
    /// </summary>
    private static string Normalized(string text, int most)
    {
        var whole = new StringBuilder(System.Math.Min(text.Length, most));
        int read = 0, marks = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (++read > most) break;
            if (rune == Rune.ReplacementChar) continue;
            if (!IsMark(rune)) marks = 0;
            else if (++marks > MarksRead) continue;
            whole.Append(rune.ToString());
        }
        try { return whole.ToString().Normalize(NormalizationForm.FormC); }
        catch (ArgumentException) { return whole.ToString(); }
    }

    private static bool IsMark(Rune rune) => Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
        or UnicodeCategory.SpacingCombiningMark;

    /// <summary>Unsichtbar und darum gefährlich: Format (Richtung umdrehen, Nullbreite), halbe und private Zeichen, Nicht-Zeichen, Steuerzeichen, die kein Zwischenraum sind.</summary>
    private static bool Forbidden(Rune rune)
    {
        int v = rune.Value;
        if (v is 0xFEFF or (>= 0xFDD0 and <= 0xFDEF) || (v & 0xFFFE) == 0xFFFE) return true;
        var category = Rune.GetUnicodeCategory(rune);
        if (category is UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.Surrogate) return true;
        return category == UnicodeCategory.Control && !Rune.IsWhiteSpace(rune);
    }
}
