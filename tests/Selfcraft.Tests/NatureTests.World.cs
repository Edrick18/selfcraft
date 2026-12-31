using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

// Wo die Gruppe Natur in der Welt steht
public static partial class NatureTests
{
    private const int S = WorldConstants.ChunkSize, Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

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

    private static Dictionary<ushort, int> Count(TerrainGenerator gen, IEnumerable<ChunkPos> chunks)
    {
        var all = new System.Collections.Concurrent.ConcurrentDictionary<ushort, int>();
        Parallel.ForEach(chunks, pos =>
        {
            var chunk = gen.Generate(pos);
            for (int i = 0; i < S * S * S; i++)
                if (chunk.Get(i & 31, i >> 10, (i >> 5) & 31) is var id && (Nature.Is(id) || Waterlife.IsReefRock(id))) all.AddOrUpdate(id, 1, (_, n) => n + 1);
        });
        return new(all);
    }

    /// <summary>Chunks um die Weltmitte, in denen das Meer mitteltief ist.</summary>
    private static List<ChunkPos> SeaChunks(TerrainGenerator gen, int most, int shallow, int deep)
    {
        var found = new List<ChunkPos>();
        for (int r = 0; r < 90 && found.Count < most; r++)
        for (int k = 0; k < 8 && found.Count < most; k++)
        {
            int x = C + (k % 3 - 1) * r * 96 + 16, z = C + (k / 3 - 1) * r * 96 + 16;
            if (gen.GroundAt(x, z) is not { Water: Sea } g || Sea - g.Height < shallow || Sea - g.Height > deep) continue;
            for (int cy = g.Height - 6 >> 5; cy <= Sea >> 5; cy++) found.Add(new ChunkPos(x >> 5, cy, z >> 5));
        }
        return [.. found.Distinct()];
    }

    [Test]
    public static void WarmReefsShowTheWholeVariety()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 27 };
        var found = Count(gen, SeaChunks(gen, 90, 4, 22));
        Console.WriteLine($"      {found.Keys.Count(Nature.IsCoral)} Korallen, {found.Keys.Count(Nature.IsSponge)} Schwämme, {found.Keys.Count(Nature.IsAnemone)} Anemonen, {found.Keys.Count(Nature.IsGrowth)} Aufwuchs");
        Assert.True(found.Keys.Count(Nature.IsCoral) >= 20, "fast alle weiteren Korallen");
        Assert.True(found.Keys.Count(Nature.IsSponge) >= 10 && found.Keys.Count(Nature.IsAnemone) >= 8 && found.Keys.Count(Nature.IsGrowth) >= 15, "Schwämme, Anemonen und Aufwuchs in ihren Farben");
        Assert.Equal(6, found.Keys.Count(Waterlife.IsReefRock), "Korallenfels in sechs Farben");
        Assert.True(found.Keys.Any(Nature.IsDeadInWater) && !found.Keys.Any(Nature.IsDead), "tote stehen im Wasser");
        Assert.True(found.Where(p => Nature.IsDeadInWater(p.Key)).Sum(p => p.Value) * 8 < found.Where(p => Nature.IsCoral(p.Key)).Sum(p => p.Value), "und sind selten");
        Assert.True(Enumerable.Range(BlockIds.ColouredEelgrass, 3).All(id => found.ContainsKey((ushort)id)), "buntes Seegras");
        Assert.True(found.ContainsKey(BlockIds.FanWorms) && found.ContainsKey(BlockIds.BoneWorms), "Würmer");
    }

    [Test]
    public static void CoolSeasAndLakesGrowTheirPlants()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 11 };
        var sea = Count(gen, SeaChunks(gen, 60, 2, 12));
        Assert.True(sea.ContainsKey(BlockIds.SeaLace) && sea.ContainsKey(BlockIds.IrishMoss), "Meersaite und Knorpeltang im kühlen Meer");
        Assert.True(!sea.Keys.Any(id => Nature.IsCoral(id) || Nature.IsAnemone(id) && id != BlockIds.SeaAnemone), "keine Riffe");

        var lakes = LakeChunks(gen, 14);
        var fresh = Count(gen, lakes);
        Console.WriteLine($"      {lakes.Count} Seechunks: {string.Join(", ", fresh.Select(p => $"{BlockRegistry.Get(p.Key).Name} {p.Value}"))}");
        foreach (ushort id in new[] { BlockIds.SpikedMilfoil, BlockIds.NorthernMilfoil, BlockIds.ParrotFeather }) Assert.True(fresh.ContainsKey(id), BlockRegistry.Get(id).Name + " in Seen");
    }

    [Test]
    public static void TuleStandsOnMildShoresOnly()
    {
        Dictionary<ushort, int> Shore(double mean)
        {
            var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => mean };
            return Count(gen, LakeChunks(gen, 18));
        }
        Assert.True(Shore(11).ContainsKey(BlockIds.Tule), "am milden Ufer steht Teichbinse");
        Assert.True(!Shore(27).ContainsKey(BlockIds.Tule), "in den Tropen nicht");
    }

    /// <summary>Die Chunks rings um die nächsten Seen, in Höhe des Wassers.</summary>
    private static HashSet<ChunkPos> LakeChunks(TerrainGenerator gen, int lakes)
    {
        var found = new HashSet<ChunkPos>();
        foreach (var l in gen.LakesNear(C, C, 2500).Where(l => l.Radius >= 10).Take(lakes))
            for (int z = l.Z - (int)l.Radius - 6 >> 5; z <= l.Z + (int)l.Radius + 6 >> 5; z++)
            for (int x = l.X - (int)l.Radius - 6 >> 5; x <= l.X + (int)l.Radius + 6 >> 5; x++)
            for (int y = l.Level - 12 >> 5; y <= l.Level + 2 >> 5; y++) found.Add(new ChunkPos(x, y, z));
        return found;
    }

    // ---------------- Rinnsale ----------------

    /// <summary>Kann Wasser hier hinein? Pflanzen im Wasser sind selbst Quellen.</summary>
    private static bool Open(ushort id) => BlockRegistry.IsFreeOnLand(id);

    /// <summary>Die Regel des Servers (<c>GameServer.WantedWaterLevel</c>) für Stellen ohne gemeißelte Blöcke.</summary>
    private static int Wanted(IBlockAccess w, BlockPos p)
    {
        int best = 99, near = 0;
        foreach (var (dx, dz) in Sides)
        {
            int level = BlockRegistry.FlowLevel(w.GetBlock(p.X + dx, p.Y, p.Z + dz));
            if (level < 0) continue;
            ushort below = w.GetBlock(p.X + dx, p.Y - 1, p.Z + dz);
            if (level == 0) near++;
            else if (Open(below) || BlockRegistry.IsLiquid(below)) continue;
            best = System.Math.Min(best, level + 1);
        }
        if (near >= 2 && !Open(w.GetBlock(p.X, p.Y - 1, p.Z))) return 0;
        if (BlockRegistry.IsLiquid(w.GetBlock(p.X, p.Y + 1, p.Z))) return 1;
        return best <= BlockIds.WaterFlowLevels ? best : -1;
    }

    /// <summary>
    /// Rinnsale stehen so in der Welt, wie der Server sie rechnen würde: Wer daneben gräbt, löst keine Flut aus. Sie fallen über mehrere Stufen, und es gibt
    /// sie nur im Regenland.
    /// </summary>
    [Test]
    public static void RivuletsRunDownhillAndStandStill()
    {
        int found = 0, off = 0, cells = 0, drop = 0;
        foreach (long seed in (long[])[4711, 777])
        {
            var climate = new Climate(seed, new WorldSettings(), C);
            var gen = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature };
            var world = new Made(gen);
            int here = 0, seen = 0;
            for (int j = -60; j <= 60 && here < 25; j += 3)
            for (int i = -60; i <= 60 && here < 25; i += 3)
            {
                seen++;
                var pools = gen.RivuletNear(C + i * S, C + j * S);
                if (pools.Count == 0) continue;
                here++;
                drop += pools.Max(p => p.Y) - pools.Min(p => p.Y);
                foreach (var (x, y, z) in pools)
                    for (int dy = -2; dy <= 5; dy++)
                    for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        var p = new BlockPos(x + dx, y + dy, z + dz);
                        ushort id = world.GetBlock(p.X, p.Y, p.Z);
                        int level = BlockRegistry.FlowLevel(id);
                        if (level == 0 || level < 0 && !Open(id)) continue;
                        cells++;
                        if (Wanted(world, p) != level) off++;
                    }
            }
            Console.WriteLine($"      {seed}: {here} Rinnsale in {seen} Chunk-Säulen");
            found += here;
        }
        Console.WriteLine($"      im Mittel {drop / (double)System.Math.Max(1, found):0.0} Blöcke Gefälle, {off} von {cells} Feldern rückten nach");
        Assert.True(found >= 20, $"nur {found} Rinnsale");
        Assert.True(off <= cells / 200, $"{off} von {cells} Feldern rückten nach");
    }

    [Test]
    public static void WaterSeepsFromCaveWalls()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 12 };
        int seeps = 0, off = 0;
        for (int i = 0; i < 260; i++)
        {
            int cx = (C >> 5) + i % 20 * 3, cz = (C >> 5) + i / 20 * 3, h = gen.SurfaceHeight(cx * S + 16, cz * S + 16);
            if (h < Sea) continue;
            var pos = new ChunkPos(cx, 1 + i % 2, cz);
            var chunk = gen.Generate(pos);
            for (int y = 4; y < S - 2; y++)
            for (int z = 1; z < S - 1; z++)
            for (int x = 1; x < S - 1; x++)
            {
                if (chunk.Get(x, y, z) != BlockIds.WaterFlow1) continue;
                seeps++;
                bool fed = chunk.Get(x, y + 1, z) == BlockIds.WaterFlow1 || Sides.Any(d => chunk.Get(x + d.X, y, z + d.Z) == BlockIds.Water);
                bool stands = chunk.Get(x, y - 1, z) is BlockIds.WaterFlow1 or BlockIds.Water;
                if (!fed || !stands) off++;
            }
        }
        Console.WriteLine($"      {seeps} Felder fallendes Wasser unter der Erde, {off} ohne Zulauf oder Lache");
        Assert.True(seeps > 10 && off == 0, $"{seeps} Felder, {off} falsch");
    }

    // ---------------- Wald, Quelle, Ruine ----------------

    [Test]
    public static void LichensHangInMoistForests()
    {
        var climate = new Climate(4711, new WorldSettings(), C);
        var gen = new TerrainGenerator(4711) { MeanTemperature = climate.MeanTemperature };
        var kinds = new Dictionary<ushort, int>();
        int loose = 0;
        for (int j = -8; j <= 8; j++)
        for (int i = -8; i <= 8; i++)
        {
            int x = C + i * 640, z = C + j * 1920, h = gen.SurfaceHeight(x, z);
            if (h <= Sea) continue;
            for (int cy = h >> 5; cy <= h + 12 >> 5; cy++)
            {
                var chunk = gen.Generate(new ChunkPos(x >> 5, cy, z >> 5));
                for (int y = 0; y < S - 1; y++)
                for (int k = 0; k < S * S; k++)
                {
                    ushort id = chunk.Get(k & 31, y, k >> 5);
                    if (!Nature.IsLichen(id)) continue;
                    kinds[id] = kinds.GetValueOrDefault(id) + 1;
                    ushort above = chunk.Get(k & 31, y + 1, k >> 5);
                    if (above != id && !Trees.IsLeaves(above)) loose++;
                }
            }
        }
        Console.WriteLine($"      {string.Join(", ", kinds.Select(p => $"{BlockRegistry.Get(p.Key).Name} {p.Value}"))}, {loose} ohne Halt");
        Assert.True(kinds.Count == 2, "beide Flechten kommen vor");
        Assert.True(loose <= kinds.Values.Sum() / 50, $"{loose} hängen in der Luft");
    }

    [Test]
    public static void MatsRingHotSpringsFromHotToCool()
    {
        var climate = new Climate(4711, new WorldSettings(), C);
        var gen = new TerrainGenerator(4711) { MeanTemperature = climate.MeanTemperature, Options = new WorldGenOptions { Geology = 0.4 } };
        var far = new Dictionary<int, List<double>>();
        int springs = 0;
        for (int k = 0; k < 4000 && springs < 14; k++)
        {
            int cx = C / TerrainGenerator.HotCell + k % 60 - 30, cz = C / TerrainGenerator.HotCell + k / 60 - 30;
            foreach (var s in gen.SpringsOf(cx, cz))
            {
                springs++;
                var world = new Made(gen);
                for (int dz = -6; dz <= 6; dz++)
                for (int dx = -6; dx <= 6; dx++)
                for (int y = s.Y - 1; y <= s.Y + 1; y++)
                    if (world.GetBlock(s.X + dx, y, s.Z + dz) is var id && Nature.IsMat(id) && System.Math.Sqrt(dx * dx + dz * dz) - s.Radius < 3) // weiter draußen gehören sie zur Nachbarquelle
                        (far.TryGetValue(id - BlockIds.HotMat0, out var l) ? l : far[id - BlockIds.HotMat0] = []).Add(System.Math.Sqrt(dx * dx + dz * dz) - s.Radius);
            }
        }
        Assert.True(springs >= 3 && far.Count == 4, $"{springs} Quellen, {far.Count} Farben");
        for (int m = 1; m < 4; m++) Assert.True(far[m].Average() > far[m - 1].Average(), $"{Nature.Mats[m].Celsius} °C liegt weiter außen als {Nature.Mats[m - 1].Celsius} °C");
    }

    [Test]
    public static void RuinsHoldCarcassesAndOldHay()
    {
        int ruins = 0;
        var kinds = new Dictionary<ushort, int>();
        foreach (var def in StructureRegistry.All)
            for (int k = 0; k < 16; k++)
            {
                var gen = new TerrainGenerator(99 + k) { StructureDefs = [def] };
                var build = StructurePlan.Create(gen, def, C + 900 + k * 170, C - 700, k % 4).Build();
                int here = 0;
                foreach (var (p, id) in build.Blocks)
                {
                    if (!Nature.IsCarcass(id) && !Nature.IsHay(id)) continue;
                    here++;
                    kinds[Nature.ItemOf(id)] = kinds.GetValueOrDefault(Nature.ItemOf(id)) + 1;
                    Assert.True(build.Blocks.TryGetValue(p.Offset(0, -1, 0), out ushort under) && BlockRegistry.IsOpaque(under), $"{def.Name}: {BlockRegistry.Get(id).Name} liegt auf festem Grund");
                    Assert.True(!build.Markers.Any(m => m.Pos == p), $"{def.Name}: {BlockRegistry.Get(id).Name} auf der Stelle eines Bewohners");
                }
                Assert.True(here <= 6, $"{def.Name}: {here} Stücke sind zu viele");
                ruins++;
            }
        Console.WriteLine($"      in {ruins} Ruinen: {string.Join(", ", kinds.Select(k => $"{BlockRegistry.Get(k.Key).Name} {k.Value}"))}");
        Assert.True(kinds.Count == Nature.Carcasses.Length + 1, "alle sechs Kadaver und altes Heu");
        Assert.True(kinds.Values.Sum() < ruins * 2, $"wenige je Ruine: {kinds.Values.Sum()} in {ruins}");
    }
}
