using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Das Schleppnetz des Fischkutters: rechnen und fangen. Weite Fahrten zieht der Test das Boot ohne Uhr im Kreis
/// (<see cref="GameServer.TowForTest"/>), der Rest läuft am wirklichen Server. Bremsen und Laderaum stehen in eigenen Klassen, damit sie
/// nebeneinander laufen: <see cref="BoatNetDragTests"/>, <see cref="BoatNetHoldTests"/>.
/// </summary>
public static class BoatNetTests
{
    internal const int Wide = 20, Far = -42, Near = -3; // der See: x −20..20, z −42..−3
    private const double Round = 11;                   // Halbmesser der Runden

    internal sealed class Game : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly GameClient? B;
        public readonly BlockPos Feet;
        public HelmWish Wish;
        public double Driven; // so viele Sekunden hat das Spiel gerechnet
        private readonly bool _keep;
        private long _tick;

        public Game(bool second = false, string? dir = null, bool keep = false, int depth = 4, BlockPos? feet = null)
        {
            (Dir, _keep) = (dir ?? MechanicsTests.TempDir(), keep);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            if (second) B = GameClient.Connect("127.0.0.1", Server.Port, "Bernd", TimeSpan.FromSeconds(10));
            Feet = feet ?? A.StartPosition.ToBlockPos();
            _tick = Server.TickForTest;
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (dir is not null) return;
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -Wide - 1; x <= Wide + 1; x++)
            for (int z = Far - 1; z <= 2; z++)
            for (int y = -6; y <= 4; y++)
                blocks.Add((Feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : System.Math.Abs(x) <= Wide && z is >= Far and <= Near && y >= -depth ? BlockIds.Water : BlockIds.Stone));
            Server.SetBlocks([.. blocks]);
            Server.AirTemperatureForTest = 15;
            Until(() => A.World.GetBlock(Feet.Offset(0, -1, Near)) == BlockIds.Water && A.World.GetBlock(Feet.Offset(0, 0, 2)) == BlockIds.Air, "der See steht");
        }

        public double Surface => Feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        public Vec3d On(double x, double z) => new(Feet.X + 0.5 + x, Surface, Feet.Z + 0.5 + z);

        public void Pump()
        {
            long now = Server.TickForTest;
            double dt = System.Math.Clamp((now - _tick) / (double)GameServer.TicksPerSecond, 0, 1);
            _tick = now;
            Driven += dt;
            A.Poll(_ => { });
            B?.Poll(_ => { });
            A.Drive(Wish, dt);
            A.GlideBoats(dt);
            B?.Drive(default, dt);
            B?.GlideBoats(dt);
        }

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, Pump, what, ms);

        public void Ticks(int count, Action? look = null)
        {
            long end = Server.TickForTest + count;
            Until(() => { look?.Invoke(); return Server.TickForTest >= end; }, $"{count} Takte", 60000);
        }

        public int Spawn(double x = 0, double z = -8, double yaw = 0)
        {
            int id = Server.SpawnBoatForTest(BoatKind.Trawler, On(x, z), yaw);
            Until(() => A.Boats.ContainsKey(id) && A.Boats[id].Finished && (B is null || B.Boats.ContainsKey(id)), "der Kutter ist bekannt");
            return id;
        }

        public BoatView Board(int id, GameClient? who = null)
        {
            var client = who ?? A;
            var boat = client.Boats[id].Position;
            client.SendMove(new Vec3d(boat.X + 1.6, Surface - 1, boat.Z), 0, 0); // schwimmt daneben
            Ticks(3);
            client.UseEntity(id);
            Until(() => client.Aboard?.Boat.Id == id, "an Bord");
            return client.Aboard!.Value.Boat;
        }

        /// <summary>Taste F, und warten, bis die Winde steht.</summary>
        public NetInfo Switch(int id, GameClient? who = null)
        {
            (who ?? A).BoatAction(BoatAct.Net);
            Ticks(4);
            Until(() => Server.NetForTest(id).Winch == 0, "die Winde steht");
            return Server.NetForTest(id);
        }

        /// <summary>Runden im See: <paramref name="step"/> Blöcke je Takt, <paramref name="blocks"/> weit.</summary>
        public IEnumerable<(Vec3d, double)> Rounds(double step, double blocks)
        {
            double y = Surface - Boats.Get(BoatKind.Trawler).Draft;
            for (double way = 0; way <= blocks; way += step)
            {
                double a = way / Round;
                yield return (On(System.Math.Cos(a) * Round, (Far + Near) / 2.0 + System.Math.Sin(a) * Round) with { Y = y }, System.Math.Atan2(System.Math.Sin(a), -System.Math.Cos(a)));
            }
        }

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

    internal static ItemStack Fish(FishKind kind, int count, int size = FishItems.Medium) => new(Fishes.ItemOf(kind), count, 0, size);

    internal static int Sum(IEnumerable<ItemStack> stacks) => stacks.Where(s => Fishes.OfItem(s.Id) is not null).Sum(s => s.Count);

    internal static bool Out(BoatFlags flags) => (flags & BoatFlags.Net) != 0;

    // ---------------- Rechnung ----------------

    private sealed class Sea(int ground) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y <= ground ? BlockIds.Stone : y <= 10 ? BlockIds.Water : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void TheNetSlowsTheBoatAndAFullOneMore()
    {
        var def = Boats.Get(BoatKind.Trawler);
        double Pace(BoatFlags flags, double load)
        {
            var hull = new BoatBody(def) { Position = new Vec3d(0.5, 10.88 - def.Draft, 0.5) };
            for (int i = 0; i < 60 * 40; i++) hull.Step(new Sea(0), new BoatInput(1, 0, Drag: BoatNet.Drag(flags, load)), 1 / 60.0);
            return hull.Speed;
        }
        double free = Pace(BoatFlags.Sail, 1), empty = Pace(BoatFlags.Net, 0), half = Pace(BoatFlags.Net, 0.5), full = Pace(BoatFlags.Net, 1), ground = Pace(BoatFlags.Net | BoatFlags.NetGround, 0);
        Assert.True(System.Math.Abs(free - 7) < 0.2, $"am Galgen bremst es nicht, auch voll nicht ({free:0.00})");
        Assert.True(System.Math.Abs(empty - 5.5) < 0.3, $"leer im Wasser {empty:0.00} statt 5,5");
        Assert.True(System.Math.Abs(full - 3.5) < 0.3, $"voll {full:0.00} statt 3,5");
        Assert.True(System.Math.Abs(BoatNet.Pace(def, 0) - empty) < 0.05 && System.Math.Abs(BoatNet.Pace(def, 1) - full) < 0.05, "das Lexikon nennt dieselben Zahlen");
        Assert.True(half < empty - 0.5 && half > full + 0.5, $"halb voll dazwischen ({half:0.00})");
        Assert.True(ground < empty - 1, $"über Grund schleift es ({ground:0.00})");
    }

    [Test]
    public static void TheWinchTurnsLongerTheFullerTheNet()
    {
        Assert.Equal(2.0, BoatNet.WinchSeconds(false, 0), "leer");
        Assert.Equal(6.0, BoatNet.WinchSeconds(false, 1), "voll");
        Assert.True(BoatNet.WinchSeconds(false, 0.5) is > 3 and < 5, "halb voll dazwischen");
        Assert.Equal(BoatNet.WinchSeconds(true, 0), BoatNet.WinchSeconds(true, 1), "auslegen dauert immer gleich lang");
    }

    /// <summary>Über See füllt eine gute Fahrt von rund 150 Blöcken das Netz, im See dauert es länger. Heringe kommen als Schwarm.</summary>
    [Test]
    public static void AGoodTripOverTheSeaFillsTheNet()
    {
        var rng = new Random(3);
        var kinds = new Dictionary<FishKind, int>();
        double Trip(FishWater water, double temperature)
        {
            double way = 0, weight = 0;
            while (weight < BoatNet.Capacity)
            {
                way += BoatNet.NextShoal(rng.NextDouble());
                var def = FishHabitat.Pick(water, temperature, 8, FishHabitat.MostArea, rng.NextDouble())!;
                int n = BoatNet.Netted(def, rng.NextDouble());
                if (water == FishWater.Sea) kinds[def.Kind] = kinds.GetValueOrDefault(def.Kind) + n;
                weight += n * BoatNet.Weight(def, 1);
            }
            return way;
        }
        double[] sea = [.. Enumerable.Range(0, 400).Select(_ => Trip(FishWater.Sea, 8)).Order()];
        double lake = Enumerable.Range(0, 400).Average(_ => Trip(FishWater.Lake, 12));
        Assert.True(sea.Average() is > 120 and < 180, $"über See {sea.Average():0} Blöcke");
        Assert.True(sea[40] > 80 && sea[360] < 250, $"meist zwischen {sea[40]:0} und {sea[360]:0}");
        Assert.True(lake > sea.Average() * 1.2, $"im See {lake:0}");
        // genau die Arten, die in diesem Meer leben, keine aus dem Süßwasser und keine aus den Tropen
        var living = Fishes.All.Where(f => (f.Water & FishWater.Sea) != 0 && f.MinTemp <= 8 && f.MaxTemp >= 8).Select(f => f.Kind).ToHashSet();
        Assert.True(living.SetEquals(kinds.Keys) && kinds[FishKind.Herring] > 2 * kinds[FishKind.Cod] && kinds[FishKind.Mackerel] > kinds[FishKind.Flounder] && kinds.ContainsKey(FishKind.Salmon), string.Join(", ", kinds.Select(k => $"{Fishes.Get(k.Key).Name} {k.Value}")));
        Assert.Equal(1.0, BoatNet.Load([Fish(FishKind.Herring, 100)]), "mehr als voll gibt es nicht");
        Assert.Equal(0.0, BoatNet.Load([]), "leer");
    }

    // ---------------- Fangen ----------------

    [Test]
    public static void ItCatchesByTheWayAndNotByTheTime()
    {
        using var g = new Game();
        int id = g.Spawn();
        g.Board(id);
        g.Switch(id);
        double temperature = g.Server.MeanTemperatureForTest(g.Feet.X, g.Feet.Z);
        double Trip(double step)
        {
            g.Server.PassDaysForTest(9); // der Bestand ist wieder voll
            g.Server.FillNetForTest(id);
            var (ticks, _) = g.Server.TowForTest(id, g.Rounds(step, 3000), untilFull: true);
            var net = g.Server.NetForTest(id);
            Assert.True(net.Load >= 1, $"irgendwann ist es voll ({net.Load:0.00} nach {ticks * step:0} Blöcken)");
            foreach (var c in net.Catch)
            {
                if (c.Id == ItemIds.RawCrab) continue; // Krebse vom Grund, siehe BoatNet.CrabChance
                var def = Fishes.OfItem(c.Id);
                Assert.True(def is not null && FishHabitat.Suits(def, FishWater.Lake, temperature, 4, FishHabitat.MostArea), $"{ItemRegistry.Get(c.Id).Name} lebt hier nicht ({temperature:0} °C)");
                Assert.True(c.Data == 0 && c.Extra is >= 0 and <= FishItems.Huge, "frisch, mit Größenklasse wie an der Angel");
            }
            return ticks * step;
        }
        double fast = 0, slow = 0;
        for (int i = 0; i < 12; i++) { fast += Trip(0.36) / 12; slow += Trip(0.09) / 12; }
        Assert.True(slow / fast is > 0.7 and < 1.4, $"schnell voll nach {fast:0} Blöcken, viermal langsamer nach {slow:0}");

        // voll geht nichts mehr hinein
        int full = Sum(g.Server.NetForTest(id).Catch);
        g.Server.TowForTest(id, g.Rounds(0.36, 300));
        Assert.Equal(full, Sum(g.Server.NetForTest(id).Catch), "voll ist voll");
        // im Stand und rückwärts fängt es nichts
        g.Server.PassDaysForTest(9);
        g.Server.FillNetForTest(id);
        var at = g.Rounds(0.36, 0).First();
        g.Server.TowForTest(id, Enumerable.Repeat(at, 5000));
        Assert.Equal(0, Sum(g.Server.NetForTest(id).Catch), "im Stand");
        g.Server.TowForTest(id, g.Rounds(0.36, 600).Select(p => (p.Item1, p.Item2 + System.Math.PI)));
        Assert.Equal(0, Sum(g.Server.NetForTest(id).Catch), "rückwärts");
        // und eingeholt auch nicht
        g.Switch(id);
        g.Server.TowForTest(id, g.Rounds(0.36, 600));
        Assert.Equal(0, Sum(g.Server.NetForTest(id).Catch), "am Galgen");
    }

    [Test]
    public static void InShallowWaterItDragsAndCatchesNothing()
    {
        using var g = new Game(depth: 2);
        int id = g.Spawn();
        var boat = g.Board(id);
        g.Switch(id);
        g.Server.TowForTest(id, g.Rounds(0.36, 600));
        Assert.Equal(0, Sum(g.Server.NetForTest(id).Catch), "zwei Blöcke Wasser sind zu flach");
        g.Until(() => (boat.Flags & BoatFlags.NetGround) != 0, "auch der Fahrer weiß, dass es schleift");
        // hier wird es tiefer: ein Block Grund weg
        g.Server.SetBlocks([.. from x in Enumerable.Range(-Wide, 2 * Wide + 1) from z in Enumerable.Range(Far, Near - Far + 1) select (g.Feet.Offset(x, -3, z), BlockIds.Water)]);
        g.Server.TowForTest(id, g.Rounds(0.36, 400));
        Assert.True(Sum(g.Server.NetForTest(id).Catch) > 0, "drei genügen");
        g.Until(() => (boat.Flags & BoatFlags.NetGround) == 0 && boat.Load > 0, "es schleift nicht mehr, und der Fahrer sieht den Fang");
        g.Switch(id);
        Assert.True((g.Server.NetForTest(id).Flags & BoatFlags.NetGround) == 0, "am Galgen schleift nichts");
    }

    [Test]
    public static void FishInItsMouthAreCaught()
    {
        using var g = new Game();
        int id = g.Spawn();
        g.Board(id);
        g.Switch(id);
        var way = g.Rounds(0.3, 1.5).ToArray();
        Vec3d Behind(double x, double below, double z) => Boats.ToWorld(way[^1].Item1, way[^1].Item2, new Vec3d(x, Boats.Get(BoatKind.Trawler).Draft - below, z));
        int[] inside = [g.Server.SpawnFishForTest(FishKind.Perch, Behind(0.3, 0.6, BoatNet.Mouth), 1.4), g.Server.SpawnFishForTest(FishKind.Carp, Behind(-0.6, 0.9, BoatNet.Mouth + 0.3), 1)];
        int beside = g.Server.SpawnFishForTest(FishKind.Perch, Behind(3, 0.6, BoatNet.Mouth), 1), below = g.Server.SpawnFishForTest(FishKind.Perch, Behind(0, 2.6, BoatNet.Mouth), 1);
        double stock = g.Server.FishStockForTest(way[^1].Item1.X, way[^1].Item1.Z);
        g.Server.TowForTest(id, way);
        var left = g.Server.FishesForTest().Select(f => f.Id).ToHashSet();
        Assert.True(!left.Overlaps(inside), "beide sind aus dem Wasser verschwunden");
        Assert.True(left.Contains(beside) && left.Contains(below), "neben und unter dem Netz schwimmen sie weiter");
        var net = g.Server.NetForTest(id);
        Assert.True(net.Catch.Any(c => c.Id == Fishes.ItemOf(FishKind.Perch) && c.Extra == FishItems.Huge) && net.Catch.Any(c => c.Id == Fishes.ItemOf(FishKind.Carp) && c.Extra == FishItems.Medium),
            "sie liegen mit ihrer Größe im Netz");
        Assert.True(System.Math.Abs(net.Load - BoatNet.Load(net.Catch)) < 1e-9 && net.Load > 0, "und machen es voller");
        Assert.True(stock > 0.99, "der Bestand war voll");
    }

    [Test]
    public static void ANetCostsNextToNothing()
    {
        using var g = new Game();
        int id = g.Spawn();
        g.Board(id);
        g.Switch(id);
        for (int i = 0; i < 20; i++) g.Server.SpawnFishForTest(FishKind.Perch, g.On(-15 + i, -22) with { Y = g.Surface - 2 }, 1);
        g.Server.TowForTest(id, g.Rounds(0.36, 400)); // warmlaufen
        g.Server.PassDaysForTest(9);
        g.Server.FillNetForTest(id);
        var (_, cost) = g.Server.TowForTest(id, g.Rounds(0.36, 400));
        var (_, still) = g.Server.TowForTest(id, Enumerable.Repeat(g.Rounds(0.36, 0).First(), 4000));
        Assert.True(cost < 0.04 && still < 0.005, $"in Fahrt {cost * 1000:0.0} µs, im Stand {still * 1000:0.0} µs je Takt");
    }
}
