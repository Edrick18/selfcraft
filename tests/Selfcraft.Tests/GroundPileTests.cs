using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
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
        Assert.Equal((1, 32), GroundPiles.Layout(ItemIds.Coke), "Koks");
        Assert.Equal((4, 1), GroundPiles.Layout(ItemIds.Bowl), "Schüssel wie bisher");
        Assert.Equal((1, 64), GroundPiles.Layout(ItemIds.Brick), "Ziegel");
        ushort[] not = [0, BlockIds.Stone, BlockIds.Planks, ItemIds.Basket, ItemIds.SyntheticPack, ItemIds.Bucket, ItemIds.BucketWater, ItemIds.DryGrass, ItemIds.Firewood, ItemIds.Cart, ItemIds.MineCart];
        foreach (ushort id in not) Assert.Equal((0, 0), GroundPiles.Layout(id), $"{id} nicht");
        foreach (var def in ItemRegistry.All.Where(d => GroundPiles.PileSize(d.Id) > 0)) Assert.True(ItemRegistry.MaxStack(def.Id) >= GroundPiles.PileSize(def.Id), $"{def.Name}: ein voller Haufen fällt als ein Stapel");
        for (int n = 1; n <= 64; n++)
        {
            Assert.Equal((ushort)(GroundPiles.From + (n - 1) / 8), GroundPiles.BlockFor([S(Copper, n)]), $"{n} Barren");
            if (n <= 32) Assert.Equal((ushort)(GroundPiles.From + (n - 1) / 4), GroundPiles.BlockFor([S(ItemIds.Charcoal, n)]), $"{n} Kohle");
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
            Assert.True(heap.Shape != PileShape.None && heap.Size % GroundPiles.Stages == 0, $"{heap.Shape} {heap.Size}: acht Höhen gehen auf");
            Assert.True(heap.Click >= 1 && heap.Many > heap.Click && heap.Many <= heap.Size, $"{heap.Shape}: mit Strg mehr als ohne");
            foreach (ushort item in heap.Items) Assert.True(seen.Add(item), $"{item} steht nur einmal in der Tabelle");
        }
        // Was im Vorbild einen Haufen bildet, bildet auch hier einen
        ushort[] heaps = [ItemIds.Brick, ItemIds.RawBrick, ItemIds.FireBrick, ItemIds.RoofTile, ItemIds.SlatePlate, ItemIds.WoodShingle, ItemIds.Stick, ItemIds.StoneChunk, ItemIds.Bone, ItemIds.ReedStalk, ItemIds.Hide,
            ItemIds.Leather, ItemIds.CopperPlate, ItemIds.PlantFiber, ItemIds.FlaxFibers, ItemIds.Linen, ItemIds.Flour, ItemIds.Lime, ItemIds.Salt, ItemIds.BambooStakes, ItemIds.Beeswax, ItemIds.Tallow, ItemIds.Gear, ItemIds.SteelRod];
        foreach (ushort id in heaps) Assert.True(GroundPiles.PileSize(id) > 0, $"{ItemRegistry.Get(id).Name}: Haufen");
        Assert.True(ItemRegistry.All.Where(d => OreLumps.Is(d.Id) || CrystalOres.Is(d.Id)).All(d => GroundPiles.PileSize(d.Id) == 64), "jeder Erzklumpen");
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
                for (int i = 0; i < 8; i++) g.A.UseBlock(at, sneak: true);
                g.Wait(() => g.A.Inventory[0].IsEmpty, "neun Kohle");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.Block(at) == GroundPiles.From + 2, "Haufen nach dem Laden so hoch wie vorher");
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
        Hold(g, 0, S(ItemIds.Stick, 64));
        g.A.UseBlock(floor, sneak: true, SouthEast);
        g.Wait(() => On(g, at) is [{ Count: 2 }, ..], "zwei Stöcke, im ersten Feld");
        g.A.UseBlock(at, sneak: true, SouthEast, many: true);
        g.Wait(() => On(g, at)[0].Count == 18 && g.Block(at) == GroundPiles.From + 2, "mit Strg sechzehn mehr");
        for (int i = 0; i < 3; i++) g.A.UseBlock(at, sneak: true, many: true);
        g.Wait(() => On(g, at)[0].Count == 64 && g.A.Inventory[0].IsEmpty, "der Rest passt noch");
        // Etwas anderes auf den vollen Haufen, aber nicht zwischen die Stöcke
        Hold(g, 1, S(ItemIds.Brick, 3));
        g.A.UseBlock(at, sneak: true, many: true);
        g.Wait(() => g.A.Inventory[1].IsEmpty && On(g, at.Offset(0, 1, 0)) is [{ Id: ItemIds.Brick, Count: 3 }, ..], "Ziegel oben drauf");
        Hold(g, 2, S(ItemIds.Bone, 5));
        g.A.UseBlock(at, sneak: true);
        g.Idle();
        Assert.Equal(5, g.A.Inventory[2].Count, "auf einen angefangenen Haufen kommt nichts anderes");
        // Nehmen: von oben, zwei und mit Strg sechzehn
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Brick) == 3 && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "die Ziegel zuerst");
        g.A.SelectSlot(8);
        g.Idle(120);
        g.A.UseBlock(at);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Stick) == 2, "zwei Stöcke");
        g.A.UseBlock(at, many: true);
        g.Idle();
        Assert.Equal(64, g.Everywhere(ItemIds.Stick, at), "kein Stock weg");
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
        for (int i = 0; i < 8; i++) g.A.UseBlock(at, sneak: true, many: true);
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
        g.Wait(() => g.Block(at) == GroundPiles.From, "acht");
        g.A.UseBlock(at, sneak: true, many: true);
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
}
