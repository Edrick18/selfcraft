using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Paket Writing (13): Bücher und Pergament (öffnen, speichern, signieren, abschreiben) und der Wegweiser. Jede Nachricht wird hier geprüft:
// was in der Hand liegt, ob das Schreibzeug in der Nebenhand ist, ob noch nichts signiert ist, Reichweite und Länge.
public sealed partial class GameServer
{
    /// <summary>So viele beschriftete Wegweiser hält eine Welt.</summary>
    private const int MaxSignposts = 4096;

    private readonly BookStore _books = new();
    private readonly Dictionary<BlockPos, SignpostData> _signposts = new();

    /// <summary>Was jeder Spieler schon über Titel weiß (damit es nur einmal geschickt wird).</summary>
    private readonly Dictionary<int, HashSet<int>> _toldBooks = new();

    /// <summary>
    /// Was ein Spieler zum Schreiben schickt: so viele auf einmal, danach so viele in der Sekunde. Ein Buch anzufordern kostet den Frager wenig und den
    /// Server bis zu 120 000 Bytes, ein Wegweiser geht an alle.
    /// </summary>
    private const int WritingBurst = 16, WritingPerSecond = 4;

    private readonly Dictionary<int, (double Left, long At)> _writingBudget = new();

    private bool MayWrite(int player)
    {
        var (left, at) = _writingBudget.TryGetValue(player, out var had) ? had : (WritingBurst, _tickCount);
        left = System.Math.Min(WritingBurst, left + (_tickCount - at) * (double)WritingPerSecond / TicksPerSecond);
        _writingBudget[player] = (left >= 1 ? left - 1 : left, _tickCount);
        return left >= 1;
    }

    internal void WritingReceive(int player, ContentMsg msg)
    {
        if (PlayerById(player) is not { Dead: false } s) return;
        if (msg is StudioMsg studio)
        {
            StudioReceive(s, studio); // Bilder, Kamera und Presse (GameServer.Pictures.cs)
            return;
        }
        if (!MayWrite(player)) return;
        switch (msg)
        {
            case BookOpenMsg m: OpenBook(s, m.Item); break;
            case BookSaveMsg m: SaveBook(s, m); break;
            case BookCopyMsg m: CopyBook(s, m); break;
            case SignpostSaveMsg m: SaveSignpost(s, m); break;
        }
    }

    // ---------------- Bücher ----------------

    private static bool HasInk(PlayerSession s) => s.OffHand is { IsEmpty: false, Id: WritingIds.InkAndQuill };

    /// <summary>Die Nummer des Schriftstücks, oder 0, wenn nichts (mehr) dazu da ist.</summary>
    private int WrittenId(ItemStack held) => held.Extra != 0 && _books.Get(held.Extra) is not null ? held.Extra : 0;

    private void OpenBook(PlayerSession s, ushort item)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || held.Id != item || !WritingIds.IsWritable(item) && !StudioIds.HasText(item)) return;
        int id = WrittenId(held);
        var book = _books.Get(id);
        bool editable = HasInk(s) && WritingIds.IsWritable(item) && book is not { Signed: true };
        if (book is null && !editable) return;
        s.Conn.Send(new BookViewMsg(id, held.Id, book?.Title ?? "", book?.Author ?? "", book?.Transcriber ?? "", editable,
            (byte)WritingIds.PageLimit(held.Id), book?.Pages.ToArray() ?? []));
    }

    private void SaveBook(PlayerSession s, BookSaveMsg m)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || held.Id != m.Item || !WritingIds.IsWritable(held.Id) || !HasInk(s)) return;
        int id = WrittenId(held);
        var old = _books.Get(id);
        if (m.Id != id || old is { Signed: true }) return;
        var book = new BookText
        {
            Title = WritingText.Line(m.Title, WritingText.TitleMax),
            Pages = WritingText.Pages(m.Pages, WritingIds.PageLimit(held.Id)),
            Owner = WritingText.Line(s.Name, WritingText.NameMax),
        };
        if (book.Empty)
        {
            // Alles gelöscht: Das Stück ist wieder leer (leeres kann man nicht signieren)
            if (!m.Sign && old is not null)
            {
                _books.Remove(id);
                SetHeldWriting(s, held, 0);
            }
            return;
        }
        if (m.Sign)
        {
            book.Author = WritingText.Line(s.Name, WritingText.NameMax);
            if (book.Author.Length == 0) book.Author = "?";
        }
        if (old is not null)
        {
            if (!_books.Replace(id, book)) { BooksFull(s); return; }
        }
        else if ((id = _books.Same(book)) == 0 && (id = _books.Add(book)) == 0) { BooksFull(s); return; }
        foreach (var known in _toldBooks.Values) known.Remove(id); // neu nennen
        SetHeldWriting(s, held, id);
        EmitSound(Sound.MapScribble, s.Position + new Vec3d(0, 1.2, 0), 0.7f, m.Sign ? 0.85f : 1f);
    }

    private void BooksFull(PlayerSession s) => s.Conn.Send(new ChatMsg(ChatKind.Reply, "In dieser Welt passt kein weiteres Schriftstück mehr."));

    /// <summary>Das gehaltene Stück bekommt die Nummer; ein Stapel leerer Pergamente gibt dabei eines ab, der Rest geht ins Gepäck.</summary>
    private void SetHeldWriting(PlayerSession s, ItemStack held, int id)
    {
        s.Inventory.SetSlot(s.Inventory.Selected, new ItemStack(held.Id, 1, held.Data, id));
        if (held.Count > 1) GiveOrDrop(s, held.WithCount(held.Count - 1), s.Position, send: false);
        SendInventory(s);
    }

    private void CopyBook(PlayerSession s, BookCopyMsg m)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || !WritingIds.IsWritable(held.Id) || held.Extra != m.Id || _books.Get(m.Id) is not { } source) return;
        if (m.Page >= source.Pages.Count || source.Pages[m.Page].Length == 0) return;
        if (!HasInk(s))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zum Abschreiben braucht es Tinte und Feder in der Nebenhand."));
            return;
        }
        int slot = -1;
        for (int i = 0; i < s.Inventory.Size && slot < 0; i++)
            if (s.Inventory[i] is { IsEmpty: false, Id: WritingIds.Parchment, Extra: 0 }) slot = i;
        if (slot < 0)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zum Abschreiben braucht es ein leeres Pergament im Gepäck."));
            return;
        }
        var copy = new BookText
        {
            Title = source.Title, Pages = [source.Pages[m.Page]], Author = source.Author, Transcriber = WritingText.Line(s.Name, WritingText.NameMax),
        };
        copy.Owner = copy.Transcriber;
        // Dieselbe Seite noch einmal abgeschrieben: derselbe Text, dieselbe Nummer (die Blätter lassen sich dann stapeln, wie in Vintage Story)
        int id = _books.Same(copy);
        if (id == 0 && (id = _books.Add(copy)) == 0) { BooksFull(s); return; }
        s.Inventory.Take(slot, 1);
        GiveOrDrop(s, new ItemStack(WritingIds.Parchment, 1, 0, id), s.Position, send: false);
        SendInventory(s);
        EmitSound(Sound.MapScribble, s.Position + new Vec3d(0, 1.2, 0), 0.7f, 1.1f);
    }

    /// <summary>Alle paar Takte: Titel und Verfasser der Stücke, die der Spieler sieht, und verwaiste Wegweiser.</summary>
    internal void TickWriting()
    {
        TickPictures();
        TickStudio();
        if (_tickCount % (TicksPerSecond / 2) != 0) return;
        if (_books.Count > 0)
            foreach (var s in _players.Values) TellBooks(s);
        if (_tickCount % (TicksPerSecond * 5) == 0) CheckSignposts();
    }

    private void TellBooks(PlayerSession s)
    {
        if (!_toldBooks.TryGetValue(s.Id, out var known)) _toldBooks[s.Id] = known = [];
        List<(int, BookHead)>? news = null;
        void See(ItemStack st)
        {
            if (st.Extra != 0 && (WritingIds.IsWritable(st.Id) || StudioIds.HasText(st.Id)) && _books.Get(st.Extra) is not null && known.Add(st.Extra))
                (news ??= []).Add((st.Extra, _books.Head(st.Extra)));
        }
        for (int i = 0; i < s.Inventory.Size; i++) See(s.Inventory[i]);
        See(s.OffHand);
        See(s.Cursor);
        foreach (var st in s.Grid) See(st);
        foreach (var window in Windows(s))
            foreach (var st in window.Slots) See(st);
        if (news is not null) s.Conn.Send(new BookHeadsMsg(news));
    }

    // ---------------- Wegweiser ----------------

    /// <summary>Der untere Block zu einem Wegweiserteil, oder null.</summary>
    private BlockPos? SignpostFootOf(BlockPos pos, ushort block)
    {
        if (WritingIds.IsFoot(block)) return pos;
        var below = pos.Offset(0, -1, 0);
        return WritingIds.IsTop(block) && WritingIds.IsFoot(_world.GetBlock(below)) ? below : null;
    }

    internal bool WritingUseBlock(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is { } user && StudioUse(user, pos, block, sneak)) return true;
        if (!sneak || !WritingIds.IsSignpost(block) || PlayerById(player) is not { } s || !WritingIds.IsPigment(s.Inventory.SelectedStack.Id)) return false;
        if (SignpostFootOf(pos, block) is not { } foot) return false;
        s.Conn.Send(new SignpostEditMsg(foot, (_signposts.GetValueOrDefault(foot) ?? SignpostData.Blank).Texts));
        return true;
    }

    private void SaveSignpost(PlayerSession s, SignpostSaveMsg m)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || !WritingIds.IsPigment(held.Id) || !(InReach(s, m.Pos) || InReach(s, m.Pos.Offset(0, 1, 0)))) return;
        if (!_world.IsLoaded(m.Pos.X, m.Pos.Y, m.Pos.Z) || !WritingIds.IsFoot(_world.GetBlock(m.Pos))) return;
        var texts = SignpostData.Clean([.. m.Texts]);
        int pigment = WritingIds.Pigment(held.Id);
        var old = _signposts.GetValueOrDefault(m.Pos) ?? SignpostData.Blank;
        if (texts.SequenceEqual(old.Texts) && (pigment == old.Pigment || texts.All(t => t.Length == 0))) return;
        if (texts.All(t => t.Length == 0)) _signposts.Remove(m.Pos);
        else
        {
            if (!_signposts.ContainsKey(m.Pos) && _signposts.Count >= MaxSignposts)
            {
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "In dieser Welt stehen schon zu viele beschriftete Wegweiser."));
                return;
            }
            _signposts[m.Pos] = new SignpostData(texts, pigment);
        }
        ShapeSignpost(m.Pos, texts);
        SendToAll(new SignpostMsg(m.Pos, (byte)pigment, texts));
        EmitSound(Sound.MapScribble, m.Pos.Center, 0.7f, 0.8f);
        if (_rng.NextDouble() < WritingIds.PigmentUsed)
        {
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
        }
    }

    /// <summary>Die Bretter folgen den Texten: Jeder Teil hat die Kennung seiner Kombination.</summary>
    private void ShapeSignpost(BlockPos foot, IReadOnlyList<string> texts)
    {
        ushort low = (ushort)(WritingIds.SignpostFoot + WritingIds.DiagonalMask(texts));
        if (_world.GetBlock(foot) != low) PutSignpostBlock(foot, low);
        var above = foot.Offset(0, 1, 0);
        ushort high = (ushort)(WritingIds.SignpostTop + WritingIds.CardinalMask(texts));
        if (WritingIds.IsTop(_world.GetBlock(above)) && _world.GetBlock(above) != high) PutSignpostBlock(above, high);
    }

    private void PutSignpostBlock(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    /// <summary>Gerade gesetzt (GameServer.Modern.cs): aus dem Gegenstand werden Pfosten unten und oben; ohne Platz darüber kommt er zurück.</summary>
    private void WritingPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!WritingIds.IsSignpost(id)) return;
        var above = pos.Offset(0, 1, 0);
        var over = BlockRegistry.Get(_world.GetBlock(above));
        if (!over.Replaceable || over.Render == RenderKind.Liquid)
        {
            PutSignpostBlock(pos, BlockIds.Air);
            GiveOrDrop(s, new ItemStack(WritingIds.Signpost, 1), pos.Center);
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Wegweiser braucht über sich Platz."));
            return;
        }
        PutSignpostBlock(pos, WritingIds.SignpostFoot);
        PutSignpostBlock(above, WritingIds.SignpostTop);
    }

    /// <summary>Ein Teil ist weg (abgebaut, gesprengt, ohne Halt): Der andere geht mit, und die Texte verschwinden.</summary>
    private void WritingRemoved(BlockPos pos, ushort removed)
    {
        if (WritingIds.IsTop(removed))
        {
            var below = pos.Offset(0, -1, 0);
            if (!WritingIds.IsFoot(_world.GetBlock(below))) return;
            PutSignpostBlock(below, BlockIds.Air);
            ForgetSignpost(below);
        }
        else if (WritingIds.IsSignpost(removed))
        {
            var above = pos.Offset(0, 1, 0);
            if (WritingIds.IsTop(_world.GetBlock(above))) PutSignpostBlock(above, BlockIds.Air);
            ForgetSignpost(pos);
        }
    }

    private void ForgetSignpost(BlockPos pos)
    {
        if (_signposts.Remove(pos)) SendToAll(new SignpostMsg(pos, 0, SignpostData.Empty()));
    }

    /// <summary>Was auf anderem Weg weggekommen ist (Feuer, Werkzeuge der Verwaltung), lässt keine Texte zurück.</summary>
    private void CheckSignposts()
    {
        foreach (var pos in _signposts.Keys.ToList())
        {
            if (!_world.IsLoaded(pos.X, pos.Y, pos.Z) || WritingIds.IsFoot(_world.GetBlock(pos))) continue;
            var above = pos.Offset(0, 1, 0);
            if (WritingIds.IsTop(_world.GetBlock(above))) PutSignpostBlock(above, BlockIds.Air);
            ForgetSignpost(pos);
        }
    }

    // ---------------- Kommen, Gehen, Spielstand ----------------

    internal void WritingJoined(int player)
    {
        if (PlayerById(player) is not { } s) return;
        _toldBooks.Remove(player);
        ForgetPicturesOf(player);
        foreach (var (pos, data) in _signposts) s.Conn.Send(new SignpostMsg(pos, (byte)data.Pigment, data.Texts));
    }

    internal void WritingLeft(int player)
    {
        _toldBooks.Remove(player);
        _writingBudget.Remove(player);
        ForgetPicturesOf(player);
    }

    /// <summary>
    /// Beim Laden der Welt: Was zu keinem Gegenstand mehr gehört (verbrannt, verrottet, verarbeitet), gibt seinen Platz frei. Nur jetzt steht alles, was es
    /// gibt, in den Dateien; im laufenden Spiel kann ein Stück am Mauszeiger, im Raster oder unterwegs sein.
    /// </summary>
    private void FreeUnusedBooks()
    {
        var files = _world.Storage.Pictures();
        if (_books.Count == 0 && _pictures.Count == 0 && _pictures.Albums == 0 && files.Count == 0) return;
        if (BookReferences.Scan(_options.WorldDirectory) is not { } used)
        {
            Write("Schriftstücke: Ein Spielstand ist nicht lesbar, es wird nichts freigegeben.");
            return;
        }
        if (_books.KeepOnly(used) is > 0 and var freed) Write($"{freed} Schriftstücke ohne Gegenstand freigegeben.");
        if (_pictures.KeepOnly(used, files) is > 0 and var faded) Write($"{faded} Bilder ohne Gegenstand freigegeben.");
    }

    internal JsonNode? SaveWritingWorld()
    {
        if (_books.Count == 0 && _signposts.Count == 0 && _pictures.Count == 0 && _pictures.Albums == 0) return null;
        var node = _books.Save();
        _pictures.SaveTo(node);
        var signs = new JsonArray();
        foreach (var (p, d) in _signposts)
            signs.Add(new JsonObject
            {
                ["x"] = p.X, ["y"] = p.Y, ["z"] = p.Z, ["c"] = d.Pigment,
                ["t"] = new JsonArray([.. d.Texts.Select(t => (JsonNode?)JsonValue.Create(t))]),
            });
        node["signs"] = signs;
        return node;
    }

    internal void LoadWritingWorld(JsonElement data)
    {
        _books.Load(data);
        _pictures.LoadFrom(data);
        FreeUnusedBooks();
        _signposts.Clear();
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("signs", out var signs) || signs.ValueKind != JsonValueKind.Array) return;
        foreach (var e in signs.EnumerateArray().Take(MaxSignposts))
        {
            if (BookStore.Number(e, "x") is not { } px || BookStore.Number(e, "y") is not { } py || BookStore.Number(e, "z") is not { } pz) continue;
            int pigment = System.Math.Clamp(BookStore.Number(e, "c") ?? 0, 0, Dyes.Count);
            if (!e.TryGetProperty("t", out var t) || t.ValueKind != JsonValueKind.Array) continue;
            var texts = SignpostData.Clean([.. t.EnumerateArray().Select(l => l.ValueKind == JsonValueKind.String ? l.GetString() : "")]);
            if (texts.Any(l => l.Length > 0)) _signposts[new BlockPos(px, py, pz)] = new SignpostData(texts, pigment);
        }
    }

    // ---------------- Für Tests ----------------

    public BookText? BookForTest(int id)
    {
        BookText? book = null;
        RunOnTick(() => book = _books.Get(id));
        return book;
    }

    public SignpostData? SignpostForTest(BlockPos pos)
    {
        SignpostData? data = null;
        RunOnTick(() => data = _signposts.GetValueOrDefault(pos));
        return data;
    }
}
