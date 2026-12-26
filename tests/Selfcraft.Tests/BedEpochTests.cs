using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Betten je Epoche: Tabelle, Rezepte, Modelle und Symbole, Stockbett, Hängematte, Truhenbett, Heilen im Schlaf.</summary>
public static class BedEpochTests
{
    private static SleepSpot[] New => Sleeping.Spots.Where(x => x.Epoch > 0 && !x.Upper).ToArray();

    /// <summary>Die Betten von Strom und Moderne haben ihre Kennungen bei der Gruppe „Ausrüstung“ (OutfitTests prüft sie).</summary>
    private static SleepSpot[] Numbered => Sleeping.Spots.Where(x => x.Epoch is > 0 and <= 5).ToArray();

    [Test]
    public static void EveryAgeHasTwoBagsAndTwoBeds()
    {
        Assert.Equal(Sleeping.NewSpots + Sleeping.ModernSpots, New.Length, "zwanzig neue Schlafplätze und die beiden mit Strom");
        for (int epoch = 1; epoch <= 5; epoch++)
            foreach (bool bed in new[] { false, true })
            {
                var pair = New.Where(x => x.Epoch == epoch && x.SetsSpawn == bed).ToArray();
                Assert.Equal(2, pair.Length, $"Epoche {epoch}: zwei {(bed ? "Betten" : "Säcke")}");
                var (simple, better) = (pair[0], pair[1]);
                Assert.True(better.Warmth >= simple.Warmth && better.Hunger <= simple.Hunger && better.Recovery >= simple.Recovery
                            && (better.Warmth > simple.Warmth || better.Hunger < simple.Hunger), $"{better.Name} ist besser als {simple.Name}");
            }
        var old = Sleeping.Spots.Where(x => x.Epoch == 0).ToArray();
        Assert.True(New.Where(x => x.Epoch == 5 && x.SetsSpawn).All(x => x.Warmth > old.Max(o => o.Warmth) && x.Hunger < old.Min(o => o.Hunger)), "die Industriebetten schlagen die der Steinzeit");
        Assert.True(New.All(x => x.Reusable && x.Recovery > 1), "nichts zerfällt, alle heilen schneller als die Steinzeit");
        Assert.True(Sleeping.Spots.Select(x => x.Name).Distinct().Count() == 25 + Sleeping.ModernSpots && Sleeping.Spots.Select(x => x.Key).Distinct().Count() == Sleeping.Spots.Length, "Namen und Schlüssel sind eindeutig");

        var ids = new List<int>();
        foreach (var spot in Sleeping.Spots.Where(x => x.Epoch > 0))
            foreach (bool head in new[] { false, true })
                for (int f = 0; f < 4; f++)
                {
                    ushort id = (ushort)((head ? spot.HeadFirst : spot.First) + f);
                    if (Numbered.Contains(spot)) ids.Add(id);
                    var def = BlockRegistry.Get(id);
                    Assert.True(Sleeping.Of(id) == spot && Sleeping.Facing(id) == f && Sleeping.IsHead(id) == head && Facings.Of(id) == f, $"{spot.Name} {f}: Tabelle");
                    Assert.True(def.Render == RenderKind.Model && def.Interactable && def.Name == spot.Name && def.Drop == spot.Item && !BlockRegistry.IsSolid(id), $"{spot.Name} {f}: Block");
                    Assert.Equal(!spot.Hanging && !spot.Upper, def.NeedsSupport, $"{spot.Name} {f}: braucht Boden");
                    Assert.Equal(!head && f == 0 && !spot.Upper, ItemCatalog.Listed.Any(d => d.Id == id), $"{spot.Name} {f}: im Verzeichnis");
                }
        ids.Sort();
        Assert.True(ids.SequenceEqual(Enumerable.Range(BlockIds.SleepFrom, BlockIds.SleepEnd - BlockIds.SleepFrom)), "die neuen Kennungen sind lückenlos");
        Assert.True(!Sleeping.Is(BlockIds.SleepEnd) && !Sleeping.Is((ushort)(BlockIds.SleepFrom - 1)) && !Sleeping.Is(BlockIds.IronLadder), "die Grenzen stimmen");
        Assert.True(New.All(x => ItemCatalog.Source(x.First).Contains("Rechtsklick")), "jeder neue Schlafplatz wird erklärt");
    }

    [Test]
    public static void RecipesModelsAndIcons()
    {
        foreach (var spot in New)
        {
            var r = Recipes.All.Single(x => x.Output.Id == spot.First);
            Assert.True(r.Output.Count == 1 && r.Inputs.All(i => i == Recipes.AnyBoard || i == Recipes.AnyGear || ItemRegistry.Exists(i)) && r.Cells.Length == r.Inputs.Length, $"{spot.Name}: Rezept");
        }

        foreach (var spot in Sleeping.Spots.Where(x => x.Epoch > 0))
            foreach (ushort part in new[] { spot.First, spot.HeadFirst })
                for (int f = 0; f < 4; f++)
                {
                    var boxes = Models.Block((ushort)(part + f));
                    Assert.True(boxes is { Count: >= 3 }, $"{spot.Name} {f}: hat ein Modell");
                    float top = spot.OtherLevel != 0 ? 16 : 32; // nur Betten ohne obere Liege dürfen höher ragen (Himmel)
                    foreach (var b in boxes!)
                        Assert.True(b.X0 >= 0 && b.Y0 >= 0 && b.Z0 >= 0 && b.X1 <= 16 && b.Z1 <= 16 && b.Y1 <= top && b.X1 > b.X0 && b.Y1 > b.Y0 && b.Z1 > b.Z0
                                    && b.Tile >= 0 && b.Tile < BlockRegistry.TileCount, $"{spot.Name} {f}: Quader {b}");
                }

        var icons = new HashSet<string>();
        foreach (var spot in New)
        {
            var whole = Models.SleepWhole(spot);
            Assert.True(whole.Max(b => b.Z1) > 28 && whole.Min(b => b.Z0) < 4, $"{spot.Name}: zwei Blöcke lang");
            Assert.True(whole.Any(b => b.Y1 >= spot.Surface - 1 && b.Y0 <= spot.Surface + 1 && b.Z0 < 16 && b.Z1 > 16), $"{spot.Name}: Liegefläche läuft über die Blockgrenze");

            var mesh = Models.Item(spot.First);
            Assert.True(!mesh.IsEmpty, $"{spot.Name}: Stück in der Hand");
            for (int i = 0; i < mesh.VertexCount * 3; i++) Assert.True(MathF.Abs(mesh.Positions[i]) <= 0.6f, $"{spot.Name}: passt in die Hand");

            int tile = BlockRegistry.Get(spot.First).ItemTile;
            var pixels = Enumerable.Range(0, 256).Select(i => TextureAtlas.Pixel(tile, i % 16, i / 16)).ToArray();
            Assert.True(pixels.Count(p => p.A > 0) > 40, $"{spot.Name}: Symbol zeigt etwas");
            Assert.True(icons.Add(string.Join(";", pixels)), $"{spot.Name}: Symbol sieht anders aus als die übrigen");
        }
        foreach (int tile in Enumerable.Range(BlockRegistry.TileClothLinen, BlockRegistry.TileClothTicking - BlockRegistry.TileClothLinen + 1))
            Assert.True(Enumerable.Range(0, 256).All(i => TextureAtlas.Pixel(tile, i % 16, i / 16).A == 255), "Stoffkacheln sind ganz gefüllt");
    }

    [Test]
    public static void BetterBedsHealFaster()
    {
        var slow = new Vitals(new WorldSettings()) { Health = 5 };
        var fast = new Vitals(new WorldSettings()) { Health = 5 };
        var list = new List<(float, DamageCause)>();
        for (int i = 0; i < 600; i++)
        {
            slow.Tick(0.05, new VitalsInput(0, false, 15, 15), list);
            fast.Tick(0.05, new VitalsInput(0, false, 15, 15, false, 1, 2), list);
        }
        Assert.True(slow.Health > 5.9f && System.Math.Abs((fast.Health - 5) / (slow.Health - 5) - 2) < 0.02, $"doppelt so schnell ({slow.Health:0.00} zu {fast.Health:0.00})");
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Den Schlafplatz wie ein Spieler setzen: in die Hand, hinschauen, Rechtsklick.</summary>
    private static void Place(GameServer server, GameClient a, string key, Vec3d from, float yaw, BlockPos at, Action pump)
    {
        ushort item = Sleeping.ByKey(key).First;
        server.ClearInventoryForTest("Anna");
        server.SetSlotForTest("Anna", 0, new ItemStack(item, 1));
        a.SelectSlot(0);
        a.SendMove(from, yaw, 0);
        Assert.Eventually(() => a.Inventory[0].Id == item, pump, "in der Hand");
        a.RequestPlace(at);
    }

    private static Vec3d Stand(BlockPos p) => new(p.X + 0.5, p.Y, p.Z + 0.5);

    [Test]
    public static void BunkHoldsTwoAndComesDownWhole() => SleepTests.Run(true, (server, a, b, feet, pump) =>
    {
        var bunk = Sleeping.ByKey("bunk_bed");
        var upperSpot = Sleeping.ByKey("bunk_bed_upper");
        var foot = feet.Offset(3, 0, 0);
        int facing = Doors.FacingFromYaw(0);
        var (dx, dz) = Facings.Dir(facing);
        var head = foot.Offset(dx, 0, dz);
        var above = foot.Offset(0, 1, 0);
        var aboveHead = head.Offset(0, 1, 0);

        Place(server, a, "bunk_bed", Stand(feet), 0, foot, pump);
        Assert.Eventually(() => a.World.GetBlock(foot) == Facings.Make(bunk.First, facing) && a.World.GetBlock(head) == Facings.Make(bunk.HeadFirst, facing)
                                && a.World.GetBlock(above) == Facings.Make(upperSpot.First, facing) && a.World.GetBlock(aboveHead) == Facings.Make(upperSpot.HeadFirst, facing),
            pump, "vier Blöcke");

        b!.SendMove(Stand(feet), 0, 0);
        SleepTests.Sleep(server, a, "Anna", foot, pump);
        b.UseBlock(above);
        Assert.Eventually(() => server.IsSleepingForTest("Bert"), pump, "Bert schläft oben");
        Assert.Eventually(() => server.TimeRate == Sleeping.TimeScale, pump, "beide schlafen");
        Assert.True((server.PositionForTest("Bert")!.Value - Stand(aboveHead)).Length < 0.1 && (server.PositionForTest("Anna")!.Value - Stand(head)).Length < 0.1, "unten und oben");
        Assert.True(server.SpawnBedForTest("Bert") == aboveHead, "auch die obere Liege merkt sich den Wiedereinstieg");

        // oben abgebaut: alles fällt, ein Stockbett kommt zurück, beide wachen auf
        a.RequestBreak(above);
        Assert.Eventually(() => new[] { foot, head, above, aboveHead }.All(p => a.World.GetBlock(p) == BlockIds.Air), pump, "alle vier weg");
        Assert.Eventually(() => !server.IsSleepingForTest("Anna") && !server.IsSleepingForTest("Bert"), pump, "beide wach");
        Assert.True(server.SpawnBedForTest("Bert") is null && server.SpawnBedForTest("Anna") is null, "vergessen");
        Assert.Eventually(() => server.LooseItemCount(bunk.First) + a.Inventory.CountOf(bunk.First) + b.Inventory.CountOf(bunk.First) == 1, pump, "genau ein Stockbett");

        // der Boden unter dem Fußende weg: wieder fällt alles (Bert geht vorher weg, denn ein Bett hält auf und lässt sich nicht auf jemanden stellen)
        b.SendMove(Stand(feet), 0, 0);
        Assert.Eventually(() => (server.PositionForTest("Bert")!.Value - Stand(feet)).Length < 0.1, pump, "Bert steht daneben");
        Place(server, a, "bunk_bed", Stand(feet), 0, foot, pump);
        Assert.Eventually(() => a.World.GetBlock(aboveHead) == Facings.Make(upperSpot.HeadFirst, facing), pump, "steht wieder");
        Grip.Pickaxe(server, a, pump);
        a.RequestBreak(foot.Offset(0, -1, 0));
        Assert.Eventually(() => new[] { foot, head, above, aboveHead }.All(p => a.World.GetBlock(p) == BlockIds.Air), pump, "ohne Boden weg");
    });

    [Test]
    public static void BunkNeedsHeadroomAndRisesOnTheFloor() => SleepTests.Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        Vec3d? risen = null;
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); else if (e is ClientEvent.Teleported t) risen = t.Position; }); }
        var foot = feet.Offset(9, 0, 0);
        var (dx, dz) = Facings.Dir(Doors.FacingFromYaw(0));
        var block = foot.Offset(dx, 1, dz);
        server.SetBlockForTest(block, BlockIds.Stone);
        Assert.Eventually(() => a.World.GetBlock(block) == BlockIds.Stone, Pump, "Stein über dem Kopfende");
        var from = Stand(foot.Offset(-2, 0, 0));
        Place(server, a, "iron_bunk", from, 0, foot, Pump);
        Assert.Eventually(() => chats.Any(c => c.Contains("Stockbett")), Pump, "Hinweis");
        Assert.True(a.World.GetBlock(foot) == BlockIds.Air && a.Inventory[0].Id == Sleeping.ByKey("iron_bunk").First, "nichts gesetzt, nichts verbraucht");

        server.SetBlockForTest(block, BlockIds.Air);
        Assert.Eventually(() => a.World.GetBlock(block) == BlockIds.Air, Pump, "frei");
        a.RequestPlace(foot);
        Assert.Eventually(() => Sleeping.Of(a.World.GetBlock(block)) is { Upper: true }, Pump, "steht");

        // oben geschlafen, gestorben: man steht neben dem Bett auf dem Boden auf, nicht am Anfang der Welt
        SleepTests.Sleep(server, a, "Anna", foot.Offset(0, 1, 0), Pump);
        SleepTests.Wake(server, a, "Anna", Pump);
        server.HurtPlayerForTest("Anna", 500);
        Assert.Eventually(() => a.IsDead, Pump, "tot");
        risen = null;
        a.Respawn();
        Assert.Eventually(() => risen is not null && !a.IsDead, Pump, "wieder auf");
        Assert.True((risen!.Value - Stand(foot)).Length < 3 && System.Math.Abs(risen.Value.Y - foot.Y) < 0.1, $"am Stockbett auf dem Boden ({risen})");
    });

    /// <summary>
    /// Nach dem Tod steht man am Bett frei und steckt in nichts: auf der Liegefläche, in einer zwei Blöcke hohen Kammer daneben, vor einer Nische eine Stufe
    /// tiefer. Füllt das Bett die ganze Kammer, gibt es keinen freien Platz; dann steht man darin und geht hinaus, sobald ein Weg offen ist.
    /// </summary>
    [Test]
    public static void AfterDeathOneStandsFreeEvenInANarrowChamber() => SleepTests.Run(false, (server, a, _, feet, _) =>
    {
        Vec3d? risen = null;
        void Pump() { a.Poll(e => { if (e is ClientEvent.Teleported t) risen = t.Position; }); }
        var foot = feet.Offset(6, 0, 0);
        var (dx, dz) = Facings.Dir(Doors.FacingFromYaw(0));
        var head = foot.Offset(dx, 0, dz);
        var spot = Sleeping.Spots.First(x => x.SetsSpawn && x.Epoch == 0);
        Place(server, a, spot.Key, Stand(feet.Offset(3, 0, 0)), 0, foot, Pump);
        Assert.Eventually(() => Sleeping.Is(a.World.GetBlock(head)), Pump, "Bett steht");
        SleepTests.Sleep(server, a, "Anna", foot, Pump);
        SleepTests.Wake(server, a, "Anna", Pump);

        Vec3d Rise()
        {
            server.HurtPlayerForTest("Anna", 500);
            Assert.Eventually(() => a.IsDead, Pump, "tot");
            risen = null;
            a.Respawn();
            Assert.Eventually(() => risen is not null && !a.IsDead, Pump, "wieder auf");
            return risen!.Value;
        }
        void Build(params (BlockPos At, ushort Id)[] parts)
        {
            server.SetBlocks(parts);
            Assert.Eventually(() => parts.All(p => a.World.GetBlock(p.At) == p.Id), Pump, "gebaut");
        }
        void Free(string what, double height)
        {
            var at = Rise();
            Assert.True(!PlayerBody.Collides(a.World, at) && PlayerBody.Collides(a.World, at with { Y = at.Y - 0.05 }) && System.Math.Abs(at.Y - foot.Y - height) < 0.01
                && (at - Stand(foot)).Length < 3, $"{what}: steht frei auf {height:0.00} über dem Boden ({at - Stand(foot)})");
        }

        Free("im Freien auf der Liegefläche", Bulk.TopAt(a.World, head));

        // Kammer, zwei Blöcke hoch: das Bett und ein Platz neben dem Fußende
        var beside = foot.Offset(1, 0, 0);
        var walls = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int z = -3; z <= 2; z++)
        for (int y = 0; y <= 2; y++)
            if (foot.Offset(x, y, z) is var p && (y == 2 || p != foot.Offset(0, y, 0) && p != head.Offset(0, y, 0) && p != beside.Offset(0, y, 0))) walls.Add((p, BlockIds.Stone));
        Build([.. walls]);
        Free("enge Kammer", 0);

        // Nische: der Boden daneben liegt eine Stufe tiefer
        Build((beside.Offset(0, 1, 0), BlockIds.Stone), (beside.Offset(0, -2, 0), BlockIds.Stone), (beside.Offset(0, -1, 0), BlockIds.Air));
        Free("vor der Nische", -1);

        // nur das Bett in der Kammer: im Bett, und durch die erste Öffnung hinaus
        Build((beside, BlockIds.Stone));
        var inBed = Rise();
        Assert.True((inBed - Stand(head)).Length < 1.1, $"in der zugebauten Kammer im Bett ({inBed - Stand(head)})");
        var way = inBed.ToBlockPos();
        Build((way.Offset(1, 0, 0), BlockIds.Air), (way.Offset(1, 1, 0), BlockIds.Air));
        var body = new PlayerBody { Position = inBed, Yaw = -System.Math.PI / 2 };
        for (int i = 0; i < 60 && body.Position.X < way.X + 1.4; i++) body.Step(a.World, new MoveInput(1, 0, false, false, false), 1.0 / 60);
        Assert.True(body.Position.X > way.X + 1.3 && !PlayerBody.Collides(a.World, body.Position), $"kommt nicht hinaus ({body.Position - inBed})");
    });

    [Test]
    public static void HammockHangsBetweenTwoWalls() => SleepTests.Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        var spot = Sleeping.ByKey("linen_hammock");
        var left = feet.Offset(3, 1, 0);
        var right = feet.Offset(6, 1, 0);
        var from = Stand(feet.Offset(3, 0, 2));
        var first = left.Offset(1, 0, 0);
        var second = left.Offset(2, 0, 0);
        server.SetBlocks((left.Offset(0, -1, 0), BlockIds.Stone), (left, BlockIds.Stone), (right.Offset(0, -1, 0), BlockIds.Stone));
        Assert.Eventually(() => a.World.GetBlock(left) == BlockIds.Stone, Pump, "eine Wand");

        Place(server, a, "linen_hammock", from, 0, first, Pump);
        Assert.Eventually(() => chats.Any(c => c.Contains("Hängematte braucht")), Pump, "mit nur einer Wand nicht");
        Assert.True(a.World.GetBlock(first) == BlockIds.Air && a.Inventory[0].Id == spot.First, "nichts verbraucht");

        server.SetBlockForTest(right, BlockIds.Stone);
        Assert.Eventually(() => a.World.GetBlock(right) == BlockIds.Stone, Pump, "zweite Wand");
        a.RequestPlace(second); // an der rechten Wand geklickt, quer geschaut: sie findet ihre Richtung selbst
        Assert.Eventually(() => Sleeping.Of(a.World.GetBlock(first)) == spot && Sleeping.Of(a.World.GetBlock(second)) == spot, Pump, "hängt zwischen den Wänden");
        ushort one = a.World.GetBlock(first), two = a.World.GetBlock(second);
        Assert.True(Sleeping.IsHead(one) != Sleeping.IsHead(two) && Sleeping.Facing(one) == Sleeping.Facing(two), "Kopf und Fuß in einer Richtung");

        SleepTests.Sleep(server, a, "Anna", first, Pump);
        // eine Wand weg: sie fällt, man wacht auf
        server.SetBlockForTest(left, BlockIds.Air);
        var broken = new BlockPos(left.X, left.Y, left.Z);
        a.RequestBreak(broken.Offset(0, -1, 0)); // irgendeine Änderung daneben, die Prüfung läuft über den Server
        a.WakeUp();
        Assert.Eventually(() => !server.IsSleepingForTest("Anna"), Pump, "wach");
        server.SetBlockForTest(left, BlockIds.Stone);
        Assert.Eventually(() => a.World.GetBlock(left) == BlockIds.Stone, Pump, "Wand wieder da");
        a.RequestBreak(right);
        Assert.Eventually(() => a.World.GetBlock(first) == BlockIds.Air && a.World.GetBlock(second) == BlockIds.Air, Pump, "ohne Wand heruntergefallen");
        Assert.Eventually(() => server.LooseItemCount(spot.First) + a.Inventory.CountOf(spot.First) >= 1, Pump, "als Gegenstand");
    });

    [Test]
    public static void HammockNeedsGroundOrWaterBelow() => SleepTests.Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        var left = feet.Offset(3, 1, 0);
        var first = left.Offset(1, 0, 0);
        var blocks = new List<(BlockPos, ushort)> { (left, BlockIds.Stone), (left.Offset(3, 0, 0), BlockIds.Stone) };
        for (int x = 1; x <= 2; x++)
            for (int y = 1; y <= 4; y++) blocks.Add((left.Offset(x, -y, 0), BlockIds.Air)); // eine Grube, vier tief
        for (int x = 1; x <= 2; x++) blocks.Add((left.Offset(x, -5, 0), BlockIds.Stone));
        server.SetBlocks([.. blocks]);
        Assert.Eventually(() => a.World.GetBlock(left) == BlockIds.Stone && a.World.GetBlock(left.Offset(1, -2, 0)) == BlockIds.Air, Pump, "Grube");

        Place(server, a, "rope_hammock", Stand(feet.Offset(3, 0, 2)), 0, first, Pump);
        Assert.Eventually(() => chats.Any(c => c.Contains("Hängematte braucht")), Pump, "über dem Abgrund nicht");

        server.SetBlocks((left.Offset(1, -3, 0), BlockIds.Stone));
        Assert.Eventually(() => a.World.GetBlock(left.Offset(1, -3, 0)) == BlockIds.Stone, Pump, "Boden höher");
        a.RequestPlace(first);
        Assert.Eventually(() => Sleeping.Of(a.World.GetBlock(first)) is { Hanging: true }, Pump, "drei tief geht");
    });

    [Test]
    public static void ChestBedStoresAtTheFoot() => SleepTests.Run(false, (server, a, _, feet, pump) =>
    {
        var spot = Sleeping.ByKey("chest_bed");
        var foot = feet.Offset(3, 0, 0);
        var (dx, dz) = Facings.Dir(Doors.FacingFromYaw(0));
        var head = foot.Offset(dx, 0, dz);
        Place(server, a, "chest_bed", Stand(feet), 0, foot, pump);
        Assert.Eventually(() => Sleeping.Of(a.World.GetBlock(head)) == spot, pump, "steht");

        server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.Linen, 7));
        Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Linen, pump, "Leinen in der Hand");
        a.UseBlock(foot);
        Assert.Eventually(() => a.Container is { Kind: ContainerKind.BedChest } c && c.Pos == foot && c.Slots.Length == spot.Storage, pump, "die Truhe geht auf");
        Assert.True(!server.IsSleepingForTest("Anna"), "am Fußende schläft man nicht ein");
        a.ClickSlot(SlotArea.Inventory, 0, 0);
        a.ClickSlot(SlotArea.Container, 4, 0);
        Assert.Eventually(() => a.Container is { } c && c.Slots[4] is { Id: ItemIds.Linen, Count: 7 }, pump, "liegt drin");

        SleepTests.Sleep(server, a, "Anna", head, pump);
        SleepTests.Wake(server, a, "Anna", pump);

        // das Kopfteil abgebaut: die Truhe am Fußende geht mit, ihr Inhalt liegt da
        a.RequestBreak(head);
        Assert.Eventually(() => a.World.GetBlock(head) == BlockIds.Air && a.World.GetBlock(foot) == BlockIds.Air, pump, "weg");
        Assert.Eventually(() => server.LooseItemCount(ItemIds.Linen) + a.Inventory.CountOf(ItemIds.Linen) == 7, pump, "Inhalt fällt heraus");
        Assert.Eventually(() => server.LooseItemCount(spot.First) + a.Inventory.CountOf(spot.First) == 1, pump, "ein Truhenbett");

        // ein Würfel oben aus dem Boden gemeißelt: das ganze Bett fällt, auch hier geht nichts verloren
        Place(server, a, "chest_bed", Stand(feet), 0, foot, pump);
        Assert.Eventually(() => Sleeping.Of(a.World.GetBlock(head)) == spot, pump, "steht wieder");
        ushort chisel = Chisels.Of(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
        server.SetSlotForTest("Anna", 0, new ItemStack(chisel, 1));
        server.SetSlotForTest("Anna", 1, new ItemStack(hammer, 1));
        a.SelectSlot(1);
        Assert.Eventually(() => a.Inventory[0].Id == chisel && a.Inventory[1].Id == hammer, pump, "Meißel und Hammer");
        a.SwapHands();
        Assert.Eventually(() => a.OffHand.Id == hammer, pump, "Hammer in der Nebenhand");
        a.SelectSlot(0);
        a.Chisel(foot.Offset(0, -1, 0), 3, 15, 3, 1);
        Assert.Eventually(() => a.World.GetBlock(foot) == BlockIds.Air && a.World.GetBlock(head) == BlockIds.Air, pump, "ohne ganzen Boden fällt das Bett, beide Teile");
    });
}
