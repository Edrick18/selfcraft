using System.Text.RegularExpressions;

namespace Selfcraft.Core.Language;

/// <summary>
/// Alle Wörter, die in den Übersetzungen vorkommen. Ein englischer Text entsteht nur aus ihnen: Steht ein anderes darin, ist etwas deutsch geblieben oder falsch zusammengesetzt
/// („Blowerk raft“ aus „Gebläse“, „k“ und „raft“). Nur zum Prüfen, für die Tests und den Probelauf.
/// </summary>
public sealed partial class Vocabulary
{
    /// <summary>Häufige deutsche Wörter, die es im Englischen nicht gibt; sie fallen auch auf, wenn sie in einer Übersetzung stehen („die“, „was“, „hat“ sind auch englische Wörter).</summary>
    private static readonly HashSet<string> German = new(StringComparer.OrdinalIgnoreCase)
    {
        "der", "das", "dem", "und", "oder", "mit", "ohne", "aus", "auf", "für", "von", "vom", "zum", "zur", "bei", "nach", "über", "unter", "zwischen", "ein", "eine", "einen", "einem", "einer", "eines",
        "kein", "keine", "keinen", "ist", "sind", "wird", "werden", "wurde", "haben", "kann", "muss", "noch", "nicht", "nichts", "nur", "auch", "schon", "sehr", "mehr", "wenn", "dann", "durch",
        "jede", "jeder", "jedes", "dir", "dich", "sich", "du", "ihr", "es", "sie", "wir", "zu", "ab", "bis", "je", "Stück", "Holz", "Stein", "Erde", "Wasser", "Feuer", "Eisen", "Kupfer", "Stahl", "Blech",
    };

    private readonly HashSet<string> _words = new(StringComparer.OrdinalIgnoreCase);

    public Vocabulary(IEnumerable<Phrase> phrases)
    {
        foreach (var p in phrases)
            if (p.Area is PhraseFile.Proper or PhraseFile.Units) Add(p.German);
            else if (p.Area != PhraseFile.Ignored && p.English is { } english) Add(Holes().Replace(english, m => m.Value.Contains('?') ? m.Value[m.Value.IndexOf('?')..] : " ")); // „{0?day|days}“ bringt zwei Wörter mit

        void Add(string text)
        {
            foreach (Match m in Words().Matches(text)) _words.Add(m.Value);
        }
    }

    /// <summary>Was an diesem englischen Text nicht englisch ist. Namen von Spielern und Welten zählen mit; die muss kennen, wer fragt.</summary>
    public IEnumerable<string> Strange(string english) =>
        Words().Matches(english).Select(m => m.Value).Where(w => w.Length > 1 && (!_words.Contains(w) || German.Contains(w) || w.AsSpan().ContainsAny("äöüßÄÖÜ"))).Distinct();

    [GeneratedRegex(@"\p{L}+(?:['’]\p{L}+)?")]
    private static partial Regex Words();

    [GeneratedRegex(@"\{\d+[^}]*\}")]
    private static partial Regex Holes();
}
