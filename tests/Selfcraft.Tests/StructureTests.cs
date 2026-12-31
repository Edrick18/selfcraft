using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Strukturen in der Welt: das Raster, das Bauen über Chunkgrenzen, die Werkzeuge der Bauwerke und die Regeln für alle echten Bauwerke.</summary>
public static class StructureTests
{
    /// <summary>Ein kleiner Turm mit Truhe, Halter und Markierungen, nur für die Prüfung des Gerüsts.</summary>
    private static readonly StructureDef Tower = new("test_tower", "Prüfturm", Epoch.Stone, 6, c =>
    {
        c.Pad(-6, -6, 6, 6);
        c.Walls(-4, -4, 4, 4, 1, 6, BlockIds.Stone);
        c.Box(-4, 0, -4, 4, 0, 4, BlockIds.Planks);
        c.Chest(0, 1, 2, rich: true);
        c.Holder(0, 3, -3, 0); // innen an der Nordwand (z = −4); facing 0 zeigt zur Wand im Norden
        c.Marker(0, 1, 0, MarkerKind.Spawn);
        c.Marker(0, 0, 0, MarkerKind.Center);
        c.SetChance(0.5, 1, 7, 1, BlockIds.Stone);
    }) { Up = 8, About = "Zum Prüfen." };

    private static TerrainGenerator Gen(long seed) => new(seed) { StructureDefs = [Tower with { Weight = 3 }] };

    [Test]
    public static void TheGridIsDeterministicAndKeepsTheStartClear()
    {
        var a = Gen(4711);
        var b = Gen(4711);
        int mid = WorldConstants.WorldCenter, found = 0;
        for (int cz = -12; cz <= 12; cz++)
        for (int cx = -12; cx <= 12; cx++)
        {
            int gx = mid / StructureGrid.CellSize + cx, gz = mid / StructureGrid.CellSize + cz;
            var p = a.Structures.PlanOfCell(gx, gz);
            var q = b.Structures.PlanOfCell(gx, gz);
            Assert.True((p is null) == (q is null), "gleiche Startzahl, gleiche Welt");
            if (p is null) continue;
            found++;
            Assert.True(q is not null && (p.X, p.Z, p.GroundY, p.Rotation) == (q.X, q.Z, q.GroundY, q.Rotation), "gleiche Lage");
            double d = System.Math.Sqrt((double)(p.X - mid) * (p.X - mid) + (double)(p.Z - mid) * (p.Z - mid));
            Assert.True(d >= StructureGrid.SpawnClear, $"Bauwerk {d:0} Blöcke vom Start, näher als {StructureGrid.SpawnClear}");
        }
        Assert.True(found >= 5, $"zu wenige Bauwerke ({found}) auf 25 × 25 Zellen");
    }

    [Test]
    public static void PlansStayInsideTheirCellOnFlatDryGround()
    {
        var gen = Gen(99);
        int mid = WorldConstants.WorldCenter / StructureGrid.CellSize, seen = 0;
        for (int cz = -10; cz <= 10; cz++)
        for (int cx = -10; cx <= 10; cx++)
        {
            if (gen.Structures.PlanOfCell(mid + cx, mid + cz) is not { } p) continue;
            seen++;
            int x0 = (mid + cx) * StructureGrid.CellSize, z0 = (mid + cz) * StructureGrid.CellSize;
            Assert.True(p.MinX >= x0 && p.MaxX < x0 + StructureGrid.CellSize && p.MinZ >= z0 && p.MaxZ < z0 + StructureGrid.CellSize, "bleibt in seiner Zelle");
            int lo = int.MaxValue, hi = int.MinValue;
            for (int z = p.MinZ; z <= p.MaxZ; z += 3)
            for (int x = p.MinX; x <= p.MaxX; x += 3)
            {
                int h = gen.SurfaceHeight(x, z);
                lo = System.Math.Min(lo, h);
                hi = System.Math.Max(hi, h);
            }
            Assert.True(lo > WorldConstants.SeaLevel, $"Bauwerk am Wasser (tiefster Boden {lo})");
            Assert.True(hi - lo <= p.Def.MaxSlope + 3, $"Bauwerk am Hang (Unterschied {hi - lo})"); // die Stichproben im Plan sind gröber als diese
        }
        Assert.True(seen >= 3, "es gibt Bauwerke zum Prüfen");
    }

    [Test]
    public static void EveryChunkBuildsTheSameStructureAndSeamsAgree()
    {
        var gen = Gen(2024);
        int mid = WorldConstants.WorldCenter / StructureGrid.CellSize;
        StructurePlan? plan = null;
        for (int cz = -12; cz < 12 && plan is null; cz++)
        for (int cx = 3; cx < 12 && plan is null; cx++) plan = gen.Structures.PlanOfCell(mid + cx, mid + cz);
        Assert.True(plan is not null, "ein Bauwerk gefunden");
        var build = plan!.Build();
        const int n = WorldConstants.ChunkSize;
        int checkedBlocks = 0;
        foreach (var cp in ChunksOf(plan))
        {
            var chunk = gen.Generate(cp);
            var o = cp.Origin;
            foreach (var (pos, id) in build.Blocks)
            {
                if (pos.X < o.X || pos.X >= o.X + n || pos.Y < o.Y || pos.Y >= o.Y + n || pos.Z < o.Z || pos.Z >= o.Z + n) continue;
                Assert.Equal(id, chunk.Get(pos.X - o.X, pos.Y - o.Y, pos.Z - o.Z), $"Block bei {pos}");
                checkedBlocks++;
            }
        }
        Assert.Equal(build.Blocks.Count, checkedBlocks, "jeder gesetzte Block liegt in genau einem Chunk");
        Assert.True(plan.Build().Blocks.Count > 100, "das Bauwerk hat Blöcke");
    }

    private static IEnumerable<ChunkPos> ChunksOf(StructurePlan p)
    {
        const int s = WorldConstants.ChunkShift;
        for (int cy = System.Math.Max(0, p.MinY >> s); cy <= System.Math.Min(WorldConstants.ChunkColumnHeight - 1, p.MaxY + StructurePlan.ClearAbove >> s); cy++)
        for (int cz = p.MinZ >> s; cz <= p.MaxZ >> s; cz++)
        for (int cx = p.MinX >> s; cx <= p.MaxX >> s; cx++) yield return new ChunkPos(cx, cy, cz);
    }

    [Test]
    public static void RotationTurnsPlanAndFacings()
    {
        var gen = Gen(5);
        int x = WorldConstants.WorldCenter + 400, z = WorldConstants.WorldCenter + 300;
        for (int rot = 0; rot < 4; rot++)
        {
            var plan = StructurePlan.Create(gen, Tower, x, z, rot);
            var build = plan.Build();
            // die Truhe liegt im Plan bei (0, 1, 2): zwei Blöcke südlich der Mitte, gedreht mit
            var (dx, dz) = rot switch { 0 => (0, 2), 1 => (-2, 0), 2 => (0, -2), _ => (2, 0) };
            Assert.Equal(new BlockPos(x + dx, plan.GroundY + 1, z + dz), build.Chests[0].Pos, $"Truhe bei Drehung {rot}");
            Assert.Equal(RuinChests.Id(Epoch.Stone, true), build.Chests[0].Block, "reiche Truhe der Steinzeit");
            // der Halter hängt im Plan an der Nordwand (facing 0 = zeigt zur Wand im Norden), gedreht mit
            var holder = build.Blocks.First(b => TorchHolders.Is(b.Value));
            Assert.Equal(rot & 3, TorchHolders.FacingOf(holder.Value), $"Halter bei Drehung {rot}");
            Assert.True(TorchHolders.Of(holder.Value) == TorchHolders.Old && TorchHolders.StateOf(holder.Value) == HolderState.Lit, "alter, brennender Halter");
            Assert.Equal(2, build.Markers.Count, "zwei Markierungen");
            foreach (var m in build.Markers)
                Assert.True(m.Pos.X >= plan.MinX && m.Pos.X <= plan.MaxX && m.Pos.Z >= plan.MinZ && m.Pos.Z <= plan.MaxZ, "Markierung im Grundriss");
        }
    }

    [Test]
    public static void RuinChestsCarryEpochAndGradeInTheirBlock()
    {
        foreach (var epoch in RuinChests.Epochs)
            foreach (bool rich in new[] { false, true })
            {
                ushort id = RuinChests.Id(epoch, rich);
                Assert.True(RuinChests.Is(id) && RuinChests.EpochOf(id) == epoch && RuinChests.RichOf(id) == rich, $"{epoch} {rich}");
                Assert.True(BlockRegistry.Exists(id), "Block ist angemeldet");
            }
        Assert.True(!RuinChests.Is(BlockIds.Chest) && !RuinChests.Is((ushort)(BlockIds.RuinChestFrom + RuinChests.Count)), "Grenzen");
    }

    [Test]
    public static void LootFillsDeterministically()
    {
        var pos = new BlockPos(1000, 120, -300);
        var a = Loot.Fill(Epoch.Bronze, false, 77, pos);
        var b = Loot.Fill(Epoch.Bronze, false, 77, pos);
        Assert.True(a.SequenceEqual(b), "gleiche Truhe, gleicher Inhalt");
        Assert.Equal(ContainerRules.ChestSlots, a.Length, "Felder wie die Truhe");
        Assert.True(a.Any(s => !s.IsEmpty), "nicht leer");
    }

    // ---------------- Regeln für alle echten Bauwerke ----------------

    /// <summary>Eine Stelle, so eben, wie das Raster sie für dieses Bauwerk verlangt, damit die Prüfung nicht am Gelände einer festen Stelle hängt.</summary>
    internal static (int X, int Z) LevelPlace(TerrainGenerator gen, StructureDef def)
    {
        for (int k = 0; k < 400; k++)
        {
            int x = WorldConstants.WorldCenter + 900 + k % 20 * 60, z = WorldConstants.WorldCenter - 700 - k / 20 * 60, lo = int.MaxValue, hi = 0;
            for (int i = -4; i <= 4; i++)
            for (int j = -4; j <= 4; j++)
            {
                int h = gen.SurfaceHeight(x + i * def.Radius / 4, z + j * def.Radius / 4);
                (lo, hi) = (System.Math.Min(lo, h), System.Math.Max(hi, h));
            }
            if (lo > WorldConstants.SeaLevel + 1 && hi - lo <= def.MaxSlope) return (x, z);
        }
        throw new Exception($"{def.Key}: kein ebener Platz gefunden");
    }

    [Test]
    public static void EveryRealStructureObeysTheRules()
    {
        var keys = new HashSet<string>();
        foreach (var def in StructureRegistry.All)
        {
            Assert.True(keys.Add(def.Key), $"Schlüssel {def.Key} doppelt");
            Assert.True(def.Radius >= 2 && def.Radius <= StructureGrid.MaxRadius, $"{def.Key}: Halbmesser");
            Assert.True(def.About.Length > 10 && def.Name.Length > 2, $"{def.Key}: Name und Satz für das Lexikon");
            var gen = new TerrainGenerator(1234) { StructureDefs = [def] };
            var (x, z) = LevelPlace(gen, def);
            foreach (int rot in new[] { 0, 1, 3 })
            {
                var plan = StructurePlan.Create(gen, def, x, z, rot);
                var build = plan.Build();
                Assert.True(build.Blocks.Count >= 40, $"{def.Key}: zu wenig Blöcke ({build.Blocks.Count})");
                foreach (var (pos, id) in build.Blocks)
                {
                    Assert.True(pos.X >= plan.MinX && pos.X <= plan.MaxX && pos.Z >= plan.MinZ && pos.Z <= plan.MaxZ, $"{def.Key}: Block {pos} außerhalb des Grundrisses (Halbmesser {def.Radius})");
                    Assert.True(pos.Y >= plan.MinY && pos.Y <= plan.MaxY + 30 && WorldConstants.IsInsideHeight(pos.Y), $"{def.Key}: Block {pos} außerhalb der Höhen (Up {def.Up}, Down {def.Down})");
                    Assert.True(BlockRegistry.Exists(id), $"{def.Key}: Block {id} bei {pos} gibt es nicht");
                }
                foreach (var m in build.Markers)
                    Assert.True(m.Pos.X >= plan.MinX && m.Pos.X <= plan.MaxX && m.Pos.Z >= plan.MinZ && m.Pos.Z <= plan.MaxZ, $"{def.Key}: Markierung außerhalb");
                foreach (var c in build.Chests)
                    Assert.True(build.Blocks.TryGetValue(c.Pos, out var b) && RuinChests.Is(b) && RuinChests.EpochOf(b) == def.Epoch, $"{def.Key}: Truhe bei {c.Pos} fehlt oder hat die falsche Epoche");
            }
        }
    }
}
