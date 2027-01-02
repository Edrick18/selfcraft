using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Paket Writing: Bilder am Server. Ein Bild entsteht im Spiel dessen, der auslöst, denn nur dort wird gemalt. Der Server lässt es sich in Teilen schicken, wenn er
// es erlaubt hat, und nimmt nur unser Format mit fester Länge. Danach gehört es ihm: Er legt es beim Spielstand ab und gibt es jedem, der es sehen will, in
// kleinen Teilen weiter und nur, solange dessen Leitung mitkommt.
public sealed partial class GameServer
{
    /// <summary>So lange hat ein Spiel Zeit, ein erlaubtes Bild zu schicken, und so lange liegt zwischen zwei Aufnahmen desselben Spielers mindestens.</summary>
    private const int PictureTimeout = 15 * TicksPerSecond, PicturePause = TicksPerSecond;

    /// <summary>So viele Teile (je 4 KB) bekommt ein Spieler je Takt, und nur, wenn nicht mehr als so viele Nachrichten an ihn warten.</summary>
    private const int PicturePartsPerTick = 2, PictureBacklog = 64;

    /// <summary>So viele Bilder darf ein Spieler gleichzeitig bestellt haben.</summary>
    private const int PictureOrders = 64;

    private sealed class Exposure
    {
        public required int Token;
        public required PictureUse Use;
        public BlockPos Pos;
        public long Until;
        public int Got;
        public readonly byte[] Data = new byte[PictureCodec.Bytes];
    }

    private readonly PictureStore _pictures = new();
    private readonly Dictionary<int, Exposure> _exposures = [];
    private readonly Dictionary<int, long> _lastExposure = [];
    private readonly Dictionary<int, Queue<(int Id, int Part)>> _pictureOrders = [];
    private readonly Dictionary<int, HashSet<int>> _toldPictures = [];

    /// <summary>Alles rund um Bilder, Alben, Kamera und Presse; Häufiges hat eigene Grenzen, der Rest zählt zum Schreiben (<see cref="MayWrite"/>).</summary>
    private void StudioReceive(PlayerSession s, StudioMsg msg)
    {
        switch (msg)
        {
            case PicturePartMsg m: TakePicturePart(s, m); return;
            case PictureWantMsg m: OrderPictures(s, m.Ids); return;
            case StudioWorkMsg m: WorkStudio(s, m.Pos); return;
            case SheetTextMsg m: TellSheetText(s, m.Id); return;
        }
        if (!MayWrite(s.Id) || Spectating(s)) return;
        switch (msg)
        {
            case PictureAskMsg m: AskPicture(s, m); break;
            case SheetPinMsg m: PinSheet(s, m.Pos, m.Face); break;
            case PictureTitleMsg m: EntitlePicture(s, m); break;
            case WoodcutMsg m: FinishWoodcut(s, m); break;
            case AlbumDoMsg m: UseAlbum(s, m); break;
        }
    }

    // ---------------- Aufnehmen ----------------

    private void AskPicture(PlayerSession s, PictureAskMsg m)
    {
        void No(string why)
        {
            if (why.Length > 0) Reply(s, why);
            s.Conn.Send(new PictureGoMsg(0));
        }
        if (_lastExposure.TryGetValue(s.Id, out long last) && _tickCount - last < PicturePause) { No(""); return; }
        if (m.Use == PictureUse.Instant && LoadsFilm(s)) { _lastExposure[s.Id] = _tickCount; No(""); return; }
        if (!ReadyFor(s, m.Use, m.Pos, out string why)) { No(why); return; }
        if (!_pictures.HasRoom(OwnerName(s))) { No("Du hast schon so viele Bilder aufgenommen, wie in diese Welt passen."); return; }
        var e = _exposures[s.Id] = new Exposure { Token = Random.Shared.Next(1, int.MaxValue), Use = m.Use, Pos = m.Pos, Until = _tickCount + PictureTimeout };
        _lastExposure[s.Id] = _tickCount;
        s.Conn.Send(new PictureGoMsg(e.Token));
        if (m.Use == PictureUse.Map) EmitSound(Sound.MapScribble, s.Position + new Vec3d(0, 1.2, 0), 0.7f, 0.9f);
        else EmitSound(Sound.ShutterClick, m.Use == PictureUse.Plate ? m.Pos.Center + new Vec3d(0, 1, 0) : s.Position + new Vec3d(0, 1.5, 0), 0.9f, m.Use == PictureUse.Plate ? 0.8f : 1.1f);
    }

    /// <summary>Die leere Sofortbildkamera in der Hand nimmt sich eine Packung Film aus dem Gepäck.</summary>
    private bool LoadsFilm(PlayerSession s)
    {
        var camera = s.Inventory.SelectedStack;
        if (camera.Id != StudioIds.InstantCamera || camera.Extra > 0) return false;
        for (int i = 0; i < s.Inventory.Size; i++)
        {
            if (s.Inventory[i].Id != StudioIds.InstantFilm) continue;
            s.Inventory.Take(i, 1);
            s.Inventory.SetSlot(s.Inventory.Selected, camera with { Extra = StudioIds.FilmShots });
            SendInventory(s);
            EmitSound(Sound.ToolLoad, s.Position + new Vec3d(0, 1.3, 0), 0.7f, 1.2f);
            return true;
        }
        return false;
    }

    private static string OwnerName(PlayerSession s) => WritingText.Line(s.Name, WritingText.NameMax);

    /// <summary>Hat dieser Spieler, was die Aufnahme braucht? Wird vor dem Schicken und noch einmal vor dem Ablegen gefragt.</summary>
    private bool ReadyFor(PlayerSession s, PictureUse use, BlockPos pos, out string why)
    {
        why = "";
        var held = s.Inventory.SelectedStack;
        switch (use)
        {
            case PictureUse.Plate:
                if (!InReach(s, pos) || !StudioIds.IsWorks(_world.GetBlock(pos), StudioPart.PlateCamera) || ContainerAt(pos) is not { } c) return false;
                if (c.Slots[StudioWorks.Work].Id == StudioIds.Plate) return true;
                why = c.Slots[StudioWorks.Work].IsEmpty ? "In der Kamera steckt keine Platte." : "Diese Platte ist schon belichtet.";
                return false;
            case PictureUse.Instant:
                if (held.Id != StudioIds.InstantCamera) return false;
                if (held.Extra > 0) return true;
                why = "In der Kamera ist kein Film.";
                return false;
            default:
                if (held is not { IsEmpty: false, Id: WritingIds.Parchment, Extra: 0 }) why = "Eine Landkarte zeichnet man auf leeres Pergament in der Hand.";
                else if (!HasInk(s)) why = "Zum Zeichnen braucht es Tinte und Feder in der Nebenhand.";
                return why.Length == 0;
        }
    }

    private void TakePicturePart(PlayerSession s, PicturePartMsg m)
    {
        if (!_exposures.TryGetValue(s.Id, out var e) || e.Token != m.Token) return; // nie erlaubt oder abgelaufen
        int want = System.Math.Min(PicturePartMsg.Size, e.Data.Length - e.Got);
        if (m.Part * PicturePartMsg.Size != e.Got || m.Data.Length != want)
        {
            _exposures.Remove(s.Id); // nicht der Reihe nach oder nicht in unserer Länge: das ganze Bild verfällt
            return;
        }
        m.Data.CopyTo(e.Data, e.Got);
        e.Got += want;
        if (e.Got < e.Data.Length) return;
        _exposures.Remove(s.Id);
        if (!ReadyFor(s, e.Use, e.Pos, out string why))
        {
            if (why.Length > 0) Reply(s, why);
            return;
        }
        var (kind, data) = e.Use switch
        {
            PictureUse.Plate => (PictureKind.Plate, PictureCodec.Toned(e.Data)),
            PictureUse.Instant => (PictureKind.Instant, e.Data),
            _ => (PictureKind.Map, e.Data),
        };
        int id = AddPicture(s, kind, "", data);
        if (id == 0) return;
        if (e.Use == PictureUse.Plate)
        {
            var c = ContainerAt(e.Pos)!;
            c.Slots[StudioWorks.Work] = new ItemStack(StudioIds.Exposed, 1, 0, id);
            ShowStudio(c);
            return;
        }
        var held = s.Inventory.SelectedStack;
        if (e.Use == PictureUse.Instant)
        {
            s.Inventory.SetSlot(s.Inventory.Selected, held with { Extra = held.Extra - 1 });
            GiveOrDrop(s, new ItemStack(StudioIds.Photo, 1, 0, id), s.Position + new Vec3d(0, 1.2, 0), send: false);
            EmitSound(Sound.PhotoEject, s.Position + new Vec3d(0, 1.3, 0), 0.8f);
        }
        else
        {
            s.Inventory.Take(s.Inventory.Selected, 1);
            GiveOrDrop(s, new ItemStack(StudioIds.Map, 1, 0, id), s.Position, send: false);
        }
        SendInventory(s);
    }

    private int AddPicture(PlayerSession s, PictureKind kind, string title, byte[] data, string? author = null, int wanted = 0)
    {
        string name = OwnerName(s);
        int id = _pictures.Add(new PictureHead(kind, title, author is { Length: > 0 } ? author : name.Length > 0 ? name : "?", _calendar.Day), name, data, n => _books.Get(n) is not null, wanted);
        if (id == 0) Reply(s, "In dieser Welt passt kein weiteres Bild mehr.");
        return id;
    }

    // ---------------- Verteilen ----------------

    private void OrderPictures(PlayerSession s, IReadOnlyList<int> ids)
    {
        if (!_pictureOrders.TryGetValue(s.Id, out var orders)) _pictureOrders[s.Id] = orders = new();
        foreach (int id in ids)
            if (orders.Count < PictureOrders && !orders.Any(o => o.Id == id)) orders.Enqueue((id, 0));
    }

    /// <summary>Jeden Takt: ein paar Teile an jeden, der wartet; wer langsam ist, wartet länger, und niemand sonst merkt es.</summary>
    private void SendPictures()
    {
        foreach (var (player, orders) in _pictureOrders)
        {
            if (orders.Count == 0 || PlayerById(player) is not { } s) continue;
            for (int k = 0; k < PicturePartsPerTick && orders.Count > 0 && s.Conn.PendingSends < PictureBacklog && !s.Conn.Clogged; k++)
            {
                var (id, part) = orders.Peek();
                if (_pictures.Data(id) is not { } data)
                {
                    orders.Dequeue();
                    s.Conn.Send(new PictureDataMsg(id, 0, 0, []));
                    continue;
                }
                if (part == 0 && _pictures.Head(id) is { } head) s.Conn.Send(new PictureHeadsMsg([(id, head)]));
                int parts = (data.Length + PicturePartMsg.Size - 1) / PicturePartMsg.Size, from = part * PicturePartMsg.Size;
                s.Conn.Send(new PictureDataMsg(id, (byte)part, (byte)parts, data[from..System.Math.Min(data.Length, from + PicturePartMsg.Size)]));
                orders.Dequeue();
                if (part + 1 >= parts) continue;
                // das angefangene Bild zuerst zu Ende
                var rest = orders.ToArray();
                orders.Clear();
                orders.Enqueue((id, part + 1));
                foreach (var o in rest) orders.Enqueue(o);
            }
        }
    }

    private void TellSheetText(PlayerSession s, int id)
    {
        if (!MayOrderText(s.Id)) return;
        s.Conn.Send(_books.Get(id) is { Signed: true } b ? new SheetTextMsg(id, b.Title, b.Author, b.Pages.FirstOrDefault() ?? "") : new SheetTextMsg(id, "", "", ""));
    }

    private readonly Dictionary<int, (double Left, long At)> _textBudget = [];

    /// <summary>Ein Raum voller Flugblätter darf auf einmal fragen, danach zwanzig in der Sekunde.</summary>
    private bool MayOrderText(int player)
    {
        const double burst = 200;
        var (left, at) = _textBudget.TryGetValue(player, out var had) ? had : (burst, _tickCount);
        left = System.Math.Min(burst, left + (_tickCount - at) * 20.0 / TicksPerSecond);
        _textBudget[player] = (left >= 1 ? left - 1 : left, _tickCount);
        return left >= 1;
    }

    /// <summary>Wie <see cref="TellBooks"/>: Titel der Bilder, die ein Spieler bei sich oder im Fenster hat.</summary>
    private void TellPictures(PlayerSession s)
    {
        if (!_toldPictures.TryGetValue(s.Id, out var known)) _toldPictures[s.Id] = known = [];
        List<(int, PictureHead)>? news = null;
        void See(ItemStack st)
        {
            if (st.Extra != 0 && StudioIds.HasPicture(st.Id) && _pictures.Head(st.Extra) is { } head && known.Add(st.Extra)) (news ??= []).Add((st.Extra, head));
        }
        for (int i = 0; i < s.Inventory.Size; i++) See(s.Inventory[i]);
        See(s.OffHand);
        See(s.Cursor);
        foreach (var window in Windows(s))
            foreach (var st in window.Slots) See(st);
        if (news is not null) s.Conn.Send(new PictureHeadsMsg(news));
    }

    // ---------------- Beschriften, Holzschnitt, Album ----------------

    private void EntitlePicture(PlayerSession s, PictureTitleMsg m)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || !StudioIds.HasPicture(held.Id) || held.Extra != m.Id || _pictures.Head(m.Id) is not { } head) return;
        if (!HasInk(s)) { Reply(s, "Zum Beschriften braucht es Tinte und Feder in der Nebenhand."); return; }
        if (head.Title.Length > 0 && !_pictures.IsOwner(m.Id, OwnerName(s))) { Reply(s, "Dieses Bild hat schon einen Titel."); return; }
        if (!_pictures.Entitle(m.Id, m.Title)) return;
        foreach (var known in _toldPictures.Values) known.Remove(m.Id); // neu nennen
        SendToAll(new PictureHeadsMsg([(m.Id, _pictures.Head(m.Id)!)]));
        EmitSound(Sound.MapScribble, s.Position + new Vec3d(0, 1.2, 0), 0.7f);
    }

    /// <summary>Messer oder Meißel zum Schneiden, in der Nebenhand oder im Gepäck; das Feld, -1 für die Nebenhand, null: keines da.</summary>
    private static int? CarvingTool(PlayerSession s)
    {
        static bool Cuts(ItemStack st) => !st.IsEmpty && ItemRegistry.Get(st.Id).Tool is { Kind: ToolKind.Knife or ToolKind.Chisel };
        if (Cuts(s.OffHand)) return -1;
        for (int i = 0; i < s.Inventory.Size; i++)
            if (Cuts(s.Inventory[i])) return i;
        return null;
    }

    private void FinishWoodcut(PlayerSession s, WoodcutMsg m)
    {
        if (s.Inventory.SelectedStack.Id != StudioIds.WoodBlock || !PictureCodec.IsCarved(m.Cut)) return;
        if (CarvingTool(s) is null) { Reply(s, "Zum Schneiden braucht es ein Messer oder einen Meißel."); return; }
        int id = AddPicture(s, PictureKind.Woodcut, WritingText.Line(m.Title, PictureStore.TitleMax), m.Cut);
        if (id == 0) return;
        s.Inventory.Take(s.Inventory.Selected, 1);
        GiveOrDrop(s, new ItemStack(StudioIds.Woodcut, 1, 0, id), s.Position, send: false);
        SendInventory(s);
        EmitSound(Sound.CraftWork, s.Position + new Vec3d(0, 1, 0), 0.8f, 1.2f);
    }

    private void UseAlbum(PlayerSession s, AlbumDoMsg m)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Id != StudioIds.Album) return;
        int id = held.Extra;
        if (m.Deed == AlbumDeed.Glue)
        {
            if (m.Index < 0 || m.Index >= s.Inventory.Size || s.Inventory[m.Index] is not { IsEmpty: false } st || !StudioIds.FitsAlbum(st.Id) || st.Extra == 0) return;
            if (_pictures.Album(id) is null)
            {
                id = _pictures.AddAlbum(OwnerName(s), n => _books.Get(n) is not null);
                if (id == 0) { Reply(s, "In dieser Welt passt kein weiteres Album mehr."); return; }
                s.Inventory.SetSlot(s.Inventory.Selected, held with { Extra = id });
            }
            if (!_pictures.Glue(id, new AlbumPage(st.Extra, st.Id, st.Hue))) { Reply(s, "Das Album ist voll."); return; }
            s.Inventory.Take(m.Index, 1);
            SendInventory(s);
            EmitSound(Sound.PageTurn, s.Position + new Vec3d(0, 1.2, 0), 0.7f, 1.2f);
        }
        else if (m.Deed == AlbumDeed.Peel && _pictures.Peel(id, m.Index) is { } page)
        {
            GiveOrDrop(s, new ItemStack(page.Item, 1, 0, page.Picture) { Hue = page.Hue }, s.Position + new Vec3d(0, 1, 0));
            EmitSound(Sound.PageTurn, s.Position + new Vec3d(0, 1.2, 0), 0.7f, 0.9f);
        }
        s.Conn.Send(new AlbumMsg([.. _pictures.Album(id) ?? []]));
    }

    // ---------------- Takt, Kommen und Gehen, Spielstand ----------------

    private void TickPictures()
    {
        SendPictures();
        if (_exposures.Count > 0)
            foreach (var (player, e) in _exposures.ToList())
                if (_tickCount > e.Until) _exposures.Remove(player);
        if (_tickCount % (TicksPerSecond / 2) == 0 && _pictures.Count > 0)
            foreach (var s in _players.Values) TellPictures(s);
    }

    private void ForgetPicturesOf(int player)
    {
        _exposures.Remove(player);
        _lastExposure.Remove(player);
        _pictureOrders.Remove(player);
        _toldPictures.Remove(player);
        _textBudget.Remove(player);
    }

    private void ConnectPictures()
    {
        _pictures.Load = id => _world.Storage.LoadPicture(id);
        _pictures.Save = (id, kind, data) => _world.Storage.SavePicture(id, kind, data);
        _pictures.Drop = id => _world.Storage.DropPicture(id);
    }

    // ---------------- Für Tests ----------------

    public int AddPictureForTest(PictureKind kind, byte[] data, string title = "", string owner = "")
    {
        int id = 0;
        RunOnTick(() => id = _pictures.Add(new PictureHead(kind, title, owner, 0), owner, data, n => _books.Get(n) is not null));
        return id;
    }

    public (PictureHead? Head, byte[]? Data) PictureForTest(int id)
    {
        (PictureHead?, byte[]?) found = default;
        RunOnTick(() => found = (_pictures.Head(id), _pictures.Data(id)));
        return found;
    }

    public AlbumPage[] AlbumForTest(int id)
    {
        AlbumPage[] pages = [];
        RunOnTick(() => pages = [.. _pictures.Album(id) ?? []]);
        return pages;
    }

    /// <summary>Ein Album mit diesen Bildern; die Nummer.</summary>
    public int AddAlbumForTest(string owner, params AlbumPage[] pages)
    {
        int id = 0;
        RunOnTick(() =>
        {
            id = _pictures.AddAlbum(owner, n => _books.Get(n) is not null);
            foreach (var p in pages) _pictures.Glue(id, p);
        });
        return id;
    }

    public (int Pictures, int Albums) PictureCountForTest()
    {
        (int, int) n = default;
        RunOnTick(() => n = (_pictures.Count, _pictures.Albums));
        return n;
    }

    /// <summary>Ein signierter Text, wie ihn ein Spieler geschrieben hätte; die Nummer.</summary>
    public int AddBookForTest(string title, string author, params string[] pages)
    {
        int id = 0;
        RunOnTick(() => id = _books.Add(new BookText { Title = title, Author = author, Owner = author, Pages = [.. pages] }));
        return id;
    }
}
