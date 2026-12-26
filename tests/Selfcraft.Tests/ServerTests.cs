using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class ServerTests
{
    private static string TempWorld()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        return dir;
    }

    private static GameServer StartServer(string dir, long seed = 4711, string[]? admins = null)
    {
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir,
            WorldName = "Testwelt",
            Seed = seed,
            Port = 0,
            BindAddress = IPAddress.Loopback,
            ViewDistance = 2,
            Admins = admins ?? [],
            SpawnCreatures = false,
        });
        server.Start();
        return server;
    }

    private static GameClient Join(GameServer server, string name) =>
        GameClient.Connect("127.0.0.1", server.Port, name, TimeSpan.FromSeconds(10));

    [Test]
    public static void MessagesRoundTrip()
    {
        IMessage[] messages =
        [
            new HelloMsg(Protocol.Version, "Ada"),
            new MoveMsg(new Vec3d(512000.25, 120.5, -3.75), 1.5f, -0.25f),
            new BreakBlockMsg(new BlockPos(1, 2, 3)),
            new PlaceBlockMsg(new BlockPos(-1, 200, 7), 4),
            new SelectSlotMsg(8),
            new WelcomeMsg(3, "Welt", new Vec3d(1, 2, 3), 0.5f, 0.1f, 6, 36.33, true, "k7", new WorldSettings { DaysPerMonth = 12, AllowMap = false }),
            new WorldRulesMsg(new WorldSettings { SurfaceTinDeposits = 0.02f, PlayerLives = 3, Seasons = false }),
            new ChatSendMsg("/zeit 12"),
            new QuickMarkMsg(null, 0),
            new QuickMarkMsg(new BlockPos(5, -6, 7), 81),
            new EditMarkMsg(MarkEdit.Change, new MapMark(4, 512000, 90, 511000, "Zinn, hinten links", 0xEF8A2A, MarkIcon.Ore, true)),
            new MarksMsg([]),
            new MarksMsg([new MapMark(1, 2, 3, 4, "Zuhause", 0x3C7FD9, MarkIcon.Home, false), new MapMark(9, 8, 7, 6, "Höhle", 1, MarkIcon.Cave, true)]),
            new MarkChangedMsg(new MapMark(1, 2, 3, 4, "Hier gestorben", 0xF4EFE2, MarkIcon.Death, true), true),
            new SamplesMsg([]),
            new SamplesMsg([new OreSample(SampleSource.Pan, 512003, 511004, [0, 1, 255, 5, 0, 0, 2]), new OreSample(SampleSource.Core, 5, 6, [4, 0], [17, 0])]),
            new TimeMsg(40.5),
            new ChatMsg(ChatKind.System, "Anna ist beigetreten."),
            new RejectMsg("voll"),
            new ChunkUnloadMsg(new ChunkPos(5, 1, -5)),
            new ViewDistanceMsg(12),
            new BlockChangedMsg(new BlockPos(9, 8, 7), BlockIds.Log),
            new PlayerJoinedMsg(2, "Anna", new Vec3d(4, 5, 6), 1, 2),
            new PlayerLeftMsg(2),
            new PlayerMovedMsg(2, new Vec3d(4, 5, 6), 1, 2),
            new PlayerHeldMsg(2, BlockIds.Planks, ItemIds.WoodTongs),
            new PlayerHeldMsg(2, ItemIds.WoodTongs, ItemIds.WoodTongs, false, 2, 17),
            new TeleportMsg(new Vec3d(7, 8, 9)),
            new UseBlockMsg(new BlockPos(3, 70, -2)),
            new EatMsg(2),
            new HealOtherMsg(3, 4),
            new RespawnMsg(),
            new DropItemMsg(4, true),
            new DropItemMsg(14, false, 77),
            new AttackMsg(77),
            new PlayerStatsMsg(12.5f, 15.2f, 900, [1, 2, 3, 4, 5], 30, 40, -3.5f, Healing: 1.3f, HungerRate: 1.47f),
            new PlayerHurtMsg(2.5f, 1),
            new DeathMsg("Anna ist verhungert.", 2),
            new EntitySpawnMsg(9, Selfcraft.Core.Entities.EntityKind.Item, new Vec3d(1, 2, 3), 0.5f, ItemIds.Berries, 3),
            new EntitySpawnMsg(9, Selfcraft.Core.Entities.EntityKind.Item, new Vec3d(1, 2, 3), 0.5f, ItemIds.WoodTongs, 1, 14),
            new EntityMovesMsg([new EntityMove(9, new Vec3d(1, 2, 3), 1), new EntityMove(10, new Vec3d(4, 5, 6), 2)]),
            new EntityRemoveMsg(9),
            new EntityHurtMsg(10),
            new EntityStrikeMsg(11),
            new EntityMoodMsg(12, Selfcraft.Core.Entities.Mood.Threat),
            new KnockbackMsg(new Vec3d(3, 4, 0)),
            new ClickSlotMsg(SlotArea.Grid, 4, 2),
            new ClickSlotMsg(SlotArea.Inventory, 61, 0, -5),
            new FillRecipeMsg(5),
            new CloseInventoryMsg(),
            new ContainerSettingMsg(SettingKey.OutputAmount, -8),
            new AnvilHitMsg(new BlockPos(1, 2, 3)),
            new SmithActionMsg(SmithActionKind.Hammer, new BlockPos(-4, 70, 9), 15, 3, 4, SmithMode.Upset, 2, 0),
            new WorkActionMsg(WorkActionKind.Add, new BlockPos(-5, 70, 12), 3, 9, 4, 2),
            new TerminalClickMsg(ItemIds.Flint, 0, 2),
            new TerminalStoreAllMsg(),
            new TerminalPinMsg(ItemIds.Stick),
            new UseEntityMsg(7, true),
            new TerminalMsg(new BlockPos(4, 5, 6), 2, [new TerminalEntry(ItemIds.Flint, 0, 5000, 1.5)], [ItemIds.Flint], 3),
            new ContainerMsg(ContainerKind.Smelter, new BlockPos(1, 1, 1), new ItemStack[7], true, 0.5f, 0.25f, "", "Schmelze: 3 Kupfer", 2, 64),
            new ContainerMsg(ContainerKind.CokeOven, new BlockPos(1, 1, 1), new ItemStack[3], true, 0.5f, 0.25f, "", "", 0, 0,
                new ContainerGauges(HeatState.Burning, 1186.5f, 0, false, 0, 3, 2, 1, 24, 6)),
        ];
        foreach (var m in messages)
        {
            var frame = Protocol.Encode(m);
            var back = Protocol.Decode(frame.AsSpan(4));
            Assert.Equal(m, back, $"Nachricht {m.Type}");
        }
        var shrooms = new ShroomsMsg([2, 0, 1], [(1, new ShroomEffect(6.5f, 0.4f)), (2, default)]);
        var shroomsBack = (ShroomsMsg)Protocol.Decode(Protocol.Encode(shrooms).AsSpan(4));
        Assert.True(shroomsBack.Names.SequenceEqual(shrooms.Names) && shroomsBack.Known.SequenceEqual(shrooms.Known), "Nachricht Shrooms");
        var smith = new SmithStateMsg(true, new BlockPos(4, 5, 6), new ItemStack(ItemIds.SmithPiece0, 1, 77 << 12 | 900), 3, Enumerable.Repeat((byte)2, 256).ToArray());
        var smithBack = (SmithStateMsg)Protocol.Decode(Protocol.Encode(smith).AsSpan(4));
        Assert.True(smithBack.Open && smithBack.Anvil == smith.Anvil && smithBack.Item == smith.Item && smithBack.Recipe == 3
                    && smithBack.Heights.SequenceEqual(smith.Heights), "Nachricht SmithState");
        var work = new WorkpieceMsg(new BlockPos(-5, 70, 12), WorkKind.Clay, 6, [1, 2, 255], true);
        var workBack = (WorkpieceMsg)Protocol.Decode(Protocol.Encode(work).AsSpan(4));
        Assert.True(workBack.Pos == work.Pos && workBack.Kind == WorkKind.Clay && workBack.Recipe == 6 && workBack.Choose
                    && workBack.Cells.SequenceEqual(work.Cells), "Nachricht Werkstück");

        var inv = new InventoryUpdateMsg([new ItemStack(BlockIds.Dirt, 12), ItemStack.Empty, new ItemStack(ItemIds.FlintAxe, 1, 17)], 1,
            new ItemStack(ItemIds.Flint, 3), [ItemStack.Empty, new ItemStack(ItemIds.Stick, 2)],
            [new ItemStack(Metals.Armor(Metal.Iron, ArmorPiece.Helmet), 1, 4), ItemStack.Empty, ItemStack.Empty, ItemStack.Empty],
            new ItemStack(ItemIds.WoodTongs, 1, 7)) { Layout = 12 };
        var invBack = (InventoryUpdateMsg)Protocol.Decode(Protocol.Encode(inv).AsSpan(4));
        Assert.Equal(inv, invBack, "Inventar mit Abnutzung, Mauszeiger, Raster und Standnummer");
        var spread = (SpreadSlotsMsg)Protocol.Decode(Protocol.Encode(new SpreadSlotsMsg(true, [(SlotArea.Grid, 3), (SlotArea.Inventory, 40)], 9)).AsSpan(4));
        Assert.True(spread is { OneEach: true, Layout: 9, Slots: [(SlotArea.Grid, 3), (SlotArea.Inventory, 40)] }, "Verteilen mit Standnummer");

        var chunk = new Chunk(new ChunkPos(1, 2, 3));
        chunk.Set(1, 1, 1, BlockIds.Sand);
        var chunkBack = (ChunkDataMsg)Protocol.Decode(Protocol.Encode(new ChunkDataMsg(chunk)).AsSpan(4));
        Assert.Equal(BlockIds.Sand, chunkBack.Chunk.Get(1, 1, 1), "Chunk-Inhalt");
    }

    [Test]
    public static void TwoPlayersSeeEachOthersChanges()
    {
        string dir = TempWorld();
        try
        {
            using var server = StartServer(dir);
            using var a = Join(server, "Anna");
            using var b = Join(server, "Bernd");

            var eventsA = new List<ClientEvent>();
            var eventsB = new List<ClientEvent>();
            void Pump()
            {
                a.Poll(eventsA.Add);
                b.Poll(eventsB.Add);
            }

            // Beide bekommen die Chunks um den Startpunkt.
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && b.World.HasChunk(feet.Chunk)
                                    && a.World.HasChunk(feet.Offset(0, -1, 0).Chunk), Pump, "Chunks am Startpunkt kommen an");
            Assert.True(eventsA.Any(e => e is ClientEvent.PlayerJoined j && j.Name == "Bernd"), "Anna sieht Bernd beitreten");

            // Anna baut den Block unter ihren Füßen ab.
            var below = feet.Offset(0, -1, 0);
            ushort before = a.World.GetBlock(below);
            Assert.True(BlockRegistry.Get(before).Breakable, $"Block unter den Füßen abbaubar ({BlockRegistry.Get(before).Name})");
            a.RequestBreak(below);
            Assert.Eventually(() => b.World.GetBlock(below) == BlockIds.Air, Pump, "Bernd sieht den abgebauten Block");
            // Der Block fällt ins Loch; Anna steigt hinein und sammelt ihn auf.
            a.SendMove(a.StartPosition - new Vec3d(0, 1, 0), 0, 0);
            Assert.Eventually(() => !a.Inventory[0].IsEmpty, Pump, "Anna hat den Block im Inventar");
            ushort item = a.Inventory[0].Id;

            // Und setzt ihn wieder.
            a.SendMove(a.StartPosition, 0, 0);
            Thread.Sleep(100);
            a.RequestPlace(below);
            Assert.Eventually(() => b.World.GetBlock(below) == item, Pump, "Bernd sieht den gesetzten Block");
            Assert.Eventually(() => a.Inventory[0].IsEmpty, Pump, "Annas Inventar wieder leer");

            // Ein Block weit weg wird abgelehnt.
            var far = feet.Offset(0, -1, 20);
            ushort farBlock = a.World.GetBlock(far);
            a.RequestBreak(far);
            Thread.Sleep(300);
            Pump();
            Assert.Equal(farBlock, b.World.GetBlock(far), "zu weit entfernter Block bleibt");

            // Bewegung kommt beim anderen an.
            var moved = a.StartPosition + new Vec3d(1, 0, 0);
            a.SendMove(moved, 0.5f, 0);
            Assert.Eventually(() => eventsB.Any(e => e is ClientEvent.PlayerMoved m && m.Position == moved), Pump, "Bernd sieht Anna laufen");

            // Gleicher Name wird abgelehnt.
            bool rejected = false;
            try { using var dup = Join(server, "anna"); }
            catch (IOException) { rejected = true; }
            Assert.True(rejected, "zweite Anna wird abgelehnt");

            b.Dispose();
            Assert.Eventually(() => eventsA.Any(e => e is ClientEvent.PlayerLeft), Pump, "Anna sieht Bernd gehen");
        }
        finally
        {
            TryDelete(dir);
        }
    }

    /// <summary>
    /// Schritt 3 nach „Alles bewegt sich“: Was ein Spieler in Haupt- und Nebenhand hält, sehen die anderen, auch wer erst später
    /// beitritt; Wechseln und Weglegen kommt an, wer geht, verschwindet aus der Liste.
    /// </summary>
    [Test]
    public static void OthersSeeWhatIsHeld()
    {
        string dir = TempWorld();
        try
        {
            using var server = StartServer(dir);
            using var a = Join(server, "Anna");
            var eventsA = new List<ClientEvent>();
            var eventsB = new List<ClientEvent>();
            GameClient? b = null;
            void Pump()
            {
                a.Poll(eventsA.Add);
                b?.Poll(eventsB.Add);
            }

            // Anna: Bretter in Feld 0, Holzzange in die Nebenhand
            server.SetSlotForTest("Anna", 0, new ItemStack(BlockIds.Planks, 5));
            server.SetSlotForTest("Anna", 1, new ItemStack(ItemIds.WoodTongs, 1));
            Assert.Eventually(() => a.Inventory[1].Id == ItemIds.WoodTongs, Pump, "Anna hat die Zange");
            a.SelectSlot(1);
            a.SwapHands();
            Assert.Eventually(() => a.OffHand.Id == ItemIds.WoodTongs, Pump, "Zange in der Nebenhand");
            a.SelectSlot(0);

            // Bernd kommt erst jetzt und sieht trotzdem beides
            b = Join(server, "Bernd");
            Assert.Eventually(() => b.OthersHeld.TryGetValue(a.PlayerId, out var h) && h == (BlockIds.Planks, ItemIds.WoodTongs), Pump,
                "Bernd sieht Bretter und Zange bei Anna");
            Assert.True(eventsB.Any(e => e is ClientEvent.PlayerHeld p && p.Id == a.PlayerId), "als Ereignis für die Figur");

            // Leere Hand kommt an, Nebenhand bleibt
            a.SelectSlot(2);
            Assert.Eventually(() => b.OthersHeld[a.PlayerId] == (0, ItemIds.WoodTongs), Pump, "Bernd sieht Annas leere Hand");

            // Umgekehrt: Bernd nimmt etwas in die Hand, Anna sieht es; Bernd selbst steht nicht in seiner eigenen Liste
            server.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.WoodTongs, 1));
            Assert.Eventually(() => a.OthersHeld.TryGetValue(b.PlayerId, out var h) && h.Main == ItemIds.WoodTongs, Pump, "Anna sieht Bernds Zange");
            Assert.True(!b.OthersHeld.ContainsKey(b.PlayerId), "keine Meldung über sich selbst");

            b.Dispose();
            Assert.Eventually(() => !a.OthersHeld.ContainsKey(b.PlayerId), Pump, "Bernd ist weg, seine Hand auch");
        }
        finally
        {
            TryDelete(dir);
        }
    }

    /// <summary>
    /// Wer umschaltet, während eine Inventarmeldung unterwegs ist (etwa beim Aufheben), behält das neue Feld; beim Beitritt gilt das zuletzt
    /// gewählte. Vorher sprang die Auswahl im Bild zurück, der Server rechnete mit dem anderen Feld.
    /// </summary>
    [Test]
    public static void SelectedSlotDoesNotJumpBack()
    {
        string dir = TempWorld();
        try
        {
            using var server = StartServer(dir);
            using (var a = Join(server, "Anna"))
            {
                Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk), () => a.Poll(_ => { }), "beigetreten");
                server.SetSlotForTest("Anna", 3, new ItemStack(BlockIds.Torch, 1)); // die Meldung ist unterwegs, noch mit Feld 0
                a.SelectSlot(3);
                Assert.Eventually(() => a.Inventory[3].Id == BlockIds.Torch, () => a.Poll(_ => { }), "Fackel kommt an");
                Assert.Equal(3, a.Inventory.Selected, "das gewählte Feld bleibt");
                server.SetSlotForTest("Anna", 4, new ItemStack(BlockIds.Planks, 1));
                Assert.Eventually(() => a.Inventory[4].Id == BlockIds.Planks, () => a.Poll(_ => { }), "Bretter kommen an");
                Assert.Equal(3, a.Inventory.Selected, "auch bei der nächsten Meldung");
                // erst gehen, wenn der Server die Wahl gelesen hat: Nachrichten kommen der Reihe nach an, seine Antwort auf den Chat also danach
                bool heard = false;
                a.SendChat("gewählt");
                Assert.Eventually(() => heard, () => a.Poll(e => heard |= e is ClientEvent.Chat { Text: var text } && text.Contains("gewählt")), "der Server hat alles gelesen");
            }
            GameClient? again = null;
            Assert.Eventually(() =>
            {
                try { again ??= Join(server, "Anna"); }
                catch (IOException) { return false; } // der Server hat das Gehen noch nicht bemerkt
                return true;
            }, () => { }, "Anna kommt wieder");
            using (again!)
            {
                Assert.Eventually(() => again!.Inventory[3].Id == BlockIds.Torch, () => again!.Poll(_ => { }), "Inventar kommt an");
                Assert.Equal(3, again!.Inventory.Selected, "beim Beitritt gilt das zuletzt gewählte Feld");
            }
        }
        finally
        {
            TryDelete(dir);
        }
    }

    [Test]
    public static void ChangesSurviveRestart()
    {
        string dir = TempWorld();
        try
        {
            BlockPos below;
            Vec3d moved;
            using (var server = StartServer(dir))
            using (var a = Join(server, "Anna"))
            {
                var feet = a.StartPosition.ToBlockPos();
                below = feet.Offset(0, -1, 0);
                Assert.Eventually(() => a.World.HasChunk(below.Chunk), () => a.Poll(_ => { }), "Chunk kommt an");
                a.RequestBreak(below);
                Assert.Eventually(() => a.World.GetBlock(below) == BlockIds.Air, () => a.Poll(_ => { }), "Block abgebaut");
                a.SendMove(a.StartPosition - new Vec3d(0, 1, 0), 0, 0);
                Assert.Eventually(() => !a.Inventory[0].IsEmpty, () => a.Poll(_ => { }), "aufgesammelt");
                moved = a.StartPosition + new Vec3d(2, 0, 0);
                a.SendMove(moved, 1, 0);
                Thread.Sleep(200);
            }

            Assert.True(WorldStorage.Exists(dir), "Spielstand liegt auf der Platte");
            using (var server = StartServer(dir, seed: 1))
            using (var a = Join(server, "Anna"))
            {
                Assert.Equal(4711L, server.Info.Seed, "Startzahl kommt aus dem Spielstand");
                Assert.Equal(moved, a.StartPosition, "Spieler startet dort, wo er war");
                Assert.Eventually(() => a.World.HasChunk(below.Chunk), () => a.Poll(_ => { }), "Chunk kommt an");
                Assert.Equal(BlockIds.Air, a.World.GetBlock(below), "abgebauter Block bleibt weg");
                Assert.True(!a.Inventory[0].IsEmpty, "Inventar wurde gespeichert");
            }
        }
        finally
        {
            TryDelete(dir);
        }
    }

    [Test]
    public static void PlayerCannotPlaceBlockInsideHimself()
    {
        string dir = TempWorld();
        try
        {
            using var server = StartServer(dir);
            using var a = Join(server, "Anna");
            var feet = a.StartPosition.ToBlockPos();
            var below = feet.Offset(0, -1, 0);
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.World.HasChunk(below.Chunk), () => a.Poll(_ => { }), "Chunks");

            a.RequestBreak(below);
            a.SendMove(a.StartPosition - new Vec3d(0, 1, 0), 0, 0);
            Assert.Eventually(() => !a.Inventory[0].IsEmpty, () => a.Poll(_ => { }), "Block im Inventar");
            a.SendMove(a.StartPosition, 0, 0);
            Thread.Sleep(100);
            a.RequestPlace(feet); // dort steht Anna
            Thread.Sleep(300);
            a.Poll(_ => { });
            Assert.True(!BlockRegistry.IsSolid(a.World.GetBlock(feet)), "kein Block im eigenen Körper");
            Assert.True(PlayerBody.Intersects(a.StartPosition, feet), "Testannahme: Anna steht im Block über dem Boden");
        }
        finally
        {
            TryDelete(dir);
        }
    }

    [Test]
    public static void ChatAndCommands()
    {
        string dir = TempWorld();
        try
        {
            using var server = StartServer(dir, admins: ["Anna"]);
            using var a = Join(server, "Anna");
            using var b = Join(server, "Bernd");
            var eventsA = new List<ClientEvent>();
            var eventsB = new List<ClientEvent>();
            void Pump() { a.Poll(eventsA.Add); b.Poll(eventsB.Add); }

            Assert.True(a.IsAdmin && !b.IsAdmin, "nur Anna hat Rechte");
            Assert.True(a.Calendar.Month == 4 && System.Math.Abs(a.Calendar.HourOfDay - 8) < 0.1, $"neue Welt beginnt am 1. Mai um 8 Uhr, ist {a.Calendar.ClockText}");

            b.SendChat("Hallo Anna");
            Assert.Eventually(() => eventsA.Any(e => e is ClientEvent.Chat { Kind: ChatKind.Player } c && c.Text == "<Bernd> Hallo Anna"), Pump, "Anna liest Bernds Nachricht");

            b.SendChat("/zeit 23");
            Assert.Eventually(() => eventsB.Any(e => e is ClientEvent.Chat { Kind: ChatKind.Reply } c && c.Text.Contains("Rechte")), Pump, "Bernd darf die Zeit nicht stellen");

            a.SendChat("/zeit nacht");
            Assert.Eventually(() => System.Math.Abs(b.Calendar.HourOfDay - 23) < 0.05, Pump, "Bernds Uhr springt auf 23 Uhr");
            Assert.True(b.Calendar.Daylight < 0.2, $"nachts ist es dunkel ({b.Calendar.Daylight:0.00})");

            a.SendChat("/gib fackel 5");
            Assert.Eventually(() => a.Inventory[0].Id == BlockIds.Torch && a.Inventory[0].Count == 5, Pump, "Anna bekommt fünf Fackeln");

            // Fackel nur auf festem Grund: unter Annas Füßen ist Boden, daneben in der Luft nicht.
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.World.HasChunk(feet.Offset(0, -1, 0).Chunk), Pump, "Chunks am Startpunkt");
            // die nächste freie Stelle neben ihr: auf dem Nachbarblock kann etwas wachsen
            var spot = (from dz in Enumerable.Range(-3, 7) from dx in Enumerable.Range(-3, 7) from dy in Enumerable.Range(-2, 5)
                where (dx, dz) != (0, 0)
                orderby dx * dx + dy * dy + dz * dz
                select feet.Offset(dx, dy, dz)).First(p => a.World.IsLoaded(p.X, p.Y, p.Z) && a.World.IsLoaded(p.X, p.Y - 1, p.Z)
                    && a.World.GetBlock(p) == BlockIds.Air && BlockRegistry.IsOpaque(a.World.GetBlock(p.Offset(0, -1, 0))));
            a.RequestPlace(spot);
            Assert.Eventually(() => b.World.GetBlock(spot) == BlockIds.Torch, Pump, "Fackel steht auf dem Boden");
            a.RequestBreak(spot.Offset(0, -1, 0));
            Assert.Eventually(() => b.World.GetBlock(spot) == BlockIds.Air, Pump, "Fackel fällt mit dem Boden darunter weg");

            Assert.True(server.RunCommand("zeit 12").Contains("12:00"), "Befehl von der Konsole");
        }
        finally
        {
            TryDelete(dir);
        }
    }

    private static void TryDelete(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }
}
