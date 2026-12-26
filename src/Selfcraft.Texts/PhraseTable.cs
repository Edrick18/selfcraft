using System.Text;
using System.Text.RegularExpressions;
using Selfcraft.Core.Language;

namespace Selfcraft.Texts;

/// <summary>
/// Gleicht die Texte aus dem Quelltext mit den Dateien in <c>Language/en</c> ab. Jeder Text steht genau einmal da, in der ersten passenden Datei; wandert er im Quelltext, wandert
/// seine Übersetzung mit. Dateien, die hier nicht entstehen (<c>von_hand.txt</c>, Eigennamen, Einheiten), bleiben unberührt.
/// </summary>
public sealed partial class PhraseTable
{
    public const string Folder = "src/Selfcraft.Core/Language/en";

    private readonly string _folder;
    private readonly Dictionary<string, List<FoundText>> _areas = [];

    /// <summary>Was schon übersetzt ist, aus allen Dateien.</summary>
    public Dictionary<string, Phrase> Known { get; } = new(StringComparer.Ordinal);

    public PhraseTable(string root)
    {
        _folder = Path.Combine(root, Folder.Replace('/', Path.DirectorySeparatorChar));
        foreach (string file in Directory.EnumerateFiles(_folder, "*.txt", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            using var reader = new StreamReader(file, Encoding.UTF8);
            foreach (var p in PhraseFile.Read(Path.GetRelativePath(_folder, file).Replace('\\', '/')[..^4], reader))
                if (!Known.TryGetValue(p.German, out var old) || p.Area == PhraseFile.Ignored || old.English is null && old.Area != PhraseFile.Ignored) Known[p.German] = p;
        }
        var seen = Known.Values.Where(p => p.Area is PhraseFile.Ignored or PhraseFile.Units or PhraseFile.Extra).Select(p => p.German).ToHashSet(StringComparer.Ordinal);
        var english = new Vocabulary(Known.Values);
        foreach (var (text, area) in TextScan.Read(root).Select(t => (t, AreaOf(t.File))).OrderBy(x => Rank(x.Item2)))
        {
            // „kurz“ oder „chest“? Was in den Übersetzungen als englisches Wort vorkommt, ist ein Schlüssel; der Rest ist deutsch, oder er gehört in keine_texte.txt
            if (text.Unsure && !Known.ContainsKey(text.Text) && !english.Strange(text.Text).Any()) continue;
            if (!seen.Add(text.Text)) continue;
            if (!_areas.TryGetValue(area, out var list)) _areas[area] = list = [];
            list.Add(text);
        }
    }

    public IEnumerable<string> Areas => _areas.Keys.OrderBy(Rank).ThenBy(a => a, StringComparer.Ordinal);

    public IReadOnlyList<FoundText> TextsIn(string area) => _areas[area];

    public IEnumerable<FoundText> MissingIn(string area) => _areas[area].Where(t => !Known.TryGetValue(t.Text, out var p) || p.English is null);

    /// <summary>Übersetzungen, zu denen es keinen Text mehr gibt.</summary>
    public IEnumerable<Phrase> Unused()
    {
        var used = _areas.Values.SelectMany(l => l).Select(t => t.Text).ToHashSet(StringComparer.Ordinal);
        return Known.Values.Where(p => Generated(p.Area) && !used.Contains(p.German));
    }

    private static bool Generated(string area) => area is not (PhraseFile.Ignored or PhraseFile.Units or PhraseFile.Proper or PhraseFile.Extra);

    private static int Rank(string area) => area switch { "fenster" => 0, "welt" => 1, "gegenstaende" => 2, "server" => 3, _ => 4 };

    public static string AreaOf(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        // Inhaltspakete (docs/BEREICHE.md): je eines eine eigene Datei, damit die Bauhelfer sich beim Übersetzen nicht in die Quere kommen
        if (ContentPackOf(file) is { } pack) return "pakete/" + pack.ToLowerInvariant();
        if (file.Contains("Selfcraft.Core/Help/")) return "lexikon/" + (name.StartsWith("Guides.", StringComparison.Ordinal) ? name.Split('.')[1] : "Seiten").ToLowerInvariant();
        if (file.StartsWith("game/", StringComparison.Ordinal)) return "fenster";
        if (file.Contains("Selfcraft.Core/Items/")) return "gegenstaende";
        return file.Contains("Selfcraft.Core/Server/") || file.Contains("Selfcraft.Core/Net/") || file.Contains("Selfcraft.Core/Client/") || file.StartsWith("src/Selfcraft.Server/", StringComparison.Ordinal) ? "server" : "welt";
    }

    /// <summary>Aus welchem Paket ist die Datei? Src/Selfcraft.Core/Content/&lt;Name&gt;/… und game/content/&lt;Name&gt;….cs; sonst null.</summary>
    private static string? ContentPackOf(string file)
    {
        const string core = "Selfcraft.Core/Content/", game = "game/content/";
        if (file.IndexOf(core, StringComparison.Ordinal) is >= 0 and var at && file.IndexOf('/', at + core.Length) is > 0 and var slash) return file[(at + core.Length)..slash];
        return file.StartsWith(game, StringComparison.Ordinal) && Path.GetFileNameWithoutExtension(file) is var own && own != "ContentHooks" ? own.Split('.')[0] : null;
    }

    /// <summary>Schreibt die Dateien neu: alphabetisch, das Lexikon in der Reihenfolge des Quelltexts, weil dort ein Satz auf den nächsten folgt.</summary>
    public void Write()
    {
        foreach (string old in Directory.EnumerateFiles(_folder, "*.txt", SearchOption.AllDirectories))
            if (Path.GetRelativePath(_folder, old).Replace('\\', '/')[..^4] is var area && Generated(area) && !_areas.ContainsKey(area)) File.Delete(old);
        foreach (var (area, list) in _areas)
        {
            var said = new StringBuilder();
            foreach (var t in area.StartsWith("lexikon/", StringComparison.Ordinal) ? list : [.. list.OrderBy(t => t.Text, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Text, StringComparer.Ordinal)])
            {
                if (t.Holes.Length > 0) said.Append("# ").AppendJoin(", ", t.Holes.Select((h, i) => $"{{{i}}} {(h.Length > 60 ? h[..60] + "…" : h)}")).Append('\n');
                said.Append(t.Text).Append('\n');
                if (Known.TryGetValue(t.Text, out var p) && p.English is { } english) said.Append('\t').Append(english == t.Text ? "=" : english).Append('\n');
            }
            string file = Path.Combine(_folder, area.Replace('/', Path.DirectorySeparatorChar) + ".txt");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, said.Replace("\n", "\r\n").ToString(), new UTF8Encoding(false));
        }
    }
}
