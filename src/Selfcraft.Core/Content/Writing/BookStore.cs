using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Was in einem Buch oder auf einem Pergament steht. Die Nummer steckt im <see cref="ItemStack.Extra"/> des Gegenstands.</summary>
public sealed class BookText
{
    public string Title = "";
    public List<string> Pages = [];

    /// <summary>Wer signiert hat (leer: niemand, dann darf man weiterschreiben) und wer diese Abschrift angefertigt hat.</summary>
    public string Author = "", Transcriber = "";

    /// <summary>Wer es zuletzt geschrieben oder abgeschrieben hat: Auf seinen Anteil zählt es (<see cref="BookStore.OwnerRunes"/>).</summary>
    public string Owner = "";

    /// <summary>Für die Anzeige und zum Lesen dasselbe?</summary>
    public bool SameAs(BookText o) => Title == o.Title && Author == o.Author && Transcriber == o.Transcriber && Pages.SequenceEqual(o.Pages);

    public bool Signed => Author.Length > 0;

    public int Runes => WritingText.Runes(Title) + Pages.Sum(WritingText.Runes);

    public bool Empty => Title.Length == 0 && Pages.All(p => p.Length == 0);
}

/// <summary>Kurz für die Anzeige: was der Gegenstand unter der Maus zeigt.</summary>
public readonly record struct BookHead(string Title, string Author, string Transcriber);

/// <summary>
/// Alle Schriftstücke einer Welt, nach Nummer. Die Zahl der Stücke und der Zeichen ist begrenzt, damit ein Spielstand nicht ohne Ende wachsen kann, und
/// je Spieler noch einmal, damit nicht einer allein die Welt füllt. Was zu keinem Gegenstand mehr gehört, gibt der Server beim Laden der Welt frei
/// (<see cref="BookReferences"/>).
/// </summary>
public sealed class BookStore
{
    public const int MaxBooks = 4096, MaxRunes = 4_000_000;

    /// <summary>So viel davon darf auf einen Spieler entfallen (<see cref="BookText.Owner"/>).</summary>
    public const int OwnerBooks = 512, OwnerRunes = 1_000_000;

    /// <summary>
    /// Ab hier liegen die Nummern, und sie sind gewürfelt: So wird keine ein zweites Mal vergeben, auch wenn die Welt nach einem Absturz auf einen älteren
    /// Stand zurückfällt, und in den Spielstand-Dateien sind sie nicht mit Mengen oder Orten zu verwechseln.
    /// </summary>
    public const int FirstId = 1 << 30;

    private readonly Dictionary<int, BookText> _books = new();
    private long _runes;

    public int Count => _books.Count;

    public BookText? Get(int id) => _books.GetValueOrDefault(id);

    /// <summary>Die Nummer eines gleichen signierten Stücks, oder 0. Signiertes ändert niemand mehr, darum teilen sich Gleiche eine Nummer.</summary>
    public int Same(BookText book) => book.Signed ? _books.FirstOrDefault(b => b.Value.SameAs(book)).Key : 0;

    /// <summary>Gibt die neue Nummer, oder 0, wenn die Welt oder der Anteil des Spielers voll ist.</summary>
    public int Add(BookText book)
    {
        if (_books.Count >= MaxBooks || _runes + book.Runes > MaxRunes || !WithinShare(book, 0)) return 0;
        int id;
        do id = Random.Shared.Next(FirstId, int.MaxValue);
        while (_books.ContainsKey(id));
        _books[id] = book;
        _runes += book.Runes;
        return id;
    }

    /// <summary>Ersetzt den Inhalt; false, wenn es zu viel würde oder die Nummer unbekannt ist. Kürzer werden darf ein Stück immer.</summary>
    public bool Replace(int id, BookText book)
    {
        if (!_books.TryGetValue(id, out var old)) return false;
        if (book.Runes > old.Runes && (_runes - old.Runes + book.Runes > MaxRunes || !WithinShare(book, id))) return false;
        _runes += book.Runes - old.Runes;
        _books[id] = book;
        return true;
    }

    private bool WithinShare(BookText book, int replacing)
    {
        if (book.Owner.Length == 0) return true;
        int count = 0;
        long runes = book.Runes;
        foreach (var (id, b) in _books)
            if (id != replacing && b.Owner == book.Owner)
            {
                count++;
                runes += b.Runes;
            }
        return count < OwnerBooks && runes <= OwnerRunes;
    }

    public void Remove(int id)
    {
        if (_books.Remove(id, out var old)) _runes -= old.Runes;
    }

    /// <summary>Gibt alle Stücke frei, deren Nummer nicht in <paramref name="used"/> steht, und sagt, wie viele.</summary>
    public int KeepOnly(IReadOnlySet<int> used)
    {
        var gone = _books.Keys.Where(id => !used.Contains(id)).ToList();
        foreach (int id in gone) Remove(id);
        return gone.Count;
    }

    public BookHead Head(int id) => Get(id) is { } b ? new BookHead(b.Title, b.Author, b.Transcriber) : default;

    public JsonObject Save()
    {
        var list = new JsonArray();
        foreach (var (id, b) in _books)
            list.Add(new JsonObject
            {
                ["id"] = id, ["title"] = b.Title, ["author"] = b.Author, ["by"] = b.Transcriber, ["own"] = b.Owner,
                ["pages"] = new JsonArray([.. b.Pages.Select(p => (JsonNode?)JsonValue.Create(p))]),
            });
        return new JsonObject { ["books"] = list };
    }

    /// <summary>Ein kaputter Eintrag wird übersprungen, die anderen bleiben. Was aus dem Spielstand kommt, wird wie jede Eingabe geprüft.</summary>
    public void Load(JsonElement data)
    {
        _books.Clear();
        _runes = 0;
        if (data.ValueKind != JsonValueKind.Object) return;
        if (data.TryGetProperty("books", out var books) && books.ValueKind == JsonValueKind.Array)
            foreach (var e in books.EnumerateArray())
            {
                if (Number(e, "id") is not { } id || id <= 0) continue;
                var book = new BookText
                {
                    Title = WritingText.Line(Text(e, "title"), WritingText.TitleMax),
                    Author = WritingText.Line(Text(e, "author"), WritingText.NameMax),
                    Transcriber = WritingText.Line(Text(e, "by"), WritingText.NameMax),
                    Owner = WritingText.Line(Text(e, "own"), WritingText.NameMax),
                };
                if (e.TryGetProperty("pages", out var pages) && pages.ValueKind == JsonValueKind.Array)
                    book.Pages = WritingText.Pages(pages.EnumerateArray().Select(p => p.ValueKind == JsonValueKind.String ? p.GetString() : ""), WritingText.BookPages);
                if (_books.TryAdd(id, book)) _runes += book.Runes;
            }
    }

    /// <summary>Eine ganze Zahl, oder null, wenn dort keine steht (ein Spielstand kann beschädigt sein).</summary>
    internal static int? Number(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : null;

    private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
