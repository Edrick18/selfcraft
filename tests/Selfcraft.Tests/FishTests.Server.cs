using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static partial class FishTests
{
    /// <summary>Ein Server mit Anna. Die Fische laufen in den Prüfungen Takt für Takt ohne Uhr (<see cref="GameServer.TickFishesForTest"/>).</summary>
    private sealed class Waterside : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> Events = [];

        public Waterside(bool spawn = false, int view = 2)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = Seed, ViewDistance = view, Admins = ["Anna"], SpawnCreatures = spawn,
                Settings = new WorldSettings { CreatureHostility = CreatureHostility.Off },
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Until(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
        }

        public void Pump() => Anna.Poll(Events.Add);

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, Pump, what, ms);

        /// <summary>
        /// Ein Becken hoch über dem Start, damit nichts dazwischensteht: Steinkasten, innen <paramref name="water"/> (innere Maße). Gibt die Ecke
        /// der untersten Wasserschicht zurück.
        /// </summary>
        public BlockPos Pool(int wide, int deep, int length, Func<int, int, int, bool>? water = null, int dx = 0, int up = 12)
        {
            var from = Feet.Offset(dx, up, 0);
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= wide; x++)
            for (int z = -1; z <= length; z++)
            for (int y = -1; y <= deep; y++)
            {
                bool inside = x >= 0 && x < wide && z >= 0 && z < length && y >= 0 && y < deep && (water?.Invoke(x, y, z) ?? true);
                blocks.Add((from.Offset(x, y, z), inside ? BlockIds.Water : y == deep && x >= 0 && x < wide && z >= 0 && z < length ? BlockIds.Air : BlockIds.Stone));
            }
            Set([.. blocks]);
            return from;
        }

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Until(() => blocks.All(b => Anna.World.GetBlock(b.Pos) == b.Id), "Blöcke stehen", 40000);
        }

        /// <summary>Anna schwebt oder schwimmt genau hier (der Server glaubt es ihr, sie ist Verwalterin).</summary>
        public void Go(Vec3d at)
        {
            string reply = Server.RunCommand(FormattableString.Invariant($"/tp {at.X:0.00} {at.Y:0.00} {at.Z:0.00} Anna"));
            Assert.True(reply.Contains("ist jetzt bei"), $"versetzt: {reply}");
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>Sammelt über viele Takte jeden Verstoß: Fisch außerhalb des Wassers oder mit dem Körper in Blöcken.</summary>
    private static List<string> Watch(GameServer server, int ticks, Func<FishView, bool>? roomy = null, Action<FishView[]>? each = null)
    {
        var wrong = new List<string>();
        int tick = 0;
        server.TickFishesForTest(ticks, (all, world) =>
        {
            tick++;
            foreach (var f in all)
            {
                var (half, high) = FishHabitat.Extent(Fishes.Get(f.Kind), f.Size);
                if (!Waters.Contains(world, f.At)) wrong.Add($"Takt {tick}: {f.Kind} {f.At} nicht im Wasser");
                else if ((roomy?.Invoke(f) ?? true) && !FishHabitat.Fits(world, f.At, half - 1e-6, high - 1e-6)) wrong.Add($"Takt {tick}: {f.Kind} {f.At} steckt fest oder ragt heraus");
            }
            each?.Invoke(all);
        });
        return wrong;
    }

    [Test]
    public static void FishNeverLeaveTheWaterNorEnterBlocks()
    {
        using var g = new Waterside();
        // Ein verwinkeltes Gewässer: Teich, ein Block breiter Graben, zweite Kammer mit Pfeiler und Stufe
        bool Water(int x, int y, int z) => x < 5 || x is >= 5 and < 11 && z == 3 && y > 0 || x >= 11 && !(x == 14 && z == 4) && !(x > 15 && y == 0);
        var at = g.Pool(18, 4, 8, Water);
        g.Go(at.Center + new Vec3d(4, 30, 4)); // weit oben, stört niemanden
        var start = new Dictionary<int, Vec3d>();
        void Put(FishKind kind, double x, double y, double z, double size = 1, int shoal = 0)
        {
            var p = new Vec3d(at.X + x, at.Y + y, at.Z + z);
            start[g.Server.SpawnFishForTest(kind, p, size, shoal)] = p;
        }
        foreach (var def in Fishes.All) Put(def.Kind, 2.5, 1.5, 4, def.Kind == FishKind.Catfish ? 1.5 : 1.2);
        for (int i = 0; i < 6; i++) Put(FishKind.Herring, 13, 2, 2 + i * 0.3, 0.9, 77);
        var far = new Dictionary<int, double>();
        // Zehn Minuten; wer den Graben findet, ist Zufall, deshalb bis zu fünfmal so lange, bis genug hindurch sind
        for (int round = 0; round < 5 && far.Values.Count(d => d > 8) < 3; round++)
        {
            var wrong = Watch(g.Server, 12000, each: all =>
            {
                foreach (var f in all) far[f.Id] = System.Math.Max(far.GetValueOrDefault(f.Id), (f.At - start[f.Id]).Length);
            });
            Assert.True(wrong.Count == 0, $"{wrong.Count} Verstöße, zuerst {string.Join("; ", wrong.Take(3))}");
        }
        Assert.Equal(Fishes.All.Length + 6, g.Server.FishesForTest().Length, "alle leben noch");
        Assert.True(far.Values.Min() > 1, $"alle schwimmen umher: am wenigsten {far.Values.Min():0.0} Blöcke");
        Assert.True(far.Values.Count(d => d > 8) >= 3, "kleine Fische finden durch den engen Graben");
    }

    [Test]
    public static void ShoalsKeepTogether()
    {
        using var g = new Waterside();
        var at = g.Pool(26, 5, 26);
        g.Go(at.Center + new Vec3d(13, 30, 13));
        for (int i = 0; i < 9; i++) g.Server.SpawnFishForTest(FishKind.Herring, new Vec3d(at.X + 13 + i % 3, at.Y + 2.5, at.Z + 13 + i / 3), 1, 5);
        double spread = 0, travelled = 0;
        Vec3d? last = null;
        int looks = 0, tick = 0, aligned = 0;
        g.Server.TickFishesForTest(3000, (all, _) =>
        {
            if (++tick < 100) return;
            var mid = all.Aggregate(Vec3d.Zero, (sum, f) => sum + f.At) * (1.0 / all.Length);
            if (last is { } l) travelled += (mid - l).Length;
            last = mid;
            spread += all.Average(f => (f.At - mid).Length);
            double c = all.Average(f => System.Math.Cos(f.Yaw)), s = all.Average(f => System.Math.Sin(f.Yaw));
            if (System.Math.Sqrt(c * c + s * s) > 0.7) aligned++;
            looks++;
        });
        spread /= looks;
        Console.WriteLine($"      Schwarm: im Mittel {spread:0.00} Blöcke um die Mitte, {travelled:0} Blöcke weit gezogen, {100.0 * aligned / looks:0} % der Zeit gleich ausgerichtet");
        Assert.True(spread < 1.8, $"der Schwarm hält zusammen: {spread:0.00}");
        Assert.True(travelled > 25, $"und zieht umher: {travelled:0}");
        Assert.True(aligned > looks * 0.6, "meist schwimmen alle in dieselbe Richtung");
    }

    [Test]
    public static void FishFleeFromSwimmersAndVanishingBlocks()
    {
        using var g = new Waterside();
        var at = g.Pool(26, 4, 12);
        g.Go(new Vec3d(at.X + 40, at.Y + 20, at.Z + 5));
        var home = new Vec3d(at.X + 8, at.Y + 1.5, at.Z + 6);
        int[] ids = [.. Enumerable.Range(0, 4).Select(i => g.Server.SpawnFishForTest(FishKind.Perch, home + new Vec3d(i * 0.6, 0, 0), 1, 3))];
        double Nearest(Vec3d from) => g.Server.FishesForTest().Min(f => (f.At - from).Length);
        g.Server.TickFishesForTest(20);
        Assert.True(g.Server.FishesForTest().All(f => f.Mood == "Roam"), "ungestört schwimmen sie umher");

        // Am Ufer (auf dem Rand) stört niemand, im Wasser schon
        var fish = g.Server.FishesForTest()[0].At;
        g.Go(new Vec3d(fish.X, at.Y + 4.2, at.Z - 0.5));
        g.Until(() => (g.Server.PositionForTest("Anna")!.Value - new Vec3d(fish.X, at.Y + 4.2, at.Z - 0.5)).Length < 1.5, "Anna am Ufer");
        fish = g.Server.FishesForTest()[0].At;
        var inside = new Vec3d(fish.X, at.Y + 1, fish.Z);
        g.Go(inside);
        g.Server.TickFishesForTest(4);
        Assert.True(g.Server.FishesForTest().Any(f => f.Mood == "Flee"), "im Wasser fliehen sie");
        Assert.Equal(4, g.Server.FishesForTest().Count(f => f.Mood == "Flee"), "der ganze Schwarm flieht mit");
        var wrong = Watch(g.Server, 60);
        Assert.True(wrong.Count == 0, $"auch auf der Flucht bleiben sie im Wasser: {wrong.FirstOrDefault()}");
        var anna = g.Server.PositionForTest("Anna")!.Value;
        Assert.True(Nearest(anna) > 2.5, $"nach drei Sekunden sind alle weg: {Nearest(anna):0.0}");

        // Ein Block, der neben ihm in der Wand verschwindet; weit weg stört das niemanden
        g.Go(new Vec3d(at.X + 40, at.Y + 20, at.Z + 5));
        g.Server.TickFishesForTest(200);
        Assert.True(g.Server.FishesForTest().All(f => f.Mood == "Roam"), "sie beruhigen sich");
        g.Server.RemoveFishesForTest();
        int close = g.Server.SpawnFishForTest(FishKind.Perch, new Vec3d(at.X + 4.5, at.Y + 1.5, at.Z + 1.5)), distant = g.Server.SpawnFishForTest(FishKind.Perch, new Vec3d(at.X + 22.5, at.Y + 1.5, at.Z + 6));
        g.Server.SetBlocks((at.Offset(4, 1, -1), BlockIds.Air));
        string MoodOf(int id) => g.Server.FishesForTest().Single(f => f.Id == id).Mood;
        Assert.Equal("Flee", MoodOf(close), "ein Block verschwindet daneben: Flucht");
        Assert.Equal("Roam", MoodOf(distant), "weit weg merkt es keiner");
    }

    /// <summary>Jemand taucht mitten in einen Schwarm, überall im Teich, auch zwischen Fisch und Ufer: Keiner bleibt bei ihm hängen, und keiner kehrt durch ihn hindurch zurück.</summary>
    [Test]
    public static void DivingIntoAShoalScattersIt()
    {
        using var g = new Waterside();
        const int Deep = 7;
        // Stufen am Ufer und ein unebener Grund, wie in einem gegrabenen Teich
        var at = g.Pool(25, Deep, 25, (x, y, z) => y >= Deep - System.Math.Min(6, 3 + System.Math.Min(System.Math.Min(x, 24 - x), System.Math.Min(z, 24 - z))) + ((x * 7 + z * 13 & 7) == 0 ? 1 : 0));
        var rng = new Random(5);
        int dived = 0;
        double nearest = double.MaxValue;
        for (int k = 0; k < 60; k++)
        {
            g.Server.RemoveFishesForTest();
            g.Go(new Vec3d(at.X + 40, at.Y + 20, at.Z + 5));
            double sx = 3 + rng.NextDouble() * 19, sz = 3 + rng.NextDouble() * 19;
            for (int i = 0; i < 9; i++) g.Server.SpawnFishForTest(FishKind.Herring, new Vec3d(at.X + sx - 0.5 + i % 3 * 0.5, at.Y + Deep - 1.6, at.Z + sz - 0.5 + i / 3 * 0.5), 1, 77);
            g.Server.TickFishesForTest(80);
            var fish = g.Server.FishesForTest()[rng.Next(9)].At;
            Vec3d me = default;
            bool room = false;
            for (int i = 0; i < 60 && !room; i++)
            {
                double a = rng.NextDouble() * System.Math.Tau, r = rng.NextDouble() * 3;
                me = fish + new Vec3d(System.Math.Cos(a) * r, -1.6 + rng.NextDouble(), System.Math.Sin(a) * r);
                room = new[] { 0.05, 0.8, 1.7 }.All(h => g.Anna.World.GetBlock((me + new Vec3d(0, h, 0)).ToBlockPos()) == BlockIds.Water);
            }
            if (!room) continue;
            dived++;
            g.Go(me);
            int tick = 0;
            var away = new HashSet<int>();
            g.Server.TickFishesForTest(160, (all, _) =>
            {
                if (++tick < 30) return; // anderthalb Sekunden, um wegzukommen
                foreach (var f in all)
                {
                    double far = (f.At - (me with { Y = System.Math.Clamp(f.At.Y, me.Y, me.Y + 1.6) })).Length;
                    // Wer in der flachen Ecke hinter dem Taucher sitzt, zögert erst und schlüpft dann an ihm vorbei: Er hat drei Sekunden
                    if (far > 3) away.Add(f.Id);
                    if (tick >= 60 || away.Contains(f.Id)) nearest = System.Math.Min(nearest, far);
                }
            });
        }
        Assert.True(dived > 40, $"oft genug getaucht: {dived}");
        Assert.True(nearest > 2.5, $"jeder Fisch kommt weg und bleibt es: {nearest:0.0}");
    }

    [Test]
    public static void ByDayFishFillEveryDepthAndAtNightTheyGoDeeper()
    {
        using var g = new Waterside();
        const int Deep = 9;
        var at = g.Pool(24, Deep, 24);
        g.Go(at.Center + new Vec3d(13, 30, 13));
        double top = at.Y + Deep - 0.12; // Wasser steht nicht ganz bis zum Rand
        (double Shallow, double Middle) Shares(FishKind kind, string hour)
        {
            Assert.True(g.Server.RunCommand($"/zeit {hour}").Length > 0, "Uhr gestellt");
            g.Server.RemoveFishesForTest();
            for (int i = 0; i < 20; i++) g.Server.SpawnFishForTest(kind, new Vec3d(at.X + 4 + i % 5 * 4, at.Y + 4, at.Z + 4 + i / 5 * 5));
            int seen = 0, shallow = 0, middle = 0, tick = 0;
            g.Server.TickFishesForTest(6000, (all, _) =>
            {
                if (++tick < 600) return;
                seen += all.Length;
                shallow += all.Count(f => top - f.At.Y <= 1.9);
                middle += all.Count(f => top - f.At.Y is > 1.9 and < 6.5);
            });
            return ((double)shallow / seen, (double)middle / seen);
        }
        double Shallow(FishKind kind, string hour) => Shares(kind, hour).Shallow;
        foreach (var kind in new[] { FishKind.Herring, FishKind.Perch, FishKind.Trout, FishKind.Carp })
        {
            var (day, middle) = Shares(kind, "12");
            Assert.True(day > 0.24, $"{kind}: am Tag sieht man viele vom Ufer aus: {day:0.00}");
            Assert.True(middle > 0.15, $"{kind}: und der Taucher hat welche in halber Höhe: {middle:0.00}");
        }
        double noon = Shallow(FishKind.Perch, "12"), night = Shallow(FishKind.Perch, "0");
        Assert.True(night < noon * 0.75, $"nachts steht der Barsch tiefer: {night:0.00} gegen {noon:0.00}");
        Assert.True(Shallow(FishKind.Catfish, "12") < 0.1, "der Wels bleibt am Grund");
    }

    [Test]
    public static void FishFleeFromAMovingBoat()
    {
        using var g = new Waterside();
        var at = g.Pool(14, 4, 14);
        g.Go(new Vec3d(at.X + 40, at.Y + 20, at.Z + 5));
        g.Server.SpawnFishForTest(FishKind.Perch, new Vec3d(at.X + 7, at.Y + 2.5, at.Z + 7));
        var boat = g.Server.SpawnBoatForFishTest(BoatKind.Raft, new Vec3d(at.X + 7, at.Y + 3.8, at.Z + 5));
        g.Server.TickFishesForTest(12);
        Assert.Equal("Roam", g.Server.FishesForTest()[0].Mood, "ein Boot, das still liegt, stört nicht");
        g.Server.TickFishesForTest(12, (_, _) => boat.Move(new Vec3d(0, 0, 0.1)));
        Assert.Equal("Flee", g.Server.FishesForTest()[0].Mood, "ein fahrendes schon");
    }

    [Test]
    public static void WithoutWaterAFishDiesAsAnItem()
    {
        using var g = new Waterside();
        var at = g.Pool(5, 3, 5);
        g.Go(at.Center + new Vec3d(2, 30, 2));
        int id = g.Server.SpawnFishForTest(FishKind.Trout, new Vec3d(at.X + 2.5, at.Y + 1.5, at.Z + 2.5), 1.2);
        // Eis obenauf: er lebt darunter weiter
        g.Set([.. from x in Enumerable.Range(0, 5) from z in Enumerable.Range(0, 5) select (at.Offset(x, 2, z), BlockIds.Ice)]);
        var wrong = Watch(g.Server, 1200);
        Assert.True(wrong.Count == 0 && g.Server.FishesForTest().Length == 1, $"unter Eis lebt er weiter: {wrong.FirstOrDefault()}");
        // Ein Block genau auf ihn: er weicht aus
        var there = g.Server.FishesForTest()[0].At.ToBlockPos();
        g.Set((there, BlockIds.Stone));
        g.Server.TickFishesForTest(20);
        var fish = g.Server.FishesForTest().Single();
        Assert.True(fish.At.ToBlockPos() != there && Waters.Contains(g.Anna.World, fish.At), "vor einem gesetzten Block rettet er sich");
        // Das Wasser weg
        g.Set([.. from x in Enumerable.Range(0, 5) from y in Enumerable.Range(0, 2) from z in Enumerable.Range(0, 5) select (at.Offset(x, y, z), BlockIds.Air)]);
        var seen = new List<double>();
        g.Server.TickFishesForTest(100, (all, _) => { if (all.Length > 0) seen.Add(all[0].At.Y); });
        Assert.True(g.Server.FishesForTest().Length == 1, "nach fünf Sekunden zappelt er noch");
        // Gezählt wird erst, wenn er liegt: Das Fallen aus dem verschwundenen Wasser ist kein Zappeln
        double floor = seen.Min();
        var lying = seen.SkipWhile(y => y > floor + 0.02).ToList();
        Assert.True(lying.Max() - floor > 0.3, $"er zappelt sichtbar: {lying.Max() - floor:0.00} Blöcke hoch");
        int hops = lying.Zip(lying.Skip(1)).Count(p => p.First <= floor + 0.02 && p.Second > floor + 0.02);
        Assert.True(hops >= 3, $"immer wieder: {hops} Mal");
        g.Server.TickFishesForTest(40);
        Assert.Equal(0, g.Server.FishesForTest().Length, "danach ist er verendet");
        g.Until(() => g.Events.OfType<ClientEvent.EntityAdded>().Any(e => e.Entity.Kind == EntityKind.Item && e.Entity.ItemId == Fishes.ItemOf(FishKind.Trout)), "er liegt als Gegenstand da");
    }

    // ---------------- Erscheinen ----------------

    private static (GameServer Server, BlockPos Lake) AtTheLake(Waterside g, FishWater wanted)
    {
        var gen = new TerrainGenerator(Seed) { MeanTemperature = g.Server.Climate.MeanTemperature };
        var (x, z) = Around(24, 80).First(p =>
        {
            int hits = 0;
            for (int dz = -24; dz <= 24; dz += 12)
            for (int dx = -24; dx <= 24; dx += 12)
            {
                var a = gen.GroundAt(p.X + dx, p.Z + dz);
                if (!a.Flooded || a.Water - a.Height < 4) continue;
                bool river = a.Water == Sea && gen.IsRiver(p.X + dx, p.Z + dz);
                if (wanted == FishWater.Lake ? a.Water > Sea : wanted == FishWater.Sea && a.Water == Sea && !river) hits++;
            }
            return hits >= (wanted == FishWater.Sea ? 20 : 5);
        });
        var feet = new BlockPos(x, System.Math.Max(gen.GroundAt(x, z).Height, gen.GroundAt(x, z).Water) + 12, z);
        g.Go(feet.Center);
        g.Until(() => new[] { -48, 0, 48 }.All(dx => new[] { -48, 0, 48 }.All(dz => g.Anna.World.IsLoaded(feet.X + dx, feet.Y - 12, feet.Z + dz)
            && g.Anna.World.IsLoaded(feet.X + dx, feet.Y - 24, feet.Z + dz))), "Gewässer geladen", 60000);
        return (g.Server, feet);
    }

    [Test]
    public static void FishAppearOnlyWhereTheyCanLive()
    {
        using var g = new Waterside(view: 4);
        foreach (var wanted in new[] { FishWater.Lake, FishWater.Sea })
        {
            var (server, feet) = AtTheLake(g, wanted);
            var gen = new TerrainGenerator(Seed) { MeanTemperature = server.Climate.MeanTemperature };
            int all = 0, shoals = 0;
            var kinds = new HashSet<FishKind>();
            for (int round = 0; round < 8; round++)
            {
                server.RemoveFishesForTest();
                server.SpawnFishesForTest(60);
                var fishes = server.FishesForTest();
                int near = fishes.Count(f => (f.At - feet.Center) is var d && d.X * d.X + d.Z * d.Z < 55 * 55);
                Assert.True(near <= GameServer.FishPerPlayer, $"höchstens {GameServer.FishPerPlayer}: {near}");
                foreach (var f in fishes)
                {
                    var def = Fishes.Get(f.Kind);
                    var (half, high) = FishHabitat.Extent(def, f.Size);
                    Assert.True(FishHabitat.Fits(g.Anna.World, f.At, half, high), $"{wanted}: {f.Kind} erscheint frei im Wasser, {f.At}");
                    double d = System.Math.Sqrt(System.Math.Pow(f.At.X - feet.X, 2) + System.Math.Pow(f.At.Z - feet.Z, 2));
                    Assert.True(d > 6, $"nicht direkt vor der Nase: {d:0.0}");
                    double t = server.Climate.MeanTemperature((int)f.At.X, (int)f.At.Z);
                    Assert.True(t >= def.MinTemp - 0.5 && t <= def.MaxTemp + 0.5, $"{f.Kind} bei {t:0.0} °C");
                    kinds.Add(f.Kind);
                }
                all += fishes.Length;
                shoals += fishes.Where(f => f.Shoal != 0).Select(f => f.Shoal).Distinct().Count();
            }
            Console.WriteLine($"      {wanted}: im Mittel {all / 8.0:0.0} Fische, {shoals / 8.0:0.0} Schwärme, {string.Join(", ", kinds)}");
            Assert.True(all >= 8 * 5 && shoals >= 4, $"{wanted}: das Wasser ist belebt, {all} Fische, {shoals} Schwärme in acht Runden");
            Assert.True(!kinds.Contains(FishKind.CaveFish), "keine Höhlenfische am Himmel");
            var wrong = Watch(server, 1200);
            Assert.True(wrong.Count == 0, $"{wanted}: {wrong.Count} Verstöße, {wrong.FirstOrDefault()}");
        }
        // Weit weg verschwinden sie wieder
        g.Go(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5));
        g.Until(() => (g.Server.PositionForTest("Anna")!.Value - new Vec3d(g.Feet.X, g.Feet.Y, g.Feet.Z)).Length < 5, "wieder am Start");
        g.Server.TickFishesForTest(40);
        Assert.Equal(0, g.Server.FishesForTest().Length, "weit weg verschwinden sie");
    }

    /// <summary>Tümpel, in denen für andere Fische zu wenig Wasser steht: Ein paar Elritzen leben dort, und beißen wollen sie kaum.</summary>
    [Test]
    public static void MinnowsLiveInPuddles()
    {
        using var g = new Waterside(view: 4);
        var gen = new TerrainGenerator(Seed) { MeanTemperature = g.Server.Climate.MeanTemperature };
        var made = new Made(gen);
        var minnow = Fishes.Get(FishKind.Minnow);
        var puddle = Around(11, 120).Select(p => (p.X, Y: gen.GroundAt(p.X, p.Z), p.Z)).Where(p => p.Y is { Flooded: true } y && y.Water - y.Height <= 2)
            .Select(p => new BlockPos(p.X, p.Y.Water, p.Z)).First(p => FishHabitat.WaterAt(gen, made, p.X, p.Y, p.Z) == FishWater.Lake
                && gen.MeanTemperature(p.X, p.Z) > minnow.MinTemp && gen.MeanTemperature(p.X, p.Z) < minnow.MaxTemp
                && FishHabitat.Area(made, p.X, p.Y, p.Z) < FishHabitat.SmallestArea && FishHabitat.Area(made, p.X, p.Y, p.Z, FishHabitat.WideWater, shallow: true) is >= 24 and < FishHabitat.WideWater);
        g.Go(puddle.Center + new Vec3d(0, 14, -17)); // sie erscheinen nur hinter ihrem Rücken: Drehung 0 sieht nach −Z
        g.Until(() => new[] { -24, 0, 24 }.All(dx => new[] { -24, 0, 24 }.All(dz => g.Anna.World.IsLoaded(puddle.X + dx, puddle.Y, puddle.Z + dz))), "Tümpel geladen", 60000);
        // im Umkreis kann ein größerer Teich liegen: gezählt wird, was in zu kleinem Wasser schwimmt
        FishView[] InPuddle() => [.. g.Server.FishesForTest().Where(f => (f.At - puddle.Center) is var d && d.X * d.X + d.Z * d.Z < 14 * 14
            && FishHabitat.Area(made, (int)System.Math.Floor(f.At.X), puddle.Y, (int)System.Math.Floor(f.At.Z)) < FishHabitat.SmallestArea)];
        g.Server.RemoveFishesForTest();
        for (int i = 0; i < 40 && InPuddle().Length == 0; i++) g.Server.SpawnFishesForTest(60);
        Assert.True(InPuddle().Length is >= 1 and <= 2 * FishHabitat.MostMinnows, $"Elritzen im Tümpel: {InPuddle().Length}");
        Assert.True(InPuddle().Count(f => f.Kind == FishKind.Minnow) * 2 > InPuddle().Length, $"fast nur Elritzen, andere verirren sich höchstens an den Rand: {string.Join(", ", InPuddle().Select(f => f.Kind).Distinct())}");
        var wrong = Watch(g.Server, 1200);
        Assert.True(wrong.Count == 0, $"{wrong.Count} Verstöße, {wrong.FirstOrDefault()}");
    }

    [Test]
    public static void ASmallPondHoldsAFewFishAndNoneWhenSwitchedOff()
    {
        using var g = new Waterside(spawn: true);
        var at = g.Pool(5, 3, 5);
        g.Go(new Vec3d(at.X + 2, at.Y + 4, at.Z - 16)); // die Fische erscheinen nur hinter ihrem Rücken: Drehung 0 sieht nach −Z
        g.Until(() => (g.Server.PositionForTest("Anna")!.Value - at.Center).Length < 20, "Anna in der Nähe");
        g.Server.RemoveFishesForTest();
        g.Server.SpawnFishesForTest(4000);
        FishView[] InPond() => [.. g.Server.FishesForTest().Where(f => f.At.Y > at.Y - 0.5 && System.Math.Abs(f.At.X - at.X) < 8 && System.Math.Abs(f.At.Z - at.Z) < 8)];
        Assert.True(InPond().Length is >= 1 and <= 3, $"im Teich aus 25 Flächen leben höchstens drei: {InPond().Length}");
        Assert.True(InPond().All(f => FishHabitat.Suits(Fishes.Get(f.Kind), FishWater.Lake, g.Server.Climate.MeanTemperature(at.X, at.Z), 3, 25)), "nur Arten, die hier Platz haben");
        Assert.True(GameServer.FishPerPlayer > 0 && GameServer.AnimalsPerPlayer == 14, "eigene Obergrenze, die der Landtiere bleibt");

        using var off = new Waterside(spawn: false, view: 4);
        var (server, _) = AtTheLake(off, FishWater.Lake);
        server.TickFishesForTest(2400);
        Assert.Equal(0, server.FishesForTest().Length, "abgeschaltet erscheinen auch keine Fische");
    }

    // ---------------- Schnittstelle zur Angel ----------------

    [Test]
    public static void TheRodFindsHoldsAndCatchesFish()
    {
        using var g = new Waterside();
        var at = g.Pool(16, 4, 8, (x, _, _) => x != 10); // ab 11 eine abgetrennte Kammer
        g.Go(at.Center + new Vec3d(4, 30, 4));
        g.Server.RunCommand("/zeit 12");
        var bait = new Vec3d(at.X + 5.5, at.Y + 2.5, at.Z + 4.5);
        int beyond = g.Server.SpawnFishForTest(FishKind.Perch, new Vec3d(at.X + 13, at.Y + 2, at.Z + 4));
        int Bites(BaitKind kind, int seconds, int every = 20)
        {
            int[] ids = g.Server.BitesForTest(bait, 12, kind, seconds * 20, every);
            Assert.True(!ids.Contains(beyond), "durch die Wand kommt keiner");
            return ids.Length;
        }
        Assert.Equal(0, Bites(BaitKind.Worm, 60), "der Barsch hinter der Wand kommt nicht");
        int perch = g.Server.SpawnFishForTest(FishKind.Perch, new Vec3d(at.X + 3, at.Y + 2, at.Z + 4), 1.2);
        int liked = Bites(BaitKind.Worm, 300), other = Bites(BaitKind.Dough, 300), bare = Bites(BaitKind.None, 300);
        Assert.True(liked is > 60 and < 160, $"Wurm: {liked}");
        Assert.True(other < liked / 2 && other > 5 && bare < other, $"Teig {other}, blank {bare}");
        // Öfter fragen bringt nicht mehr Bisse
        int often = Bites(BaitKind.Worm, 300, every: 1);
        Assert.True(often is > 60 and < 160, $"zwanzigmal je Sekunde gefragt: {often}");
        Assert.True(g.Server.FishForTest(bait + new Vec3d(0, 0, 200), 12, BaitKind.Worm) is null, "zu weit weg");

        // Die Angel führt: er schwimmt zum Köder und bleibt im Wasser, auch wenn sie ihn an Land ziehen will
        int anna = g.Anna.PlayerId;
        g.Server.LureFishForTest(perch, anna, bait, 1.2, hooked: false);
        g.Server.TickFishesForTest(200);
        var fish = g.Server.FishesForTest().Single(f => f.Id == perch);
        Assert.True((fish.At - bait).Length < 0.4 && fish.Mood == "Curious" && fish.LuredBy == anna, $"am Köder: {(fish.At - bait).Length:0.00}");
        Assert.True(g.Server.FishForTest(bait, 12, BaitKind.Worm) is null, "belegt ist belegt");
        g.Server.LureFishForTest(perch, anna, bait + new Vec3d(0, 4, 20), 3, hooked: true);
        var wrong = Watch(g.Server, 200);
        Assert.True(wrong.Count == 0, $"am Haken bleibt er im Wasser: {wrong.FirstOrDefault()}");
        fish = g.Server.FishesForTest().Single(f => f.Id == perch);
        Assert.True(fish.At.Z > at.Z + 7 && fish.Mood == "Hooked", $"er wird bis an die Wand gezogen: {fish.At.Z - at.Z:0.0}");

        // Freigeben: erschreckt flieht er, sonst schwimmt er weiter
        g.Server.ReleaseFishForTest(perch, scared: true);
        fish = g.Server.FishesForTest().Single(f => f.Id == perch);
        Assert.True(fish.Mood == "Flee" && fish.LuredBy is null, "erschreckt flieht er");
        g.Server.TickFishesForTest(200);
        Assert.Equal("Roam", g.Server.FishesForTest().Single(f => f.Id == perch).Mood, "und beruhigt sich");
        g.Server.LureFishForTest(perch, 9999, bait, 1, hooked: false);
        g.Server.TickFishesForTest(8);
        Assert.True(g.Server.FishesForTest().Single(f => f.Id == perch).LuredBy is null, "ist der Angler weg, ist der Fisch frei");

        // Fangen
        var item = g.Server.CatchFishForTest(perch);
        Assert.Equal(new ItemStack(Fishes.ItemOf(FishKind.Perch), 1, 0, FishItems.Big), item, "ein großer Barsch");
        Assert.True(g.Server.FishesForTest().All(f => f.Id != perch), "aus der Welt");
        Assert.True(g.Server.CatchFishForTest(perch).IsEmpty, "nur einmal");
    }

    /// <summary>
    /// Mit Speer, Messer und Faust trifft man Fische wie in Vintage Story: kleine sterben am ersten Stich, ein Wels hält mehrere aus und flieht. Der
    /// Fang treibt nach oben, und der Platz wird dadurch leerer wie beim Angeln.
    /// </summary>
    [Test]
    public static void WeaponsKillFish()
    {
        using var g = new Waterside();
        var at = g.Pool(3, 3, 3);
        g.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.FlintSpear, 1));
        g.Until(() => g.Anna.Inventory[0].Id == ItemIds.FlintSpear, "Speer");
        g.Anna.SelectSlot(0);
        g.Go(at.Center + new Vec3d(1, 3, 1));
        g.Until(() => g.Server.PositionForTest("Anna") is { } p && (p - at.Center).Length < 6, "am Becken");
        int Spawn(FishKind kind, double size = 1)
        {
            int id = g.Server.SpawnFishForTest(kind, new Vec3d(at.X + 1.5, at.Y + 1.5, at.Z + 1.5), size);
            g.Until(() => g.Anna.Entities.ContainsKey(id), kind.ToString());
            return id;
        }
        void Stab(int id)
        {
            Assert.Eventually(() => { g.Anna.Attack(id); return g.Events.OfType<ClientEvent.EntityHurt>().Any(h => h.Id == id); }, () => { g.Pump(); Thread.Sleep(150); }, "getroffen", 8000);
            g.Events.Clear();
        }

        int roach = Spawn(FishKind.Roach);
        Stab(roach);
        Assert.True(g.Server.FishHealthForTest(roach) is null, "das Rotauge ist nach einem Stich tot");
        g.Until(() => g.Server.LooseItemCount(Fishes.ItemOf(FishKind.Roach)) + g.Anna.Inventory.CountOf(Fishes.ItemOf(FishKind.Roach)) == 1, "es liegt als Gegenstand da");
        g.Until(() => g.Anna.Inventory[0] is { Id: ItemIds.FlintSpear, Data: 1 }, "der Speer nutzt sich ab wie bei jedem Treffer");

        int wels = Spawn(FishKind.Catfish);
        Assert.Equal(12f, g.Server.FishHealthForTest(wels), "ein Wels hat so viel Leben wie in Vintage Story");
        Stab(wels);
        Assert.True(g.Server.FishHealthForTest(wels) is > 0 and < 12, "ein Stich reicht für den Wels nicht");
        Assert.Equal("Flee", g.Server.FishesForTest().Single(f => f.Id == wels).Mood, "er flieht");
        Assert.Eventually(() => { g.Anna.Attack(wels); return g.Server.FishHealthForTest(wels) is null; }, () => { g.Pump(); Thread.Sleep(150); }, "nach ein paar Stichen ist er tot", 30000);
        g.Until(() => g.Server.LooseItemCount(Fishes.ItemOf(FishKind.Catfish)) + g.Anna.Inventory.CountOf(Fishes.ItemOf(FishKind.Catfish)) == 1, "genau ein Wels");

        // Außer Reichweite geschieht nichts
        g.Go(at.Center + new Vec3d(1, 14, 1));
        g.Until(() => g.Server.PositionForTest("Anna") is { } p && p.Y > at.Y + 10, "weit oben");
        int far = Spawn(FishKind.Roach);
        g.Anna.Attack(far);
        g.Server.TickFishesForTest(5);
        Assert.Equal(2f, g.Server.FishHealthForTest(far), "zu weit weg");
    }

    /// <summary>Speer, Pfeil und Kugel treffen Fische im Flug; daneben geht der Schuss durchs Wasser.</summary>
    [Test]
    public static void ShotsHitFish()
    {
        using var g = new Waterside();
        var at = g.Pool(1, 1, 1);
        g.Go(at.Center + new Vec3d(0, 2.5, 0));
        g.Until(() => g.Server.PositionForTest("Anna") is { } p && (p - at.Center).Length < 4, "über dem Becken");
        int Spawn(FishKind kind)
        {
            int id = g.Server.SpawnFishForTest(kind, new Vec3d(at.X + 0.5, at.Y + 0.4, at.Z + 0.5));
            g.Until(() => g.Anna.Entities.ContainsKey(id), kind.ToString());
            return id;
        }
        void Shoot(ushort weapon, ushort ammo)
        {
            g.Server.ClearInventoryForTest("Anna");
            g.Server.SetSlotForTest("Anna", 0, new ItemStack(weapon, 1));
            if (ammo != 0) g.Server.SetSlotForTest("Anna", 1, new ItemStack(ammo, 4));
            g.Until(() => g.Anna.Inventory[0].Id == weapon && (ammo == 0 || g.Anna.Inventory[1].Id == ammo), "Waffe");
            g.Anna.SelectSlot(0);
            g.Anna.Shoot(false, 0, -1.55);
            var until = DateTime.UtcNow.AddSeconds(1.3);
            while (DateTime.UtcNow < until) { g.Pump(); Thread.Sleep(5); }
            g.Anna.Shoot(true, 0, -1.55);
        }
        foreach (var (weapon, ammo) in ((ushort, ushort)[])[(ItemIds.FlintSpear, 0), (ItemIds.SimpleBow, ItemIds.FlintArrow)])
        {
            int id = Spawn(FishKind.Roach);
            Shoot(weapon, ammo);
            g.Until(() => g.Server.FishHealthForTest(id) is null, $"{ItemRegistry.Get(weapon).Name} trifft das Rotauge");
        }
        g.Until(() => g.Server.LooseItemCount(Fishes.ItemOf(FishKind.Roach)) + g.Anna.Inventory.CountOf(Fishes.ItemOf(FishKind.Roach)) >= 1, "der Fang bleibt");
    }

    [Test]
    public static void FishHealthAndHitBoxes()
    {
        foreach (var (kind, health) in ((FishKind, float)[])[(FishKind.Minnow, 2), (FishKind.Roach, 2), (FishKind.Carp, 4), (FishKind.Pike, 6), (FishKind.Catfish, 12), (FishKind.Tuna, 12)])
            Assert.Equal(health, Fishes.Get(kind).Health, Fishes.Get(kind).Name);
        foreach (var def in Fishes.All)
        {
            var (half, high) = Fishes.HitBox(def, 1);
            Assert.True(half is >= 0.25 and <= 0.5 && high is >= 0.13 and <= 0.5, $"{def.Name}: {half:0.00} × {high:0.00}");
            Assert.True(Fishes.Hit(def, 1, new Vec3d(0, 0, 3), Vec3d.Zero, new Vec3d(0, 0, 1)) is > 2 and < 3, $"{def.Name}: getroffen");
            Assert.True(Fishes.Hit(def, 1, new Vec3d(0, 0, 3), new Vec3d(0, 1.2, 0), new Vec3d(0, 0, 1)) is null, $"{def.Name}: drüber weg");
        }
    }

    /// <summary>Ein Schaf in der Strömung treibt mit und rettet sich ans Ufer.</summary>
    [Test]
    public static void AnimalsSwimAshore()
    {
        using var g = new Waterside();
        var at = g.Pool(5, 3, 30);
        g.Server.SetBlocks([.. from x in Enumerable.Range(0, 5) from y in Enumerable.Range(0, 3) from z in Enumerable.Range(0, 30) select (at.Offset(x, y, z), Streams.Make(0, 1, true))]);
        g.Until(() => Streams.Is(g.Anna.World.GetBlock(at.Offset(4, 2, 29))), "der Bach zieht");
        g.Go(at.Center + new Vec3d(-1, 14, 14));
        int sheep = g.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Male, at.Center + new Vec3d(2, 2, 3));
        g.Until(() => g.Anna.Entities.TryGetValue(sheep, out var e) && e.Position.Z > at.Z + 5, "es treibt mit");
        g.Until(() => g.Anna.Entities.TryGetValue(sheep, out var e) && (e.Position.X < at.X || e.Position.X > at.X + 5) && e.Position.Y > at.Y + 2.9, "es steht am Ufer");
    }

    /// <summary>Wo mehr Fische schwimmen, beißt es nicht öfter: Um einen Köder sucht nur ein Teil von ihnen gerade nach Futter.</summary>
    [Test]
    public static void MoreFishDoNotBiteMoreOften()
    {
        using var g = new Waterside();
        var at = g.Pool(20, 5, 20);
        g.Go(at.Center + new Vec3d(4, 40, 4));
        g.Server.RunCommand("/zeit 12");
        var bait = new Vec3d(at.X + 10, at.Y + 2.5, at.Z + 10);
        int Bites(int fishes)
        {
            g.Server.RemoveFishesForTest();
            for (int i = 0; i < fishes; i++) g.Server.SpawnFishForTest(FishKind.Perch, new Vec3d(at.X + 6 + i % 6 * 1.5, at.Y + 2.5, at.Z + 6 + i / 6 * 1.5));
            return g.Server.BitesForTest(bait, 9, BaitKind.Worm, 12000, 1).Length;
        }
        int one = Bites(1), some = Bites(6), many = Bites(30);
        Console.WriteLine($"      Bisse in zehn Minuten: {one} bei einem Fisch, {some} bei sechs, {many} bei dreißig");
        Assert.True(some > one, $"mehrere beißen öfter als einer allein: {some} gegen {one}");
        Assert.True(many < some * 1.35 && many > some * 0.6, $"fünfmal so viele Fische geben nicht mehr Bisse: {many} gegen {some}");
    }

    /// <summary>Ein Hecht jagt kleine Fische: Sie stieben vor ihm davon, und gefressen wird keiner, sonst nähme der Bestand von selbst ab.</summary>
    [Test]
    public static void PikeChaseSmallFishAndEatNone()
    {
        // Wann er jagt, würfelt der Server. In 4800 gemessenen Runden von zehn Minuten in diesem Becken waren es im Mittel 8,5 Jagden (Streuung 3,8,
        // höchstens 25), in 0,85 % der Runden aber weniger als zwei. Darum sechs Runden mit jedes Mal neuen Fischen und derselben Grenze, zwei je Runde.
        // Die Runden sind unabhängig; die gemessene Verteilung sechsmal mit sich gefaltet gibt P(Summe < 12) = 1,2e-8. Wären die Runden mit weniger als
        // fünf Jagden in Wahrheit doppelt so häufig wie gemessen, wären es 7e-7, also immer noch weniger als 1 zu 1.000.000.
        const int Rounds = 6;
        using var g = new Waterside();
        var at = g.Pool(24, 6, 24);
        g.Go(at.Center + new Vec3d(4, 40, 4));
        int total = 0;
        double fastest = 0;
        for (int round = 0; round < Rounds; round++)
        {
            g.Server.RemoveFishesForTest();
            int pike = g.Server.SpawnFishForTest(FishKind.Pike, new Vec3d(at.X + 12, at.Y + 3, at.Z + 12));
            for (int i = 0; i < 12; i++) g.Server.SpawnFishForTest(FishKind.Herring, new Vec3d(at.X + 8 + i % 4, at.Y + 3, at.Z + 14 + i / 4), 1, 9);
            int hunts = 0;
            Vec3d? last = null;
            string mood = "Roam";
            var wrong = Watch(g.Server, 12000, each: all =>
            {
                var p = all.Single(f => f.Id == pike);
                if (last is { } l) fastest = System.Math.Max(fastest, (p.At - l).Length * GameServer.TicksPerSecond);
                last = p.At;
                string now = all.Any(f => f.Id != pike && f.Mood == "Flee") ? "Flee" : "Roam";
                if (now == "Flee" && mood == "Roam") hunts++;
                mood = now;
                Assert.Equal("Roam", p.Mood, "der Hecht selbst flieht nicht");
            });
            total += hunts;
            Assert.True(wrong.Count == 0, $"alle bleiben im Wasser: {wrong.FirstOrDefault()}");
            Assert.True(hunts < 60, $"in zehn Minuten jagt er nicht andauernd: {hunts}");
            Assert.Equal(13, g.Server.FishesForTest().Length, "gefressen wird keiner");
            Assert.True(g.Server.FishesForTest().Where(f => f.Id != pike).Select(f => f.Shoal).Distinct().Count() <= 5, "der Schwarm zerfällt nicht in lauter Einzelne");
        }
        Assert.True(total >= 2 * Rounds, $"in zehn Minuten jagt er einige Male, in {Rounds} mal zehn Minuten: {total}");
        Assert.True(fastest > Fishes.Get(FishKind.Pike).Swim * 2.5, $"und schießt dabei los: {fastest:0.0} Blöcke je Sekunde");
    }

    /// <summary>Wer weit weg ist, rechnet seltener, schwimmt aber genauso schnell und bleibt ebenso im Wasser.</summary>
    [Test]
    public static void DistantFishThinkLessButSwimAsFar()
    {
        using var g = new Waterside();
        var at = g.Pool(26, 5, 26);
        double Way(double away)
        {
            g.Server.RemoveFishesForTest();
            g.Go(new Vec3d(at.X + 13 + away, at.Y + 12, at.Z + 13));
            for (int i = 0; i < 12; i++) g.Server.SpawnFishForTest(FishKind.Trout, new Vec3d(at.X + 5 + i % 4 * 5, at.Y + 2.5, at.Z + 5 + i / 4 * 7));
            g.Server.TickFishesForTest(40);
            var last = g.Server.FishesForTest().ToDictionary(f => f.Id, f => f.At);
            double way = 0;
            int still = 0, tick = 0;
            var wrong = Watch(g.Server, 2400, each: all =>
            {
                tick++;
                foreach (var f in all)
                {
                    double step = (f.At - last[f.Id]).Length;
                    way += step;
                    if (step == 0) still++;
                    last[f.Id] = f.At;
                }
            });
            Assert.True(wrong.Count == 0, $"{away} Blöcke weit weg: {wrong.FirstOrDefault()}");
            Assert.True(away < 30 || still > tick * 12 * 0.7, $"weit weg ruhen sie in den meisten Takten: {(double)still / tick / 12:0.00}");
            return way / 12;
        }
        double near = Way(0), far = Way(48);
        Assert.True(far > near * 0.75 && far < near * 1.3, $"gleich weite Wege: {near:0} und {far:0} Blöcke");
    }

    // ---------------- Eigenheiten der Arten ----------------

    /// <summary>Flunder und Aal liegen am Tag still auf dem Grund und ziehen nur ab und zu ein Stück weiter; nachts ist der Aal unterwegs.</summary>
    [Test]
    public static void FlounderAndEelLieOnTheGround()
    {
        using var g = new Waterside();
        var at = g.Pool(20, 5, 20);
        g.Go(at.Center + new Vec3d(4, 40, 4));
        foreach (int hour in (int[])[12, 0])
        {
            g.Server.RunCommand($"/zeit {hour}");
            g.Server.RemoveFishesForTest();
            for (int i = 0; i < 6; i++) g.Server.SpawnFishForTest(i < 3 ? FishKind.Flounder : FishKind.Eel, new Vec3d(at.X + 4 + i * 2, at.Y + 2.5, at.Z + 10));
            g.Server.TickFishesForTest(400); // erst hinunter
            var (low, still, seen, last, first) = (new Dictionary<FishKind, int>(), new Dictionary<FishKind, int>(), 0, g.Server.FishesForTest().ToDictionary(f => f.Id), g.Server.FishesForTest());
            var wrong = Watch(g.Server, 6000, each: all =>
            {
                seen++;
                foreach (var f in all)
                {
                    var (_, high) = FishHabitat.Extent(Fishes.Get(f.Kind), f.Size);
                    if (f.At.Y - at.Y - high < 0.25) low[f.Kind] = low.GetValueOrDefault(f.Kind) + 1;
                    if ((f.At - last[f.Id].At).Length < 0.003) still[f.Kind] = still.GetValueOrDefault(f.Kind) + 1;
                    last[f.Id] = f;
                }
            });
            Assert.True(wrong.Count == 0, $"alle bleiben im Wasser: {wrong.FirstOrDefault()}");
            foreach (var kind in (FishKind[])[FishKind.Flounder, FishKind.Eel])
            {
                double down = low.GetValueOrDefault(kind) / (seen * 3.0), rest = still.GetValueOrDefault(kind) / (seen * 3.0);
                string what = $"{kind} um {hour} Uhr: {down:P0} am Grund, {rest:P0} still";
                if (kind == FishKind.Flounder || hour == 12) Assert.True(down > 0.9 && rest is > 0.4 and < 0.999, what);
                else Assert.True(rest < 0.4, what);
            }
            Assert.True(first.Count(f => (last[f.Id].At - f.At).Length > 1) >= 3, "sie ziehen weiter");
        }
    }

    /// <summary>Der Anemonenfisch bleibt bei seiner Anemone; schreckt ihn jemand, steckt er mitten darin.</summary>
    [Test]
    public static void AnemonefishStayAtTheirAnemone()
    {
        using var g = new Waterside();
        var at = g.Pool(20, 5, 20);
        var home = at.Offset(10, 0, 10);
        g.Set((home, BlockIds.SeaAnemone));
        g.Go(at.Center + new Vec3d(4, 40, 4));
        for (int i = 0; i < 3; i++) g.Server.SpawnFishForTest(FishKind.Anemonefish, home.Center + new Vec3d(i - 1, 1.2, 0.8));
        double far = 0, way = 0;
        var last = g.Server.FishesForTest().ToDictionary(f => f.Id, f => f.At);
        var wrong = Watch(g.Server, 6000, each: all =>
        {
            foreach (var f in all)
            {
                far = System.Math.Max(far, (f.At - home.Center).Length);
                way += (f.At - last[f.Id]).Length;
                last[f.Id] = f.At;
            }
        });
        Assert.True(wrong.Count == 0, $"alle bleiben im Wasser: {wrong.FirstOrDefault()}");
        Assert.True(far < FishWays.HomeRange + 1 && way > 30, $"höchstens {far:0.0} Blöcke fort, zusammen {way:0} Blöcke geschwommen");
        foreach (var f in g.Server.FishesForTest()) g.Server.ReleaseFishForTest(f.Id, scared: true);
        g.Server.TickFishesForTest(20);
        Assert.True(g.Server.FishesForTest().All(f => (f.At - home.Center).Length < 0.75), $"sie verstecken sich darin: {string.Join(", ", g.Server.FishesForTest().Select(f => (f.At - home.Center).Length.ToString("0.0")))}");
    }

    /// <summary>Makrelen und Thunfische stehen nie still, andere ruhen zwischendurch.</summary>
    [Test]
    public static void MackerelAndTunaNeverRest()
    {
        using var g = new Waterside();
        const int Wide = 28;
        var at = g.Pool(Wide, 8, Wide);
        g.Go(at.Center + new Vec3d(4, 40, 4));
        // Gezählt werden Pausen von einer Sekunde mitten im Becken; an der Wand muss auch ein Thunfisch wenden
        int Pauses(FishKind kind)
        {
            g.Server.RemoveFishesForTest();
            for (int i = 0; i < 4; i++) g.Server.SpawnFishForTest(kind, new Vec3d(at.X + 8 + i * 4, at.Y + 4, at.Z + 14), 1);
            g.Server.TickFishesForTest(100);
            var last = g.Server.FishesForTest().ToDictionary(f => f.Id, f => f.At);
            var still = last.Keys.ToDictionary(id => id, _ => 0);
            double slow = Fishes.Get(kind).Swim / GameServer.TicksPerSecond * 0.12;
            int pauses = 0;
            var wrong = Watch(g.Server, 4800, each: fishes =>
            {
                foreach (var f in fishes)
                {
                    bool open = System.Math.Min(System.Math.Min(f.At.X - at.X, at.X + Wide - f.At.X), System.Math.Min(f.At.Z - at.Z, at.Z + Wide - f.At.Z)) > 5;
                    still[f.Id] = open && (f.At - last[f.Id]).Length < slow ? still[f.Id] + 1 : 0;
                    if (still[f.Id] == GameServer.TicksPerSecond) pauses++;
                    last[f.Id] = f.At;
                }
            });
            Assert.True(wrong.Count == 0, $"{kind} bleibt im Wasser: {wrong.FirstOrDefault()}");
            return pauses;
        }
        int mackerel = Pauses(FishKind.Mackerel), tuna = Pauses(FishKind.Tuna), perch = Pauses(FishKind.Perch);
        Console.WriteLine($"      Pausen in 4 Minuten: Makrele {mackerel}, Thunfisch {tuna}, Barsch {perch}");
        Assert.True(mackerel + tuna <= 1 && perch >= 2, $"Pausen in freiem Wasser: Makrele {mackerel}, Thunfisch {tuna}, Barsch {perch}");
    }

    // ---------------- Kosten ----------------

    [Test]
    public static void ManyFishAreCheap()
    {
        using var g = new Waterside();
        var at = g.Pool(26, 6, 26);
        g.Go(at.Center + new Vec3d(13, 4, 13));
        for (int i = 0; i < 100; i++)
        {
            var def = Fishes.All[i % Fishes.All.Length];
            g.Server.SpawnFishForTest(def.Kind, new Vec3d(at.X + 3 + i % 10 * 2, at.Y + 2.5, at.Z + 3 + i / 10 * 2), 1, def.Shoal > 1 ? 10 + i % 9 : 0);
        }
        g.Server.TickFishesForTest(200);
        g.Server.FishCostForTest();
        g.Server.TickFishesForTest(2000);
        double cost = g.Server.FishCostForTest();
        Console.WriteLine($"      100 Fische: {cost:0.000} ms je Takt");
        Assert.True(cost < 1.5, $"100 Fische kosten {cost:0.000} ms je Takt");
    }
}
