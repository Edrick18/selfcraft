using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Boote am laufenden Server: Anna und auf Wunsch Bernd an einem gebauten See, 17 breit und 41 lang, ringsum Stein.</summary>
public static class BoatServerTests
{
    internal sealed class Game : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public GameClient A;
        public GameClient? B;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> EventsA = [], EventsB = [];
        public HelmWish WishA, WishB;
        private readonly bool _keep;
        private long _tick;

        public Game(bool second = false, string? dir = null, bool keep = false, BlockPos? feet = null)
        {
            (Dir, _keep) = (dir ?? MechanicsTests.TempDir(), keep);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            A = Join("Anna");
            if (second) B = Join("Bernd");
            Feet = feet ?? A.StartPosition.ToBlockPos();
            _tick = Server.TickForTest;
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (dir is not null) return;
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -10; x <= 10; x++)
            for (int z = -45; z <= 3; z++)
            for (int y = -5; y <= 5; y++)
                blocks.Add((Feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : IsLake(x, z) && y > -5 ? BlockIds.Water : BlockIds.Stone));
            Server.SetBlocks([.. blocks]);
            Server.AirTemperatureForTest = 15;
            Until(() => A.World.GetBlock(Feet.Offset(8, -1, -43)) == BlockIds.Water && A.World.GetBlock(Feet.Offset(10, 5, 3)) == BlockIds.Air, "der See steht");
        }

        private static bool IsLake(int x, int z) => x is >= -8 and <= 8 && z is <= -3 and >= -43;

        public GameClient Join(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10));

        /// <summary>Höhe der Wasserfläche und eine Stelle auf ihr.</summary>
        public double Surface => Feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        public Vec3d On(double x, double z) => new(Feet.X + 0.5 + x, Surface, Feet.Z + 0.5 + z);

        /// <summary>Nachrichten holen und fahren; die Zeit der Spiele läuft mit den Takten des Servers.</summary>
        public void Pump()
        {
            long now = Server.TickForTest;
            double dt = System.Math.Clamp((now - _tick) / (double)GameServer.TicksPerSecond, 0, 1);
            _tick = now;
            A.Poll(EventsA.Add);
            B?.Poll(EventsB.Add);
            A.Drive(WishA, dt);
            A.GlideBoats(dt);
            B?.Drive(WishB, dt);
            B?.GlideBoats(dt);
        }

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, Pump, what, ms);

        public void Ticks(int count, Action? look = null)
        {
            long end = Server.TickForTest + count;
            Until(() => { look?.Invoke(); return Server.TickForTest >= end; }, $"{count} Takte", 60000);
        }

        public void Hold(ItemStack stack, int slot = 0)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Until(() => Assert.Placed(A.Inventory[slot], stack), "im Feld");
            A.SelectSlot(slot);
        }

        /// <summary>Anna stellt sich ans Ufer (Mitte des Südufers) und schaut nach Norden aufs Wasser.</summary>
        public void Stand(double x = 0, double z = -1.6, GameClient? who = null)
        {
            var at = new Vec3d(Feet.X + 0.5 + x, Feet.Y, Feet.Z + 0.5 + z);
            (who ?? A).SendMove(at, 0, 0);
            string name = who is null || who == A ? "Anna" : "Bernd";
            Until(() => (Server.PositionForTest(name)!.Value - at).Length < 0.01, "steht am Ufer");
        }

        public BoatInfo Boat() => Server.BoatsForTest().Single();

        public int Spawn(BoatKind kind, double x = 0, double z = -6, double yaw = 0)
        {
            int id = Server.SpawnBoatForTest(kind, On(x, z), yaw);
            Until(() => A.Boats.ContainsKey(id) && A.Boats[id].Finished && (B is null || B.Boats.ContainsKey(id)), "das Boot ist bekannt");
            return id;
        }

        /// <summary>Anna ans Boot stellen und einsteigen lassen.</summary>
        public BoatView Board(int id, GameClient? who = null)
        {
            var client = who ?? A;
            client.UseEntity(id);
            Until(() => client.Aboard?.Boat.Id == id, "sitzt im Boot");
            return client.Aboard!.Value.Boat;
        }

        public bool Heard(string text) => EventsA.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains(text));

        public int Count(ushort item) => Enumerable.Range(0, A.Inventory.Size).Sum(i => A.Inventory[i].Id == item ? A.Inventory[i].Count : 0);

        public void Dispose()
        {
            A.Dispose();
            B?.Dispose();
            Server.Dispose();
            if (_keep) return;
            try { Directory.Delete(Dir, true); } catch (IOException) { }
        }
    }

    // ---------------- Setzen ----------------

    [Test]
    public static void ARaftIsSetOnFreeWaterAndPickedUpAgain()
    {
        using var g = new Game();
        g.Stand();
        g.Hold(new ItemStack(ItemIds.Raft, 1));
        // Pfütze aus einem Block hinter dem Spieler: kein Platz
        var puddle = g.Feet.Offset(2, -1, 0);
        g.Server.SetBlocks((puddle, BlockIds.Water));
        g.Until(() => g.A.World.GetBlock(puddle) == BlockIds.Water, "Pfütze");
        g.A.UseBlock(puddle);
        g.Until(() => g.Heard("Floß: hier ist kein Platz."), "kurze Absage");
        Assert.True(g.Server.BoatsForTest().Length == 0 && g.A.Inventory[0].Id == ItemIds.Raft, "das Floß bleibt in der Hand");
        // an Land geschieht nichts
        g.A.UseBlock(g.Feet.Offset(1, -1, 0));
        g.Ticks(5);
        Assert.Equal(0, g.Server.BoatsForTest().Length, "nicht auf Stein");

        g.A.UseBlock(g.Feet.Offset(0, -1, -3));
        g.Until(() => g.Server.BoatsForTest().Length == 1 && g.A.Inventory[0].IsEmpty, "das Floß schwimmt");
        var raft = g.Boat();
        var def = Boats.Get(BoatKind.Raft);
        Assert.True(raft.Kind == BoatKind.Raft && System.Math.Abs(raft.Position.Y - (g.Surface - def.Draft)) < 0.05, $"es liegt richtig im Wasser ({raft.Position})");
        Assert.True(!new BoatBody(def).Collides(g.A.World, raft.Position, raft.Yaw), "und nicht im Ufer");
        // ein zweites passt nicht hinein
        g.Hold(new ItemStack(ItemIds.Raft, 1));
        g.A.UseBlock(raft.Position.ToBlockPos());
        g.Until(() => g.Server.BoatsForTest().Length == 1 || g.Server.BoatsForTest().Length == 2, "Antwort");
        g.Ticks(5);
        var all = g.Server.BoatsForTest();
        Assert.True(all.Length == 1 || (all[0].Position - all[1].Position).Length > 1.8, "zwei Flöße stecken nicht ineinander");
        foreach (var b in all.Skip(1)) g.Server.RemoveBoatForTest(b.Id);
        g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        g.Until(() => g.A.Boats.Count == 1, "nur noch eines");
        g.A.Attack(raft.Id);
        g.Until(() => g.Server.BoatsForTest().Length == 0 && g.Count(ItemIds.Raft) == 1 && g.A.Boats.Count == 0, "Linksklick hebt es auf");
    }

    // ---------------- Bauen und Zerlegen ----------------

    [Test]
    public static void ARowboatIsBuiltStepByStepAndSawedApartAgain()
    {
        using var g = new Game();
        g.Stand();
        g.Hold(new ItemStack(ItemIds.RowBoatKeel, 1));
        g.A.UseBlock(g.Feet.Offset(0, -1, -4));
        g.Until(() => g.A.Boats.Count == 1, "der Kiel schwimmt");
        int id = g.Boat().Id;
        g.A.UseEntity(id);
        g.Ticks(4);
        Assert.True(g.A.Aboard is null, "in einen Kiel steigt niemand ein");

        ushort oak = ItemIds.Board0, birch = Boards.OfPlanks(BlockIds.BirchPlanks);
        int planks = Boats.Get(BoatKind.RowBoat).Steps[1].Count;
        g.Hold(new ItemStack(birch, 5)); // noch nicht an der Reihe
        g.A.UseEntity(id);
        g.Ticks(4);
        Assert.True(g.A.Inventory[0].Count == 5 && g.Boat() is { Step: 0, Added: 0 }, "Planken kommen erst nach den Spanten");

        g.Hold(new ItemStack(ItemIds.Stick, 20));
        g.A.UseEntity(id);
        g.Until(() => g.A.Inventory[0].Count == 8 && g.A.Boats[id].Step == 1, "zwölf Stöcke für die Spanten, der Rest bleibt");
        g.Hold(new ItemStack(birch, 5));
        g.A.UseEntity(id);
        g.Until(() => g.A.Inventory[0].IsEmpty && g.A.Boats[id] is { Step: 1, Added: 5 }, "fünf Planken sind dran");
        g.Hold(new ItemStack(oak, 60));
        g.A.UseEntity(id);
        g.Until(() => g.A.Inventory[0].Count == 60 - (planks - 5) && g.A.Boats[id] is { Step: 2, Added: 0 }, "nur so viele, wie noch fehlen, Holzart egal");
        g.Hold(new ItemStack(ItemIds.Tallow, 2));
        g.A.UseEntity(id);
        g.Until(() => g.A.Boats[id].Step == 3, "abgedichtet");
        Assert.True(!g.A.Boats[id].Finished, "ohne Riemen nicht fertig");
        g.A.UseEntity(id);
        g.Ticks(4);
        Assert.True(g.A.Aboard is null, "und nicht zu fahren");
        g.Hold(new ItemStack(ItemIds.Paddle, 2));
        g.A.UseEntity(id);
        g.Until(() => g.A.Boats[id].Finished, "fertig");
        g.Board(id);
        Assert.True(g.A.Aboard!.Value.Seat == 0, "und Anna sitzt am Steuer");
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");

        // ohne Säge bleibt es ganz
        g.Server.ClearInventoryForTest("Anna");
        g.Hold(new ItemStack(ItemIds.StoneAxe, 1));
        g.A.Attack(id);
        g.Ticks(20);
        Assert.Equal(1, g.Server.BoatsForTest().Length, "mit der Axt geschieht nichts");
        g.Hold(new ItemStack(ItemIds.CrankSaw, 1));
        g.A.Attack(id);
        g.Until(() => g.Server.BoatsForTest().Length == 0, "zersägt");
        g.Until(() => g.Count(ItemIds.RowBoatKeel) == 1 && g.Count(ItemIds.Stick) == 12 && g.Count(birch) == 5 && g.Count(oak) == planks - 5 && g.Count(ItemIds.Tallow) == 2
            && g.Count(ItemIds.Paddle) == 2, "alles kommt zurück, auch die richtigen Holzarten");
    }

    /// <summary>Mit Talg, der beim Abdichten in fast jedes Boot kommt: Er ist gestempelt, ehe der Spieler ihn zu sehen bekommt (<see cref="Assert.Placed"/>).</summary>
    [Test]
    public static void ATallowStackStampedBeforeItArrivesStillCountsAsPlaced()
    {
        using var g = new Game();
        var tallow = new ItemStack(ItemIds.Tallow, 3);
        g.Server.SetSlotForTest("Anna", 0, tallow);
        long until = g.Server.TickForTest + 45;
        for (int i = 0; i < 2000 && g.Server.TickForTest < until; i++) Thread.Sleep(10); // ohne Abholen: Beide Nachrichten warten
        Assert.True(g.Server.TickForTest >= until, "45 Takte sind um");
        g.Until(() => Assert.Placed(g.A.Inventory[0], tallow), "im Feld");
        var seen = g.A.Inventory[0];
        Assert.True(seen != tallow && Farming.IsStamped(seen), "der strenge Vergleich hätte hier vergeblich gewartet");
        Assert.True(!Assert.Placed(seen with { Count = 2 }, tallow) && !Assert.Placed(seen with { Id = ItemIds.Beeswax }, tallow) && !Assert.Placed(ItemStack.Empty, tallow), "andere Menge, anderer Gegenstand, leer");
        Assert.True(!Assert.Placed(seen with { Data = seen.Data + 1 }, seen), "wer eine Frist vorgibt, bekommt genau sie");
        var axe = new ItemStack(ItemIds.FlintAxe, 1);
        Assert.True(Assert.Placed(axe, axe) && !Assert.Placed(axe with { Data = 5 }, axe), "alles andere so streng wie bisher");
    }

    [Test]
    public static void EveryBoatOfTheTableIsBuiltBoardedAndDriven()
    {
        using var g = new Game();
        foreach (var def in Boats.All)
        {
            g.Stand();
            g.Server.ClearInventoryForTest("Anna");
            g.Hold(new ItemStack(def.Item, 1));
            g.A.UseBlock(g.Feet.Offset(0, -1, -4));
            g.Until(() => g.A.Boats.Count == 1 && g.A.Inventory[0].IsEmpty, $"{def.Name}: schwimmt");
            int id = g.Boat().Id;
            for (int step = 0; step < def.Steps.Length; step++)
            {
                var want = def.Steps[step];
                for (int left = want.Count; left > 0;)
                {
                    int n = System.Math.Min(left, ItemRegistry.MaxStack(want.Item));
                    g.Hold(new ItemStack(want.Item, n));
                    g.A.UseEntity(id);
                    g.Until(() => g.A.Inventory[0].IsEmpty, $"{def.Name}, {want.Name}: angebracht");
                    left -= n;
                }
                g.Until(() => g.A.Boats[id].Step == step + 1, $"{def.Name}: {want.Name} fertig");
            }
            if (def.Drive == BoatDrive.Paddle) g.Hold(new ItemStack(ItemIds.Paddle, 1));
            g.Server.SetBoatFuelForTest(id, 1, steam: 1); // frisch gebaut ist der Vorrat leer (BoatEngineTests)
            var boat = g.Board(id);
            if (def.Drive == BoatDrive.Sail) Assert.True((boat.Flags & BoatFlags.Sail) == 0, $"{def.Name}: das Segel ist gerefft");
            // vom Ufer aus liegt es oft quer vor einem und hat bis zur Seite nur ein paar Blöcke: Also zählt das höchste Tempo unterwegs
            var from = g.Boat().Position;
            double most = 0;
            g.WishA = new HelmWish(1, 0);
            g.Ticks(100, () => most = System.Math.Max(most, g.Boat().Speed));
            g.WishA = default;
            var now = g.Boat();
            Assert.True(most > def.Speed * (def.Drive == BoatDrive.Sail ? 0.1 : 0.35), $"{def.Name}: fährt (höchstens {most:0.0} von {def.Speed})");
            Assert.True((now.Position - from).Length > 1.5, $"{def.Name}: kommt voran ({(now.Position - from).Length:0.0} Blöcke)");
            Assert.True((now.Position - boat.Position).Length < 1.5, $"{def.Name}: Server und Fahrer sind sich einig");
            var seat = Boats.SeatAt(def, 0, now.Position, now.Yaw);
            Assert.True((g.Server.PositionForTest("Anna")!.Value - seat).Length < 1.5, $"{def.Name}: Anna sitzt auf ihrem Platz");
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, $"{def.Name}: ausgestiegen");
            g.Server.RemoveBoatForTest(id);
            g.Until(() => g.A.Boats.Count == 0, $"{def.Name}: weg");
        }
    }

    // ---------------- Fahren ----------------

    [Test]
    public static void OarsFollowTheTableAndHardRowingCostsMore()
    {
        using var g = new Game();
        g.Stand();
        var boat = g.Board(g.Spawn(BoatKind.RowBoat, yaw: 0));
        g.Ticks(20);
        Assert.Equal(0.0, g.Boat().Effort, "sitzen strengt nicht an");
        g.WishA = new HelmWish(1, 0);
        g.Ticks(70);
        double z = g.Boat().Position.Z;
        g.Ticks(50);
        double normal = (z - g.Boat().Position.Z) / 2.5;
        Assert.True(normal > boat.Def.Speed * 0.8 && normal < boat.Def.Speed * 1.15, $"Reisetempo {normal:0.0}");
        double calm = g.Boat().Effort;
        Assert.True(calm is > 0.75 and < 1.1, $"ruhige Züge ({calm:0.00})");
        g.WishA = new HelmWish(-1, 0);
        g.Ticks(60);
        g.WishA = new HelmWish(1, 0, Hard: true);
        g.Ticks(40);
        Assert.True(g.Boat().Effort > calm + 0.08, $"kräftige Züge ({g.Boat().Effort:0.00})");
        g.WishA = default;
        g.Ticks(40);
        Assert.True(g.Boat().Effort < 0.2, "losgelassen: keine Mühe mehr");
    }

    [Test]
    public static void RowingMakesHungryAndSittingDoesNot()
    {
        using var g = new Game();
        g.Stand();
        g.Board(g.Spawn(BoatKind.RowBoat));
        double Used(HelmWish wish)
        {
            g.WishA = wish;
            g.Ticks(40); // die Anstrengung ist geglättet
            float before = g.Server.SatietyForTest("Anna");
            g.Ticks(200);
            return before - g.Server.SatietyForTest("Anna");
        }
        // auf der Stelle drehen: gerudert wird, ohne ans Ufer zu kommen
        double sit = Used(default), row = Used(new HelmWish(0, 1)), hard = Used(new HelmWish(0, 1, Hard: true));
        Assert.True(row > sit * 1.07 && hard > row * 1.2, $"satt weniger: sitzen {sit:0.000}, rudern {row:0.000}, kräftig {hard:0.000}");
    }

    [Test]
    public static void ARaftNeedsAPaddle()
    {
        using var g = new Game();
        g.Stand();
        var boat = g.Board(g.Spawn(BoatKind.Raft));
        var from = g.Boat().Position;
        g.WishA = new HelmWish(1, 0);
        g.Ticks(40);
        Assert.True((g.Boat().Position - from).Length < 0.05, "ohne Paddel treibt es nur");
        // wer es trotzdem meldet, wird zurückgesetzt
        g.A.Report(new BoatMoveMsg(boat.Id, from + new Vec3d(0, 0, -0.5), 0, 2.5f, 0, 0, 0, 0));
        g.Ticks(4);
        Assert.True((g.Boat().Position - from).Length < 0.05, "auch gemogelt nicht");
        g.Hold(new ItemStack(ItemIds.Paddle, 1));
        g.Ticks(60);
        Assert.True((g.Boat().Position - from).Length > 4, "mit Paddel fährt es");
        // in der Nebenhand geht es auch
        g.A.SwapHands();
        g.Until(() => g.A.OffHand.Id == ItemIds.Paddle && g.A.Inventory[0].IsEmpty, "Paddel in der Nebenhand");
        g.WishA = default;
        g.Until(() => System.Math.Abs(g.Boat().Speed) < 0.1, "ausgeglitten");
        g.WishA = new HelmWish(-1, 0);
        from = g.Boat().Position;
        g.Ticks(80);
        Assert.True((g.Boat().Position - from).Length > 1.5, "auch mit der Nebenhand");
    }

    [Test]
    public static void TheServerBelievesOnlyWhatABoatCanDo()
    {
        using var g = new Game(second: true);
        g.Stand();
        int id = g.Spawn(BoatKind.RowBoat);
        var home = g.Boat().Position;
        BoatMoveMsg At(Vec3d p, float speed = 0) => new(id, p, 0, speed, 0, 0, 0, 0);
        void Refused(GameClient who, BoatMoveMsg m, string what)
        {
            var before = g.Boat().Position;
            who.Report(m);
            g.Ticks(4);
            Assert.True((g.Boat().Position - before).Length < 0.3, $"{what}: bleibt, wo es war");
        }
        Refused(g.A, At(home + new Vec3d(0, 0, -1)), "wer gar nicht darin sitzt");
        var boat = g.Board(id);
        Assert.True(g.A.Aboard is { Seat: 0 }, "Anna fährt");
        Refused(g.B!, At(home + new Vec3d(0, 0, -1)), "Bernd am Ufer");
        Refused(g.A, At(home + new Vec3d(0, 0, -30)), "dreißig Blöcke auf einmal");
        g.Until(() => (boat.Position - home).Length < 0.05, "Annas Spiel ist zurückgesetzt");
        Refused(g.A, At(home + new Vec3d(0, 6, 0)), "in der Luft");
        Refused(g.A, At(home + new Vec3d(0, 0, 4)), "im Ufer");
        Refused(g.A, At(home + new Vec3d(0, 0, -1), 60), "mit Tempo 60");
        // auf Dauer schneller als erlaubt: wer jeden Takt einen halben Block meldet (zehn je Sekunde), kommt nicht so weit
        var p = home;
        for (int i = 0; i < 60; i++)
        {
            p += new Vec3d(0, 0, -0.5);
            g.A.Report(At(p, 5));
            g.Ticks(1);
        }
        double most = BoatHelm.TopSpeed(boat.Def) * BoatHelm.Slack * 4.6;
        Assert.True(home.Z - g.Boat().Position.Z < most, $"in drei Sekunden {home.Z - g.Boat().Position.Z:0.0} Blöcke, höchstens {most:0.0}");
        // danach fährt es ehrlich weiter
        g.Ticks(40);
        g.WishA = new HelmWish(0, 1);
        double yaw = g.Boat().Yaw;
        g.Ticks(40);
        Assert.True(System.Math.Abs(g.Boat().Yaw - yaw) > 0.5, $"ehrliche Meldungen gelten wieder (von {yaw:0.00} nach {g.Boat().Yaw:0.00})");
        // eine Stelle, die keine ist: Die Verbindung wird getrennt wie bei jeder kaputten Nachricht, das Boot bleibt heil
        g.WishA = default;
        g.A.Report(At(new Vec3d(double.NaN, home.Y, home.Z)));
        g.Until(() => g.Boat().Riders[0] == 0, "der Platz ist frei");
        Assert.True(double.IsFinite(g.Boat().Position.Length), "das Boot liegt noch an einer wirklichen Stelle");
    }

    [Test]
    public static void TwoPlayersShareABoatAndTheWatcherSeesItGlide()
    {
        using var g = new Game(second: true);
        g.Stand();
        g.Stand(1, who: g.B);
        int id = g.Spawn(BoatKind.RowBoat);
        var mine = g.Board(id);
        g.B!.UseEntity(id);
        g.Until(() => g.B.Aboard is { Seat: 1 }, "Bernd sitzt dahinter");
        var his = g.B.Aboard!.Value.Boat;
        g.WishA = new HelmWish(1, 0);
        g.WishB = new HelmWish(-1, 1); // ein Fahrgast steuert nicht
        g.Ticks(60);
        // Bernds Boot gleitet: Tempo von Bild zu Bild ohne Sprünge, dicht am wirklichen
        double far = 0;
        g.Ticks(60, () => far = System.Math.Max(far, (his.Position - mine.Position).Length));
        Assert.True(far < 1.2, $"beide sehen dasselbe Boot am selben Ort (höchstens {far:0.00} auseinander)");
        var boat = g.Boat();
        Assert.True((g.Server.PositionForTest("Bernd")!.Value - Boats.SeatAt(mine.Def, 1, boat.Position, boat.Yaw)).Length < 1.2, "Bernd fährt mit");
        Assert.True(g.EventsA.OfType<ClientEvent.PlayerMoved>().Any(e => e.Id == g.B.PlayerId), "Anna erfährt, wo er ist");
        Assert.True(his.Stroke > 0 || his.Speed > 3, "Bernd sieht die Ruderzüge");
        // Anna geht: Bernd bleibt sitzen, das Boot treibt aus; dann nimmt er das Steuer
        g.WishA = g.WishB = default;
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null && g.Boat().Riders is [0, _], "Anna ist ausgestiegen");
        g.Until(() => System.Math.Abs(g.Boat().Speed) < 0.1, "es treibt aus");
        g.B.BoatAction(BoatAct.NextSeat);
        g.Until(() => g.B.Aboard is { Seat: 0 }, "Bernd rückt vor");
        double yaw = g.Boat().Yaw;
        g.WishB = new HelmWish(0, 1);
        g.Ticks(40);
        Assert.True(g.Boat().Yaw < yaw - 0.4, "und fährt");
    }

    /// <summary>Meldungen kommen im Netz ungleichmäßig an; das Bild muss trotzdem ruhig gleiten.</summary>
    [Test]
    public static void ForeignBoatsGlideWithoutJitter()
    {
        var rng = new Random(7);
        var view = new BoatView(1, BoatKind.SailBoat, default, 0);
        const double speed = 7, frame = 1 / 60.0;
        double now = 0, next = 0.05, slowest = 99, fastest = 0, yaw = 0, turnMin = 99, turnMax = -99;
        var waiting = new Queue<(double At, BoatMoveMsg Msg)>();
        double x = 0, z = 0;
        for (int i = 0; i < 1200; i++)
        {
            now += frame;
            const double spin = 0.3;
            yaw += spin * frame;
            x -= System.Math.Sin(yaw) * speed * frame;
            z -= System.Math.Cos(yaw) * speed * frame;
            if (now >= next)
            {
                next += 0.05;
                waiting.Enqueue((now + rng.NextDouble() * 0.045, new BoatMoveMsg(1, new Vec3d(x, 0, z), (float)yaw, (float)speed, 0, (float)spin, 0, 0)));
            }
            while (waiting.Count > 0 && waiting.Peek().At <= now) view.Hear(waiting.Dequeue().Msg);
            var (at, was) = (view.Position, view.Yaw);
            view.Glide(frame);
            if (i < 200) continue;
            double v = (view.Position - at).Length / frame, w = (view.Yaw - was) / frame;
            (slowest, fastest) = (System.Math.Min(slowest, v), System.Math.Max(fastest, v));
            (turnMin, turnMax) = (System.Math.Min(turnMin, w), System.Math.Max(turnMax, w));
        }
        Assert.True((view.Position - new Vec3d(x, 0, z)).Length < 1, $"bleibt am Boot ({(view.Position - new Vec3d(x, 0, z)).Length:0.00})");
        Assert.True(slowest > speed * 0.8 && fastest < speed * 1.2, $"Tempo zwischen {slowest:0.0} und {fastest:0.0} statt {speed}");
        Assert.True(turnMin > 0.2 && turnMax < 0.4, $"dreht gleichmäßig ({turnMin:0.00} bis {turnMax:0.00} statt 0,30)");
    }

    // ---------------- Aussteigen, Tod, Teleport, Boot weg ----------------

    [Test]
    public static void LeavingPutsYouAshoreOrBesideTheBoat()
    {
        using var g = new Game();
        g.Stand();
        int near = g.Spawn(BoatKind.RowBoat, 0, -5);
        g.Board(near);
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");
        var at = g.Server.PositionForTest("Anna")!.Value;
        Assert.True(System.Math.Abs(at.Y - g.Feet.Y) < 0.01 && PlayerBody.Collides(g.A.World, at with { Y = at.Y - 0.1 }) && !PlayerBody.Collides(g.A.World, at), $"steht am Ufer ({at - new Vec3d(g.Feet.X, g.Feet.Y, g.Feet.Z)})");
        g.Until(() => g.EventsA.OfType<ClientEvent.Teleported>().Any(), "die neue Stelle kommt an"); // eine eigene Nachricht, manchmal einen Takt nach dem Aussteigen
        Assert.True(g.EventsA.OfType<ClientEvent.Teleported>().Last().Position == at, "ihr Spiel weiß es");
        g.Server.RemoveBoatForTest(near);

        int far = g.Spawn(BoatKind.SailBoat, 0, -22);
        g.A.SendMove(g.On(1.8, -22) with { Y = g.Surface - 1 }, 0, 0); // schwimmt neben dem Boot
        g.Board(far);
        float health = g.A.Stats?.Health ?? 0;
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "mitten im See ausgestiegen");
        at = g.Server.PositionForTest("Anna")!.Value;
        var local = Boats.ToBoat(g.Boat().Position, g.Boat().Yaw, at);
        Assert.True(System.Math.Abs(local.X) is > 1 and < 2 && !PlayerBody.Collides(g.A.World, at), $"schwimmt neben dem Boot ({local})");
        Assert.True(at.Y + PlayerBody.EyeHeight > g.Surface, "mit dem Kopf über Wasser");
        g.Ticks(20);
        Assert.True((g.A.Stats?.Health ?? 0) >= health, "ohne sich wehzutun");
    }

    [Test]
    public static void DeathTeleportAndALostBoatFreeTheSeat()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.RowBoat, 0, -5);
        g.Board(id);
        g.A.SendChat($"/tp {g.Feet.X + 3} {g.Feet.Y} {g.Feet.Z}");
        g.Until(() => g.A.Aboard is null && g.Boat().Riders[0] == 0, "Teleport: der Platz ist frei");
        g.Ticks(5);
        Assert.True((g.Server.PositionForTest("Anna")!.Value - new Vec3d(g.Feet.X + 3, g.Feet.Y, g.Feet.Z)).Length < 0.1, "und Anna am Ziel");

        g.Stand();
        g.Board(id);
        g.Server.RemoveBoatForTest(id);
        g.Until(() => g.A.Aboard is null && g.A.Boats.Count == 0, "Boot weg: sie sitzt nicht mehr");
        Assert.True(System.Math.Abs(g.Server.PositionForTest("Anna")!.Value.Y - g.Feet.Y) < 0.01, "sondern steht am Ufer");

        id = g.Spawn(BoatKind.RowBoat);
        g.Stand();
        g.Board(id);
        g.Server.HurtPlayerForTest("Anna", 1000);
        g.Until(() => g.A.IsDead && g.A.Aboard is null && g.Boat().Riders[0] == 0, "tot: der Platz ist frei");
        g.A.Respawn();
        g.Until(() => !g.A.IsDead, "lebt wieder");
        g.Ticks(5);
        Assert.True(g.A.Aboard is null, "an Land");
    }

    [Test]
    public static void WhoSitsInABoatCannotWalkAwayByMessage()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.RowBoat);
        var boat = g.Board(id);
        g.A.SendMove(new Vec3d(g.Feet.X, g.Feet.Y, g.Feet.Z), 1.2f, 0.3f);
        g.Ticks(4);
        Assert.True((g.Server.PositionForTest("Anna")!.Value - boat.SeatAt(0)).Length < 0.2, "der Platz bestimmt, wo sie ist");
    }

    // ---------------- Laderaum ----------------

    [Test]
    public static void TheHoldKeepsCargoAndTheBoatWhole()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.Barge, 0, -6);
        g.Hold(new ItemStack(ItemIds.Flint, 10));
        g.A.UseEntity(id, shift: true);
        g.Until(() => g.A.Container is { Kind: ContainerKind.BoatHold }, "Laderaum offen");
        Assert.True(g.A.Container!.Slots.Length == 36 && g.A.Container.Label == "Lastkahn", "36 Felder im Lastkahn");
        Assert.True(g.A.Aboard is null, "mit Umschalt steigt man nicht ein");
        g.A.ClickSlot(SlotArea.Inventory, 0, 2);
        g.Until(() => g.A.Container?.Slots.Any(s => s is { Id: ItemIds.Flint, Count: 10 }) == true, "Ladung drin");
        g.A.CloseInventory();
        g.Hold(new ItemStack(ItemIds.CrankSaw, 1));
        g.A.Attack(id);
        g.Until(() => g.Heard("Der Laderaum ist nicht leer."), "beladen wird nicht zersägt");
        Assert.Equal(1, g.Server.BoatsForTest().Length, "das Boot ist noch da");
        // im Sitzen mit der Taste
        g.Board(id);
        g.A.BoatAction(BoatAct.Hold);
        g.Until(() => g.A.Container is { Kind: ContainerKind.BoatHold }, "auch im Sitzen");
        g.A.CloseInventory();
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");
        // das Ruderboot hat keinen
        int row = g.Spawn(BoatKind.RowBoat, 4, -6);
        g.Stand(4);
        g.A.UseEntity(row, shift: true);
        g.Ticks(5);
        Assert.True(g.A.Container is null && g.A.Aboard is null, "ohne Laderaum geschieht nichts");
    }

    // ---------------- Ruhe und Wasser ----------------

    [Test]
    public static void EmptyBoatsRestUntilTheWaterChanges()
    {
        using var g = new Game();
        g.Stand();
        g.Spawn(BoatKind.RowBoat, 0, -10);
        g.Until(() => g.Boat().Resting, "nach kurzer Zeit ruht es");
        double y = g.Boat().Position.Y;
        // das Wasser läuft ab: darunter ist jetzt Luft bis zum Grund
        g.Server.SetBlocks([.. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(-43, 41) from dy in new[] { -4, -3, -2, -1 } select (g.Feet.Offset(x, dy, z), BlockIds.Air)]);
        g.Until(() => g.Boat().Position.Y < y - 2.5, "ohne Wasser liegt es auf Grund");
        Assert.True(!new BoatBody(Boats.Get(BoatKind.RowBoat)).Collides(g.A.World, g.Boat().Position with { Y = g.Boat().Position.Y + 0.02 }, g.Boat().Yaw), "und nicht im Boden");
        g.Until(() => g.Boat().Resting, "und ruht dort");
    }

    [Test]
    public static void IceStopsABoat()
    {
        var w = new IceSheet(); // dass um ein Boot nichts zufriert, prüft SeasonIceTests
        var def = Boats.Get(BoatKind.RowBoat);
        var hull = new BoatBody(def) { Position = new Vec3d(0.5, 10.88 - def.Draft, 0.5) };
        for (int i = 0; i < 60 * 12; i++) hull.Step(w, new BoatInput(1, 0), 1 / 60.0);
        Assert.True(hull.Position.Z - def.HalfLength > -11 && hull.Position.Z < -3, $"am Eis ist Schluss (z = {hull.Position.Z:0.0})");
    }

    private sealed class IceSheet : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y <= 5 ? BlockIds.Stone : y > 10 ? BlockIds.Air : y == 10 && z <= -12 ? BlockIds.Ice : BlockIds.Water;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    // ---------------- Speichern ----------------

    [Test]
    public static void WhoLeavesTheWorldInABoatSitsInItAgain()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.RowBoat, 0, -20);
        g.A.SendMove(g.On(1.5, -20) with { Y = g.Surface - 1 }, 0, 0);
        g.Board(id);
        g.A.Dispose();
        g.Until(() => g.Boat().Riders[0] == 0, "abgemeldet: der Platz ist frei");
        g.A = g.Join("Anna");
        g.Until(() => g.A.Aboard is { Seat: 0 } on && on.Boat.Id == id, "wieder da: sie sitzt im Boot");
        // ist es inzwischen weg, schwimmt sie oben oder steht am Ufer
        g.A.Dispose();
        g.Until(() => g.Boat().Riders[0] == 0, "wieder abgemeldet");
        g.Server.RemoveBoatForTest(id);
        g.A = g.Join("Anna");
        g.Until(() => g.Server.PositionForTest("Anna") is not null, "wieder da");
        var at = g.Server.PositionForTest("Anna")!.Value;
        Assert.True(g.A.Aboard is null && at.Y + PlayerBody.EyeHeight > g.Surface, $"nicht versunken ({at.Y - g.Surface:0.0} zur Fläche)");
        // nah am Ufer steht sie beim Wiederkommen an Land
        g.Stand();
        int near = g.Spawn(BoatKind.RowBoat, 0, -5);
        g.Board(near);
        g.A.Dispose();
        g.Until(() => g.Boat().Riders[0] == 0, "am Ufer abgemeldet");
        g.A = g.Join("Anna");
        Assert.True(System.Math.Abs(g.A.StartPosition.Y - g.Feet.Y) < 0.01 && PlayerBody.Collides(ServerView(g), g.A.StartPosition with { Y = g.Feet.Y - 0.1 }), "steht am Ufer");
        g.Ticks(5);
        Assert.True(g.A.Aboard is null, "und nicht im Boot");

        static IBlockAccess ServerView(Game g)
        {
            g.Until(() => g.A.World.HasChunk(g.Feet.Chunk) && g.A.World.HasChunk(g.Feet.Offset(0, -1, -3).Chunk), "Welt");
            return g.A.World;
        }
    }

    [Test]
    public static void BoatsAreSavedWithEverything()
    {
        string dir;
        BlockPos feet;
        BoatInfo[] before;
        using (var g = new Game(keep: true))
        {
            (dir, feet) = (g.Dir, g.Feet);
            g.Stand();
            int barge = g.Spawn(BoatKind.Barge, 4, -6, 0.3);
            g.Hold(new ItemStack(ItemIds.Flint, 7));
            g.Stand(4);
            g.A.UseEntity(barge, shift: true);
            g.Until(() => g.A.Container is { Kind: ContainerKind.BoatHold }, "Laderaum offen");
            g.A.ClickSlot(SlotArea.Inventory, 0, 2);
            g.Until(() => g.A.Container?.Slots.Any(s => s.Count == 7) == true, "Ladung drin");
            g.A.CloseInventory();
            int sail = g.Spawn(BoatKind.SailBoat, -4, -12);
            g.A.SendMove(g.On(-4, -12), 0, 0);
            g.Board(sail);
            g.A.BoatAction(BoatAct.Sail);
            g.Until(() => (g.A.Boats[sail].Flags & BoatFlags.Sail) != 0, "Segel gesetzt");
            g.A.SendChat($"/tp {feet.X} {feet.Y} {feet.Z}");
            g.Until(() => g.A.Aboard is null, "an Land");
            g.Stand();
            g.Hold(new ItemStack(ItemIds.RowBoatKeel, 1));
            g.A.UseBlock(feet.Offset(0, -1, -4));
            g.Until(() => g.A.Boats.Count == 3, "Kiel");
            int keel = g.Server.BoatsForTest().Single(b => b.Kind == BoatKind.RowBoat).Id;
            g.Hold(new ItemStack(ItemIds.Stick, 9));
            g.A.UseEntity(keel);
            g.Until(() => g.A.Boats[keel].Added == 9, "neun Stöcke dran");
            g.Until(() => g.Server.BoatsForTest().All(b => b.Resting), "alles ruht");
            before = g.Server.BoatsForTest();
        }
        using (var g = new Game(dir: dir, feet: feet))
        {
            g.Until(() => g.A.Boats.Count == 3, "alle drei sind wieder da");
            foreach (var old in before)
            {
                var now = g.Server.BoatsForTest().Single(b => b.Kind == old.Kind);
                Assert.True((now.Position - old.Position).Length < 0.05 && System.Math.Abs(now.Yaw - old.Yaw) < 0.01, $"{old.Kind}: am selben Ort");
                Assert.True((now.Step, now.Added, now.Flags) == (old.Step, old.Added, old.Flags), $"{old.Kind}: Bau und Segel wie vorher ({now})");
            }
            int barge = g.Server.BoatsForTest().Single(b => b.Kind == BoatKind.Barge).Id, keel = g.Server.BoatsForTest().Single(b => b.Kind == BoatKind.RowBoat).Id;
            g.Stand(4);
            g.A.UseEntity(barge, shift: true);
            g.Until(() => g.A.Container is { Kind: ContainerKind.BoatHold } c && c.Slots.Any(s => s is { Id: ItemIds.Flint, Count: 7 }), "die Ladung auch");
            g.A.CloseInventory();
            g.Stand();
            g.Server.ClearInventoryForTest("Anna");
            g.Hold(new ItemStack(ItemIds.CrankSaw, 1));
            g.A.Attack(keel);
            g.Until(() => g.Count(ItemIds.Stick) == 9 && g.Count(ItemIds.RowBoatKeel) == 1, "auch ein halbes Boot gibt alles zurück");
        }
    }

    /// <summary>Ein Spielstand mit einem Boot, dessen Angaben fehlen oder nicht stimmen, lädt trotzdem.</summary>
    [Test]
    public static void OddSavedBoatsDoNotStopTheWorld()
    {
        string dir;
        BlockPos feet;
        using (var g = new Game(keep: true))
        {
            (dir, feet) = (g.Dir, g.Feet);
            g.Spawn(BoatKind.RowBoat);
            g.Ticks(20);
        }
        string file = Path.Combine(dir, "animals.json");
        var list = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
        var animals = list as System.Text.Json.Nodes.JsonArray ?? list.AsObject().First(p => p.Value is System.Text.Json.Nodes.JsonArray).Value!.AsArray();
        var boat = animals.Single(a => a!["Boat"] is not null)!;
        var bare = boat.DeepClone();
        bare.AsObject().Remove("Boat");
        animals.Add(bare); // ohne Angaben
        var strange = boat.DeepClone();
        strange["Boat"]!["Kind"] = 200; // eine Art, die es nicht gibt
        animals.Add(strange);
        var over = boat.DeepClone();
        over["Boat"]!["Step"] = 99; // mehr Schritte, als es gibt
        animals.Add(over);
        File.WriteAllText(file, list.ToJsonString());
        using var again = new Game(dir: dir, feet: feet);
        Assert.Equal(2, again.Server.BoatsForTest().Length, "das gute und das mit zu vielen Schritten");
        Assert.True(again.Server.BoatsForTest().All(b => b.Step == Boats.Get(BoatKind.RowBoat).Steps.Length), "beide fertig");
    }
}
