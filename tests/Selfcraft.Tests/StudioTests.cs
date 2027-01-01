using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kamera, Dunkelkammer, Pressen und Bilder (Paket Writing): das Format, die Ablage, der Weg übers Netz und alles, was man in der Welt damit tut.</summary>
public static class StudioTests
{
    private const int Slow = 60000;

    private static ItemStack S(ushort id, int count = 1, int extra = 0) => new(id, count, 0, extra);

    /// <summary>Ein Bild, das man wiedererkennt: blau nach oben, rot nach rechts.</summary>
    private static byte[] Scene(int seed = 0)
    {
        var rgb = new byte[PictureCodec.Wide * PictureCodec.High * 3];
        for (int y = 0; y < PictureCodec.High; y++)
            for (int x = 0; x < PictureCodec.Wide; x++)
            {
                int at = (y * PictureCodec.Wide + x) * 3;
                (rgb[at], rgb[at + 1], rgb[at + 2]) = ((byte)(x * 255 / PictureCodec.Wide), (byte)((x / 24 + y / 24 + seed) % 2 * 120 + 40), (byte)(255 - y * 255 / PictureCodec.High));
            }
        return rgb;
    }

    private static byte[] Carving()
    {
        var cut = new byte[PictureCodec.CutBytes];
        for (int y = 0; y < PictureCodec.CutHigh; y++)
            for (int x = 0; x < PictureCodec.CutWide; x++)
                PictureCodec.SetCut(cut, x, y, (x - 48) * (x - 48) + (y - 32) * (y - 32) < 400);
        return cut;
    }

    private static T? Last<T>(BagServerTests.Game g) where T : ContentMsg => g.Events.OfType<ClientEvent.ContentNews>().Select(e => e.Msg).OfType<T>().LastOrDefault();

    // ---------------- Format und Ablage ----------------

    [Test]
    public static void PicturesKeepTheirLengthAndLook()
    {
        var rgb = Scene();
        var data = PictureCodec.Encode(rgb);
        Assert.Equal(PictureCodec.Bytes, data.Length, "immer gleich lang");
        var back = PictureCodec.Decode(data);
        double off = Enumerable.Range(0, rgb.Length).Average(i => Math.Abs(rgb[i] - back[i]));
        Assert.True(off < 8, $"das Bild bleibt erkennbar, im Mittel {off:0.0} daneben");

        var gray = PictureCodec.Decode(PictureCodec.Toned(data));
        for (int i = 0; i < gray.Length; i += 3)
            if (gray[i] + 10 < gray[i + 1] || gray[i + 1] + 10 < gray[i + 2]) throw new Exception($"auf der Platte ist Farbe: {gray[i]} {gray[i + 1]} {gray[i + 2]}");

        var noise = new byte[PictureCodec.Bytes];
        new Random(7).NextBytes(noise);
        Assert.Equal(PictureCodec.Wide * PictureCodec.High * 3, PictureCodec.Decode(noise).Length, "auch Unsinn mit richtiger Länge ist ein Bild");
        PictureCodec.Toned(noise);

        var cut = Carving();
        Assert.True(PictureCodec.IsCarved(cut) && PictureCodec.CutAt(cut, 48, 32) && !PictureCodec.CutAt(cut, 2, 2), "Holzschnitt");
        Assert.True(!PictureCodec.IsCarved(new byte[PictureCodec.CutBytes]) && !PictureCodec.IsCarved([.. Enumerable.Repeat((byte)255, PictureCodec.CutBytes)]), "leer und unberührt zählen nicht");
        Assert.True(PictureCodec.Trace(rgb).Length == PictureCodec.CutBytes && PictureCodec.IsCarved(PictureCodec.Trace(rgb)), "ein Foto lässt sich übertragen");
        foreach (var look in Enum.GetValues<PictureLook>())
            foreach (var d in new[] { data, cut })
                Assert.Equal(PictureCodec.Wide * PictureCodec.High * 3, PictureCodec.Show(d, look, 3).Length, $"{look}");
    }

    [Test]
    public static void DamagedFilesAreNoPictures()
    {
        var data = PictureCodec.Encode(Scene());
        var file = PictureFile.Pack(PictureKind.Instant, data);
        var (kind, back) = PictureFile.Unpack(file);
        Assert.True(kind == PictureKind.Instant && back.SequenceEqual(data), "hin und zurück");
        void Bad(Action<List<byte>> how, string what)
        {
            var broken = file.ToList();
            how(broken);
            try { PictureFile.Unpack([.. broken]); }
            catch (InvalidDataException) { return; }
            throw new Exception(what + " fällt nicht auf");
        }
        Bad(b => b[0] = 0, "andere Kennung");
        Bad(b => b[4] = 99, "unbekannte Art");
        Bad(b => b[4] = (byte)PictureKind.Woodcut, "falsche Art");
        Bad(b => b[500] ^= 1, "gekipptes Bit");
        Bad(b => b.RemoveRange(900, 100), "abgeschnitten");
        Bad(b => b.Clear(), "leere Datei");
    }

    [Test]
    public static void TheStoreHasLimitsAndForgetsWhatNobodyOwns()
    {
        var store = new PictureStore();
        var files = new Dictionary<int, PictureKind>();
        store.Save = (id, kind, _) => files[id] = kind;
        store.Drop = id => files.Remove(id);
        var cut = Carving();
        int Add(string owner) => store.Add(new PictureHead(PictureKind.Woodcut, "Titel\nzweite Zeile", owner, 3), owner, cut, _ => false);
        Assert.Equal(0, store.Add(new PictureHead(PictureKind.Plate, "", "A", 0), "A", new byte[100], _ => false), "falsche Länge");
        int first = Add("A");
        Assert.True(first != 0 && store.Head(first)!.Title == "Titel zweite Zeile", "Titel gereinigt");
        for (int i = 1; i < PictureStore.OwnerPictures; i++) Add("A");
        Assert.True(!store.HasRoom("A") && Add("A") == 0, "mehr darf einer nicht");
        int other = Add("B");
        Assert.True(other != 0, "ein anderer schon");
        for (int k = 0; store.Count < PictureStore.MaxPictures; k++) if (Add("C" + k / PictureStore.OwnerPictures) == 0) throw new Exception("zu früh voll");
        Assert.Equal(0, Add("D"), "die Welt ist voll");

        int album = store.AddAlbum("A", _ => false);
        for (int i = 0; i < PictureStore.AlbumPages; i++) Assert.True(store.Glue(album, new AlbumPage(other, StudioIds.Print, 2)), "klebt");
        Assert.True(!store.Glue(album, new AlbumPage(other, StudioIds.Print, 0)) && !store.Glue(album, new AlbumPage(other, StudioIds.Poster, 0)), "voll, und Plakate passen nie");
        Assert.True(!store.IsOwner(first, "B") && store.IsOwner(first, "A"), "wem es gehört");

        // Speichern und laden, dann aufräumen: Behalten wird, was im Gepäck ist oder in einem benutzten Album klebt
        var node = new JsonObject();
        store.SaveTo(node);
        var loaded = new PictureStore { Drop = id => files.Remove(id) };
        loaded.LoadFrom(JsonDocument.Parse(node.ToJsonString()).RootElement);
        Assert.True(loaded.Count == store.Count && loaded.Head(first) == store.Head(first) && loaded.Album(album)!.SequenceEqual(store.Album(album)!), "alles wieder da");
        files[BookStore.FirstId + 5] = PictureKind.Map; // eine Datei ohne Eintrag, die ein Gegenstand noch nennt
        loaded.KeepOnly([first, album, BookStore.FirstId + 5], files.Select(f => (f.Key, f.Value)).ToList());
        Assert.True(loaded.Count == 3 && loaded.Head(first) is not null && loaded.Head(other) is not null && loaded.Head(BookStore.FirstId + 5) is { Kind: PictureKind.Map }, $"drei bleiben, {loaded.Count} da");
        Assert.Equal(3, files.Count, "auch nur drei Dateien");

        foreach (string bad in new[] { "{}", "[]", "{\"pictures\":5}", "{\"pictures\":[1,{\"id\":\"x\"},{\"id\":3,\"kind\":1}],\"albums\":[{\"id\":70000,\"pages\":[[1],[1,2,3],null]}]}" })
            new PictureStore().LoadFrom(JsonDocument.Parse(bad).RootElement);
    }

    // ---------------- Aufnehmen und verteilen ----------------

    private static BlockPos Stand(BagServerTests.Game g, StudioPart part, int dx, int dz, int facing = 0)
    {
        var at = g.Feet.Offset(dx, 0, dz);
        g.Server.SetBlocks([.. StudioIds.Group(at, StudioIds.Make(StudioIds.Kind(part), 0, 0, facing))]);
        g.Wait(() => StudioIds.Group(at, StudioIds.Make(StudioIds.Kind(part), 0, 0, facing)).All(c => g.Block(c.Pos) == c.Id), $"{part} steht");
        return at;
    }

    private static ItemStack[] In(BagServerTests.Game g, BlockPos at) => g.Server.StudioSlotsForTest(at);

    [Test]
    public static void APlateIsExposedAndEveryoneSeesIt()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(StudioIds.Item(StudioPart.PlateCamera)));
        g.A.SelectSlot(0);
        var at = g.Feet.Offset(0, 0, -2);
        g.A.RequestPlace(at);
        g.Wait(() => StudioIds.IsWorks(g.Block(at), StudioPart.PlateCamera) && StudioIds.IsWorks(g.Block(at.Offset(0, 1, 0)), StudioPart.PlateCamera), "Kamera steht, zwei Blöcke hoch");
        g.A.Pictures.Expose(PictureUse.Plate, at, Scene());
        g.Wait(() => !g.A.Pictures.Busy, "ohne Platte kommt eine Absage");
        Assert.Equal(0, g.Server.PictureCountForTest().Pictures, "und kein Bild");

        g.Set(1, S(StudioIds.Plate, 3));
        g.A.SelectSlot(1);
        g.A.UseBlock(at.Offset(0, 1, 0)); // oben geht genauso
        g.Wait(() => In(g, at)[StudioWorks.Work].Id == StudioIds.Plate && g.A.Inventory[1].Count == 2, "eine Platte steckt");
        g.A.SelectSlot(5);
        g.Idle(1100); // zwischen zwei Aufnahmen vergeht eine Sekunde
        Assert.True(g.A.Pictures.Expose(PictureUse.Plate, at, Scene()), "ausgelöst");
        g.Wait(() => In(g, at)[StudioWorks.Work].Id == StudioIds.Exposed, "belichtet");
        int id = In(g, at)[StudioWorks.Work].Extra;
        var (head, data) = g.Server.PictureForTest(id);
        Assert.True(head is { Kind: PictureKind.Plate, Author: "Anna" } && data!.SequenceEqual(PictureCodec.Toned(PictureCodec.Encode(Scene()))), "am Server liegt das Bild, in Brauntönen");

        g.B = g.Join("Bert");
        g.Wait(() => g.B.World.HasChunk(at.Chunk), "Bert ist da");
        byte[]? seen = null;
        g.Wait(() => { g.B.Pictures.Update(0.02); return (seen = g.B.Pictures.Get(id)) is not null; }, "Bert bekommt es");
        Assert.True(seen!.SequenceEqual(data!), "genau dieses");
        Assert.Equal("Anna", g.B.Pictures.Heads[id].Author, "mit Verfasser");
        g.Wait(() => { g.B.Pictures.Update(0.02); g.B.Pictures.Get(4711); return g.B.Pictures.IsGone(4711); }, "ein unbekanntes heißt: gibt es nicht");

        // Herausnehmen mit leerer Hand, die Kamera abbauen
        g.A.UseBlock(at);
        g.Wait(() => g.A.Inventory.Snapshot().Any(s => s.Id == StudioIds.Exposed && s.Extra == id), "Platte in der Hand");
        g.A.RequestBreak(at.Offset(0, 1, 0));
        g.Wait(() => g.Block(at) == BlockIds.Air && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "beide Hälften weg");
        g.Wait(() => g.Lying(StudioIds.Item(StudioPart.PlateCamera)).Count + g.A.Inventory.Snapshot().Count(s => s.Id == StudioIds.Item(StudioPart.PlateCamera)) == 1, "eine Kamera zurück");
    }

    [Test]
    public static void TheServerTakesOnlyWhatItAskedFor()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        int Count() => g.Server.PictureCountForTest().Pictures;
        int Go() => g.Events.OfType<ClientEvent.ContentNews>().Select(e => e.Msg).OfType<PictureGoMsg>().LastOrDefault()?.Token ?? 0;
        var data = PictureCodec.Encode(Scene());
        byte[] Part(int n) => data[(n * PicturePartMsg.Size)..((n + 1) * PicturePartMsg.Size)];

        // Ungefragt
        for (int n = 0; n < 3; n++) g.A.SendContent(new PicturePartMsg(0, (byte)n, Part(n)));
        for (int n = 0; n < 3; n++) g.A.SendContent(new PicturePartMsg(12345, (byte)n, Part(n)));
        g.Idle();
        Assert.Equal(0, Count(), "ungefragt");

        g.Set(0, S(StudioIds.InstantCamera, 1, 5));
        g.A.SelectSlot(0);
        int Ask()
        {
            g.Idle(1100);
            int before = Go();
            g.A.SendContent(new PictureAskMsg(PictureUse.Instant, default));
            g.Wait(() => Go() != before && Go() != 0, "erlaubt");
            return Go();
        }
        int token = Ask();
        g.A.SendContent(new PicturePartMsg(token, 1, Part(1))); // nicht der Reihe nach
        for (int n = 0; n < 3; n++) g.A.SendContent(new PicturePartMsg(token, (byte)n, Part(n)));
        g.Idle();
        Assert.Equal(0, Count(), "nach einem Fehler verfällt die Erlaubnis");

        token = Ask();
        g.A.SendContent(new PicturePartMsg(token, 0, Part(0)[..100]));
        for (int n = 0; n < 3; n++) g.A.SendContent(new PicturePartMsg(token, (byte)n, Part(n)));
        g.Idle();
        Assert.Equal(0, Count(), "ein Teil mit falscher Länge");

        token = Ask();
        for (int n = 0; n < 2; n++) g.A.SendContent(new PicturePartMsg(token, (byte)n, Part(n)));
        g.Idle(100);
        g.Set(0, ItemStack.Empty); // die Kamera ist weg, bevor das Bild da ist
        g.A.SendContent(new PicturePartMsg(token, 2, Part(2)));
        g.Idle();
        Assert.Equal(0, Count(), "ohne Kamera kein Bild");

        // Ein Holzschnitt mit falscher Länge, ein Titel für ein fremdes Bild, ein Album ohne Album
        g.Set(0, S(StudioIds.WoodBlock));
        g.A.SendContent(new WoodcutMsg("x", new byte[10]));
        g.A.SendContent(new WoodcutMsg("x", []));
        g.A.SendContent(new PictureTitleMsg(77777, "x"));
        g.A.SendContent(new AlbumDoMsg(AlbumDeed.Glue, -5));
        g.A.SendContent(new AlbumDoMsg(AlbumDeed.Peel, int.MaxValue));
        g.A.SendContent(new SheetPinMsg(new BlockPos(int.MaxValue, 5, int.MinValue), 9));
        g.A.SendContent(new StudioWorkMsg(new BlockPos(int.MaxValue, 5, int.MinValue)));
        g.Idle();
        Assert.True(Count() == 0 && g.A.Inventory[0] == S(StudioIds.WoodBlock), "nichts davon wirkt, und Anna ist noch da");

        // Viele Bestellungen auf einmal: Es kommt jedes Bild, und der Server läuft weiter
        var ids = Enumerable.Range(0, 60).Select(n => g.Server.AddPictureForTest(PictureKind.Instant, PictureCodec.Encode(Scene(n)), $"Bild {n}", "Anna")).ToList();
        Assert.True(ids.All(i => i != 0) && ids.Distinct().Count() == 60, "sechzig Bilder");
        g.Wait(() => { g.A.Pictures.Update(0.02); return ids.Count(i => g.A.Pictures.Get(i) is not null) == 60; }, "alle angekommen", Slow);
    }

    [Test]
    public static void TheInstantCameraNeedsFilm()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(StudioIds.InstantCamera));
        g.Set(1, S(StudioIds.InstantFilm, 2));
        g.A.SelectSlot(0);
        g.A.Pictures.Reload();
        g.Wait(() => g.A.Inventory[0].Extra == StudioIds.FilmShots && g.A.Inventory[1].Count == 1, "ein Film eingelegt");
        g.Idle(1100);
        g.A.Pictures.Expose(PictureUse.Instant, default, Scene());
        g.Wait(() => g.A.Inventory[0].Extra == StudioIds.FilmShots - 1 && g.A.Inventory.Snapshot().Any(s => s.Id == StudioIds.Photo), "ein Bild weniger, ein Foto mehr");
        int id = g.A.Inventory.Snapshot().First(s => s.Id == StudioIds.Photo).Extra;
        Assert.True(g.Server.PictureForTest(id).Data!.SequenceEqual(PictureCodec.Encode(Scene())), "in Farbe");

        // Beschriften braucht Tinte und das Bild in der Hand
        int slot = Enumerable.Range(0, g.A.Inventory.Size).First(i => g.A.Inventory[i].Id == StudioIds.Photo);
        g.Set(2, g.A.Inventory[slot]);
        g.A.SelectSlot(2);
        g.Server.SetOffHandForTest("Anna", S(WritingIds.InkAndQuill));
        g.Wait(() => !g.A.OffHand.IsEmpty, "Feder");
        g.A.SendContent(new PictureTitleMsg(id, "Der See\nam Morgen"));
        g.Wait(() => g.A.Pictures.Heads.GetValueOrDefault(id)?.Title == "Der See am Morgen", "der Titel kommt an");
        Assert.True(WritingNames.Name(g.A.Inventory[2], null, g.A.Pictures.Heads) == "„Der See am Morgen“" && WritingNames.Tooltip(g.A.Inventory[2], null, g.A.Pictures.Heads)!.Contains("Aufgenommen von Anna"), "und steht am Stück");

        // Landkarte: leeres Pergament in der Hand, Tinte in der Nebenhand
        g.Set(3, S(WritingIds.Parchment, 2));
        g.A.SelectSlot(3);
        g.Idle(1100);
        g.A.Pictures.Expose(PictureUse.Map, default, Scene(1));
        g.Wait(() => g.A.Inventory[3].Count == 1 && g.A.Inventory.Snapshot().Any(s => s.Id == StudioIds.Map && s.Extra != 0), "gezeichnet");

        // Holzschnitt braucht ein Messer
        g.Set(4, S(StudioIds.WoodBlock, 2));
        g.A.SelectSlot(4);
        g.A.SendContent(new WoodcutMsg("Sonne", Carving()));
        g.Idle();
        Assert.Equal(2, g.A.Inventory[4].Count, "ohne Messer geht es nicht");
        g.Set(5, S(ItemIds.FlintKnife));
        g.A.SendContent(new WoodcutMsg("Sonne", Carving()));
        g.Wait(() => g.A.Inventory[4].Count == 1 && g.A.Inventory.Snapshot().Any(s => s.Id == StudioIds.Woodcut && s.Extra != 0), "geschnitten");

        // Album: einkleben, herausnehmen
        g.Set(6, S(StudioIds.Album));
        g.A.SelectSlot(6);
        g.A.SendContent(new AlbumDoMsg(AlbumDeed.Glue, 2));
        g.Wait(() => g.A.Inventory[6].Extra != 0 && g.A.Inventory[2].IsEmpty && g.A.Pictures.Album.Count == 1 && g.A.Pictures.Album[0].Picture == id, "klebt");
        g.A.SendContent(new AlbumDoMsg(AlbumDeed.Glue, 4)); // ein Holzstock gehört nicht hinein
        g.A.SendContent(new AlbumDoMsg(AlbumDeed.Peel, 0));
        g.Wait(() => g.A.Pictures.Album.Count == 0 && g.A.Inventory.Snapshot().Any(s => s.Id == StudioIds.Photo && s.Extra == id), "wieder heraus");
        Assert.Equal(1, g.A.Inventory[4].Count, "der Holzstock bleibt");
    }

    // ---------------- Dunkelkammer und Pressen ----------------

    private static void WorkUntil(BagServerTests.Game g, BlockPos at, Func<bool> done, string what)
    {
        long next = 0;
        g.Wait(() =>
        {
            if (Environment.TickCount64 > next)
            {
                next = Environment.TickCount64 + 200;
                g.A.SendContent(new StudioWorkMsg(at));
            }
            return done();
        }, what, Slow);
    }

    [Test]
    public static void PicturesAreDevelopedInTheDark()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var at = Stand(g, StudioPart.DarkTable, 1, 2);
        int id = g.Server.AddPictureForTest(PictureKind.Plate, PictureCodec.Toned(PictureCodec.Encode(Scene())), "", "Anna");
        g.Set(0, S(StudioIds.Exposed, 1, id));
        g.Set(1, S(StudioIds.Developer, 5));
        g.Set(2, S(StudioIds.Fixer, 5));
        g.Set(3, S(StudioIds.PhotoPaper, 2));
        for (int i = 0; i < 4; i++)
        {
            int slot = i;
            g.A.SelectSlot(slot);
            g.A.UseBlock(at);
            g.Wait(() => g.A.Inventory[slot].IsEmpty, $"Feld {slot} liegt auf");
        }
        g.A.SelectSlot(8);
        var torch = at.Offset(0, 1, 0);
        g.Server.SetBlocks([(torch, BlockIds.Torch)]);
        g.Wait(() => g.Block(torch) == BlockIds.Torch, "Fackel");
        for (int i = 0; i < 6; i++) { g.A.SendContent(new StudioWorkMsg(at)); g.Idle(150); }
        Assert.True(In(g, at)[StudioWorks.Work].Id == StudioIds.Exposed && StudioWorks.View(g.A.Displays[at]) is { Percent: 0, Runs: false }, "im Hellen geschieht nichts");

        // Ein Zimmer ringsum, Anna steht darin
        var walls = new List<(BlockPos, ushort)> { (torch, BlockIds.Air) };
        for (int x = -1; x <= 3; x++)
            for (int z = -1; z <= 3; z++)
                for (int y = 0; y <= 3; y++)
                    if (x is -1 or 3 || z is -1 or 3 || y == 3) walls.Add((g.Feet.Offset(x, y, z), BlockIds.Stone));
        g.Server.SetBlocks([.. walls]);
        g.Wait(() => walls.All(w => g.Block(w.Item1) == w.Item2), "ein dunkles Zimmer");
        WorkUntil(g, at, () => In(g, at)[StudioWorks.Work].Id == StudioIds.Negative, "im Bad liegt das Negativ");
        WorkUntil(g, at, () => In(g, at)[StudioWorks.Out] is { Id: StudioIds.Photo, Count: 2 }, "zwei Abzüge");
        var slots = In(g, at);
        Assert.True(slots[StudioWorks.Out].Extra == id && slots[StudioWorks.Work].Extra == id && slots[StudioWorks.Ink].Count == 2 && slots[StudioWorks.Extra].Count == 2 && slots[StudioWorks.Paper].IsEmpty, "drei Gänge, drei Teile Chemie");
        g.A.UseBlock(at);
        g.Wait(() => g.A.Inventory.Snapshot().Any(s => s == S(StudioIds.Photo, 2, id)), "abgenommen");
    }

    [Test]
    public static void ThePressPrintsTextsPicturesAndBooks()
    {
        var text = S(WritingIds.Parchment, 1, 70001);
        ItemStack[] Slots(ItemStack work, ItemStack paper, ItemStack ink, ItemStack type = default, ItemStack made = default) => [work, paper, ink, type, made];
        StudioJob? Job(ItemStack[] slots, out string missing, StudioPart part = StudioPart.ScrewPress, int left = 0) => StudioWorks.Next(part, slots, left, 0, out missing);
        var ink = S(StudioIds.PrintInk) with { Hue = 3 };
        var type = S(StudioIds.Type);
        Assert.True(Job(Slots(text, S(WritingIds.Parchment, 4), ink), out string why) is null && why.Contains("Bleilettern"), why);
        Assert.Equal(S(StudioIds.Leaflet, 1, 70001) with { Hue = 3 }, Job(Slots(text, S(WritingIds.Parchment, 4), ink, type), out _)!.Out, "Flugblatt in der Farbe");
        Assert.Equal(StudioIds.TextPoster, Job(Slots(text, S(StudioIds.PosterPaper), ink, type), out _)!.Out.Id, "Anschlag");
        var cut = S(StudioIds.Woodcut, 1, 70002);
        Assert.Equal(StudioIds.Print, Job(Slots(cut, S(WritingIds.Parchment), ink), out _)!.Out.Id, "Druck vom Holzschnitt, ohne Lettern");
        Assert.Equal(StudioIds.Poster, Job(Slots(S(StudioIds.Map, 1, 70003), S(StudioIds.PosterPaper), ink), out _)!.Out.Id, "Landkarte als Plakat");
        Assert.True(StudioWorks.SlotFor(StudioPart.ScrewPress, S(StudioIds.Photo, 1, 9)) < 0 && StudioWorks.SlotFor(StudioPart.RapidPress, S(StudioIds.Photo, 1, 9)) == StudioWorks.Work, "Fotos nur in der Schnellpresse");
        var book = S(WritingIds.Book, 1, 70004);
        Assert.True(Job(Slots(book, S(WritingIds.Book, 3), ink, type), out _) is { Ink: 4 } b && b.Out == book, "ein Buch gibt ein Exemplar");
        Assert.True(Job(Slots(book, S(WritingIds.Parchment, 3), ink, type), out _) is null, "nicht auf lose Blätter");
        Assert.True(Job(Slots(cut, S(WritingIds.Parchment), ink, default, S(StudioIds.Print, 1, 9)), out _) is null, "erst das Fertige weg");
        Assert.True(Job(Slots(cut, S(WritingIds.Parchment), default), out _) is null && Job(Slots(cut, S(WritingIds.Parchment), default), out _, left: 1) is not null, "ein Rest Farbe reicht");

        using var g = new BagServerTests.Game();
        g.Fresh();
        var at = Stand(g, StudioPart.ScrewPress, 2, 1);
        int signed = g.Server.AddBookForTest("Aufruf", "Anna", "Kommt alle zum Brunnen!");
        g.Set(0, S(WritingIds.Parchment, 1, signed));
        g.Set(1, S(WritingIds.Parchment, 2));
        g.Set(2, ink);
        g.Set(3, type);
        for (int i = 0; i < 4; i++)
        {
            int slot = i;
            g.A.SelectSlot(slot);
            g.A.UseBlock(at);
            g.Wait(() => In(g, at)[i switch { 0 => StudioWorks.Work, 1 => StudioWorks.Paper, 2 => StudioWorks.Ink, _ => StudioWorks.Extra }] is { IsEmpty: false }, $"Teil {slot} liegt ein");
        }
        g.A.SelectSlot(8);
        WorkUntil(g, at, () => StudioWorks.View(g.A.Displays.GetValueOrDefault(at)) is { Percent: > 20, Runs: true }, "man sieht, wie weit es ist");
        WorkUntil(g, at, () => In(g, at)[StudioWorks.Out].Count == 2, "zwei Flugblätter");
        var made = In(g, at);
        Assert.True(made[StudioWorks.Out] == (S(StudioIds.Leaflet, 2, signed) with { Hue = 3 }) && made[StudioWorks.Work].Extra == signed && !made[StudioWorks.Extra].IsEmpty && made[StudioWorks.Ink].IsEmpty, "Vorlage und Lettern bleiben, ein Topf ist angebrochen");
        Assert.Equal(StudioWorks.SheetsPerInk - 2, StudioWorks.View(g.A.Displays[at]).InkLeft, "Farbe übrig");
        SheetTextMsg? read = null;
        g.Wait(() => (read = g.A.Pictures.Text(signed)) is not null, "der Text kommt zum Blatt");
        Assert.True(read is { Title: "Aufruf", Author: "Anna", Text: "Kommt alle zum Brunnen!" }, "ganz");
        g.Set(0, S(StudioIds.Leaflet, 1, signed));
        g.A.SelectSlot(0);

        // Abgebaut fällt alles heraus
        g.A.RequestBreak(at.Offset(0, 1, 0));
        g.Wait(() => g.Block(at) == BlockIds.Air, "weg");
        int There(ushort id) => g.Lying(id).Sum(s => s.Count) + g.A.Inventory.Snapshot().Where(s => s.Id == id).Sum(s => s.Count);
        g.Wait(() => There(StudioIds.Leaflet) == 3 && There(StudioIds.Type) == 1 && There(StudioIds.Item(StudioPart.ScrewPress)) == 1, "Blätter, Lettern und Presse liegen da");
    }

    [Test]
    public static void TheRapidPressRunsOnAShaft()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var at = Stand(g, StudioPart.RapidPress, 2, 2);
        int id = g.Server.AddPictureForTest(PictureKind.Instant, PictureCodec.Encode(Scene()), "", "Anna");
        g.Server.SetStudioForTest(at, StudioWorks.Work, S(StudioIds.Photo, 1, id));
        g.Server.SetStudioForTest(at, StudioWorks.Paper, S(StudioIds.PosterPaper, 3));
        g.Server.SetStudioForTest(at, StudioWorks.Ink, S(StudioIds.PrintInk));
        for (int i = 0; i < 4; i++) { g.A.SendContent(new StudioWorkMsg(at)); g.Idle(150); }
        Assert.True(In(g, at)[StudioWorks.Out].IsEmpty && StudioWorks.View(g.A.Displays[at]).Percent == 0, "von Hand dreht sich nichts");
        TestSite.ClearSky(g.Server, g.A, g.Feet, g.Pump); // der Startplatz liegt im Wald, das Windrad braucht freien Himmel
        // Die Segel reichen zwei Felder weit: Platz ringsum, auch nach unten
        var hub = at.Offset(-1, 0, 0);
        g.Server.SetBlocks([.. from y in Enumerable.Range(-2, 5) from z in Enumerable.Range(-2, 5) where (y, z) != (0, 0) select (hub.Offset(0, y, z), BlockIds.Air), (hub, Rotors.Make(RotorKind.WindSmall, 0, 2))]);
        g.Wait(() => g.Server.PowerAt(at) is { Supply: > 0 }, "die Welle treibt an", Slow);
        Assert.True(g.Server.PowerAt(at.Offset(1, 0, 0)).Supply > 0, "und geht durch");
        g.Wait(() => In(g, at)[StudioWorks.Out] is { IsEmpty: false, Id: StudioIds.Poster } p && p.Extra == id, "ein Plakat vom Foto", Slow);
    }

    // ---------------- An der Wand ----------------

    /// <summary>
    /// Eine Vorlage trägt ihre Bilder mit sich (Content/Modes/BuildTools): Rahmen und Album kommen in einer anderen Welt mit denselben Punkten an, auch gespiegelt, und
    /// dasselbe Bild liegt dort nur einmal.
    /// </summary>
    [Test]
    public static void PicturesTravelWithTemplates()
    {
        static BagServerTests.Game Creative()
        {
            var g = new BagServerTests.Game();
            g.A.SendChat("/gamemode kreativ");
            g.Wait(() => g.A.Creative && g.A.Build.May, "Kreativmodus");
            return g;
        }
        static void Do(BagServerTests.Game g, BuildAct act, BlockPos at = default, int a = 0) => g.A.SendContent(new BuildMsg(act, at, a, 0, 0, 0));
        static BlockPos[] Wall(BlockPos low) => [.. from x in Enumerable.Range(0, 5) from y in Enumerable.Range(0, 2) select low.Offset(x, y, 0)];

        byte[] scene = PictureCodec.Encode(Scene(3)), file;
        ushort big = StudioIds.Frame(1, 2);
        using (var g = Creative())
        {
            int id = g.Server.AddPictureForTest(PictureKind.Instant, scene, "Der Turm", "Anna"), text = g.Server.AddBookForTest("Großer Markt", "Anna", "Am Sonntag");
            int album = g.Server.AddAlbumForTest("Anna", new AlbumPage(id, StudioIds.Photo, 0));
            var low = g.Feet.Offset(-2, 0, -3);
            g.Server.SetBlocks([.. Wall(low).Select(p => (p, BlockIds.Stone)), .. StudioIds.WallGroup(low.Offset(0, 0, 1), big), (low.Offset(4, 0, 1), BlockIds.Chest)]);
            g.Server.PutInContainerForTest(low.Offset(0, 0, 1), 0, S(StudioIds.Photo, 1, id));
            g.Server.PutInContainerForTest(low.Offset(4, 0, 1), 0, S(StudioIds.Album, 1, album));
            g.Server.PutInContainerForTest(low.Offset(4, 0, 1), 1, S(StudioIds.Leaflet, 1, text));
            g.Wait(() => g.Block(low.Offset(0, 0, 1)) == big, "der Rahmen hängt");
            Do(g, BuildAct.First, low);
            Do(g, BuildAct.Second, low.Offset(4, 1, 1));
            Do(g, BuildAct.Copy);
            g.Wait(() => g.A.Clip is { SizeX: 5, SizeY: 2, SizeZ: 2 }, "kopiert");
            int stamp = g.A.Build.Stamp;
            Do(g, BuildAct.Mirror);
            g.Wait(() => g.A.Build.Stamp != stamp && g.A.Clip is not null, "gespiegelt");
            file = g.A.Clip!.ToBytes();
        }

        using var h = Creative();
        int before = h.A.Build.Stamp;
        h.A.UploadTemplate(file);
        h.Wait(() => h.A.Build.Stamp != before && h.A.Clip is { SizeX: 5 }, "in der anderen Welt");
        for (int round = 0; round < 2; round++)
        {
            var to = h.Feet.Offset(-2, round * 3, -3);
            Do(h, BuildAct.Paste, to, 1);
            h.Wait(() => h.A.Build.Progress < 0 && h.Server.BlockForTest(to) == BlockIds.Stone, "eingefügt");
            // Die Truhe stand rechts, jetzt links; der Rahmen nimmt die drei Felder rechts, und sein tragendes Feld ist wieder das linke davon
            var frame = to.Offset(2, 0, 1);
            foreach (var (p, want) in StudioIds.WallGroup(frame, big)) Assert.Equal(want, h.Server.BlockForTest(p), $"Rahmen bei {p.X - to.X} {p.Y - to.Y}");
            var photo = h.Server.ContainerSlotsForTest(frame)[0];
            Assert.Equal(StudioIds.Photo, photo.Id, "das Foto steckt darin");
            var (head, data) = h.Server.PictureForTest(photo.Extra);
            Assert.True(head is { Title: "Der Turm", Author: "Anna" } && data is not null && data.SequenceEqual(scene), "mit Titel, Urheber und denselben Punkten");
            var chest = h.Server.ContainerSlotsForTest(to.Offset(0, 0, 1));
            Assert.True(chest[0].Id == StudioIds.Album && h.Server.AlbumForTest(chest[0].Extra) is [var page] && page == new AlbumPage(photo.Extra, StudioIds.Photo, 0), "das Album zeigt dasselbe Bild");
            Assert.True(chest[1] is { Id: StudioIds.Leaflet, Extra: > 0 }, "das Flugblatt hat seinen Text");
            h.Wait(() => h.A.World.GetBlock(frame) == big && h.A.Displays.ContainsKey(frame), "und das Spiel zeigt es");
        }
        Assert.Equal((1, 2), h.Server.PictureCountForTest(), "ein Bild, zwei Alben");

        // Fremde Punkte in falscher Länge nimmt der Server nicht
        var bad = new CellMore { Box = SavedContainer.From(new BlockContainer(default, ContainerKind.Chest)), Goods = [new CarriedGoods { Kind = (int)PictureKind.Instant, Picture = new byte[7] }] };
        Assert.True(CutoutCheck.Wrong(BlockIds.Chest, bad) is not null && CutoutCheck.Wrong(BlockIds.Chest, bad with { Goods = [] }) is null, "falsche Länge fällt auf");
    }

    [Test]
    public static void FramesAndSheetsHangAndSurviveSaving()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            int kept, lost, glued, album;
            BlockPos frame, sheet;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                var wall = new List<(BlockPos, ushort)>();
                for (int x = -4; x <= 4; x++) for (int y = 0; y <= 3; y++) wall.Add((g.Feet.Offset(x, y, -3), BlockIds.Stone));
                g.Server.SetBlocks([.. wall]);
                g.Wait(() => wall.All(w => g.Block(w.Item1) == w.Item2), "Wand");
                int Add(string title) => g.Server.AddPictureForTest(PictureKind.Instant, PictureCodec.Encode(Scene(title.Length)), title, "Anna");
                (kept, lost, glued) = (Add("An der Wand"), Add("Verbrannt"), Add("Im Album"));

                // Großer Rahmen: drei breit, zwei hoch; das Bild steckt im Feld unten links, ganz gleich, wohin man klickt
                ushort big = StudioIds.Frame(1, 2);
                g.Set(0, S(big));
                g.A.SelectSlot(0);
                g.A.RequestPlace(g.Feet.Offset(-1, 1, -2), 4);
                List<BlockPos> Hanging() => [.. from x in Enumerable.Range(-4, 9) from y in Enumerable.Range(0, 4) where StudioIds.IsWall(g.Block(g.Feet.Offset(x, y, -2))) select g.Feet.Offset(x, y, -2)];
                g.Wait(() => Hanging().Count >= 6, "hängt");
                g.Idle(200);
                var cells = Hanging();
                Assert.Equal(6, cells.Count, "sechs Felder");
                frame = cells.Single(c => StudioIds.IsFrame(g.Block(c)));
                g.Set(1, S(StudioIds.Photo, 2, kept));
                g.A.SelectSlot(1);
                g.A.UseBlock(cells[^1]);
                g.Wait(() => g.A.Displays.GetValueOrDefault(frame) is [{ Id: StudioIds.Photo } p] && p.Extra == kept && g.A.Inventory[1].Count == 1, "eingerahmt");

                // Ein Blatt an die Wand geheftet, und ein Plakat ohne Platz
                sheet = g.Feet.Offset(3, 1, -2);
                g.A.SendContent(new SheetPinMsg(g.Feet.Offset(3, 1, -3), 4));
                g.Wait(() => StudioIds.IsSheet(g.Block(sheet)) && g.A.Displays.GetValueOrDefault(sheet) is [{ Id: StudioIds.Photo }] && g.A.Inventory[1].IsEmpty, "angeheftet");
                g.Set(2, S(StudioIds.Poster, 1, lost));
                g.A.SelectSlot(2);
                g.A.SendContent(new SheetPinMsg(g.Feet.Offset(3, 0, -3), 4));
                g.Idle();
                Assert.Equal(1, g.A.Inventory[2].Count, "für ein Plakat ist daneben kein Platz");

                g.Set(3, S(StudioIds.Album));
                g.Set(4, S(StudioIds.Photo, 1, glued));
                g.A.SelectSlot(3);
                g.A.SendContent(new AlbumDoMsg(AlbumDeed.Glue, 4));
                g.Wait(() => g.A.Inventory[3].Extra != 0 && g.A.Inventory[4].IsEmpty, "im Album");
                album = g.A.Inventory[3].Extra;
                g.Set(2, ItemStack.Empty); // das Plakat ist fort
                Assert.True(Directory.GetFiles(Path.Combine(dir, PictureFile.Folder)).Length == 3, "drei Dateien");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                Assert.True(g.Server.PictureForTest(kept) is { Head.Title: "An der Wand", Data: not null } && g.Server.PictureForTest(glued) is { Head.Title: "Im Album", Data: not null }, "Bilder sind noch da");
                Assert.True(g.Server.PictureForTest(lost).Head is null && g.Server.PictureCountForTest() == (2, 1), "das verschwundene ist frei");
                Assert.Equal(2, Directory.GetFiles(Path.Combine(dir, PictureFile.Folder), "*" + PictureFile.Ending).Length, "auch seine Datei");
                g.Wait(() => g.A.Displays.GetValueOrDefault(frame) is [{ } p] && p.Extra == kept && g.A.Displays.GetValueOrDefault(sheet) is [{ } q] && q.Extra == kept, "beide hängen noch");
                g.Wait(() => { g.A.Pictures.Update(0.02); return g.A.Pictures.Get(kept) is not null; }, "und lassen sich zeigen");
                Assert.Equal(album, g.A.Inventory[3].Extra, "das Album ist dasselbe");

                // Abnehmen mit Umschalt und leerer Hand; ohne Wand fällt der Rahmen samt Bild
                g.A.SelectSlot(8);
                g.A.UseBlock(sheet, sneak: true);
                g.Wait(() => g.Block(sheet) == BlockIds.Air && g.A.Inventory.Snapshot().Any(s => s.Id == StudioIds.Photo), "Blatt abgenommen");
                g.Set(8, S(ItemRegistry.All.First(d => BlockDrops.CanHarvest(BlockRegistry.Get(BlockIds.Stone), ItemRegistry.Tool(d.Id))).Id)); // Stein braucht eine gute Spitzhacke
                g.A.RequestBreak(frame.Offset(1, 0, -1));
                g.Wait(() => g.Block(frame) == BlockIds.Air && g.Block(frame.Offset(2, 1, 0)) == BlockIds.Air, "ohne Wand hängt nichts", Slow);
                int There(ushort id) => g.Lying(id).Sum(s => s.Count) + g.A.Inventory.Snapshot().Where(s => s.Id == id).Sum(s => s.Count);
                g.Wait(() => There(StudioIds.Frame(1, 2)) == 1 && There(StudioIds.Photo) == 2, "Rahmen und Bild liegen da");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Aussehen ----------------

    [Test]
    public static void MachinesMoveAndShowWhatLiesOnThem()
    {
        foreach (var kind in StudioIds.Kinds)
        {
            var view = StudioWorks.View(StudioWorks.Show([S(kind.Part == StudioPart.DarkTable ? StudioIds.Negative : StudioIds.Woodcut, 1, 70000), S(WritingIds.Parchment, 9), S(StudioIds.PrintInk), S(StudioIds.Type), S(StudioIds.Print, 2, 70000)], 0.5, true, 8, 2));
            Assert.True(view is { Percent: 50, Runs: true, InkLeft: 8, InkHue: 2 }, $"{kind.Name}: {view}");
            var pieces = Models.StudioPieces(kind.Part, StudioLook.Of(view)).ToList();
            foreach (var p in pieces)
                for (float t = 0; t < 1; t += 0.01f)
                {
                    var (a, _, turnA) = Models.StudioPose(p.Move, t, t * 3);
                    var (b, _, turnB) = Models.StudioPose(p.Move, t + 0.01f, t * 3 + 0.03);
                    float way = MathF.Abs(a.X - b.X) + MathF.Abs(a.Y - b.Y) + MathF.Abs(a.Z - b.Z), turn = MathF.Abs((turnA - turnB + 540) % 360 - 180);
                    Assert.True(way < 3.2f && turn < 60, $"{kind.Name}, {p.Move} springt bei {t:0.00}: {way:0.0} Punkte, {turn:0}°");
                }
            if (kind.Part != StudioPart.PlateCamera) Assert.True(pieces.Count > 0 && Models.StudioSheets(kind.Part, view).Any(), $"{kind.Name} zeigt Bewegung und Blätter");
        }
        for (ushort id = StudioIds.Frames; id < StudioIds.Filler; id += 4)
        {
            var shape = StudioIds.ShapeOf(id);
            foreach (ushort item in new[] { StudioIds.Photo, StudioIds.Leaflet, StudioIds.Poster, StudioIds.TextPoster })
            {
                if (StudioIds.IsFrame(id) ? !StudioIds.FitsFrame(id, item) : StudioIds.ShapeFor(item) != StudioIds.SheetShape(id)) continue;
                var (x, y, wide, high, _) = Models.WallWindow(id, item);
                Assert.True(wide > 2 && high > 2 && x - wide / 2 >= shape.X0 - 0.01f && x + wide / 2 <= shape.X1 + 0.01f && y - high / 2 >= shape.Y0 - 0.01f && y + high / 2 <= shape.Y1 + 0.01f,
                    $"{BlockRegistry.Get(id).Name}: das Blatt {item} bleibt im Rahmen ({x}, {y}, {wide}, {high})");
            }
        }
    }
}
