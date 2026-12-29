using System.Collections.Concurrent;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Höhlen: Eingänge, die wirklich ins Netz der Gänge führen, Hallen, dichte unterirdische Seen, Tropfsteine und Leuchtendes. Geprüft wird
/// an den erzeugten Blöcken, nicht an den Plänen.
/// </summary>
public static class WildsCaveTests
{
    private const int Mid = WorldConstants.WorldCenter, S = WorldConstants.ChunkSize;
    private const long Seed = 1200474843721639755;

    /// <summary>Ein Stück Welt, dessen Chunks erst beim Nachsehen entstehen.</summary>
    private sealed class Land(long seed)
    {
        private readonly ConcurrentDictionary<ChunkPos, Chunk> _chunks = new();

        public TerrainGenerator Gen { get; } = new(seed);

        public ushort this[int x, int y, int z] => _chunks.GetOrAdd(new ChunkPos(x >> 5, y >> 5, z >> 5), Gen.Generate).Get(x & 31, y & 31, z & 31);

        public int Height(int x, int z) => Gen.GroundAt(x, z).Height;

        public bool IsFree(int x, int y, int z)
        {
            ushort id = this[x, y, z];
            return !BlockRegistry.IsStillWater(id) && !BlockRegistry.Get(id).Solid; // Wasserpflanzen stehen im Wasser
        }

        public bool CanStand(int x, int y, int z) => IsFree(x, y, z) && IsFree(x, y + 1, z) && BlockRegistry.Get(this[x, y - 1, z]).Solid;
    }

    private static readonly Lazy<Land> Shared = new(() => new Land(Seed));

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Alle Säulen eines Quadrats aus Chunks um die Weltmitte, nebeneinander gerechnet.</summary>
    private static void EachColumn(int chunks, Action<int, int> look) => Parallel.For(0, chunks * chunks, i =>
    {
        int x0 = ((Mid >> 5) - chunks / 2 + i % chunks) * S, z0 = ((Mid >> 5) - chunks / 2 + i / chunks) * S;
        for (int z = z0; z < z0 + S; z++)
        for (int x = x0; x < x0 + S; x++) look(x, z);
    });

    // ---------------- Eingänge ----------------

    [Test]
    public static void EntrancesAreFoundOnAWalkButNotEverywhere()
    {
        int hills = 0, sinks = 0;
        foreach (long seed in new[] { Seed, 4711L, 77L })
        {
            var gen = new TerrainGenerator(seed);
            const int range = 800;
            var found = gen.EntrancesNear(Mid, Mid, range);
            int land = 0, all = 0;
            for (int z = -range; z < range; z += 25)
            for (int x = -range; x < range; x += 25, all++)
                if (!gen.GroundAt(Mid + x, Mid + z).Flooded) land++;
            double apart = System.Math.Sqrt(4.0 * range * range * land / all / System.Math.Max(1, found.Count));
            Assert.True(apart is > 120 and < 300, $"Startzahl {seed}: ein Eingang je {apart:0}² Blöcke Land");
            hills += found.Count(e => !e.Sinkhole);
            sinks += found.Count(e => e.Sinkhole);
            foreach (var e in found)
                Assert.True(System.Math.Abs(e.X - Mid) >= TerrainGenerator.EntranceSpawnGap || System.Math.Abs(e.Z - Mid) >= TerrainGenerator.EntranceSpawnGap, $"Eingang {e} am Startpunkt");
        }
        Assert.True(sinks > 10 && hills > sinks * 2, $"{hills} Eingänge am Hang, {sinks} Trichter");
    }

    [Test]
    public static void EveryEntranceCanBeWalkedIntoAndOutOf()
    {
        foreach (long seed in new[] { Seed, 4711L })
        {
            var gen = seed == Seed ? Shared.Value.Gen : new TerrainGenerator(seed);
            var some = gen.EntrancesNear(Mid, Mid, 400);
            Assert.True(some.Count > 8, $"nur {some.Count} Eingänge");
            Parallel.ForEach(some, e =>
            {
                var land = seed == Seed ? Shared.Value : new Land(seed);
                // der erste heile Boden vor der Öffnung
                int x = e.X, z = e.Z;
                for (int s = 1; s < 30 && land.Gen.IsCaveMouth(x, z); s++) (x, z) = ((int)System.Math.Floor(e.X + 0.5 - e.InX * s), (int)System.Math.Floor(e.Z + 0.5 - e.InZ * s));
                var queue = new Queue<(int X, int Y, int Z)>([(x, land.Height(x, z) + 1, z)]);
                var seen = new HashSet<(int, int, int)> { queue.Peek() };
                double nearest = double.MaxValue;
                while (queue.Count > 0 && nearest > 8)
                {
                    var p = queue.Dequeue();
                    double dx = p.X - e.Joins.X, dy = p.Y - e.Joins.Y, dz = p.Z - e.Joins.Z;
                    nearest = System.Math.Min(nearest, System.Math.Sqrt(dx * dx + dy * dy + dz * dz));
                    if (p.Y > land.Height(p.X, p.Z) && System.Math.Abs(p.X - e.X) + System.Math.Abs(p.Z - e.Z) > 34) continue; // nicht über Land suchen
                    foreach (var (sx, sz) in Sides)
                        for (int up = -1; up <= 1; up++)
                        {
                            // Stufen von einem Block, zwei Blöcke hoch: so geht es hinein und auch wieder hinaus
                            var n = (X: p.X + sx, Y: p.Y + up, Z: p.Z + sz);
                            if (!land.CanStand(n.X, n.Y, n.Z) || (up > 0 && !land.IsFree(p.X, p.Y + 2, p.Z)) || (up < 0 && !land.IsFree(n.X, p.Y + 1, n.Z))) continue;
                            if (seen.Add(n)) queue.Enqueue(n);
                        }
                }
                Assert.True(nearest <= 8, $"Startzahl {seed}, {e}: zu Fuß nur bis {nearest:0} Blöcke an den Gang heran");
                Assert.True(e.Joins.Y <= land.Height(e.Joins.X, e.Joins.Z) - 8, $"{e} endet dicht unter der Oberfläche");
            });
        }
    }

    [Test]
    public static void EntrancesLeadIntoTheWideNetwork()
    {
        var land = Shared.Value;
        int all = 0, wide = 0;
        Parallel.ForEach(land.Gen.EntrancesNear(Mid, Mid, 400), e =>
        {
            // Flutfüllung unter Tage ab der Stelle, an der der Weg in den Gang mündet
            var queue = new Queue<(int X, int Y, int Z)>();
            var seen = new HashSet<(int, int, int)>();
            for (int up = 0; up < 3 && queue.Count == 0; up++)
                if (land.IsFree(e.Joins.X, e.Joins.Y + up, e.Joins.Z)) queue.Enqueue((e.Joins.X, e.Joins.Y + up, e.Joins.Z));
            Assert.True(queue.Count > 0, $"{e} mündet im Fels");
            seen.Add(queue.Peek());
            int far = 0;
            while (queue.Count > 0 && (seen.Count < 6000 || far < 80))
            {
                var p = queue.Dequeue();
                far = System.Math.Max(far, System.Math.Max(System.Math.Abs(p.X - e.Joins.X), System.Math.Abs(p.Z - e.Joins.Z)));
                foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0), (0, -1, 0) })
                {
                    var n = (X: p.X + dx, Y: p.Y + dy, Z: p.Z + dz);
                    if (n.Y < 1 || n.Y > land.Height(n.X, n.Z) - 5 || seen.Contains(n) || !land.IsFree(n.X, n.Y, n.Z)) continue;
                    seen.Add(n);
                    queue.Enqueue(n);
                }
            }
            Assert.True(seen.Count >= 1000 && far >= 20, $"{e}: dahinter nur {seen.Count} Blöcke Höhle, {far} weit");
            Interlocked.Increment(ref all);
            if (seen.Count >= 6000 && far >= 80) Interlocked.Increment(ref wide);
        });
        // etwa einer von hundert Eingängen führt in ein kleineres Stück (gemessen über 16 Startzahlen)
        Assert.True(wide >= all * 0.9, $"nur {wide} von {all} Eingängen führen weit");
    }

    [Test]
    public static void MouthsAreExactlyWhereTheTopOfTheGroundIsMissing()
    {
        var land = Shared.Value;
        int mouths = 0;
        var some = land.Gen.EntrancesNear(Mid, Mid, 330);
        // Die Grube unter dem Wurzelteller eines umgestürzten Baums fehlt auch im Boden, ist aber kein Eingang
        var pits = land.Gen.DetailsIn(Mid - 370, Mid - 370, Mid + 370, Mid + 370).SelectMany(f => f.Blocks).Where(b => b.Id == BlockIds.Air).Select(b => (b.X, b.Z)).ToHashSet();
        void Look(int x, int z)
        {
            if (pits.Contains((x, z)) || land.Gen.Structures.PlansNear(x, z, 1).Count > 0) return; // auch Bauwerke heben Boden aus
            var g = land.Gen.GroundAt(x, z);
            bool mouth = land.Gen.IsCaveMouth(x, z), open = land.IsFree(x, g.Height, z) || Trees.IsLeaves(land[x, g.Height, z]); // Laub darf hineinhängen
            Assert.True(mouth == open, $"Säule {x} {z}: Eingang {mouth}, aber oberster Block {BlockRegistry.Get(land[x, g.Height, z]).Name}");
            if (!mouth) return;
            Interlocked.Increment(ref mouths);
            Assert.True(!g.Flooded, $"Eingang unter Wasser bei {x} {z}");
            ushort over = land[x, g.Height + 1, z];
            bool tree = Trees.IsLeaves(over) || Trees.IsLog(over) && Trees.IsLeaves(land[x, g.Height + 2, z]); // ein Ast darf hineinhängen
            Assert.True(over == BlockIds.Air || tree, $"bei {x} {z} schwebt {BlockRegistry.Get(land[x, g.Height + 1, z]).Name} über einem Eingang");
        }
        Parallel.ForEach(some, e =>
        {
            for (int z = e.Z - 30; z <= e.Z + 30; z++)
            for (int x = e.X - 30; x <= e.X + 30; x++) Look(x, z);
        });
        Assert.True(mouths > some.Count * 25, $"nur {mouths} offene Säulen an {some.Count} Eingängen");
    }

    [Test]
    public static void EntrancesKeepAwayFromWaterStructuresAndTheStart()
    {
        foreach (long seed in new[] { Seed, 4711L, 77L, 5L })
        {
            var gen = new TerrainGenerator(seed);
            foreach (var e in gen.EntrancesNear(Mid, Mid, 500))
            {
                const int reach = 28, gap = TerrainGenerator.StructureGap;
                var plans = gen.Structures.PlansIn(e.X - reach, e.Z - reach, e.X + reach, e.Z + reach);
                for (int z = e.Z - reach; z <= e.Z + reach; z++)
                for (int x = e.X - reach; x <= e.X + reach; x++)
                {
                    if (!gen.IsCaveMouth(x, z)) continue;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++) Assert.True(!gen.GroundAt(x + dx * 3, z + dz * 3).Flooded, $"Startzahl {seed}: Eingang am Wasser bei {x} {z}");
                    foreach (var p in plans)
                        Assert.True(x < p.MinX - gap || x > p.MaxX + gap || z < p.MinZ - gap || z > p.MaxZ + gap, $"Startzahl {seed}: Eingang bei {x} {z} zu nah an {p.Def.Name}");
                }
            }
            var start = gen.FindSpawn(Mid, Mid);
            Assert.True(!gen.IsCaveMouth(start.X, start.Z), "der Startpunkt liegt nicht in einem Loch");
        }
    }

    // ---------------- Hallen und Seen ----------------

    [Test]
    public static void HallsAreWideAndRockStillPrevails()
    {
        var land = Shared.Value;
        long all = 0, hollow = 0, wide = 0, low = 0;
        int widest = 0, highest = 0;
        EachColumn(10, (x, z) =>
        {
            int h = land.Height(x, z), run = 0, open = 0;
            for (int y = 6; y <= h - 5; y++)
            {
                bool free = land.IsFree(x, y, z) || land[x, y, z] == BlockIds.Water;
                if (free) { run++; open++; }
                if (free && y < h - 5) continue;
                if (run == 2) Interlocked.Increment(ref low);
                if (run is >= 8 and < 30)
                {
                    // Raum mitten in der Säule: wie weit ist er in beiden Richtungen?
                    int y0 = y - run / 2;
                    int Span(int dx, int dz)
                    {
                        int n = 0;
                        while (n < 45 && land.IsFree(x + dx * (n + 1), y0, z + dz * (n + 1))) n++;
                        return n;
                    }
                    int across = System.Math.Min(Span(1, 0) + Span(-1, 0), Span(0, 1) + Span(0, -1)) + 1;
                    if (across >= 14)
                    {
                        Interlocked.Increment(ref wide);
                        lock (land) (widest, highest) = (System.Math.Max(widest, across), System.Math.Max(highest, run));
                    }
                }
                run = 0;
            }
            Interlocked.Add(ref all, System.Math.Max(0, h - 10));
            Interlocked.Add(ref hollow, open);
        });
        double share = hollow * 100.0 / all;
        Assert.True(share is > 3.5 and < 8, $"{share:0.00} % hohl unter Tage");
        Assert.True(wide > 400, $"nur {wide} Säulen mitten in Hallen");
        Assert.True(widest >= 20 && highest >= 12, $"größte Halle {widest} weit, {highest} hoch");
        Assert.True(low > 200, $"nur {low} Säulen mit zwei Blöcken Höhe (Kriechgänge)");
    }

    [Test]
    public static void CaveWaterIsHeldByRockAllAround()
    {
        var land = Shared.Value;
        int lake = 0, near = 0;
        var levels = new ConcurrentDictionary<int, int>();
        EachColumn(9, (x, z) =>
        {
            var g = land.Gen.GroundAt(x, z);
            for (int y = 2; y <= System.Math.Max(g.Height, g.Water); y++)
            {
                if (land[x, y, z] != BlockIds.Water) continue;
                bool under = y <= g.Height;
                if (under)
                {
                    Interlocked.Increment(ref lake);
                    levels.AddOrUpdate(y, 1, (_, n) => n + 1);
                    Assert.True(y <= g.Height - 5, $"Höhlensee dicht unter der Oberfläche bei {x} {y} {z}");
                }
                else Interlocked.Increment(ref near);
                Assert.True(!land.IsFree(x, y - 1, z), $"unter Wasser bei {x} {y} {z} ist Luft");
                foreach (var (dx, dz) in Sides)
                    Assert.True(!land.IsFree(x + dx, y, z + dz) , $"neben Wasser bei {x} {y} {z} ist Luft");
            }
        });
        Assert.True(lake > 1500 && levels.Count > 8, $"nur {lake} Blöcke Wasser in Höhlen auf {levels.Count} Höhen");
        Assert.True(near > 500, "auch Fluss und Meer sind im Blick");
    }

    // ---------------- Tropfsteine und Leuchtendes ----------------

    [Test]
    public static void DripstonesHangStandAndMeet()
    {
        var land = Shared.Value;
        var parts = new ConcurrentDictionary<(DripPart, bool), int>();
        var tones = new ConcurrentDictionary<DripTone, int>();
        int columns = 0, lime = 0, cave = 0;
        EachColumn(9, (x, z) =>
        {
            int h = land.Height(x, z), pillar = 0;
            for (int y = 6; y <= h - 5; y++)
            {
                ushort id = land[x, y, z];
                if (id == BlockIds.Air) Interlocked.Increment(ref cave);
                if (!BlockIds.IsDripstone(id)) { pillar = 0; continue; }
                var (tone, part, hangs) = BlockIds.DripOf(id);
                parts.AddOrUpdate((part, hangs), 1, (_, n) => n + 1);
                tones.AddOrUpdate(tone, 1, (_, n) => n + 1);
                Assert.True(y <= h - (hangs ? 13 : 9), $"Tropfstein dicht unter der Oberfläche bei {x} {y} {z}");
                bool Holds(ushort next, bool above) => BlockRegistry.IsOpaque(next)
                    || (BlockIds.IsDripstone(next) && BlockIds.DripOf(next) is var q && (q.Part == DripPart.Pillar || q.Hangs == above));
                ushort up = land[x, y + 1, z], down = land[x, y - 1, z];
                if (part == DripPart.Pillar) Assert.True(Holds(up, true) || Holds(down, false), $"Säule bei {x} {y} {z} schwebt");
                else Assert.True(hangs ? Holds(up, true) : Holds(down, false), $"{BlockRegistry.Get(id).Name} bei {x} {y} {z} hängt an {BlockRegistry.Get(hangs ? up : down).Name}");
                // Farbe nach dem Gestein, an dem er wächst; eine Säule zwischen zwei Gesteinen hat die Farbe der Decke
                ushort root = hangs ? up : BlockIds.IsDripstone(up) ? BlockIds.Air : down;
                if (root is BlockIds.Limestone or BlockIds.Sandstone or Rocks.Chalk or Rocks.Marble)
                {
                    Assert.Equal(DripTone.Lime, tone, $"Farbe am {BlockRegistry.Get(root).Name}");
                    Interlocked.Increment(ref lime);
                }
                else if (root is BlockIds.Slate or BlockIds.Basalt or Rocks.Andesite) Assert.Equal(DripTone.Dark, tone, $"Farbe am {BlockRegistry.Get(root).Name}");
                else if (root == Selfcraft.Core.Content.OreIds.Phyllite) // Phyllit liegt als Linse im Schiefer oder Gneis, der Tropfstein behält die Farbe des Wirts
                    Assert.True(tone is DripTone.Dark or DripTone.Grey, $"Farbe am Phyllit: {tone}");
                else if (BlockRegistry.IsRock(root)) Assert.Equal(DripTone.Grey, tone, $"Farbe am {BlockRegistry.Get(root).Name}");
                if (++pillar >= 3 && BlockRegistry.IsRock(up)) Interlocked.Increment(ref columns);
            }
        });
        int count = parts.Values.Sum();
        Assert.True(count > 1500 && count < cave * 0.06, $"{count} Stücke Tropfstein auf {cave} Blöcke Höhlenluft");
        foreach (var part in new[] { DripPart.Cluster, DripPart.Tip, DripPart.Middle, DripPart.Thick })
        foreach (bool hangs in new[] { true, false })
            Assert.True(parts.GetValueOrDefault((part, hangs)) > 5, $"kaum {part}, hängend {hangs}: {parts.GetValueOrDefault((part, hangs))}");
        Assert.True(columns > 3, $"nur {columns} Säulen vom Boden zur Decke");
        Assert.True(tones.Count == 3 && lime > 20, $"Farben {tones.Count}, {lime} an Kalkgestein und Sandstein");
    }

    /// <summary>
    /// Zur Spitze hin geht jeder Tropfstein weiter, auch über Chunk-Grenzen: beide Chunks müssen ihn gleich lang rechnen, obwohl der untere
    /// eine hohe Decke nicht mehr sieht. Das trifft nur wenige Stellen, darum eine größere Fläche.
    /// </summary>
    [Test]
    public static void DripstonesNeverBreakOffAtAChunkBorder()
    {
        const int wide = 20, layers = 5;
        var gen = new TerrainGenerator(4711);
        int whole = 0;
        Parallel.For(0, wide * wide, i =>
        {
            int cx = (Mid >> 5) - wide / 2 + i % wide, cz = (Mid >> 5) - wide / 2 + i / wide;
            var chunks = Enumerable.Range(0, layers).Select(cy => gen.Generate(new ChunkPos(cx, cy, cz))).ToArray();
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            for (int y = 1; y < layers * S - 1; y++)
            {
                ushort At(int wy) => chunks[wy >> 5].Get(x, wy & 31, z);
                ushort id = At(y);
                if (!BlockIds.IsDripstone(id)) continue;
                var (_, part, hangs) = BlockIds.DripOf(id);
                bool above = BlockIds.IsDripstone(At(y + 1)), below = BlockIds.IsDripstone(At(y - 1));
                bool goesOn = part switch
                {
                    DripPart.Pillar => above && below,
                    DripPart.Middle or DripPart.Thick => hangs ? below : above,
                    _ => true,
                };
                Assert.True(goesOn, $"{BlockRegistry.Get(id).Name} bei {cx * S + x} {y} {cz * S + z} bricht ab");
                Interlocked.Increment(ref whole);
            }
        });
        Assert.True(whole > 5000, $"nur {whole} Stücke geprüft");
    }

    [Test]
    public static void DripstonesAreWorthMiningAndFitTogether()
    {
        for (ushort id = BlockIds.CaveFrom; id < BlockIds.CaveFrom + BlockIds.CaveCount; id++)
        {
            var def = BlockRegistry.Get(id);
            var shapes = new HashSet<string>();
            for (int v = 0; v < Models.WildVariants(id); v++)
            {
                var model = Models.Wild(id, v)!;
                Assert.True(model.Count >= 3, $"{def.Name}: Modell {v} hat nur {model.Count} Teile");
                foreach (var b in model)
                    Assert.True(b.X0 < b.X1 && b.Y0 < b.Y1 && b.Z0 < b.Z1 && b.Y0 >= -1 && b.Y1 <= 17 && b.X0 > -2 && b.X1 < 18 && b.Z0 > -2 && b.Z1 < 18, $"{def.Name}: Quader {b} außerhalb des Blocks");
                shapes.Add(string.Join(";", model));
            }
            Assert.True(Models.WildVariants(id) >= 3 && shapes.Count == Models.WildVariants(id), $"{def.Name}: {shapes.Count} verschiedene von {Models.WildVariants(id)} Modellen");
            if (!BlockIds.IsDripstone(id)) continue;
            Assert.Equal(ItemIds.StoneChunk, def.Drop, $"{def.Name} gibt Steinbrocken");
            var (_, part, _) = BlockIds.DripOf(id);
            Assert.Equal(part is DripPart.Thick or DripPart.Pillar, def.Solid, $"{def.Name} hält auf");
        }
        // Fugen: jedes Stück ist dort, wo das nächste beginnt, etwa so breit wie dieses
        static double Wide(DripPart part, bool hangs, bool root)
        {
            var model = Models.Wild(BlockIds.Dripstone(BlockIds.Stone, part, hangs), 0)!;
            bool top = hangs == root;
            return model.Where(b => top ? b.Y1 >= 15.5 : b.Y0 <= 0.5).Max(b => System.Math.Max(b.X1 - b.X0, b.Z1 - b.Z0));
        }
        foreach (bool hangs in new[] { true, false })
        {
            Assert.True(System.Math.Abs(Wide(DripPart.Tip, hangs, root: true) - Wide(DripPart.Middle, hangs, root: false)) < 2, "Spitze passt auf Mitte");
            Assert.True(System.Math.Abs(Wide(DripPart.Middle, hangs, root: true) - Wide(DripPart.Thick, hangs, root: false)) < 2, "Mitte passt auf Wurzel");
            Assert.True(System.Math.Abs(Wide(DripPart.Pillar, hangs, root: true) - Wide(DripPart.Thick, hangs, root: false)) < 2, "Säule passt auf Wurzel");
        }
    }

    [Test]
    public static void AFewCavesShimmer()
    {
        var land = Shared.Value;
        int threads = 0, shrooms = 0, floor = 0;
        var nests = new ConcurrentDictionary<(int, int, int), int>();
        EachColumn(9, (x, z) =>
        {
            int h = land.Height(x, z);
            for (int y = 6; y <= h - 5; y++)
            {
                ushort id = land[x, y, z];
                if (id == BlockIds.Air && BlockRegistry.IsOpaque(land[x, y - 1, z])) Interlocked.Increment(ref floor);
                if (id == BlockIds.GlowThreads)
                {
                    Interlocked.Increment(ref threads);
                    Assert.True(BlockRegistry.IsRock(land[x, y + 1, z]), $"Glühwürmchen bei {x} {y} {z} hängen am Fels");
                }
                else if (id == BlockIds.GlowShroom)
                {
                    Interlocked.Increment(ref shrooms);
                    Assert.True(BlockRegistry.IsOpaque(land[x, y - 1, z]), $"Leuchtpilz bei {x} {y} {z} steht auf festem Boden");
                }
                else continue;
                nests.AddOrUpdate((x >> 4, y >> 4, z >> 4), 1, (_, n) => n + 1);
            }
        });
        Assert.True(threads > 100 && shrooms > 100, $"{threads} Fäden, {shrooms} Pilze");
        Assert.True(threads + shrooms < floor * 0.05, $"{threads + shrooms} leuchten auf {floor} Bodenfeldern: zu hell");
        Assert.True(nests.Values.Max() >= 8, "Leuchtendes wächst in Nestern");
        foreach (ushort id in new[] { BlockIds.GlowThreads, BlockIds.GlowShroom })
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def.LightEmission is > 3 and < 8, $"{def.Name} leuchtet schwach ({def.LightEmission})");
            Assert.True(Models.Wild(id, 0)!.Any(b => BlockRegistry.IsCaveGlow(b.Tile)), $"{def.Name} hat selbst leuchtende Teile");
        }
        var (r, g, b2, _) = TextureAtlas.PixelHi(BlockRegistry.TileShroomCap, 5, 5);
        Assert.True(b2 > r && g > r, "kaltes Licht: der Hut ist blaugrün");
    }

    [Test]
    public static void CaveFloorsLieInPatches()
    {
        var land = Shared.Value;
        int rock = 0, gravel = 0, soft = 0;
        EachColumn(8, (x, z) =>
        {
            int h = land.Height(x, z);
            for (int y = 6; y <= h - 20; y++)
            {
                if (land[x, y, z] != BlockIds.Air) continue;
                ushort below = land[x, y - 1, z];
                if (MoreSands.IsGravel(below)) Interlocked.Increment(ref gravel);
                else if (below == BlockIds.Clay || MoreSands.IsSand(below) || Soil.IsDirt(below)) Interlocked.Increment(ref soft);
                else if (BlockRegistry.IsRock(below)) Interlocked.Increment(ref rock);
            }
        });
        int all = rock + gravel + soft;
        Assert.True(gravel > all * 0.04 && soft > all * 0.02 && rock > all * 0.5, $"Boden: {rock} Fels, {gravel} Kies, {soft} Sand, Ton und Erde");
    }

    // ---------------- Erzeugung ----------------

    [Test]
    public static void ChunksComeOutTheSameInAnyOrder()
    {
        var spots = new List<ChunkPos>();
        var probe = new TerrainGenerator(4711);
        foreach (var e in probe.EntrancesNear(Mid, Mid, 300).Take(4))
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            for (int cy = 1; cy <= (e.Y >> 5); cy++) spots.Add(new ChunkPos((e.X >> 5) + dx, cy, (e.Z >> 5) + dz));
        spots = spots.Distinct().ToList();
        TerrainGenerator a = new(4711), b = new(4711);
        var first = spots.Select(p => a.Generate(p).Serialize()).ToArray();
        var second = new byte[spots.Count][];
        Parallel.For(0, spots.Count, i => second[spots.Count - 1 - i] = b.Generate(spots[^(i + 1)]).Serialize());
        for (int i = 0; i < spots.Count; i++) Assert.True(first[i].AsSpan().SequenceEqual(second[i]), $"Chunk {spots[i]} hängt von der Reihenfolge ab");
    }
}
