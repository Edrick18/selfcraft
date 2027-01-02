using System.Collections.Concurrent;
using System.Text;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Language;

/// <summary>
/// Übersetzt fertige deutsche Texte. Die Paare stehen in <c>Language/en/*.txt</c>: der deutsche Text am Zeilenanfang, darunter eingerückt der englische. Eingesetzte Werte sind
/// Lücken: Aus „Mindestens {0} (Stufe {1})“ und „At least {0} (tier {1})“ wird „Mindestens Kupferspitzhacke (Stufe 2)“ erkannt, zerlegt, jede Lücke für sich übersetzt und englisch
/// zusammengesetzt. Deshalb muss keine Stelle, die einen Text baut, davon wissen.
/// <para>
/// Lücken im englischen Text: <c>{0}</c> übersetzt, mitten im Satz klein; <c>{0!}</c> bleibt, wie es ist (Namen von Spielern und Welten); <c>{0?day|days}</c> Einzahl oder Mehrzahl
/// nach der Zahl in Lücke 0; <c>{0:a}</c> mit „a“ oder „an“ davor; <c>{0@Waffe}</c> in diesem Sinn. Jeder Text wird einmal zerlegt und dann gemerkt.
/// </para>
/// </summary>
public sealed class Phrasebook
{
    private const int MaxKept = 10_000; // zweimal: die neuen und die davor

    /// <summary>So viele verschiedene Stücke eines Textes werden höchstens angesehen; was dann nicht aufgegangen ist, bleibt deutsch.</summary>
    private const int MaxPieces = 3000;

    /// <summary>So viele Buchstaben muss eine Vorlage selbst haben, damit sie auch gilt, wenn eine Lücke unübersetzt bleibt.</summary>
    private const int Telling = 6;

    /// <summary>Mit so vielen Buchstaben ist eine Vorlage auch bei mehreren Sätzen sicher gemeint; „{0} ist {1}.“ passt dort fast immer und kostet nur Zeit.</summary>
    private const int Sure = 12;

    private static readonly Lazy<Phrasebook> _english = new(() => new Phrasebook(PhraseFile.Embedded("en")));

    public static Phrasebook English => _english.Value;

    private readonly Dictionary<string, string> _exact = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Text, string Sense), string> _senses = [];
    private readonly HashSet<string> _sensible = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Pattern>> _byStart = new(StringComparer.Ordinal), _byEnd = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Pattern>> _inside = new(StringComparer.Ordinal); // nach dem Anfang des längsten festen Stücks
    private readonly List<Pattern> _short = []; // „{0} °C“: zu kurz für ein Verzeichnis
    private readonly Dictionary<string, List<Pattern>> _small = new(StringComparer.Ordinal); // „wartet: {0}“: beginnt klein; nach dem groß geschriebenen Anfang, die längste zuerst
    private readonly HashSet<string> _proper = new(StringComparer.Ordinal), _units = new(StringComparer.Ordinal);
    private volatile ConcurrentDictionary<(string Text, string Sense), (string Text, bool Whole)> _kept = new(), _older = new();

    private readonly List<string> _faults = [];

    /// <summary>Übersetzungen, deren Lücken nicht zum deutschen Text passen; sie gelten nicht.</summary>
    public IReadOnlyList<string> Faults => _faults;

    public Phrasebook(IEnumerable<Phrase> phrases)
    {
        var parts = new List<(string Area, string German, string English)>();
        foreach (var p in phrases)
        {
            if (p.Area == PhraseFile.Proper) { _proper.Add(p.German); continue; }
            if (p.Area == PhraseFile.Units) { _units.Add(p.German); continue; }
            if (p.English is not { } english) continue;
            if (p.Area == PhraseFile.Extra && p.German[^1] == ']' && p.German.LastIndexOf(" [", StringComparison.Ordinal) is > 0 and var open)
            {
                string sense = p.German[(open + 2)..^1];
                _senses.TryAdd((p.German[..open], sense), english);
                _sensible.Add(sense);
                continue;
            }
            if (!p.German.Contains('{')) _exact.TryAdd(p.German, english);
            // Nachgeschlagen wird ohne Leerzeichen am Rand: „ mit {0}“ hängt eine Stelle hinten an
            string german = p.German.Trim().Replace("\\n", "\n");
            english = (german.Length < p.German.Length ? english.Trim() : english).Replace("\\n", "\n");
            if (german.Length == 0 || english.Length == 0) continue;
            Take(p.Area, german, english);
            // Steht vorn oder hinten ein ganzer Satz als Lücke, gilt der übrige Satz auch für sich
            const string before = "{0} ";
            if (german.Length > before.Length && german.StartsWith(before, StringComparison.Ordinal) && english.StartsWith(before, StringComparison.Ordinal) && english.Length > before.Length
                && (german[^1] == '.' || german.Length > 40) && char.IsUpper(german[before.Length]) && char.IsUpper(english[before.Length])) parts.Add((p.Area, german[before.Length..], english[before.Length..]));
            int end = german.LastIndexOf(". {", StringComparison.Ordinal);
            if (end > 0 && german.IndexOf('}', end) == german.Length - 1 && english.EndsWith(german[end..], StringComparison.Ordinal))
                parts.Add((p.Area, german[..(end + 1)], english[..^(german.Length - end - 1)]));
        }
        foreach (var (area, german, english) in parts) Take(area, german, english);
        foreach (var list in _small.Values) list.Sort((a, b) => b.Letters != a.Letters ? b.Letters.CompareTo(a.Letters) : string.CompareOrdinal(a.German, b.German));

        void Take(string area, string german, string english)
        {
            if (!german.Contains('{')) { _exact.TryAdd(german, english); return; }
            Pattern pattern;
            try { pattern = new Pattern(german, english); }
            catch (FormatException e) { _faults.Add($"{area}: {e.Message}"); return; } // ein Schreibfehler in einer Übersetzung hält das Spiel nicht auf, ein Test findet ihn
            if (pattern.Letters == 0) return;
            string first = pattern.Texts[0], last = pattern.Texts[^1];
            if (first.Length >= KeyLength) Put(_byStart, first[..KeyLength], pattern);
            else if (last.Length >= KeyLength) Put(_byEnd, last[^KeyLength..], pattern);
            else if (pattern.Longest.Length >= KeyLength) Put(_inside, pattern.Longest[..KeyLength], pattern);
            else _short.Add(pattern);
            if (char.IsLower(german[0]) && pattern.Letters > 3 && first.Length >= KeyLength) Put(_small, char.ToUpperInvariant(first[0]) + first[1..KeyLength], pattern); // „die {0}“ und „ab {0}“ stehen nur mitten im Satz
        }
    }

    private const int KeyLength = 3;

    private static void Put(Dictionary<string, List<Pattern>> table, string key, Pattern pattern)
    {
        if (!table.TryGetValue(key, out var list)) table[key] = list = [];
        list.Add(pattern);
    }

    public int Count => _exact.Count + _short.Count + _byStart.Values.Concat(_byEnd.Values).Concat(_inside.Values).Sum(l => l.Count);

    /// <summary>Der englische Text; was sich nicht übersetzen lässt, bleibt deutsch.</summary>
    public string Say(string german) => Kept(german).Text;

    /// <summary>Ein Wort mit mehreren Bedeutungen, <paramref name="sense"/> sagt, welche: „Visier“ ist am Helm etwas anderes als an der Waffe (<c>Visier [Waffe]</c> in <c>von_hand.txt</c>).</summary>
    public string Say(string german, string sense) => Kept(german, sense).Text;

    /// <summary>Ist alles daran übersetzt?</summary>
    public bool Knows(string german, string sense = "") => Kept(german, sense).Whole;

    /// <summary>Für Tests: alle Wege, auf denen der Text ganz aufgeht, jeweils der deutsche Text aus den Dateien und was dabei herauskommt. Gezeigt wird das erste.</summary>
    public IReadOnlyList<(string German, string English)> Ways(string text)
    {
        text = text[Amount(text)..];
        var look = new Search(this, "");
        var ways = new List<(string, string)>();
        if (Exact(text, "") is { } exact) ways.Add((text, exact));
        foreach (var p in Matching(text))
            if ((!text.Contains('|') || p.German.Contains('|')) && look.With(p, text) is { } said) ways.Add((p.German, said)); // Spalten einer Tabelle gehen jede für sich
        return ways;
    }

    /// <summary>Für Tests: so viele Stücke werden angesehen, bis der Text aufgeht.</summary>
    public int Effort(string text)
    {
        var look = new Search(this, "", fresh: true);
        look.Partly(text);
        return look.Seen;
    }

    /// <summary>Was seit dem Start gezeigt oder gesucht wurde und noch nicht ganz übersetzt ist.</summary>
    public IEnumerable<string> Open => _kept.Concat(_older).Where(k => !k.Value.Whole).Select(k => k.Key.Text).Distinct();

    /// <summary>Für den Probelauf: wonach seither gefragt wurde und was dabei herauskam.</summary>
    public IEnumerable<(string German, string English)> Asked => _kept.Concat(_older).Select(k => (k.Key.Text, k.Value.Text)).Distinct();

    private (string Text, bool Whole) Kept(string text, string sense = "")
    {
        if (sense.Length > 0 && !_sensible.Contains(sense)) sense = "";
        var key = (text, sense);
        if (_kept.TryGetValue(key, out var kept)) return kept;
        if (!_older.TryGetValue(key, out var found))
        {
            var look = new Search(this, sense);
            found = look.Whole(text) is { } said ? (said, true) : (look.Partly(text), false);
        }
        if (_kept.Count >= MaxKept) (_older, _kept) = (_kept, new()); // was noch gebraucht wird, zieht beim nächsten Nachschlagen um
        _kept[key] = found;
        if (found.Whole && found.Text.Length > 0 && !_exact.ContainsKey(found.Text)) _kept.TryAdd((found.Text, ""), found); // schon Englisches bleibt
        return found;
    }

    /// <summary>Trennt, was nur aneinandergereiht ist.</summary>
    private static readonly string[] Loose = [". ", "; ", ": ", ", ", " – ", " × ", " + ", " / ", " und ", " oder "];

    /// <summary>Der Pfeil an einem Knopf, der eine Auswahl öffnet, gehört nicht zum Text.</summary>
    private const string Fold = " ▾";

    /// <summary>Hier darf ein Stück auch deutsch bleiben.</summary>
    private static readonly string[] Firm = [". ", "; ", ": ", ", ", " × "];

    /// <summary>Das Zerlegen eines Textes. Über verschiedene Vorlagen kommt man oft auf dasselbe Stück, deshalb merkt es sich alle; jedes ist kürzer als das, aus dem es stammt.</summary>
    private sealed class Search(Phrasebook book, string sense, bool fresh = false)
    {
        private readonly Dictionary<string, string?> _whole = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _partly = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string?> _speech = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Pattern>> _matching = new(StringComparer.Ordinal);

        public int Seen => _whole.Count;

        private List<Pattern> Matching(string text) => _matching.TryGetValue(text, out var known) ? known : _matching[text] = book.Matching(text);

        /// <summary>Der ganze Text auf Englisch, oder null, wenn etwas daran unbekannt ist.</summary>
        public string? Whole(string text)
        {
            if (text.Length == 0) return text;
            if (_whole.TryGetValue(text, out var known)) return known;
            if (_whole.Count >= MaxPieces) return null;
            return _whole[text] = !fresh && book._kept.TryGetValue((text, sense), out var kept) ? kept.Whole ? kept.Text : null : Find(text);
        }

        public string? With(Pattern p, string text) => Fill(p, text, Need.One) ?? Fill(p, text, Need.Known);

        private string? Alone(Pattern p, string text) => Fill(p, text, Need.One) ?? Fill(p, text, Need.Sentence);

        private string? Find(string text)
        {
            if (Lines(text, "\n")) return Row(text, "\n");
            if (Lines(text, "|")) return Row(text, "|"); // Tabelle
            if (book.Plain(text)) return Numbers(text);
            if (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])) return Whole(text.Trim()) is { } inner ? Padded(text, inner) : null;
            if (text.Contains(" · ")) return Row(text, " · ");
            if (book.Exact(text, sense) is { } exact) return exact;
            if (text.EndsWith(Fold, StringComparison.Ordinal)) return Whole(text[..^Fold.Length]) is { } head ? head + Fold : null;
            if (Amount(text) is > 0 and var number && Whole(text[number..]) is { } thing) return text[..number] + thing;
            var patterns = Matching(text);
            if (Sentences(text))
            {
                foreach (var p in patterns)
                    if (p.Letters >= Sure && Alone(p, text) is { } filled) return filled;
                if (Speech(text[^1] == '.' ? text[..^1] : text) is { } speech) return text[^1] == '.' ? speech + "." : speech;
            }
            foreach (var p in patterns)
                if (Fill(p, text, Need.One) is { } filled) return filled;
            if (text.Contains(", ") && text.Contains(" × ") && Row(text, ", ") is { } list) return list; // „Schüssel, 2 × Gussform (Barren)“: Die Klammer gehört nur zum letzten Stück
            if (Tail(text) is var (before, inside) && Whole(inside) is { } added && Whole(before) is { } name) return $"{name}({book.Lower(added)})";
            if (book.Compound(text, sense, this) is { } compound) return compound;
            if (book.Chain(text, this) is { } chain) return chain;
            if (book.Counted(text, this) is { } counted) return counted;
            foreach (string between in Loose)
                if (text.Contains(between) && Row(text, between) is { } row) return row;
            foreach (var p in patterns)
                if (Fill(p, text, Need.Known) is { } filled) return filled;
            if ((Opening(text, Need.One) ?? Opening(text, Need.Known)) is { } opened) return opened;
            // Den Punkt hängt die Stelle oft erst hinter die ganze Aufzählung: „Schaf, Generation 2, 0/10 Portionen.“
            return text is [.., not '.' and not ' ', '.'] && !text.Contains(". ") && Whole(text[..^1]) is { } bare ? bare + "." : null;
        }

        /// <summary>
        /// Am Zeilenanfang steht groß, was in den Dateien klein beginnt: „Wartet: Möhre fehlt in den Vorräten“ zu „wartet: {0}“. Für Texte ohne
        /// Lücke macht das <see cref="Cased"/>. Kurze wie „noch {0} %“ nehmen nur ein einzelnes Stück, sonst probierte mancher lange Satz seinen ganzen Rest durch.
        /// </summary>
        private string? Opening(string text, Need need)
        {
            if (text.Length < KeyLength || !book._small.TryGetValue(text[..KeyLength], out var patterns) || need != Need.One && text.Contains(". ")) return null;
            string small = char.ToLowerInvariant(text[0]) + text[1..];
            foreach (var p in patterns)
                if (p.MayFit(small) && (need == Need.One || p.Letters >= Telling) && Fill(p, small, need) is { Length: > 0 } filled) return char.ToUpperInvariant(filled[0]) + filled[1..];
            return null;
        }

        /// <summary>So viel übersetzen, wie sicher ist.</summary>
        public string Partly(string text)
        {
            if (Whole(text) is { } whole) return whole;
            if (_partly.TryGetValue(text, out var done)) return done;
            return _partly[text] = Pieces(text);
        }

        private string Pieces(string text)
        {
            if (text.Contains('\n')) return Row(text, "\n", partly: true)!;
            if (text.Contains('|')) return Row(text, "|", partly: true)!;
            if (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])) return Padded(text, Partly(text.Trim()));
            if (text.Contains(" · ")) return Row(text, " · ", partly: true)!;
            foreach (var p in Matching(text))
                if (p.Letters >= Telling && Fill(p, text, Need.Nothing) is { } filled) return filled;
            if (Opening(text, Need.Nothing) is { } opened) return opened;
            if (Tail(text) is var (before, inside) && $"{Partly(before)}({Partly(inside)})" is var tail && tail != text) return tail;
            foreach (string between in Firm)
                if (text.Contains(between) && Row(text, between, partly: true) is { } row && row != text) return row;
            return text;
        }

        /// <summary>Zeilen oder Spalten, jede für sich; es sei denn, gerade dieser Umbruch steht in den Dateien.</summary>
        private bool Lines(string text, string between) =>
            text.Contains(between) && book.Exact(text, sense) is null && !Matching(text).Exists(p => p.German.Contains(between) && (between != "|" || p.German.Count(c => c == '|') <= text.Count(c => c == '|')));

        private static string Padded(string text, string inner)
        {
            int from = text.Length - text.TrimStart().Length, to = text.TrimEnd().Length;
            return text[..from] + inner + text[to..];
        }

        /// <summary>Mehrere ganze Sätze: Jeder steht meist für sich in den Dateien. Bei „1. Mai“ und „z. B. Ton“ trennt der Punkt nichts.</summary>
        private static bool Sentences(string text)
        {
            for (int at = text.IndexOf(". ", StringComparison.Ordinal); at > 0; at = text.IndexOf(". ", at + 1, StringComparison.Ordinal))
                if (at > 2 && at + 2 < text.Length && !char.IsLower(text[at + 2]) && (text.Length > 40 || !char.IsAsciiDigit(text[at - 1]))) return true;
            return false;
        }

        /// <summary>Satz für Satz, der Punkt am Ende gehört nicht dazu. Oft stehen zwei oder drei Sätze zusammen in den Dateien, die kommen zuerst: Sie sind schnell gefunden.</summary>
        private string? Speech(string text)
        {
            if (_speech.TryGetValue(text, out var known)) return known;
            return _speech[text] = Stored(text) ?? Cut();

            string? Cut()
            {
                int first = text.IndexOf(". ", StringComparison.Ordinal);
                if (first < 0) return Whole(text);
                for (int to = text.LastIndexOf(". ", StringComparison.Ordinal); to > first; to = text.LastIndexOf(". ", to - 1, StringComparison.Ordinal))
                    if (Stored(text[..to]) is { } many && Speech(text[(to + 2)..]) is { } after) return $"{many}. {after}";
                return (Stored(text[..first]) ?? Whole(text[..first])) is { } one && Speech(text[(first + 2)..]) is { } rest ? $"{one}. {rest}" : null;
            }
        }

        /// <summary>Steht so, wie es ist, in den Dateien, mit oder ohne Punkt am Ende.</summary>
        private string? Stored(string text)
        {
            if (book.Exact(text, sense) is { } exact) return exact;
            string closed = text + ".";
            if (book.Exact(closed, sense) is [.., '.'] dotted) return dotted[..^1];
            foreach (var p in Matching(closed))
                if (p.German[^1] == '.' && Alone(p, closed) is [.., '.'] filled) return filled[..^1];
            if (text.Contains(". "))
                foreach (var p in Matching(text))
                    if (p.German.Contains(". ") && Alone(p, text) is { } filled) return filled;
            return null;
        }

        private string? Row(string text, string between, bool partly = false)
        {
            var said = new StringBuilder();
            string with = between switch { " und " => " and ", " oder " => " or ", _ => between };
            int from = 0;
            while (true)
            {
                int to = Next(text, between, from);
                if (from == 0 && to < 0) return null; // alles steht in Klammern
                if (from > 0 && to > 0 && between == ": " && Whole(text[from..]) is not null) to = -1; // „Topf B: Dafür braucht es zweierlei: …“ steht hinter dem Namen als ein Satz in den Dateien
                string part = to < 0 ? text[from..] : text[from..to];
                string? whole = Whole(part);
                if (whole is null && to > 0 && between == ", " && Next(text, between, to + between.Length) is var far && (from > 0 || far > 0) && Whole(far < 0 ? text[from..] : text[from..far]) is { } both)
                    (whole, to) = (both, far); // „2 × Fachwerk, rot verputzt, Eimer“: Auch ein Name kann ein Komma haben
                if (whole is null && !partly) return null;
                string piece = whole ?? Partly(part);
                if (between == "|" && whole is not null) piece = book.Upper(piece); // Spalten einer Tabelle beginnen im Englischen groß
                book.Add(said, piece, whole is not null);
                if (to < 0) return said.ToString();
                said.Append(with);
                from = to + between.Length;
            }
        }

        /// <summary>Wo als Nächstes getrennt wird. Ein Komma in einer Klammer trennt nichts: „Lauf einlegen (Hammer: Doppellauf, Gewehrschaft), Lauf bohren (Löffelbohrer)“ sind zwei Schritte.</summary>
        private static int Next(string text, string between, int from)
        {
            int at = text.IndexOf(between, from, StringComparison.Ordinal);
            if (!Array.Exists(Loose, l => l == between)) return at; // Zeilen, Spalten und „ · “ immer
            for (int i = from, deep = 0; at >= 0; i++)
            {
                if (i == at)
                {
                    if (deep <= 0) return at;
                    at = text.IndexOf(between, at + 1, StringComparison.Ordinal);
                }
                deep += text[i] switch { '(' => 1, ')' => -1, _ => 0 };
            }
            return -1;
        }

        /// <summary>„Name (Zusatz)“: beides für sich.</summary>
        private static (string Before, string Inside)? Tail(string text)
        {
            if (text[^1] != ')') return null;
            int open = text.Length - 1;
            for (int deep = 0; open >= 0; open--)
                if (text[open] == ')') deep++;
                else if (text[open] == '(' && --deep == 0) break;
            return open < 0 ? null : (text[..open], text[(open + 1)..^1]);
        }

        private string? Fill(Pattern p, string text, Need need)
        {
            var parts = new (string German, string Text, bool Known)[p.Holes.Length];
            return p.Cut(text, Take) ? book.Build(p, parts) : null;

            Fit Take(int hole, string value)
            {
                if (p.Balanced && !Pattern.IsBalanced(value)) return Fit.No; // sonst risse „{0} Einheiten {1}“ eine Klammer auseinander
                if (p.IsRaw(hole))
                {
                    if (hole == 0 && p.Texts[0].Length == 0 && value.Contains(' ')) return Fit.Never; // vorn steht der Name eines Spielers, sonst nähme „{0} ist {1}.“ auch „Topf B: Der Topf ist leer.“
                    parts[hole] = (value, value, true);
                    return Fit.Yes;
                }
                if (need == Need.One && p.Moves && hole == p.Holes.Length - 1 && Tail(value) is not null) return Fit.No; // „Helm aus Bronze (156/156)“: Die Klammer gehört hinter den Helm
                if (need == Need.One && Array.Exists(Loose, value.Contains) || need == Need.Sentence && value.IndexOf(". ", StringComparison.Ordinal) is var stop and >= 0 && stop < value.Length - 2) return Fit.Never;
                if (need == Need.Sentence && value is [.., '.'] && hole < p.Holes.Length - 1 && p.Texts[hole + 1].StartsWith(' ')) return Fit.No; // „… hinterlässt {1} {2}.“: ein Satzende gehört nicht zwischen zwei Lücken
                string? whole = p.SenseOf(hole) is { } other && other != sense ? book.Kept(value, other) is { Whole: true } meant ? meant.Text : null : Whole(value);
                if (whole is null && need != Need.Nothing) return Fit.No;
                parts[hole] = (value, whole ?? Partly(value), whole is not null);
                return Fit.Yes;
            }
        }
    }

    // ---------------- Ganze Texte ----------------

    /// <summary>So viele Zeichen lang ist „2 × “ vor einem einzelnen Namen.</summary>
    private static int Amount(string text)
    {
        int end = 0;
        while (end < text.Length && char.IsAsciiDigit(text[end])) end++;
        if (end == 0 || string.CompareOrdinal(text, end, " × ", 0, 3) != 0 || end + 3 == text.Length) return 0;
        return Array.Exists(Loose, text[(end + 3)..].Contains) ? 0 : end + 3;
    }

    private string? Exact(string text, string sense)
    {
        if (Cased(text, sense) is { } said) return said;
        // Punkt, Doppelpunkt und Ausrufezeichen hängen manche Stellen erst an
        return text.Length > 1 && text[^1] is '.' or ':' or '!' or '…' or '?' && Cased(text[..^1].TrimEnd(), sense) is { } bare
            ? bare + (text[^2] == ' ' ? " " : "") + text[^1] : null;
    }

    private string? Cased(string text, string sense)
    {
        if (sense.Length > 0 && _senses.TryGetValue((text, sense), out var meant)) return meant;
        if (_exact.TryGetValue(text, out var said)) return said;
        if (!char.IsLetter(text[0])) return null;
        // Dasselbe Wort am Satzanfang groß oder mitten im Satz klein
        bool upper = char.IsUpper(text[0]);
        return _exact.TryGetValue((upper ? char.ToLowerInvariant(text[0]) : char.ToUpperInvariant(text[0])) + text[1..], out var other)
            ? upper ? char.ToUpperInvariant(other[0]) + other[1..] : Lower(other) : null;
    }

    /// <summary>Zusammengesetzte Namen wie „Kupfer“ + „spitzhacke“ und „Bronze“ + „-Rabenschnabel“: Das hintere Wort steht klein oder mit Strich in den Dateien, der Anfang ist selbst ein Text.</summary>
    private string? Compound(string text, string sense, Search look)
    {
        if (text.Length < 5 || text.Contains(' ') || !char.IsUpper(text[0])) return null;
        for (int at = 2; at <= text.Length - 3; at++) // das längste hintere Wort zuerst
            if ((char.IsLower(text[at]) || text[at] == '-') && _exact.TryGetValue(text[at..], out var tail) && look.Whole(text[..at]) is { } head) return $"{head} {Lower(tail.TrimStart('-', ' '))}";
        return null;
    }

    /// <summary>Eigenschaften vor einem Namen: „Kurzer schwerer Revolverlauf“, „Stück Obstkuchen“. Das vordere Wort steht mit Leerzeichen dahinter oder klein und gebeugt in den Dateien.</summary>
    private string? Chain(string text, Search look)
    {
        int at = text.IndexOf(' ');
        if (at < 4 || at > 20 || at + 3 > text.Length || !char.IsUpper(text[text.LastIndexOf(' ') + 1])) return null; // am Ende steht ein Name
        string first = text[..at], small = char.ToLowerInvariant(text[0]) + first[1..];
        if (!_exact.TryGetValue(first + " ", out var said) && !(first[^1] is 'e' or 'r' or 's' or 'n' && _exact.TryGetValue(small, out said))) return null;
        if (look.Whole(text[(at + 1)..]) is not { } rest) return null;
        said = said.TrimEnd();
        return (char.IsUpper(text[0]) ? char.ToUpperInvariant(said[0]) + said[1..] : Lower(said)) + " " + Lower(rest);
    }

    private static readonly Lazy<HashSet<string>> _things = new(() => [.. ItemRegistry.All.Select(d => d.Name)]);

    /// <summary>Englische Wörter für Gegenstände, von denen man mehrere zählt: „40 hematite chunks“, aber „2 leather“. Im Deutschen steht dafür immer der Name, „40 Hämatitbrocken“.</summary>
    private static readonly HashSet<string> Countable =
    [
        "chunk", "lump", "crystal", "ingot", "bloom", "rod", "tube", "profile", "plate", "sheet", "brick", "firebrick", "plank", "board", "log", "stone", "bone", "hide", "feather", "egg",
        "fillet", "pie", "cake", "bullet", "ball", "cartridge", "arrow", "workpiece",
    ];

    /// <summary>Ein Name mit einer Zahl davor oder dahinter: „2 Leder“, „Kalium +28“, „Schaden 7,5“.</summary>
    private string? Counted(string text, Search look)
    {
        if (!text.AsSpan().ContainsAnyInRange('0', '9') || text.Contains(": ")) return null;
        string[] words = text.Split(' ');
        int from = 0, to = words.Length;
        while (from < to && (from > 0 || Number(words[0])) && words[from].Any(char.IsLetterOrDigit) && Plain(words[from])) from++; // „2,5 l“
        while (to > from && Plain(words[to - 1])) to--;
        if (!words[to..].Any(Number)) to = words.Length;
        if (from == to || from == 0 && to == words.Length || from > 0 && words[from..to].Any(w => w[^1] == ',') || look.Whole(string.Join(' ', words[from..to])) is not { } name) return null;
        if (from == 1 && to == words.Length && words[0] != "1" && words[0].All(char.IsAsciiDigit) && _things.Value.Contains(string.Join(' ', words[1..]))) return $"{words[0]} {Many(Lower(name))}";
        return Numbers(string.Join(' ', [.. words[..from], from > 0 ? Lower(name) : name, .. words[to..]]));

        static bool Number(string word) => word.AsSpan().ContainsAnyInRange('0', '9');
        static string Many(string one) => one.StartsWith("loaf ", StringComparison.Ordinal) ? "loaves" + one[4..] : Countable.Contains(one[(one.LastIndexOf(' ') + 1)..]) ? one + "s" : one;
    }

    // ---------------- Vorlagen mit Lücken ----------------

    private List<Pattern> Matching(string text)
    {
        var found = new List<Pattern>();
        if (text.Length >= KeyLength)
        {
            if (_byStart.TryGetValue(text[..KeyLength], out var start)) Take(start);
            if (_byEnd.TryGetValue(text[^KeyLength..], out var end)) Take(end);
        }
        var inside = _inside.GetAlternateLookup<ReadOnlySpan<char>>();
        for (int i = 0; i + KeyLength <= text.Length; i++) // ab dem Anfang: Die Lücke davor darf leer sein
            if (inside.TryGetValue(text.AsSpan(i, KeyLength), out var middle))
                foreach (var p in middle)
                    if (p.MayFit(text) && !found.Contains(p)) found.Add(p);
        Take(_short);
        found.Sort((a, b) => b.Letters != a.Letters ? b.Letters.CompareTo(a.Letters) : a.Holes.Length != b.Holes.Length ? a.Holes.Length.CompareTo(b.Holes.Length) : string.CompareOrdinal(a.German, b.German));
        return found;

        void Take(List<Pattern> list)
        {
            foreach (var p in list)
                if (p.MayFit(text)) found.Add(p);
        }
    }

    /// <summary>
    /// Was die Werte in den Lücken erfüllen müssen: Mit <see cref="One"/> schluckt „Treppe aus {0}“ nicht den Rest einer Aufzählung, mit <see cref="Sentence"/>
    /// „{0} ist {1}.“ nicht mehrere Sätze.
    /// </summary>
    private enum Need { Nothing, Known, Sentence, One }

    private string Build(Pattern p, (string German, string Text, bool Known)[] parts)
    {
        var said = new StringBuilder();
        foreach (var piece in p.English)
        {
            if (piece.Hole < 0) { said.Append(Once(said, piece.Text)); continue; }
            int i = Array.IndexOf(p.Holes, piece.Hole);
            var (german, text, known) = parts[i];
            switch (piece.Kind)
            {
                case HoleKind.Raw: said.Append(german); break;
                case HoleKind.Count:
                    string[] forms = piece.Text.Split('|');
                    said.Append(german.Trim() is "1" or "+1" or "−1" or "-1" ? forms[0] : forms[^1]);
                    break;
                case HoleKind.Article:
                    if (text.Length == 0) break;
                    string noun = Lower(text);
                    said.Append(noun.Length > 0 && "aeiou".Contains(char.ToLowerInvariant(noun[0])) ? "an " : "a ").Append(noun);
                    break;
                default: Add(said, Once(said, text), known); break;
            }
        }
        // „Treppe aus rotem Beton“: Was im Deutschen hinten stand, steht jetzt vorn und beginnt groß
        bool leads = p.English.Length > 0 && p.English[0] is { Hole: >= 0, Kind: not (HoleKind.Raw or HoleKind.Count) };
        return leads && char.IsUpper(p.German[0]) && said.Length > 0 && char.IsLower(said[0]) ? Upper(said.ToString()) : said.ToString();
    }

    /// <summary>Aus „Fellhaube aus Eisbärenfell“ wird „Polar bear fur“ + „ fur hood“: Dasselbe Wort steht an der Naht nur einmal.</summary>
    private static string Once(StringBuilder said, string next)
    {
        int end = said.Length, gap = 0;
        while (end > 0 && said[end - 1] == ' ') end--;
        while (gap < next.Length && next[gap] == ' ') gap++;
        int from = end, to = gap;
        while (from > 0 && char.IsLetter(said[from - 1])) from--;
        while (to < next.Length && char.IsLetter(next[to])) to++;
        if (end - from < 3 || to - gap != end - from || end == said.Length && gap == 0 || to < next.Length && next[to] != ' ') return next;
        for (int i = 0; i < to - gap; i++)
            if (char.ToLowerInvariant(said[from + i]) != char.ToLowerInvariant(next[gap + i])) return next;
        return end < said.Length ? next[to..].TrimStart(' ') : next[to..];
    }

    /// <summary>Hängt einen übersetzten Wert an: mitten im Satz klein („Needs copper pickaxe“).</summary>
    private void Add(StringBuilder said, string text, bool known)
    {
        int at = said.Length - 1;
        while (at >= 0 && said[at] == ' ') at--;
        said.Append(known && at >= 0 && (char.IsLetterOrDigit(said[at]) || said[at] is ',' or '(') ? Lower(text) : text);
    }

    /// <summary>Eine Spalte einer übersetzten Tabelle ab der zweiten: Sie beginnt im Englischen groß, gleich ob die Zeile als Ganzes in den Dateien steht oder Spalte für Spalte.</summary>
    public string Column(string text) => Upper(text);

    private string Upper(string text)
    {
        int end = 0;
        while (end < text.Length && char.IsLetter(text[end])) end++;
        return end == 0 || _units.Contains(text[..end]) ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>Kleiner Anfangsbuchstabe, außer bei Eigennamen (<c>eigennamen.txt</c>) und Abkürzungen.</summary>
    private string Lower(string text)
    {
        if (text.Length == 0 || !char.IsUpper(text[0]) || text.Length > 1 && char.IsUpper(text[1])) return text;
        int end = 0;
        while (end < text.Length && char.IsLetter(text[end])) end++;
        return end == 1 && text[0] != 'A' || _proper.Contains(text[..end]) || _units.Contains(text[..end]) ? text : char.ToLowerInvariant(text[0]) + text[1..];
    }

    // ---------------- Zahlen ----------------

    /// <summary>Nur Zahlen, Zeichen und Einheiten: Da gibt es nichts zu übersetzen.</summary>
    private bool Plain(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsLetter(text[i])) continue;
            int from = i;
            while (i < text.Length && char.IsLetter(text[i])) i++;
            if (!_units.Contains(text[from..i])) return false;
        }
        return true;
    }

    /// <summary>Zahlen in englischer Form: 1,5 wird 1.5, 12.000 wird 12,000 und 5 % wird 5%.</summary>
    public static string Numbers(string text)
    {
        for (int at = text.IndexOf(" %", StringComparison.Ordinal); at > 0; at = text.IndexOf(" %", at + 1, StringComparison.Ordinal))
            if (char.IsAsciiDigit(text[at - 1])) text = text[..at] + text[(at + 1)..];
        if (!text.Contains(',') && !text.Contains('.')) return text;
        var said = new StringBuilder(text);
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsAsciiDigit(text[i])) continue;
            int from = i;
            while (i + 1 < text.Length && (char.IsAsciiDigit(text[i + 1]) || text[i + 1] is ',' or '.' && i + 2 < text.Length && char.IsAsciiDigit(text[i + 2]))) i++;
            string[] whole = text[from..(i + 1)].Split(',');
            string[] groups = whole[0].Split('.');
            if (whole.Length > 2 || groups.Length > 1 && (groups[0].Length > 3 || groups.Skip(1).Any(g => g.Length != 3)) || whole.Length == 2 && whole[1].Contains('.')) continue;
            for (int k = from; k <= i; k++)
                if (text[k] == ',') said[k] = '.';
                else if (text[k] == '.') said[k] = ',';
        }
        return said.ToString();
    }
}

/// <summary>Passt ein Wert in seine Lücke? <see cref="Never"/>: nein, und ein längerer auch nicht.</summary>
public enum Fit : byte { Yes, No, Never }

public enum HoleKind : byte { Said, Raw, Count, Article }

/// <summary>Ein Stück des englischen Texts: fester Text (<see cref="Hole"/> −1) oder eine Lücke.</summary>
public readonly record struct Piece(string Text, int Hole, HoleKind Kind, string? Sense = null);

/// <summary>Eine Vorlage mit Lücken: <see cref="Texts"/> liegen um die <see cref="Holes"/> herum, es ist immer einer mehr.</summary>
public sealed class Pattern
{
    public string German { get; }
    public string[] Texts { get; }
    public int[] Holes { get; }
    public Piece[] English { get; }

    /// <summary>Buchstaben, die die Vorlage selbst mitbringt: Je mehr, desto sicherer ist sie gemeint.</summary>
    public int Letters { get; }

    private readonly bool[] _raw;

    /// <summary>Jede Klammer und jedes Anführungszeichen, das sie aufmacht, macht sie auch wieder zu.</summary>
    public bool Balanced { get; }

    public static bool IsBalanced(string text)
    {
        int round = 0, quoted = 0;
        foreach (char c in text)
        {
            if (c == '(') round++;
            else if (c == ')' && --round < 0) return false;
            else if (c == '„') quoted++;
            else if (c == '“' && --quoted < 0) return false;
        }
        return round == 0 && quoted == 0;
    }

    /// <summary>Die letzte Lücke steht im Deutschen am Ende und im Englischen weiter vorn: „Helm aus {0}“.</summary>
    public bool Moves { get; }

    /// <summary>Das längste feste Stück.</summary>
    public string Longest { get; }

    public Pattern(string german, string english)
    {
        German = german;
        var pieces = Read(german);
        var texts = new List<string>();
        var holes = new List<int>();
        string open = "";
        foreach (var p in pieces)
            if (p.Hole < 0) open += p.Text;
            else { texts.Add(open); holes.Add(p.Hole); open = ""; }
        texts.Add(open);
        (Texts, Holes, English) = ([.. texts], [.. holes], Read(english));
        Letters = Texts.Sum(t => t.Count(char.IsLetter));
        Longest = Texts.MaxBy(t => t.Length)!;
        Balanced = IsBalanced(german);
        Moves = Texts[^1].Length == 0 && English[^1].Hole != Holes[^1];
        _raw = [.. Holes.Select(h => English.Any(e => e.Hole == h) && English.Where(e => e.Hole == h).All(e => e.Kind == HoleKind.Raw))];
        foreach (var e in English)
            if (e.Hole >= 0 && !holes.Contains(e.Hole)) throw new FormatException($"„{english}“: Lücke {e.Hole} gibt es in „{german}“ nicht");
    }

    /// <summary>Bleibt die Lücke an dieser Stelle, wie sie ist?</summary>
    public bool IsRaw(int at) => _raw[at];

    /// <summary>In welchem Sinn der Wert an dieser Stelle gemeint ist, wenn das Wort mehrere hat.</summary>
    public string? SenseOf(int at) => Array.Find(English, e => e.Hole == Holes[at] && e.Sense is not null).Sense;

    public bool MayFit(string text) => text.Length >= Longest.Length && text.StartsWith(Texts[0], StringComparison.Ordinal) && text.EndsWith(Texts[^1], StringComparison.Ordinal)
        && (Longest.Length == 0 || text.Contains(Longest, StringComparison.Ordinal));

    private const int MaxCuts = 2000; // bei vielen Lücken mit kurzen Stücken dazwischen gäbe es sonst beliebig viele

    /// <summary>Verteilt den Text auf die Lücken, von vorn nach hinten, bis <paramref name="take"/> jeden Wert annimmt.</summary>
    public bool Cut(string text, Func<int, string, Fit> take)
    {
        int end = text.Length - Texts[^1].Length, tries = MaxCuts;
        return end >= Texts[0].Length && From(0, Texts[0].Length);

        bool From(int hole, int at)
        {
            if (hole == Holes.Length - 1) return at <= end && take(hole, text[at..end]) == Fit.Yes;
            string next = Texts[hole + 1];
            for (int to = text.IndexOf(next, at, StringComparison.Ordinal); to >= 0 && to + next.Length <= end; to = text.IndexOf(next, to + 1, StringComparison.Ordinal))
            {
                if (to == at) continue;
                if (--tries < 0) return false;
                var fit = take(hole, text[at..to]);
                if (fit == Fit.Never) break;
                if (fit == Fit.Yes && From(hole + 1, to + next.Length)) return true;
            }
            // Zuletzt: gar nichts darin, wie bei „{0}Es fehlt {1}“, wenn noch nichts da ist
            return string.CompareOrdinal(text, at, next, 0, next.Length) == 0 && at + next.Length <= end && take(hole, "") == Fit.Yes && From(hole + 1, at + next.Length);
        }
    }

    private static Piece[] Read(string text)
    {
        var pieces = new List<Piece>();
        int at = 0;
        while (at < text.Length)
        {
            int open = text.IndexOf('{', at);
            if (open < 0) { pieces.Add(new(text[at..], -1, HoleKind.Said)); break; }
            if (open > at) pieces.Add(new(text[at..open], -1, HoleKind.Said));
            int close = text.IndexOf('}', open), digits = open + 1;
            while (close > 0 && digits < close && char.IsAsciiDigit(text[digits])) digits++;
            if (close < 0 || digits == open + 1) throw new FormatException($"„{text}“: Lücke ohne Nummer");
            int hole = int.Parse(text.AsSpan(open + 1, digits - open - 1));
            string rest = text[digits..close];
            pieces.Add(rest switch
            {
                "" => new("", hole, HoleKind.Said),
                "!" => new("", hole, HoleKind.Raw),
                ":a" => new("", hole, HoleKind.Article),
                _ when rest[0] == '@' => new("", hole, HoleKind.Said, rest[1..]),
                _ when rest[0] == '?' => new(rest[1..], hole, HoleKind.Count),
                _ => throw new FormatException($"„{text}“: „{rest}“ kenne ich nicht"),
            });
            at = close + 1;
        }
        return [.. pieces];
    }
}
