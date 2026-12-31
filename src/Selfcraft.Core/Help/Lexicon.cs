using Selfcraft.Core.World;
using Selfcraft.Core.Items;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Core.Server;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Help;

/// <summary>Art eines Bausteins auf einer Seite des Lexikons.</summary>
public enum PartKind { Heading, Text, List, Table, Items, Recipes, Uses, See }

/// <summary>
/// Ein Baustein einer Seite. <paramref name="Lines"/>: die Überschrift, der Absatz, die Aufzählung, die Tabellenzeilen (Spalten mit '|',
/// die erste Zeile ist der Kopf) oder die Kennungen anderer Seiten (<see cref="PartKind.See"/>). <paramref name="Ids"/>: Gegenstände,
/// die als anklickbare Bilder (<see cref="PartKind.Items"/>), als „so entsteht es“ (<see cref="PartKind.Recipes"/>) oder als
/// „dafür braucht man es“ (<see cref="PartKind.Uses"/>) gezeigt werden.
/// </summary>
public sealed record LexiconPart(PartKind Kind, IReadOnlyList<string> Lines, IReadOnlyList<ushort> Ids)
{
    public static LexiconPart Heading(string text) => new(PartKind.Heading, [text], []);
    public static LexiconPart Text(string text) => new(PartKind.Text, [text], []);
    public static LexiconPart List(params string[] lines) => new(PartKind.List, lines, []);
    public static LexiconPart Table(params string[] rows) => new(PartKind.Table, rows, []);
    public static LexiconPart Show(params ushort[] items) => new(PartKind.Items, [], items);
    public static LexiconPart Recipes(params ushort[] items) => new(PartKind.Recipes, [], items);
    public static LexiconPart Uses(params ushort[] items) => new(PartKind.Uses, [], items);
    public static LexiconPart See(params string[] pages) => new(PartKind.See, pages, []);
}

/// <summary>
/// Eine Seite des Lexikons. <paramref name="About"/> sind die Gegenstände, von denen die Seite handelt: Von ihnen führt die Hilfe
/// (Taste H, „?“ im Fenster) hierher.
/// </summary>
public sealed record LexiconPage(string Id, string Category, string Title, IReadOnlyList<LexiconPart> Parts, IReadOnlyList<ushort> About)
{
    public LexiconPage(string id, string category, string title, params LexiconPart[] parts) : this(id, category, title, parts, []) { }
}

/// <summary>
/// Das Lexikon (Vorbild Vintage Story): Alles, was das Spiel zu erklären hat, steht hier und nicht auf dem Bildschirm. Artikel je
/// Thema liegen in <c>Guides.*.cs</c>, die Seiten zu Gegenständen und Blöcken erzeugt <c>ItemPages.cs</c> aus den Spieldaten.
/// </summary>
public static partial class Lexicon
{
    public const string Start = "Erste Schritte", World = "Die Welt", Craft = "Handwerk und Bauen", Fire = "Feuer und Küche", Farm = "Acker und Tiere",
        Metals = "Metall", Power = "Kraft und Maschinen", Storage = "Lager und Transport", Life = "Leben", Things = "Gegenstände und Blöcke";

    public static IReadOnlyList<string> Categories { get; } = [Start, World, Craft, Fire, Farm, Metals, Power, Storage, Life, Things];

    private static WorldSettings _rules = new();

    /// <summary>
    /// Die Regeln der Welt, die gerade gespielt wird: Zahlen, die davon abhängen (Tempo, Haltbarkeit, Kälte …), stehen auf den Seiten und an den
    /// Gegenständen so, wie sie dort gelten. Setzt das Spiel; nie danach ändern, immer neu setzen.
    /// </summary>
    public static WorldSettings Rules
    {
        get => _rules;
        set
        {
            if (value == _rules) return;
            _rules = value;
            _books = new(); // erst danach: Was in ein neues Buch geschrieben wird, folgt den neuen Regeln
        }
    }

    /// <summary>
    /// Alle Seiten zu einem Satz Regeln, jeder Teil geschrieben, sobald ihn jemand braucht. Das Spiel lässt das nebenbei tun; wer solange selbst eine Seite will, wartet
    /// darauf, statt alles ein zweites Mal zu schreiben. Neue Regeln legen ein neues Buch an, das alte fällt weg, auch wenn noch daran geschrieben wird.
    /// </summary>
    private sealed class Book(ShroomLore shrooms)
    {
        public IReadOnlyList<LexiconPage>? Guides, Pages;
        public Dictionary<string, LexiconPage>? ById;
        public SearchEntry[]? Index, EnglishIndex; // gesucht wird in dem, was auf den Seiten zu lesen ist
        public int Keys; // mit diesen Belegungen geschrieben (KeyTexts.Version)

        public T Written<T>(ref T? part, Func<T> write) where T : class
        {
            if (Volatile.Read(ref part) is { } done) return done;
            lock (this)
            {
                if (part is null)
                    using (ShroomLore.Enter(shrooms)) Volatile.Write(ref part, write()); // auch wenn im Spiel inzwischen eine andere Welt gilt
                return part!;
            }
        }
    }

    // Je Zuordnung der Pilze ein Buch: Jede Welt nennt sie anders, und nach dem ersten Bissen steht mehr darin. Braucht niemand mehr die Zuordnung, geht ihr Buch mit
    private static volatile System.Runtime.CompilerServices.ConditionalWeakTable<ShroomLore, Book> _books = new();

    private static Book Open() => _books.GetValue(ShroomLore.Here, lore => new Book(lore));

    /// <summary>Ein Text dieser Seite in der eingestellten Sprache. Was ein Wort mit mehreren Bedeutungen hier heißt, sagt die Seite: „Visier“ im Artikel zu Waffen ist nicht das am Helm.</summary>
    public static string Say(LexiconPage page, string text) => KeyTexts.Fill(Lang.Say(text, page.Category == Things ? "Gegenstand" : page.Id));

    /// <summary>Die Artikel zu Themen, in der Reihenfolge der Kategorien.</summary>
    public static IReadOnlyList<LexiconPage> Guides
    {
        get
        {
            var book = Open();
            return book.Written(ref book.Guides, WriteGuides);
        }
    }

    private static IReadOnlyList<LexiconPage> WriteGuides() =>
    [
        .. StartPages(), RulePage(), SettingsPage(), GamepadPage(), SavesPage(), SoundPage(), PhotoPage(), RecordGuide(), .. WorldPages(), .. MapPages(), .. MarkPages(), .. CraftPages(), .. BowyerPages(), .. DecorPages(), .. FirePages(), .. FarmPages(), .. DraftPages(), .. MetalPages(), .. PowerPages(), .. ElectricPages(), .. ModernPages(), .. StoragePages(), .. LifePages(), .. HealPages(),
        .. ContentPacks.All.SelectMany(p => p.Pages()), // Inhaltspakete
    ];

    /// <summary>Alle Seiten: erst die Artikel, dann eine je Gegenstand.</summary>
    public static IReadOnlyList<LexiconPage> Pages
    {
        get
        {
            var book = Open();
            return book.Written(ref book.Pages, () => [.. Guides, .. ItemPages()]);
        }
    }

    public static LexiconPage? Find(string id)
    {
        var book = Open();
        return book.Written(ref book.ById, () => Pages.ToDictionary(p => p.Id)).GetValueOrDefault(id);
    }

    /// <summary>Kennung der Seite zu einem Gegenstand.</summary>
    public static string ItemPageId(ushort item) => $"item:{item}";

    /// <summary>
    /// Wohin die Hilfe zu einem Gegenstand führt: zum ersten Artikel über ihn, sonst auf seine Seite. Was keine eigene Seite hat
    /// (etwa andere Erzgüten), zählt als das, wozu <see cref="ItemFor"/> es rechnet.
    /// </summary>
    public static string HelpFor(ushort item)
    {
        ushort known = ItemFor(item) is var mapped and not 0 ? mapped : item;
        return Guides.FirstOrDefault(p => p.About.Contains(item) || p.About.Contains(known))?.Id ?? ItemPageId(known);
    }
}
