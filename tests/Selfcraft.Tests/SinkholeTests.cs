using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Einsturztrichter und Felspfeiler: wie oft, wie sie aussehen, der Weg hinaus, und dass sie nur aus der Startzahl folgen.</summary>
public static class SinkholeTests
{
    private const int C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel;

    private static readonly TerrainGenerator Gen = new(4711);

    private static IEnumerable<Sinkhole> Holes(TerrainGenerator gen, int cells)
    {
        int mid = C / TerrainGenerator.SinkCell;
        for (int cz = mid - cells; cz <= mid + cells; cz++)
        for (int cx = mid - cells; cx <= mid + cells; cx++)
            if (gen.SinkholeIn(cx, cz) is { } hole) yield return hole;
    }

    private static IEnumerable<PillarGroup> Groups(TerrainGenerator gen, int cells)
    {
        int mid = C / TerrainGenerator.PillarCell;
        for (int cz = mid - cells; cz <= mid + cells; cz++)
        for (int cx = mid - cells; cx <= mid + cells; cx++)
            if (gen.PillarsIn(cx, cz) is { } group) yield return group;
    }

    [Test]
    public static void HolesAreRareButThere()
    {
        const int cells = 12;
        double area = (2 * cells + 1) * (2 * cells + 1) * (double)TerrainGenerator.SinkCell * TerrainGenerator.SinkCell / 1e6;
        foreach (long seed in new long[] { 4711, 2025, 42 })
        {
            var gen = new TerrainGenerator(seed);
            var all = Holes(gen, cells).ToList();
            double near = all.Min(h => h.Away(C, C));
            string found = $"Startzahl {seed}: {all.Count} Trichter auf {area:0} km² ({all.Count(h => h.Steep)} steil, {all.Count(h => h.Pool > 0)} mit See), der nächste {near:0} Blöcke von der Weltmitte, "
                + $"Halbmesser {all.Min(h => h.Rim):0} bis {all.Max(h => h.Rim):0}, Tiefe {all.Min(h => h.Depth):0} bis {all.Max(h => h.Depth):0}";
            LandSpeedTests.Say(found);
            Assert.True(area / all.Count is > 3 and < 25, found);
            Assert.True(near is > 450 and < 5000, found);
            Assert.True(all.Any(h => h.Steep) && all.Any(h => !h.Steep && h.Pool > 0) && all.Any(h => h.Pool <= 0), found);
            foreach (var h in all)
            {
                Assert.True(h.Floor >= Sea + 4 && h.Depth >= 13 && h.Level == h.Floor - 1, $"Trichter bei {h.X} {h.Z}: Sohle {h.Floor}, Tiefe {h.Depth:0}");
                Assert.True(h.X - h.Reach > System.Math.Floor((double)h.X / TerrainGenerator.SinkCell) * TerrainGenerator.SinkCell && System.Math.Abs(gen.GroundAt(h.X, h.Z).Height - h.Floor) < 12, "in seinem Feld");
            }
        }
    }

    /// <summary>Vom Rand der Sohle (oder dem Ufer des Sees) kommt man zu Fuß hinaus, höchstens einen Block hinauf je Schritt.</summary>
    [Test]
    public static void ThereIsAWayOut()
    {
        var faults = new List<string>();
        int seen = 0;
        foreach (var h in Holes(Gen, 9).Take(30))
        {
            seen++;
            int reach = (int)h.Reach + 3;
            var ground = new Ground[2 * reach + 1, 2 * reach + 1];
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++) ground[x + reach, z + reach] = Gen.GroundAt(h.X + x, h.Z + z);
            var queue = new Queue<(int X, int Z)>();
            var been = new HashSet<(int, int)>();
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
                if (x * x + z * z < h.Inner * h.Inner && ground[x + reach, z + reach] is { Flooded: false } g && g.Height <= h.Floor + 2 && been.Count == 0 && been.Add((x, z))) queue.Enqueue((x, z));
            if (queue.Count == 0) { faults.Add($"{h}: keine trockene Sohle"); continue; }
            bool out1 = false;
            while (queue.Count > 0 && !out1)
            {
                var (x, z) = queue.Dequeue();
                var here = ground[x + reach, z + reach];
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, nz = z + dz;
                    if (System.Math.Abs(nx) > reach || System.Math.Abs(nz) > reach) { out1 = true; break; }
                    var next = ground[nx + reach, nz + reach];
                    int from = here.Flooded ? here.Water : here.Height, to = next.Flooded ? next.Water : next.Height; // im See schwimmt man
                    if (to - from <= 1 && been.Add((nx, nz))) queue.Enqueue((nx, nz));
                }
            }
            if (!out1) faults.Add($"{(h.Steep ? "steil" : "gestuft")} bei {h.X} {h.Z}, Rand {h.Rim:0}, Tiefe {h.Depth:0}: kein Weg hinaus");
        }
        Assert.True(seen >= 20 && faults.Count == 0, $"{seen} angesehen\n" + string.Join("\n", faults));
    }

    /// <summary>Wasser steht nur im See, ringsum gefasst, und die Wände sind Wände.</summary>
    [Test]
    public static void PoolsAreHeldAndWallsAreSteep()
    {
        foreach (var h in Holes(Gen, 9).Take(30))
        {
            int reach = (int)h.Reach, wet = 0, steep = 0;
            for (int z = h.Z - reach; z <= h.Z + reach; z++)
            for (int x = h.X - reach; x <= h.X + reach; x++)
            {
                var g = Gen.GroundAt(x, z);
                if (h.Away(x, z) < h.Rim && Gen.GroundAt(x + 1, z) is var side && System.Math.Abs(side.Height - g.Height) >= 2) steep++;
                if (!g.Flooded || h.Away(x, z) > h.Rim) continue;
                wet++;
                Assert.Equal(h.Level, (int)g.Water, "Spiegel");
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    Assert.True(Gen.GroundAt(x + dx, z + dz) is var n && (n.Flooded ? n.Water == g.Water : n.Height >= g.Water), $"Wasser läuft aus bei {x} {z}");
                Assert.True(!Soil.IsGrass(Gen.TopAt(x, z)), "kein Gras unter Wasser");
            }
            Assert.True(h.Pool > 0 ? wet > h.Pool * h.Pool * 1.6 : wet == 0, $"See mit Halbmesser {h.Pool:0}: {wet} Säulen Wasser");
            Assert.True(steep > h.Rim * 3, $"bei {h.X} {h.Z} nur {steep} steile Kanten");
        }
    }

    /// <summary>Am Grund wachsen die beiden eigenen Pflanzen und mehr als oben, und Bäume stehen auch dort.</summary>
    [Test]
    public static void TheFloorIsGreen()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 11 };
        var found = new Dictionary<ushort, int>();
        foreach (var h in Holes(gen, 6).Where(h => h.Pool <= 0).Take(4))
        {
            int y = h.Floor >> 5, r = (int)h.Inner;
            for (int cz = h.Z - r >> 5; cz <= h.Z + r >> 5; cz++)
            for (int cx = h.X - r >> 5; cx <= h.X + r >> 5; cx++)
            for (int cy = y; cy <= y + 1; cy++)
            {
                var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
                for (int i = 0; i < 32 * 32 * 32; i++)
                    if (chunk.Get(i & 31, i >> 10, i >> 5 & 31) is var id && SinkPlants.Is(id)) found[id] = found.GetValueOrDefault(id) + 1;
            }
        }
        Assert.True(found.GetValueOrDefault(SinkPlants.Maidenhair) > 60 && found.GetValueOrDefault(SinkPlants.Honesty) > 20,
            $"Frauenhaarfarn {found.GetValueOrDefault(SinkPlants.Maidenhair)}, Mondviole {found.GetValueOrDefault(SinkPlants.Honesty)}");
        foreach (ushort id in new[] { SinkPlants.Maidenhair, SinkPlants.Honesty })
        {
            Assert.True(ItemCatalog.Source(id).Length > 0 && Decor.Pottable(id) && ItemRegistry.MaxStack(id) == ItemRegistry.MaxStack(Core.Content.WildFlowers.Mallow), $"{BlockRegistry.Get(id).Name}: Fundort, Topf, Stapel");
            Assert.True(BlockRegistry.Get(id).Drop == id, "man nimmt sie mit");
        }
    }

    /// <summary>In welcher Reihenfolge man fragt, ändert nichts.</summary>
    [Test]
    public static void OrderDoesNotMatter()
    {
        var hole = Holes(Gen, 9).First();
        var group = Groups(Gen, 14).First();
        var spots = new List<(int X, int Z)>();
        for (int i = -70; i <= 70; i += 5)
        for (int j = -70; j <= 70; j += 5) spots.AddRange([(hole.X + i, hole.Z + j), (group.X + i, group.Z + j)]);
        var (a, b) = (new TerrainGenerator(4711), new TerrainGenerator(4711));
        var first = spots.ToDictionary(s => s, s => a.GroundAt(s.X, s.Z));
        foreach (var s in Enumerable.Reverse(spots)) Assert.Equal(first[s], b.GroundAt(s.X, s.Z), $"Boden bei {s}");
    }

    [Test]
    public static void PillarsStandInTheSea()
    {
        const int cells = 16;
        double area = (2 * cells + 1) * (2 * cells + 1) * (double)TerrainGenerator.PillarCell * TerrainGenerator.PillarCell / 1e6;
        foreach (long seed in new long[] { 4711, 2025, 42 })
        {
            var gen = new TerrainGenerator(seed);
            var all = Groups(gen, cells).ToList();
            int sea = 0;
            for (int i = 0; i < 10000; i++)
                if (gen.IsSeaCountry(C + (i % 100 - 50) * cells * 18, C + (i / 100 - 50) * cells * 18)) sea++;
            double near = all.Min(g => System.Math.Sqrt(System.Math.Pow(g.X - C, 2) + System.Math.Pow(g.Z - C, 2)));
            string found = $"Startzahl {seed}: {all.Count} Gruppen Felspfeiler ({all.Count(g => g.Pillars.Length == 1)} einzeln, {all.Sum(g => g.Pillars.Length)} Pfeiler) auf {area:0} km², davon {sea / 100} % Meer; die nächste {near:0} Blöcke von der Weltmitte";
            LandSpeedTests.Say(found);
            Assert.True(area * sea / 10000 / all.Count is > 1.5 and < 12 && near < 6000, found);
            foreach (var g in all.Take(25))
            foreach (var p in g.Pillars)
            {
                int x = (int)p.X, z = (int)p.Z, top = gen.GroundAt(x, z).Height;
                Assert.True(top - Sea >= 9 && top - Sea <= 50, $"Gipfel bei {x} {z} auf {top}");
                Assert.True(gen.PillarNear(x, z, 3) is { } same && same == p, "wiedergefunden");
            }
            Assert.True(all.SelectMany(g => g.Pillars).Average(p => gen.GroundAt((int)p.X, (int)p.Z).Height - Sea) is > 18 and < 40, "im Mittel so hoch wie das Vorbild");
            // ringsum ist Meer
            int open = all.Count(g => Enumerable.Range(0, 12).Count(i => gen.GroundAt(g.X + (int)(System.Math.Cos(i * 0.5236) * (g.Reach + 6)), g.Z + (int)(System.Math.Sin(i * 0.5236) * (g.Reach + 6))).Flooded) >= 9);
            Assert.True(open >= all.Count * 0.9, $"{open} von {all.Count} stehen frei im Wasser");
        }
    }

    /// <summary>Größe der Landschaften: gewöhnlich ändert nichts, groß macht aus den Gegenden größere.</summary>
    [Test]
    public static void LandscapesGrowWithTheirSetting()
    {
        double Run(double scale)
        {
            var gen = new TerrainGenerator(4711) { Options = new WorldGenOptions(LandformScale: scale) };
            int changes = 0, steps = 0;
            for (int row = 0; row < 24; row++)
            {
                var was = gen.LandformAt(C - 12000, C + (row - 12) * 700).Kind;
                for (int x = C - 12000; x < C + 12000; x += 40, steps++)
                    if (gen.LandformAt(x, C + (row - 12) * 700).Kind is var now && now != was) (was, changes) = (now, changes + 1);
            }
            return steps * 40.0 / changes;
        }
        var (small, plain, big) = (Run(0.5), Run(1), Run(2.5));
        LandSpeedTests.Say($"Größe der Landschaften: zwischen zwei Grenzen {small:0} / {plain:0} / {big:0} Blöcke bei 0,5 / 1 / 2,5");
        Assert.True(small < plain * 0.75 && big > plain * 1.5, $"{small:0} / {plain:0} / {big:0} Blöcke");
        var same = new TerrainGenerator(4711) { Options = new WorldGenOptions() };
        for (int i = 0; i < 4000; i++) Assert.Equal(Gen.GroundAt(C + i * 37 % 9001, C - i * 53 % 8009), same.GroundAt(C + i * 37 % 9001, C - i * 53 % 8009), "gewöhnlich");
    }
}
