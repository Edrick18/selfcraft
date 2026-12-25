using System.Diagnostics;
using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Messprogramm für die Wasserwelt: wie viel vom Grund je Gewässerart bewachsen ist und wie viele Fische zwei Minuten nach dem Ankommen um einen
/// Spieler schwimmen, dazu das Tempo der Welterzeugung. Es läuft nur mit gesetzter Umgebungsvariable SELFCRAFT_GEWAESSER (Zahl der Startzahlen),
/// sonst ist es sofort fertig: <c>SELFCRAFT_GEWAESSER=8 Selfcraft.Tests.exe WaterSurvey.</c>
/// </summary>
public static partial class WaterSurvey
{
    private const int C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel;

    /// <summary>Halbe Kantenlänge des Felds, in dem der Grund angesehen wird, und so nahe zählen Fische.</summary>
    private const int Field = 24;

    internal enum Place { See, Teich, Unterlauf, Bach, Meer, MeerWarm }

    private static int Seeds => int.TryParse(Environment.GetEnvironmentVariable("SELFCRAFT_GEWAESSER"), out int n) ? n : 0;

    private static long SeedOf(int i) => 4711 + i * 7919;

    private sealed class Tally
    {
        public int Sites, Ground, Grown, Things, Afloat, Rock, RockGrown;
        public double Fish, Near;
        public int WithFish;
    }

    /// <summary>Die nächste Stelle dieser Art um die Weltmitte.</summary>
    internal static (int X, int Z)? Find(TerrainGenerator gen, Climate climate, Place kind)
    {
        int cz = C;
        if (kind == Place.MeerWarm)
            for (int k = 0; k <= 60000 && climate.MeanTemperature(C, cz) < 23; k += 100) cz = C + (climate.MeanTemperature(C, C + 4000) > climate.MeanTemperature(C, C) ? k : -k);
        if (kind is Place.See or Place.Teich)
            return gen.LakesNear(C, C, 3000).Where(l => kind == Place.See ? l.Radius > 20 : l.Radius < 12)
                .OrderBy(l => System.Math.Abs(l.X - C) + System.Math.Abs(l.Z - C)).SelectMany(l => Enumerable.Range(0, 60).Select(i => (X: l.X + i % 8 - 4, Z: l.Z + i / 8 - 4)))
                .Where(p => Fits(gen, kind, p.X, p.Z)).Select(p => ((int X, int Z)?)p).FirstOrDefault();
        for (int far = 0; far <= 9000; far += 24)
        for (int k = 0, n = System.Math.Max(1, far / 6); k < n; k++)
        {
            double a = k * System.Math.Tau / n;
            int x = C + (int)(System.Math.Cos(a) * far), z = cz + (int)(System.Math.Sin(a) * far);
            if (Fits(gen, kind, x, z)) return (x, z);
        }
        return null;
    }

    private static bool Fits(TerrainGenerator gen, Place kind, int x, int z)
    {
        var g = gen.GroundAt(x, z);
        if (!g.Flooded) return false;
        int depth = g.Water - g.Height;
        bool river = gen.IsRiver(x, z);
        switch (kind)
        {
            case Place.See: return !river && g.Water > Sea && depth >= 4;
            case Place.Teich: return !river && g.Water > Sea && depth >= 2;
            case Place.Unterlauf: return river && gen.RiverAt(x, z) is { Fast: false, Half: > 6 } r && r.Edge < -r.Half * 0.6;
            case Place.Bach: return river && gen.RiverAt(x, z) is { Fast: true, Half: > 1.5 } b && b.Edge < -b.Half * 0.6;
            default:
                if (river || g.Water != Sea || depth < 5) return false;
                for (int i = 0; i < 8; i++)
                    if (!gen.GroundAt(x + (int)(System.Math.Cos(i * System.Math.Tau / 8) * 60), z + (int)(System.Math.Sin(i * System.Math.Tau / 8) * 60)).Flooded) return false;
                return true;
        }
    }

    [Test]
    public static void GroundAndFish()
    {
        if (Seeds == 0) return;
        var all = new Dictionary<Place, Tally>();
        for (int i = 0; i < Seeds; i++)
        {
            string dir = MechanicsTests.TempDir();
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Gewässer", Port = 0, BindAddress = IPAddress.Loopback, Seed = SeedOf(i), ViewDistance = 3, Admins = ["Anna"], SpawnCreatures = true,
                Settings = new WorldSettings { CreatureHostility = CreatureHostility.Off },
            });
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            foreach (var kind in Enum.GetValues<Place>())
            {
                if (Find(server.Generator, server.Climate, kind) is not { } at)
                {
                    Say($"      {SeedOf(i)} {kind}: keine Stelle gefunden");
                    continue;
                }
                if (!all.TryGetValue(kind, out var tally)) all[kind] = tally = new Tally();
                Look(server, anna, kind, at.X, at.Z, tally);
            }
            anna.Dispose();
            server.Dispose();
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
        Say("      Gewässer  | Stellen | Grund bewachsen | Dinge am Grund | an der Oberfläche | Fische bis 24 | bis 12 | Orte mit Fischen | Riff und Klippen | darauf bewachsen");
        foreach (var (kind, t) in all)
            Say(FormattableString.Invariant($"      {kind,-9} | {t.Sites,7} | {100.0 * t.Grown / t.Ground,14:0.0}% | {100.0 * t.Things / t.Ground,13:0.0}% | {100.0 * t.Afloat / t.Ground,16:0.0}% | {t.Fish / t.Sites,13:0.0} | {t.Near / t.Sites,6:0.0} | {t.WithFish} von {t.Sites} | {100.0 * t.Rock / t.Ground:0.0}% | {100.0 * t.RockGrown / System.Math.Max(1, t.Rock):0}%"));
    }

    private static void Look(GameServer server, GameClient anna, Place kind, int x, int z, Tally tally)
    {
        var g = server.Generator.GroundAt(x, z);
        var eye = new Vec3d(x + 0.5, g.Water - 0.8, z + 0.5);
        server.RunCommand(FormattableString.Invariant($"/tp {eye.X:0.00} {eye.Y:0.00} {eye.Z:0.00} Anna"));
        int cx = x >> 5, cz = z >> 5;
        bool Ready() => Enumerable.Range(-2, 5).All(i => Enumerable.Range(-2, 5).All(j => Enumerable.Range(0, 8).All(k => anna.World.HasChunk(new ChunkPos(cx + i, k, cz + j)))));
        Assert.Eventually(Ready, () => anna.Poll(_ => { }), $"Chunks um {kind} {x} {z}", 60000);

        int ground = 0, grown = 0, things = 0, afloat = 0, rock = 0, rockGrown = 0;
        for (int px = x - Field; px <= x + Field; px++)
        for (int pz = z - Field; pz <= z + Field; pz++)
        {
            var c = server.Generator.GroundAt(px, pz);
            bool river = server.Generator.IsRiver(px, pz);
            if (!c.Flooded || river != kind is Place.Unterlauf or Place.Bach) continue;
            ground++;
            // Riff, Klippe und Schlot gehören zum Grund: Es zählt, was obenauf wächst
            int foot = c.Height + 1;
            bool Rocky(ushort id) => BlockRegistry.IsRock(id) || Waterlife.IsReefRock(id) || id == BlockIds.VentStone;
            for (int y = c.Water; y > c.Height; y--)
                if (Rocky(anna.World.GetBlock(px, y, pz)))
                {
                    foot = y + 1;
                    break;
                }
            ushort low = anna.World.GetBlock(px, foot, pz);
            bool life = Waterlife.Is(low);
            if (foot > c.Height + 1)
            {
                rock++;
                if (life) rockGrown++;
            }
            if (life || !BlockRegistry.IsLiquid(low) && low != BlockIds.Air && !BlockIds.IsIce(low))
            {
                if (BlockRegistry.Get(low).Material == BlockMaterial.Plant) grown++;
                else things++;
            }
            if (BlockRegistry.Get(anna.World.GetBlock(px, c.Water + 1, pz)).Material == BlockMaterial.Plant) afloat++;
        }

        // zwei Minuten nur für die Fische; gezählt wird im Mittel der letzten halben Minute
        double near = 0, far = 0;
        int counted = 0, tick = 0;
        server.RemoveFishesForTest();
        server.TickFishesForTest(2400, (fishes, _) =>
        {
            if (++tick <= 1800 || tick % 20 != 0) return;
            counted++;
            foreach (var f in fishes)
            {
                double way = (f.At - eye).Length;
                if (way <= 24) far++;
                if (way <= 12) near++;
            }
        });
        far /= counted;
        near /= counted;
        tally.Sites++;
        tally.Ground += ground;
        tally.Grown += grown;
        tally.Things += things;
        tally.Rock += rock;
        tally.RockGrown += rockGrown;
        tally.Afloat += afloat;
        tally.Fish += far;
        tally.Near += near;
        if (far > 0) tally.WithFish++;
        Say(FormattableString.Invariant($"      {server.Generator.Seed} {kind} ({x}, {z}) {g.Water - g.Height} tief, {server.Climate.MeanTemperature(x, z):0} Grad: Grund {ground}, bewachsen {grown}, Dinge {things}, oben {afloat}, Fels {rock}, darauf {rockGrown}, Fische {far:0.0}"));
    }

    [Test]
    public static void PaceOfGeneration()
    {
        if (Seeds == 0) return;
        var times = new List<double>(); // mit Bewuchs am Grund
        var bare = new List<double>();  // ohne, im selben Lauf: so zählt die Last des Rechners für beide gleich
        for (int round = 0; round < 5; round++)
            for (int i = 0; i < System.Math.Min(4, Seeds); i++)
            {
                var climate = new Climate(SeedOf(i), new WorldSettings(), C);
            foreach (bool beds in round % 2 == 0 ? (bool[])[true, false] : [false, true])
            {
                var gen = new TerrainGenerator(SeedOf(i)) { MeanTemperature = climate.MeanTemperature, WaterBeds = beds };
                int cx = (C >> 5) + round * 24, cz = C >> 5;
                var before = Process.GetCurrentProcess().TotalProcessorTime;
                for (int x = 0; x < 12; x++)
                for (int z = 0; z < 12; z++)
                for (int y = 0; y < 8; y++) gen.Generate(new ChunkPos(cx + x, y, cz + z));
                (beds ? times : bare).Add((Process.GetCurrentProcess().TotalProcessorTime - before).TotalMilliseconds / 144);
            }
            }
        void Tell(string what, List<double> list)
        {
            list.Sort();
            Say(FormattableString.Invariant($"      Welterzeugung je Säule (8 Chunks), {what}: Median {list[list.Count / 2]:0.00} ms, Mittel {list.Average():0.00} ms, schnellste {list[0]:0.00} ms"));
        }
        Tell("ohne Bewuchs", bare);
        Tell("mit Bewuchs", times);
    }
}
