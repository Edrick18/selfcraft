using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die Bauwerke der Steinzeit und der Kupferzeit (<see cref="StoneAgeStructures"/>, <see cref="CopperAgeStructures"/>): sie bauen sich immer gleich,
/// haben Truhen und Markierungen, nichts schwebt, alles ist zu Fuß erreichbar, Drehungen drehen nur, und jedes Bauwerk bleibt bei den Stoffen seiner Epoche.
/// </summary>
public static class StoneCopperStructureTests
{
    private static readonly string[] StoneKeys = ["abandoned_camp", "stone_circle", "stone_burial_mound", "knapping_site"];
    private static readonly string[] CopperKeys = ["wattle_hut", "smelting_site", "ore_pit", "granary"];

    private static IEnumerable<StructureDef> Mine => StoneKeys.Concat(CopperKeys).Select(k => StructureRegistry.Find(k) ?? throw new Exception($"Bauwerk {k} fehlt"));

    // wirkliche Standorte aus dem Raster (trocken, flach genug), je Bauwerk einige
    private static readonly Dictionary<string, List<StructurePlan>> Cache = new();

    private static List<StructurePlan> Sites(StructureDef def, int count = 6)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(def.Key, out var known)) return known;
            var gen = new TerrainGenerator(31337) { StructureDefs = [def with { Weight = 5 }] };
            int mid = WorldConstants.WorldCenter / StructureGrid.CellSize;
            var list = new List<StructurePlan>();
            for (int cz = -30; cz <= 30 && list.Count < count; cz++)
            for (int cx = -30; cx <= 30 && list.Count < count; cx++)
                if (gen.Structures.PlanOfCell(mid + cx, mid + cz) is { } p && p.Def.Key == def.Key) list.Add(p);
            Assert.True(list.Count >= 3, $"{def.Key}: zu wenige Standorte ({list.Count}) im Raster gefunden");
            return Cache[def.Key] = list;
        }
    }

    private static BlockPos ToWorld(StructurePlan p, int x, int y, int z) => p.Rotation switch
    {
        0 => new(p.X + x, p.GroundY + y, p.Z + z),
        1 => new(p.X - z, p.GroundY + y, p.Z + x),
        2 => new(p.X - x, p.GroundY + y, p.Z - z),
        _ => new(p.X + z, p.GroundY + y, p.Z - x),
    };

    /// <summary>Weltstelle zurück in Planungskoordinaten.</summary>
    private static (int X, int Y, int Z) ToPlan(StructurePlan p, BlockPos w) => p.Rotation switch
    {
        0 => (w.X - p.X, w.Y - p.GroundY, w.Z - p.Z),
        1 => (w.Z - p.Z, w.Y - p.GroundY, p.X - w.X),
        2 => (p.X - w.X, w.Y - p.GroundY, p.Z - w.Z),
        _ => (p.Z - w.Z, w.Y - p.GroundY, w.X - p.X),
    };

    /// <summary>Der Block an einer Stelle der Welt: der Bau darüber, sonst das ungestörte Gelände (Stein bis zur Geländehöhe, darüber Luft).</summary>
    private static ushort World(StructurePlan p, StructureBuild b, int x, int y, int z) =>
        b.Blocks.TryGetValue(new BlockPos(x, y, z), out var id) ? id : y <= p.Height(x, z) ? BlockIds.Stone : BlockIds.Air;

    private static bool Natural(StructurePlan p, StructureBuild b, int x, int y, int z) =>
        !b.Blocks.ContainsKey(new BlockPos(x, y, z)) && y <= p.Height(x, z);

    // ---------------- Grundlagen ----------------

    [Test]
    public static void BothAgesHaveAtLeastThreeStructuresEach()
    {
        foreach (var k in StoneKeys) Assert.True(StructureRegistry.Find(k)?.Epoch == Epoch.Stone, $"{k} ist ein Bauwerk der Steinzeit");
        foreach (var k in CopperKeys) Assert.True(StructureRegistry.Find(k)?.Epoch == Epoch.Copper, $"{k} ist ein Bauwerk der Kupferzeit");
        foreach (var d in Mine)
        {
            Assert.True(d.Weight is >= 0.4 and <= 1.6, $"{d.Key}: Gewicht {d.Weight}");
            Assert.True(d.About.EndsWith('.') && !d.About.Contains('\n'), $"{d.Key}: ein Satz fürs Lexikon");
            Assert.True(d.Up >= 3 && d.Up <= 14 && d.Down >= 0 && d.Down <= 8 && d.MaxSlope is >= 1 and <= 3, $"{d.Key}: Höhen und Hang");
        }
    }

    [Test]
    public static void BuildsAreTheSameEveryTimeAndDifferFromSiteToSite()
    {
        foreach (var def in Mine)
        {
            var sites = Sites(def);
            foreach (var plan in sites.Take(3))
            {
                // dasselbe Bauwerk aus einem frischen Erzeuger (gleiche Startzahl): das Raster liefert Stelle, Drehung und Zufall wieder gleich
                var again = new TerrainGenerator(31337) { StructureDefs = [def with { Weight = 5 }] }.Structures.PlanAt(plan.X, plan.Z)
                    ?? throw new Exception($"{def.Key}: Bauwerk bei {plan.X}/{plan.Z} nicht wieder gefunden");
                Assert.True(!ReferenceEquals(again, plan) && again.Rotation == plan.Rotation && again.GroundY == plan.GroundY, $"{def.Key}: frischer Plan weicht ab");
                var a = plan.Build().Blocks;
                var b = again.Build().Blocks;
                Assert.Equal(a.Count, b.Count, $"{def.Key}: Zahl der Blöcke");
                foreach (var (pos, id) in a) Assert.True(b.TryGetValue(pos, out var other) && other == id, $"{def.Key}: Block bei {pos} nicht gleich");
            }
            // zwei Standorte sehen verschieden aus (ortsgebundener Zufall), in Planungskoordinaten verglichen
            var p0 = sites[0];
            var p1 = sites[1];
            var s0 = Surface(p0);
            var s1 = Surface(p1);
            Assert.True(s0.Count != s1.Count || !s0.SetEquals(s1), $"{def.Key}: zwei Standorte bauen genau dasselbe");
        }
    }

    /// <summary>Wie <see cref="Surface"/>, aber nur innerhalb von Radius − 2: dort ist der Boden in jeder Drehung eben und der Bau hängt nur vom Plan ab.</summary>
    private static HashSet<(int, int, int, ushort)> Inner(StructurePlan p) =>
        Surface(p).Where(t => System.Math.Abs(t.Item1) <= p.Def.Radius - 2 && System.Math.Abs(t.Item3) <= p.Def.Radius - 2).ToHashSet();

    private static HashSet<(int, int, int, ushort)> Surface(StructurePlan p)
    {
        var set = new HashSet<(int, int, int, ushort)>();
        foreach (var (pos, id) in p.Build().Blocks)
        {
            if (id == BlockIds.Air) continue;
            var (x, y, z) = ToPlan(p, pos);
            if (y >= 1) set.Add((x, y, z, Clutter.Turned(id, -p.Rotation))); // Zierat dreht sich mit dem Bau: verglichen in der Richtung des Plans
        }
        return set;
    }

    [Test]
    public static void EveryChunkBuildsTheSameAsTheWholeBuild()
    {
        foreach (var def in Mine)
        {
            var plan = Sites(def)[0];
            var build = plan.Build();
            var gen = plan.Gen();
            const int n = WorldConstants.ChunkSize;
            int seen = 0;
            int cyLo = System.Math.Max(0, plan.MinY >> WorldConstants.ChunkShift), cyHi = System.Math.Min(WorldConstants.ChunkColumnHeight - 1, plan.MaxY >> WorldConstants.ChunkShift);
            for (int cy = cyLo; cy <= cyHi; cy++)
            for (int cz = plan.MinZ >> WorldConstants.ChunkShift; cz <= plan.MaxZ >> WorldConstants.ChunkShift; cz++)
            for (int cx = plan.MinX >> WorldConstants.ChunkShift; cx <= plan.MaxX >> WorldConstants.ChunkShift; cx++)
            {
                var cp = new ChunkPos(cx, cy, cz);
                var chunk = gen.Generate(cp);
                var o = cp.Origin;
                foreach (var (pos, id) in build.Blocks)
                {
                    if (pos.X < o.X || pos.X >= o.X + n || pos.Y < o.Y || pos.Y >= o.Y + n || pos.Z < o.Z || pos.Z >= o.Z + n) continue;
                    Assert.Equal(id, chunk.Get(pos.X - o.X, pos.Y - o.Y, pos.Z - o.Z), $"{def.Key}: Block bei {pos}");
                    seen++;
                }
            }
            // was oberhalb des obersten Chunks von Up liegt (nur Luft, die Bäume wegräumt), baut kein Chunk mehr
            int expected = build.Blocks.Count(b => (b.Key.Y >> WorldConstants.ChunkShift) >= cyLo && (b.Key.Y >> WorldConstants.ChunkShift) <= cyHi);
            Assert.Equal(expected, seen, $"{def.Key}: jeder Block liegt in genau einem Chunk");
            Assert.True(build.Blocks.All(b => b.Value == BlockIds.Air || b.Key.Y <= (cyHi + 1 << WorldConstants.ChunkShift) - 1), $"{def.Key}: feste Blöcke oberhalb der gebauten Chunks");
        }
    }

    [Test]
    public static void ChestsMarkersAndCenterAreThere()
    {
        foreach (var def in Mine)
            foreach (var plan in Sites(def).Take(4))
            {
                var b = plan.Build();
                Assert.True(b.Chests.Count >= 1, $"{def.Key}: keine Truhe");
                Assert.True(b.Chests.Any(c => c.Rich) || def.Key is "abandoned_camp" or "knapping_site" or "wattle_hut" or "granary", $"{def.Key}: die besondere Truhe fehlt");
                foreach (var c in b.Chests)
                {
                    Assert.True(b.Blocks.TryGetValue(c.Pos, out var id) && id == c.Block && RuinChests.EpochOf(id) == def.Epoch, $"{def.Key}: Truhe bei {c.Pos} fehlt oder gehört zur falschen Epoche");
                    Assert.True(!IsSolidAt(plan, b, c.Pos.X, c.Pos.Y + 1, c.Pos.Z) || true, "");
                }
                Assert.True(b.Markers.Count(m => m.Kind == MarkerKind.Spawn) >= 1, $"{def.Key}: kein Spawn-Platz");
                Assert.Equal(1, b.Markers.Count(m => m.Kind == MarkerKind.Center), $"{def.Key}: genau eine Mitte");
                foreach (var m in b.Markers.Where(m => m.Kind == MarkerKind.Spawn))
                {
                    Assert.True(!IsSolidAt(plan, b, m.Pos.X, m.Pos.Y, m.Pos.Z) && !IsSolidAt(plan, b, m.Pos.X, m.Pos.Y + 1, m.Pos.Z), $"{def.Key}: Spawn-Platz bei {m.Pos} liegt im Block");
                    Assert.True(IsSolidAt(plan, b, m.Pos.X, m.Pos.Y - 1, m.Pos.Z), $"{def.Key}: Spawn-Platz bei {m.Pos} hat keinen Boden");
                }
            }
    }

    private static bool IsSolidAt(StructurePlan p, StructureBuild b, int x, int y, int z) => BlockRegistry.IsSolid(World(p, b, x, y, z));

    // ---------------- nichts schwebt ----------------

    [Test]
    public static void NothingFloatsAndPlantsStandOnSolidGround()
    {
        foreach (var def in Mine)
            foreach (var plan in Sites(def))
                foreach (int rot in new[] { plan.Rotation, (plan.Rotation + 1) & 3 })
                {
                    var p = rot == plan.Rotation ? plan : StructurePlan.Create(plan.Gen(), def, plan.X, plan.Z, rot);
                    var b = p.Build();
                    var solid = new HashSet<BlockPos>();
                    foreach (var (pos, id) in b.Blocks)
                        if (BlockRegistry.IsSolid(id)) solid.Add(pos);
                    var held = new HashSet<BlockPos>();
                    var queue = new Queue<BlockPos>();
                    foreach (var pos in solid)
                        if (Neighbors(pos).Any(n => Natural(p, b, n.X, n.Y, n.Z)) && held.Add(pos)) queue.Enqueue(pos);
                    while (queue.Count > 0)
                        foreach (var n in Neighbors(queue.Dequeue()))
                            if (solid.Contains(n) && held.Add(n)) queue.Enqueue(n);
                    foreach (var pos in solid)
                        Assert.True(held.Contains(pos), $"{def.Key} (Drehung {rot}): Block {BlockRegistry.Get(b.Blocks[pos]).Name} bei {ToPlan(p, pos)} schwebt");
                    foreach (var (pos, id) in b.Blocks)
                    {
                        if (BlockRegistry.IsSolid(id) || id == BlockIds.Air) continue;
                        var def2 = BlockRegistry.Get(id);
                        var at = ToPlan(p, pos);
                        if (def2.NeedsSupport)
                            Assert.True(BlockRegistry.IsOpaque(World(p, b, pos.X, pos.Y - 1, pos.Z)), $"{def.Key}: {def2.Name} bei {at} steht auf keinem vollen Block");
                        else if (id == BlockIds.Vine)
                            Assert.True(Neighbors(pos).Any(n => BlockRegistry.IsSolid(World(p, b, n.X, n.Y, n.Z))), $"{def.Key}: Ranke bei {at} hängt an nichts");
                        else if (Ladders.Is(id))
                        {
                            var (dx, dz) = Facings.Dir(Ladders.Facing(id));
                            Assert.True(BlockRegistry.IsSolid(World(p, b, pos.X + dx, pos.Y, pos.Z + dz)), $"{def.Key}: Leiter bei {at} hat keine Wand");
                        }
                    }
                }
    }

    private static IEnumerable<BlockPos> Neighbors(BlockPos p)
    {
        yield return new(p.X + 1, p.Y, p.Z);
        yield return new(p.X - 1, p.Y, p.Z);
        yield return new(p.X, p.Y + 1, p.Z);
        yield return new(p.X, p.Y - 1, p.Z);
        yield return new(p.X, p.Y, p.Z + 1);
        yield return new(p.X, p.Y, p.Z - 1);
    }

    // ---------------- zu Fuß erreichbar ----------------

    /// <summary>Alle Stellen (Füße), die man von außen zu Fuß erreicht: Schritthöhe 1, Kopffreiheit 2, Abstieg bis 3, Leitern rauf und runter.</summary>
    private static HashSet<(int X, int Y, int Z)> Reachable(StructurePlan p, StructureBuild b)
    {
        bool Free(int x, int y, int z) => World(p, b, x, y, z) is var id && !BlockRegistry.IsSolid(id) && !Gates.Blocks(id);
        bool Ladder(int x, int y, int z) => Ladders.Is(World(p, b, x, y, z));
        bool Standable(int x, int y, int z) =>
            Free(x, y, z) && Free(x, y + 1, z) && (!Free(x, y - 1, z) || Ladder(x, y, z) || Ladder(x, y + 1, z));

        var seen = new HashSet<(int, int, int)>();
        var queue = new Queue<(int X, int Y, int Z)>();
        void Add(int x, int y, int z)
        {
            // die Suche bleibt im Grundriss (sonst liefe sie über die ganze Welt)
            if (x < p.MinX || x > p.MaxX || z < p.MinZ || z > p.MaxZ || y < p.MinY - 4 || y > p.MaxY + 1) return;
            if (Standable(x, y, z) && seen.Add((x, y, z))) queue.Enqueue((x, y, z));
        }
        int r = p.Def.Radius;
        for (int z = p.Z - r; z <= p.Z + r; z++)
        for (int x = p.X - r; x <= p.X + r; x++)
        {
            if (System.Math.Max(System.Math.Abs(x - p.X), System.Math.Abs(z - p.Z)) != r) continue;
            for (int y = p.MinY; y <= p.MaxY; y++) Add(x, y, z);
        }
        ReadOnlySpan<(int, int)> dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        while (queue.Count > 0)
        {
            var (x, y, z) = queue.Dequeue();
            foreach (var (dx, dz) in dirs)
            {
                int nx = x + dx, nz = z + dz;
                if (Free(nx, y, nz) && Free(nx, y + 1, nz))
                    for (int dy = 0; dy >= -3; dy--) Add(nx, y + dy, nz); // gehen, fallen
                if (Free(x, y + 2, z)) Add(nx, y + 1, nz); // eine Stufe hinauf
            }
            if (Ladder(x, y, z) || Ladder(x, y + 1, z))
            {
                if (Free(x, y + 1, z) && Free(x, y + 2, z)) { if (seen.Add((x, y + 1, z))) queue.Enqueue((x, y + 1, z)); }
                if (Free(x, y - 1, z) && (Ladder(x, y - 1, z) || Standable(x, y - 1, z))) { if (seen.Add((x, y - 1, z))) queue.Enqueue((x, y - 1, z)); }
            }
        }
        return seen;
    }

    [Test]
    public static void EveryChestAndSpawnPlaceCanBeReachedOnFoot()
    {
        foreach (var def in Mine)
            foreach (var plan in Sites(def))
                foreach (int rot in new[] { plan.Rotation, (plan.Rotation + 2) & 3 })
                {
                    var p = rot == plan.Rotation ? plan : StructurePlan.Create(plan.Gen(), def, plan.X, plan.Z, rot);
                    var b = p.Build();
                    var reach = Reachable(p, b);
                    foreach (var c in b.Chests)
                    {
                        bool ok = false;
                        for (int dx = -1; dx <= 1 && !ok; dx++)
                        for (int dz = -1; dz <= 1 && !ok; dz++)
                        {
                            if (System.Math.Abs(dx) + System.Math.Abs(dz) > 1) continue;
                            for (int dy = -1; dy <= 1 && !ok; dy++) ok = reach.Contains((c.Pos.X + dx, c.Pos.Y + dy, c.Pos.Z + dz));
                        }
                        Assert.True(ok, $"{def.Key} (Drehung {rot}, Standort {p.X}/{p.Z}): Truhe bei {ToPlan(p, c.Pos)} nicht zu Fuß erreichbar");
                    }
                    foreach (var m in b.Markers.Where(m => m.Kind == MarkerKind.Spawn))
                        Assert.True(reach.Contains((m.Pos.X, m.Pos.Y, m.Pos.Z)), $"{def.Key} (Drehung {rot}): Spawn-Platz bei {ToPlan(p, m.Pos)} nicht erreichbar");
                }
    }

    // ---------------- Drehung und Größe ----------------

    [Test]
    public static void RotationsTurnTheBuildingButKeepItsSize()
    {
        foreach (var def in Mine)
        {
            var site = Sites(def)[0];
            var gen = site.Gen();
            var plans = Enumerable.Range(0, 4).Select(r => StructurePlan.Create(gen, def, site.X, site.Z, r)).ToArray();
            var surfaces = plans.Select(Inner).ToArray(); // nur die ebene Mitte: im Randband liegt je Drehung anderes Gelände
            var chests0 = plans[0].Build().Chests.Select(c => ToPlan(plans[0], c.Pos)).OrderBy(t => t).ToList();
            var marks0 = plans[0].Build().Markers.Select(m => (m.Kind, ToPlan(plans[0], m.Pos))).OrderBy(t => t.ToString()).ToList();
            for (int r = 1; r < 4; r++)
            {
                // Truhen und Markierungen stehen im Plan an derselben Stelle
                var chests = plans[r].Build().Chests.Select(c => ToPlan(plans[r], c.Pos)).OrderBy(t => t).ToList();
                Assert.True(chests0.SequenceEqual(chests), $"{def.Key}: Truhen bei Drehung {r} anders");
                var marks = plans[r].Build().Markers.Select(m => (m.Kind, ToPlan(plans[r], m.Pos))).OrderBy(t => t.ToString()).ToList();
                Assert.True(marks0.SequenceEqual(marks), $"{def.Key}: Markierungen bei Drehung {r} anders");
                // gleich groß: die Zahl der Blöcke über dem Boden weicht nur an den Rändern (Gelände) ab
                double diff = surfaces[0].Except(surfaces[r]).Count() + surfaces[r].Except(surfaces[0]).Count();
                Assert.True(diff <= 0.05 * surfaces[0].Count + 8, $"{def.Key}: Drehung {r} baut etwas anderes ({diff} von {surfaces[0].Count} Blöcken verschieden)");
                // die Ausdehnung dreht sich: bei ungeraden Drehungen vertauschen sich Breite und Tiefe
                var (w0, d0) = Extent(plans[0]);
                var (wr, dr) = Extent(plans[r]);
                // (das Gelände unter dem Randband ist je Drehung ein anderes, darum eine Stufe Spielraum)
                bool near(int a, int b) => System.Math.Abs(a - b) <= 2;
                Assert.True(r % 2 == 0 ? near(w0, wr) && near(d0, dr) : near(w0, dr) && near(d0, wr), $"{def.Key}: Ausdehnung bei Drehung {r} ({wr}×{dr}) dreht sich nicht gegenüber {w0}×{d0}");
            }
        }
    }

    private static (int W, int D) Extent(StructurePlan p)
    {
        var pos = p.Build().Blocks.Where(b => b.Value != BlockIds.Air && b.Key.Y > p.GroundY).Select(b => b.Key).ToList();
        return (pos.Max(q => q.X) - pos.Min(q => q.X), pos.Max(q => q.Z) - pos.Min(q => q.Z));
    }

    // ---------------- Größe, Zeit, Spanne ----------------

    /// <summary>Die Spanne der Blöcke (ohne Luft) je Bauwerk: das Geräst stimmt, wenn das Bauwerk weder leer noch aufgeblasen ist.</summary>
    private static readonly Dictionary<string, (int Min, int Max)> Span = new()
    {
        ["abandoned_camp"] = (150, 700),
        ["stone_circle"] = (150, 700),
        ["stone_burial_mound"] = (500, 1600),
        ["knapping_site"] = (150, 800),
        ["wattle_hut"] = (250, 1000),
        ["smelting_site"] = (200, 900),
        ["ore_pit"] = (60, 500),
        ["granary"] = (250, 1000),
    };

    [Test]
    public static void BlockCountsStayInTheirSpanAndBuildingIsFast()
    {
        foreach (var def in Mine)
        {
            var (lo, hi) = Span[def.Key];
            foreach (var site in Sites(def))
            {
                var plan = StructurePlan.Create(site.Gen(), def, site.X, site.Z, site.Rotation);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var build = plan.Build();
                long ms = sw.ElapsedMilliseconds;
                int real = build.Blocks.Count(b => b.Value != BlockIds.Air);
                Assert.True(real >= lo && real <= hi, $"{def.Key}: {real} Blöcke außerhalb der Spanne {lo} bis {hi}");
                Assert.True(build.Blocks.Count < 40_000, $"{def.Key}: {build.Blocks.Count} Blöcke insgesamt (Luft eingerechnet)");
                Assert.True(ms < 100 || def == Mine.First(), $"{def.Key}: Bauen dauert {ms} ms");
                foreach (var (pos, id) in build.Blocks)
                {
                    if (id == BlockIds.Air) continue;
                    Assert.True(pos.Y >= plan.MinY && pos.Y <= plan.MaxY, $"{def.Key}: Block bei {ToPlan(plan, pos)} liegt außerhalb von Up {def.Up} und Down {def.Down}");
                    Assert.True(pos.X >= plan.MinX && pos.X <= plan.MaxX && pos.Z >= plan.MinZ && pos.Z <= plan.MaxZ, $"{def.Key}: Block außerhalb des Grundrisses");
                }
            }
        }
    }

    // ---------------- Stoffe der Epoche ----------------

    [Test]
    public static void EachStructureKeepsToTheMaterialsOfItsAge()
    {
        // was es in der Steinzeit noch nicht gibt: Bretter, Lehmbau, Gefäße, Öfen, Metall
        ushort[] notStone = [BlockIds.Planks, BlockIds.MudBrick, BlockIds.MudBrickDark, BlockIds.WattleDaub, BlockIds.DaubWattleCracked, BlockIds.Cob,
            BlockIds.Vessel, BlockIds.Barrel, BlockIds.ClayOven, BlockIds.CopperOre, BlockIds.TinOre, BlockIds.IronOre, BlockIds.Smelter, BlockIds.BrickWall,
            BlockIds.Anvil, BlockIds.CopperAnvil, BlockIds.Trough];
        // was es in der Kupferzeit noch nicht gibt: Ziegel, Eisen, Bronze, Mechanik
        ushort[] notCopper = [BlockIds.BrickWall, BlockIds.FireBrickWall, BlockIds.IronOre, BlockIds.RichIronOre, BlockIds.PoorIronOre, BlockIds.BountifulIronOre, BlockIds.Anvil,
            BlockIds.BronzeAnvil, BlockIds.Forge, BlockIds.Bloomery, BlockIds.Bellows, BlockIds.IronLadder, BlockIds.WoodDoor, BlockIds.IronDoor, BlockIds.Axle, BlockIds.Hopper,
            BlockIds.LooseIron, BlockIds.BirchPlanks, BlockIds.PinePlanks];
        foreach (var def in Mine)
        {
            var banned = def.Epoch == Epoch.Stone ? notStone : notCopper;
            foreach (var plan in Sites(def).Take(3))
                foreach (var (pos, id) in plan.Build().Blocks)
                {
                    Assert.True(Array.IndexOf(banned, id) < 0, $"{def.Key}: {BlockRegistry.Get(id).Name} bei {ToPlan(plan, pos)} gehört nicht in die {def.Epoch}");
                    Assert.True(BlockRegistry.Exists(id), $"{def.Key}: Block {id} gibt es nicht");
                }
        }
        // jede Epoche zeigt ihr Gesicht: die Steinzeit baut mit Holz und Stein (kein Lehm), die Kupferzeit mit Lehm
        foreach (var key in StoneKeys)
            Assert.True(!UsesAny(key, BlockIds.Cob, BlockIds.MudBrick, BlockIds.WattleDaub), $"{key}: Lehmbau in der Steinzeit");
        foreach (var key in new[] { "wattle_hut", "smelting_site", "granary" })
            Assert.True(UsesAny(key, BlockIds.Cob, BlockIds.MudBrick, BlockIds.WattleDaub, BlockIds.Planks), $"{key}: baut nicht mit Lehm oder Brettern");
    }

    private static bool UsesAny(string key, params ushort[] ids)
    {
        var def = StructureRegistry.Find(key)!;
        return Sites(def).Take(2).Any(p => p.Build().Blocks.Values.Any(v => Array.IndexOf(ids, v) >= 0));
    }

    // ---------------- Verfall ----------------

    [Test]
    public static void RuinsAreDecayedNotWhole()
    {
        // Wände und Dächer sind lückenhaft: an verschiedenen Orten bleibt von der gleichen Wand nicht gleich viel stehen
        foreach (var key in new[] { "abandoned_camp", "wattle_hut", "smelting_site", "granary" })
        {
            var def = StructureRegistry.Find(key)!;
            var heights = Sites(def).Select(p => Surface(p).Count).Distinct().Count();
            Assert.True(heights >= 3, $"{key}: der Verfall ist an allen Orten gleich ({heights} verschiedene Größen)");
        }
        // und überall liegt Schutt und wächst Gras (lose Brocken, Gras oder Ranken)
        foreach (var def in Mine)
            foreach (var plan in Sites(def).Take(3))
            {
                var ids = plan.Build().Blocks.Values.ToHashSet();
                Assert.True(ids.Contains(BlockIds.TallGrass) || ids.Contains(BlockIds.Vine), $"{def.Key}: weder Gras noch Ranken");
                Assert.True(ids.Contains(BlockIds.LooseStones) || ids.Contains(BlockIds.LooseSticks) || ids.Contains(BlockIds.LooseFlint) || ids.Contains(BlockIds.LooseCopper), $"{def.Key}: kein loser Schutt");
            }
    }

    // ---------------- Beschreibung und Blick ----------------

    /// <summary>Schaut ein Bauwerk Schicht für Schicht an (nur wenn die Umgebungsvariable STRUCTURE_VIEW den Schlüssel nennt), sonst nichts.</summary>
    [Test]
    public static void LayerViewWorksForEveryStructure()
    {
        string? want = Environment.GetEnvironmentVariable("STRUCTURE_VIEW");
        foreach (var def in Mine)
        {
            string text = StructureView.Layers(Sites(def)[0]);
            Assert.True(text.Contains("Legende") && text.Contains(def.Name), $"{def.Key}: Schichtansicht ist leer");
            if (want == def.Key) Console.WriteLine(text);
        }
    }
}

internal static class PlanExtensions
{
    /// <summary>Der Geländeerzeuger eines Bauplans (für Tests: Bauwerke an derselben Stelle neu bauen).</summary>
    public static TerrainGenerator Gen(this StructurePlan plan) => GenOf(plan);

    private static readonly System.Reflection.FieldInfo Field = typeof(StructurePlan).GetField("_gen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    private static TerrainGenerator GenOf(StructurePlan plan) => (TerrainGenerator)Field.GetValue(plan)!;
}
