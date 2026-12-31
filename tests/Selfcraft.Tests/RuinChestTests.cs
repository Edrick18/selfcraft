using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die alten Truhen in Bauwerken: zwölf Blöcke mit eigenem Aussehen, beim ersten Öffnen gefüllt (und danach eine gewöhnliche Truhe),
/// zerschlagen lassen sie die Beute fallen, und kein Förderer, Trichter oder Lagerknoten fasst sie vorher an.
/// </summary>
public static class RuinChestTests
{
    private const long Seed = 4711;

    private static readonly Epoch[] Epochs = [.. RuinChests.Epochs];

    private static ushort[] AllChests => [.. Enumerable.Range(0, RuinChests.Count).Select(i => (ushort)(BlockIds.RuinChestFrom + i))];

    // ---------------- Aussehen ----------------

    private static string Picture(int tile)
    {
        var sb = new System.Text.StringBuilder();
        for (int y = 0; y < TextureAtlas.TileSize; y++)
        for (int x = 0; x < TextureAtlas.TileSize; x++) sb.Append(TextureAtlas.PixelHi(tile, x, y));
        return sb.ToString();
    }

    [Test]
    public static void TwelveBlocksWithTheirOwnLook()
    {
        Assert.Equal(12, RuinChests.Count, "zwölf Blöcke");
        var ids = AllChests;
        Assert.Equal(12, ids.Distinct().Count(), "zwölf Kennungen");
        foreach (var epoch in Epochs)
        foreach (bool rich in new[] { false, true })
        {
            ushort id = RuinChests.Id(epoch, rich);
            Assert.True(RuinChests.Is(id) && RuinChests.EpochOf(id) == epoch && RuinChests.RichOf(id) == rich, $"{epoch} {rich}: Kennung rechnet sich zurück");
            Assert.True(ContainerRules.KindOf(id) == ContainerKind.Chest, $"{epoch}: ist ein Truhen-Behälter");
        }
        Assert.True(!RuinChests.Is((ushort)(BlockIds.RuinChestFrom - 1)) && !RuinChests.Is((ushort)(BlockIds.RuinChestFrom + 12)), "Grenzen");

        // jeder Block hat Seiten-, Deckel- und Symbolkachel innerhalb der Tabelle, und die neuen Kacheln liegen hinter allen alten
        var tiles = new HashSet<int>();
        foreach (ushort id in ids)
        {
            var def = BlockRegistry.Get(id);
            var epoch = RuinChests.EpochOf(id);
            Assert.True(def.Interactable && def.Drop == BlockIds.Chest, $"{def.Name}: bedienbar und gibt eine gewöhnliche Truhe");
            foreach (int tile in new[] { def.TileSide, def.TileTop, def.TileBottom, def.ItemTile })
                Assert.True(tile >= BlockRegistry.TileRuin0 && tile < BlockRegistry.TileCount, $"{def.Name}: Kachel {tile} liegt in den neuen Kacheln");
            Assert.Equal(RuinChests.WallTile(epoch), def.TileSide, $"{def.Name}: Wand");
            Assert.Equal(RuinChests.LidTile(epoch), def.TileTop, $"{def.Name}: Deckel");
            Assert.True(tiles.Add(def.ItemTile), $"{def.Name}: eigenes Symbol");
        }
        Assert.True(BlockRegistry.TileRuin0 > BlockRegistry.TileBucketTan, "hinten angehängt, nichts verschoben");
        Assert.Equal(BlockRegistry.TileRuin0 + 6 * RuinChests.TilesPerEpoch + 12, BlockRegistry.TileHeal0, "Kacheln: 24 Teile und 12 Symbole, danach folgen die Heilmittel");

        // jede neue Kachel ist gezeichnet (kein Magenta, nicht leer), alle verschieden
        var seen = new Dictionary<string, int>();
        string Group(int tile) => typeof(BlockRegistry).GetFields().Where(f => f.Name.StartsWith("Tile") && f.Name.EndsWith('0') && f.FieldType == typeof(int)) // Gruppe im Atlas, für die Meldung
            .Select(f => (f.Name, From: (int)f.GetValue(null)!)).Where(f => f.From <= tile).OrderBy(f => f.From).Select(f => $"{f.Name}+{tile - f.From}").LastOrDefault() ?? "";
        var twins = new List<string>(); // alle auf einmal nennen
        for (int tile = BlockRegistry.TileRuin0; tile < BlockRegistry.TileCount; tile++)
        {
            int solid = 0;
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
            {
                var p = TextureAtlas.PixelHi(tile, x, y);
                Assert.True(p != (255, 0, 255, 255), $"Kachel {tile}: Magenta bei {x},{y}");
                if (p.A >= 128) solid++;
            }
            bool icon = tile >= BlockRegistry.TileRuinIcon0;
            // die Kacheln der Formen (ab TileForm0) sind Oberflächen kleiner Quader, keine Symbole: Blattplättchen haben einen durchsichtigen Rand, eine Kachel ist ganz durchsichtig
            bool surface = tile >= BlockRegistry.TileForm0;
            Assert.True(surface || solid > (icon ? 200 : 1000), $"Kachel {tile}: zu leer ({solid})");
            if (!seen.TryAdd(Picture(tile), tile)) twins.Add($"{tile} wie {seen[Picture(tile)]}");
            var coarse = TextureAtlas.BuildGridRgba(tile);
            Assert.True(coarse.Length > 0 && !Enumerable.Range(0, coarse.Length / 4).Any(i => coarse[i * 4] == 255 && coarse[i * 4 + 1] == 0 && coarse[i * 4 + 2] == 255 && coarse[i * 4 + 3] == 255),
                $"Kachel {tile}: Magenta im groben Bild");
        }
        // feuchter Kies ist derselbe Kies, nur mit dunklerem Farbton
        int wet = Overlays.Looks.First(l => l.Key == "pebbles_wet").First, dry = Overlays.Looks.First(l => l.Key == "pebbles").First;
        for (int v = 0; v < 2; v++) Assert.True(twins.Remove($"{Overlays.Tile(wet + v)} wie {Overlays.Tile(dry + v)}"), "feuchter Kies sieht aus wie trockener");
        // der Lederbezug ist als Gegenstand dasselbe Leder wie an der Wand
        Assert.True(twins.Remove($"{Selfcraft.Core.Content.HandcraftPack.Tile(Selfcraft.Core.Content.HandcraftPack.TileLeather)} wie {Overlays.Tile(Overlays.Looks.First(l => l.Key == "leather").First)}"), "Lederbezug an der Wand wie in der Hand");
        Assert.True(twins.Count == 0, "zwei gleiche Bilder: " + string.Join(", ", twins.Select(t => t + " (" + string.Join(" wie ", t.Split(" wie ").Select(n => Group(int.Parse(n)))) + ")")));

        // anders als die gewöhnliche Truhe
        string chestSide = Picture(BlockRegistry.Get(BlockIds.Chest).TileSide), chestIcon = Picture(BlockRegistry.Get(BlockIds.Chest).ItemTile);
        foreach (ushort id in ids)
            Assert.True(Picture(BlockRegistry.Get(id).TileSide) != chestSide && Picture(BlockRegistry.Get(id).ItemTile) != chestIcon, $"{id}: sieht aus wie die gewöhnliche Truhe");
    }

    [Test]
    public static void EveryChestHasItsOwnModelRichOnesWearAFitting()
    {
        var shapes = new HashSet<string>();
        foreach (ushort id in AllChests)
        {
            var boxes = Models.Block(id);
            Assert.True(boxes is { Count: > 8 }, $"{id}: Modell fehlt oder ist zu einfach");
            var epoch = RuinChests.EpochOf(id);
            foreach (var b in boxes!)
            {
                Assert.True(b.X0 < b.X1 && b.Y0 < b.Y1 && b.Z0 < b.Z1, $"{id}: Quader {b} hat keine Größe");
                Assert.True(b.X0 >= -0.01f && b.X1 <= 16.01f && b.Y0 >= -0.01f && b.Y1 <= 16.01f && b.Z0 >= -0.01f && b.Z1 <= 16.01f, $"{id}: Quader {b} ragt aus dem Block");
                Assert.True(b.Tile >= 0 && b.Tile < BlockRegistry.TileCount, $"{id}: Kachel {b.Tile}");
            }
            // Der blanke Beschlag der reichen Truhe: nur sie nutzt die Beschlagkachel
            bool Uses(int tile) => boxes.Any(b => b.Tile == tile || b.TopTile == tile || b.EndTile == tile);
            Assert.Equal(RuinChests.RichOf(id), Uses(RuinChests.FittingTile(epoch)), $"{id}: Beschlag nur bei der reichen Truhe");
            Assert.True(Uses(RuinChests.WallTile(epoch)) && Uses(RuinChests.LidTile(epoch)), $"{id}: Wand und Deckel");
            Assert.True(Uses(RuinChests.BandTile(epoch)), $"{id}: Bänder");
            Assert.True(shapes.Add(string.Join(";", boxes.Select(b => $"{b.X0},{b.Y0},{b.Z0},{b.X1},{b.Y1},{b.Z1},{b.Tile}"))), $"{id}: Modell wie ein anderes");
        }
        // das Modell der gewöhnlichen Truhe bleibt, wie es war
        Assert.True(Models.Block(BlockIds.Chest) is { Count: > 8 }, "gewöhnliche Truhe hat ihr Modell");
    }

    // ---------------- Nachschlagewerk ----------------

    [Test]
    public static void OneLexiconPageForAllTwelve()
    {
        string key = Lexicon.ItemPageId(RuinChests.PageItem);
        Assert.Equal($"item:{RuinChests.PageItem}", key, "Kennung der Seite");
        var page = Lexicon.Find(key);
        Assert.True(page is not null && page.Title == "Alte Truhe" && page.Category == Lexicon.Things, "die Seite ist da");
        Assert.True(AllChests.All(id => page!.About.Contains(id)), "sie handelt von allen zwölf");
        Assert.True(Lexicon.Pages.Count(p => p.Title == "Alte Truhe") == 1, "nur eine Seite mit diesem Namen");
        // nur eine der zwölf Truhen steht in der Liste, alle führen auf diese Seite
        Assert.Equal(1, AllChests.Count(id => ItemCatalog.Listed.Any(d => d.Id == id)), "eine in der Liste");
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == RuinChests.PageItem), "die Seitentruhe ist gelistet");
        foreach (ushort id in AllChests)
        {
            Assert.Equal(RuinChests.PageItem, Lexicon.ItemFor(id), $"{id}: führt auf die Seite");
            Assert.True(Lexicon.Find(Lexicon.HelpFor(id)) is not null, $"{id}: Hilfe führt auf eine Seite");
        }
        Assert.True(ItemCatalog.Source(RuinChests.PageItem).Length > 0, "Fundort steht im Verzeichnis");
        Assert.True(Lexicon.Search("Alte Truhe").FirstOrDefault()?.Id == key, "die Suche findet sie zuerst");

        // aus den Tabellen erzeugt: jede Epoche hat ihre Überschrift und zeigt alle ihre Funde
        var shown = page!.Parts.Where(p => p.Kind == PartKind.Items).SelectMany(p => p.Ids).ToHashSet();
        var headings = page.Parts.Where(p => p.Kind == PartKind.Heading).SelectMany(p => p.Lines).ToList();
        foreach (var epoch in Epochs)
        {
            Assert.True(headings.Contains(RuinChests.EpochName(epoch)), $"{epoch}: Überschrift");
            foreach (bool rich in new[] { false, true })
                foreach (ushort item in Loot.ItemsOf(epoch, rich))
                    Assert.True(shown.Contains(item), $"{epoch}: {ItemRegistry.Get(item).Name} fehlt auf der Seite");
        }
    }

    // ---------------- Server ----------------

    /// <summary>Ein Server mit Steinboden um den Startpunkt (Luft darüber), Anna und auf Wunsch Bert; der Rumpf bekommt die Füße von Anna.</summary>
    private static void Run(bool second, Action<GameServer, GameClient, GameClient?, BlockPos, Action> body, string? dir = null)
    {
        bool own = dir is null;
        dir ??= MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            using var b = second ? GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10)) : null;
            void Pump() { a.Poll(_ => { }); b?.Poll(_ => { }); }
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            Floor(server, a, feet, Pump);
            body(server, a, b, feet, Pump);
        }
        finally
        {
            if (own) try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = Seed, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30,
    };

    private static void Floor(GameServer server, GameClient a, BlockPos feet, Action pump)
    {
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -4; dz <= 4; dz++)
        for (int dx = -4; dx <= 8; dx++)
        {
            blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
            for (int dy = 0; dy <= 6; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        server.SetBlocks([.. blocks]);
        Assert.Eventually(() => a.World.GetBlock(feet.Offset(8, 0, 4)) == BlockIds.Air && a.World.GetBlock(feet.Offset(0, -1, 0)) == BlockIds.Stone, pump, "Boden steht");
    }

    private static BlockPos Spot(BlockPos feet, int dx, int dz = 2) => feet.Offset(dx, 0, dz);

    private static bool Same(IReadOnlyList<ItemStack> got, ItemStack[] want) => got.Count >= want.Length && want.Select((s, i) => got[i].Equals(s)).All(x => x);

    private static int Total(GameServer server, GameClient a, ushort id) => server.LooseItemCount(id) + a.Inventory.CountOf(id);

    [Test]
    public static void OpeningFillsTheChestAndMakesItAnOrdinaryOne() => Run(true, (server, a, b, feet, pump) =>
    {
        foreach (var (epoch, rich, dx) in new[] { (Epoch.Stone, false, 0), (Epoch.Iron, true, 2), (Epoch.Industry, true, 4) })
        {
            var pos = Spot(feet, dx);
            ushort id = RuinChests.Id(epoch, rich);
            var want = Loot.Fill(epoch, rich, Seed, pos);
            Assert.True(want.Any(s => !s.IsEmpty), "die Beute ist nicht leer");
            server.SetBlocks((pos, id));
            Assert.Eventually(() => a.World.GetBlock(pos) == id && b!.World.GetBlock(pos) == id, pump, "alte Truhe steht");
            // ungeöffnet: kein Behälter, nichts darin
            Assert.Equal(0, server.ContainerSlotsForTest(pos).Length, "ungeöffnet ist sie kein Behälter");

            // Bert öffnet als Erster (ein Mitspieler genügt)
            b!.UseBlock(pos);
            Assert.Eventually(() => b.Container is { Kind: ContainerKind.Chest } c && c.Pos == pos && Same(c.Slots, want), pump, $"{epoch}: Beute in der Truhe");
            Assert.Equal(Loot.Slots, b.Container!.Slots.Length, "so viele Felder wie jede Truhe");
            Assert.Eventually(() => a.World.GetBlock(pos) == BlockIds.Chest && b.World.GetBlock(pos) == BlockIds.Chest, pump, "jetzt eine gewöhnliche Truhe, bei allen");
            Assert.True(Same(server.ContainerSlotsForTest(pos), want), "der Server hält den Inhalt");

            // wieder zu und wieder auf (auch von Anna): dasselbe, nichts wird neu gewürfelt oder verdoppelt
            b.CloseInventory();
            Assert.Eventually(() => b.Container is null, pump, "zu");
            a.UseBlock(pos);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.Chest } c && c.Pos == pos && Same(c.Slots, want), pump, "Anna sieht dasselbe");
            Assert.True(server.ContainerSlotsForTest(pos).SequenceEqual(a.Container!.Slots), "ein Inhalt für alle");
            a.CloseInventory();
            Assert.Eventually(() => a.Container is null, pump, "Anna zu");
        }
    });

    [Test]
    public static void RuinChestOpensLikeAnyChestForTheOneWhoTakesLoot() => Run(false, (server, a, _, feet, pump) =>
    {
        var pos = Spot(feet, 1);
        var want = Loot.Fill(Epoch.Copper, false, Seed, pos);
        server.SetBlocks((pos, RuinChests.Id(Epoch.Copper, false)));
        Assert.Eventually(() => a.World.GetBlock(pos) == RuinChests.Id(Epoch.Copper, false), pump, "steht");
        a.UseBlock(pos);
        Assert.Eventually(() => a.Container is { Kind: ContainerKind.Chest } c && Same(c.Slots, want), pump, "offen");
        // das erste Fundstück ins Inventar: es fehlt danach in der Truhe, und die zweite Öffnung zeigt es so
        int slot = Array.FindIndex(want, s => !s.IsEmpty);
        var taken = want[slot];
        server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => a.Inventory.CountOf(taken.Id) == 0, pump, "Inventar leer");
        a.ClickSlot(SlotArea.Container, slot, 0); // ganzer Stapel auf den Mauszeiger
        Assert.Eventually(() => a.Cursor.Id == taken.Id || a.Inventory.CountOf(taken.Id) > 0, pump, "genommen");
        Assert.Eventually(() => server.ContainerSlotsForTest(pos)[slot].IsEmpty, pump, "in der Truhe fehlt es");
        var after = server.ContainerSlotsForTest(pos);
        a.CloseInventory();
        Assert.Eventually(() => a.Container is null, pump, "zu");
        a.UseBlock(pos);
        Assert.Eventually(() => a.Container is { } c && Same(c.Slots, after), pump, "dieselbe Truhe, nicht neu gefüllt");
        Assert.True(server.ContainerSlotsForTest(pos).SequenceEqual(after), "unverändert");
    });

    [Test]
    public static void SmashingAnUnopenedChestDropsTheLootAndAnOrdinaryChest() => Run(false, (server, a, _, feet, pump) =>
    {
        foreach (var (epoch, rich, dx) in new[] { (Epoch.Bronze, false, 0), (Epoch.Mechanics, true, 4) })
        {
            var pos = Spot(feet, dx, 3);
            var want = Loot.Fill(epoch, rich, Seed, pos);
            server.ClearInventoryForTest("Anna");
            server.SetBlocks((pos, RuinChests.Id(epoch, rich)));
            Assert.Eventually(() => a.World.GetBlock(pos) == RuinChests.Id(epoch, rich), pump, "steht");
            var before = Total(server, a, BlockIds.Chest);
            a.RequestBreak(pos);
            Assert.Eventually(() => a.World.GetBlock(pos) == BlockIds.Air, pump, "weg");
            // was in der Beute lag, liegt am Boden oder schon im Inventar; dazu eine gewöhnliche Truhe, nicht die alte
            foreach (var group in want.Where(s => !s.IsEmpty).GroupBy(s => s.Id))
            {
                int expected = group.Sum(s => s.Count);
                Assert.Eventually(() => Total(server, a, group.Key) >= expected, pump, $"{epoch}: {ItemRegistry.Get(group.Key).Name} x{expected} fällt heraus");
            }
            Assert.Eventually(() => Total(server, a, BlockIds.Chest) >= before + 1, pump, "die gewöhnliche Truhe fällt");
            Assert.Equal(0, Total(server, a, RuinChests.Id(epoch, rich)), "keine alte Truhe als Gegenstand");
            Assert.Equal(0, server.ContainerSlotsForTest(pos).Length, "am Ort bleibt nichts zurück");
        }
        // Gleiche Stelle, gleiche Beute: noch einmal an derselben Stelle zerschlagen gibt dasselbe (nichts hängt am Zufall des Servers)
        var again = Spot(feet, 0, 3);
        var wanted = Loot.Fill(Epoch.Bronze, false, Seed, again);
        server.ClearInventoryForTest("Anna");
        server.SetBlocks((again, RuinChests.Id(Epoch.Bronze, false)));
        Assert.Eventually(() => a.World.GetBlock(again) == RuinChests.Id(Epoch.Bronze, false), pump, "wieder eine");
        a.RequestBreak(again);
        Assert.Eventually(() => a.World.GetBlock(again) == BlockIds.Air, pump, "wieder weg");
        foreach (var group in wanted.Where(s => !s.IsEmpty).GroupBy(s => s.Id))
            Assert.Eventually(() => Total(server, a, group.Key) >= group.Sum(s => s.Count), pump, "wieder dieselbe Beute");
    });

    [Test]
    public static void NothingTapsOrConvertsAnOldChest() => Run(false, (server, a, _, feet, pump) =>
    {
        // Spalte 1: gewöhnliche Truhe → Trichter → gewöhnliche Truhe (Kontrolle, dass der Trichter überhaupt arbeitet)
        // Spalte 2: Truhe mit Feuerstein → Trichter → alte Truhe (darf nichts hineinbekommen)
        // Spalte 3: alte Truhe → Trichter → gewöhnliche Truhe (darf nichts hergeben)
        var c1 = feet.Offset(0, 4, 0);
        var c2 = feet.Offset(2, 4, 0);
        var c3 = feet.Offset(4, 4, 0);
        ushort oldA = RuinChests.Id(Epoch.Iron, false), oldB = RuinChests.Id(Epoch.Stone, true);
        server.SetBlocks((c1, BlockIds.Chest), (c1.Offset(0, -1, 0), BlockIds.Hopper), (c1.Offset(0, -2, 0), BlockIds.Chest),
            (c2, BlockIds.Chest), (c2.Offset(0, -1, 0), BlockIds.Hopper), (c2.Offset(0, -2, 0), oldA),
            (c3, oldB), (c3.Offset(0, -1, 0), BlockIds.Hopper), (c3.Offset(0, -2, 0), BlockIds.Chest));
        Assert.Eventually(() => a.World.GetBlock(c3.Offset(0, -2, 0)) == BlockIds.Chest && a.World.GetBlock(c2.Offset(0, -2, 0)) == oldA, pump, "Aufbau steht");
        server.PutInContainerForTest(c1, 0, new ItemStack(ItemIds.Flint, 5));
        server.PutInContainerForTest(c2, 0, new ItemStack(ItemIds.Flint, 5));
        Assert.Eventually(() => server.ContainerSlotsForTest(c1.Offset(0, -2, 0)).Sum(s => s.Id == ItemIds.Flint ? s.Count : 0) == 5, pump, "Kontrolle: der Trichter arbeitet");
        for (int i = 0; i < 40; i++) { pump(); Thread.Sleep(25); }
        Assert.Equal(oldA, a.World.GetBlock(c2.Offset(0, -2, 0)), "die untere alte Truhe bleibt eine alte");
        Assert.Equal(oldB, a.World.GetBlock(c3), "die obere alte Truhe bleibt eine alte");
        // der Trichter darf den Feuerstein aus der Truhe darüber nehmen und bei sich behalten, in die alte Truhe kommt er nie
        int FlintIn(BlockPos p) => server.ContainerSlotsForTest(p).Sum(s => s.Id == ItemIds.Flint ? s.Count : 0);
        Assert.Equal(5, FlintIn(c2) + FlintIn(c2.Offset(0, -1, 0)), "der Feuerstein bleibt in Truhe und Trichter");
        Assert.Equal(0, server.ContainerSlotsForTest(c2.Offset(0, -2, 0)).Length, "die alte Truhe nimmt nichts an");
        Assert.Equal(0, server.ContainerSlotsForTest(c3).Length, "die alte Truhe gibt nichts her");
        Assert.Equal(0, server.ContainerSlotsForTest(c3.Offset(0, -2, 0)).Sum(s => s.Count), "unten kommt nichts an");

        // keine Lagerknoten
        foreach (ushort id in AllChests) Assert.True(!BlockRegistry.IsStorageNode(id), $"{id}: Lagerknoten");
        Assert.True(BlockRegistry.IsStorageNode(BlockIds.Chest), "die gewöhnliche Truhe ist einer");
    });

    [Test]
    public static void StaysAnOldChestAcrossSaveAndLoadUntilOpened()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos pos = default;
            ushort id = RuinChests.Id(Epoch.Bronze, true);
            ItemStack[] want = [];
            // 1. Sitzung: nur gestellt, ungeöffnet gespeichert
            Run(false, (server, a, _, feet, pump) =>
            {
                pos = Spot(feet, 2);
                want = Loot.Fill(Epoch.Bronze, true, Seed, pos);
                server.SetBlocks((pos, id));
                Assert.Eventually(() => a.World.GetBlock(pos) == id, pump, "steht");
            }, dir);
            // 2. Sitzung: noch eine alte Truhe; öffnen, dann wieder speichern
            Run2(dir, (server, a, pump) =>
            {
                Assert.Eventually(() => a.World.GetBlock(pos) == id, pump, "nach dem Neustart noch eine alte Truhe");
                Assert.Equal(0, server.ContainerSlotsForTest(pos).Length, "ungeöffnet kein Behälter");
                a.UseBlock(pos);
                Assert.Eventually(() => a.Container is { Kind: ContainerKind.Chest } c && c.Pos == pos && Same(c.Slots, want), pump, "Beute nach dem Neustart");
                Assert.Eventually(() => a.World.GetBlock(pos) == BlockIds.Chest, pump, "jetzt gewöhnlich");
                // etwas herausnehmen, damit sich gespeichert vom frisch Gewürfelten unterscheidet
                int slot = Array.FindIndex(want, s => !s.IsEmpty);
                server.PutInContainerForTest(pos, slot, ItemStack.Empty);
                Assert.Eventually(() => server.ContainerSlotsForTest(pos)[slot].IsEmpty, pump, "Feld geleert");
                want = server.ContainerSlotsForTest(pos);
            });
            // 3. Sitzung: gewöhnliche Truhe mit dem gespeicherten Inhalt
            Run2(dir, (server, a, pump) =>
            {
                Assert.Eventually(() => a.World.GetBlock(pos) == BlockIds.Chest, pump, "bleibt eine gewöhnliche Truhe");
                Assert.True(Same(server.ContainerSlotsForTest(pos), want), "Inhalt gespeichert, nicht neu gewürfelt");
                a.UseBlock(pos);
                Assert.Eventually(() => a.Container is { } c && Same(c.Slots, want), pump, "so geht sie auf");
            });
        }
        finally { try { Directory.Delete(dir, true); } catch { /* egal */ } }
    }

    /// <summary>Ein Neustart auf derselben Welt, ohne den Boden neu zu setzen.</summary>
    private static void Run2(string dir, Action<GameServer, GameClient, Action> body)
    {
        using var server = new GameServer(Options(dir));
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Pump() => a.Poll(_ => { });
        var feet = a.StartPosition.ToBlockPos();
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
        body(server, a, Pump);
    }
}
