using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Bauwerkzeuge: Was an einer Stelle außer der Blockkennung hängt (Form, Inhalt, Schrift, Decke), auslesen, wegnehmen und wieder hinstellen.
public sealed partial class GameServer
{
    private static readonly Lazy<bool[]> PlainBlocks = new(() =>
    {
        var plain = new bool[ushort.MaxValue + 1];
        for (int i = 0; i <= ushort.MaxValue; i++)
            plain[i] = i == BlockIds.Air || BlockRegistry.Exists((ushort)i) && BlockRegistry.Get((ushort)i).Render == RenderKind.Opaque
                       && !Chiseled.Is((ushort)i) && i != BlockIds.Construct && ContainerRules.KindOf((ushort)i) == ContainerKind.None && !BuildRules.IsPart((ushort)i);
        return plain;
    });

    /// <summary>Luft und ganze Würfel ohne Inhalt: An ihnen hängt höchstens eine Auflage, oder sie verkleiden einen Rahmen.</summary>
    private static bool IsPlain(ushort id) => PlainBlocks.Value[id];

    /// <summary>
    /// Was hier außer der Kennung steht, oder null. Mit <paramref name="reader"/> ist es eine Abschrift für die Zwischenablage: Der Inhalt von Behältern
    /// kommt nur mit, wenn er an sie herandarf, und angefangene Schmiedestücke gibt es nur einmal.
    /// </summary>
    private CellMore? Describe(Chunk chunk, ushort index, BlockPos pos, ushort id, PlayerSession? reader)
    {
        var overlays = chunk.AllOverlays?.GetValueOrDefault(index);
        if (IsPlain(id))
        {
            byte inlay = chunk.Inlays?.GetValueOrDefault(index) ?? (byte)0;
            return overlays is null && inlay == 0 ? null : new CellMore { Overlays = overlays, Inlay = inlay };
        }
        var more = new CellMore
        {
            Shape = chunk.Shapes?.GetValueOrDefault(index),
            Water = chunk.Wet is { } wet && wet.TryGetValue(index, out byte level) ? level : -1,
            Inlay = chunk.Inlays?.GetValueOrDefault(index) ?? 0,
            Overlays = overlays,
            SignPaint = _signPaints.GetValueOrDefault(pos),
            Blanket = _bedBlankets.TryGetValue(pos, out byte hue) ? hue : -1,
        };
        if (_signposts.TryGetValue(pos, out var post)) more = more with { Post = post.Texts, PostPigment = post.Pigment };
        if (_containers.TryGetValue(pos, out var c) && c.Kind == ContainerRules.KindOf(id))
        {
            bool open = reader is null || PlayerMayReach(reader, pos);
            var box = SavedContainer.From(c);
            if (open) more = more with { Box = box, Goods = GoodsIn(c) };
            else if (c.Text.Length > 0) more = more with { Box = new SavedContainer { Kind = box.Kind, Text = box.Text } };
        }
        return more.IsNothing ? null : more;
    }

    /// <summary>Was die Gegenstände in diesem Behälter nur als Nummer tragen.</summary>
    private List<CarriedGoods> GoodsIn(BlockContainer c)
    {
        var goods = new List<CarriedGoods>();
        for (int i = 0; i < c.Slots.Length; i++)
        {
            var s = c.Slots[i];
            if (s.IsEmpty || s.Extra == 0 || !CutoutCheck.HasNumber(s.Id)) continue;
            if (_bags.Inside(s) is { } inside) goods.Add(new() { Slot = i, Inside = SavedContainer.Pack(inside) });
            else if (s.Id == ItemIds.StorageCell && _cells.TryGetValue(s.Extra, out var cell)) goods.Add(new() { Slot = i, Inside = SavedContainer.Pack(cell.Slots) });
            else if (ArmorParts.IsAssembled(s.Id) && _armorBook.Get(s.Extra) is { } parts) goods.Add(new() { Slot = i, Inside = SavedContainer.Pack(parts) });
            else if (GunItems.Of(s.Id) is not null && GunState.Build(s) != 0 && _guns.Of(s) is { } gun)
                goods.Add(new() { Slot = i, Gun = [.. gun.Parts.Select(p => new int[] { p.Item, p.Extra })] });
            else if (StudioIds.HasPicture(s.Id)) { if (PictureGoods(i, s.Extra) is { } picture) goods.Add(picture); }
            else if (s.Id == StudioIds.Album && _pictures.Album(s.Extra) is { } pages)
                goods.Add(new() { Slot = i, Leaves = [.. pages.Select(p => (Page: p, Goods: PictureGoods(0, p.Picture))).Where(p => p.Goods is not null).Select(p =>
                {
                    p.Goods!.Inside = [new() { Id = p.Page.Item, Count = 1, Hue = p.Page.Hue }];
                    return p.Goods;
                })] });
            else if ((WritingIds.IsWritable(s.Id) || StudioIds.HasText(s.Id)) && _books.Get(s.Extra) is { } book)
                goods.Add(new() { Slot = i, Title = book.Title, Pages = [.. book.Pages], Author = book.Author, Transcriber = book.Transcriber });
        }
        return goods;
    }

    private CarriedGoods? PictureGoods(int slot, int id) =>
        _pictures.Head(id) is { } head && _pictures.Data(id) is { } data ? new() { Slot = slot, Title = head.Title, Author = head.Author, Kind = (int)head.Kind, Picture = data, Number = id } : null;

    /// <summary>Die Nummer, unter der dieses Bild hier liegt: dieselbe wie in der Vorlage, wenn es dieselbe Welt ist, sonst eine neue; 0, wenn keines mehr passt.</summary>
    private int PictureFrom(PlayerSession by, CarriedGoods? g)
    {
        if (g?.Picture is not { } data || g.Kind is < 0 or > (int)PictureKind.Map) return 0;
        if (_pictures.Head(g.Number) is { } head && (int)head.Kind == g.Kind && _pictures.Data(g.Number) is { } known && known.AsSpan().SequenceEqual(data)) return g.Number;
        return AddPicture(by, (PictureKind)g.Kind, WritingText.Line(g.Title, PictureStore.TitleMax), data, WritingText.Line(g.Author, WritingText.NameMax), g.Number);
    }

    /// <summary>Der Block verschwindet gleich: Inhalt, Schrift und Decke gehen mit ihm, ohne dass etwas herunterfällt. Fenster darauf gehen zu.</summary>
    private void TakeAway(BlockPos pos, ushort id)
    {
        if (_containers.Remove(pos, out var c))
        {
            CloseViewers(pos);
            foreach (var s in c.Slots) _bags.Forget(s);
            if (c.Text.Length > 0) SendToAll(new SignTextMsg(pos, ""));
        }
        if (_signPaints.ContainsKey(pos)) SetSignPaint(pos, 0);
        ForgetSignpost(pos);
        TakeBlanket(pos);
        DropWork(pos); // ein angefangenes Werkstück am Boden; beim Bauen fällt dabei nichts heraus
        if (Hives.Is(id)) _hiveSites.Remove(pos);
    }

    /// <summary>
    /// Der Block steht wieder: Inhalt, Schrift und Decke dazu. <paramref name="original"/>: Es ist das Ding von vorher (rückgängig), keine Abschrift.
    /// </summary>
    private void PutBack(PlayerSession by, BlockPos pos, CellMore more, bool original)
    {
        ushort id = _world.GetBlock(pos);
        if (more.Box is { } box && ContainerAt(pos) is { } there && (byte)there.Kind == box.Kind && box.ToContainer() is { } c)
        {
            // Zweiteilige Behälter führt eine ihrer Hälften; nach dem Spiegeln ist es vielleicht die andere
            pos = there.Pos;
            c.Pos = pos;
            c.Station = there.Station;
            for (int i = 0; i < c.Slots.Length; i++)
                if (!c.Slots[i].IsEmpty && (CutoutCheck.HasNumber(c.Slots[i].Id) || Forging.IsPiece(c.Slots[i].Id)))
                    c.Slots[i] = Renumbered(by, c.Slots[i], more.Goods.FirstOrDefault(g => g.Slot == i), original);
            _containers[pos] = c;
            if (c.Text.Length > 0) SendToAll(new SignTextMsg(pos, c.Text));
        }
        if (more.SignPaint != 0 && Signs.IsWritable(id)) SetSignPaint(pos, more.SignPaint);
        if (more.Post is { } texts && WritingIds.IsFoot(id) && _signposts.Count < MaxSignposts)
        {
            _signposts[pos] = new SignpostData(texts, more.PostPigment);
            ShapeSignpost(pos, texts);
            SendToAll(new SignpostMsg(pos, (byte)more.PostPigment, texts));
        }
        if (more.Blanket >= 0 && Sleeping.IsFoot(id)) LayBlanket(pos, (byte)more.Blanket);
    }

    /// <summary>Der Gegenstand mit einer Nummer, die in dieser Welt zu seinem Inhalt gehört; ohne Inhalt ein leerer, gewöhnlicher.</summary>
    private ItemStack Renumbered(PlayerSession by, ItemStack s, CarriedGoods? g, bool original)
    {
        if (Forging.IsPiece(s.Id)) return original && _smithPieces.ContainsKey(Forging.PieceId(s)) ? s : ItemStack.Empty;
        if (GunItems.Of(s.Id) is not null)
            return g?.Gun is { } parts ? Fitted(s, GunBuild.Of(s.Id, parts.Select(p => new FittedPart((ushort)System.Math.Clamp(p[0], 0, ushort.MaxValue), p[1])))) ?? GunState.WithBuild(s, 0)
                : GunState.WithBuild(s, 0);
        if (Bags.Of(s.Id) is { } bag) return SavedContainer.Unpack(bag, g?.Inside, _bags)[0] with { Hue = s.Hue };
        if (g is null) return s with { Extra = 0 };
        if (s.Id == ItemIds.StorageCell)
        {
            int key = NewCellKey();
            var store = CellStoreOf(key);
            foreach (var (stack, i) in Loaded(g.Inside).Take(store.Slots.Length).Select((x, i) => (x, i))) store.Slots[i] = stack;
            return s with { Extra = key };
        }
        if (StudioIds.HasPicture(s.Id)) return s with { Extra = PictureFrom(by, g) };
        if (s.Id == StudioIds.Album)
        {
            int album = g.Leaves is { Count: > 0 } ? _pictures.AddAlbum(OwnerName(by), n => _books.Get(n) is not null) : 0;
            if (album != 0)
                foreach (var leaf in g.Leaves!)
                    if (leaf.Inside is [{ } item] && PictureFrom(by, leaf) is not 0 and var no) _pictures.Glue(album, new AlbumPage(no, item.Id, item.Hue));
            return s with { Extra = album };
        }
        if (ArmorParts.IsAssembled(s.Id))
        {
            var worn = Loaded(g.Inside).Where(p => !p.IsEmpty && ArmorParts.IsPart(p.Id)).Select(p => new ItemStack(p.Id, 1, p.Data)).ToArray();
            if (worn.Length == 0) return s with { Extra = 0 };
            int handle = _armorBook.Add(worn);
            SetBuild(handle, worn);
            return s with { Extra = handle };
        }
        var book = new BookText
        {
            Title = WritingText.Line(g.Title, WritingText.TitleMax), Pages = [.. (g.Pages ?? []).Take(WritingText.BookPages).Select(p => WritingText.Page(p))],
            Author = WritingText.Line(g.Author, WritingText.NameMax), Transcriber = WritingText.Line(g.Transcriber, WritingText.NameMax), Owner = WritingText.Line(by.Name, WritingText.NameMax),
        };
        return s with { Extra = book.Empty ? 0 : _books.Same(book) is var same and not 0 ? same : _books.Add(book) };

        static IEnumerable<ItemStack> Loaded(List<SavedContainer.SavedStack>? inside) =>
            (inside ?? []).Select(x => x.Id != 0 && x.Count > 0 && ItemRegistry.Known(x.Id) ? new ItemStack(x.Id, x.Count, x.Data, CutoutCheck.HasNumber(x.Id) ? 0 : x.Extra) { Hue = x.Hue } : ItemStack.Empty);
    }
}
