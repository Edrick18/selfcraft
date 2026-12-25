using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Wasserwelt: Krebse, Frösche, Enten und Quallen erscheinen in ihrem Gewässer, bleiben dort und verschwinden, wenn niemand mehr in der Nähe ist. Dazu
/// das kleine Leben, das nur das Spiel zeichnet.
/// </summary>
public static partial class WaterCreatureTests
{
    private const long Seed = 4711;

    private sealed class Shore : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public BlockPos Feet;

        public Shore(CreatureHostility hostility = CreatureHostility.Off, int view = 2)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = Seed, ViewDistance = view, Admins = ["Anna"], SpawnCreatures = false,
                Settings = new WorldSettings { CreatureHostility = hostility, FallingBlocks = false }, // der Sand am Beckenrand soll nicht hineinrutschen
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Until(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
        }

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, Poll, what, ms);

        private void Poll() => Anna.Poll(e => { if (e is ClientEvent.SoundPlayed s) Heard.Add(s); });

        public void Wait(double seconds)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < end)
            {
                Poll();
                Thread.Sleep(20);
            }
        }

        public void Set(IEnumerable<(BlockPos Pos, ushort Id)> list)
        {
            var blocks = list.ToArray();
            Server.SetBlocks(blocks);
            Until(() => blocks.All(b => Anna.World.GetBlock(b.Pos) == b.Id), "Blöcke stehen", 40000);
        }

        /// <summary>
        /// Becken von <paramref name="wide"/> × <paramref name="deep"/> × <paramref name="wide"/> neben Anna, der Rand ist Erde (oder <paramref name="rim"/>) auf Höhe
        /// des obersten Wassers; gibt die unterste Ecke zurück.
        /// </summary>
        public BlockPos Pool(int deep, int wide = 9, ushort rim = BlockIds.Dirt, int air = 4)
        {
            var from = Feet.Offset(4, 2, -4);
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -4; x <= wide + 3; x++)
            for (int z = -4; z <= wide + 3; z++)
            for (int y = -1; y <= deep + air; y++)
            {
                bool inside = x >= 0 && x < wide && z >= 0 && z < wide;
                blocks.Add((from.Offset(x, y, z), y >= deep ? BlockIds.Air : inside && y >= 0 ? BlockIds.Water : y == deep - 1 ? rim : BlockIds.Stone));
            }
            Set(blocks);
            return from;
        }

        public void Go(Vec3d to)
        {
            Server.RunCommand(FormattableString.Invariant($"/tp {to.X:0.00} {to.Y:0.00} {to.Z:0.00} Anna"));
            Until(() => Server.PositionForTest("Anna") is { } p && (p - to).Length < 3, "am Ort");
        }

        public readonly List<ClientEvent.SoundPlayed> Heard = [];

        public ClientEntity[] All(EntityKind kind) => [.. Anna.Entities.Values.Where(e => e.Kind == kind)];

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch { /* egal */ }
        }
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void EveryKindHasAHomeOfItsOwn()
    {
        CreatureDef[] defs = [.. Creatures.All.Where(c => WaterCreatures.Is(c.Kind))];
        Assert.Equal(defs.Length, WaterCreatures.Homes.Length, "zu jeder Art ein Gewässer");
        for (int i = 0; i < WaterCreatures.Homes.Length; i++)
        {
            var (def, home) = (defs[i], WaterCreatures.Homes[i]);
            Assert.Equal(def.Kind, home.Kind, "gleiche Reihenfolge");
            Assert.Equal(home, WaterCreatures.Home(def.Kind), def.Name);
            Assert.True(WaterCreatures.Is(def.Kind) && Creatures.Get(def.Kind) == def, $"{def.Name} steht unter allen Tieren");
            Assert.True(home.GroupMin >= 1 && home.GroupMax >= home.GroupMin && home.Most >= home.GroupMax && home.Most < WaterCreatures.PerPlayer, $"{def.Name}: Gruppe und Obergrenze");
            Assert.True(def.Drops.Length > 0 && def.Drops.All(d => ItemRegistry.Get(d.Item).Name.Length > 0), $"{def.Name}: Beute");
        }
        var (crab, crayfish, frog, duck, jelly) = (WaterCreatures.Home(EntityKind.ShoreCrab), WaterCreatures.Home(EntityKind.Crayfish), WaterCreatures.Home(EntityKind.Frog),
            WaterCreatures.Home(EntityKind.Duck), WaterCreatures.Home(EntityKind.Jellyfish));
        Assert.True(WaterCreatures.Suits(crayfish, WaterHabitat.Lake, 3, 10) && WaterCreatures.Suits(crayfish, WaterHabitat.River, 1, 10) && !WaterCreatures.Suits(crayfish, WaterHabitat.CoolSea, 3, 10), "Flusskrebs im Süßwasser");
        Assert.True(WaterCreatures.Suits(crab, WaterHabitat.WarmSea, 0, 24) && !WaterCreatures.Suits(crab, WaterHabitat.Lake, 2, 10), "Krabbe am Meer und am Strand");
        Assert.True(WaterCreatures.Suits(frog, WaterHabitat.Lake, 0, 10) && !WaterCreatures.Suits(frog, WaterHabitat.Lake, 3, 10) && !WaterCreatures.Suits(frog, WaterHabitat.Lake, 0, -5), "Frosch am Ufer, nicht in der Kälte");
        Assert.True(WaterCreatures.Suits(duck, WaterHabitat.Lake, 2, 10) && !WaterCreatures.Suits(duck, WaterHabitat.CoolSea, 5, 10), "Ente auf Süßwasser");
        Assert.True(WaterCreatures.Suits(jelly, WaterHabitat.CoolSea, 8, 10) && !WaterCreatures.Suits(jelly, WaterHabitat.CoolSea, 2, 10), "Qualle im tiefen Meer");
    }

    // ---------------- Erscheinen und Verschwinden ----------------

    /// <summary>An See, kühlem und warmem Meer erscheinen die Arten, die dort leben, an der richtigen Stelle; wer fortgeht, lässt nichts zurück.</summary>
    [Test]
    public static void TheyAppearInTheirWatersAndVanish()
    {
        using var w = new Shore(view: 3);
        var gen = w.Server.Generator;
        var seen = new HashSet<EntityKind>();
        foreach (var place in (WaterSurvey.Place[])[WaterSurvey.Place.See, WaterSurvey.Place.Meer, WaterSurvey.Place.MeerWarm])
        {
            var (x, z) = WaterSurvey.Find(gen, w.Server.Climate, place) ?? throw new InvalidOperationException($"{place}: keine Stelle");
            var g = gen.GroundAt(x, z);
            w.Go(new Vec3d(x + 0.5, g.Water + 0.2, z + 0.5));
            int cx = x >> 5, cz = z >> 5, cy = g.Water >> 5;
            w.Until(() => Enumerable.Range(-2, 5).All(i => Enumerable.Range(-2, 5).All(j => w.Anna.World.HasChunk(new ChunkPos(cx + i, cy, cz + j)))), $"Chunks am {place}", 60000);
            var found = w.Server.WaterCreaturesForTest(150);
            Console.WriteLine($"      {place}: {string.Join(", ", found.GroupBy(f => f.Kind).Select(k => $"{k.Count()} {Creatures.Get(k.Key).Name}"))}");
            Assert.True(found.Length is > 0 and <= WaterCreatures.PerPlayer, $"{place}: {found.Length} Tiere");
            foreach (var kinds in found.GroupBy(f => f.Kind)) Assert.True(kinds.Count() <= WaterCreatures.Home(kinds.Key).Most, $"{place}: höchstens {WaterCreatures.Home(kinds.Key).Most} {kinds.Key}");
            foreach (var (kind, at) in found)
            {
                seen.Add(kind);
                var home = WaterCreatures.Home(kind);
                string where = $"{Creatures.Get(kind).Name} am {place} bei {at}";
                // am Meer liegt oft auch eine Flussmündung: Es zählt das Wasser, in oder an dem das Tier ist
                var p = at.ToBlockPos();
                // Vögel sind in der Luft: Es zählt, was unter ihnen liegt, und da kann auch einmal Land sein
                if (WaterCreatures.Flies(kind))
                {
                    Assert.True(!BlockRegistry.IsSolid(w.Server.BlockForTest(p)) && at.Y > g.Water - 1, $"in der Luft, auf dem Wasser oder am Ufer: {where}");
                    continue;
                }
                // der Frosch an Land muss wissen, wo sein Wasser ist; die Krabbe läuft höchstens fünf Blöcke den Strand hinauf
                var wet = BlockRegistry.IsLiquid(w.Anna.World.GetBlock(p)) ? p : (kind == EntityKind.Frog ? WaterCreatures.FrogHome(w.Anna.World, p) : WaterCreatures.WaterNear(w.Anna.World, p.Offset(0, -1, 0), kind == EntityKind.Seal ? 9 : 6)) ?? throw new InvalidOperationException($"kein Wasser: {where}");
                while (BlockRegistry.IsLiquid(w.Anna.World.GetBlock(wet.Offset(0, 1, 0)))) wet = wet.Offset(0, 1, 0);
                var water = WaterCreatures.HabitatAt(gen, w.Anna.World, wet.X, wet.Y, wet.Z, w.Server.Climate.MeanTemperature(wet.X, wet.Z));
                // an einer Mündung kann das nächste Wasser das falsche sein, auf der Flucht auch das eigene: Dann liegt das richtige gleich nebenan
                bool right = (home.Water & water) != 0 || Enumerable.Range(0, kind == EntityKind.Duck ? 48 : 32).Any(k =>
                {
                    double a = k % 16 * System.Math.Tau / 16, far = 5 * (1 + k / 16);
                    var (nx, nz) = (wet.X + (int)(System.Math.Cos(a) * far), wet.Z + (int)(System.Math.Sin(a) * far));
                    return BlockRegistry.IsLiquid(w.Anna.World.GetBlock(nx, wet.Y, nz))
                        && (home.Water & WaterCreatures.HabitatAt(gen, w.Anna.World, nx, wet.Y, nz, w.Server.Climate.MeanTemperature(nx, nz))) != 0;
                });
                Assert.True(right, $"richtiges Gewässer ({water}): {where}");
                double? top = Waters.SurfaceAt(w.Anna.World, at.X, at.Y + 0.02, at.Z, 2, 1);
                if (kind == EntityKind.Duck) Assert.True(top is { } level && System.Math.Abs(level - at.Y) < 0.6, $"schwimmt obenauf: {where}");
                else if (kind == EntityKind.Jellyfish) Assert.True(top is not null && at.Y < g.Water, $"unter der Fläche: {where}");
                else if (kind != EntityKind.Dolphin && !home.Shore) Assert.True(BlockRegistry.IsLiquid(w.Server.BlockForTest(p)), $"im Wasser: {where}"); // Delfine springen
            }
            // weit fort: Alles verschwindet
            w.Go(new Vec3d(x + 600.5, 200, z + 0.5));
            Assert.Equal(0, w.Server.WaterCreaturesForTest(1).Count(f => System.Math.Abs(f.At.X - x) < 200), $"{place}: niemand mehr da, nichts bleibt");
        }
        Assert.True(seen.Contains(EntityKind.Jellyfish) && seen.Contains(EntityKind.ShoreCrab) && seen.Contains(EntityKind.Gull) && seen.Any(WaterCreatures.Swims) && seen.Count >= 7, $"verschiedene Arten ({string.Join(", ", seen)})");
    }

    // ---------------- Verhalten ----------------

    /// <summary>Flusskrebse laufen am Grund und verlassen das Wasser nicht; Enten bleiben oben auf der Fläche.</summary>
    [Test]
    public static void CrayfishStayBelowAndDucksOnTop()
    {
        using var w = new Shore();
        var pool = w.Pool(3);
        double top = pool.Y + 2 + BlockRegistry.LiquidHeight(BlockIds.Water);
        var middle = new Vec3d(pool.X + 4.5, pool.Y + 2, pool.Z + 4.5);
        Assert.True(w.Server.SpawnWaterCreaturesForTest(EntityKind.Crayfish, middle, 3) >= 1, "Krebse gesetzt");
        Assert.True(w.Server.SpawnWaterCreaturesForTest(EntityKind.Duck, middle, 3) >= 2, "Enten gesetzt");
        w.Until(() => w.All(EntityKind.Crayfish).Length > 0 && w.All(EntityKind.Duck).Length >= 2, "beim Spieler angekommen");
        var start = w.All(EntityKind.Duck).ToDictionary(e => e.Id, e => e.Position);
        double moved = 0;
        for (int i = 0; i < 24; i++)
        {
            w.Wait(0.5);
            foreach (var e in w.All(EntityKind.Crayfish)) Assert.True(e.Position.Y < pool.Y + 0.6 && Inside(e.Position), $"Krebs am Grund: {e.Position}");
            foreach (var e in w.All(EntityKind.Duck))
            {
                Assert.True(System.Math.Abs(e.Position.Y - (top - WaterCreatures.DuckDraft)) < 0.3 && Inside(e.Position), $"Ente auf der Fläche {top:0.00}: {e.Position}");
                moved = System.Math.Max(moved, (e.Position - start[e.Id]).Length);
            }
        }
        // manchmal ruhen alle drei eine Weile
        w.Until(() => moved > 0.4 || w.All(EntityKind.Duck).Any(e => start.TryGetValue(e.Id, out var from) && (e.Position - from).Length > 0.4), "sie schwimmen umher", 40000);
        Assert.True(w.All(EntityKind.Duck).Any(e => e.ItemId == WaterCreatures.Drake) && w.All(EntityKind.Duck).Any(e => e.ItemId == WaterCreatures.Hen), "Weibchen und Erpel");

        bool Inside(Vec3d p) => p.X > pool.X - 0.1 && p.X < pool.X + 9.1 && p.Z > pool.Z - 0.1 && p.Z < pool.Z + 9.1;
    }

    /// <summary>Ein Frosch am Ufer springt ins Wasser, sobald ihm jemand zu nahe kommt, und kommt später wieder heraus.</summary>
    [Test]
    public static void FrogsLeapIntoTheWater()
    {
        using var w = new Shore();
        var pool = w.Pool(3, air: 24); // keine Baumkrone darüber, sonst zählt sie als Boden
        var bank = new Vec3d(pool.X - 0.5, pool.Y + 3, pool.Z + 4.5);
        Assert.Equal(1, w.Server.SpawnWaterCreaturesForTest(EntityKind.Frog, bank, 1), "Frosch gesetzt");
        w.Until(() => w.All(EntityKind.Frog).Length == 1, "beim Spieler angekommen");
        bool Wet() => w.All(EntityKind.Frog) is [var f] && f.Position.Y < pool.Y + 2.95 && f.Position.X > pool.X;
        w.Go(new Vec3d(pool.X - 2.5, pool.Y + 3, pool.Z + 4.5));
        w.Until(Wet, "er ist im Wasser", 15000);
        w.Go(new Vec3d(pool.X - 3.5, pool.Y + 3, pool.Z - 3.5));
        w.Until(() => w.All(EntityKind.Frog) is [var f] && f.Position.Y >= pool.Y + 2.98, "er sitzt wieder am Ufer", 60000);
    }

    /// <summary>Wer in eine Qualle schwimmt, wird genesselt; ist das Kämpfen abgestellt, nicht.</summary>
    [Test]
    public static void JellyfishStingWhoTouchesThem()
    {
        foreach (var hostility in (CreatureHostility[])[CreatureHostility.Passive, CreatureHostility.Off])
        {
            using var w = new Shore(hostility);
            var pool = w.Pool(5);
            var middle = new Vec3d(pool.X + 4.5, pool.Y + 4, pool.Z + 4.5);
            w.Until(() => w.Anna.Stats is not null, "Werte da");
            float before = w.Anna.Stats!.Health;
            Assert.True(w.Server.SpawnWaterCreaturesForTest(EntityKind.Jellyfish, middle, 4) >= 1, "Qualle gesetzt");
            w.Until(() => w.All(EntityKind.Jellyfish).Length > 0, "beim Spieler angekommen");
            bool Stung()
            {
                if (w.All(EntityKind.Jellyfish).FirstOrDefault() is { } j) w.Anna.SendMove(j.Position with { Y = j.Position.Y - 0.6 }, 0, 0);
                return w.Anna.Stats!.Health < before;
            }
            if (hostility == CreatureHostility.Passive) w.Until(Stung, "die Fäden nesseln", 20000);
            else
            {
                for (int i = 0; i < 40; i++)
                {
                    w.Wait(0.1);
                    Assert.True(!Stung(), "abgestellt: Sie nesselt nicht");
                }
            }
        }
    }

    // ---------------- Nur im Spiel gezeichnet ----------------

    /// <summary>Ein See von 40 Blöcken im Quadrat, drei tief, ringsum Land; <paramref name="water"/> ist sein Wasser.</summary>
    private sealed class Lake(ushort water, int top) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => System.Math.Abs(x) <= 20 && System.Math.Abs(z) <= 20 && y > top - 3 ? y <= top ? water : BlockIds.Air : y <= top ? BlockIds.Stone : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void SmallLifeKeepsToItsPlace()
    {
        int top = WorldConstants.SeaLevel + 10;
        var lake = new Lake(BlockIds.Water, top);
        var life = new SmallLife(3);
        var eye = new Vec3d(0.5, top + 1.6, 0.5);
        int fry = 0, striders = 0, dragonflies = 0;
        double closest = double.MaxValue;
        for (int i = 0; i < 60 * 30; i++)
        {
            life.Step(lake, 1 / 30.0, eye, 0, under: false, day: 1, warmth: 20, rain: 0);
            foreach (var t in life.Things)
            {
                ushort here = lake.GetBlock((int)System.Math.Floor(t.At.X), (int)System.Math.Floor(t.At.Y), (int)System.Math.Floor(t.At.Z));
                if (t.Kind == SmallKind.Fry) Assert.True(BlockRegistry.IsLiquid(here), $"Jungfisch im Wasser: {t.At}");
                else if (t.Kind == SmallKind.Strider) Assert.True(System.Math.Abs(t.At.Y - (top + BlockRegistry.LiquidHeight(BlockIds.Water))) < 0.01, $"Wasserläufer auf der Fläche: {t.At}");
                else if (t.Kind == SmallKind.Dragonfly)
                {
                    Assert.True(here == BlockIds.Air, $"Libelle in der Luft: {t.At}");
                    closest = System.Math.Min(closest, (t.At - eye).Length);
                }
            }
            fry = System.Math.Max(fry, life.Count(SmallKind.Fry));
            striders = System.Math.Max(striders, life.Count(SmallKind.Strider));
            dragonflies = System.Math.Max(dragonflies, life.Count(SmallKind.Dragonfly));
        }
        Assert.True(fry is >= 18 and <= SmallLife.MostSchools * 21 && striders >= 6 && dragonflies >= 1, $"{fry} Jungfische, {striders} Wasserläufer, {dragonflies} Libellen");

        Assert.True(closest > SmallLife.DragonflyRoom * 0.7, $"keine Libelle fliegt einem durchs Gesicht ({closest:0.00} Blöcke)");

        // nachts und im Regen keine Libellen, weit fort bleibt nichts
        for (int i = 0; i < 300; i++) life.Step(lake, 1 / 30.0, eye, 0, false, day: 0.1, warmth: 20, rain: 0.8);
        Assert.Equal(0, life.Count(SmallKind.Dragonfly), "bei Nacht und Regen fliegt keine");
        for (int i = 0; i < 300; i++) life.Step(lake, 1 / 30.0, eye + new Vec3d(500, 0, 0), 0, false, 1, 20, 0);
        Assert.Equal(0, life.Things.Count(), "weit fort lebt nichts mehr");
    }

    /// <summary>Über dem Meer und in der Strömung gibt es keine Wasserläufer; unter Wasser steigen Blasen auf und zerplatzen oben.</summary>
    [Test]
    public static void SmallLifeKnowsSeaRiverAndAir()
    {
        int sea = WorldConstants.SeaLevel;
        foreach (var (world, top) in ((Lake, int)[])[(new Lake(BlockIds.Water, sea), sea), (new Lake(Streams.Make(1, 0, fast: false), sea + 9), sea + 9)])
        {
            var life = new SmallLife(5);
            for (int i = 0; i < 900; i++) life.Step(world, 1 / 30.0, new Vec3d(0.5, top + 1.6, 0.5), 0, false, 1, 20, 0);
            Assert.True(life.Count(SmallKind.Strider) == 0 && life.Count(SmallKind.Dragonfly) == 0 && life.Count(SmallKind.Fry) > 0, "nur Jungfische");
        }
        var lake = new Lake(BlockIds.Water, sea + 10);
        var under = new SmallLife(7);
        int popped = 0, most = 0;
        under.Popped += at =>
        {
            popped++;
            Assert.True(System.Math.Abs(at.Y - (sea + 10 + BlockRegistry.LiquidHeight(BlockIds.Water))) < 0.05, $"zerplatzt an der Fläche: {at}");
        };
        for (int i = 0; i < 1800; i++)
        {
            under.Step(lake, 1 / 30.0, new Vec3d(0.5, sea + 9.2, 0.5), 0, true, 1, 20, 0);
            most = System.Math.Max(most, under.Count(SmallKind.Bubble));
        }
        Assert.True(popped > 10 && most is > 3 and <= SmallLife.MostBubbles, $"{popped} Blasen zerplatzt, höchstens {most} zugleich");
    }
}
