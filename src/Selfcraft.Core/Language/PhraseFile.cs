using System.Reflection;
using System.Text;

namespace Selfcraft.Core.Language;

/// <summary>Ein Text und seine Übersetzung; ohne Übersetzung ist <paramref name="English"/> null.</summary>
public sealed record Phrase(string Area, string German, string? English, string Note = "");

/// <summary>
/// Liest und schreibt die Textdateien: Kommentar mit <c>#</c>, deutscher Text am Zeilenanfang, englischer darunter mit einem Tabulator eingerückt. <c>=</c> heißt: genauso.
/// </summary>
public static class PhraseFile
{
    /// <summary>Dateien ohne Übersetzungen: Wörter, die auch mitten im Satz groß bleiben, und Einheiten.</summary>
    public const string Proper = "eigennamen", Units = "einheiten";

    /// <summary>Kleine Wörter, die trotz allem kein Text sind (Kennungen).</summary>
    public const string Ignored = "keine_texte";

    /// <summary>Von Hand geschrieben: Wörter mit einer zweiten Bedeutung (<c>Visier [Waffe]</c>) und Vorlagen, die so nirgends im Quelltext stehen.</summary>
    public const string Extra = "von_hand";

    public static IEnumerable<Phrase> Read(string area, TextReader reader)
    {
        string? german = null;
        string note = "";
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#')) { if (german is not null) { yield return new(area, german, null, note); german = null; note = ""; } note = line[1..].Trim(); continue; }
            if (line.StartsWith('\t'))
            {
                if (german is null) throw new FormatException($"{area}: „{line.Trim()}“ steht unter keinem deutschen Text");
                yield return new(area, german, line[1..] is var said && said == "=" ? german : said, note);
                (german, note) = (null, "");
                continue;
            }
            if (german is not null) { yield return new(area, german, null, note); note = ""; }
            german = line.Length == 0 ? null : line;
        }
        if (german is not null) yield return new(area, german, null, note);
    }

    /// <summary>Die eingebauten Dateien einer Sprache.</summary>
    public static IEnumerable<Phrase> Embedded(string language)
    {
        var assembly = Assembly.GetExecutingAssembly();
        string start = $"Language.{language}.";
        foreach (string name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(start, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!, Encoding.UTF8);
            foreach (var phrase in Read(name[start.Length..^4], reader)) yield return phrase;
        }
    }
}
