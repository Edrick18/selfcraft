using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Homeware: Wandteppiche, Satteldecken, Bildteppiche, Schilde, Vorhänge, Polster, Geländer, Fensterläden, Blumenkästen und Trageseile.</summary>
public static class HomewareTests
{
    private const int West = 1, Top = 2;
    /// <summary>Anna blickt nach Osten: Die Wand liegt in Richtung 1.</summary>
    private const int East = 1;

    private static IEnumerable<BlockDef> Blocks => Enumerable.Range(HomeIds.First, HomeIds.End - HomeIds.First).Select(i => (ushort)i).Where(BlockRegistry.Exists).Select(BlockRegistry.Get);

    private static IEnumerable<ItemDef> Items => ItemRegistry.All.Where(d => HomeIds.IsItem(d.Id));

    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-2, 10) from z in Enumerable.Range(-3, 8) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    private static (BlockPos, ushort)[] Wall(Rig rig, int x, int high = 3) =>
        [.. from y in Enumerable.Range(0, high) from z in Enumerable.Range(-3, 8) select (rig.At(x, y, z), BlockIds.Planks)];

    // ---------------- Listen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var sources = Recipes.All.Select(r => r.Output.Id).Concat(Selfcraft.Core.Content.Trade.TraderLists.All.SelectMany(t => t.Selling).Select(w => w.Item)).ToHashSet();
        var blocks = Blocks.ToList();
        Assert.True(blocks.Count > 900, $"{blocks.Count} Blöcke");
        foreach (var b in blocks)
        {
            ushort item = HomeIds.ItemOf(b.Id);
            Assert.True(item != 0 && b.Drop == item && b.Name.StartsWith(BlockRegistry.Get(item).Name), $"{b.Key}: Gegenstand {item}, gibt {b.Drop}");
            Assert.Equal(item == b.Id, listed.Contains(b.Id), $"{b.Key}: nur der Gegenstand steht im Katalog");
            Assert.Equal(ItemRegistry.MaxStack(item), ItemRegistry.MaxStack(b.Id), $"{b.Key}: Stapel");
            Assert.True(sources.Contains(item), $"{b.Name}: Rezept oder Händler");
            Assert.True(ContentPacks.Owner(b.Id)!.Id == ContentId.Homeware, $"{b.Key}: gehört dem Paket");
            if (HomeIds.FacingBase(b.Id) != 0)
                Assert.True(Facings.Has(b.Id) && Facings.Make(Facings.Base(b.Id), Facings.Of(b.Id)) == b.Id && Facings.Of(b.Id) == HomeIds.Facing(b.Id), $"{b.Key}: Richtung");
            Assert.True((HomeShapes.Joins(b.Id) ? Models.Connected(b.Id, 0) : Models.Block(b.Id)) is { Count: > 0 }, $"{b.Key}: Form");
            if (item != b.Id) continue;
            Assert.True(Models.Item(b.Id).Indices.Count > 0, $"{b.Name}: Form in der Hand");
            Assert.True(ContentPacks.Of(ContentId.Homeware).Explains(b.Id) && ContentPacks.Of(ContentId.Homeware).Source(b.Id) is { Length: > 20 }, $"{b.Name}: Kurztext");
        }
        foreach (var d in Items)
        {
            Assert.True(sources.Contains(d.Id), $"{d.Name}: Rezept oder Händler");
            Assert.True(Models.Item(d.Id).Indices.Count > 0, $"{d.Name}: Form");
        }
        Assert.Equal(blocks.Where(b => HomeIds.ItemOf(b.Id) == b.Id).Count() + Items.Count(), blocks.Where(b => HomeIds.ItemOf(b.Id) == b.Id).Select(b => b.Name).Concat(Items.Select(i => i.Name)).Distinct().Count(), "kein Name doppelt");
    }

    [Test]
    public static void APictureTurnsWithItsBlock()
    {
        // an jeder Wand und in jeder Richtung dasselbe Bild, nicht spiegelverkehrt: dieselbe Stelle der Kachel sitzt an der gedrehten Ecke
        foreach (ushort first in (ushort[])[.. Hangings.All.Select(h => h.First), .. Carpets.All.Select(c => c.First)])
        {
            var north = Mesh(first);
            for (int f = 1; f < 4; f++)
            {
                var turned = Mesh((ushort)(first + f));
                Assert.Equal(north.VertexCount, turned.VertexCount, "gleich viele Ecken");
                for (int i = 0; i < north.VertexCount; i++)
                {
                    float x = north.Positions[i * 3] - 0.5f, z = north.Positions[i * 3 + 2] - 0.5f;
                    for (int t = 0; t < f; t++) (x, z) = (-z, x); // Norden wird Osten
                    Assert.True(System.MathF.Abs(turned.Positions[i * 3] - 0.5f - x) < 0.001f && System.MathF.Abs(turned.Positions[i * 3 + 2] - 0.5f - z) < 0.001f
                        && System.MathF.Abs(north.Uvs[i * 2] - turned.Uvs[i * 2]) < 0.001f && System.MathF.Abs(north.Uvs[i * 2 + 1] - turned.Uvs[i * 2 + 1]) < 0.001f, $"{BlockRegistry.Get(first).Name}, Richtung {f}, Ecke {i}: ({turned.Positions[i * 3] - 0.5f}, {turned.Positions[i * 3 + 2] - 0.5f}) statt ({x}, {z}), Kachel ({turned.Uvs[i * 2]}, {turned.Uvs[i * 2 + 1]}) statt ({north.Uvs[i * 2]}, {north.Uvs[i * 2 + 1]})");
                }
            }
        }

        static MeshData Mesh(ushort id)
        {
            var m = new MeshData();
            Models.Emit(m, Models.Block(id)!, 0, 0, 0, 1, 0);
            return m;
        }
    }

    [Test]
    public static void EveryRecipeGivesItsOwnThing()
    {
        // die Zutaten eines Rezepts ergeben genau dieses, auch bei Eiche, die sonst für jedes Brett steht
        var own = Recipes.All.Where(r => r.Id is >= HomeIds.FirstRecipe and < HomeIds.FirstRecipe + HomeIds.Recipes).ToList();
        Assert.True(own.Count > 200, $"{own.Count} Rezepte");
        foreach (var twice in Recipes.All.Where(r => r.Shape is not null).GroupBy(r => $"{r.Shape}|{string.Join(',', r.Inputs)}|{r.Tool}|{r.Exact}").Where(g => g.Count() > 1 && g.Any(own.Contains)))
            Assert.True(false, "gleiche Zutaten: " + string.Join(", ", twice.Select(r => ItemRegistry.Get(r.Output.Id).Name)));
        var made = own.Select(r => r.Output.Id).ToHashSet();
        for (int w = 0; w < HomeIds.Woods; w++)
            foreach (ushort id in (ushort[])[HomeIds.RailingId(w), HomeIds.ShutterId(w), HomeIds.FlowerBoxId(w)])
                Assert.True(made.Contains(id), $"{BlockRegistry.Get(id).Name}: Rezept");
        for (int c = 0; c < HomeIds.Cloths; c++)
            foreach (ushort id in (ushort[])[HomeIds.CurtainId(c), (ushort)(HomeIds.Cushion + c), (ushort)(HomeIds.Pouf + c)])
                Assert.True(made.Contains(id), $"{BlockRegistry.Get(id).Name}: Rezept");
    }

    [Test]
    public static void EveryPictureOfItsOwn()
    {
        var seen = new Dictionary<int, int>();
        for (int t = BlockRegistry.TileHome0; t < BlockRegistry.TileHome0 + HomePack.AllTiles; t++)
        {
            var hash = new HashCode();
            int painted = 0;
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var c = HomePack.OwnTexel(t, x, y) ?? throw new Exception($"Kachel {t - BlockRegistry.TileHome0}: leer");
                hash.Add(c);
                if (c.A != 0) painted++;
            }
            Assert.True(painted > 300, $"Kachel {t - BlockRegistry.TileHome0}: nur {painted} Punkte");
            Assert.True(seen.TryAdd(hash.ToHashCode(), t), $"Kachel {t - BlockRegistry.TileHome0}: wie {seen[hash.ToHashCode()] - BlockRegistry.TileHome0}");
        }
        Assert.True(HomePack.OwnTexel(BlockRegistry.TileHome0 - 1, 0, 0) is null && HomePack.OwnTexel(BlockRegistry.TileHome0 + HomePack.AllTiles, 0, 0) is null, "nur die eigenen");
    }

    [Test]
    public static void ClothInTheRoomHangsStill()
    {
        foreach (var b in Blocks.Where(b => HomeIds.ItemOf(b.Id) == b.Id && HomeIds.IsSoft(b.Id)))
        {
            var map = new ChunkMap();
            map.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
            map.SetBlock(new BlockPos(5, 5, 5), b.Id);
            Assert.Equal(0f, ChunkMesher.Build(map, new ChunkPos(0, 0, 0)).Opaque.Wind.DefaultIfEmpty(0).Max(), b.Name + ": hält still");
        }
    }

    // ---------------- Satteldecken und Schilde ----------------

    [Test]
    public static void TwentyBlanketsFitTheMounts()
    {
        Assert.Equal(20, DecoBlankets.Every.Count(), "zwanzig Decken");
        Assert.Equal(20, DecoBlankets.Every.Select(b => DecoBlankets.Code(new ItemStack(b, 1))).Distinct().Count(), "jede mit eigener Zahl");
        foreach (ushort id in DecoBlankets.Every)
        {
            byte code = DecoBlankets.Code(new ItemStack(id, 1));
            Assert.True(code != 0 && DecoBlankets.ByCode(code) is not null && Tacks.Fits(Mounts.BlanketSlot, id) && ItemRegistry.MaxStack(id) == DecoBlankets.Stack, ItemRegistry.Get(id).Name);
            foreach (var kind in new[] { EntityKind.Wapiti, EntityKind.Deer })
                Assert.True(AnimalFigures.BlanketFor(kind, Livestock.Female, code) is not null, $"{ItemRegistry.Get(id).Name}: liegt auf {kind}");
        }
        Assert.True(DecoBlankets.ByCode(21) is null, "unbekannte Zahl zeigt nichts");
    }

    [Test]
    public static void ShieldsProtectAsTheirWoodAndMetalSay()
    {
        var oak = ItemRegistry.Shield(HomeShields.Wood(0, 0))!;
        var leather = ItemRegistry.Shield(HomeShields.Leather(0, 0))!;
        var plain = ItemRegistry.Shield(Shields.Of(null, Shields.Sizes[1]))!;
        Assert.True(oak.Flat == 4 && oak.FlatShot == 6, $"Holz mit Metall: {oak.Flat}, {oak.FlatShot}");
        Assert.True(leather.Flat == 4.5 && leather.FlatShot == 7 && leather.Durability > oak.Durability, "Leder fängt mehr ab");
        Assert.Equal(60, ItemRegistry.Shield(HomeShields.Wood(1, 1))!.Durability - ItemRegistry.Shield(HomeShields.Wood(1, 0))!.Durability, "Eisen hält 60 länger als Bronze");
        Assert.Equal(120, ItemRegistry.Shield(HomeShields.Wood(1, 2))!.Durability - ItemRegistry.Shield(HomeShields.Wood(1, 0))!.Durability, "Stahl 120");
        Assert.True(ItemRegistry.Shield(HomeShields.Wood(HomeIds.OldWood, 0))!.Durability < 150, "alte Bretter halten kaum");
        Assert.True(plain.Flat <= oak.Flat, "nicht schwächer als blankes Holz");
        foreach (var d in Items.Where(d => HomeShields.Is(d.Id)))
            Assert.True(d.Shield is not null && ItemRegistry.MaxStack(d.Id) == 1 && Shelves.Fits(ContainerKind.ToolWall, d.Id), $"{d.Name}: am Arm und an der Wand");
    }

    // ---------------- Teppiche ----------------

    [Test]
    public static void ALargeCarpetLiesInOnePieceAndFurnitureStandsOnIt()
    {
        using var rig = OnFloor();
        var big = Carpets.All.First(c => c.Cells == 6);
        rig.Hold(big.First, 1);
        rig.Client.RequestPlace(rig.At(2, 0, 1), Top);
        Assert.Eventually(() => HomeIds.IsCarpet(rig.Block(rig.At(2, 0, 1))), rig.Pump, "er liegt");
        var cells = Carpets.Group(rig.At(2, 0, 1), rig.Block(rig.At(2, 0, 1))).ToList();
        Assert.Eventually(() => cells.All(c => rig.Block(c.Pos) == c.Id), rig.Pump, "alle sechs Zellen");
        Assert.True(cells.Select(c => c.Pos).Distinct().Count() == 6, "sechs Stellen");

        // ein Tisch darauf: Der Teppich bleibt, und nichts kommt zurück
        var at = cells[1].Pos;
        rig.Hold(Furniture.SideTable, 1);
        rig.Client.RequestPlace(at, Top);
        Assert.Eventually(() => rig.Block(at) == Furniture.SideTable, rig.Pump, "der Tisch steht");
        Assert.True(cells.Where(c => c.Pos != at).All(c => rig.Block(c.Pos) == c.Id), "der Rest liegt");
        Assert.Equal(0, rig.Settled(big.First), "kein Teppich doppelt");
        Assert.Equal(cells[1].Id, HomeShapes.CarpetUnder((x, y, z) => rig.Block(at.Offset(x, y, z))), "unter dem Tisch läuft er weiter");
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == cells[1].Id, rig.Pump, "ohne Tisch liegt er wieder ganz da");

        rig.Client.RequestBreak(cells[4].Pos);
        Assert.Eventually(() => cells.All(c => rig.Block(c.Pos) == BlockIds.Air), rig.Pump, "alles auf einmal weg");
        Assert.Equal(1, rig.Settled(big.First), "ein Teppich zurück");

        // ohne Platz
        rig.Build([.. from x in Enumerable.Range(1, 4) from z in Enumerable.Range(-2, 6) where (x + z) % 2 == 0 select (rig.At(x, 0, z), BlockIds.Stone)]);
        rig.Hold(big.First, 1);
        rig.Client.RequestPlace(rig.At(2, 0, 1), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("3 mal 2 freie")), rig.Pump, "kein Platz");
        Assert.True(rig.Client.Inventory.CountOf(big.First) >= 1, "und keiner verloren");
    }

    [Test]
    public static void DiamondsGrowTogetherAndRunnersLineUp()
    {
        using var rig = OnFloor();
        ushort red = HomeIds.Diamond, runner = HomeIds.Runner;
        rig.Hold(red, 4);
        rig.Place(rig.At(2), Top, red, "ein Rautenteppich");
        rig.Place(rig.At(3), Top, red, "daneben noch einer");
        int Mask(BlockPos p) => HomeShapes.Mask(rig.Block(p), (x, y, z) => rig.Block(p.Offset(x, y, z)));
        Assert.True(Mask(rig.At(2)) != 0 && Mask(rig.At(2)) != Mask(rig.At(3)), "sie wachsen zusammen");

        rig.Hold(runner, 4);
        rig.Place(rig.At(2, 0, 2), Top, (ushort)(runner + 1), "in Blickrichtung, längs X");
        rig.Place(rig.At(3, 0, 2), Top, (ushort)(runner + 1), "weiter");
        Assert.True(Mask(rig.At(2, 0, 2)) == HomeShapes.End && Mask(rig.At(3, 0, 2)) == HomeShapes.Start, "Fransen nur außen");
        rig.Build((rig.At(5, 0, 1), runner));
        rig.Place(rig.At(5, 0, 2), Top, runner, "setzt den nächsten in dessen Richtung fort");
    }

    // ---------------- Vorhänge ----------------

    [Test]
    public static void CurtainsMoveTogetherAndHangOnTheirRod()
    {
        using var rig = OnFloor();
        rig.Build(Wall(rig, 4));
        ushort shut = HomeIds.CurtainId(4, East), open = HomeIds.CurtainId(4, East, true);
        rig.Hold(HomeIds.CurtainId(4), 8);
        BlockPos[] all = [rig.At(3, 2, 0), rig.At(3, 2, 1), rig.At(3, 1, 0), rig.At(3, 1, 1)];
        foreach (var p in all) rig.Place(p, West, shut, "er hängt");
        rig.Client.UseBlock(all[3]);
        Assert.Eventually(() => all.All(p => rig.Block(p) == open), rig.Pump, "alle vier gehen auf");
        rig.Place(rig.At(3, 2, 2), West, open, "ein neuer hängt wie die Reihe");
        rig.Client.UseBlock(all[0]);
        Assert.Eventually(() => all.Append(rig.At(3, 2, 2)).All(p => rig.Block(p) == shut), rig.Pump, "und wieder zu");
        Assert.True(!Bulk.Has(rig.Block(all[0])) && !BlockRegistry.IsSolid(rig.Block(all[0])), "man geht hindurch");

        // ohne Wand dahinter halten ihn Reihe und Nachbar darüber; fällt alles weg, fallen alle
        rig.Build((rig.At(4, 1, 0), BlockIds.Air), (rig.At(4, 1, 1), BlockIds.Air));
        Assert.True(all.All(p => rig.Block(p) == shut), "vor der Öffnung hängt er weiter");
        foreach (var p in (BlockPos[])[rig.At(4, 2, 0), rig.At(4, 2, 1), rig.At(4, 2, 2)]) rig.Client.RequestBreak(p);
        Assert.Eventually(() => all.Append(rig.At(3, 2, 2)).All(p => rig.Block(p) == BlockIds.Air), rig.Pump, "ohne Wand fällt die ganze Reihe");
        Assert.Equal(8, rig.Settled(HomeIds.CurtainId(4)), "keiner verloren, keiner doppelt");

        rig.Hold(HomeIds.CurtainId(2), 1);
        rig.Client.RequestPlace(rig.At(1, 0, 1), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Ein Vorhang braucht")), rig.Pump, "nicht frei in den Raum");
    }

    // ---------------- Fensterläden ----------------

    [Test]
    public static void ShuttersPairUpAndOpenTogether()
    {
        using var rig = OnFloor();
        rig.Build(Wall(rig, 4));
        rig.Hold(HomeIds.ShutterId(1), 6);
        // Blick nach Osten: rechts liegt der Süden
        BlockPos left = rig.At(3, 1, 0), right = rig.At(3, 1, 1), above = rig.At(3, 2, 0), aboveRight = rig.At(3, 2, 1);
        ushort Id(ShutterPart part, bool open = false) => HomeIds.ShutterId(1, East, part, open);
        rig.Place(left, West, Id(ShutterPart.Whole), "einer allein");
        rig.Place(right, West, Id(ShutterPart.Right), "der zweite wird der rechte");
        Assert.Eventually(() => rig.Block(left) == Id(ShutterPart.Left), rig.Pump, "und der erste der linke");
        rig.Place(above, West, Id(ShutterPart.Left), "darüber derselbe Flügel");
        rig.Place(aboveRight, West, Id(ShutterPart.Right), "und sein Gegenstück");
        rig.Client.UseBlock(aboveRight);
        Assert.Eventually(() => rig.Block(left) == Id(ShutterPart.Left, true) && rig.Block(right) == Id(ShutterPart.Right, true) && rig.Block(above) == Id(ShutterPart.Left, true)
            && rig.Block(aboveRight) == Id(ShutterPart.Right, true), rig.Pump, "alle vier auf");
        rig.Client.RequestBreak(right);
        Assert.Eventually(() => rig.Block(right) == BlockIds.Air && rig.Block(left) == Id(ShutterPart.Whole, true), rig.Pump, "der übrige steht wieder für sich");
        // mit Umschalt bleibt der neue für sich
        rig.Stand(sneak: true);
        rig.Place(rig.At(3, 1, 3), West, Id(ShutterPart.Whole), "allein");
        rig.Client.RequestPlace(rig.At(3, 1, 4), West);
        Assert.Eventually(() => rig.Block(rig.At(3, 1, 4)) == Id(ShutterPart.Whole), rig.Pump, "auch der zweite");
        Assert.Equal(6 - 5, rig.Settled(HomeIds.ShutterId(1)), "fünf hängen");
    }

    // ---------------- Blumenkasten und Sitze ----------------

    [Test]
    public static void FlowerBoxesArePlantedAndGiveEverythingBack()
    {
        using var rig = OnFloor();
        rig.Build(Wall(rig, 4));
        var at = rig.At(3, 1);
        rig.Hold(HomeIds.FlowerBoxId(0), 1);
        rig.Place(at, West, HomeIds.FlowerBoxId(0, East), "er hängt an der Wand");
        ushort flower = ItemRegistry.All.First(d => Decor.Pottable(d.Id)).Id;
        rig.Hold(flower, 5);
        for (int i = 0; i < 3; i++)
        {
            int left = 4 - i;
            rig.Client.UseBlock(at);
            Assert.Eventually(() => rig.Client.Inventory[0].Count == left, rig.Pump, $"Pflanze {i + 1} steckt");
        }
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("kein Platz")), rig.Pump, "drei passen hinein");
        rig.Hold(HomeIds.FlowerBoxId(1), 1);
        Assert.True(Models.Shown(HomeIds.FlowerBoxId(0, East), [new(flower, 1), new(flower, 1), default]).Count > 0, "man sieht sie");
        rig.Client.RequestBreak(rig.At(4, 1));
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "ohne Wand fällt er");
        Assert.Equal(3, rig.Settled(flower), "mit allen Blumen");
        Assert.Equal(1, rig.Settled(HomeIds.FlowerBoxId(0)), "und dem Kasten");
    }

    [Test]
    public static void OneSitsOnCushionsAndPoufs()
    {
        using var rig = OnFloor();
        foreach (ushort seat in (ushort[])[HomeIds.Cushion + 3, HomeIds.Pouf + HomeIds.Pink])
        {
            var def = Furniture.SeatOf(seat)!;
            Assert.True(def.Turns && def.Recovery > 1 && def.Height is > 1 and < 12, "ein Sitz nach allen Seiten");
            rig.Hold(seat, 1);
            rig.Place(rig.At(2), Top, seat, "steht am Boden");
            rig.Server.ClearInventoryForTest("Anna");
            rig.Client.UseBlock(rig.At(2));
            Assert.Eventually(() => rig.Client.OwnSeat is { } own && own.At == rig.At(2), rig.Pump, "Anna sitzt");
            rig.Client.StandUp(3);
            Assert.Eventually(() => rig.Client.OwnSeat is null, rig.Pump, "und steht auf");
            rig.Build((rig.At(2), BlockIds.Air));
            rig.Stand();
        }
    }

    // ---------------- Geländer ----------------

    [Test]
    public static void RailingsMakeCornersAndRunDownTheStairs()
    {
        using var rig = OnFloor();
        ushort item = HomeIds.RailingId(0);
        rig.Hold(item, 4);
        var at = rig.At(2);
        rig.Client.RequestPlace(at, Top, new PlaceSpot(8, 0, 1));
        Assert.Eventually(() => rig.Block(at) == HomeIds.RailingId(0, 1), rig.Pump, "an der nördlichen Kante");
        rig.Client.RequestPlace(at, Top, new PlaceSpot(15, 0, 8));
        Assert.Eventually(() => rig.Block(at) == HomeIds.RailingId(0, 1 | 2), rig.Pump, "dazu die östliche: eine Ecke");
        rig.Client.RequestPlace(at, Top, new PlaceSpot(15, 0, 8));
        Assert.Equal(4, rig.Settled(item) + 2, "dieselbe Seite noch einmal kostet nichts");
        Assert.Equal(2, HomeShapes.BoxesOf(rig.Block(at), -1).Count, "zwei Wände, die Mitte ist frei");
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "weg");
        Assert.Equal(4, rig.Settled(item), "beide zurück");

        // drei Zellen nebeneinander und eine Treppe nach Osten hinauf
        rig.Build((rig.At(2), Shapes.Stair(0, East)), (rig.At(3), BlockIds.Stone));
        rig.Hold(item, 4);
        foreach (var (x, up) in ((int, int)[])[(1, 0), (2, 1), (3, 1)])
        {
            rig.Client.RequestPlace(rig.At(x, up), Top, new PlaceSpot(8, 0, 1));
            Assert.Eventually(() => rig.Block(rig.At(x, up)) == HomeIds.RailingId(0, 1), rig.Pump, $"Geländer bei {x}");
        }
        int Mask(BlockPos p) => HomeShapes.Mask(rig.Block(p), (x, y, z) => rig.Block(p.Offset(x, y, z)));
        Assert.Equal(East + 1, Mask(rig.At(2, 1)) >> 8, "über der Treppe schräg");
        Assert.Equal(3, Mask(rig.At(2, 1)) & 3, "beide Enden schließen an");
        Assert.True((Mask(rig.At(1)) & 2) != 0 && (Mask(rig.At(3, 1)) & 1) != 0, "und die Nachbarn an sie");
        Assert.True(HomeShapes.Slopes(East, 0) && !HomeShapes.Slopes(East, 1), "nur die Seiten längs der Treppe");
        rig.Build((rig.At(3, 2, 3), BlockIds.Stone));
        rig.Client.RequestPlace(rig.At(2, 2, 3), West);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("festem Boden")), rig.Pump, "nicht in der Luft");
    }

    /// <summary>Man läuft nicht hindurch, steht aber in derselben Zelle dahinter; über der Treppe wird es mit ihr höher, und niemand wird darin eingebaut.</summary>
    [Test]
    public static void ARailingStopsAtItsEdgeOnly()
    {
        var map = new ChunkMap();
        map.PutChunk(new Chunk(new ChunkPos(0, 0, 0), BlockIds.Air));
        var at = new BlockPos(6, 5, 6);
        for (int x = 2; x < 11; x++) for (int z = 2; z < 11; z++) map.SetBlock(new BlockPos(x, 4, z), BlockIds.Stone);
        foreach (ushort id in (ushort[])[HomeIds.RailingId(0, 1), HomeIds.RailingId(HomeIds.IronRailing, 1)])
        {
            map.SetBlock(at, id);
            double Walk(double z, double yaw)
            {
                var body = new PlayerBody { Position = new Vec3d(6.5, 5, z), Yaw = yaw };
                for (int i = 0; i < 90; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
                return body.Position.Z;
            }
            double inside = Walk(8, 0), outside = Walk(4.5, System.Math.PI);
            Assert.True(inside is > 6.4 and < 6.5, $"von innen bis an die Kante ({inside:0.00})");
            Assert.True(outside is > 5.6 and < 5.71, $"von außen gar nicht hinein ({outside:0.00})");
            Assert.True(!PlayerBody.InWayOf(new Vec3d(6.5, 5, 6.6), at, id) && PlayerBody.InWayOf(new Vec3d(6.5, 5, 6.2), at, id), "gesetzt wird es neben einem, nicht in einem");
        }
        map.SetBlock(at.Offset(0, -1, 0), Shapes.Stair(0, East));
        var steps = Bulk.Boxes(map, at.X, at.Y, at.Z, map.GetBlock(at));
        Assert.True(steps.Count == 2 && steps[0].Y1 < steps[1].Y1, "über der Treppe in zwei Stufen");
    }

    // ---------------- Trageseile ----------------

    [Test]
    public static void RopesHangBetweenTwoPointsAndSurviveASave()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos o;
        try
        {
            ushort item = HomeIds.Rope + 1;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                var chats = new List<string>();
                void Pump() => anna.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); });
                o = MechanicsTests.Area(anna, Pump).Offset(0, 0, 2);
                Assert.Eventually(() => anna.World.HasChunk(o.Chunk), Pump, "geladen");
                BlockPos a = o.Offset(-2, 1, 0), b = o.Offset(3, 2, 0);
                server.SetBlocks((a, BlockIds.Stone), (b, BlockIds.Stone), (o.Offset(0, -1, 0), BlockIds.Stone));
                Assert.Eventually(() => anna.World.GetBlock(b) == BlockIds.Stone, Pump, "Pfosten");
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, new ItemStack(item, 8));
                anna.SelectSlot(0);
                anna.SendMove(new Vec3d(o.X + 0.5, o.Y, o.Z + 0.5), 0, 0);
                Assert.Eventually(() => anna.Inventory[0].Count == 8, Pump, "in der Hand");
                Vec3d At(BlockPos p, double x) => new(p.X + x, p.Y + 0.5, p.Z + 0.5);

                anna.TieRope(a, At(a, 1));
                Assert.Eventually(() => anna.RopeStart is not null, Pump, "das erste Ende sitzt");
                anna.TieRope(a, At(a, 1));
                Assert.Eventually(() => anna.RopeStart is null, Pump, "noch einmal: wieder los");
                anna.TieRope(a, At(a, 1));
                anna.TieRope(b, At(b, 0));
                Assert.Eventually(() => anna.Ropes.Count == 1, Pump, "das Seil hängt");
                var rope = anna.Ropes.Values.Single();
                Assert.True(rope.Kind == 1 && rope.Length is > 4 and < 4.3, $"mittlere Dicke, {rope.Length:0.00} lang");
                Assert.Eventually(() => anna.Inventory[0].Count == 6, Pump, "zwei Stück");

                // das Messer schneidet es ab, wenn man es ansieht
                var middle = Rope.Point(rope.A.At, rope.B.At, 0.5);
                var eye = middle + new Vec3d(0, 0, 2);
                Assert.True(rope.Hit(eye, new Vec3d(0, 0, -1), 5) is > 1.9 and < 2.1 && rope.Hit(eye, new Vec3d(0, 1, 0), 5) is null, "der Blick trifft");
                anna.CutRope(rope.Id);
                Thread.Sleep(200);
                Pump();
                Assert.Equal(1, anna.Ropes.Count, "ohne Messer nicht");
                server.SetSlotForTest("Anna", 1, new ItemStack(ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Knife).Id, 1));
                anna.SelectSlot(1);
                Assert.Eventually(() => !anna.Inventory[1].IsEmpty, Pump, "Messer");
                anna.CutRope(rope.Id);
                Assert.Eventually(() => anna.Ropes.Count == 0 && anna.Inventory.CountOf(item) == 8, Pump, "ab, und alles zurück");

                // eine Mauer dazwischen
                anna.SelectSlot(0);
                server.SetBlocks([.. from x in new[] { 0 } from y in Enumerable.Range(0, 5) select (o.Offset(x + 1, y, 0), BlockIds.Stone)]);
                Assert.Eventually(() => anna.World.GetBlock(o.Offset(1, 4, 0)) == BlockIds.Stone, Pump, "Mauer");
                anna.SendMove(new Vec3d(o.X + 1.5, o.Y, o.Z + 2.5), 0, 0); // von hier sieht man beide Pfosten
                anna.TieRope(a, At(a, 1));
                anna.TieRope(b, At(b, 0));
                Assert.Eventually(() => chats.Any(c => c.Contains("im Weg")), Pump, "nicht durch die Mauer");
                server.SetBlocks([.. from y in Enumerable.Range(0, 5) select (o.Offset(1, y, 0), BlockIds.Air)]);
                anna.TieRope(b, At(b, 0));
                Assert.Eventually(() => anna.Ropes.Count == 1, Pump, "ohne Mauer hängt es");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => anna.Poll(_ => { });
                Assert.Eventually(() => anna.Ropes.Count == 1, Pump, "nach dem Laden noch da");
                BlockPos a = o.Offset(-2, 1, 0);
                Assert.Eventually(() => anna.World.HasChunk(a.Chunk), Pump, "geladen");
                server.SetBlocks((a, BlockIds.Air));
                Assert.Eventually(() => anna.Ropes.Count == 0, Pump, "ohne Pfosten fällt es");
                Assert.Eventually(() => server.LooseItemCount(item) + anna.Inventory.CountOf(item) == 8, Pump, "und liegt da");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
