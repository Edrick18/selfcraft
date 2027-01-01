using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was für ein Bild es ist; die Nummern stehen in Spielständen.</summary>
public enum PictureKind : byte { Plate = 0, Instant = 1, Woodcut = 2, Map = 3 }

/// <summary>Was zu einem Bild bekannt ist, ohne seine Punkte. <paramref name="Day"/> ist der Tag der Welt, an dem es entstand.</summary>
public sealed record PictureHead(PictureKind Kind, string Title, string Author, int Day);

/// <summary>Ein Platz in einem Album: welches Bild, als welches Stück (Foto, Druck, Landkarte) und in welcher Druckfarbe.</summary>
public readonly record struct AlbumPage(int Picture, ushort Item, byte Hue);

/// <summary>
/// Alle Bilder und Alben einer Welt. Ein Gegenstand trägt nur die Nummer (<see cref="ItemStack.Extra"/>), aus demselben Bereich wie die Schriftstücke. Die
/// Punkte liegen je Bild in einer eigenen Datei, die sich nie ändert (<see cref="PictureFile"/>); hier stehen nur Titel, Verfasser und Tag. Die Zahl ist
/// begrenzt, für die Welt und je Spieler. Was zu keinem Gegenstand mehr gehört, gibt der Server beim Laden der Welt frei.
/// </summary>
public sealed class PictureStore
{
    /// <summary>So viele Bilder hält eine Welt (rund 24 MB) und so viele davon ein Spieler; ebenso Alben.</summary>
    public const int MaxPictures = 2000, OwnerPictures = 400, MaxAlbums = 512, OwnerAlbums = 64;

    /// <summary>So viele Bilder fasst ein Album.</summary>
    public const int AlbumPages = 32;

    public const int TitleMax = 48;

    /// <summary>So viele Bilder behält der Server im Speicher.</summary>
    private const int Kept = 96;

    private sealed class Entry
    {
        public required PictureHead Head;
        public string Owner = "";
    }

    private sealed class Book
    {
        public string Owner = "";
        public readonly List<AlbumPage> Pages = [];
    }

    private readonly Dictionary<int, Entry> _pictures = [];
    private readonly Dictionary<int, Book> _albums = [];
    private readonly Dictionary<int, byte[]> _data = [];
    private readonly Queue<int> _order = new();

    /// <summary>Wo die Punkte liegen; im Spiel der Ordner der Welt (<see cref="Server.WorldStorage.LoadPicture"/>).</summary>
    public Func<int, byte[]?> Load { get; set; } = _ => null;
    public Action<int, PictureKind, byte[]> Save { get; set; } = (_, _, _) => { };
    public Action<int> Drop { get; set; } = _ => { };

    public int Count => _pictures.Count;
    public int Albums => _albums.Count;

    public PictureHead? Head(int id) => _pictures.GetValueOrDefault(id)?.Head;

    public bool IsOwner(int id, string player) => _pictures.TryGetValue(id, out var e) && e.Owner == player;

    public static int Length(PictureKind kind) => kind == PictureKind.Woodcut ? PictureCodec.CutBytes : PictureCodec.Bytes;

    /// <summary>Die Punkte eines Bilds, oder null, wenn es keines gibt oder seine Datei verloren ist.</summary>
    public byte[]? Data(int id)
    {
        if (!_pictures.TryGetValue(id, out var e)) return null;
        if (_data.TryGetValue(id, out var known)) return known;
        if (Load(id) is not { } data || data.Length != Length(e.Head.Kind)) return null;
        Keep(id, data);
        return data;
    }

    private void Keep(int id, byte[] data)
    {
        if (_data.TryAdd(id, data)) _order.Enqueue(id);
        while (_order.Count > Kept) _data.Remove(_order.Dequeue());
    }

    /// <summary>Darf dieser Spieler noch ein Bild anlegen?</summary>
    public bool HasRoom(string owner) => _pictures.Count < MaxPictures && _pictures.Values.Count(e => e.Owner == owner) < OwnerPictures;

    /// <summary>Gibt die neue Nummer, oder 0, wenn die Welt oder der Anteil des Spielers voll ist oder die Länge nicht stimmt.</summary>
    public int Add(PictureHead head, string owner, byte[] data, Func<int, bool> taken, int wanted = 0)
    {
        if (data.Length != Length(head.Kind) || !HasRoom(owner)) return 0;
        bool free = wanted >= BookStore.FirstId && !_pictures.ContainsKey(wanted) && !_albums.ContainsKey(wanted) && !taken(wanted);
        int id = free ? wanted : Fresh(taken); // aus einer Vorlage behält es seine Nummer: Dasselbe Bild liegt dann auch hier nur einmal
        _pictures[id] = new Entry { Head = head with { Title = WritingText.Line(head.Title, TitleMax), Author = WritingText.Line(head.Author, WritingText.NameMax) }, Owner = owner };
        Save(id, head.Kind, data);
        Keep(id, data);
        return id;
    }

    private int Fresh(Func<int, bool> taken)
    {
        int id;
        do id = Random.Shared.Next(BookStore.FirstId, int.MaxValue);
        while (_pictures.ContainsKey(id) || _albums.ContainsKey(id) || taken(id));
        return id;
    }

    public bool Entitle(int id, string title)
    {
        if (!_pictures.TryGetValue(id, out var e)) return false;
        e.Head = e.Head with { Title = WritingText.Line(title, TitleMax) };
        return true;
    }

    // ---------------- Alben ----------------

    public IReadOnlyList<AlbumPage>? Album(int id) => _albums.GetValueOrDefault(id)?.Pages;

    /// <summary>Ein neues Album, oder 0, wenn es schon zu viele gibt.</summary>
    public int AddAlbum(string owner, Func<int, bool> taken)
    {
        if (_albums.Count >= MaxAlbums || _albums.Values.Count(b => b.Owner == owner) >= OwnerAlbums) return 0;
        int id = Fresh(taken);
        _albums[id] = new Book { Owner = owner };
        return id;
    }

    public bool Glue(int id, AlbumPage page)
    {
        if (!_albums.TryGetValue(id, out var b) || b.Pages.Count >= AlbumPages || !_pictures.ContainsKey(page.Picture) || !StudioIds.FitsAlbum(page.Item)) return false;
        b.Pages.Add(page);
        return true;
    }

    public AlbumPage? Peel(int id, int index)
    {
        if (!_albums.TryGetValue(id, out var b) || index < 0 || index >= b.Pages.Count) return null;
        var page = b.Pages[index];
        b.Pages.RemoveAt(index);
        return page;
    }

    // ---------------- Spielstand ----------------

    /// <summary>
    /// Gibt frei, was nirgends mehr liegt, und sagt, wie viele Bilder. Was in einem benutzten Album klebt, bleibt. <paramref name="files"/> sind die Nummern,
    /// zu denen es Dateien gibt: eine ohne Eintrag bekommt ihn wieder, wenn ein Gegenstand sie noch nennt (Absturz zwischen zwei Dateien), sonst geht sie.
    /// </summary>
    public int KeepOnly(HashSet<int> used, IEnumerable<(int Id, PictureKind Kind)> files)
    {
        foreach (int id in _albums.Keys.Where(a => !used.Contains(a)).ToList()) _albums.Remove(id);
        foreach (var b in _albums.Values) used.UnionWith(b.Pages.Select(p => p.Picture));
        foreach (var (id, kind) in files)
            if (used.Contains(id)) _pictures.TryAdd(id, new Entry { Head = new PictureHead(kind, "", "", 0) });
            else if (!_pictures.ContainsKey(id)) Drop(id);
        var gone = _pictures.Keys.Where(id => !used.Contains(id)).ToList();
        foreach (int id in gone)
        {
            _pictures.Remove(id);
            _data.Remove(id);
            Drop(id);
        }
        return gone.Count;
    }

    public void SaveTo(JsonObject node)
    {
        var list = new JsonArray();
        foreach (var (id, e) in _pictures)
            list.Add(new JsonObject { ["id"] = id, ["kind"] = (int)e.Head.Kind, ["title"] = e.Head.Title, ["author"] = e.Head.Author, ["own"] = e.Owner, ["day"] = e.Head.Day });
        node["pictures"] = list;
        var albums = new JsonArray();
        foreach (var (id, b) in _albums)
            albums.Add(new JsonObject { ["id"] = id, ["own"] = b.Owner, ["pages"] = new JsonArray([.. b.Pages.Select(p => (JsonNode?)new JsonArray(p.Picture, (int)p.Item, (int)p.Hue))]) });
        node["albums"] = albums;
    }

    /// <summary>Ein kaputter Eintrag wird übersprungen. Was aus dem Spielstand kommt, wird wie jede Eingabe geprüft.</summary>
    public void LoadFrom(JsonElement data)
    {
        _pictures.Clear();
        _albums.Clear();
        _data.Clear();
        _order.Clear();
        if (data.ValueKind != JsonValueKind.Object) return;
        static string Text(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        if (data.TryGetProperty("pictures", out var pictures) && pictures.ValueKind == JsonValueKind.Array)
            foreach (var e in pictures.EnumerateArray())
            {
                if (BookStore.Number(e, "id") is not { } no || no < BookStore.FirstId || BookStore.Number(e, "kind") is not { } kind || kind is < 0 or > (int)PictureKind.Map) continue;
                _pictures.TryAdd(no, new Entry
                {
                    Head = new PictureHead((PictureKind)kind, WritingText.Line(Text(e, "title"), TitleMax), WritingText.Line(Text(e, "author"), WritingText.NameMax), BookStore.Number(e, "day") ?? 0),
                    Owner = WritingText.Line(Text(e, "own"), WritingText.NameMax),
                });
            }
        if (!data.TryGetProperty("albums", out var albums) || albums.ValueKind != JsonValueKind.Array) return;
        foreach (var e in albums.EnumerateArray())
        {
            if (BookStore.Number(e, "id") is not { } id || id < BookStore.FirstId) continue;
            var book = new Book { Owner = WritingText.Line(Text(e, "own"), WritingText.NameMax) };
            if (e.TryGetProperty("pages", out var pages) && pages.ValueKind == JsonValueKind.Array)
                foreach (var p in pages.EnumerateArray().Take(AlbumPages))
                    if (p.ValueKind == JsonValueKind.Array && p.GetArrayLength() == 3 && p[0].TryGetInt32(out int pic) && p[1].TryGetInt32(out int item) && p[2].TryGetInt32(out int hue)
                        && _pictures.ContainsKey(pic) && item is > 0 and <= ushort.MaxValue && StudioIds.FitsAlbum((ushort)item))
                        book.Pages.Add(new AlbumPage(pic, (ushort)item, (byte)System.Math.Clamp(hue, 0, Dyes.Count)));
            _albums.TryAdd(id, book);
        }
    }
}

/// <summary>
/// Ein Bild als Datei im Ordner „pictures“ der Welt: Kennung, Art, Punkte, Prüfsumme. Einmal geschrieben ändert sie sich nie, darum dürfen Sicherungen sie
/// verknüpfen wie das Gelände.
/// </summary>
public static class PictureFile
{
    public const string Folder = "pictures", Ending = ".pic";

    private static ReadOnlySpan<byte> Magic => "SCPB"u8;

    public static bool Is(string path) => path.EndsWith(Ending, StringComparison.OrdinalIgnoreCase);

    public static byte[] Pack(PictureKind kind, ReadOnlySpan<byte> data)
    {
        var file = new byte[5 + data.Length + 4];
        Magic.CopyTo(file);
        file[4] = (byte)kind;
        data.CopyTo(file.AsSpan(5));
        BitConverter.TryWriteBytes(file.AsSpan(5 + data.Length), Sum(file.AsSpan(0, 5 + data.Length)));
        return file;
    }

    /// <summary>Art und Punkte; wirft, wenn etwas nicht stimmt.</summary>
    public static (PictureKind Kind, byte[] Data) Unpack(byte[] file)
    {
        if (file.Length < 9 || !file.AsSpan(0, 4).SequenceEqual(Magic) || file[4] > (byte)PictureKind.Map) throw new InvalidDataException("kein Bild");
        var kind = (PictureKind)file[4];
        if (file.Length != 9 + PictureStore.Length(kind)) throw new InvalidDataException("Bild mit falscher Länge");
        if (BitConverter.ToUInt32(file, file.Length - 4) != Sum(file.AsSpan(0, file.Length - 4))) throw new InvalidDataException("Bild beschädigt");
        return (kind, file[5..^4]);
    }

    private static uint Sum(ReadOnlySpan<byte> data)
    {
        uint h = 2166136261;
        foreach (byte b in data) h = (h ^ b) * 16777619;
        return h;
    }
}
