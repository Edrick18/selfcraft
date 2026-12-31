using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Große Orte (Dorfruine, Friedhof, Brücke, Aquädukt) und die kleinen Orte aus <c>PlaceStructures.cs</c>: Lage, Bauweise, Wege und Truhen.</summary>
public static class SiteTests
{
    private const int C = WorldConstants.WorldCenter, Cell = StructureSites.CellSize, S = WorldConstants.ChunkSize;

    private static TerrainGenerator World(long seed) =>
        new(seed) { MeanTemperature = new Climate(seed, new WorldSettings(), C).MeanTemperature };

    private static readonly Dictionary<long, BuiltSite[]> Known = [];

    /// <summary>Alle Orte der acht mal acht Zellen um den Start.</summary>
    private static BuiltSite[] Around(long seed)
    {
        lock (Known)
        {
            if (Known.TryGetValue(seed, out var known)) return known;
            var gen = World(seed);
            return Known[seed] = [.. from cz in Enumerable.Range(-4, 8) from cx in Enumerable.Range(-4, 8) let site = gen.Structures.Sites!.SiteOfCell(C / Cell + cx, C / Cell + cz) where site is not null select site];
        }
    }

    internal static BuiltSite[] Every(SiteKind kind) => [.. new long[] { 4711, 99 }.SelectMany(Around).Where(s => s.Kind == kind)];

    [Test]
    public static void SitesFollowTheSeedInAnyOrderAndKeepTheStartClear()
    {
        var there = Around(4711);
        var gen = World(4711);
        var again = new List<BuiltSite>();
        for (int cz = 3; cz >= -4; cz--) // von hinten nach vorn gefragt
        for (int cx = 3; cx >= -4; cx--)
            if (gen.Structures.Sites!.SiteOfCell(C / Cell + cx, C / Cell + cz) is { } site) again.Add(site);
        again.Reverse();
        Assert.Equal(there.Length, again.Count, "gleich viele Orte");
        foreach (var (a, b) in there.Zip(again))
        {
            Assert.True(a.Kind == b.Kind && a.Epoch == b.Epoch && a.Parts.Count == b.Parts.Count, "gleiche Art");
            foreach (var (p, q) in a.Parts.Zip(b.Parts))
                Assert.True((p.X, p.Z, p.GroundY, p.Rotation, p.Seed, p.Def.Key) == (q.X, q.Z, q.GroundY, q.Rotation, q.Seed, q.Def.Key), $"{p.Def.Name}: gleiche Lage");
            int cx = System.Math.DivRem(a.MinX, Cell).Quotient, cz = a.MinZ / Cell;
            Assert.True(a.MaxX / Cell == cx && a.MaxZ / Cell == cz, $"{a.Kind}: bleibt in seiner Zelle");
            foreach (var p in a.Parts)
            {
                double dx = System.Math.Max(0, System.Math.Max(p.MinX - C, C - p.MaxX)), dz = System.Math.Max(0, System.Math.Max(p.MinZ - C, C - p.MaxZ));
                Assert.True(System.Math.Sqrt(dx * dx + dz * dz) >= StructureSites.SpawnClear - 1, $"{a.Kind}: {System.Math.Sqrt(dx * dx + dz * dz):0} Blöcke vom Start");
            }
        }
    }

    [Test]
    public static void EveryKindIsFoundOftenEnoughButNotEverywhere()
    {
        var all = new long[] { 4711, 99, 2025 }.SelectMany(Around).ToArray();
        int cells = 3 * 64;
        foreach (var kind in Enum.GetValues<SiteKind>())
        {
            int n = all.Count(s => s.Kind == kind);
            Console.WriteLine($"    {kind}: {n} auf {cells} Feldern");
            Assert.True(n >= cells / 20 && n <= cells / 3, $"{kind}: {n} auf {cells} Feldern");
        }
        Assert.True(all.Length < cells * 0.75, "es bleibt leeres Land");
    }

    [Test]
    public static void ChunksOfASiteAreTheSameInAnyOrder()
    {
        foreach (var kind in Enum.GetValues<SiteKind>())
        {
            var site = Around(99).First(s => s.Kind == kind);
            var chunks = site.Parts.SelectMany(ChunksOf).Distinct().ToList();
            if (chunks.Count > 60) chunks = [.. chunks.Where((_, i) => i % (chunks.Count / 60 + 1) == 0)];
            var (a, b) = (World(99), World(99));
            var first = chunks.ToDictionary(p => p, p => a.Generate(p));
            chunks.Reverse();
            foreach (var p in chunks)
            {
                var other = b.Generate(p);
                for (int y = 0; y < S; y++)
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                    if (first[p].Get(x, y, z) != other.Get(x, y, z)) Assert.True(false, $"{kind}: Chunk {p} bei {x},{y},{z} verschieden");
            }
        }
    }

    [Test]
    public static void GravesStandInTheOpenNotInTheHill()
    {
        foreach (var site in Every(SiteKind.Graveyard))
        {
            var world = new Loaded(World(Around(99).Contains(site) ? 99 : 4711));
            var plan = site.Parts[0];
            int buried = 0, stones = 0;
            foreach (var (p, id) in plan.Build().Blocks.Where(b => Graves.IsStone(b.Value) && b.Key.Y == plan.GroundY + 1))
            {
                stones++;
                if (new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Count(d => world.Get(p.X + d.Item1, p.Y, p.Z + d.Item2) is BlockIds.Grass or BlockIds.Dirt or BlockIds.Sand) >= 2) buried++;
            }
            Assert.True(stones >= 12 && buried == 0, $"Friedhof bei {plan.X - C}, {plan.Z - C}: {buried} von {stones} Steinen stecken in der Erde");
        }
    }

    private static IEnumerable<ChunkPos> ChunksOf(StructurePlan p)
    {
        for (int cy = System.Math.Max(0, p.MinY >> 5); cy <= System.Math.Min(WorldConstants.ChunkColumnHeight - 1, p.MaxY >> 5); cy++)
        for (int cz = p.MinZ >> 5; cz <= p.MaxZ >> 5; cz++)
        for (int cx = p.MinX >> 5; cx <= p.MaxX >> 5; cx++) yield return new ChunkPos(cx, cy, cz);
    }

    [Test]
    public static void SingleStructuresKeepOutOfTheSites()
    {
        var gen = World(4711);
        int beside = 0;
        foreach (var site in Around(4711))
            foreach (var plan in gen.Structures.PlansIn(site.MinX - 60, site.MinZ - 60, site.MaxX + 60, site.MaxZ + 60).Where(p => StructureRegistry.All.Any(d => d.Key == p.Def.Key)))
            {
                beside++;
                foreach (var part in site.Parts) Assert.True(!part.Overlaps(plan.MinX, plan.MinZ, plan.MaxX, plan.MaxZ), $"{plan.Def.Name} steht in {part.Def.Name}");
            }
        Assert.True(beside > 10, $"nur {beside} Bauwerke neben großen Orten");
    }

    // ---------------- Bauweise ----------------

    [Test]
    public static void NothingFloats()
    {
        var faults = new List<string>();
        foreach (var kind in Enum.GetValues<SiteKind>())
            foreach (var site in Every(kind).Take(4))
            {
                var world = new Loaded(World(Around(99).Contains(site) ? 99 : 4711));
                foreach (var part in kind == SiteKind.Aqueduct ? site.Parts.Where((_, i) => i % 3 == 0) : site.Parts)
                {
                    int x0 = part.MinX - 2, x1 = part.MaxX + 2, z0 = part.MinZ - 2, z1 = part.MaxZ + 2, y0 = part.MinY - 1, y1 = part.MaxY + 4;
                    bool Solid(BlockPos p) => BlockRegistry.IsSolid(world.Get(p.X, p.Y, p.Z));
                    var seen = new HashSet<BlockPos>();
                    var queue = new Queue<BlockPos>();
                    for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++) // der Boden, und was am Rand aus der Nachbarschaft hereinragt
                        if ((y == y0 || x == x0 || x == x1 || z == z0 || z == z1) && Solid(new(x, y, z)) && seen.Add(new(x, y, z))) queue.Enqueue(new(x, y, z));
                    while (queue.TryDequeue(out var p))
                        foreach (var q in new[] { p.Offset(1, 0, 0), p.Offset(-1, 0, 0), p.Offset(0, 1, 0), p.Offset(0, -1, 0), p.Offset(0, 0, 1), p.Offset(0, 0, -1) })
                            if (q.X >= x0 && q.X <= x1 && q.Z >= z0 && q.Z <= z1 && q.Y >= y0 && q.Y <= y1 && Solid(q) && seen.Add(q)) queue.Enqueue(q);
                    foreach (var (p, id) in part.Build().Blocks)
                        if (BlockRegistry.IsSolid(id) && BlockRegistry.Get(id).Material != BlockMaterial.Plant && !Trees.IsLeaves(id) && world.Get(p.X, p.Y, p.Z) == id && !seen.Contains(p))
                            faults.Add($"{part.Def.Name} bei {part.X - C},{part.Z - C}: {BlockRegistry.Get(id).Name} bei {p.X - part.X},{p.Y - part.GroundY},{p.Z - part.Z}");
                }
            }
        Assert.True(faults.Count == 0, $"{faults.Count} schweben:\n" + string.Join("\n", faults.Take(20)));
    }

    /// <summary>Die Welt aus fertigen Chunks.</summary>
    private sealed class Loaded(TerrainGenerator gen)
    {
        private readonly Dictionary<ChunkPos, Chunk> _chunks = [];

        public ushort Get(int x, int y, int z)
        {
            if (y < 0 || y >= WorldConstants.WorldHeight) return BlockIds.Air;
            var key = new ChunkPos(x >> 5, y >> 5, z >> 5);
            if (!_chunks.TryGetValue(key, out var chunk)) _chunks[key] = chunk = gen.Generate(key);
            return chunk.Get(x & 31, y & 31, z & 31);
        }

        /// <summary>Kann man hier stehen? Zwei Blöcke Luft über festem Grund.</summary>
        public bool Stand(int x, int y, int z) => BlockRegistry.IsSolid(Get(x, y - 1, z)) && !BlockRegistry.IsSolid(Get(x, y, z)) && !BlockRegistry.IsSolid(Get(x, y + 1, z)) && Get(x, y, z) != BlockIds.Water;
    }

    /// <summary>Wohin man zu Fuß kommt, ohne zu schwimmen: einen Block hinauf, höchstens drei hinab.</summary>
    private static bool Walk(Loaded world, BuiltSite site, BlockPos from, Func<BlockPos, bool> arrived)
    {
        var seen = new HashSet<BlockPos> { from };
        var queue = new Queue<BlockPos>([from]);
        while (queue.TryDequeue(out var p))
        {
            if (arrived(p)) return true;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                for (int dy = 1; dy >= -3; dy--)
                {
                    var q = p.Offset(dx, dy, dz);
                    if (q.X < site.MinX || q.X > site.MaxX || q.Z < site.MinZ || q.Z > site.MaxZ || !world.Stand(q.X, q.Y, q.Z)) continue;
                    if (seen.Add(q)) queue.Enqueue(q);
                    break;
                }
        }
        return false;
    }

    [Test]
    public static void ManyBridgesCanBeWalkedAcross()
    {
        int whole = 0, all = 0;
        foreach (long seed in new long[] { 4711, 99 })
        {
            var world = new Loaded(World(seed));
            foreach (var site in Around(seed).Where(s => s.Kind == SiteKind.Bridge))
            {
                all++;
                var (a, b) = (site.Parts[0], site.Parts[^1]);
                bool alongX = a.Z == b.Z;
                int Top(StructurePlan p)
                {
                    int y = p.MaxY + 2;
                    while (y > 1 && !BlockRegistry.IsSolid(world.Get(p.X, y - 1, p.Z))) y--;
                    return y;
                }
                // nur über das Bauwerk selbst: durch eine Schlucht darunter zählt nicht
                int least = System.Math.Min(Top(a), Top(b)) - 6;
                if (Walk(world, site, new(a.X, Top(a), a.Z), p => p.Y > least && (alongX ? System.Math.Abs(p.X - b.X) <= 1 : System.Math.Abs(p.Z - b.Z) <= 1))) whole++;
            }
        }
        Console.WriteLine($"    {whole} von {all} Brücken begehbar");
        Assert.True(all >= 10 && whole >= all * 0.35 && whole < all, $"{whole} von {all} Brücken begehbar");
    }

    [Test]
    public static void AqueductsAreLongArchesWithGapsAndAWayUp()
    {
        foreach (var site in Every(SiteKind.Aqueduct))
        {
            Assert.True(System.Math.Max(site.MaxX - site.MinX, site.MaxZ - site.MinZ) >= 300, "über 300 Blöcke lang");
            var tower = site.Parts[0];
            var build = tower.Build();
            Assert.Equal(2, build.Chests.Count, "zwei Truhen im Wasserhaus");
            var ladder = build.Blocks.Where(b => Ladders.Is(b.Value)).Select(b => b.Key).OrderBy(p => p.Y).ToList();
            Assert.True(ladder.Count >= 5 && ladder[^1].Y - ladder[0].Y == ladder.Count - 1, "die Leiter hat keine Lücke");
            Assert.True(build.Chests.Any(c => RuinChests.RichOf(c.Block) && System.Math.Abs(c.Pos.Y - ladder[^1].Y) <= 1), "oben an der Leiter steht die gute Truhe");
        }
    }

    [Test]
    public static void VillagesHaveHousesWellFieldsAndRicherLoot()
    {
        int rich = 0, chests = 0;
        var walls = new HashSet<ushort>();
        foreach (var site in Every(SiteKind.Village))
        {
            var houses = site.Parts.Where(p => p.Def.Key == "village_ruin").ToList();
            Assert.True(houses.Count is >= 5 and <= 10, $"{houses.Count} Häuser");
            Assert.True(houses.Select(h => h.Build().Blocks.Count).Distinct().Count() >= 4, "verschiedene Häuser");
            Assert.Equal(1, site.Parts.Count(p => p.Def.Key == "village_well"), "ein Brunnen");
            var ground = site.Parts.Single(p => p.Def.Key == "village_ground");
            Assert.True(ReferenceEquals(ground, site.Parts[0]), "der Grund kommt zuerst, die Häuser stehen darauf");
            foreach (var house in houses)
            {
                Assert.True(!houses.Any(o => o != house && o.Overlaps(house.X - 2, house.Z - 2, house.X + 2, house.Z + 2)), "kein Haus im anderen");
                foreach (var chest in house.Build().Chests) { chests++; if (RuinChests.RichOf(chest.Block)) rich++; }
            }
            Assert.True(houses.Sum(h => h.Build().Chests.Count) >= 2, "mindestens zwei Truhen");
            foreach (ushort id in houses.SelectMany(h => h.Build().Blocks.Values).GroupBy(i => i).OrderByDescending(g => g.Count()).Take(6).Select(g => g.Key)) walls.Add(id);
        }
        Assert.True(rich >= chests * 0.25, $"{rich} von {chests} Truhen sind reich");
        Assert.True(walls.Count >= 12, "verschiedene Baustoffe");
    }

    [Test]
    public static void EveryClimateBuildsInItsOwnWay()
    {
        var gen = World(4711);
        var found = new Dictionary<ClimateZone, HashSet<ushort>>();
        foreach (int south in new[] { 0, 6000, 14000, 20000, -21000, -25000 })
            for (int cz = 0; cz < 8; cz++)
            for (int cx = -12; cx < 12; cx++)
            {
                if (gen.Structures.Sites!.SiteOfCell(C / Cell + cx, (C + south) / Cell + cz) is not { Kind: SiteKind.Village } site) continue;
                var ground = site.Parts.Single(p => p.Def.Key == "village_ground");
                var zone = gen.ZoneAt(ground.X, ground.Z);
                if (!found.ContainsKey(zone)) found[zone] = [.. site.Parts.Where(p => p.Def.Key == "village_ruin").SelectMany(p => p.Build().Blocks.Values)];
            }
        Console.WriteLine($"    Dörfer in {string.Join(", ", found.Keys)}");
        foreach (var zone in new[] { ClimateZone.Temperate, ClimateZone.Heath, ClimateZone.Savanna, ClimateZone.Desert }) Assert.True(found.ContainsKey(zone), $"kein Dorf in {zone}");
        Assert.True(found.ContainsKey(ClimateZone.Tundra) || found.ContainsKey(ClimateZone.Firn), "kein Dorf im Norden");
        static bool Mud(HashSet<ushort> ids) => ids.Contains(BlockIds.MudBrick) || ids.Contains(BlockIds.MudBrickDark);
        static bool Earth(HashSet<ushort> ids) => Enumerable.Range(0, 4).Any(f => ids.Contains(Roofs.Slope(RoofKind.Earth, f)));
        Assert.True(Mud(found[ClimateZone.Savanna]), "Savanne: Lehmziegel");
        Assert.True(!found[ClimateZone.Desert].Any(Roofs.Is), "Wüste: flache Dächer");
        Assert.True(Earth(found.GetValueOrDefault(ClimateZone.Tundra) ?? found[ClimateZone.Firn]), "Norden: Erddächer");
    }

    [Test]
    public static void TheyArePeacefulAndCarryChests()
    {
        foreach (var kind in Enum.GetValues<SiteKind>())
            foreach (var site in Every(kind))
            {
                var builds = site.Parts.Select(p => p.Build()).ToList();
                Assert.True(builds.All(b => b.Markers.All(m => m.Kind != MarkerKind.Spawn)), $"{kind}: hier erscheint niemand");
                Assert.True(builds.Sum(b => b.Chests.Count) >= 1, $"{kind}: ohne Truhe");
                foreach (var (part, build) in site.Parts.Zip(builds))
                {
                    foreach (var chest in build.Chests) Assert.True(build.Blocks[chest.Pos] == chest.Block && RuinChests.EpochOf(chest.Block) == part.Epoch, $"{kind}: Truhe der eigenen Epoche");
                    foreach (var (p, id) in build.Blocks)
                    {
                        Assert.True(p.X >= part.MinX && p.X <= part.MaxX && p.Z >= part.MinZ && p.Z <= part.MaxZ, $"{part.Def.Name}: Block außerhalb des Grundrisses");
                        Assert.True(WorldConstants.IsInsideHeight(p.Y) && BlockRegistry.Exists(id), $"{part.Def.Name}: Block {id} bei {p}");
                    }
                }
            }
        foreach (var site in Every(SiteKind.Graveyard))
        {
            var ids = site.Parts[0].Build().Blocks.Values.ToList();
            Assert.True(ids.Count(Graves.IsStone) >= 20, $"nur {ids.Count(Graves.IsStone)} Grabsteine");
            Assert.True(!ids.Any(i => i == MoreEarth.BonySoil), "keine Knochen im Friedhof");
        }
    }

    [Test]
    public static void FarLandAndMapShowThem()
    {
        var (gen, far) = (World(4711), new TerrainGenerator(4711) { MeanTemperature = new Climate(4711, new WorldSettings(), C).MeanTemperature, Distant = true });
        foreach (var kind in Enum.GetValues<SiteKind>())
        {
            int cells = 0, height = 0, block = 0;
            foreach (var site in Around(4711).Where(s => s.Kind == kind).Take(3))
                foreach (var part in site.Parts.Where((_, i) => kind != SiteKind.Aqueduct || i % 4 == 0))
                {
                    var tiles = new Dictionary<FarKey, FarTile>();
                    for (int cz = part.MinZ >> 5; cz <= part.MaxZ >> 5; cz++)
                    for (int cx = part.MinX >> 5; cx <= part.MaxX >> 5; cx++)
                    {
                        var scan = FarScan.Read(cx, cz, [.. Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => gen.Generate(new ChunkPos(cx, y, cz)))]);
                        var key = new FarKey(0, cx >> 2, cz >> 2);
                        if (!tiles.TryGetValue(key, out var tile)) tiles[key] = tile = far.FarTileAt(key);
                        foreach (var c in far.FarDiffer(scan))
                        {
                            int x = cx * S + (c.Index & 15) * 2, z = cz * S + (c.Index >> 4) * 2;
                            if (x < part.MinX || x >= part.MaxX || z < part.MinZ || z >= part.MaxZ) continue;
                            int i = FarTile.At((cx & 3) * 16 + (c.Index & 15), (cz & 3) * 16 + (c.Index >> 4));
                            cells++;
                            if (System.Math.Abs(tile.Ground[i] + tile.Crown[i] - c.Ground - c.Crown) <= 1) height++;
                            if (tile.Top[i] == c.Top) block++;
                        }
                    }
                }
            Console.WriteLine($"    {kind}: {cells} Zellen, Höhe {100.0 * height / cells:0} %, Block {100.0 * block / cells:0} %");
            Assert.True(cells > 60 && height >= 0.93 * cells && block >= 0.93 * cells, $"{kind}: Höhe {height}, Block {block} von {cells}");
        }
    }

    // ---------------- kleine Orte ----------------

    [Test]
    public static void SmallPlacesArePeacefulAndTheIceStoreStaysInTheCold()
    {
        string[] keys = ["bathhouse", "theatre", "cloister_garden", "ice_store"];
        foreach (string key in keys)
        {
            var def = StructureRegistry.Find(key)!;
            var gen = World(1234);
            var (x, z) = StructureTests.LevelPlace(gen, def);
            var build = StructurePlan.Create(gen, def, x, z, 1).Build();
            Assert.True(build.Markers.All(m => m.Kind != MarkerKind.Spawn), $"{def.Name}: hier erscheint niemand");
            Assert.True(build.Chests.Any(c => RuinChests.RichOf(c.Block)), $"{def.Name}: eine gute Truhe");
        }
        var world = World(4711);
        var cold = StructureRegistry.Find("ice_store")!;
        int seen = 0;
        foreach (int north in new[] { 0, -24000 })
            for (int cz = 0; cz < 24; cz++)
            for (int cx = -24; cx < 24; cx++)
                if (world.Structures.PlanOfCell(C / 128 + cx, (C + north) / 128 + cz) is { } p && p.Def == cold)
                {
                    seen++;
                    int mx = (C / 128 + cx) * 128 + 64, mz = ((C + north) / 128 + cz) * 128 + 64;
                    Assert.True(world.ZoneAt(mx, mz) is ClimateZone.Tundra or ClimateZone.Firn, "nur in Tundra und Firn");
                }
        Assert.True(seen >= 3, $"{seen} Lager im hohen Norden");
    }

    [Test]
    public static void StructuresStandFarOutToo()
    {
        var gen = World(4711);
        foreach (int east in new[] { 6000, 14000 })
        {
            int found = 0;
            var epochs = new HashSet<Epoch>();
            for (int cz = -12; cz < 12; cz++)
            for (int cx = 0; cx < 24; cx++)
                if (gen.Structures.PlanOfCell((C + east) / 128 + cx, C / 128 + cz) is { } p) { found++; epochs.Add(p.Def.Epoch); }
            Assert.True(found >= 20 && epochs.Count >= 4, $"{east} Blöcke vom Start: {found} Bauwerke aus {epochs.Count} Epochen auf 576 Feldern");
        }
    }

    [Test]
    public static void TheLexiconTellsOfTheGreatSites()
    {
        var page = Lexicon.Find("guide:ruinen")!;
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        foreach (string name in new[] { "Dorfruine", "Alter Friedhof", "Alte Brücke", "Aquädukt", "Badehaus", "Altes Theater", "Klostergarten", "Vorratslager im Eis" })
            Assert.Equal(1, page.Parts.Where(p => p.Kind == PartKind.Table).SelectMany(p => p.Lines).Count(l => l.StartsWith(name + "|", StringComparison.Ordinal)), $"{name}: eine Zeile");
        Assert.True(text.Contains($"ab {StructureSites.SpawnClear} Blöcken"), "Abstand vom Start");
    }
}
