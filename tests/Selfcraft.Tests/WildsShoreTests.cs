using System.Collections.Concurrent;
using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Seen und Teiche im Land, ihre Ufer und was dort wächst: Rohrkolben, Schilf, Seerosen, Laichkraut.</summary>
public static class WildsShoreTests
{
    private const int Sea = WorldConstants.SeaLevel, Mid = WorldConstants.WorldCenter, S = WorldConstants.ChunkSize;

    private static readonly long[] Seeds = [1200474843721639755, 4711, 99, 123456789];

    private static readonly (int X, int Z)[] Beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static TerrainGenerator Gen(long seed) =>
        new(seed) { MeanTemperature = new Climate(seed, new WorldSettings(), Mid).MeanTemperature };

    /// <summary>Alle Chunks eines Quaders, nebeneinander erzeugt; außerhalb der Welt oder des Quaders liefert <see cref="Get"/> −1.</summary>
    private sealed class Area
    {
        private readonly ConcurrentDictionary<ChunkPos, Chunk> _chunks = new();

        public Area(TerrainGenerator gen, int x0, int z0, int x1, int z1, int y0, int y1)
        {
            var all = new List<ChunkPos>();
            for (int cy = y0 >> 5; cy <= y1 >> 5; cy++)
            for (int cz = z0 >> 5; cz <= z1 >> 5; cz++)
            for (int cx = x0 >> 5; cx <= x1 >> 5; cx++) all.Add(new ChunkPos(cx, cy, cz));
            Parallel.ForEach(all, p => _chunks[p] = gen.Generate(p));
        }

        public int Get(int x, int y, int z) =>
            _chunks.TryGetValue(new ChunkPos(x >> 5, y >> 5, z >> 5), out var c) ? c.Get(x & 31, y & 31, z & 31) : -1;
    }

    /// <summary>Der kleinste Quader um einen See mit seiner Böschung.</summary>
    private static int Around(LakeSite l) => (int)(l.Radius * 2.2) + 12;

    [Test]
    public static void NoLakeStandsAboveItsShore()
    {
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            var lakes = gen.LakesNear(Mid, Mid, 1400).Where(l => l.Radius < 32).Take(50).ToList();
            Assert.True(lakes.Count >= 40, $"Startzahl {seed}: nur {lakes.Count} Seen zum Prüfen");
            Parallel.ForEach(lakes, l =>
            {
                int r = Around(l), wet = 0;
                for (int z = l.Z - r; z <= l.Z + r; z++)
                for (int x = l.X - r; x <= l.X + r; x++)
                {
                    var g = gen.GroundAt(x, z);
                    if (!g.Flooded || g.Water == Sea || gen.IsRiver(x, z)) continue; // Bäche über dem Meer prüft RiverTests
                    wet++;
                    foreach (var (dx, dz) in Beside)
                    {
                        var n = gen.GroundAt(x + dx, z + dz);
                        Assert.True(n.Flooded ? n.Water == g.Water : n.Height >= g.Water,
                            $"Startzahl {seed}: Wasser bis {g.Water} bei {x} {z}, daneben Boden {n.Height} mit Wasser {n.Water}");
                        Assert.True(n.Flooded || !gen.IsSwamp(x + dx, z + dz, n.Height), $"Startzahl {seed}: See im Sumpf bei {x} {z}");
                    }
                }
                Assert.True(wet >= 8, $"Startzahl {seed}: Teich bei {l.X} {l.Z} hat nur {wet} Säulen Wasser");
            });
        }
    }

    [Test]
    public static void NoWaterBlockAboveTheSeaTouchesAirOrACave()
    {
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            // die nächsten, dazu die höchsten: am Berg sind Klippen und Höhlen am nächsten
            var near = gen.LakesNear(Mid, Mid, 1000).Where(l => l.Radius < 26).OrderBy(l => System.Math.Abs(l.X - Mid) + System.Math.Abs(l.Z - Mid)).ToList();
            foreach (var l in near.Take(3).Append(near.MaxBy(l => l.Level)).Distinct())
            {
                int r = Around(l), water = 0;
                var area = new Area(gen, l.X - r - 1, l.Z - r - 1, l.X + r + 1, l.Z + r + 1, l.Level - 16, l.Level + 1);
                for (int y = l.Level - 14; y <= l.Level; y++)
                for (int z = l.Z - r; z <= l.Z + r; z++)
                for (int x = l.X - r; x <= l.X + r; x++)
                {
                    if (y <= Sea || !BlockRegistry.IsStillWater((ushort)area.Get(x, y, z))) continue;
                    water++;
                    Firm(area.Get(x, y - 1, z), x, y - 1, z);
                    foreach (var (dx, dz) in Beside) Firm(area.Get(x + dx, y, z + dz), x + dx, y, z + dz);
                }
                Assert.True(water > 8, $"Startzahl {seed}: kein Wasser im See bei {l.X} {l.Z}");

                void Firm(int id, int x, int y, int z) => Assert.True(BlockRegistry.IsLiquid((ushort)id) /* auch der Fall eines Rinnsals (NatureTests) */ || id > 0 && BlockRegistry.IsSolid((ushort)id),
                    $"Startzahl {seed}: neben dem Wasser liegt {(id < 0 ? "nichts" : BlockRegistry.Get((ushort)id).Name)} bei {x} {y} {z}");
            }
        }
    }

    [Test]
    public static void LakesOfEverySizeLieAllOverTheLand()
    {
        Parallel.ForEach(Seeds, seed =>
        {
            var gen = Gen(seed);
            const int range = 1280, step = 64;
            var lakes = gen.LakesNear(Mid, Mid, range);
            int land = 0;
            for (int z = -range; z < range; z += step)
            for (int x = -range; x < range; x += step)
                if (gen.SurfaceHeight(Mid + x, Mid + z) >= Sea + TerrainGenerator.LakeLowest) land++;
            double each = System.Math.Sqrt((double)land * step * step / lakes.Count);
            Assert.True(each is > 180 and < 400, $"Startzahl {seed}: im Land alle {each:0} Blöcke ein Gewässer");
            Assert.True(lakes.Count(l => l.Radius < 6) >= 5 && lakes.Count(l => l.Radius > 15) >= 5, $"Startzahl {seed}: große und kleine Seen");
            foreach (var l in lakes)
            {
                Assert.True(l.Level >= Sea + TerrainGenerator.LakeLowest, "Seen liegen über dem Meer");
                Assert.True(l.Rocky == l.Level >= Sea + TerrainGenerator.TarnHeight, "Bergseen erkennt man an der Höhe");
                Assert.True(l.Depth >= 2 && l.Depth <= TerrainGenerator.LakeDeepest, $"Tiefe {l.Depth:0.0}");
            }
        });
    }

    [Test]
    public static void ASecondWorldInAnotherOrderIsTheSame()
    {
        var a = Gen(4711);
        var b = Gen(4711);
        var lake = a.LakesNear(Mid, Mid, 800).First(l => l.Radius > 15);
        b.LakesNear(Mid + 9000, Mid - 9000, 300); // erst ganz woanders suchen
        var order = new List<ChunkPos>();
        for (int cy = lake.Level - 16 >> 5; cy <= lake.Level + 2 >> 5; cy++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cx = -1; cx <= 1; cx++) order.Add(new ChunkPos((lake.X >> 5) + cx, cy, (lake.Z >> 5) + cz));
        var first = order.ToDictionary(p => p, a.Generate);
        order.Reverse();
        foreach (var p in order)
        {
            var other = b.Generate(p);
            for (int y = 0; y < S; y++)
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
                Assert.True(first[p].Get(x, y, z) == other.Get(x, y, z), $"Chunk {p} unterscheidet sich bei {x} {y} {z}");
        }
    }

    [Test]
    public static void StartAndStructuresKeepOutOfLakes()
    {
        int plans = 0;
        foreach (long seed in Seeds.Take(3))
        {
            var gen = Gen(seed);
            var spawn = gen.FindSpawn(Mid, Mid);
            Assert.True(!gen.GroundAt(spawn.X, spawn.Z).Flooded, $"Startzahl {seed}: Startpunkt im Wasser");
            int cell = Mid / StructureGrid.CellSize;
            for (int cz = -10; cz <= 10; cz++)
            for (int cx = -10; cx <= 10; cx++)
            {
                if (gen.Structures.PlanOfCell(cell + cx, cell + cz) is not { } p) continue;
                plans++;
                for (int z = p.MinZ; z <= p.MaxZ; z++)
                for (int x = p.MinX; x <= p.MaxX; x++)
                    Assert.True(gen.GroundAt(x, z).Water <= Sea, $"Startzahl {seed}: {p.Def.Key} berührt einen See bei {x} {z}");
            }
        }
        Assert.True(plans >= 20, $"nur {plans} Bauwerke zum Prüfen");
    }

    [Test]
    public static void ReedsAndLiliesGrowOnlyAtFreshWater()
    {
        var found = new ConcurrentDictionary<ushort, int>();
        foreach (long seed in Seeds.Take(2))
        {
            var gen = Gen(seed);
            foreach (var l in gen.LakesNear(Mid, Mid, 700).Take(8)) Check(gen, l.X, l.Z, 48);
            Check(gen, Mid, Mid, 128); // auch Fluss, Meer und Sumpf
        }
        foreach (ushort id in new[] { BlockIds.Cattail, BlockIds.CattailInWater, BlockIds.Reed, BlockIds.ReedInWater, BlockIds.WaterLily, BlockIds.WaterLilyBloom, BlockIds.Pondweed })
            Assert.True(found.GetValueOrDefault(id) >= 10, $"{BlockRegistry.Get(id).Key} wächst zu selten ({found.GetValueOrDefault(id)})");

        void Check(TerrainGenerator gen, int cx, int cz, int r)
        {
            var area = new Area(gen, cx - r, cz - r, cx + r - 1, cz + r - 1, Sea - 1, Sea + 95);
            Parallel.For(cz - r, cz + r, z =>
            {
                for (int x = cx - r; x < cx + r; x++)
                {
                    var g = gen.GroundAt(x, z);
                    int y = System.Math.Max(g.Height, g.Water) + 1, id = area.Get(x, y, z);
                    if (id < BlockIds.Cattail || id > BlockIds.Pondweed) continue;
                    found.AddOrUpdate((ushort)id, 1, (_, n) => n + 1);
                    string where = $"{BlockRegistry.Get((ushort)id).Name} bei {x} {y} {z}";
                    int depth = g.Water - g.Height;
                    bool wet = id is not (BlockIds.Cattail or BlockIds.Reed);
                    ushort under = (ushort)area.Get(x, y - 1, z);
                    Assert.True((wet ? BlockRegistry.IsStillWater(under) : under == area.Get(x, g.Height, z)) && wet == depth > 0, $"{where}: steht falsch");
                    Assert.True(id < BlockIds.WaterLily || !Streams.Is(under), $"{where}: Schwimmblätter treiben nicht auf einem Bach");
                    if (id is BlockIds.CattailInWater or BlockIds.ReedInWater) Assert.True(depth == 1, $"{where}: im {depth} tiefen Wasser");
                    if (!wet)
                        Assert.True(Enumerable.Range(1, 2).Any(d => Beside.Any(s => gen.GroundAt(x + s.X * d, z + s.Z * d).Flooded)), $"{where}: kein Wasser daneben");
                    if (g.Water > Sea) continue;
                    // auf Meereshöhe nur im Sumpf oder am Fluss, Schwimmblätter nie im Fluss
                    bool swamp = gen.IsSwamp(x, z, g.Height), river = gen.IsRiver(x, z) || Enumerable.Range(1, 6).Any(d => Beside.Any(s => gen.IsRiver(x + s.X * d, z + s.Z * d)));
                    Assert.True(swamp || river, $"{where}: am Meer");
                    if (id >= BlockIds.WaterLily) Assert.True(!gen.IsRiver(x, z), $"{where}: im Fluss");
                }
            });
        }
    }

    [Test]
    public static void InTheColdNothingFloatsOnTheWater()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -8 };
        foreach (var l in gen.LakesNear(Mid, Mid, 700).Take(6))
        {
            var area = new Area(gen, l.X - 40, l.Z - 40, l.X + 40, l.Z + 40, l.Level - 1, l.Level + 3);
            for (int y = l.Level; y <= l.Level + 2; y++)
            for (int z = l.Z - 40; z <= l.Z + 40; z++)
            for (int x = l.X - 40; x <= l.X + 40; x++)
                Assert.True(area.Get(x, y, z) is < BlockIds.Cattail or > BlockIds.Pondweed, $"Uferpflanze in der Kälte bei {x} {y} {z}");
        }
    }

    [Test]
    public static void ReedsGiveDryGrassAndEveryShapeIsPainted()
    {
        var rng = new Random(1);
        var knife = ItemRegistry.Tool(ItemIds.FlintKnife);
        for (ushort id = BlockIds.Cattail; id <= BlockIds.Pondweed; id++)
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def is { Solid: false, Replaceable: true } && BlockIds.IsWildOnly(id), $"{def.Key}: durchlässig und nur in der Welt");
            var hand = BlockDrops.Roll(id, null, rng);
            var cut = BlockDrops.Roll(id, knife, rng);
            if (BlockIds.IsReed(id)) // Vintage Story: je Pflanze ein Halm, mit der Hand wie mit dem Messer
                Assert.True(hand is [{ Id: ItemIds.ReedStalk, Count: 1 }] && cut.SequenceEqual(hand), $"{def.Key}: ein Schilfhalm");
            else Assert.True(hand is [{ Count: 1 } one] && one.Id == id && cut.SequenceEqual(hand), $"{def.Key}: kommt mit wie in Vintage Story");

            var heights = new HashSet<int>();
            for (int v = 0; v < Models.WildVariants(id); v++)
            {
                var boxes = Models.Wild(id, v)!;
                Assert.True(boxes.Count is > 0 and <= 40, $"{def.Key} {v}: {boxes.Count} Quader");
                heights.Add((int)boxes.Max(b => b.Y1));
                float low = boxes.Min(b => b.Y0);
                if (id is BlockIds.CattailInWater or BlockIds.ReedInWater) Assert.True(low == -16, $"{def.Key} {v}: steht auf dem Grund");
                foreach (var b in boxes)
                    Assert.True(b.Tile >= BlockRegistry.TileShore0 && b.Tile < BlockRegistry.TileShore0 + BlockRegistry.ShoreTiles, $"{def.Key} {v}: fremde Kachel");
            }
            if (BlockIds.IsReed(id)) Assert.True(heights.Count >= 5, $"{def.Key}: nur {heights.Count} Höhen");
        }
        for (int t = 0; t < BlockRegistry.ShoreTiles; t++)
        {
            int shown = 0;
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                if (TextureAtlas.PixelHi(BlockRegistry.TileShore0 + t, x, y).A > 0) shown++;
            Assert.True(shown > 60, $"Kachel {t} ist fast leer ({shown} Bildpunkte)");
        }
    }

    /// <summary>
    /// Ein See im Land taugt wie jedes Wasser: er füllt den Eimer und bewässert. Wer den Rand aufgräbt, bekommt einen Bach, keine Flut, und der
    /// See bleibt voll.
    /// </summary>
    [Test]
    public static void ABreachedShoreMakesABrookAndTheLakeStaysFull()
    {
        const long seed = 2025;
        var gen = Gen(seed);
        var start = gen.FindSpawn(Mid, Mid);
        var climate = new TerrainGenerator(seed) { MeanTemperature = new Climate(seed, new WorldSettings(), start.Z).MeanTemperature };
        // ein Ufer, hinter dem das Land abfällt: dort läuft am meisten aus
        (BlockPos Shore, (int X, int Z) Out, int Drop) best = default;
        foreach (var l in climate.LakesNear(start.X, start.Z, 700).Where(l => l.Radius is > 6 and < 30))
        foreach (var (dx, dz) in Beside)
        for (int k = 3; k < 60; k++)
        {
            int x = l.X + dx * k, z = l.Z + dz * k;
            var g = climate.GroundAt(x, z);
            if (g.Flooded || !climate.GroundAt(x - dx, z - dz).Flooded) continue;
            int drop = l.Level - climate.GroundAt(x + dx * 7, z + dz * 7).Height;
            if (drop > best.Drop) best = (new BlockPos(x, l.Level, z), (dx, dz), drop);
        }
        Assert.True(best.Drop >= 1, "ein See mit abfallendem Ufer");
        var (shore, way, _) = best;

        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = seed, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk), Pump, "Chunk am Start");
            a.SendChat($"/tp {shore.X} {shore.Y + 1} {shore.Z}");
            a.SendChat($"/gib {ItemRegistry.Get(ItemIds.Bucket).Key} 1");
            // alles, was Water() unten zählt: ein Chunk, der erst später kommt, sähe sonst wie neues Wasser aus
            Assert.Eventually(() => new[] { -30, 0, 30 }.All(dx => new[] { -30, 0, 30 }.All(dz => new[] { -24, 0 }.All(dy =>
                a.World.IsLoaded(shore.X + dx, shore.Y + dy, shore.Z + dz)))), Pump, "Gelände am See");
            var before = Water();
            var full = before.Where(p => BlockRegistry.IsStillWater(a.World.GetBlock(p))).ToList(); // ein Rinnsal am Hang fließt schon vorher
            Assert.True(before.Count > 20, "der See ist da");
            Assert.Equal(1, Farming.WaterDistance(a.World, shore), "Acker am Ufer liegt am Wasser");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Bucket) == 1, Pump, "Eimer bekommen");
            a.SelectSlot(Enumerable.Range(0, 9).First(i => a.Inventory[i].Id == ItemIds.Bucket));
            a.UseBlock(shore.Offset(-way.X, 0, -way.Z));
            Assert.Eventually(() => Enumerable.Range(0, 9).Any(i => Barrels.LiquidIn(a.Inventory[i].Id) == ItemIds.WaterLiquid), Pump, "der See füllt den Eimer");

            // Rinne: drei breit, zwei tief, sieben lang vom See weg
            var dig = new List<(BlockPos, ushort)>();
            for (int k = 0; k < 7; k++)
            for (int side = -1; side <= 1; side++)
            for (int y = -1; y <= 3; y++)
                dig.Add((shore.Offset(way.X * k + way.Z * side, y, way.Z * k + way.X * side), BlockIds.Air));
            server.SetBlocks(dig.ToArray());
            Assert.Eventually(() => BlockRegistry.IsLiquid(a.World.GetBlock(shore.Offset(way.X * 2, 0, way.Z * 2)))
                || BlockRegistry.IsLiquid(a.World.GetBlock(shore.Offset(way.X * 2, -1, way.Z * 2))), Pump, "Wasser läuft aus der Lücke");
            int calm = 0;
            Assert.Eventually(() => (calm = server.PendingWaterUpdates == 0 ? calm + 1 : 0) > 60, Pump, "das Wasser kommt zur Ruhe", 30000);

            var after = Water();
            Assert.True(full.All(p => BlockRegistry.IsStillWater(a.World.GetBlock(p))), "der See bleibt voll");
            int fresh = after.Count(p => BlockRegistry.IsStillWater(a.World.GetBlock(p))) - full.Count, flowing = after.Count - before.Count - fresh;
            Assert.True(fresh <= dig.Count, $"{fresh} neue Quellen: das ist eine Flut");
            Assert.True(flowing is > 0 and < 1500, $"{flowing} Blöcke fließendes Wasser");

            List<BlockPos> Water()
            {
                var list = new List<BlockPos>();
                for (int y = shore.Y - 24; y <= shore.Y; y++)
                for (int z = -30; z <= 30; z++)
                for (int x = -30; x <= 30; x++)
                {
                    var p = new BlockPos(shore.X + x, y, shore.Z + z);
                    if (a.World.IsLoaded(p.X, p.Y, p.Z) && BlockRegistry.IsLiquid(a.World.GetBlock(p))) list.Add(p);
                }
                return list;
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
