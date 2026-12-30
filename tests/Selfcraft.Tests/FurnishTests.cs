using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>
/// Paket Furnish: Stirnrad, großer Futtertrog, beschriftete Truhe, Gold- und Eulentruhe, Schneiderpuppe, Gomoku, Metalltafeln, Eisentür mit Fenster,
/// Fackelhalter aus Messing, Schrott, Gemälde und Wandteppiche.
/// </summary>
public static class FurnishTests
{
    private const float LookEast = -MathF.PI / 2;
    private const int West = 1, Top = 2;

    private static readonly DummyPart[] Parts = [DummyPart.Head, DummyPart.Torso, DummyPart.Legs, DummyPart.Whole];

    private static IEnumerable<BlockDef> Blocks => Enumerable.Range(FurnishIds.First, FurnishIds.End - FurnishIds.First).Select(i => (ushort)i).Where(BlockRegistry.Exists)
        .Select(BlockRegistry.Get).Where(b => FurnishIds.Is(b.Id));

    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-2, 10) from z in Enumerable.Range(-3, 8) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    private static (BlockPos, ushort)[] Wall(Rig rig, int x, int high = 3) =>
        [.. from y in Enumerable.Range(0, high) from z in Enumerable.Range(-3, 8) select (rig.At(x, y, z), BlockIds.Planks)];

    /// <summary>Eine Welt, die man schließen und wieder öffnen kann, mit Anna und auf Wunsch Bert darin.</summary>
    private sealed class World : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public GameServer Server = null!;
        public GameClient Anna = null!;
        public GameClient? Bert;
        public BlockPos O;

        public World() => Open();

        public void Pump()
        {
            Anna.Poll(_ => { });
            Bert?.Poll(_ => { });
        }

        private void Open()
        {
            Server = new GameServer(MechanicsTests.Options(_dir));
            Server.Start();
            Anna = Join("Anna");
            if (O == default) O = MechanicsTests.Area(Anna, Pump).Offset(0, 0, 2);
            Assert.Eventually(() => Anna.World.HasChunk(O.Chunk), Pump, "Bauplatz geladen");
        }

        private GameClient Join(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10));

        public void AddBert()
        {
            Bert = Join("Bert");
            Assert.Eventually(() => Bert.World.HasChunk(O.Chunk), Pump, "Bert sieht den Platz");
            Bert.SendMove(new Vec3d(O.X + 0.5, O.Y, O.Z + 1.5), LookEast, 0);
        }

        public void Reopen()
        {
            Close();
            Open();
        }

        private void Close()
        {
            Bert?.Dispose();
            Bert = null;
            Anna.Dispose();
            Server.Dispose();
        }

        public void Build(params (BlockPos Pos, ushort Id)[] parts)
        {
            Server.SetBlocks(parts);
            Assert.Eventually(() => parts.All(p => Anna.World.GetBlock(p.Pos) == p.Id), Pump, "steht");
        }

        public void Floor() => Build([.. from x in Enumerable.Range(-2, 8) from z in Enumerable.Range(-3, 7) select (O.Offset(x, -1, z), BlockIds.Stone)]);

        public void Give(string name, GameClient who, ItemStack stack)
        {
            Server.ClearInventoryForTest(name);
            Server.SetSlotForTest(name, 0, stack);
            who.SelectSlot(0);
            who.SendMove(new Vec3d(O.X + 0.5, O.Y, O.Z + (name == "Anna" ? 0.5 : 1.5)), LookEast, 0);
            Assert.Eventually(() => who.Inventory[0].Id == stack.Id && who.Inventory[0].Count == stack.Count, Pump, $"{name} hält es");
        }

        public void Empty(string name, GameClient who)
        {
            Server.ClearInventoryForTest(name);
            who.SelectSlot(0);
            Assert.Eventually(() => who.Inventory[0].IsEmpty, Pump, $"{name} hat leere Hände");
        }

        public void Dispose()
        {
            Close();
            try { Directory.Delete(_dir, recursive: true); } catch { /* egal */ }
        }
    }

    // ---------------- Listen ----------------

    [Test]
    public static void EveryBlockBelongsToAnItemOneCanGet()
    {
        var blocks = Blocks.ToList();
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        Assert.True(blocks.Count > 300, $"{blocks.Count} Blöcke");
        var sources = Recipes.All.Select(r => r.Output.Id).ToHashSet();
        foreach (var w in Selfcraft.Core.Content.Trade.TraderLists.All.SelectMany(t => t.Selling)) sources.Add(w.Item);
        foreach (var b in blocks)
        {
            ushort item = FurnishIds.ItemOf(b.Id);
            Assert.True(item != 0 && b.Name.StartsWith(BlockRegistry.Get(item).Name), $"{b.Key}: Gegenstand {item}");
            Assert.True(b.Drop == item || FurnishIds.IsScrap(b.Id) && b.Drop == BlockIds.Air || Doors.IsUpper(b.Id) && b.Drop == BlockIds.Air, $"{b.Key}: gibt {b.Drop}");
            Assert.Equal(item != b.Id, !listed.Contains(b.Id), $"{b.Key}: nur der Gegenstand steht im Katalog");
            Assert.Equal(ItemRegistry.MaxStack(item), ItemRegistry.MaxStack(b.Id), $"{b.Key}: Stapel");
            Assert.True(FurnishIds.IsTreasure(item) || sources.Contains(item), $"{b.Name}: Rezept oder Händler");
            if (FurnishIds.FacingBase(b.Id) != 0)
                Assert.True(Facings.Has(b.Id) && Facings.Make(Facings.Base(b.Id), Facings.Of(b.Id)) == b.Id && Facings.Of(b.Id) == FurnishIds.Facing(b.Id), $"{b.Key}: Richtung");
        }
        foreach (ushort stone in (ushort[])[FurnishIds.Stone0, FurnishIds.Stone0 + 1, FurnishIds.Stone0 + 2])
            Assert.True(ItemRegistry.MaxStack(stone) == 64 && sources.Contains(stone), "Spielstein");
        Assert.Equal(ContentId.Furnish, ContentPacks.Owner(FurnishIds.MetalParts)!.Id, "Metallteile gehören dem Paket");
    }

    [Test]
    public static void EveryPictureIsPainted()
    {
        for (int t = BlockRegistry.TileFurnish0; t < BlockRegistry.TileFurnish0 + FurnishPack.AllTiles; t++)
            Assert.True(FurnishPack.OwnTexel(t, 16, 16) is { A: 255 } || t < BlockRegistry.TileFurnish0 + Hangings.Tiles, $"Kachel {t - BlockRegistry.TileFurnish0}");
        var seen = new Dictionary<int, string>();
        foreach (var h in Hangings.All)
        for (int cell = 0; cell < h.Cells; cell++)
        {
            int tile = Hangings.TileOf(h, cell);
            var hash = new HashCode();
            var colors = new HashSet<(byte, byte, byte)>();
            int clear = 0;
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var c = (FurnishPack.OwnTexel(tile, x, y) ?? HomePack.OwnTexel(tile, x, y))!.Value;
                hash.Add(c);
                colors.Add((c.R, c.G, c.B));
                if (c.A == 0) clear++;
            }
            Assert.True(colors.Count >= 12, $"{h.Name}, Teil {cell}: nur {colors.Count} Farben");
            Assert.True(clear < 400, $"{h.Name}, Teil {cell}: {clear} Löcher");
            Assert.True(seen.TryAdd(hash.ToHashCode(), $"{h.Name} {cell}"), $"{h.Name}, Teil {cell}: dasselbe Bild wie {seen[hash.ToHashCode()]}");
        }
    }

    [Test]
    public static void ModelsHaveBoxesAndFitTheHand()
    {
        foreach (var b in Blocks)
        {
            if (!PowerNet.IsSpur(b.Id)) Assert.True(Models.Block(b.Id) is { Count: > 0 }, $"{b.Key}: Form");
            if (FurnishIds.ItemOf(b.Id) != b.Id) continue;
            var m = Models.Item(b.Id);
            Assert.True(m.Indices.Count > 0, $"{b.Name}: Form in der Hand");
            var xs = m.Positions.Where((_, i) => i % 3 == 0).ToList();
            Assert.True(xs.Max() - xs.Min() is > 0.05f and <= 1.01f, $"{b.Name}: {xs.Max() - xs.Min():0.00} breit");
        }
        foreach (ushort id in (ushort[])[FurnishIds.Stone0, FurnishIds.MetalParts, FurnishIds.MetalScrap]) Assert.True(Models.Item(id).Indices.Count > 0, $"{id}: Form");
    }

    [Test]
    public static void ClothHangsStillSoItsPartsStayTogether()
    {
        foreach (var b in Blocks.Where(b => FurnishIds.Facing(b.Id) == 0 && !PowerNet.IsSpur(b.Id)))
        {
            var map = new ChunkMap();
            map.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
            map.SetBlock(new BlockPos(5, 5, 5), b.Id);
            Assert.Equal(0f, ChunkMesher.Build(map, new ChunkPos(0, 0, 0)).Opaque.Wind.DefaultIfEmpty(0).Max(), b.Name + ": hält still");
        }
    }

    // ---------------- Stirnrad ----------------

    [Test]
    public static void SpurGearsPassThePowerToTheNextShaftTurnedAround()
    {
        using var rig = OnFloor();
        // Welle längs X, daneben (z + 1) die zweite; je ein Stirnrad am Ende. Die eine endet von Westen, die andere geht nach Osten weiter
        rig.Build((rig.At(2), BlockIds.Axle), (rig.At(4, 0, 1), BlockIds.Axle));
        rig.Hold(FurnishIds.SpurGear, 4);
        rig.Place(rig.At(3), 0, PowerNet.Spur(1), "an das Ende der Welle im Westen");
        rig.Place(rig.At(3, 0, 1), -1, PowerNet.Spur(0), "das zweite sucht sich seine Welle");
        var world = rig.Client.World;
        var net = PowerNet.Network(world, rig.At(2), []);
        Assert.True(net.Contains(rig.At(4, 0, 1)) && net.Count == 4, $"ein Netz aus vier Teilen, nicht {net.Count}");
        var speeds = PowerNet.Speeds(world, net);
        var turning = PowerNet.Turning(world, net);
        Assert.Equal(speeds[rig.At(2)], speeds[rig.At(4, 0, 1)], "gleich schnell");
        Assert.Equal(-turning[rig.At(2)], turning[rig.At(4, 0, 1)], "die zweite Welle dreht andersherum");
        // ein drittes in derselben Ebene dreht wieder wie das erste, eines mit anderer Achse greift nicht
        rig.Build((rig.At(3, 0, 2), PowerNet.Spur(1)), (rig.At(3, 0, 3), PowerNet.Spur(4)));
        net = PowerNet.Network(world, rig.At(2), []);
        turning = PowerNet.Turning(world, net);
        Assert.Equal(turning[rig.At(3)], turning[rig.At(3, 0, 2)], "das dritte wie das erste");
        Assert.True(!net.Contains(rig.At(3, 0, 3)), "quer greift es nicht");
        Assert.True(Mechanics.IsMechanical(PowerNet.Spur(2)) && !Mechanics.IsTicked(PowerNet.Spur(2)), "Kraftteil ohne eigene Arbeit");
        Assert.True(!PowerNet.Meshes(PowerNet.Spur(0), 0, PowerNet.Spur(0)), "hintereinander auf derselben Achse greifen sie nicht");
        rig.Client.RequestBreak(rig.At(3));
        Assert.Eventually(() => rig.Total(FurnishIds.SpurGear) == 3, rig.Pump, "abgebaut kommt es zurück");
    }

    // ---------------- Großer Futtertrog ----------------

    [Test]
    public static void LargeTroughStandsOnTwoBlocksAndComesBackOnce()
    {
        using var rig = OnFloor();
        rig.Hold(FurnishIds.LargeTrough, 3);
        var left = rig.At(3);
        ushort main = FurnishIds.TroughId(1, false);
        rig.Place(left, Top, main, "die linke Hälfte steht, wohin man klickt");
        var right = FurnishIds.TroughOther(left, main);
        Assert.Eventually(() => rig.Block(right) == FurnishIds.TroughId(1, true), rig.Pump, "die rechte daneben");
        rig.Build((rig.At(5), BlockIds.Stone), (rig.At(5, 0, -1), BlockIds.Stone), (rig.At(5, 0, 1), BlockIds.Stone));
        rig.Client.RequestPlace(rig.At(5, 1), Top);
        Assert.Eventually(() => rig.Block(rig.At(5, 1)) == main || rig.Block(rig.At(5, 1)) == FurnishIds.TroughId(1, true), rig.Pump, "auch rechts daneben Boden genügt");
        rig.Client.RequestPlace(rig.At(1, 0, 3), Top);
        rig.Build((rig.At(1, 0, 2), BlockIds.Air));

        rig.Hold(ItemIds.Carrot, 20);
        rig.Client.UseBlock(right, many: true);
        Assert.Eventually(() => rig.Server.ContentForTest(left) is [{ Id: ItemIds.Carrot, Count: 5 }], rig.Pump, "das Futter liegt in der linken Hälfte, auch rechts hineingelegt");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(left, out var shown) && shown is [{ Count: 5 }], rig.Pump, "und ist zu sehen");
        rig.Client.RequestBreak(right);
        Assert.Eventually(() => rig.Block(left) == BlockIds.Air && rig.Block(right) == BlockIds.Air, rig.Pump, "beide Hälften weg");
        Assert.Equal(20, rig.Settled(ItemIds.Carrot), "alles Futter wieder da");
        Assert.Equal(1, rig.Total(FurnishIds.LargeTrough), "ein Trog, nicht zwei");
    }

    [Test]
    public static void BigAnimalsEatFromEitherHalfSmallOnesDoNot()
    {
        using var game = new World();
        var o = game.O;
        // Pferch, der Trog längs; das Tier steht jenseits der rechten Hälfte
        var pen = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++)
        for (int z = -3; z <= 3; z++)
        {
            pen.Add((o.Offset(x, -1, z), BlockIds.Stone));
            bool rim = System.Math.Abs(x) == 4 || System.Math.Abs(z) == 3;
            for (int y = 0; y <= 2; y++) pen.Add((o.Offset(x, y, z), rim ? BlockIds.Stone : BlockIds.Air));
        }
        var left = o.Offset(1, 0, 0);
        ushort main = FurnishIds.TroughId(0, false);
        var right = FurnishIds.TroughOther(left, main);
        pen.Add((left, main));
        pen.Add((right, FurnishIds.TroughId(0, true)));
        game.Build([.. pen.GroupBy(p => p.Item1).Select(g => g.Last())]);
        game.Server.PutInContainerForTest(left, 0, new ItemStack(ItemIds.Wheat, 60));
        int hen = game.Server.SpawnAnimalForTest(EntityKind.Chicken, Chickens.Hen, o.Center + new Vec3d(-2, 0, 1));
        int cow = game.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, o.Center + new Vec3d(-2, 0, -1));
        int before = 60;
        Assert.Eventually(() => game.Server.ContentForTest(left) is [{ Id: ItemIds.Wheat } feed] && feed.Count < before, game.Pump, "die Kuh frisst", timeoutMs: 30000);
        Assert.Eventually(() => game.Server.AnimalForTest(cow) is { Portions: >= 1 }, game.Pump, "und wird davon satt", timeoutMs: 30000);
        Assert.True(game.Server.AnimalForTest(hen) is { Portions: <= 1 }, "das Huhn kommt nicht heran (eine Portion bringt jede Henne mit)");
        Assert.True(Livestock.ReachesLargeTrough(EntityKind.Pig) && !Livestock.ReachesLargeTrough(EntityKind.Hare), "Schwein ja, Hase nein");
        Assert.True(ContainerRules.Accepts(ContainerKind.LargeTrough, 0, ItemIds.DryGrass) && !ContainerRules.Accepts(ContainerKind.LargeTrough, 0, ItemIds.RawMeat), "Heu ja, Fleisch nein");
    }

    // ---------------- Truhen ----------------

    [Test]
    public static void LabelChestKeepsTextAndGoodsForEveryoneAndAfterRestart()
    {
        using var game = new World();
        game.Floor();
        var chest = game.O.Offset(2, 0, 0);
        game.Give("Anna", game.Anna, new ItemStack(FurnishIds.LabelChest, 1));
        game.Anna.RequestPlace(chest, Top);
        Assert.Eventually(() => FurnishIds.IsLabelChest(game.Anna.World.GetBlock(chest)), game.Pump, "sie steht");
        game.Anna.EditSign(chest, "Saatgut\nWeizen");
        game.Server.PutInContainerForTest(chest, 3, new ItemStack(ItemIds.WheatSeeds, 12));
        Assert.Eventually(() => game.Anna.SignTexts.GetValueOrDefault(chest) == "Saatgut\nWeizen", game.Pump, "die Schrift steht darauf");
        game.AddBert();
        Assert.Eventually(() => game.Bert!.SignTexts.GetValueOrDefault(chest) == "Saatgut\nWeizen", game.Pump, "Bert liest sie auch");
        game.Bert!.UseBlock(chest);
        Assert.Eventually(() => game.Bert.Container is { Kind: ContainerKind.Chest } c && c.Slots[3] is { Id: ItemIds.WheatSeeds, Count: 12 }, game.Pump, "und sieht das Saatgut darin");
        game.Bert.CloseInventory();

        game.Reopen();
        Assert.Eventually(() => game.Anna.SignTexts.GetValueOrDefault(chest) == "Saatgut\nWeizen", game.Pump, "nach dem Neustart steht es noch da");
        Assert.True(game.Server.ContentForTest(chest) is { } kept && kept[3] is { Id: ItemIds.WheatSeeds, Count: 12 }, "und der Inhalt ist noch darin");
        game.Empty("Anna", game.Anna);
        game.Anna.SendMove(new Vec3d(game.O.X + 0.5, game.O.Y, game.O.Z + 0.5), LookEast, 0);
        game.Anna.RequestBreak(chest);
        Assert.Eventually(() => game.Anna.World.GetBlock(chest) == BlockIds.Air && !game.Anna.SignTexts.ContainsKey(chest), game.Pump, "abgebaut: Schrift weg");
        Assert.Eventually(() => game.Server.LooseItemCount(ItemIds.WheatSeeds) + game.Anna.Inventory.CountOf(ItemIds.WheatSeeds) == 12, game.Pump, "das Saatgut fällt heraus");
        Assert.Eventually(() => game.Server.LooseItemCount(FurnishIds.LabelChest) + game.Anna.Inventory.CountOf(FurnishIds.LabelChest) == 1, game.Pump, "die Truhe auch");
    }

    [Test]
    public static void TreasureChestsAreFilledOnceAndStayEmptyAfterwards()
    {
        using var game = new World();
        game.Floor();
        var (gold, owl, own) = (game.O.Offset(2, 0, 0), game.O.Offset(2, 0, 2), game.O.Offset(2, 0, -2));
        game.Build((gold, FurnishIds.TreasureId(0, true, 1)), (owl, FurnishIds.TreasureId(1, false, 1)));
        game.Anna.SendMove(new Vec3d(game.O.X + 0.5, game.O.Y, game.O.Z + 0.5), LookEast, 0);
        game.Anna.UseBlock(gold);
        Assert.Eventually(() => game.Anna.Container is { Kind: ContainerKind.TreasureChest }, game.Pump, "sie öffnet sich");
        var loot = game.Anna.Container!.Slots.ToArray();
        Assert.True(loot.Length == 4 && loot.Any(s => !s.IsEmpty), "vier Felder mit Beute");
        for (int i = 0; i < 4; i++) game.Server.PutInContainerForTest(gold, i, ItemStack.Empty);
        game.Anna.CloseInventory();

        game.Reopen();
        Assert.Eventually(() => game.Anna.World.GetBlock(gold) == FurnishIds.TreasureId(0, true, 1), game.Pump, "steht noch");
        Assert.True(game.Server.ContentForTest(gold) is { } after && after.All(s => s.IsEmpty), "ausgeräumt bleibt sie leer");

        // die Eulentruhe wird ungeöffnet zerschlagen: Die Beute fällt trotzdem heraus
        game.Empty("Anna", game.Anna);
        game.Anna.SendMove(new Vec3d(game.O.X + 0.5, game.O.Y, game.O.Z + 0.5), LookEast, 0);
        game.Anna.RequestBreak(owl);
        Assert.Eventually(() => game.Server.LooseItemCount(FurnishIds.TreasureId(1, false)) + game.Anna.Inventory.CountOf(FurnishIds.TreasureId(1, false)) == 1, game.Pump, "die Truhe selbst");
        var expected = Loot.Fill(Epoch.Iron, true, game.Server.Generator.Seed, owl).First(s => !s.IsEmpty);
        Assert.Eventually(() => game.Server.LooseItemCount(expected.Id) + game.Anna.Inventory.CountOf(expected.Id) >= 1, game.Pump, "und ihre Beute");

        // selbst hingestellt ist sie leer
        game.Give("Anna", game.Anna, new ItemStack(FurnishIds.TreasureId(1, false), 1));
        game.Anna.RequestPlace(own, Top);
        Assert.Eventually(() => FurnishIds.IsTreasure(game.Anna.World.GetBlock(own)), game.Pump, "hingestellt");
        Assert.True(game.Server.ContentForTest(own) is { } mine && mine.All(s => s.IsEmpty), "ohne neue Beute");
    }

    // ---------------- Schneiderpuppe ----------------

    [Test]
    public static void DummyPartsTakeOnlyTheirOwnThings()
    {
        Assert.True(Dummies.SlotFor(DummyPart.Head, ItemIds.StrawHat) >= 0 && Dummies.SlotFor(DummyPart.Legs, ItemIds.StrawHat) < 0, "der Strohhut gehört auf den Kopf");
        Assert.True(Dummies.SlotFor(DummyPart.Torso, ItemIds.LinenShirt) >= 0 && Dummies.SlotFor(DummyPart.Head, ItemIds.LinenShirt) < 0, "das Hemd an den Rumpf");
        Assert.True(Dummies.SlotFor(DummyPart.Legs, ItemIds.FurBoots) >= 0 && Dummies.SlotFor(DummyPart.Torso, ItemIds.FurBoots) < 0, "die Stiefel an die Beine");
        Assert.True(Dummies.SlotFor(DummyPart.Whole, ItemIds.Stick) < 0, "ein Stock nirgendwohin");
        var all = Parts.Take(3).SelectMany(Dummies.Slots).Order().ToArray();
        Assert.True(all.SequenceEqual(Enumerable.Range(0, ArmorRules.Slots)), "die drei Teile haben zusammen jedes Feld genau einmal");
        Assert.True(Dummies.Slots(DummyPart.Whole).Order().SequenceEqual(all), "die ganze Puppe alle");
    }

    [Test]
    public static void DummyWearsWhatOnePutsOnAndGivesItBack()
    {
        using var game = new World();
        game.Floor();
        var foot = game.O.Offset(2, 0, 0);
        game.Give("Anna", game.Anna, new ItemStack(FurnishIds.DummyId(DummyPart.Whole), 1));
        game.Anna.RequestPlace(foot, Top);
        Assert.Eventually(() => FurnishIds.IsDummyTop(game.Anna.World.GetBlock(foot.Offset(0, 1, 0))), game.Pump, "zwei Blöcke hoch");
        void Dress(ushort item, BlockPos at)
        {
            game.Give("Anna", game.Anna, new ItemStack(item, 1));
            game.Anna.UseBlock(at);
            Assert.Eventually(() => game.Anna.Inventory[0].Id != item, game.Pump, $"{ItemRegistry.Get(item).Name} angezogen");
        }
        Dress(ItemIds.StrawHat, foot);
        Dress(ItemIds.LinenShirt, foot.Offset(0, 1, 0));
        Dress(ItemIds.FurBoots, foot);
        game.AddBert();
        bool Shows(GameClient c, params ushort[] items) => c.Displays.TryGetValue(foot, out var d) && items.All(i => d.Any(s => s.Id == i));
        Assert.Eventually(() => Shows(game.Anna, ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.FurBoots) && Shows(game.Bert!, ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.FurBoots), game.Pump,
            "beide sehen Hut, Hemd und Stiefel");
        // Tausch: ein anderer Hut, der erste kommt in die Hand
        game.Give("Anna", game.Anna, new ItemStack(ItemIds.FurHat, 1));
        game.Anna.UseBlock(foot);
        Assert.Eventually(() => game.Anna.Inventory[0].Id == ItemIds.StrawHat, game.Pump, "getauscht");

        game.Reopen();
        Assert.Eventually(() => Shows(game.Anna, ItemIds.FurHat, ItemIds.LinenShirt, ItemIds.FurBoots), game.Pump, "nach dem Neustart trägt sie es noch");
        game.Empty("Anna", game.Anna);
        game.Anna.SendMove(new Vec3d(game.O.X + 0.5, game.O.Y, game.O.Z + 0.5), LookEast, 0);
        game.Anna.UseBlock(foot.Offset(0, 1, 0), spot: new PlaceSpot(8, 14, 8));
        Assert.Eventually(() => game.Anna.Inventory[0].Id == ItemIds.FurHat, game.Pump, "oben gegriffen: der Hut");
        game.Empty("Anna", game.Anna);
        game.Anna.UseBlock(foot, spot: new PlaceSpot(8, 1, 8));
        Assert.Eventually(() => game.Anna.Inventory[0].Id == ItemIds.FurBoots, game.Pump, "unten gegriffen: die Stiefel");
        game.Empty("Anna", game.Anna);
        game.Anna.RequestBreak(foot.Offset(0, 1, 0));
        int Total(ushort id) => game.Server.LooseItemCount(id) + game.Anna.Inventory.CountOf(id);
        Assert.Eventually(() => Total(ItemIds.LinenShirt) == 1 && Total(FurnishIds.DummyId(DummyPart.Whole)) == 1 && game.Anna.World.GetBlock(foot) == BlockIds.Air, game.Pump, "Hemd und eine Puppe kommen zurück");
    }

    // ---------------- Gomoku ----------------

    [Test]
    public static void FiveInARowWins()
    {
        ushort copper = FurnishIds.Stone0, lead = FurnishIds.Stone0 + 1;
        ItemStack[] Board(params (int Col, int Row, ushort Stone)[] set)
        {
            var points = new ItemStack[Gomoku.Points];
            Array.Fill(points, ItemStack.Empty);
            foreach (var (c, r, s) in set) points[r * Gomoku.Size + c] = new ItemStack(s, 1);
            return points;
        }
        Assert.Equal((ushort)0, Gomoku.Winner(Board()), "leer");
        foreach (var (dc, dr) in ((int, int)[])[(1, 0), (0, 1), (1, 1), (-1, 1)])
        {
            var line = Enumerable.Range(0, 5).Select(i => (7 + dc * i, 5 + dr * i, copper)).ToArray();
            Assert.Equal(copper, Gomoku.Winner(Board(line)), $"Reihe {dc},{dr}");
            Assert.Equal((ushort)0, Gomoku.Winner(Board(line[..4])), "vier genügen nicht");
            line[2].Item3 = lead;
            Assert.Equal((ushort)0, Gomoku.Winner(Board(line)), "gemischt auch nicht");
        }
        Assert.Equal((ushort)0, Gomoku.Winner(Board((13, 0, copper), (14, 0, copper), (0, 1, copper), (1, 1, copper), (2, 1, copper))), "nicht um den Rand herum");
        // jede Kreuzung lässt sich in jeder Richtung des Bretts treffen
        for (int f = 0; f < 4; f++)
        {
            var hit = new HashSet<int>();
            for (double x = 0; x < 16; x += 0.2)
            for (double z = 0; z < 16; z += 0.2) hit.Add(Gomoku.PointAt(f, x, z));
            hit.Remove(-1);
            Assert.Equal(Gomoku.Points, hit.Count, $"Richtung {f}");
        }
        for (int p = 0; p < Gomoku.Points; p++) Assert.Equal(p, Gomoku.PointOf(PlaceSpot.Unpack(Gomoku.SpotOf(p).Pack())), "Kreuzung in der Nachricht");
        Assert.Equal(-1, Gomoku.PointOf(PlaceSpot.None), "ohne Ziel keine");
    }

    [Test]
    public static void TwoPlayersPlayOnTheSameBoard()
    {
        using var game = new World();
        game.Floor();
        var board = game.O.Offset(2, 0, 0);
        ushort copper = FurnishIds.Stone0, lead = FurnishIds.Stone0 + 1;
        game.Build((board, (ushort)(FurnishIds.Gomoku + 1)));
        game.AddBert();
        game.Give("Anna", game.Anna, new ItemStack(copper, 10));
        game.Give("Bert", game.Bert!, new ItemStack(lead, 10));
        ushort At(GameClient c, int point) => c.Displays.TryGetValue(board, out var d) && d.Length > point ? d[point].Id : (ushort)0;
        for (int i = 0; i < 4; i++)
        {
            int a = 7 * Gomoku.Size + 3 + i, b = 9 * Gomoku.Size + 3 + i;
            game.Anna.UseBlock(board, spot: Gomoku.SpotOf(a));
            Assert.Eventually(() => At(game.Bert!, a) == copper, game.Pump, "Bert sieht Annas Stein");
            game.Bert!.UseBlock(board, spot: Gomoku.SpotOf(b));
            Assert.Eventually(() => At(game.Anna, b) == lead, game.Pump, "Anna sieht Berts Stein");
        }
        game.Bert!.UseBlock(board, spot: Gomoku.SpotOf(7 * Gomoku.Size + 3)); // besetzt
        game.Anna.UseBlock(board, spot: Gomoku.SpotOf(7 * Gomoku.Size + 7));
        Assert.Eventually(() => game.Bert.Displays.TryGetValue(board, out var d) && Gomoku.Winner(d) == copper, game.Pump, "Anna hat fünf in einer Reihe");
        Assert.Equal(copper, At(game.Anna, 7 * Gomoku.Size + 3), "auf eine besetzte Kreuzung kommt kein zweiter Stein");
        Assert.Equal(6, game.Bert.Inventory.CountOf(lead), "der Stein blieb bei Bert");

        game.Reopen();
        Assert.Eventually(() => game.Anna.Displays.TryGetValue(board, out var d) && d.Count(s => !s.IsEmpty) == 9, game.Pump, "die Partie übersteht den Neustart");
        game.Empty("Anna", game.Anna);
        game.Anna.SendMove(new Vec3d(game.O.X + 0.5, game.O.Y, game.O.Z + 0.5), LookEast, 0);
        game.Anna.UseBlock(board, sneak: true);
        Assert.Eventually(() => game.Anna.Inventory.CountOf(copper) == 5 && game.Anna.Inventory.CountOf(lead) == 4, game.Pump, "abgeräumt sind alle Steine im Gepäck");
        Assert.True(game.Server.ContentForTest(board)!.All(s => s.IsEmpty), "das Brett ist leer");
    }

    // ---------------- Tafeln, Bilder, Teppiche ----------------

    [Test]
    public static void PlaquesHangOnWallsAndCarryText()
    {
        using var rig = OnFloor();
        rig.Build(Wall(rig, 4));
        ushort plaque = FurnishIds.PlaqueId(4);
        rig.Hold(plaque, 2);
        rig.Place(rig.At(3, 1), West, FurnishIds.PlaqueId(4, 1), "an der Wand im Osten");
        rig.Client.RequestPlace(rig.At(1), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("braucht eine Wand")), rig.Pump, "frei steht sie nicht");
        rig.Client.EditSign(rig.At(3, 1), "Zur Mine");
        Assert.Eventually(() => rig.Client.SignTexts.GetValueOrDefault(rig.At(3, 1)) == "Zur Mine", rig.Pump, "graviert");
        rig.Client.RequestBreak(rig.At(4, 1));
        Assert.Eventually(() => rig.Block(rig.At(3, 1)) == BlockIds.Air && !rig.Client.SignTexts.ContainsKey(rig.At(3, 1)), rig.Pump, "ohne Wand fällt sie");
        Assert.Equal(2, rig.Settled(plaque), "und ist wieder da");
    }

    [Test]
    public static void HangingsNeedTheWholeWallAndFallAsOnePiece()
    {
        using var rig = OnFloor();
        rig.Build(Wall(rig, 4));
        var ship = Hangings.All.First(h => h.Key == "tapestry_ship");
        rig.Hold(ship.First, 2);
        rig.Client.RequestPlace(rig.At(3), West);
        Assert.Eventually(() => Hangings.Is(rig.Block(rig.At(3))), rig.Pump, "er hängt");
        var cells = Hangings.Group(rig.At(3), rig.Block(rig.At(3))).ToList();
        Assert.True(cells.Count == 6 && cells.Select(c => c.Pos).Distinct().Count() == 6, "drei breit, zwei hoch");
        Assert.Eventually(() => cells.All(c => rig.Block(c.Pos) == c.Id), rig.Pump, "alle sechs Teile");
        // ein Block der Wand hinter einem anderen Teil fehlt: alles fällt, einmal
        rig.Client.RequestBreak(cells[^1].Pos.Offset(1, 0, 0));
        Assert.Eventually(() => cells.All(c => rig.Block(c.Pos) == BlockIds.Air), rig.Pump, "ohne ganze Wand fällt er");
        Assert.Equal(2, rig.Settled(ship.First), "ein Teppich, nicht sechs");
        rig.Build((rig.At(4, 2, -2), BlockIds.Air), (rig.At(4, 1, 0), BlockIds.Air), (rig.At(4, 1, 2), BlockIds.Air), (rig.At(4, 1, 4), BlockIds.Air), (rig.At(4, 1, -2), BlockIds.Air));
        rig.Client.RequestPlace(rig.At(3), West);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("3 breit und 2 hoch")), rig.Pump, "auf eine Wand mit Löchern passt er nicht");
        foreach (var h in Hangings.All)
        for (int f = 0; f < 4; f++)
        {
            var group = Hangings.Group(new BlockPos(100, 80, 100), Hangings.Make(h, 0, 0, f)).ToList();
            Assert.True(group.Count == h.Cells && group.All(c => Hangings.Group(c.Pos, c.Id).Select(x => x.Pos).ToHashSet().SetEquals(group.Select(x => x.Pos))), $"{h.Name}: jeder Teil kennt alle");
        }
    }

    // ---------------- Metall ----------------

    [Test]
    public static void WindowDoorOpensAndBrassHolderTakesATorch()
    {
        using var rig = OnFloor();
        rig.Build(Wall(rig, 4));
        rig.Hold(FurnishIds.WindowDoor, 1);
        var door = rig.At(2, 0, 2);
        rig.Client.RequestPlace(door, Top);
        Assert.Eventually(() => FurnishIds.IsWindowDoor(rig.Block(door)) && FurnishIds.IsWindowDoor(rig.Block(door.Offset(0, 1, 0))), rig.Pump, "zwei Blöcke hoch");
        rig.Client.UseBlock(door);
        Assert.Eventually(() => Doors.IsOpen(rig.Block(door)) && Doors.IsOpen(rig.Block(door.Offset(0, 1, 0))), rig.Pump, "auf");
        rig.Client.RequestBreak(door.Offset(0, 1, 0));
        Assert.Equal(1, rig.Settled(FurnishIds.WindowDoor), "eine Tür zurück");

        rig.Hold(FurnishIds.BrassHolder, 1);
        rig.Place(rig.At(3, 1), West, TorchHolders.Make(TorchHolders.Brass, HolderState.Empty, 1), "der Halter an der Wand");
        rig.Hold(BlockIds.Torch, 1);
        rig.Client.UseBlock(rig.At(3, 1));
        Assert.Eventually(() => TorchHolders.IsLit(rig.Block(rig.At(3, 1))) && rig.Client.Inventory[0].IsEmpty, rig.Pump, "die Fackel steckt und brennt");
        Assert.Equal(TorchHolders.Light, BlockRegistry.Get(rig.Block(rig.At(3, 1))).LightEmission, "sie leuchtet");
    }

    [Test]
    public static void ScrapHeapsGiveMoreTheBiggerTheyAre()
    {
        using var rig = OnFloor();
        for (int kind = 0; kind < 4; kind++)
        {
            rig.Server.ClearInventoryForTest("Anna");
            int scrap = rig.Settled(FurnishIds.MetalScrap), parts = rig.Total(FurnishIds.MetalParts);
            var at = rig.At(2, 0, kind - 1);
            rig.Build((at, (ushort)(FurnishIds.Scrap + kind)));
            rig.Stand();
            rig.Client.RequestBreak(at);
            Assert.Eventually(() => rig.Total(FurnishIds.MetalScrap) == scrap + kind + 1 && rig.Total(FurnishIds.MetalParts) == parts + 1, rig.Pump, $"Haufen {kind}: {kind + 1} Schrott und ein Metallteil");
        }
    }

    [Test]
    public static void GameStonesMeltBackToTheIngot()
    {
        for (int i = 0; i < FurnishIds.Stones; i++)
        {
            int one = FurnishPack.MeltUnits((ushort)(FurnishIds.Stone0 + i), out _);
            Assert.True(one > 0 && one * FurnishPack.StonesPerIngot <= Casting.UnitsPerIngot, $"Stein {i}: {one} Einheiten");
            Assert.True(Casting.CanMelt((ushort)(FurnishIds.Stone0 + i)), "in den Tiegel");
        }
    }

    // ---------------- Fundorte ----------------

    [Test]
    public static void RuinsHoldScrapAndSometimesATreasureChest()
    {
        var kinds = new HashSet<ushort>();
        var faults = new List<string>();
        int chests = 0, ruins = 0;
        foreach (var def in StructureRegistry.All)
        for (int k = 0; k < 14; k++)
        {
            var gen = new TerrainGenerator(500 + k) { StructureDefs = [def] };
            var plan = StructurePlan.Create(gen, def, WorldConstants.WorldCenter + 900 + k * 170, WorldConstants.WorldCenter - 700, k % 4);
            var build = plan.Build();
            var finds = build.Blocks.Where(b => FurnishIds.Is(b.Value)).ToList();
            if (def.Epoch < Epoch.Iron && finds.Count > 0) faults.Add($"{def.Name}: {finds.Count} Funde vor der Eisenzeit");
            if (def.Epoch >= Epoch.Iron) ruins++;
            foreach (var (p, id) in finds)
            {
                kinds.Add(FurnishIds.ItemOf(id));
                bool Full(BlockPos q) => build.Blocks.TryGetValue(q, out ushort b) && BlockRegistry.IsOpaque(b);
                var (x, z) = Facings.Dir(FurnishIds.Facing(id));
                if (!Full(p.Offset(0, -1, 0))) faults.Add($"{def.Name}: {BlockRegistry.Get(id).Name} schwebt");
                if (FurnishIds.FacingBase(id) != 0 && !Full(p.Offset(x, 0, z))) faults.Add($"{def.Name}: {BlockRegistry.Get(id).Name} ohne Wand");
                if (FurnishIds.IsTreasure(id)) chests++;
            }
            if (finds.Count(f => FurnishIds.IsTreasure(f.Value)) > 1) faults.Add($"{def.Name}: mehr als eine Schatztruhe");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults.Take(20)));
        Assert.True(kinds.Count >= 4 + 4, $"alle vier Haufen und alle vier Truhen, gefunden: {string.Join(", ", kinds.Select(i => BlockRegistry.Get(i).Name))}");
        Assert.True(chests * 2 < ruins, $"{chests} Schatztruhen in {ruins} Ruinen: selten");
    }
}
