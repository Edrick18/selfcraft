using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Dinge auf den Boden legen: Haufen, Viertel, an die Wand Gelehntes, Lampen. Nichts verschwindet, nichts verdoppelt sich.</summary>
public static class GroundPileTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static readonly ushort Copper = Metals.Ingot(Metal.Copper), Bronze = Metals.Ingot(Metal.Bronze);

    /// <summary>Das Feld wählen und warten, bis der Server es weiß.</summary>
    private static void Hold(BagServerTests.Game g, int slot, ItemStack stack)
    {
        g.Set(slot, stack);
        g.A.SelectSlot(slot);
        g.Idle(120);
    }

    private static ItemStack[] On(BagServerTests.Game g, BlockPos pos) => g.Server.ContainerSlotsForTest(pos);

    // ---------------- Regeln ----------------

    [Test]
    public static void OnlyThingsWithoutAnotherUseLieDown()
    {
        Assert.Equal((4, 1), GroundPiles.Layout(ItemIds.Bread), "Brot");
        Assert.Equal((2, 1), GroundPiles.Layout(ItemIds.FlintAxe), "Axt");
        Assert.Equal((2, 1), GroundPiles.Layout(ItemIds.Paddle), "Paddel");
        Assert.Equal((1, 1), GroundPiles.Layout(ItemIds.TrawlNet), "Schleppnetz");
        Assert.Equal((4, 1), GroundPiles.Layout(BlockIds.OilLamp), "Öllampe");
        Assert.Equal((1, 64), GroundPiles.Layout(Copper), "Barren");
        Assert.Equal((1, 16), GroundPiles.Layout(ItemIds.Coke), "Koks");
        Assert.Equal((1, 12), GroundPiles.Layout(ItemIds.CopperNugget), "Kupferklümpchen, lose");
        Assert.Equal((4, 1), GroundPiles.Layout(ItemIds.Flour), "Mehl");
        Assert.Equal((1, 1), GroundPiles.Layout(ItemIds.Hide), "Rohfell");
        Assert.Equal((4, 1), GroundPiles.Layout(ItemIds.Bowl), "Schüssel wie bisher");
        Assert.Equal((1, 24), GroundPiles.Layout(ItemIds.Brick), "Ziegel");
        ushort[] not = [0, BlockIds.Stone, BlockIds.Planks, ItemIds.Basket, ItemIds.SyntheticPack, ItemIds.Bucket, ItemIds.BucketWater, ItemIds.DryGrass, ItemIds.Firewood, ItemIds.Cart, ItemIds.MineCart];
        foreach (ushort id in not) Assert.Equal((0, 0), GroundPiles.Layout(id), $"{id} nicht");
        for (int n = 1; n <= 64; n++)
        {
            Assert.Equal((ushort)(GroundPiles.From + (n - 1) / 8), GroundPiles.BlockFor([S(Copper, n)]), $"{n} Barren");
            if (n <= 16) Assert.Equal((ushort)(GroundPiles.From + (n - 1) / 2), GroundPiles.BlockFor([S(ItemIds.Charcoal, n)]), $"{n} Kohle");
            Assert.Equal(n > 12 ? (ushort)(GroundPiles.From + (n - 1) / 8) : BlockIds.GroundStorage, GroundPiles.BlockFor([S(ItemIds.CopperNugget, n)]), $"{n} Klümpchen: lose sind sie flach, ein alter Haufen behält seine Höhe");
        }
        Assert.Equal(BlockIds.GroundStorage, GroundPiles.BlockFor([S(ItemIds.Bread)]), "flache Ablage");
    }

    [Test]
    public static void EverythingThatLiesDownIsVisibleInsideItsBlock()
    {
        for (int i = 0; i < GroundPiles.Stages; i++) Assert.Equal(0, Models.Block((ushort)(GroundPiles.From + i))!.Count, "der Haufen selbst hat keinen Kasten, zu sehen ist nur, was darauf liegt");
        foreach (var def in ItemRegistry.All.Where(d => GroundPiles.IsGoods(d.Id)))
        {
            if (!GroundPiles.LiesDown(def.Id)) // volle Becher: stehend, mit ihrem Spiegel
            {
                Assert.True(Models.Shown(BlockIds.GroundStorage, [S(def.Id)]).Count >= 5, $"{def.Name} steht als Gefäß da");
                continue;
            }
            var (spots, most) = GroundPiles.Layout(def.Id);
            int[] walls = GroundPiles.IsLong(def.Id) ? [-1, 0, 1, 2, 3] : [-1]; // lange Dinge auch an jeder der vier Wände
            foreach (int count in most > 1 ? (int[])[1, most / 2, most] : [1])
            foreach (int wall in walls)
            {
                ItemStack[] items = [.. Enumerable.Range(0, 4).Select(i => i < spots ? S(def.Id, count) : ItemStack.Empty)];
                var m = new MeshData();
                Models.EmitGoods(m, items, 1, 0, null, wall < 0 ? BlockIds.GroundStorage : (ushort)(GroundPiles.Leaning + wall));
                Assert.True(!m.IsEmpty, $"{count} × {def.Name} ist zu sehen");
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    float low = i % 3 == 1 ? -0.01f : -0.08f, high = i % 3 == 1 ? 1.06f : 1.08f; // gedreht darf eine Ecke etwas über den Rand
                    Assert.True(m.Positions[i] >= low && m.Positions[i] <= high, $"{count} × {def.Name} ragt aus dem Block: {m.Positions[i]:0.00} (Wand {wall})");
                }
            }
        }
    }

    [Test]
    public static void EveryHeapIsListedOnceAndMakesSense()
    {
        var seen = new HashSet<ushort>();
        foreach (var heap in GroundHeaps.All)
        {
            Assert.True(heap.Shape != PileShape.None && heap.Tall is >= 1 and <= GroundPiles.Stages, $"{heap.Shape} {heap.Size}: passt in einen Block");
            Assert.True(heap.Click >= 1 && heap.Many >= heap.Click && heap.Many <= heap.Size, $"{heap.Shape}: mit Strg nicht weniger als ohne");
            Assert.True(heap.Size % heap.Each == 0, $"{heap.Shape} {heap.Size}: was man sieht, geht auf");
            foreach (ushort item in heap.Items) Assert.True(seen.Add(item), $"{item} steht nur einmal in der Tabelle");
        }
        // Was im Vorbild einen Haufen bildet, bildet auch hier einen
        ushort[] heaps = [ItemIds.Brick, ItemIds.RawBrick, ItemIds.FireBrick, ItemIds.RoofTile, ItemIds.SlatePlate, ItemIds.WoodShingle, ItemIds.Stick, ItemIds.StoneChunk, ItemIds.Bone, ItemIds.ReedStalk,
            ItemIds.Leather, ItemIds.CopperPlate, ItemIds.PlantFiber, ItemIds.FlaxFibers, ItemIds.Linen, ItemIds.Lime, ItemIds.Salt, ItemIds.BambooStakes, ItemIds.Beeswax, ItemIds.Tallow, ItemIds.Gear, ItemIds.SteelRod];
        foreach (ushort id in heaps) Assert.True(GroundPiles.PileSize(id) > 0, $"{ItemRegistry.Get(id).Name}: Haufen");
        Assert.True(ItemRegistry.All.Where(d => OreLumps.Is(d.Id) || CrystalOres.Is(d.Id)).All(d => GroundPiles.PileSize(d.Id) == 12), "jeder Erzklumpen");
        // Kein Handgriff braucht mehr davon auf einmal, als ein Haufen fasst, und keiner lässt mehr liegen, als hinpasst
        foreach (var def in ItemRegistry.All.Where(d => GroundPiles.PileSize(d.Id) > 0)) Assert.True(FireRules.KilnBatch(def.Id) <= GroundPiles.PileSize(def.Id), $"{def.Name}: eine Brenngrube voll");
        foreach (var task in GroundWork.All.Where(t => !t.Spills && GroundPiles.PileSize(t.Output.Id) > 0)) Assert.True(task.Output.Count <= GroundPiles.PileSize(task.Output.Id), $"{ItemRegistry.Get(task.Output.Id).Name} bleibt liegen");
        foreach (ushort block in (ushort[])[BlockIds.Planks, BlockIds.Stone, BlockIds.Torch]) Assert.Equal(0, GroundPiles.PileSize(block), "Blöcke baut man");
        // Leuchten: so hell wie der Block selbst
        var lamp = BlockRegistry.Get(BlockIds.OilLamp);
        Assert.Equal(lamp.LightEmission, BlockRegistry.Get(GroundPiles.BlockFor([ItemStack.Empty, S(ItemIds.Bread), S(BlockIds.OilLamp)])).LightEmission, "die Ablage leuchtet wie die Lampe darin");
        foreach (var kind in Lamps.Kinds.Where(k => GroundPiles.IsLamp(k.First)))
            Assert.Equal(BlockRegistry.Get(kind.First).LightEmission, BlockRegistry.Get(GroundPiles.BlockFor([S(kind.First)])).LightEmission, $"{ItemRegistry.Get(kind.First).Name}: gleich hell");
        foreach (ushort id in (ushort[])[BlockIds.OilLamp, .. Lamps.Kinds.Where(k => GroundPiles.IsLamp(k.First)).Select(k => k.First)])
        {
            var night = new MeshData();
            Models.EmitGoods(night, [S(id)], 0, 0.4f, null, GroundPiles.BlockFor([S(id)]));
            var own = Enumerable.Range(0, night.VertexCount).Where(v => (int)night.Layers[v] == BlockRegistry.TileLampFlame).Select(v => night.BlockLight[v]).ToList();
            if (own.Count > 0) Assert.True(own.All(l => l >= 1), $"{ItemRegistry.Get(id).Name}: Die Flamme leuchtet selbst");
            Assert.True(own.Count > 0 || !BlockRegistry.Get(id).Name.Contains("aterne"), $"{ItemRegistry.Get(id).Name}: brennt am Boden");
            Assert.True(night.BlockLight.Any(l => l < 0.5f), $"{ItemRegistry.Get(id).Name}: das Gehäuse nicht");
        }
        for (int light = GroundPiles.DimmestLamp; light <= GroundPiles.BrightestLamp; light++)
            Assert.True(GroundPiles.IsPlace((ushort)(GroundPiles.Shining + light - GroundPiles.DimmestLamp)) && ContainerRules.KindOf((ushort)(GroundPiles.Shining + light - GroundPiles.DimmestLamp)) == ContainerKind.GroundStorage, "Ablage");
        Assert.True(!GroundPiles.IsPlace(GroundPiles.Shining + 10) && !GroundPiles.IsPlace(GroundPiles.Leaning - 1), "dahinter nichts");
    }

    /// <summary>Rollen und Stränge liegen nebeneinander, nie zwei auf derselben Stelle.</summary>
    [Test]
    public static void CoilsLieSideBySide()
    {
        foreach (var heap in GroundHeaps.All.Where(h => h.Shape == PileShape.Coils))
        foreach (ushort item in heap.Items)
        {
            int one = Models.BuildHeap(item, 1).VertexCount, wide = heap.Row == 4 ? 2 : 3;
            var layer = Models.BuildHeap(item, heap.Row);
            var there = new int[heap.Row];
            for (int v = 0; v < layer.VertexCount; v++)
                there[System.Math.Clamp((int)(layer.Positions[v * 3] * wide), 0, wide - 1) + wide * System.Math.Clamp((int)(layer.Positions[v * 3 + 2] * 2), 0, 1)]++;
            Assert.True(there.All(n => n > one / 2 && n < one * 3 / 2), $"{ItemRegistry.Get(item).Name}: je Platz eins ({string.Join(", ", there)} von je {one} Ecken)");
        }
    }

    /// <summary>Ein Lager ist voller Haufen: Ein ganzer Chunkboden davon muss klein genug sein und schnell fertig werden.</summary>
    [Test]
    public static void AChunkFullOfHeapsIsCheap()
    {
        ushort[] items = [.. GroundHeaps.All.SelectMany(h => h.Items).Where(ItemRegistry.Exists)];
        foreach (ushort id in items) Models.BuildHeap(id, 1); // Körper und Kacheln einmal vorweg, wie im laufenden Spiel
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int faces = 0, most = 0;
        foreach (ushort id in items)
        {
            int n = Models.BuildHeap(id, GroundPiles.PileSize(id)).VertexCount / 4;
            (faces, most) = (faces + n, System.Math.Max(most, n));
        }
        double each = clock.Elapsed.TotalMilliseconds / items.Length;
        Assert.True(faces / items.Length <= 850 && most <= 1700, $"voller Haufen: {faces / items.Length} Flächen im Mittel, höchstens {most}");
        Assert.True(each < 25, $"{each:0.0} ms je neuem Haufen");
        // 256 volle Haufen, wie man sie wirklich hat: wenige Sorten, viele davon. Jeder ist fertig da und wird nur beleuchtet
        clock.Restart();
        int all = 0;
        for (int i = 0; i < 256; i++)
        {
            var m = new MeshData();
            ushort id = items[i * 7 % 24];
            Models.EmitGoods(m, [S(id, GroundPiles.PileSize(id))], 1, 0);
            all += m.VertexCount / 4;
        }
        Assert.True(clock.Elapsed.TotalMilliseconds < 600 && all < 256 * 1700, $"256 Haufen: {clock.Elapsed.TotalMilliseconds:0} ms, {all} Flächen");
    }

    [Test]
    public static void TheClickKnowsItsSideAndWhetherManyAreMeant()
    {
        foreach (byte face in (byte[])[0, 1, 2, 3, 4, 5, Selfcraft.Core.Net.UseBlockMsg.NoFace])
        foreach (bool many in (bool[])[false, true])
        {
            var sent = new Selfcraft.Core.Net.UseBlockMsg(new BlockPos(-5, 70, 12), true, new PlaceSpot(15, 9, 3), many, face);
            using var stream = new MemoryStream();
            sent.Write(new BinaryWriter(stream));
            stream.Position = 0;
            Assert.Equal(sent, Selfcraft.Core.Net.UseBlockMsg.Read(new BinaryReader(stream)), $"Seite {face}, viele {many}");
            Assert.Equal(stream.Length, stream.Position, "ganz gelesen");
        }
    }

    // ---------------- Am Server ----------------

    [Test]
    public static void FourSmallThingsShareABlock()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        ItemStack[] things = [S(ItemIds.Bread, 1, 900_777), S(ItemIds.RawMeat, 1, 900_333), S(ItemIds.Bowl), S(ItemIds.FlaxSeeds)];
        for (int i = 0; i < things.Length; i++)
        {
            Hold(g, i, things[i]);
            g.A.UseBlock(i == 0 ? floor : at, sneak: true);
            g.Wait(() => g.A.Inventory[i].IsEmpty, "hingelegt");
        }
        Assert.Equal(BlockIds.GroundStorage, g.Block(at), "Ablage");
        Assert.True(On(g, at).SequenceEqual(things), "jedes in seinem Viertel, mit seinem Verfall");
        Hold(g, 4, S(ItemIds.Bread, 3));
        g.A.UseBlock(at, sneak: true);
        g.Idle();
        Assert.Equal(3, g.A.Inventory[4].Count, "kein fünftes");
        // aufnehmen: das letzte zuerst
        g.Set(4, ItemStack.Empty);
        for (int i = 3; i >= 0; i--)
        {
            int before = g.A.Inventory.Snapshot().Count(s => !s.IsEmpty);
            g.A.SelectSlot(9);
            g.Idle(100);
            g.A.UseBlock(at);
            g.Wait(() => g.A.Inventory.Snapshot().Count(s => !s.IsEmpty) == before + 1, "aufgenommen");
            Assert.True(g.A.Inventory.Snapshot().Contains(things[i]), $"{ItemRegistry.Get(things[i].Id).Name} unverändert");
        }
        g.Wait(() => g.Block(at) == BlockIds.Air, "leer ist wieder Luft");
    }

    /// <summary>Volle Becher werden anders gezeichnet als liegende Dinge, aber genauso hingestellt und aufgenommen.</summary>
    [Test]
    public static void FullCupsStandOnTheGroundAndComeBack()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        ItemStack[] cups = [S(ItemIds.HerbTea, 1, 900_111), S(ItemIds.Tincture), S(ItemIds.HealingDraught), S(Drinks.All[0].Cup, 1, 900_222)];
        for (int i = 0; i < cups.Length; i++)
        {
            Hold(g, i, cups[i]);
            g.A.UseBlock(i == 0 ? floor : at, sneak: true);
            g.Wait(() => g.A.Inventory[i].IsEmpty, $"{ItemRegistry.Get(cups[i].Id).Name} abgestellt");
        }
        Assert.True(On(g, at).SequenceEqual(cups), "vier Becher, jeder in seinem Viertel, unverändert");
        g.A.SelectSlot(9);
        g.Idle(100);
        for (int left = cups.Length; left > 0; left--)
        {
            g.A.UseBlock(at);
            g.Wait(() => left == 1 ? g.Block(at) == BlockIds.Air : On(g, at).Count(s => !s.IsEmpty) == left - 1, "einer aufgenommen");
        }
        g.Idle();
        foreach (var cup in cups) Assert.Equal(1, g.Everywhere(cup.Id), $"{ItemRegistry.Get(cup.Id).Name}: genau einer ist da");
        Assert.True(cups.All(cup => g.A.Inventory.Snapshot().Contains(cup)), "alle wieder im Gepäck, mit demselben Inhalt");
    }

    [Test]
    public static void BarsGrowIntoAPileAndOntoTheNextBlock()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(Copper, 64));
        g.A.UseBlock(floor, sneak: true);
        g.Wait(() => g.Block(at) == GroundPiles.From, "eine Lage");
        for (int i = 0; i < 63; i++) g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Block(at) == GroundPiles.From + 7, "voller Haufen");
        Assert.True(BlockRegistry.IsSolid(g.Block(at)), "man steht darauf");
        Hold(g, 0, S(Copper, 10));
        for (int i = 0; i < 10; i++) g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Block(at.Offset(0, 1, 0)) == GroundPiles.From + 1, "oben drauf weiter");
        // anderes Metall kommt nicht dazu
        Hold(g, 1, S(Bronze, 2));
        g.A.UseBlock(at.Offset(0, 1, 0), sneak: true);
        g.Idle();
        Assert.Equal(2, g.A.Inventory[1].Count, "Bronze bleibt in der Hand");
        // eins, und mit Umschalt der Rest auf einmal
        g.Set(1, ItemStack.Empty);
        g.A.UseBlock(at.Offset(0, 1, 0));
        g.Wait(() => g.A.Inventory.CountOf(Copper) == 1 && On(g, at.Offset(0, 1, 0))[0].Count == 9, "eins genommen");
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at.Offset(0, 1, 0), sneak: true);
        g.Wait(() => g.A.Inventory.CountOf(Copper) == 10 && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "der Rest auf einmal");
        Assert.Equal(74, g.Everywhere(Copper, at), "kein Barren weg");
        // auf den unteren gezielt, solange einer darauf liegt: genommen wird von oben
        int slot = Enumerable.Range(0, 10).First(i => g.A.Inventory[i].Id == Copper);
        g.A.SelectSlot(slot);
        g.Idle(120);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at.Offset(0, 1, 0)) == GroundPiles.From, "wieder einer oben");
        g.A.UseBlock(at);
        g.Wait(() => g.Block(at.Offset(0, 1, 0)) == BlockIds.Air && g.Block(at) == GroundPiles.From + 7 && On(g, at)[0].Count == 64, "oben nichts mehr, unten noch alles");
        g.Idle();
        Assert.Equal(74, g.Everywhere(Copper, at), "alle noch da");
        // abgebaut fällt alles heraus
        g.Server.SetBlocks([(floor, BlockIds.Air)]);
        g.Wait(() => g.Block(at) == BlockIds.Air || g.Everywhere(Copper, at) == 74, "ohne Boden");
        g.Idle();
        Assert.Equal(74, g.Everywhere(Copper, at), "auch ohne Boden alles da");
    }

    [Test]
    public static void GrassDoesNotTurnTheLyingThingsIntoAKiln()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(ItemIds.RawBowl));
        g.A.UseBlock(floor, sneak: true);
        g.Wait(() => g.Block(at) == BlockIds.GroundStorage, "Schüssel steht");
        Hold(g, 1, S(ItemIds.Bread));
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory[1].IsEmpty, "Brot daneben");
        Hold(g, 2, S(ItemIds.DryGrass, 10));
        g.A.UseBlock(at, sneak: true);
        g.Idle();
        Assert.True(g.Block(at) == BlockIds.GroundStorage && g.A.Inventory[2].Count == 10, "keine Brenngrube mit Brot darin");
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Bread) == 1, "Brot aufgenommen");
        g.A.SelectSlot(2);
        g.Idle(120);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at) == BlockIds.KilnGrass, "jetzt schon");
    }

    [Test]
    public static void PilesSurviveSavingAndTwoGreedyHands()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                at = g.Feet.Offset(2, 0, 0);
                Hold(g, 0, S(ItemIds.Charcoal, 9));
                g.A.UseBlock(at.Offset(0, -1, 0), sneak: true);
                g.Wait(() => GroundPiles.Is(g.Block(at)), "Haufen");
                for (int i = 0; i < 4; i++) g.A.UseBlock(at, sneak: true);
                g.Wait(() => g.A.Inventory[0].IsEmpty, "neun Kohle, je Klick zwei");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.Block(at) == GroundPiles.From + 4, "Haufen nach dem Laden so hoch wie vorher");
                Assert.Equal(S(ItemIds.Charcoal, 9), On(g, at)[0], "Inhalt");
                g.Wait(() => g.A.Displays.ContainsKey(at), "zu sehen");
                g.B = g.Join("Ben");
                g.Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
                g.Fresh();
                g.A.SelectSlot(0);
                g.B.SelectSlot(9);
                g.Idle(150);
                for (int i = 0; i < 12; i++)
                {
                    g.A.UseBlock(at);
                    g.B.UseBlock(at);
                }
                g.Wait(() => g.Block(at) == BlockIds.Air, "alles genommen");
                g.Idle();
                Assert.Equal(9, g.Server.CountForTest(ItemIds.Charcoal), "neun, nicht mehr");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Haufen, Wände, Lampen ----------------

    private static readonly PlaceSpot NorthWest = new(3, 15, 3), NorthEast = new(12, 15, 3), SouthWest = new(3, 15, 12), SouthEast = new(12, 15, 12);

    [Test]
    public static void OneClickLaysAsManyAsTheThingAsksFor()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(ItemIds.BambooStakes, 50));
        g.A.UseBlock(floor, sneak: true, SouthEast);
        g.Wait(() => On(g, at) is [{ Count: 2 }, ..], "zwei Stangen, im ersten Feld");
        g.A.UseBlock(at, sneak: true, SouthEast, many: true);
        g.Wait(() => On(g, at)[0].Count == 12 && g.Block(at) == GroundPiles.From + 1, "mit Strg zehn mehr");
        for (int i = 0; i < 4; i++) g.A.UseBlock(at, sneak: true, many: true);
        g.Wait(() => On(g, at)[0].Count == 50 && g.A.Inventory[0].IsEmpty, "der Rest passt noch");
        // Etwas anderes auf den vollen Haufen, aber nicht zwischen die Stangen
        Hold(g, 1, S(ItemIds.Brick, 3));
        g.A.UseBlock(at, sneak: true, many: true);
        g.Wait(() => g.A.Inventory[1].IsEmpty && On(g, at.Offset(0, 1, 0)) is [{ Id: ItemIds.Brick, Count: 3 }, ..], "Ziegel oben drauf");
        Hold(g, 2, S(ItemIds.Bone, 5));
        g.A.UseBlock(at, sneak: true);
        g.Idle();
        Assert.Equal(5, g.A.Inventory[2].Count, "auf einen angefangenen Haufen kommt nichts anderes");
        // Nehmen: von oben, zwei und mit Strg zehn
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Brick) == 3 && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "die Ziegel zuerst");
        g.A.SelectSlot(8);
        g.Idle(120);
        g.A.UseBlock(at);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.BambooStakes) == 2, "zwei Stangen");
        g.A.UseBlock(at, many: true);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.BambooStakes) == 12, "zehn mehr");
        // auch mit etwas anderem in der Hand
        Hold(g, 3, S(ItemIds.FlintKnife));
        g.A.UseBlock(at);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.BambooStakes) == 14 && g.A.Inventory[3].Id == ItemIds.FlintKnife, "mit dem Messer in der Hand");
        Assert.Equal(50, g.Everywhere(ItemIds.BambooStakes, at), "keine Stange weg");
        // Ein Haufen, der den Block nicht füllt, trägt nichts
        var sticks = floor.Offset(0, 1, 2);
        Hold(g, 4, S(ItemIds.Stick, 42));
        for (int i = 0; i < 3; i++) g.A.UseBlock(i == 0 ? floor.Offset(0, 0, 2) : sticks, sneak: true, many: true);
        g.Wait(() => g.A.Inventory[4].IsEmpty && On(g, sticks)[0].Count == 42, "zweiundvierzig Stöcke");
        Hold(g, 5, S(ItemIds.Brick, 3));
        g.A.UseBlock(sticks, sneak: true);
        g.Idle();
        Assert.True(g.A.Inventory[5].Count == 3 && g.Block(sticks.Offset(0, 1, 0)) == BlockIds.Air, "darauf liegt nichts");
    }

    [Test]
    public static void StonesAndClayBecomeAHeapWithBothKeys()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        Hold(g, 0, S(ItemIds.StoneChunk, 40));
        g.A.UseBlock(floor, sneak: true, many: true);
        g.Wait(() => GroundPiles.Is(g.Block(floor.Offset(0, 1, 0))) && On(g, floor.Offset(0, 1, 0))[0].Count == 16, "sechzehn Steine als Haufen");
        g.A.UseBlock(floor.Offset(0, 0, 2));
        g.Wait(() => g.Block(floor.Offset(0, 1, 2)) is not BlockIds.Air and var work && !GroundPiles.IsPlace(work), "ohne Tasten ein Werkstück");
    }

    [Test]
    public static void TheQuarterUnderTheCursorIsMeant()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(ItemIds.Bread, 1, 900_777));
        g.A.UseBlock(floor, sneak: true, SouthEast, face: 2);
        g.Wait(() => On(g, at) is [_, _, _, { Id: ItemIds.Bread }], "hinten rechts");
        Hold(g, 1, S(ItemIds.FlaxSeeds, 4));
        g.A.UseBlock(at, sneak: true, NorthEast);
        g.Wait(() => On(g, at)[1].Id == ItemIds.FlaxSeeds, "vorn rechts");
        g.A.UseBlock(at, sneak: true, SouthEast);
        g.Wait(() => On(g, at)[0].Id == ItemIds.FlaxSeeds, "das Viertel ist belegt: ins erste freie");
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at, spot: SouthEast);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Bread) == 1 && On(g, at)[3].IsEmpty, "genommen, worauf man zeigt");
        Assert.Equal(1, On(g, at)[1].Count, "das andere bleibt");
        // Zwei Äxte füllen einen Block, neben Kleinem haben sie keinen Platz
        Hold(g, 2, S(ItemIds.FlintAxe, 1, 5));
        g.A.UseBlock(at, sneak: true, SouthWest);
        g.Idle();
        Assert.Equal(ItemIds.FlintAxe, g.A.Inventory[2].Id, "nicht zwischen die Samen");
        var other = floor.Offset(0, 0, 2);
        foreach (int slot in (int[])[2, 3, 4])
        {
            Hold(g, slot, S(ItemIds.FlintAxe, 1, 5 + slot));
            g.A.UseBlock(slot == 2 ? other : other.Offset(0, 1, 0), sneak: true, SouthWest);
            g.Idle(200);
        }
        Assert.True(On(g, other.Offset(0, 1, 0)) is [{ Data: 8 }, { Data: 7 }, { IsEmpty: true }, { IsEmpty: true }], "je Hälfte eine");
        Assert.Equal(ItemIds.FlintAxe, g.A.Inventory[4].Id, "die dritte bleibt in der Hand");
    }

    [Test]
    public static void LongToolsLeanAgainstTheWallAndLieDownWithoutIt()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var wall = g.Feet.Offset(3, 0, 0); // steht im Osten der Stelle davor
        var at = wall.Offset(-1, 0, 0);
        g.Server.SetBlocks([(wall, BlockIds.Planks)]);
        g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand");
        Hold(g, 0, S(ItemIds.FlintAxe, 1, 3));
        g.A.UseBlock(wall, sneak: true, new PlaceSpot(0, 8, 13), face: 1);
        g.Wait(() => g.Block(at) == GroundPiles.Leaning + 1 && On(g, at)[1].Data == 3, "lehnt an der Ostwand, auf der Seite, auf die man zeigt");
        Assert.True(BlockRegistry.Get(g.Block(at)).Interactable && !BlockRegistry.IsSolid(g.Block(at)), "anfassbar, nicht im Weg");
        Hold(g, 1, S(ItemIds.FlintAxe, 1, 4));
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => On(g, at)[0].Data == 4, "die zweite daneben");
        Hold(g, 2, S(ItemIds.Bread, 1, 900_777)); // mit fester Frist, sonst stempelt der Server sie vielleicht vor dem Vergleich
        g.A.UseBlock(wall, sneak: true, new PlaceSpot(0, 8, 8), face: 1);
        g.Idle();
        Assert.Equal(ItemIds.Bread, g.A.Inventory[2].Id, "Brot lehnt nicht");
        // Ohne die Wand liegen beide flach
        g.A.RequestBreak(wall);
        g.Wait(() => g.Block(wall) == BlockIds.Air && g.Block(at) == BlockIds.GroundStorage, "hingelegt");
        Assert.True(On(g, at) is [{ Data: 4 }, { Data: 3 }, ..], "beide noch da");
        // Ohne Boden vor der Wand geht es nicht
        g.Server.SetBlocks([(wall, BlockIds.Planks), (at.Offset(0, 0, 0), BlockIds.Air), (wall.Offset(0, 1, 0), BlockIds.Planks)]);
        g.Wait(() => g.Block(wall.Offset(0, 1, 0)) == BlockIds.Planks, "höhere Wand");
        Hold(g, 3, S(ItemIds.FlintAxe, 1, 9));
        g.A.UseBlock(wall.Offset(0, 1, 0), sneak: true, new PlaceSpot(0, 8, 8), face: 1);
        g.Idle();
        Assert.True(g.A.Inventory[3].Id == ItemIds.FlintAxe && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "schwebt nicht");
    }

    [Test]
    public static void AHeapWithoutGroundSlidesDownInOnePiece()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var pillar = g.Feet.Offset(2, 0, 0);
        var at = pillar.Offset(0, 1, 0);
        g.Server.SetBlocks([(pillar, BlockIds.Planks)]);
        g.Wait(() => g.Block(pillar) == BlockIds.Planks, "Sockel");
        Hold(g, 0, S(Copper, 64));
        g.A.UseBlock(pillar, sneak: true, face: 2);
        g.Wait(() => g.Block(at) == GroundPiles.From, "liegt");
        for (int i = 0; i < 16; i++) g.A.UseBlock(at, sneak: true, many: true);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Block(at) == GroundPiles.From + 7, "voll");
        Hold(g, 1, S(ItemIds.Bread, 1, 900_777));
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at.Offset(0, 1, 0)) == BlockIds.GroundStorage, "Brot auf den Barren");
        g.A.RequestBreak(pillar);
        g.Wait(() => g.Block(pillar) == GroundPiles.From + 7 && g.Block(at) == BlockIds.GroundStorage && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "alles eins tiefer");
        Assert.True(On(g, pillar)[0].Count == 64 && On(g, at).Contains(S(ItemIds.Bread, 1, 900_777)), "mit allem, was darin lag");
        g.Idle();
        Assert.True(g.Lying(Copper).Count == 0 && g.Lying(ItemIds.Bread).Count == 0, "nichts verstreut");
    }

    [Test]
    public static void ALampOnTheGroundKeepsBurning()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(ItemIds.Bread));
        g.A.UseBlock(floor, sneak: true, NorthWest, face: 2);
        g.Wait(() => g.Block(at) == BlockIds.GroundStorage, "Brot");
        Hold(g, 1, S(BlockIds.OilLamp));
        g.A.UseBlock(at, sneak: true, SouthEast);
        g.Wait(() => BlockRegistry.Get(g.Block(at)).LightEmission == BlockRegistry.Get(BlockIds.OilLamp).LightEmission && On(g, at)[3].Id == BlockIds.OilLamp, "die Lampe leuchtet daneben");
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at, spot: SouthEast);
        g.Wait(() => g.Block(at) == BlockIds.GroundStorage && g.A.Inventory.CountOf(BlockIds.OilLamp) == 1, "ohne sie ist es wieder dunkel");
    }

    [Test]
    public static void ThingsFromOldWorldsStayWhereTheyLie()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var at = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks([(at, BlockIds.GroundStorage)]);
        g.Wait(() => g.Block(at) == BlockIds.GroundStorage, "Ablage");
        ItemStack[] old = [S(ItemIds.Stick), S(ItemIds.Bone), S(ItemIds.FlintAxe, 1, 7), S(ItemIds.Leather)];
        for (int i = 0; i < 4; i++) g.Server.PutInContainerForTest(at, i, old[i]);
        var m = new MeshData();
        Models.EmitGoods(m, old, 1, 0);
        Assert.True(Models.GoodsShown(BlockIds.GroundStorage, old) == 4 && !m.IsEmpty, "alle vier zu sehen");
        g.A.SelectSlot(9);
        g.Idle(200);
        foreach (int left in (int[])[3, 2, 1])
        {
            g.A.UseBlock(at);
            g.Wait(() => On(g, at).Count(x => !x.IsEmpty) == left, "eins genommen");
        }
        Assert.Equal(GroundPiles.From, g.Block(at), "der letzte Stock ist ein kleiner Haufen");
        g.A.UseBlock(at);
        g.Wait(() => g.Block(at) == BlockIds.Air, "leer");
        foreach (var x in old) Assert.Equal(1, g.A.Inventory.CountOf(x.Id), $"{ItemRegistry.Get(x.Id).Name} im Gepäck");
    }

    [Test]
    public static void ABrickHeapFitsTheKilnUpToTwelve()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(ItemIds.RawBrick, 13));
        g.A.UseBlock(floor, sneak: true, many: true);
        g.Wait(() => g.Block(at) == GroundPiles.From + 1, "vier");
        for (int i = 0; i < 3; i++) g.A.UseBlock(at, sneak: true, many: true);
        g.Wait(() => g.A.Inventory[0].IsEmpty && On(g, at)[0].Count == 13, "dreizehn");
        Hold(g, 1, S(ItemIds.DryGrass, 10));
        g.A.UseBlock(at, sneak: true);
        g.Idle();
        Assert.True(GroundPiles.Is(g.Block(at)) && g.A.Inventory[1].Count == 10, "zu viele für eine Grube");
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at);
        g.Wait(() => On(g, at)[0].Count == 12, "einer weg");
        g.A.SelectSlot(1);
        g.Idle(120);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at) == BlockIds.KilnGrass, "zugedeckt");
        Assert.Equal(S(ItemIds.RawBrick, 12), On(g, at)[0], "die Ziegel darunter");
        Assert.Equal(12, Models.Shown(BlockIds.KilnGrass, On(g, at)).Count, "und man sieht sie");
    }

    // ---------------- Was vor dem Aufnehmen kommt ----------------

    /// <summary>Rechtsklick nimmt auch mit etwas in der Hand auf, aber Feuerbohrer und Fackel zünden an: Feuerstelle, Meiler und Brenngrube verlieren dabei nichts.</summary>
    [Test]
    public static void FireStartersLightAndTakeNothing()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        BlockPos fire = g.Feet.Offset(2, 0, 0), kiln = g.Feet.Offset(-2, -1, 0), wood = g.Feet.Offset(0, 0, 3), top = wood.Offset(0, 1, 0);
        g.Server.SetBlocks([(fire, BlockIds.Campfire), .. new[] { (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0) }.Select(d => (kiln.Offset(d.Item1, d.Item2, d.Item3), BlockIds.Granite)), (kiln, BlockIds.PitKiln),
            (wood, BlockIds.FirewoodPile), (top, BlockIds.Campfire)]);
        g.Wait(() => g.Block(top) == BlockIds.Campfire && g.Block(kiln) == BlockIds.PitKiln, "Feuerstelle, Grube und Meiler stehen");
        foreach (var at in new[] { fire, top }) g.Server.PutInContainerForTest(at, ContainerRules.FuelSlot, S(ItemIds.Firewood, 4));
        g.Server.PutInContainerForTest(wood, 0, S(ItemIds.Firewood, 32));
        ItemStack[] filled = [S(ItemIds.RawBowl), default, default, default, S(ItemIds.DryGrass, FireRules.KilnGrass), S(ItemIds.Stick, FireRules.KilnSticks), S(ItemIds.Firewood, FireRules.KilnFuel)];
        for (int i = 0; i < filled.Length; i++) g.Server.PutInContainerForTest(kiln, i, filled[i]);
        g.Idle(200);
        foreach (ushort starter in (ushort[])[ItemIds.FireDrill, BlockIds.Torch])
        {
            Hold(g, 0, S(starter));
            foreach (var at in new[] { fire, kiln, wood, top })
            {
                g.A.UseBlock(at);
                g.Idle(120);
                g.A.CloseInventory();
            }
            Assert.True(On(g, wood)[0].Count == 32 && On(g, kiln).Take(filled.Length).SequenceEqual(filled) && On(g, fire)[ContainerRules.FuelSlot].Count == 4 && On(g, top)[ContainerRules.FuelSlot].Count == 4
                && g.A.Inventory.CountOf(ItemIds.Firewood) == 0, $"{ItemRegistry.Get(starter).Name}: nichts genommen");
        }
        foreach (var (at, lit) in new[] { (fire, BlockIds.CampfireLit), (kiln, BlockIds.PitKilnLit), (top, BlockIds.PitFire) })
        {
            g.A.Ignite(at, false);
            g.Idle((int)(GameServer.IgniteSecondsWith(g.Block(at), BlockIds.Torch) * 1000) + 200);
            g.A.Ignite(at, true);
            g.Wait(() => g.Block(at) == lit, $"{BlockRegistry.Get(lit).Name} brennt");
        }
    }

    /// <summary>Handgriffe gehen vor: Der Hammer nimmt kein Erz auf, sondern schlägt zu, und an heißen Barren verbrennt sich, wer keine Zange hat.</summary>
    [Test]
    public static void WorkAndHotMetalComeBeforeTaking()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        ushort lump = OreLumps.All.First();
        void Lay(BlockPos p, ItemStack stack)
        {
            g.Server.SetBlocks([(p, GroundPiles.BlockFor([stack]))]);
            g.Wait(() => GroundPiles.IsPlace(g.Block(p)), "Platz");
            g.Server.PutInContainerForTest(p, 0, stack);
            g.Wait(() => g.A.Displays.TryGetValue(p, out var there) && there[0].Count == stack.Count, "liegt da");
        }
        Lay(at, S(lump, 6));
        for (int x = 0; x <= 10; x++)
        for (int z = 0; z <= 10; z++)
            Assert.Equal(0, GroundWork.Aim(g.A.Displays[at], S(ItemIds.WoodMallet), x / 10.0, z / 10.0), "überall auf dem Haufen ist ein Klumpen gemeint");
        Hold(g, 0, S(ItemIds.WoodMallet));
        g.A.UseBlock(at);
        g.Idle();
        Assert.True(On(g, at)[0].Count == 6 && g.A.Inventory.CountOf(lump) == 0, "mit dem Klöpfel nimmt man keinen Klumpen auf");
        Hold(g, 0, S(ItemIds.FlintKnife));
        g.A.UseBlock(at);
        g.Wait(() => On(g, at)[0].Count == 5 && g.A.Inventory.CountOf(lump) == 1, "mit dem Messer schon");
        // Heiße Barren: ohne Zange verbrennt man sich und lässt sie fallen, mit der Zange in der Haupthand kommen sie in die andere
        g.Fresh();
        var hot = floor.Offset(0, 1, 2);
        Lay(hot, S(Copper, 5, 900));
        float before = g.A.Stats!.Health;
        Hold(g, 0, S(ItemIds.FlintKnife));
        g.A.UseBlock(hot);
        g.Wait(() => g.A.Stats!.Health < before && g.Lying(Copper).Count == 1, "verbrannt und fallen gelassen");
        Assert.True(g.A.Inventory.CountOf(Copper) == 0 && On(g, hot)[0].Count == 4, "nur der eine");
        Hold(g, 0, S(ItemIds.SteelTongs));
        float burnt = g.A.Stats!.Health;
        g.A.UseBlock(hot);
        g.Wait(() => g.A.OffHand is { Count: 1 } piece && piece.Id == Copper, "mit der Zange in die andere Hand");
        g.Idle();
        Assert.True(g.A.Stats!.Health >= burnt && On(g, hot)[0].Count == 3, "ohne sich zu verbrennen");
    }

    /// <summary>
    /// Was man mit dem Ding in der Hand am abgestellten Topf tun kann, geht vor: versiegeln, schöpfen, füllen. Ist es schon getan, geschieht nichts. Erst mit etwas
    /// anderem in der Hand nimmt man ihn auf.
    /// </summary>
    [Test]
    public static void HandlingAPotComesBeforeTakingIt()
    {
        using var g = new BagServerTests.Game();
        var at = g.Feet.Offset(2, 0, 0);
        ushort open = Cooking.CrockMeal(MealKind.Soup), shut = Cooking.CrockMeal(MealKind.Soup, seal: true);
        void Stand(ItemStack pot)
        {
            g.Fresh();
            g.Server.SetBlocks((at, BlockIds.Air));
            g.Server.SetBlocks((at, GroundPiles.BlockFor([pot])));
            g.Server.PutInContainerForTest(at, 0, pot);
            g.Wait(() => g.A.Displays.TryGetValue(at, out var there) && there[0].Id == pot.Id, $"{ItemRegistry.Get(pot.Id).Name} steht da");
        }
        void Click(ItemStack held, Func<bool> done, string what)
        {
            Hold(g, 0, held);
            g.A.UseBlock(at);
            g.Wait(done, what);
        }
        void Again(string what)
        {
            var (pot, held) = (On(g, at)[0].Id, g.A.Inventory[0]);
            g.A.UseBlock(at);
            g.Idle();
            Assert.True(GroundPiles.IsPlace(g.Block(at)) && On(g, at)[0].Id == pot && g.A.Inventory[0].Id == held.Id && g.A.Inventory[0].Count == held.Count && g.A.Inventory.CountOf(pot) == 0, $"{what}: beim zweiten Klick geschieht nichts");
        }

        foreach (ushort sealant in (ushort[])[ItemIds.Beeswax, ItemIds.Tallow])
        {
            Stand(S(open, 1, 3));
            Click(S(sealant, 3), () => On(g, at)[0].Id == shut && g.A.Inventory[0].Count == 2, "versiegelt");
            Again("versiegelt");
            Click(S(ItemIds.Bowl), () => g.A.Inventory.CountOf(ItemIds.BowlSoup) == 1 && On(g, at)[0] is var left && left.Id == open && Cooking.Servings(left) == 2, "eine Portion geschöpft, das Siegel ist gebrochen");
        }

        Stand(S(ItemIds.Crock));
        Click(S(ItemIds.DryGrass, ShroomFarm.GrassPerCrock + 2), () => On(g, at)[0].Id == ItemIds.SpawnCrock && g.A.Inventory[0].Count == 2, "Trockengras im Topf");
        Again("genug Trockengras");
        Click(Barrels.Bucket(ItemIds.WaterLiquid, 5), () => SpawnItems.HasWater(On(g, at)[0]) && Barrels.LitersIn(g.A.Inventory[0]) == 4, "ein Liter Wasser");
        Again("genug Wasser");
        Assert.Equal(4, Barrels.LitersIn(g.A.Inventory[0]), "der Eimer behält seinen Rest");
        Click(S(Mushrooms.All[0].Id, 2), () => SpawnItems.IsComplete(On(g, at)[0]) && g.A.Inventory[0].Count == 1, "ein Pilz");
        Again("ein Pilz reicht");
        Click(S(ItemIds.Beeswax, 3), () => On(g, at)[0].Id == ItemIds.SpawnCrockSealed && g.A.Inventory[0].Count == 2, "der Ansatz ist versiegelt");
        Again("der Ansatz ist versiegelt");
        Click(S(ItemIds.FlintKnife), () => g.Block(at) == BlockIds.Air && g.A.Inventory.CountOf(ItemIds.SpawnCrockSealed) == 1, "mit dem Messer in der Hand nimmt man ihn auf");
    }

    /// <summary>Mit Umschalt baut man Blöcke an und auf einen Haufen, ohne ihn anzufassen.</summary>
    [Test]
    public static void BlocksAreBuiltOntoAHeapWithShift()
    {
        foreach (ushort heap in (ushort[])[GroundPiles.From + 7, GroundPiles.From, BlockIds.GroundStorage, BlockIds.FirewoodPile, BlockIds.FirewoodPile1])
        {
            foreach (ushort held in (ushort[])[BlockIds.Planks, BlockIds.Stone, BlockIds.Log, BlockIds.Chest]) Assert.True(GroundPiles.BuildsOn(heap, held), $"{BlockRegistry.Get(held).Name} an {BlockRegistry.Get(heap).Name}");
            foreach (ushort held in (ushort[])[0, ItemIds.Brick, ItemIds.Firewood, ItemIds.DryGrass, BlockIds.OilLamp, ItemIds.FlintAxe]) Assert.True(!GroundPiles.BuildsOn(heap, held), $"{held} wird gelegt, nicht gebaut");
        }
        Assert.True(!GroundPiles.BuildsOn(BlockIds.FirewoodPile, BlockIds.Torch) && !GroundPiles.BuildsOn(BlockIds.Campfire, BlockIds.Planks) && !GroundPiles.BuildsOn(BlockIds.PitKiln, BlockIds.Log), "Feuer und Grube wie bisher");
        using var g = new BagServerTests.Game();
        g.Fresh();
        var at = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks([(at, (ushort)(GroundPiles.From + 7))]);
        g.Wait(() => GroundPiles.Is(g.Block(at)), "Haufen");
        g.Server.PutInContainerForTest(at, 0, S(Copper, 64));
        Hold(g, 0, S(BlockIds.Planks, 2));
        g.A.RequestPlace(at.Offset(0, 1, 0), 2);
        g.A.RequestPlace(at.Offset(0, 0, 1), 4);
        g.Wait(() => g.Block(at.Offset(0, 1, 0)) == BlockIds.Planks && g.Block(at.Offset(0, 0, 1)) == BlockIds.Planks, "darauf und daneben");
        Assert.True(On(g, at)[0].Count == 64 && g.Block(at) == GroundPiles.From + 7, "der Haufen bleibt, wie er ist");
    }

    // ---------------- Kein Stück mehr, keins weniger ----------------

    /// <summary>In ein Feld passen 16 Barren, auf den Haufen 64: Was man hinlegt, bekommt man in gleicher Zahl zurück, aufgenommen wie abgebaut.</summary>
    [Test]
    public static void AHeapGivesBackExactlyWhatWasLaidDown()
    {
        foreach (ushort item in (ushort[])[Copper, ItemIds.Brick, ItemIds.Charcoal, ItemIds.CopperNugget, ItemIds.Linen, ItemIds.Firewood])
        {
            using var g = new BagServerTests.Game();
            var floor = g.Feet.Offset(2, -1, 0);
            var at = floor.Offset(0, 1, 0);
            string name = ItemRegistry.Get(item).Name;
            bool wood = item == ItemIds.Firewood;
            int size = wood ? FireRules.PileMax : GroundPiles.PileSize(item), max = ItemRegistry.MaxStack(item), many = wood ? Piles.PerClick(true) : GroundPiles.PerClick(item, true);
            void LayAll()
            {
                bool begun = false;
                foreach (int slot in Enumerable.Range(0, 9).Where(i => g.A.Inventory[i].Id == item && !g.A.Inventory[i].IsEmpty).ToList())
                {
                    g.A.SelectSlot(slot);
                    g.Idle(120);
                    for (int left = g.A.Inventory[slot].Count; left > 0; left -= many)
                    {
                        g.A.UseBlock(begun ? at : floor, sneak: true, many: true);
                        if (!begun) g.Wait(() => g.Block(at) != BlockIds.Air, $"{name}: begonnen");
                        begun = true;
                    }
                    g.Wait(() => g.A.Inventory[slot].IsEmpty, $"{name}: Feld {slot} hingelegt");
                }
                Assert.True(On(g, at)[0] == S(item, size) && g.Everywhere(item, at) == size, $"{name}: {On(g, at)[0].Count} von {size} liegen da");
            }

            g.Fresh();
            for (int i = 0; i * max < size; i++) g.Set(i, S(item, System.Math.Min(max, size - i * max)));
            LayAll();
            g.A.SelectSlot(9);
            g.Idle(120);
            for (int k = 0; k < 40 && g.Block(at) != BlockIds.Air; k++)
            {
                g.A.UseBlock(at, sneak: !wood, many: true);
                g.Idle(60);
            }
            g.Wait(() => g.Block(at) == BlockIds.Air && g.A.Inventory.CountOf(item) == size, $"{name}: alles wieder da");
            Assert.True(g.Everywhere(item) == size && g.A.Inventory.Snapshot().All(s => s.Id != item || s.Count <= max), $"{name}: in passenden Stapeln");
            LayAll();
            g.A.RequestBreak(at);
            g.Wait(() => g.Block(at) == BlockIds.Air, $"{name}: abgebaut");
            g.Idle();
            Assert.Equal(size, g.Everywhere(item), $"{name}: abgebaut, und nichts fehlt");
        }
    }

    /// <summary>In Welten von früher sind manche Haufen größer als heute, und manches liegt heute gar nicht mehr als Haufen da: Es bleibt liegen und lässt sich abtragen.</summary>
    [Test]
    public static void LargerHeapsFromOldWorldsLoseNothing()
    {
        ushort lump = OreLumps.All.First();
        ItemStack[] old = [S(lump, 64), S(ItemIds.Flour, 64), S(ItemIds.Brick, 64), S(ItemIds.Hide, 16), S(ItemIds.Charcoal, 32), S(ItemIds.CopperNugget, 9)];
        foreach (var heap in old)
        {
            var m = new MeshData();
            Models.EmitGoods(m, [heap], 1, 0);
            Assert.True(!m.IsEmpty && m.Positions.All(p => p is >= -0.08f and <= 1.08f), $"{heap.Count} × {ItemRegistry.Get(heap.Id).Name}: zu sehen, im Block");
        }
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos[] at;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                at = [.. old.Select((_, i) => g.Feet.Offset(2, 0, i - 3))];
                g.Server.SetBlocks([.. at.Select(p => (p, (ushort)(GroundPiles.From + 7)))]);
                g.Wait(() => at.All(p => GroundPiles.Is(g.Block(p))), "sechs Haufen");
                for (int i = 0; i < old.Length; i++) g.Server.PutInContainerForTest(at[i], 0, old[i]);
                g.Idle();
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => at.All(p => g.A.Displays.ContainsKey(p)), "nach dem Laden zu sehen");
                g.Wait(() => g.Block(at[5]) == BlockIds.GroundStorage, "neun Klümpchen liegen jetzt lose");
                // ohne Data: der Verderb (alle 40 Takte) gibt dem Mehl irgendwann nach dem Laden seine Haltbarkeit
                for (int i = 0; i < old.Length; i++) Assert.Equal(old[i], On(g, at[i])[0] with { Data = 0 }, "liegt wie vorher");
                Assert.True(at.Take(3).All(p => g.Block(p) == GroundPiles.From + 7), "so hoch wie vorher");
                g.Fresh();
                foreach (var (i, more, clicks, left) in ((int, int, int, int)[])[(0, 5, 7, 8), (1, 3, 7, 8), (2, 5, 11, 20), (3, 1, 1, 8), (4, 5, 9, 14)])
                {
                    ushort id = old[i].Id;
                    string name = ItemRegistry.Get(id).Name;
                    g.Fresh();
                    Hold(g, 0, S(id, more));
                    g.A.UseBlock(at[i], sneak: true);
                    g.Idle(200);
                    bool above = i is 2 or 4; // auf alten Ziegeln und alter Kohle beginnt ein neuer Haufen
                    // ohne Data: Mehl hat inzwischen seine Haltbarkeit bekommen
                    if (!above) Assert.True(On(g, at[i])[0] is var lies && lies.Id == id && lies.Count == old[i].Count && g.A.Inventory[0].Count == more, $"{name}: dazu kommt nichts ({lies}, {g.A.Inventory[0]})");
                    g.A.SelectSlot(9);
                    g.Idle(120);
                    if (above) // der zuerst
                    {
                        g.A.UseBlock(at[i]);
                        g.Wait(() => g.Block(at[i].Offset(0, 1, 0)) == BlockIds.Air, "oben ist leer");
                    }
                    for (int k = 0; k < clicks; k++) g.A.UseBlock(at[i], many: true);
                    g.Wait(() => On(g, at[i])[0].Count == left, $"{name}: abgetragen bis auf {left}");
                    Assert.Equal(old[i].Count + more, g.Everywhere(id, at[i]), $"{name}: keins weg");
                    if (i is 1 or 3) continue; // Mehl und Felle liegen heute einzeln
                    int slot = Enumerable.Range(0, 9).First(k => g.A.Inventory[k].Id == id && !g.A.Inventory[k].IsEmpty);
                    g.A.SelectSlot(slot);
                    g.Idle(120);
                    g.A.UseBlock(at[i], sneak: true);
                    g.Wait(() => On(g, at[i])[0].Count > left, $"{name}: jetzt geht wieder etwas dazu");
                    Assert.Equal(old[i].Count + more, g.Everywhere(id, at[i]), $"{name}: noch alle da");
                }
                // Das letzte Mehl liegt in seinem Viertel, und daneben ist Platz
                g.Fresh();
                g.A.SelectSlot(9);
                g.Idle(120);
                for (int k = 0; k < 7; k++) g.A.UseBlock(at[1]);
                g.Wait(() => On(g, at[1])[0].Count == 1 && g.A.Inventory.CountOf(ItemIds.Flour) == 7, "Mehl: das letzte bleibt");
                g.Fresh();
                Hold(g, 0, S(ItemIds.Flour, 3));
                g.A.UseBlock(at[1], sneak: true);
                g.Wait(() => On(g, at[1]).Count(s => s.Id == ItemIds.Flour && s.Count == 1) == 2 && g.A.Inventory[0].Count == 2, "Mehl: das nächste in einem anderen Viertel");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Lose verstreut liegt jedes Stück an seinem Platz, und nur das letzte ist das, an dem man arbeitet.</summary>
    [Test]
    public static void LoosePiecesLieApart()
    {
        foreach (ushort item in GroundHeaps.All.Where(h => h.Shape == PileShape.Loose).SelectMany(h => h.Items))
        {
            var places = Enumerable.Range(0, GroundHeaps.Scattered).Select(n => GroundHeaps.Place(item, n)).ToArray();
            for (int a = 0; a < places.Length; a++)
            {
                Assert.True(places[a].X is > 1.5f and < 14.5f && places[a].Z is > 1.5f and < 14.5f, "im Block");
                for (int b = 0; b < a; b++) Assert.True(MathF.Abs(places[a].X - places[b].X) > 2 || MathF.Abs(places[a].Z - places[b].Z) > 2, $"{ItemRegistry.Get(item).Name}: {a} und {b} liegen aufeinander");
            }
            int last = Models.BuildHeap(item, 5, 4).VertexCount, four = Models.BuildHeap(item, 4).VertexCount, all = Models.BuildHeap(item, 5).VertexCount;
            Assert.True(last > 0 && four + last == all, $"{ItemRegistry.Get(item).Name}: das fünfte Stück für sich");
        }
    }

    /// <summary>
    /// Nach einem Handgriff liegen mehrere in einem Feld (Brotscheiben, Filets, junger Käse): Jedes ist gezeichnet, keins liegt auf der Stelle eines anderen,
    /// und neben anderem bleiben sie in ihrem Viertel.
    /// </summary>
    [Test]
    public static void SeveralInOneFieldAreAllToBeSeen()
    {
        foreach (var (item, most) in new[] { (ItemIds.BreadSlice, Baking.SlicesPerLoaf), (ItemIds.CheeseYoung, 4), (ItemIds.RawFillet, 13) })
        for (int count = 2; count <= most; count++)
        foreach (bool beside in (bool[])[false, true])
        for (int slot = 0; slot < ContainerRules.GroundSlots; slot++)
        {
            MeshData Draw(int n, int other)
            {
                var m = new MeshData();
                var lying = Enumerable.Repeat(ItemStack.Empty, ContainerRules.GroundSlots).ToArray();
                lying[slot] = S(item, n);
                if (beside) lying[other] = S(ItemIds.Bread);
                Models.EmitGoods(m, lying, 1, 0);
                return m;
            }
            int neighbor = (slot + 1) % ContainerRules.GroundSlots;
            var all = Draw(count, neighbor);
            int bread = 0;
            if (beside)
            {
                var m = new MeshData();
                Models.EmitGoods(m, [.. Enumerable.Range(0, ContainerRules.GroundSlots).Select(i => i == neighbor ? S(ItemIds.Bread) : ItemStack.Empty)], 1, 0);
                bread = m.VertexCount;
            }
            string what = $"{count} × {ItemRegistry.Get(item).Name} im Feld {slot}{(beside ? " neben Brot" : "")}";
            // die Stücke stehen nacheinander im Netz, das Brot davor oder dahinter
            int start = beside && neighbor < slot ? bread : 0, mine = all.VertexCount - bread, each = mine / count;
            Assert.True(each > 0 && mine % count == 0, $"{what}: {mine} Ecken für {count} gleiche Stücke");
            var middles = new List<(float X, float Z)>();
            for (int n = 0; n < count; n++)
            {
                var at = Enumerable.Range(start + n * each, each).Select(i => (X: all.Positions[i * 3] * 16, Y: all.Positions[i * 3 + 1] * 16, Z: all.Positions[i * 3 + 2] * 16)).ToArray();
                var middle = ((at.Min(c => c.X) + at.Max(c => c.X)) / 2, (at.Min(c => c.Z) + at.Max(c => c.Z)) / 2);
                Assert.True(middles.All(o => MathF.Abs(o.X - middle.Item1) > 0.8f || MathF.Abs(o.Z - middle.Item2) > 0.8f), $"{what}: das {n + 1}. liegt für sich");
                middles.Add(middle);
                Assert.True(at.Min(c => c.Y) is >= -0.01f and < 1.5f, $"{what}: das {n + 1}. liegt unten, kein Turm");
                foreach (var (x, _, z) in at)
                    if (beside) Assert.True((slot % 2 == 0 ? x <= 8.1f : x >= 7.9f) && (slot < 2 ? z <= 8.1f : z >= 7.9f) && x is >= -0.1f and <= 16.1f && z is >= -0.1f and <= 16.1f, $"{what}: Ecke bei {x:0.0}, {z:0.0}");
                    else Assert.True(x is >= 0 and <= 16 && z is >= 0 and <= 16, $"{what}: Ecke bei {x:0.0}, {z:0.0}");
            }
        }
    }

    /// <summary>
    /// So viele Stück in einem Haufen liegen, so viele sieht man, bei jeder Menge. Nur tief in einer großen Schüttung aus Steinen verschwinden ein paar ganz.
    /// </summary>
    [Test]
    public static void EveryPieceOfAHeapShows()
    {
        foreach (var heap in GroundHeaps.All)
        foreach (ushort item in heap.Items.Where(ItemRegistry.Exists))
        for (int count = 1; count <= heap.Size; count++)
        {
            var (built, seen) = Models.HeapPieces(item, count);
            int hidden = heap.Shape == PileShape.Lumps && count >= 48 ? 4 : 0;
            Assert.True(built >= (count + heap.Each - 1) / heap.Each && seen >= built - hidden, $"{count} × {ItemRegistry.Get(item).Name}: {seen} von {built} Stücken zu sehen");
        }
    }
}
