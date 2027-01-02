using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Selfcraft.Texts;

/// <summary>
/// Ein deutscher Text aus dem Quelltext, eingesetzte Werte als {0}, {1} …; <paramref name="Holes"/>: was dort eingesetzt wird. <paramref name="Unsure"/>: ein einzelnes kleines Wort,
/// das ein Text („kurz“) oder ein Schlüssel („chest“) sein kann.
/// </summary>
public sealed record FoundText(string File, int Line, string Text, string[] Holes, bool Unsure = false);

/// <summary>
/// Liest den Quelltext und sammelt, was der Spieler zu sehen bekommt. Zusammengesetzte Texte (<c>$"…"</c>, <c>+</c>) werden eine Vorlage mit Lücken, „? :“ und kurze
/// <c>switch</c> darin je Zweig eine eigene: So steht jede Fassung als ganzer Satz da und Englisch darf anders gebaut sein. Zeilen, Tabellenspalten und Teile zwischen „ · “ zählen
/// einzeln, genau wie <see cref="Selfcraft.Core.Language.Phrasebook"/> sie liest.
/// </summary>
public static partial class TextScan
{
    /// <summary>Hier steht nichts, was man liest: Bilder, Klänge und Schrift aus Zeichenketten.</summary>
    private static readonly string[] Skipped = ["Selfcraft.Core/Meshing/", "Selfcraft.Core/Lettering/", "Selfcraft.Core/Audio/", "Selfcraft.Core/Painting/", "Selfcraft.Core/Figures/", "Selfcraft.Core/World/Bulk.cs", "Selfcraft.Core/Server/GameServer.Same.cs", "Selfcraft.Texts/", "Selfcraft.Core/Language/", "game/audio/"];

    private const int MostVariants = 24, LongSwitch = 6;

    public static List<FoundText> Read(string root)
    {
        var files = new[] { "src", "game" }.SelectMany(f => Directory.EnumerateFiles(Path.Combine(root, f), "*.cs", SearchOption.AllDirectories))
            .Select(f => (Path: f, Name: Path.GetRelativePath(root, f).Replace('\\', '/')))
            .Where(f => !f.Name.Contains("/obj/") && !f.Name.Contains("/bin/") && !Path.GetFileName(f.Name).StartsWith("Probe", StringComparison.Ordinal) && !Skipped.Any(f.Name.Contains))
            .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
        return [.. files.AsParallel().AsOrdered().SelectMany(f => ReadFile(f.Name, File.ReadAllText(f.Path)))];
    }

    public static List<FoundText> ReadFile(string name, string code)
    {
        var tree = CSharpSyntaxTree.ParseText(code);
        var found = new List<FoundText>();
        var done = new HashSet<SyntaxNode>();
        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            if (node is not ExpressionSyntax start || !IsString(start) || done.Contains(node)) continue;
            var whole = Whole(start, false);
            var used = new List<SyntaxNode>();
            var variants = Spread(whole, used);
            if (!used.Contains(start)) variants = Spread(whole = Whole(start, true), used); // steht in einer Verzweigung, die im ganzen Satz nur eine Lücke ist
            done.UnionWith(used);
            var (kind, place) = Place(whole);
            if (kind == PlaceKind.Nothing) continue;
            int line = tree.GetLineSpan(whole.Span).StartLinePosition.Line + 1;
            // Im Lexikon und in Tabellen („Stufe|Block|woraus“) ist auch ein einzelnes kleines Wort Text und kein Schlüssel
            if (name.Contains("/Help/")) kind = PlaceKind.Word;
            bool named = !name.Contains("/Help/") && BeforeName(whole);
            foreach (var v in variants.Where(v => !Program().IsMatch(v.Text)))
                foreach (var (text, holes) in Pieces(v, name.Contains("/Help/")))
                    if (IsText(text) is var sure && (sure ?? !named)) found.Add(new FoundText(name, line, text, holes, sure is null && kind == PlaceKind.Text));
        }
        return found;
    }

    // ---------------- Zusammengesetztes auflösen ----------------

    /// <summary>Ein Text, der noch gebaut wird: fester Text und Lücken im Wechsel.</summary>
    private sealed record Draft(string Text, string[] Holes)
    {
        public const char Open = '\u0001'; // steht für eine Lücke, im fertigen Text wird daraus {n}
        public static readonly Draft Empty = new("", []);
        public Draft Then(Draft next) => new(Text + next.Text, [.. Holes, .. next.Holes]);
    }

    private static bool IsString(ExpressionSyntax e) => e.IsKind(SyntaxKind.StringLiteralExpression) || e is InterpolatedStringExpressionSyntax;

    private static ExpressionSyntax Strip(ExpressionSyntax e)
    {
        while (e is ParenthesizedExpressionSyntax p) e = p.Expression;
        return e;
    }

    /// <summary>Kommt aus diesem Ausdruck selbst Text (nicht erst aus etwas, das er aufruft)?</summary>
    private static bool Speaks(ExpressionSyntax e) => Strip(e) switch
    {
        BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression) => Speaks(b.Left) || Speaks(b.Right),
        ConditionalExpressionSyntax c => Speaks(c.WhenTrue) || Speaks(c.WhenFalse),
        SwitchExpressionSyntax s => s.Arms.Any(a => Speaks(a.Expression)),
        var x => IsString(x),
    };

    private static List<Draft> Spread(ExpressionSyntax whole, List<SyntaxNode> used)
    {
        used.Clear();
        if (Expand(whole, used, MostVariants) is { } all) return all;
        used.Clear();
        return Expand(whole, used, 0)!;
    }

    /// <summary>Der ganze Satz, zu dem ein Stück gehört; mit <paramref name="branch"/> nur bis zur nächsten Verzweigung.</summary>
    private static ExpressionSyntax Whole(ExpressionSyntax e, bool branch)
    {
        ExpressionSyntax best = e;
        for (SyntaxNode? n = e.Parent; n is ExpressionSyntax or InterpolationSyntax or SwitchExpressionArmSyntax; n = n.Parent)
        {
            if (branch && n is SwitchExpressionArmSyntax or ConditionalExpressionSyntax or InterpolationSyntax) return best;
            switch (n)
            {
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression): best = b; break;
                case InterpolatedStringExpressionSyntax i: best = i; break;
                case ParenthesizedExpressionSyntax or InterpolationSyntax or SwitchExpressionArmSyntax: break;
                case ConditionalExpressionSyntax c when !c.Condition.Contains(e): break;
                case SwitchExpressionSyntax s when !s.GoverningExpression.Contains(e): break;
                default: return best;
            }
        }
        return best;
    }

    /// <summary>Alle Fassungen; null, wenn es mehr als <paramref name="most"/> würden. Bei 0 bleibt jede Verzweigung eine Lücke.</summary>
    private static List<Draft>? Expand(ExpressionSyntax e, List<SyntaxNode> used, int most)
    {
        e = Strip(e);
        switch (e)
        {
            case LiteralExpressionSyntax l when l.IsKind(SyntaxKind.StringLiteralExpression):
                used.Add(l);
                return [new Draft(l.Token.ValueText, [])];
            case InterpolatedStringExpressionSyntax i:
            {
                used.Add(i);
                List<Draft>? all = [Draft.Empty];
                foreach (var c in i.Contents)
                {
                    var next = c is InterpolatedStringTextSyntax t ? [new Draft(t.TextToken.ValueText.Replace("{{", "{").Replace("}}", "}"), [])]
                        : c is InterpolationSyntax h ? h.FormatClause is null && h.AlignmentClause is null ? Expand(h.Expression, used, most) : [Hole(h.Expression, h.FormatClause)] : [];
                    if ((all = Times(all, next, most)) is null) return null;
                }
                return all;
            }
            case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression) && Speaks(b):
                return Times(Expand(b.Left, used, most), Expand(b.Right, used, most), most);
            case ConditionalExpressionSyntax c when most > 0 && Speaks(c):
                return Both([c.WhenTrue, c.WhenFalse], used, most);
            case SwitchExpressionSyntax s when most > 0 && s.Arms.Count <= LongSwitch && Speaks(s):
                return Both([.. s.Arms.Select(a => a.Expression).Where(x => x is not ThrowExpressionSyntax)], used, most);
            default:
                return [Hole(e, null)];
        }
    }

    private static Draft Hole(ExpressionSyntax e, InterpolationFormatClauseSyntax? format) => new(Draft.Open.ToString(), [Whitespace().Replace(e.ToString() + format, " ")]);

    private static List<Draft>? Times(List<Draft>? a, List<Draft>? b, int most)
    {
        if (a is null || b is null || a.Count * b.Count > System.Math.Max(1, most)) return null;
        return [.. a.SelectMany(x => b.Select(x.Then))];
    }

    private static List<Draft>? Both(ExpressionSyntax[] ways, List<SyntaxNode> used, int most)
    {
        var all = new List<Draft>();
        foreach (var way in ways)
        {
            if (Expand(way, used, most) is not { } some) return null;
            all.AddRange(some);
        }
        return all.Count > most ? null : all;
    }

    // ---------------- In Stücke schneiden ----------------

    private static IEnumerable<(string Text, string[] Holes)> Pieces(Draft draft, bool table)
    {
        int hole = 0;
        foreach (string part in Wrapped().Replace(draft.Text.Replace("\r", ""), "\\n").Split(table ? ["\n", " · ", "|"] : ["\n", " · "], StringSplitOptions.None))
        {
            string text = part.Trim();
            int first = hole;
            hole += part.Count(c => c == Draft.Open);
            text = Trimmed(text);
            var holes = new List<string>();
            var said = new StringBuilder();
            int next = first + part[..part.IndexOf(text, StringComparison.Ordinal)].Count(c => c == Draft.Open);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != Draft.Open) { said.Append(text[i]); continue; }
                string what = draft.Holes[next++];
                while (i + 1 < text.Length && text[i + 1] == Draft.Open) { what += " + " + draft.Holes[next++]; i++; } // zwei Lücken aneinander sind eine
                said.Append('{').Append(holes.Count).Append('}');
                holes.Add(what);
            }
            if (said.Length > 0) yield return (said.ToString(), [.. holes]);
        }
    }

    /// <summary>Ohne Bindezeichen am Rand („, noch {0}“) und ohne Klammern um das Ganze.</summary>
    private static string Trimmed(string text)
    {
        while (true)
        {
            string before = text;
            text = text.Trim();
            while (text.Length > 1 && text[0] is ',' or ';' or ':' or '.' && text.Length > 1 && text[1] == ' ') text = text[1..].TrimStart();
            if (text.Length > 1 && text[^1] is ',' or ';') text = text[..^1].TrimEnd();
            if (text.Length > 2 && text[0] == '(' && text[^1] == ')' && Closes(text)) text = text[1..^1];
            if (text == before) return text;
        }
    }

    private static bool Closes(string text)
    {
        int deep = 0;
        for (int i = 0; i < text.Length - 1; i++)
            if ((deep += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0) == 0) return false;
        return true;
    }

    // ---------------- Was ist Text? ----------------

    private enum PlaceKind { Nothing, Text, Word }

    private static readonly HashSet<string> Deaf = [.. ("Contains StartsWith EndsWith Replace Split IndexOf LastIndexOf TrimStart TrimEnd Trim TryGetValue GetValue SetValue HasSection HasSectionKey SetShaderParameter SetInstanceShaderParameter "
        + "AddThemeConstantOverride AddThemeStyleboxOverride AddThemeColorOverride AddThemeFontSizeOverride AddThemeFontOverride AddThemeIconOverride HasThemeStyleboxOverride GetThemeStylebox GetThemeColor GetThemeFont GetThemeFontSize "
        + "GetThemeConstant SetStylebox SetColor SetFont SetFontSize SetConstant SetIcon SetTypeVariation Combine GetNode GetNodeOrNull Fold ToString Load Print PrintErr PushWarning PushError Equals Color Glsl "
        + "EnumerateFiles GetFiles GetDirectories DirectoryExists FileExists GetProperty Pick<string[]> Pick IsActionPressed ParseExact TryParseExact Start EmitSignal CallDeferred SetMeta GetMeta HasMeta HasSignal "
        + "FindChild IsInGroup AddToGroup EnsureCapacity GetManifestResourceStream").Split(' ')];

    private static (PlaceKind, string) Place(ExpressionSyntax e)
    {
        for (SyntaxNode? n = e.Parent; n is not null; n = n.Parent)
            switch (n)
            {
                case InterpolationSyntax: return (PlaceKind.Word, "");
                case ArgumentSyntax { Parent: BracketedArgumentListSyntax }: return (PlaceKind.Nothing, "");
                case ArgumentSyntax { NameColon: { } named } when named.Name.ToString() is "Key" or "key": return (PlaceKind.Nothing, "");
                case ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax i }:
                    string call = i.Expression is MemberAccessExpressionSyntax m ? m.Name.ToString() : i.Expression is MemberBindingExpressionSyntax bound ? bound.Name.ToString() : i.Expression.ToString();
                    return (Deaf.Contains(call) ? PlaceKind.Nothing : PlaceKind.Text, call);
                case ArgumentSyntax { Parent.Parent: ObjectCreationExpressionSyntax o }:
                    string made = o.Type.ToString();
                    return (made is "Color" or "NodePath" or "StringName" || made.EndsWith("Exception", StringComparison.Ordinal) && !made.Contains("InvalidData") && made is not "TimeoutException" and not "IOException" and not "JoinPasswordException" ? PlaceKind.Nothing : PlaceKind.Text, made);
                case AttributeSyntax or ConstantPatternSyntax or CaseSwitchLabelSyntax or CasePatternSwitchLabelSyntax or IsPatternExpressionSyntax: return (PlaceKind.Nothing, "");
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.EqualsExpression) || b.IsKind(SyntaxKind.NotEqualsExpression): return (PlaceKind.Nothing, "");
                case AssignmentExpressionSyntax a: return (a.Left.ToString() is "Name" or "Code" || a.Left is ImplicitElementAccessSyntax or ElementAccessExpressionSyntax ? PlaceKind.Nothing : PlaceKind.Word, "");
                case SwitchExpressionArmSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax: return (PlaceKind.Word, "");
                case VariableDeclaratorSyntax or StatementSyntax or MemberDeclarationSyntax: return (PlaceKind.Text, "");
            }
        return (PlaceKind.Text, "");
    }

    /// <summary><c>new(BlockIds.Chest, "chest", "Truhe", …)</c>: Vor einem Namen steht der Schlüssel dazu.</summary>
    private static bool BeforeName(ExpressionSyntax e) => e.Parent is ArgumentSyntax { NameColon: null, Parent: { } list } self
        && list.ChildNodes().OfType<ArgumentSyntax>().SkipWhile(a => a != self).Skip(1).Any(a => a.Expression.DescendantTokens().FirstOrDefault().ValueText is [var first, ..] said && char.IsUpper(first) && IsString(a.Expression) && said.Length > 1);

    /// <summary>Null: ein kleines Wort, bei dem es darauf ankommt, wo es steht.</summary>
    private static bool? IsText(string text)
    {
        string bare = Holes().Replace(text, "\u0002").Replace("\\n", " ");
        if (!Letter().IsMatch(bare)) return false;
        if (bare.Contains(' ')) return true;
        if (NotGerman().IsMatch(bare)) return false; // Kennung, Datei, Schlüssel
        if (bare.Any(c => c > 127 && char.IsLetter(c))) return true;
        return Small().IsMatch(bare) ? null : true;
    }

    /// <summary>Programme für die Grafikkarte stehen auch in Zeichenketten.</summary>
    [GeneratedRegex(@"\b(void|uniform|varying|vec[234]|float|shader_type|instance|const|return)\b.*[;{(]|;\s*$|\b(ALBEDO|COLOR|VERTEX|UV|TIME)\b|[a-z]\w*\([\w.]+, ?[\w.]+\)", RegexOptions.Multiline)] private static partial Regex Program();
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
    [GeneratedRegex(@"\n(?=\p{Ll})")] private static partial Regex Wrapped(); // „Taschen\neinlagern“: nur umbrochen, in den Dateien steht das Zeichen als \n
    [GeneratedRegex(@"\{\d+\}")] private static partial Regex Holes();
    [GeneratedRegex(@"\p{L}")] private static partial Regex Letter();
    [GeneratedRegex(@"[_/\\#@]|[a-z][A-Z]|^\.|[\w\u0002]\.\w|^[a-z0-9-]*:|^-[-a-z0-9]|^[0-9a-f]{6}$")] private static partial Regex NotGerman();
    [GeneratedRegex(@"^[^A-ZÄÖÜ]*$")] private static partial Regex Small();
}
