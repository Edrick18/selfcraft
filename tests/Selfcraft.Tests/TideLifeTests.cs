using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Time;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Was bei fallendem und steigendem Meer geschieht: Boote, Schwimmer, Angler, Fische und alles, was im Flachen liegt.</summary>
public static class TideLifeTests
{
    private const int Sea = WorldConstants.SeaLevel;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    /// <summary>
    /// Ein gebauter Küstenstreifen im nächsten warmen Flachmeer, 48 mal 28: westlich (x unter −8) sieben Blöcke tief, in der Mitte zwei, östlich (x ab 8)
    /// einer, darüber frei. Anna und Bernd sind da; <see cref="Sink"/> lässt das Meer in kleinen Schritten fallen oder steigen wie die Uhr im Spiel.
    /// </summary>
    internal sealed class Coast : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public readonly GameClient A, B;
        public readonly BlockPos At;
        public readonly List<ClientEvent> Events = [];
        public HelmWish Wish;
        private long _tick;
        private readonly bool _keep;

        public Coast(string? dir = null, BlockPos? at = null, bool keep = false)
        {
            (Dir, _keep) = (dir ?? MechanicsTests.TempDir(), keep);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 3, Admins = ["Anna", "Bernd"], SpawnCreatures = false, NaturalWeather = false,
            });
            Server.Start();
            At = at ?? Find(Server);
            A = Join("Anna");
            B = Join("Bernd");
            _tick = Server.TickForTest;
            if (at is not null) return;
            foreach (var c in new[] { A, B }) c.SendChat($"/tp {At.X + 0.5} {Sea + 12} {At.Z + 0.5}".Replace(',', '.'));
            Until(() => A.World.HasChunk(At.Chunk) && B.World.HasChunk(At.Chunk), "an der Küste");
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -24; x < 24; x++)
            for (int z = -14; z < 14; z++)
            for (int y = -9; y <= 12; y++)
            {
                int deep = x < -8 ? 7 : x < 8 ? 2 : 1;
                blocks.Add((At.Offset(x, y, z), y > 0 ? BlockIds.Air : y > -deep ? BlockIds.Water : y == -deep ? BlockIds.Sand : BlockIds.Stone));
            }
            Server.SetBlocks([.. blocks]);
            Server.AirTemperatureForTest = 18;
            Drop = 0;
            SetDrop(High);
            Until(() => A.World.GetBlock(At.Offset(-20, -6, 0)) == BlockIds.Water && A.World.GetBlock(At.Offset(20, -1, 0)) == BlockIds.Sand, "der Strand steht");
        }

        public GameClient Join(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10));

        private static BlockPos Find(GameServer server)
        {
            const int C = WorldConstants.DefaultWorldSize / 2;
            var gen = server.Generator;
            bool Flat(int x, int z)
            {
                var g = gen.GroundAt(x, z);
                return g.Flooded && g.Water == Sea && !gen.IsRiver(x, z) && gen.TideCornersOf(x >> 5, z >> 5).At((x & 31) + 0.5, (z & 31) + 0.5) is { Share: > 0.97, Mean: > 7 };
            }
            for (int ring = 0; ring < 12000; ring += 48)
            for (int k = 0; k < Math.Max(1, ring / 12); k++)
            {
                double turn = k * Math.Tau / Math.Max(1, ring / 12);
                int x = C + (int)(Math.Cos(turn) * ring), z = C + (int)(Math.Sin(turn) * ring);
                if (Flat(x, z) && Flat(x + 26, z - 16) && Flat(x - 26, z + 16) && Flat(x + 26, z + 16) && Flat(x - 26, z - 16)) return new BlockPos(x, Sea, z);
            }
            throw new InvalidOperationException("kein warmes Meer in der Nähe");
        }

        // ---------------- Gezeiten ----------------

        /// <summary>Zeitpunkt des höchsten und tiefsten Stands einer Springtide im Juli: Im Winter und Vorfrühling hält das Meer hier still (<see cref="Tide.Frost"/>).</summary>
        public double High => _high ??= Turn(true);
        public double Low => _low ??= Turn(false);
        private double? _high, _low;
        public double Drop { get; private set; }
        private double _day;

        private double Turn(bool high)
        {
            int month = A.Calendar.DaysPerMonth;
            double best = 0, level = high ? -9 : 9, from = high ? month * 6 : High, to = high ? month * 7 : High + 0.6;
            for (double t = from; t < to; t += 0.002)
                if (Tides.DropAt(t, month) is var now && (high ? now > level + 1e-9 : now < level)) (best, level) = (t, now);
            return best;
        }

        public void SetDrop(double day)
        {
            _day = day;
            Server.SetTotalDaysForTest(day);
            Drop = Tides.DropAt(day, A.Calendar.DaysPerMonth);
            Until(() => Math.Abs(A.World.Tide.Drop - Drop) < 0.05 && Math.Abs(B.World.Tide.Drop - Drop) < 0.05 && Math.Abs(Server.TideForTest.Drop - Drop) < 0.05, "der Stand ist überall gleich");
        }

        /// <summary>Bis zu diesem Zeitpunkt, in Schritten von höchstens 0,1 Blöcken; nach jedem ein paar Takte.</summary>
        public void Sink(double until, Action? look = null, int ticks = 4)
        {
            int steps = (int)Math.Ceiling(Math.Abs(until - _day) / 0.01);
            for (int i = 1; i <= steps; i++)
            {
                SetDrop(i == steps ? until : _day + (until - _day) / (steps - i + 1));
                Ticks(ticks);
                look?.Invoke();
            }
        }

        // ---------------- Bilder ----------------

        public void Pump()
        {
            long now = Server.TickForTest;
            double dt = Math.Clamp((now - _tick) / (double)GameServer.TicksPerSecond, 0, 1);
            _tick = now;
            A.Poll(Events.Add);
            B.Poll(_ => { });
            A.AdvanceTime(0);
            B.AdvanceTime(0);
            A.Drive(Wish, dt);
            A.GlideBoats(dt);
            B.GlideBoats(dt);
        }

        public void Until(Func<bool> done, string what, int ms = 30000) => Assert.Eventually(done, Pump, what, ms);

        public void Ticks(int count)
        {
            long end = Server.TickForTest + count;
            Until(() => Server.TickForTest >= end, $"{count} Takte", 60000);
        }

        public Vec3d Spot(double x, double y, double z) => new(At.X + 0.5 + x, At.Y + y, At.Z + 0.5 + z);

        public void Put(GameClient who, double x, double y, double z)
        {
            var p = Spot(x, y, z);
            who.SendChat(FormattableString.Invariant($"/tp {p.X} {p.Y} {p.Z}"));
            string name = who == A ? "Anna" : "Bernd";
            Until(() => Server.PositionForTest(name) is { } at && (at - p).Length < 1.5, $"{name} steht bei {x}, {z}");
        }

        public void Hold(GameClient who, ItemStack stack)
        {
            Server.SetSlotForTest(who == A ? "Anna" : "Bernd", 0, stack);
            Until(() => who.Inventory[0] == stack, "in der Hand");
            who.SelectSlot(0);
        }

        public BoatInfo Boat(int id) => Server.BoatsForTest().First(b => b.Id == id);

        public void Dispose()
        {
            A.Dispose();
            B.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(Dir);
        }
    }

    /// <summary>Ein Kahn mit Ladung, Steuermann und Mitfahrer sinkt mit der Ebbe auf den Grund, liegt fest und schwimmt mit der Flut wieder auf.</summary>
    [Test]
    public static void ALoadedBargeSitsOnTheGroundAndFloatsAgain()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            int load;
            double low, high, afloat;
            using (var g = new Coast(dir, keep: true))
            {
                (at, low, high) = (g.At, g.Low, g.High);
                int id = g.Server.SpawnBoatForTest(BoatKind.Barge, g.Spot(0, 0, 0), 0);
                int still = g.Server.SpawnBoatForTest(BoatKind.RowBoat, g.Spot(5, 0, 6), 1); // leer, im Flachen
                int deep = g.Server.SpawnBoatForTest(BoatKind.SailBoat, g.Spot(-16, 0, 0), 0); // im Tiefen
                g.Server.SetHoldForTest(id, S(ItemIds.Flint, 64), S(BlockIds.Planks, 40));
                g.Until(() => g.A.Boats.ContainsKey(id) && g.B.Boats.ContainsKey(id), "der Kahn ist da");
                afloat = g.Boat(id).Position.Y;
                foreach (var who in new[] { g.A, g.B })
                {
                    g.Put(who, 0, 0.6, 0);
                    who.UseEntity(id);
                    g.Until(() => who.Aboard is not null, "an Bord");
                }
                Assert.Equal(0, g.A.Aboard!.Value.Seat, "Anna steuert");
                float health = g.A.Stats!.Health;
                double last = afloat;
                g.Sink(low, () =>
                {
                    var b = g.Boat(id);
                    Assert.True(b.Position.Y <= last + 0.05 && last - b.Position.Y < 0.4, $"er sinkt sanft ({last:0.00} nach {b.Position.Y:0.00} bei {g.Drop:0.00})");
                    last = b.Position.Y;
                    Assert.True(g.A.Aboard is not null && g.B.Aboard is not null, $"beide sitzen noch darin ({g.Drop:0.00})");
                });
                g.Ticks(40);
                foreach (int k in new[] { id, still })
                {
                    double y = g.Boat(k).Position.Y - (Sea - 1);
                    Assert.True(y is > -0.02 and < 0.1, $"auf dem Grund ({y:0.00})");
                }
                Near(g.Boat(deep).Position.Y, Sea + 0.88 + g.Drop - Boats.Get(BoatKind.SailBoat).Draft, 0.08, "im Tiefen schwimmt es weiter");
                // Festsitzen: Rudern bringt nichts
                var lies = g.Boat(id).Position;
                g.Wish = new HelmWish(1, 0);
                g.Ticks(80);
                g.Wish = default;
                Assert.True((g.Boat(id).Position - lies).Length < 0.3, $"er kommt nicht vom Fleck ({(g.Boat(id).Position - lies).Length:0.00})");
                foreach (var who in new[] { g.A, g.B })
                    Near(who.Boats[id].Position.Y, g.Boat(id).Position.Y, 0.05, "auch im Spiel auf dem Grund");
                // Bernd steigt aus: Er steht auf dem Watt, trocken
                g.B.BoatAction(BoatAct.Leave);
                g.Until(() => g.B.Aboard is null, "ausgestiegen");
                var stands = g.Server.PositionForTest("Bernd")!.Value;
                Near(stands.Y, Sea - 1, 0.05, "auf dem Grund");
                Assert.True(!Waters.IsWet(g.B.World, stands.ToBlockPos()), "trocken");
                g.B.UseEntity(id);
                g.Until(() => g.B.Aboard is not null, "wieder eingestiegen");
                Assert.Equal(health, g.A.Stats!.Health, "niemandem ist etwas passiert");
                g.Server.SaveForTest();
            }
            using (var g = new Coast(dir, at, keep: true)) // die Nacht über beendet, bei Ebbe geladen
            {
                g.SetDrop(low);
                g.Until(() => g.Server.BoatsForTest().Length == 3 && g.A.Boats.Count == 3, "alle Boote sind wieder da");
                int id = g.Server.BoatsForTest().First(b => b.Kind == BoatKind.Barge).Id;
                g.Ticks(20);
                Near(g.Boat(id).Position.Y, Sea - 1, 0.1, "nach dem Laden noch auf dem Grund");
                double last = g.Boat(id).Position.Y;
                g.Sink(high + 0.5175, () =>
                {
                    double y = g.Boat(id).Position.Y;
                    Assert.True(y >= last - 0.1 && y - last < 0.4, $"er schwimmt sanft auf ({last:0.00} nach {y:0.00})");
                    last = y;
                });
                g.Ticks(60);
                Near(g.Boat(id).Position.Y, afloat + g.Drop, 0.1, "er schwimmt wieder");
                g.A.SendChat(FormattableString.Invariant($"/tp {g.Boat(id).Position.X} {g.Boat(id).Position.Y + 1} {g.Boat(id).Position.Z}"));
                g.Ticks(10);
                if (g.A.Aboard is null) g.A.UseEntity(id);
                g.Until(() => g.A.Aboard is not null, "an Bord");
                g.A.UseEntity(id, true);
                g.Until(() => g.A.Container is { Kind: not ContainerKind.None }, "der Laderaum geht auf");
                load = g.A.Container!.Slots.Where(s => s.Id is ItemIds.Flint or BlockIds.Planks).Sum(s => s.Count);
                Assert.Equal(104, load, "die Ladung ist vollständig");
                var lies = g.Boat(id).Position;
                g.A.CloseInventory();
                if (g.A.Aboard is { Seat: not 0 }) g.A.BoatAction(BoatAct.NextSeat);
                g.Wish = new HelmWish(1, 0);
                g.Ticks(60);
                Assert.True((g.Boat(id).Position - lies).Length > 1, "und fährt wieder");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    private static void Near(double got, double want, double within, string what) => Assert.True(Math.Abs(got - want) <= within, $"{what}: {got:0.000} statt {want:0.000}");

    /// <summary>Alle Bootsarten setzen auf und schwimmen wieder auf, auch schräg am Rand zwischen tief und flach; verankerte bleiben an ihrer Stelle.</summary>
    [Test]
    public static void EveryBoatComesBackUp()
    {
        using var g = new Coast();
        var boats = new List<(int Id, BoatKind Kind, Vec3d At, bool Anchored)>();
        int k = 0;
        foreach (var def in Boats.All)
        {
            var at = g.Spot(k % 3 == 0 ? -8.5 : k % 3 == 1 ? 1 : 8, 0, -11 + k / 3 * 8 + 0.3);
            int id = g.Server.SpawnBoatForTest(def.Kind, at, k * 0.7);
            boats.Add((id, def.Kind, at, k % 2 == 0));
            if (k++ % 2 == 0) g.Server.AnchorBoatForTest(id);
            if (k == 12) break;
        }
        g.Ticks(60);
        var before = boats.ToDictionary(b => b.Id, b => g.Boat(b.Id).Position);
        g.Sink(g.Low, ticks: 3);
        g.Ticks(60);
        foreach (var b in boats)
        {
            var now = g.Boat(b.Id);
            var hull = new BoatBody(Boats.Get(b.Kind));
            Assert.True(now.Position.Y >= Sea - 7, $"{b.Kind} ist nicht im Boden");
            Assert.True(now.Position.Y <= before[b.Id].Y - 0.3, $"{b.Kind} ist gesunken: {before[b.Id].Y:0.00} nach {now.Position.Y:0.00}");
        }
        g.Sink(g.High + 0.5175, ticks: 3);
        g.Ticks(100);
        foreach (var b in boats)
        {
            var now = g.Boat(b.Id);
            Near(now.Position.Y, before[b.Id].Y + g.Drop, 0.12, $"{b.Kind} schwimmt wieder");
            if (b.Anchored) Assert.True(((now.Position - before[b.Id]) with { Y = 0 }).Length < 0.05, $"{b.Kind} liegt noch vor Anker");
        }
    }

    /// <summary>Die Angel im Flachen: Läuft das Wasser ab, kommt die Schnur mit dem Köder zurück; auf dem trockenen Watt beißt nichts.</summary>
    [Test]
    public static void TheLineComesInWhenTheWaterIsGone()
    {
        using var g = new Coast();
        g.Server.SetBlocks((g.At.Offset(10, 1, 0), BlockIds.Stone), (g.At.Offset(10, 0, 0), BlockIds.Stone));
        g.Put(g.A, 10, 2, 0);
        g.Hold(g.A, S(Angling.Rods[1].Item));
        g.Server.SetOffHandForTest("Anna", S(ItemIds.Worm, 5));
        g.Until(() => g.A.Inventory.Size > 0 && g.A.OffHand.Count == 5, "Köder");
        g.A.SendMove(g.Server.PositionForTest("Anna")!.Value, -MathF.PI / 2, -0.35f);
        g.A.Cast(-Math.PI / 2, -0.35, 0.35);
        g.Until(() => g.Server.LineForTest("Anna") is { Phase: FishingPhase.Waiting }, "der Schwimmer liegt");
        var at = g.Server.LineForTest("Anna")!.Value.Bobber;
        Assert.True(at.X > g.At.X + 11, "im Flachen östlich");
        g.Sink(g.Low, () =>
        {
            if (g.Server.LineForTest("Anna") is { Returning: false, Phase: FishingPhase.Waiting } l)
                Near(l.Bobber.Y, Waters.SurfaceAt(g.A.World, l.Bobber.X, l.Bobber.Y, l.Bobber.Z) ?? -99, 0.12, "der Schwimmer sinkt mit");
        });
        g.Until(() => g.Server.LineForTest("Anna") is null, "die Schnur ist wieder drin");
        g.Until(() => g.A.OffHand.Count == 5, "der Köder ist zurück");
        // aufs trockene Watt geworfen
        g.A.Cast(-Math.PI / 2, -0.35, 0.35);
        g.Ticks(10);
        g.Until(() => g.Server.LineForTest("Anna") is null, "vom trockenen Grund kommt sie von selbst zurück");
        g.Until(() => g.A.OffHand.Count == 5, "der Köder ist zurück");
    }

    /// <summary>
    /// Eine ganze Ebbe im wirklichen Tempo: Wer im Flachen schwimmt, zieht mit dem Wasser hinaus, statt zu stranden. Sonst läge nach jeder Ebbe der Fang
    /// am Boden, und das Meer wäre an der Küste bald leer.
    /// </summary>
    [Test]
    public static void FishesLeaveWithTheEbb()
    {
        using var g = new Coast();
        g.Put(g.A, 0, 6, 0);
        g.Put(g.B, 4, 6, 0);
        var kinds = Fishes.All.Where(f => f.Length < 1.2).ToArray();
        for (int i = 0; i < 40; i++) g.Server.SpawnFishForTest(kinds[i % kinds.Length].Kind, g.Spot(-7 + i % 8 * 2, -0.6, -12 + i / 8 * 5));
        foreach (var kind in Enum.GetValues<EntityKind>().Where(WaterCreatures.Is)) g.Server.SpawnWaterCreaturesForTest(kind, g.Spot(3, -0.5, 4), 2);
        g.Server.DropItemForTest(g.Spot(12, 0.5, 0), S(ItemIds.Stick, 3), 9999);
        g.Ticks(20);
        int dry = 0, ticks = 0;
        var wrong = new Dictionary<string, int>();
        g.Server.HoldForTest(() =>
        {
            Assert.Equal(40, g.Server.FishesForTest().Length, "alle Fische");
            double day = 1.0 / (g.A.Calendar.DaysPerSecond > 0 ? 1 / g.A.Calendar.DaysPerSecond : 1200) / GameServer.TicksPerSecond;
            for (double t = g.High; t < g.Low; t += day)
            {
                g.Server.SetTotalDaysForTest(t);
                g.Server.StepForTest();
                if (++ticks % 10 != 0) continue;
                foreach (var f in g.Server.FishesForTest())
                    if (g.Server.SurfaceForTest(f.At) is not { } top || f.At.Y > top + 0.05) dry++;
                foreach (var (kind, at) in g.Server.WaterCreaturesForTest())
                    if (kind is EntityKind.Jellyfish or EntityKind.Octopus or EntityKind.Dolphin && (g.Server.SurfaceForTest(at) is not { } top || at.Y > top + 0.3))
                        wrong[$"{kind}"] = wrong.GetValueOrDefault($"{kind}") + 1;
            }
            int left = g.Server.FishesForTest().Length, lying = g.Server.StacksForTest().Where(s => !s.IsEmpty && s.Id != ItemIds.Stick).Sum(s => s.Count);
            Console.WriteLine($"  Ebbe in {ticks / 20} s: {left} von 40 Fischen schwimmen noch, {lying} liegen tot im Watt, {dry} Mal einer auf dem Trockenen; {string.Join(", ", wrong)}");
            Assert.True(lying == 0 && dry <= 5, $"{lying} liegen tot im Watt, {dry} Mal lag einer auf dem Trockenen");
            Assert.True(left >= 25, $"nur {left} von 40 Fischen sind noch da"); // ein paar verschwinden wie immer, wenn sie weit weg sind
            Assert.True(wrong.Count == 0, "auf dem Trockenen: " + string.Join(", ", wrong));
        });
        g.Until(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.Stick && Math.Abs(e.Position.Y - Sea) < 0.3), "die Stöcke liegen auf dem Grund");
    }

    /// <summary>Ein Schwimmer sinkt mit, steht am Ende auf dem Grund, und aus dem trockenen Feld lässt sich kein Wasser schöpfen und kein Boot einsetzen.</summary>
    [Test]
    public static void SwimmersEndUpOnTheGroundAndDryWaterGivesNothing()
    {
        using var g = new Coast();
        g.Put(g.A, 2, -0.4, 0);
        var body = new PlayerBody { Position = g.Spot(2, -0.4, 0) };
        void Swim()
        {
            for (int i = 0; i < 12; i++) body.Step(g.A.World, new MoveInput(0, 0, body.InWater, false, false), 1.0 / 60);
            g.A.SendMove(body.Position, 0, 0);
        }
        int swam = 0;
        for (int i = 0; i < 20; i++) { Swim(); g.Ticks(2); if (body.InWater) swam++; }
        Assert.True(swam > 5 && body.Position.Y > Sea - 0.9, $"er schwimmt ({swam}, {body.Position.Y:0.00})");
        g.Sink(g.Low, Swim);
        for (int i = 0; i < 10; i++) { Swim(); g.Ticks(2); }
        Near(body.Position.Y, Sea - 1, 0.02, "er steht auf dem Grund");
        Assert.True(!body.InWater && body.OnGround, "im Trockenen");
        Assert.True(g.A.Stats!.Health >= g.A.Stats.MaxHealth - 0.5, $"ohne Schaden ({g.A.Stats.Health})");

        g.Hold(g.A, S(ItemIds.Bucket));
        g.A.UseBlock(g.At.Offset(3, -1, 0));
        g.Ticks(10);
        Assert.Equal(ItemIds.Bucket, g.A.Inventory[0].Id, "kein Wasser aus dem trockenen Feld");
        g.Hold(g.A, S(Boats.Get(BoatKind.Raft).Item));
        g.A.UseBlock(g.At.Offset(3, -1, 0));
        g.Ticks(10);
        Assert.Equal(0, g.Server.BoatsForTest().Length, "kein Boot aufs Trockene");
        g.Hold(g.A, S(ItemIds.Bucket));
        g.Put(g.A, -7, -1, 0);
        g.A.UseBlock(g.At.Offset(-9, -2, 0));
        g.Until(() => g.A.Inventory[0].Id == ItemIds.BucketWater, "aus dem Tiefen schon");
    }

    /// <summary>Wo das Meer gewichen ist, ist kein Wasser mehr: Nichts Heißes erlischt dort, kein Rad dreht oder schöpft, und der Hund geht hinüber, statt zu schwimmen.</summary>
    [Test]
    public static void TheBareGroundIsNoWater()
    {
        using var g = new Coast();
        var (wet, hub) = (g.At.Offset(13, 0, 4), g.At.Offset(16, 1, -6));
        ushort scoop = Facings.Make(BlockIds.ScoopWheel, 1);
        var outlet = Draft.ScoopOutlet(hub, scoop);
        g.Server.SetBlocks((hub, scoop), (outlet, BlockIds.Flume));
        g.Until(() => g.A.World.GetBlock(hub) == scoop && Draft.IsFlume(g.A.World.GetBlock(outlet)), "das Schöpfrad steht");
        g.Put(g.A, 11, 1.2, 4);
        var body = new EntityBody(0.3, 0.7);
        bool Spins() => WaterWheels.Wet(g.A.World, wet.X + 0.5, wet.Y + 0.3, wet.Z + 0.5, out _);
        ScoopTrouble Scoop() => Draft.ScoopCheck(g.A.World, hub, scoop, out _);
        bool Sizzles()
        {
            var hot = Heat.With(S(Metals.Ingot(Metal.Copper)), 250); // kühl genug für die bloße Hand
            g.Server.SetSlotForTest("Anna", 0, hot);
            g.Until(() => g.A.Inventory[0].Id == hot.Id && Heat.Of(g.A.Inventory[0]) > 200, "der heiße Barren in der Hand");
            g.A.SelectSlot(0);
            g.Ticks(3);
            g.A.UseBlock(wet.Offset(0, -1, 0)); // der Grund, über dem das Wasser steht oder stand
            g.Ticks(10);
            return Heat.Of(g.A.Inventory[0]) < 100;
        }
        Assert.True(Spins() && Scoop() == ScoopTrouble.None && Sizzles(), $"bei Flut: nass {Spins()}, Schöpfrad {Scoop()}");
        Assert.Equal((true, true), g.Server.WaterBesideForTest(wet.Offset(0, 1, 0)), "bei Flut zieht die Pumpe, und Feuer ginge aus");

        g.Sink(g.Low, ticks: 1);
        Assert.True(g.Drop < -1.2, $"eine richtige Ebbe ({g.Drop:0.00})");
        Assert.True(!Spins() && Scoop() == ScoopTrouble.Dry, $"bei Ebbe: nass {Spins()}, Schöpfrad {Scoop()}");
        Assert.True(!Sizzles(), "im trockenen Watt zischt nichts");
        Assert.Equal((false, false), g.Server.WaterBesideForTest(wet.Offset(0, 1, 0)), "bei Ebbe zieht die Pumpe nichts, und das Watt hält kein Feuer auf");
        Assert.True(PetPath.Stand(g.A.World, body, wet.X, wet.Y, wet.Z) == wet.Y && PetPath.Stand(g.A.World, body, wet.X, wet.Y + 1, wet.Z) is null, "der Hund steht auf dem Grund, nicht auf dem Wasser von vorhin");

        g.Sink(g.High, ticks: 1);
        Assert.True(Spins() && Scoop() == ScoopTrouble.None && Sizzles(), "und mit der Flut ist alles wieder wie vorher");
    }

    /// <summary>
    /// Kein Eis in der Luft: Wo an einem Tag Eis auf dem Meer liegt, geht dort auch keine Ebbe. Geprüft wird das echte Land an kalten und gemäßigten
    /// Küsten für jeden Tag des Jahres, mit milden und strengen Wintern, mit der Regel, nach der der Server friert.
    /// </summary>
    [Test]
    public static void NoIceHangsAboveTheEbb()
    {
        foreach (bool harsh in new[] { false, true })
            SmokeTests.In(dir =>
            {
                using var server = new GameServer(new ServerOptions
                {
                    WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false,
                    Settings = new WorldSettings { HarshWinters = harsh },
                });
                server.Start();
                var gen = server.Generator;
                const int S = WorldConstants.ChunkSize;
                var rules = server.Info.Settings;
                var calendar = new GameCalendar(rules.DayLengthMinutes, rules.DaysPerMonth);
                int perMonth = calendar.DaysPerMonth, year = perMonth * 12, seen = 0, frozen = 0;
                double worst = 0;
                string where = "";
                var tides = Enumerable.Range(0, year).Select(day =>
                {
                    var (drop, frost) = (0.0, 100.0);
                    for (int k = 0; k < 24; k++)
                    {
                        calendar.TotalDays = day + k / 24.0;
                        var now = Tides.Now(calendar, rules);
                        (drop, frost) = (Math.Min(drop, now.Drop), Math.Min(frost, now.Frost));
                    }
                    return new Tide(drop, frost);
                }).ToArray();
                var rng = new Random(7);
                for (int tries = 0; tries < 200000 && seen < 80; tries++)
                {
                    const int Middle = WorldConstants.DefaultWorldSize / S / 2, Around = 9000;
                    int cx = Middle + rng.Next(-Around, Around), cz = Middle + rng.Next(-Around, Around);
                    if (gen.MeanTemperature!(cx * S + 16, cz * S + 16) is < -14 or > 12) continue;
                    var g = gen.GroundAt(cx * S + 16, cz * S + 16);
                    if (!g.Flooded || g.Water != Sea || Sea - g.Height > 14) continue;
                    var corners = gen.TideCornersOf(cx, cz);
                    if (corners.Still) continue;
                    if (gen.SeasonSpotsOf(gen.Generate(new ChunkPos(cx, Sea / S, cz)), true) is not { } spots) continue;
                    seen++;
                    for (int day = 0; day < year; day++)
                    {
                        var frost = SeasonFrost.Of(day, year, harsh);
                        for (int i = 0; i < spots.Spots.Length; i += 5)
                        {
                            var spot = spots.Spots[i];
                            if (spot.Kind != SeasonKind.Ice || spot.Y != Sea || frost.Ice(spot.Mean, spot.Y) >= spot.Cold) continue;
                            frozen++;
                            var (share, mean) = corners.At(spot.X + 0.5, spot.Z + 0.5);
                            double gap = Tides.High - tides[day].LevelAt(share, mean);
                            if (gap > worst) (worst, where) = (gap, $"Tag {day}, {cx * S + spot.X} {cz * S + spot.Z}, Mittel {mean:0.0}, Frostgrenze {tides[day].Frost:0.0}");
                        }
                    }
                }
                Console.WriteLine($"  strenge Winter {harsh}: {seen} Küstenchunks, {frozen} Eistage von Säulen, höchstens {worst:0.000} Blöcke über dem Wasser ({where})");
                Assert.True(seen > 30 && frozen > 1000, "es gibt Eis zu prüfen");
                Assert.True(worst < 0.01, $"Eis hängt {worst:0.00} Blöcke über dem Meer ({where})");
            });
    }
}
