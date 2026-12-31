using System.Collections.Concurrent;
using System.Diagnostics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die acht Bauwerke der Bronze- und der Eisenzeit (Gehöft, Brunnen, Wallburg, Grabhügel; Wachturm, Kapelle, Stollen, Schmiede): ob sie
/// in der Welt vorkommen, ob ihre Truhen und Markierungen stimmen und zu Fuß erreichbar sind, ob die Drehung nur dreht und ob Blöcke,
/// Höhen und Rechenzeit in den Grenzen bleiben.
/// </summary>
public static class BronzeIronStructureTests
{
    private static readonly (string Key, Epoch Epoch)[] Kinds =
    [
        ("homestead", Epoch.Bronze), ("old_well", Epoch.Bronze), ("hill_fort", Epoch.Bronze), ("bronze_barrow", Epoch.Bronze),
        ("watchtower", Epoch.Iron), ("chapel", Epoch.Iron), ("mine_entrance", Epoch.Iron), ("smithy_ruin", Epoch.Iron),
    ];

    private const long Seed = 1234;

    private static TerrainGenerator GenOf(StructureDef def) => new(Seed) { StructureDefs = [def] };

    /// <summary>Echte Plätze aus dem Raster der Welt (nur diese Art im Raster), die der Mitte der Epoche am nächsten liegen.</summary>
    private static List<StructurePlan> Sites(string key, int count = 3) => [.. Found.GetOrAdd(key, AllSites).Take(count)];

    private static readonly ConcurrentDictionary<string, List<StructurePlan>> Found = new();

    private static List<StructurePlan> AllSites(string key)
    {
        var def = StructureRegistry.Find(key) ?? throw new Exception($"Bauwerk {key} nicht angemeldet");
        var gen = GenOf(def);
        int mid = WorldConstants.WorldCenter / StructureGrid.CellSize;
        var found = new List<StructurePlan>();
        for (int cz = -16; cz <= 16; cz++)
        for (int cx = -16; cx <= 16; cx++)
            if (gen.Structures.PlanOfCell(mid + cx, mid + cz) is { } p) found.Add(p);
        double Off(StructurePlan p) => System.Math.Abs(System.Math.Sqrt(System.Math.Pow(p.X - WorldConstants.WorldCenter, 2) + System.Math.Pow(p.Z - WorldConstants.WorldCenter, 2))
            - ((int)def.Epoch + 0.5) * StructureGrid.EpochBand);
        return [.. found.OrderBy(Off)];
    }

    /// <summary>Der Plan an derselben Stelle, anders gedreht (der Boden bleibt derselbe, denn die Stichproben sind symmetrisch).</summary>
    private static StructurePlan Turned(StructurePlan p, int rotation) => StructurePlan.Create(GenOf(p.Def), p.Def, p.X, p.Z, rotation);

    // ---------------- sie gibt es ----------------

    [Test]
    public static void AllEightAreRegisteredWithTheRightEpoch()
    {
        foreach (var (key, epoch) in Kinds)
        {
            var def = StructureRegistry.Find(key);
            Assert.True(def is not null, $"{key} fehlt in der Liste der Bauwerke");
            Assert.Equal(epoch, def!.Epoch, $"{key}: Epoche");
            Assert.True(def.Weight > 0 && def.Up > 0, $"{key}: Gewicht und Höhe");
        }
        // die Burgruine (CastleStructures) zählt auch zur Eisenzeit, gehört aber dem Burg-Test; Theater, Badehaus und Klostergarten (PlaceStructures) prüft SiteTests
        Assert.Equal(Kinds.Length, StructureRegistry.All.Count(d => d.Epoch is Epoch.Bronze or Epoch.Iron && d.Key is not ("castle_ruin" or "theatre" or "bathhouse" or "cloister_garden")), "genau diese acht in Bronze und Eisen (ohne Burg)");
        Assert.Equal(StructureRegistry.All.Count, StructureRegistry.All.Select(d => d.Key).Distinct().Count(), "alle Schlüssel verschieden");
    }

    [Test]
    public static void EveryKindAppearsInTheWorldOnFlatDryGround()
    {
        foreach (var (key, _) in Kinds)
        {
            var sites = Sites(key);
            Assert.True(sites.Count >= 3, $"{key}: nur {sites.Count} Plätze auf 33 × 33 Zellen");
            foreach (var p in sites)
            {
                Assert.True(p.GroundY > WorldConstants.SeaLevel, $"{key}: Boden bei {p.GroundY} im Wasser");
                Assert.True(p.MinX >= (p.X >> 7 << 7) && p.MaxX < (p.X >> 7 << 7) + StructureGrid.CellSize, $"{key}: Grundriss verlässt die Zelle");
            }
        }
    }

    // ---------------- Truhen und Markierungen ----------------

    [Test]
    public static void EachHasEpochChestsAndMarkers()
    {
        foreach (var (key, epoch) in Kinds)
        foreach (var p in Sites(key, 2))
        {
            var build = p.Build();
            Assert.True(build.Chests.Count is >= 1 and <= 8, $"{key}: {build.Chests.Count} Truhen");
            Assert.True(build.Chests.Any(c => c.Rich), $"{key}: keine reiche Truhe");
            Assert.True(build.Chests.Any(c => !c.Rich), $"{key}: keine gewöhnliche Truhe");
            Assert.Equal(build.Chests.Count, build.Chests.Select(c => c.Pos).Distinct().Count(), $"{key}: zwei Truhen am selben Platz");
            foreach (var c in build.Chests)
            {
                Assert.Equal(RuinChests.Id(epoch, c.Rich), c.Block, $"{key}: Truhenblock bei {c.Pos}");
                Assert.Equal(c.Block, build.Blocks[c.Pos], $"{key}: an der Truhe bei {c.Pos} liegt ein anderer Block");
            }
            Assert.Equal(1, build.Markers.Count(m => m.Kind == MarkerKind.Center), $"{key}: genau eine Mitte");
            Assert.True(build.Markers.Count(m => m.Kind == MarkerKind.Spawn) is >= 1 and <= 6, $"{key}: Spawnmarken");
            foreach (var m in build.Markers)
                Assert.True(m.Pos.X >= p.MinX && m.Pos.X <= p.MaxX && m.Pos.Z >= p.MinZ && m.Pos.Z <= p.MaxZ && m.Pos.Y >= p.MinY && m.Pos.Y <= p.MaxY, $"{key}: Marke {m.Kind} außerhalb");
        }
    }

    [Test]
    public static void ChestsOpenUpwardsAndSpawnsStandOnSolidGround()
    {
        foreach (var (key, _) in Kinds)
        foreach (var p in Sites(key, 10))
        {
            var w = new Walk(p);
            foreach (var c in p.Build().Chests)
                Assert.True(w.Free(c.Pos.X, c.Pos.Y + 1, c.Pos.Z), $"{key}: über der Truhe bei {Local(p, c.Pos)} ist ein fester Block, der Deckel geht nicht auf");
            foreach (var m in p.Build().Markers.Where(m => m.Kind == MarkerKind.Spawn))
                Assert.True(w.Stand(m.Pos.X, m.Pos.Y, m.Pos.Z), $"{key}: Spawnmarke bei {Local(p, m.Pos)} steht nicht frei auf festem Grund");
        }
    }

    private static string Local(StructurePlan p, BlockPos pos) => $"({pos.X - p.X}, {pos.Y - p.GroundY}, {pos.Z - p.Z})";

    // ---------------- Erreichbarkeit ----------------

    [Test]
    public static void EveryChestAndSpawnCanBeReachedOnFoot()
    {
        foreach (var (key, _) in Kinds)
        foreach (var site in Sites(key, 10))
        foreach (int rot in new[] { site.Rotation, (site.Rotation + 2) & 3 })
        {
            var p = Turned(site, rot);
            var w = new Walk(p);
            var reach = w.ReachFromOutside();
            Assert.True(reach.Count > 40, $"{key}: von außen kommt man kaum hinein ({reach.Count} Stellen)");
            foreach (var c in p.Build().Chests)
                Assert.True(w.CanTouch(reach, c.Pos), $"{key}: Truhe bei {Local(p, c.Pos)} ist zu Fuß nicht zu erreichen (Drehung {p.Rotation})");
            foreach (var m in p.Build().Markers.Where(m => m.Kind == MarkerKind.Spawn))
                Assert.True(reach.Contains((m.Pos.X, m.Pos.Y, m.Pos.Z)), $"{key}: Spawnmarke bei {Local(p, m.Pos)} ist zu Fuß nicht zu erreichen (Drehung {p.Rotation})");
        }
    }

    [Test]
    public static void ReachabilityHoldsInEveryRotation()
    {
        foreach (var (key, _) in Kinds)
        {
            var site = Sites(key, 1)[0];
            for (int rot = 0; rot < 4; rot++)
            {
                var p = Turned(site, rot);
                var w = new Walk(p);
                var reach = w.ReachFromOutside();
                foreach (var c in p.Build().Chests)
                    Assert.True(w.CanTouch(reach, c.Pos), $"{key}: Truhe bei {Local(p, c.Pos)} bei Drehung {rot} nicht zu erreichen");
            }
        }
    }

    /// <summary>Wie ein Spieler sich bewegt: gehen, eine Stufe hinauf (mit Platz zum Springen), bis drei Blöcke hinab, Leitern.</summary>
    private sealed class Walk
    {
        private readonly StructurePlan _plan;
        private readonly StructureBuild _build;

        public Walk(StructurePlan plan)
        {
            _plan = plan;
            _build = plan.Build();
        }

        /// <summary>Was an dieser Stelle steht: gesetzt, sonst gewachsener Boden (bis zur Mitte) und darüber Luft.</summary>
        private ushort At(int x, int y, int z) => _build.Blocks.TryGetValue(new BlockPos(x, y, z), out var id) ? id : y <= _plan.GroundY ? BlockIds.Stone : BlockIds.Air;

        private bool Solid(int x, int y, int z) => BlockRegistry.IsSolid(At(x, y, z));

        public bool Free(int x, int y, int z) => !Solid(x, y, z) && (!Bulk.InWay(At(x, y, z)) || Ladders.Is(At(x, y, z)));

        private bool LadderAt(int x, int y, int z) => Ladders.Is(At(x, y, z)) || Ladders.Is(At(x, y + 1, z));

        /// <summary>Füße und Kopf frei, darunter fester Boden oder eine Leiter.</summary>
        public bool Stand(int x, int y, int z) => Free(x, y, z) && Free(x, y + 1, z) && (Solid(x, y - 1, z) || LadderAt(x, y, z));

        private bool Climb(int x, int y, int z) => Free(x, y, z) && Free(x, y + 1, z) && LadderAt(x, y, z);

        public HashSet<(int X, int Y, int Z)> ReachFromOutside()
        {
            var seen = new HashSet<(int, int, int)>();
            var queue = new Queue<(int X, int Y, int Z)>();
            void Add(int x, int y, int z)
            {
                if (y < _plan.MinY - 1 || y > _plan.MaxY + 2 || x < _plan.MinX - 1 || x > _plan.MaxX + 1 || z < _plan.MinZ - 1 || z > _plan.MaxZ + 1) return;
                if (seen.Add((x, y, z))) queue.Enqueue((x, y, z));
            }
            // von überall am Rand des Grundrisses, auf der Höhe des Bodens
            for (int x = _plan.MinX; x <= _plan.MaxX; x++)
            for (int z = _plan.MinZ; z <= _plan.MaxZ; z++)
                if ((x == _plan.MinX || x == _plan.MaxX || z == _plan.MinZ || z == _plan.MaxZ) && Stand(x, _plan.GroundY + 1, z)) Add(x, _plan.GroundY + 1, z);
            ReadOnlySpan<(int, int)> dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];
            while (queue.Count > 0)
            {
                var (x, y, z) = queue.Dequeue();
                foreach (var (dx, dz) in dirs)
                {
                    int nx = x + dx, nz = z + dz;
                    if (Stand(nx, y, nz)) Add(nx, y, nz);
                    if (Stand(nx, y + 1, nz) && Free(x, y + 2, z)) Add(nx, y + 1, nz); // eine Stufe hinauf, mit Platz zum Springen
                    for (int d = 1; d <= 3; d++)
                    {
                        if (!Free(nx, y - d + 1, nz) || !Free(nx, y - d + 2, nz)) break;
                        if (Stand(nx, y - d, nz) && Free(nx, y + 1, nz)) { Add(nx, y - d, nz); break; }
                    }
                }
                if (Climb(x, y + 1, z)) Add(x, y + 1, z);
                if (Climb(x, y - 1, z) || Stand(x, y - 1, z)) Add(x, y - 1, z);
            }
            return seen;
        }

        /// <summary>Ob man von einer erreichbaren Stelle aus an die Truhe kommt: daneben (±1 Höhe) oder darauf.</summary>
        public bool CanTouch(HashSet<(int X, int Y, int Z)> reach, BlockPos chest)
        {
            foreach (var (x, y, z) in reach)
            {
                int dx = System.Math.Abs(x - chest.X), dz = System.Math.Abs(z - chest.Z), dy = y - chest.Y;
                if (dx + dz == 1 && dy is >= -1 and <= 1) return true;
                if (dx + dz == 0 && dy == 1) return true;
            }
            return false;
        }
    }

    // ---------------- Drehung ----------------

    /// <summary>Weltlage zurück in Planungskoordinaten (die Umkehrung von <see cref="StructureContext.World"/>).</summary>
    private static (int X, int Y, int Z) ToPlan(StructurePlan p, BlockPos pos)
    {
        int dx = pos.X - p.X, dz = pos.Z - p.Z;
        var (x, z) = p.Rotation switch { 0 => (dx, dz), 1 => (dz, -dx), 2 => (-dx, -dz), _ => (-dz, dx) };
        return (x, pos.Y - p.GroundY, z);
    }

    [Test]
    public static void RotationOnlyTurnsTheWorld()
    {
        foreach (var (key, _) in Kinds)
        {
            var site = Sites(key, 1)[0];
            var baseBuild = Turned(site, 0).Build();
            var chests0 = baseBuild.Chests.Select(c => ToPlan(Turned(site, 0), c.Pos)).OrderBy(t => t).ToList();
            var marks0 = baseBuild.Markers.Select(m => (m.Kind, ToPlan(Turned(site, 0), m.Pos))).OrderBy(t => t).ToList();
            int solid0 = baseBuild.Blocks.Count(b => b.Value != BlockIds.Air);
            for (int rot = 1; rot < 4; rot++)
            {
                var p = Turned(site, rot);
                var b = p.Build();
                Assert.Equal(site.GroundY, p.GroundY, $"{key}: Boden bei Drehung {rot}");
                Assert.True(chests0.SequenceEqual(b.Chests.Select(c => ToPlan(p, c.Pos)).OrderBy(t => t)), $"{key}: Truhen liegen bei Drehung {rot} im Plan woanders");
                Assert.True(marks0.SequenceEqual(b.Markers.Select(m => (m.Kind, ToPlan(p, m.Pos))).OrderBy(t => t)), $"{key}: Marken liegen bei Drehung {rot} im Plan woanders");
                int solid = b.Blocks.Count(x => x.Value != BlockIds.Air);
                Assert.True(System.Math.Abs(solid - solid0) <= solid0 / 6, $"{key}: Blockzahl {solid} bei Drehung {rot}, {solid0} bei 0 (nur das Gelände darf abweichen)");
                // die Leiterblöcke drehen sich mit: dieselbe Zahl, jede an einer Wand
                Assert.Equal(baseBuild.Blocks.Count(x => Ladders.Is(x.Value)), b.Blocks.Count(x => Ladders.Is(x.Value)), $"{key}: Leitern bei Drehung {rot}");
                Assert.Equal(baseBuild.Blocks.Count(x => TorchHolders.Is(x.Value)), b.Blocks.Count(x => TorchHolders.Is(x.Value)), $"{key}: Fackelhalter bei Drehung {rot}");
            }
        }
    }

    [Test]
    public static void LaddersAndHoldersHangOnWalls()
    {
        foreach (var (key, _) in Kinds)
        foreach (int rot in new[] { 0, 1, 2, 3 })
        {
            var p = Turned(Sites(key, 1)[0], rot);
            var w = new Walk(p);
            foreach (var (pos, id) in p.Build().Blocks.Where(b => TorchHolders.Is(b.Value) || Ladders.Is(b.Value)))
            {
                // facing zeigt zur Wand, an der das Ding hängt: 0 = Norden (−z), 1 = Osten, 2 = Süden, 3 = Westen
                int f = TorchHolders.Is(id) ? TorchHolders.FacingOf(id) : Ladders.Facing(id);
                var (dx, dz) = f switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };
                Assert.True(!w.Free(pos.X + dx, pos.Y, pos.Z + dz), $"{key}: {(TorchHolders.Is(id) ? "Halter" : "Leiter")} bei {Local(p, pos)} hängt bei Drehung {rot} an keiner Wand");
            }
        }
    }

    // ---------------- Grenzen ----------------

    [Test]
    public static void BlocksStayInsideCountAndHeightLimits()
    {
        foreach (var (key, _) in Kinds)
        foreach (int rot in new[] { 0, 1, 2, 3 })
        {
            var p = Turned(Sites(key, 1)[0], rot);
            var build = p.Build();
            int solid = build.Blocks.Count(b => b.Value != BlockIds.Air);
            Assert.True(solid is >= 300 and <= 25000, $"{key}: {solid} gesetzte Blöcke");
            int lo = int.MaxValue, hi = int.MinValue;
            foreach (var (pos, id) in build.Blocks)
            {
                Assert.True(pos.X >= p.MinX && pos.X <= p.MaxX && pos.Z >= p.MinZ && pos.Z <= p.MaxZ, $"{key}: Block bei {Local(p, pos)} außerhalb des Grundrisses");
                Assert.True(BlockRegistry.Exists(id), $"{key}: Block {id} gibt es nicht");
                if (id == BlockIds.Air) continue;
                Assert.True(pos.Y >= p.MinY && pos.Y <= p.MaxY, $"{key}: Block {BlockRegistry.Get(id).Name} bei {Local(p, pos)} außerhalb der Höhen (hoch {p.Def.Up}, tief {p.Def.Down})");
                lo = System.Math.Min(lo, pos.Y);
                hi = System.Math.Max(hi, pos.Y);
            }
            Assert.True(hi - p.GroundY >= p.Def.Up - 6 || p.Def.Up <= 8, $"{key}: höchster Block nur {hi - p.GroundY} über dem Boden, angegeben sind {p.Def.Up}");
            Assert.True(p.Def.Down == 0 || p.GroundY - lo >= p.Def.Down - 3, $"{key}: tiefster Block nur {p.GroundY - lo} unter dem Boden, angegeben sind {p.Def.Down}");
            Assert.True(p.GroundY + p.Def.Up < WorldConstants.WorldHeight && p.GroundY - p.Def.Down > 0, $"{key}: Höhen reichen aus der Welt");
        }
    }

    [Test]
    public static void BuildingIsFastAndRepeatable()
    {
        foreach (var (key, _) in Kinds)
        {
            var site = Sites(key, 1)[0];
            Turned(site, 0).Build(); // warmlaufen
            long best = long.MaxValue;
            StructureBuild? first = null;
            for (int i = 0; i < 3; i++)
            {
                var p = Turned(site, 0);
                var sw = Stopwatch.StartNew();
                var b = p.Build();
                best = System.Math.Min(best, sw.ElapsedMilliseconds);
                first ??= b;
                Assert.True(first.Blocks.Count == b.Blocks.Count && first.Blocks.All(kv => b.Blocks.TryGetValue(kv.Key, out var v) && v == kv.Value), $"{key}: zweimal gebaut, zwei verschiedene Bauwerke");
            }
            // jeder berührte Chunk baut das ganze Bauwerk noch einmal: bei vielen Chunks darf ein Durchgang nicht lange dauern
            Assert.True(best <= 400, $"{key}: ein Durchgang dauert {best} ms");
        }
    }

    [Test]
    public static void ChunksCarryExactlyWhatWasBuilt()
    {
        foreach (var (key, _) in Kinds)
        {
            var site = Sites(key, 1)[0];
            var gen = GenOf(site.Def);
            var plan = gen.Structures.PlanOfCell(site.X >> 7, site.Z >> 7)!;
            var build = plan.Build();
            const int n = WorldConstants.ChunkSize;
            int seen = 0;
            var sw = Stopwatch.StartNew();
            const int s = WorldConstants.ChunkShift;
            for (int cy = System.Math.Max(0, plan.MinY >> s); cy <= System.Math.Min(WorldConstants.ChunkColumnHeight - 1, plan.MaxY >> s); cy++)
            for (int cz = plan.MinZ >> s; cz <= plan.MaxZ >> s; cz++)
            for (int cx = plan.MinX >> s; cx <= plan.MaxX >> s; cx++)
            {
                var cp = new ChunkPos(cx, cy, cz);
                var chunk = gen.Generate(cp);
                var o = cp.Origin;
                foreach (var (pos, id) in build.Blocks)
                {
                    if (pos.X < o.X || pos.X >= o.X + n || pos.Y < o.Y || pos.Y >= o.Y + n || pos.Z < o.Z || pos.Z >= o.Z + n) continue;
                    Assert.Equal(id, chunk.Get(pos.X - o.X, pos.Y - o.Y, pos.Z - o.Z), $"{key}: Block bei {Local(plan, pos)}");
                    seen++;
                }
            }
            Assert.True(seen >= build.Blocks.Count(b => b.Value != BlockIds.Air) && seen <= build.Blocks.Count, $"{key}: nur {seen} von {build.Blocks.Count} Blöcken in Chunks gefunden");
            Assert.True(sw.ElapsedMilliseconds < 20000, $"{key}: alle Chunks zusammen dauerten {sw.ElapsedMilliseconds} ms");
        }
    }
}
