using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fische: wo sie leben können (<see cref="FishHabitat"/>), ihr Leben auf dem Server, Gegenstände und Figuren.</summary>
public static partial class FishTests
{
    private const int C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel, S = 32;
    private const long Seed = 4711;

    /// <summary>Handgebaute Welt: Stein bis <paramref name="ground"/>, darin gegrabene Becken.</summary>
    private sealed class Basin(int ground = 10) : IBlockAccess
    {
        private readonly Dictionary<(int, int, int), ushort> _set = [];
        public ushort GetBlock(int x, int y, int z) => _set.TryGetValue((x, y, z), out ushort id) ? id : y <= ground ? BlockIds.Stone : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;

        public Basin Fill(int x0, int y0, int z0, int x1, int y1, int z1, ushort id = BlockIds.Water)
        {
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++) _set[(x, y, z)] = id;
            return this;
        }
    }

    /// <summary>Die Welt, wie sie erzeugt wird, Chunk für Chunk bei Bedarf.</summary>
    private sealed class Made(TerrainGenerator gen) : IBlockAccess
    {
        private readonly Dictionary<ChunkPos, Chunk> _chunks = [];
        public ushort GetBlock(int x, int y, int z)
        {
            var pos = new ChunkPos(x >> 5, y >> 5, z >> 5);
            if (!_chunks.TryGetValue(pos, out var chunk)) _chunks[pos] = chunk = gen.Generate(pos);
            return chunk.Get(x & 31, y & 31, z & 31);
        }
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Stellen in wachsendem Abstand um die Weltmitte.</summary>
    private static IEnumerable<(int X, int Z)> Around(int step, int most)
    {
        for (int r = 1; r <= most; r++)
        for (int k = 0; k < r * 6; k++)
        {
            double a = k * System.Math.Tau / (r * 6);
            yield return (C + (int)(System.Math.Cos(a) * r * step), C + (int)(System.Math.Sin(a) * r * step));
        }
    }

    // ---------------- Wo Fische leben ----------------

    [Test]
    public static void TheKindOfWaterFollowsTheMadeWorld()
    {
        var climate = new Climate(Seed, new WorldSettings(), C);
        var gen = new TerrainGenerator(Seed) { MeanTemperature = climate.MeanTemperature };
        var world = new Made(gen);
        var seen = new Dictionary<FishWater, (int Places, int Alive)>();
        var kinds = new HashSet<FishKind>();
        foreach (var (x, z) in Around(23, 60))
        {
            var g = gen.GroundAt(x, z);
            if (!g.Flooded || FishHabitat.SurfaceBlock(world, x, g.Water, z, 0, 2) is not { } y) continue;
            var water = FishHabitat.WaterAt(gen, world, x, y, z);
            var (places, alive) = seen.GetValueOrDefault(water);
            if (places >= 60) continue;
            if (gen.IsRiver(x, z)) Assert.Equal(FishWater.River, water, $"Rinne des Flusses oder Bachs, {x} {z}");
            else if (g.Water > Sea) Assert.Equal(FishWater.Lake, water, $"über dem Meer liegt sonst nur ein See, {x} {z}");
            int depth = FishHabitat.DepthBelow(world, x, y, z), area = FishHabitat.Area(world, x, y, z);
            Assert.True(water != FishWater.Cave, $"unter freiem Himmel keine Höhle, {x} {z}");
            bool lives = false;
            for (int i = 0; i < 12; i++)
                if (FishHabitat.Pick(water, climate.MeanTemperature(x, z), depth, area, i / 12.0) is { } def)
                {
                    lives = true;
                    kinds.Add(def.Kind);
                }
            seen[water] = (places + 1, alive + (lives ? 1 : 0));
        }
        string text = string.Join(", ", seen.Select(s => $"{s.Key}: {s.Value.Alive} von {s.Value.Places}"));
        Console.WriteLine($"      Gewässer mit Fischen: {text}; Arten {string.Join(", ", kinds)}");
        foreach (var water in new[] { FishWater.Lake, FishWater.River, FishWater.Sea })
            Assert.True(seen.TryGetValue(water, out var s) && s.Places >= 10 && s.Alive >= s.Places / 3, $"{water}: genug Stellen, und in einem guten Teil leben Fische ({text})");
        Assert.True(kinds.Count >= 6, $"viele Arten: {string.Join(", ", kinds)}");
    }

    [Test]
    public static void CaveLakesAreCaves()
    {
        var gen = new TerrainGenerator(Seed);
        var world = new Made(gen);
        int places = 0, alive = 0, deepest = 0;
        for (int cz = -5; cz <= 5 && places < 200; cz++)
        for (int cx = -5; cx <= 5 && places < 200; cx++)
        for (int z = 0; z < S; z += 5)
        for (int x = 0; x < S; x += 5)
        {
            int wx = C + cx * S + x, wz = C + cz * S + z;
            for (int y = 10; y < gen.GroundAt(wx, wz).Height - 6; y++)
            {
                if (FishHabitat.SurfaceBlock(world, wx, y, wz, 0, 0) is null) continue;
                places++;
                Assert.Equal(FishWater.Cave, FishHabitat.WaterAt(gen, world, wx, y, wz), $"See unter Tage {wx} {y} {wz}");
                int depth = FishHabitat.DepthBelow(world, wx, y, wz);
                deepest = System.Math.Max(deepest, depth);
                if (FishHabitat.Pick(FishWater.Cave, 12, depth, FishHabitat.Area(world, wx, y, wz), 0.5) is { } def)
                {
                    Assert.Equal(FishKind.CaveFish, def.Kind, "in der Höhle leben nur Höhlenfische");
                    alive++;
                }
            }
        }
        Console.WriteLine($"      Höhlenwasser: {places} Stellen, {alive} mit Fischen, bis {deepest} tief");
        Assert.True(places > 20 && alive > places / 4, $"Höhlenseen haben Fische: {alive} von {places}, bis {deepest} tief");
    }

    [Test]
    public static void BuiltPondsCountWhenBigAndDeepEnough()
    {
        var gen = new TerrainGenerator(Seed);
        // Eine Stelle an Land, damit die Welterzeugung dort kein Wasser kennt
        var (x, z) = Around(16, 40).First(p => !gen.GroundAt(p.X, p.Z).Flooded);
        int y = gen.GroundAt(x, z).Height;
        var pond = new Basin(y).Fill(x, y - 1, z, x + 3, y, z + 3);
        Assert.Equal(FishWater.Lake, FishHabitat.WaterAt(gen, pond, x, y, z), "ein gebauter Teich zählt als See");
        Assert.Equal(16, FishHabitat.Area(pond, x, y, z), "Fläche");
        Assert.True(FishHabitat.Capacity(16) == 2 && FishHabitat.Capacity(15) == 0, "ein kleiner Teich ernährt zwei Fische, ein kleinerer keinen");
        Assert.True(FishHabitat.Pick(FishWater.Lake, 12, 2, 16, 0) is not null, "im Teich lebt etwas");
        for (double r = 0; r < 1; r += 0.05)
            Assert.True(FishHabitat.Pick(FishWater.Lake, 12, 2, 16, r)!.Length < FishHabitat.LongFish, "nur kleine Arten");
        // tiefe Grube mit offenem Himmel: keine Höhle; mit Decke schon
        var pit = new Basin(y).Fill(x, y - 9, z, x + 4, y, z + 4, BlockIds.Air).Fill(x, y - 9, z, x + 4, y - 7, z + 4);
        Assert.Equal(FishWater.Lake, FishHabitat.WaterAt(gen, pit, x + 1, y - 7, z + 1), "offene Grube");
        pit.Fill(x, y, z, x + 4, y, z + 4, BlockIds.Planks);
        Assert.Equal(FishWater.Cave, FishHabitat.WaterAt(gen, pit, x + 1, y - 7, z + 1), "unter einer Decke");
        // flach, fließend oder unter Eis
        Assert.Equal(0, FishHabitat.Area(new Basin().Fill(0, 10, 0, 9, 10, 9), 4, 10, 4), "ein Block tief zählt nicht");
        Assert.Equal(100, FishHabitat.Area(new Basin().Fill(0, 10, 0, 9, 10, 9), 4, 10, 4, FishHabitat.WideWater, shallow: true), "außer für Elritzen");
        Assert.True(FishHabitat.MinnowRoom(FishHabitat.PuddleArea - 1) == 0 && FishHabitat.MinnowRoom(30) == 5 && FishHabitat.MinnowRoom(500) == FishHabitat.MostMinnows, "so viele in einem Tümpel");
        Assert.Equal(null, FishHabitat.SurfaceBlock(new Basin().Fill(0, 9, 0, 9, 10, 9, BlockIds.WaterFlow1), 4, 10, 4, 2, 4), "fließendes Wasser zählt nicht");
        var ice = new Basin().Fill(0, 6, 0, 9, 9, 9).Fill(0, 10, 0, 9, 10, 9, BlockIds.Ice);
        Assert.Equal(9, FishHabitat.SurfaceBlock(ice, 4, 10, 4, 0, 2) ?? -1, "unter Eis");
        Assert.Equal(FishHabitat.MostArea, FishHabitat.Area(ice, 4, 9, 4), "unter Eis ist auch Platz");
    }

    [Test]
    public static void SpeciesNeedTheirWaterTemperatureAndDepth()
    {
        foreach (var def in Fishes.All)
        {
            foreach (var water in Enum.GetValues<FishWater>())
                Assert.Equal((def.Water & water) != 0, FishHabitat.Suits(def, water, (def.MinTemp + def.MaxTemp) / 2, 8, 96), $"{def.Name} in {water}");
            var home = Enum.GetValues<FishWater>().First(w => (def.Water & w) != 0);
            Assert.True(!FishHabitat.Suits(def, home, def.MinTemp - 1, 8, 96) && !FishHabitat.Suits(def, home, def.MaxTemp + 1, 8, 96), $"{def.Name}: Temperatur");
            Assert.True(!FishHabitat.Suits(def, home, def.MinTemp + 1, FishHabitat.MinDepth(def) - 1, 96), $"{def.Name}: Tiefe");
            Assert.True(FishHabitat.MinArea(def) <= FishHabitat.MostArea, $"{def.Name}: passt in ein großes Gewässer");
            // kapitale Fische passen noch in die Mindesttiefe
            var (half, high) = FishHabitat.Extent(def, 1.5);
            Assert.True(high * 2 + 0.3 < FishHabitat.MinDepth(def) && half < 1.05, $"{def.Name}: Platz in der Mindesttiefe");
        }
        // Häufige Arten kommen öfter
        var count = new Dictionary<FishKind, int>();
        for (int i = 0; i < 1000; i++)
        {
            var kind = FishHabitat.Pick(FishWater.Lake, 12, 6, 96, (i + 0.5) / 1000)!.Kind;
            count[kind] = count.GetValueOrDefault(kind) + 1;
        }
        Assert.True(count[FishKind.Perch] > count[FishKind.Pike] && count[FishKind.Pike] > count[FishKind.Catfish], "Barsch vor Hecht vor Wels");
        Assert.True(!count.ContainsKey(FishKind.Herring) && !count.ContainsKey(FishKind.CaveFish), "Meer und Höhle bleiben unter sich");

        // am warmen Riff sind die bunten in der Überzahl, im kühlen Meer fehlen sie
        static bool Reef(FishKind k) => FishWays.Grazes(k) || FishWays.KeepsHome(k);
        FishKind[] Sea(double temperature) => [.. Enumerable.Range(0, 400).Select(i => FishHabitat.Pick(FishWater.Sea, temperature, 6, FishHabitat.MostArea, (i + 0.5) / 400)!.Kind)];
        var (warm, cool) = (Sea(26), Sea(9));
        Assert.True(warm.Count(Reef) > 200 && warm.Distinct().Count(Reef) == 14, $"warmes Meer: {string.Join(", ", warm.GroupBy(k => k).Select(k => $"{k.Count() / 4} % {k.Key}"))}");
        Assert.True(!cool.Any(Reef) && cool.Distinct().Count() >= 5, $"kühles Meer: {string.Join(", ", cool.Distinct())}");
    }

    [Test]
    public static void FishBiteBestAtTheirHour()
    {
        var perch = Fishes.Get(FishKind.Perch);
        var catfish = Fishes.Get(FishKind.Catfish);
        Assert.True(System.Math.Abs(FishHabitat.Bites(perch, 12) - perch.Bites.Day) < 1e-9 && System.Math.Abs(FishHabitat.Bites(perch, 6) - perch.Bites.Dusk) < 1e-9
            && System.Math.Abs(FishHabitat.Bites(perch, 0) - perch.Bites.Night) < 1e-9, "Tag, Dämmerung, Nacht");
        Assert.True(FishHabitat.Bites(catfish, 23) > 3 * FishHabitat.Bites(catfish, 12), "der Wels jagt nachts");
        for (double h = 0; h < 24; h += 0.05)
            Assert.True(System.Math.Abs(FishHabitat.Bites(catfish, h) - FishHabitat.Bites(catfish, (h + 0.05) % 24)) < 0.12, $"kein Sprung um {h:0.00} Uhr");
    }

    [Test]
    public static void FishKeepTheirDistanceToTheWalls()
    {
        var world = new Basin().Fill(0, 8, 0, 4, 10, 4);
        Assert.True(FishHabitat.Fits(world, new Vec3d(2.5, 9.5, 2.5), 0.5, 0.2), "in der Mitte");
        Assert.True(!FishHabitat.Fits(world, new Vec3d(0.4, 9.5, 2.5), 0.5, 0.2), "zu nah an der Wand");
        Assert.True(!FishHabitat.Fits(world, new Vec3d(2.5, 8.1, 2.5), 0.5, 0.2), "zu nah am Grund");
        Assert.True(!FishHabitat.Fits(world, new Vec3d(2.5, 10.8, 2.5), 0.5, 0.2), "der Rücken ragt aus dem Wasser");
        Assert.True(FishHabitat.Fits(world, new Vec3d(2.5, 10.6, 2.5), 0.5, 0.2), "dicht unter der Fläche");
        double free = FishHabitat.Reach(world, new Vec3d(1, 9.5, 2.5), new Vec3d(12, 9.5, 2.5), 0.5, 0.2);
        Assert.True(free is > 2.9 and <= 3.5, $"bis kurz vor die Wand: {free}");
        Assert.True(FishHabitat.RoomNear(world, new Vec3d(-0.4, 9.5, 2.5), 0.3, 0.1) is { } room && FishHabitat.Fits(world, room, 0.3, 0.1), "neben der Wand ist Platz");
        Assert.True(FishHabitat.RoomNear(world, new Vec3d(-4, 9.5, 2.5), 0.3, 0.1) is null, "weit weg nicht");
    }
}
