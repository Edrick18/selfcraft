using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Relics: Schiffswracks, Tempelruinen, Fossilien und Skelette.</summary>
public static class RelicsTests
{
    private const int C = WorldConstants.WorldCenter, S = WorldConstants.ChunkSize;

    private static TerrainGenerator World(long seed, bool relics = true, StartingClimate climate = StartingClimate.Temperate) =>
        new(seed) { MeanTemperature = new Climate(seed, new WorldSettings { StartingClimate = climate }, C).MeanTemperature, Relics = relics };

    /// <summary>Je Startklima eine Welt: Die drei Baustile der Tempel folgen der Gegend, und die nächste andere liegt Kilometer weit.</summary>
    private static readonly (long Seed, StartingClimate Climate)[] Worlds = [(4711, StartingClimate.Temperate), (99, StartingClimate.Hot), (2025, StartingClimate.Icy)];

    private static readonly Lazy<(TerrainGenerator Gen, StructurePlan[] Plans)[]> Found = new(() =>
        [.. Worlds.Select(w =>
        {
            var gen = World(w.Seed, climate: w.Climate);
            StructurePlan[] plans = [.. from cz in Enumerable.Range(-9, 18) from cx in Enumerable.Range(-9, 18) let p = gen.Structures.Relics!.PlanOfCell((C >> 8) + cx, (C >> 8) + cz) where p is not null select p];
            return (gen, plans);
        })]);

    /// <summary>Je Art die ersten Funde beider Welten.</summary>
    private static IEnumerable<(TerrainGenerator Gen, StructurePlan Plan)> Samples(int each) =>
        Found.Value.SelectMany(w => w.Plans.Select(p => (w.Gen, p))).GroupBy(x => x.p.Def.Key).SelectMany(g => g.Take(each));

    /// <summary>Schiffe, die im Packeis festsitzen: flaches Meer unter einer Eisdecke.</summary>
    private static (TerrainGenerator Gen, StructurePlan Plan)[] InIce => [.. from w in Found.Value from p in w.Plans
        where ShipWrecks.Is(p.Def.Key) && w.Gen.SeaFreezes(p.X, p.Z) && p.GroundY is >= WorldConstants.SeaLevel - 9 and <= WorldConstants.SeaLevel - 5 select (w.Gen, p)];

    // ---------------- Lage ----------------

    [Test]
    public static void RelicsAreSpreadAndKeepClearOfEverythingElse()
    {
        foreach (var (gen, plans) in Found.Value)
        {
            int ships = plans.Count(p => ShipWrecks.Is(p.Def.Key)), temples = plans.Length - ships;
            Console.WriteLine($"    Welt {gen.Seed}: {ships} Wracks, {temples} Tempel auf 324 Feldern");
            Assert.True(ships is >= 8 and <= 110, $"{ships} Wracks");
            Assert.True(temples is >= 8 and <= 90, $"{temples} Tempel");
            foreach (var p in plans)
            {
                Assert.Equal(0, gen.Structures.BuiltIn(p.MinX, p.MinZ, p.MaxX, p.MaxZ).Count, $"{p.Def.Name} bei {p.X}, {p.Z}: steht in einem anderen Bauwerk");
                Assert.True(p.MinX >> 8 == p.MaxX >> 8 && p.MinZ >> 8 == p.MaxZ >> 8, $"{p.Def.Name}: bleibt in seinem Feld");
                double dx = p.X - C, dz = p.Z - C;
                Assert.True(System.Math.Sqrt(dx * dx + dz * dz) > RelicSites.SpawnClear, "fern vom Start");
            }
        }
        foreach (var key in ShipWrecks.Defs.Concat(TempleStructures.Defs).Select(d => d.Key))
            Assert.True(Found.Value.Any(w => w.Plans.Any(p => p.Def.Key == key)), $"{key}: kommt vor");
    }

    [Test]
    public static void RelicsFollowTheSeedInAnyOrder()
    {
        var (gen, plans) = Found.Value[0];
        var again = World(gen.Seed);
        foreach (var p in plans.Reverse())
        {
            var q = again.Structures.Relics!.PlanOfCell(p.X >> 8, p.Z >> 8);
            Assert.True(q is not null && (q.X, q.Z, q.GroundY, q.Rotation, q.Seed, q.Def.Key) == (p.X, p.Z, p.GroundY, p.Rotation, p.Seed, p.Def.Key), $"{p.Def.Name}: gleiche Lage");
        }
    }

    [Test]
    public static void TheSwitchAndMissingClimateLeaveNothing()
    {
        foreach (var gen in new[] { World(4711, relics: false), new TerrainGenerator(4711) })
        {
            Assert.True(Found.Value[0].Plans.All(p => gen.Structures.Relics!.PlanOfCell(p.X >> 8, p.Z >> 8) is null), "keine Wracks und Tempel");
            Assert.True(gen.FossilAt(new BlockPos(C, 60, C)) is null, "keine Fossilien");
        }
    }

    /// <summary>Ein Bauwerk steht, wenn jeder feste Block über Blöcke am Boden hängt; einzelne Brocken in der Luft darf es nicht geben.</summary>
    [Test]
    public static void NothingHangsInTheAir()
    {
        foreach (var (gen, plan) in Samples(2).Concat(InIce.Take(2)))
        {
            var map = new ChunkMap();
            for (int cz = (plan.MinZ >> 5) - 1; cz <= (plan.MaxZ >> 5) + 1; cz++)
            for (int cx = (plan.MinX >> 5) - 1; cx <= (plan.MaxX >> 5) + 1; cx++)
            for (int cy = (plan.MinY >> 5) - 1; cy <= plan.MaxY + 2 >> 5; cy++) map.PutChunk(gen.Generate(new ChunkPos(cx, cy, cz)));
            var own = plan.Build().Blocks;
            var held = new HashSet<BlockPos>();
            var open = new Queue<BlockPos>();
            for (int z = plan.MinZ - 1; z <= plan.MaxZ + 1; z++)
            for (int x = plan.MinX - 1; x <= plan.MaxX + 1; x++)
            {
                var p = new BlockPos(x, System.Math.Min(plan.MinY - 2, gen.SurfaceHeight(x, z) - 1), z);
                if (held.Add(p)) open.Enqueue(p);
                var ice = new BlockPos(x, WorldConstants.SeaLevel, z); // die Eisdecke ringsum trägt ebenfalls
                if (x < plan.MinX || x > plan.MaxX || z < plan.MinZ || z > plan.MaxZ)
                    if (map.GetBlock(ice) is BlockIds.Ice or BlockIds.SnowyIce && held.Add(ice)) open.Enqueue(ice);
            }
            while (open.Count > 0)
            {
                var p = open.Dequeue();
                foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
                {
                    var q = p.Offset(dx, dy, dz);
                    if (q.X < plan.MinX - 1 || q.X > plan.MaxX + 1 || q.Z < plan.MinZ - 1 || q.Z > plan.MaxZ + 1 || q.Y > plan.MaxY + 1 || held.Contains(q)) continue;
                    ushort id = map.GetBlock(q);
                    if (id == BlockIds.Air || BlockRegistry.IsLiquid(id) && !RelicIds.IsSeaChest(id)) continue;
                    held.Add(q);
                    open.Enqueue(q);
                }
            }
            var loose = own.Where(b => b.Value != BlockIds.Air && !BlockRegistry.IsLiquid(b.Value) && !held.Contains(b.Key) && map.GetBlock(b.Key) == b.Value).ToList();
            Assert.True(loose.Count == 0, $"{plan.Def.Name} bei {plan.X}, {plan.GroundY}, {plan.Z}: {loose.Count} Blöcke schweben, etwa {(loose.Count > 0 ? $"{BlockRegistry.Get(loose[0].Value).Name} bei {loose[0].Key}" : "")}");
        }
    }

    /// <summary>Ein Schiff im Packeis ragt heraus und liegt nicht darunter; seine Kisten stehen trocken.</summary>
    [Test]
    public static void ShipsInPackIceStickOut()
    {
        Assert.True(InIce.Length > 0, "in der eisigen Welt sitzt ein Schiff fest");
        foreach (var (_, plan) in InIce)
        {
            var hull = plan.Build().Blocks.Where(b => b.Value != BlockIds.Air && !BlockRegistry.IsLiquid(b.Value)).ToList();
            int above = hull.Count(b => b.Key.Y > WorldConstants.SeaLevel);
            Assert.True(above > hull.Count / 3 && hull.All(b => b.Key.Y >= WorldConstants.SeaLevel - 2), $"{plan.Def.Name} bei {plan.X}, {plan.Z}: {above} von {hull.Count} über dem Eis, tiefster {hull.Min(b => b.Key.Y)}");
        }
    }

    [Test]
    public static void ChunksOfARelicAreTheSameInAnyOrderAndShapesFit()
    {
        foreach (var (gen, plan) in Samples(1))
        {
            var there = new List<Chunk>();
            for (int cz = plan.MinZ >> 5; cz <= plan.MaxZ >> 5; cz++)
            for (int cx = plan.MinX >> 5; cx <= plan.MaxX >> 5; cx++)
            for (int cy = plan.MinY >> 5; cy <= plan.MaxY >> 5; cy++) there.Add(gen.Generate(new ChunkPos(cx, cy, cz)));
            var other = World(gen.Seed, climate: Worlds.First(w => w.Seed == gen.Seed).Climate);
            there.Reverse();
            foreach (var chunk in there)
            {
                var again = other.Generate(chunk.Pos);
                for (int y = 0; y < S; y++)
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    ushort id = chunk.Get(x, y, z);
                    Assert.Equal(id, again.Get(x, y, z), $"{plan.Def.Name}: gleicher Block");
                    var bits = chunk.ShapeAt(x, y, z);
                    Assert.True(bits is null || Chiseled.Is(id), $"{plan.Def.Name}: Form nur in gemeißelten Blöcken, nicht in {BlockRegistry.Get(id).Name}");
                    Assert.True(bits is null ? again.ShapeAt(x, y, z) is null : again.ShapeAt(x, y, z) is { } b && b.AsSpan().SequenceEqual(bits), "gleiche Form");
                }
            }
        }
    }

    [Test]
    public static void EveryWreckAndTempleHoldsSomethingToFind()
    {
        foreach (var (_, plan) in Samples(3))
        {
            var build = plan.Build();
            int chests = build.Chests.Count + build.Blocks.Values.Count(RelicIds.IsShutSeaChest);
            Assert.True(chests > 0 || plan.Def.Key == "wreck_boat", $"{plan.Def.Name}: {chests} Kisten");
            Assert.True(build.Shapes.Count > (plan.Def.Key == "wreck_boat" ? 60 : 150), $"{plan.Def.Name}: {build.Shapes.Count} fein gemeißelte Blöcke");
            foreach (var (pos, id) in build.Blocks)
                if (RelicIds.IsSeaChest(id)) Assert.True(pos.Y <= WorldConstants.SeaLevel, "versunkene Kisten stehen im Wasser");
        }
    }

    // ---------------- Fossilien ----------------

    private static readonly Lazy<TerrainGenerator.FossilBed[]> Beds = new(() =>
    {
        var gen = Found.Value[0].Gen;
        return [.. from z in Enumerable.Range(-24, 48) from x in Enumerable.Range(-24, 48) let b = gen.FossilBedOf(C / 48 + x, C / 48 + z) where b is not null select b];
    });

    [Test]
    public static void FossilsLieInLayeredRockOfAllKinds()
    {
        var beds = Beds.Value;
        Console.WriteLine($"    {beds.Length} Fundschichten auf {48 * 48} Feldern, {beds.Count(b => b.Outcrop.Count > 0)} mit Felsbuckel");
        Assert.True(beds.Length is > 150 and < 1200, $"{beds.Length} Fundschichten");
        Assert.Equal(3, beds.Select(b => b.Family).Distinct().Count(), "Knochen, Schalen und Abdrücke");
        Assert.True(beds.Any(b => b.Outcrop.Count > 0), "manche verraten sich oben");
        var gen = Found.Value[0].Gen;
        int seen = 0;
        foreach (var bed in beds.Take(40))
        foreach (var (pos, piece) in bed.Pieces)
        {
            Assert.Equal(piece, gen.FossilAt(pos) ?? 0, "das Stück an dieser Stelle");
            var chunk = gen.Generate(pos.Chunk);
            ushort id = chunk.Get(pos.X & 31, pos.Y & 31, pos.Z & 31);
            if (!RelicIds.IsFossil(id)) continue; // dort ist eine Höhle, ein Erz oder ein anderes Gestein
            seen++;
            Assert.Equal(Fossils.FamilyOf(piece), RelicIds.FamilyOf(id), "die Art im Gestein passt zum Stück");
            Assert.Equal(piece, Fossils.PieceAt(gen, pos, RelicIds.FamilyOf(id)), "und wird gefunden");
            Assert.Equal(FossilStage.Buried, RelicIds.StageOf(id), "noch ganz im Stein");
        }
        Assert.True(seen > 60, $"{seen} Fossilien stecken im Gestein");
    }

    [Test]
    public static void IdsOfFossilsGoBothWays()
    {
        for (int h = 0; h < RelicIds.HostCount; h++)
            foreach (var f in Enum.GetValues<FossilFamily>())
            foreach (var st in Enum.GetValues<FossilStage>())
            {
                ushort id = RelicIds.FossilId(h, f, st);
                Assert.True(RelicIds.IsFossil(id) && RelicIds.HostOf(id) == RelicIds.Hosts[h] && RelicIds.FamilyOf(id) == f && RelicIds.StageOf(id) == st, $"Fossil {id}");
                Assert.Equal(RelicIds.Shard, BlockRegistry.Get(id).Drop, "zerschlagen bleibt ein Bruchstück");
            }
        Assert.Equal(RelicIds.Parts, Fossils.Beasts.Sum(b => b.Count), "alle Skelettteile gehören zu einem Tier");
        Assert.True(RelicIds.PartEnd <= RelicIds.End && RelicIds.WallEnd <= RelicIds.Part && RelicIds.FossilEnd <= RelicIds.Wall, "die Bereiche überschneiden sich nicht");
    }

    private static void Give(Rig rig, ushort held, ushort off = 0)
    {
        rig.Hold(held, 1);
        rig.Server.SetOffHandForTest("Anna", off == 0 ? ItemStack.Empty : new ItemStack(off, 1));
        Assert.Eventually(() => rig.Client.OffHand.Id == off, rig.Pump, "Nebenhand");
    }

    [Test]
    public static void ChiselAndBrushFreeAFossil()
    {
        using var rig = new Rig();
        var at = rig.At(2);
        ushort buried = RelicIds.FossilId(0, FossilFamily.Bone, FossilStage.Buried);
        rig.Build((at, buried));
        ushort chisel = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Chisel).Id, hammer = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Hammer).Id;

        Give(rig, RelicIds.Brush);
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Meißel")), rig.Pump, "der Pinsel allein genügt nicht");
        Give(rig, chisel);
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Hammer")), rig.Pump, "ohne Hammer geht es nicht");
        Assert.Equal(buried, rig.Block(at), "noch unberührt");

        Give(rig, chisel, hammer);
        for (int i = 0; i < Fossils.ChiselStrokes; i++) rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == RelicIds.WithStage(buried, FossilStage.Carved), rig.Pump, "halb freigelegt");
        for (int i = 0; i < Fossils.ChiselStrokes + 3; i++) rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == RelicIds.WithStage(buried, FossilStage.Dusty), rig.Pump, "voll Staub, und zu viele Schläge schaden nicht");
        Give(rig, RelicIds.Brush);
        for (int i = 0; i < Fossils.BrushStrokes; i++) rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == RelicIds.WithStage(buried, FossilStage.Clean), rig.Pump, "sauber");
        ushort piece = Fossils.PieceAt(rig.Server.Generator, at, FossilFamily.Bone);
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air && rig.Client.Inventory.CountOf(piece) == 1, rig.Pump, "im Gepäck");
        Assert.Equal(0, rig.Settled(RelicIds.Shard), "kein Bruchstück");
    }

    [Test]
    public static void SkeletonPartsLineUpAndWallPiecesNeedAWall()
    {
        using var rig = new Rig();
        var beast = Fossils.Beasts[0];
        var row = Enumerable.Range(0, beast.Count).Select(i => rig.At(2, 1, i - 1)).ToArray(); // quer vor dem Spieler, der nach Osten blickt
        rig.Build([.. row.Select(p => (p.Offset(0, -1, 0), RelicIds.Plinth)), (rig.At(4), BlockIds.Stone), (rig.At(4, 1), BlockIds.Stone)]);
        ushort first = 0;
        for (int i = 0; i < beast.Count; i++)
        {
            rig.Hold(RelicIds.PartId(beast.First + i), 1);
            rig.Client.RequestPlace(row[i], 3);
            int part = beast.First + i;
            Assert.Eventually(() => RelicIds.IsPart(rig.Block(row[i])) && RelicIds.PartOf(rig.Block(row[i])) == part, rig.Pump, $"Teil {i} steht");
            if (i == 0) first = rig.Block(row[0]);
            Assert.Equal(RelicIds.FacingOf(first), RelicIds.FacingOf(rig.Block(row[i])), $"Teil {i} schließt an");
        }
        bool along = Fossils.Step(beast, RelicIds.FacingOf(first)) == (0, 1);
        if (along) Assert.Equal("Skelett vollständig", Fossils.Info(rig.Client.World.GetBlock, row[1], rig.Block(row[1])), "am Stück");
        // Sockel weg: Das Teil darauf fällt als Gegenstand
        rig.Server.SetBlocks([(row[0].Offset(0, -1, 0), BlockIds.Air)]);
        rig.Pump();

        rig.Hold(RelicIds.WallOf(0), 2);
        rig.Client.RequestPlace(rig.At(3, 1), 1);
        Assert.Eventually(() => RelicIds.IsWall(rig.Block(rig.At(3, 1))), rig.Pump, "an der Wand");
        var open = rig.At(1, 0, 2);
        rig.Build((open.Offset(0, -1, 0), BlockIds.Stone), (open, BlockIds.Air), (open.Offset(1, 0, 0), BlockIds.Air), (open.Offset(-1, 0, 0), BlockIds.Air), (open.Offset(0, 0, 1), BlockIds.Air), (open.Offset(0, 0, -1), BlockIds.Air));
        rig.Client.RequestPlace(open, 3); // am Boden, ohne Wand daneben
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Wand")), rig.Pump, "frei im Raum hält es nicht");
    }

    [Test]
    public static void SkeletonsFaceTheViewerAndReportWhatIsMissing()
    {
        foreach (var beast in Fossils.Beasts)
            for (int look = 0; look < 4; look++)
                foreach (bool backwards in new[] { false, true })
                {
                    var world = new Dictionary<BlockPos, ushort>();
                    ushort At(BlockPos p) => world.GetValueOrDefault(p);
                    int seed = backwards ? beast.Count - 1 : 0, facing = Fossils.FacingFor(At, new BlockPos(0, 0, 0), beast.First + seed, look);
                    var (x, z) = Fossils.Step(beast, facing);
                    var order = Enumerable.Range(0, beast.Count);
                    foreach (int i in backwards ? order.Reverse() : order)
                    {
                        var p = new BlockPos(x * (i - seed), 0, z * (i - seed));
                        int f = Fossils.FacingFor(At, p, beast.First + i, look);
                        Assert.Equal(facing, f, $"{beast.Name}, Teil {i}: schließt an");
                        world[p] = RelicIds.PartId(beast.First + i, f);
                        int have = System.Numerics.BitOperations.PopCount((uint)Fossils.Assembled(At, p, world[p]));
                        Assert.Equal(world.Count, have, $"{beast.Name}: {world.Count} Teile beisammen");
                    }
                    Assert.Equal("Skelett vollständig", Fossils.Info(At, new BlockPos(0, 0, 0), world[new BlockPos(0, 0, 0)]), beast.Name);
                }
    }

    [Test]
    public static void SunkenChestsGiveTheirLootOnce()
    {
        using var rig = new Rig();
        var at = rig.At(2);
        rig.Build((at, RelicIds.SeaChest));
        Assert.True(BlockRegistry.IsLiquid(RelicIds.SeaChest), "sie steht im Wasser");
        var loot = Loot.Fill(Epoch.Stone, Hashing.Unit(rig.Server.Generator.Seed + 44200, at.X, at.Y, at.Z) < 0.35, rig.Server.Generator.Seed, at).Where(s => !s.IsEmpty).ToList();
        rig.Hold(BlockIds.Dirt, 1);
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == RelicIds.SeaChestOpen, rig.Pump, "offen");
        foreach (var stack in loot.Where(l => l.Id != BlockIds.Dirt).GroupBy(l => l.Id)) Assert.Equal(stack.Sum(l => l.Count), rig.Settled(stack.Key), $"Beute: {ItemRegistry.Get(stack.Key).Name}");
        rig.Client.UseBlock(at);
        foreach (var stack in loot.Where(l => l.Id != BlockIds.Dirt).GroupBy(l => l.Id).Take(1)) Assert.Equal(stack.Sum(l => l.Count), rig.Settled(stack.Key), "kein zweites Mal");
    }

    // ---------------- Formen ----------------

    /// <summary>Um den nassen Rumpf geht das Wasser ohne Haut weiter: Sonst steht um jedes Wrack eine Wand aus Wasserflächen. Ein trockener Hohlraum behält seine Wasserwand.</summary>
    [Test]
    public static void TheSeaRunsThroughAWetHullWithoutWalls()
    {
        int Inside(bool wet, int x0) // Ecken der Wasserflächen rund um den Block
        {
            var world = new ChunkSet();
            for (int cx = 0; cx < 2; cx++)
            {
                var chunk = new Chunk(new ChunkPos(cx, 2, 0), BlockIds.Water);
                world.Add(chunk);
            }
            byte[] half = Chiseled.Full();
            for (int y = 0; y < 16; y++) for (int z = 0; z < 16; z++) for (int x = 0; x < 9; x++) half[(y * 256 + z * 16 + x) >> 3] &= (byte)~(1 << ((y * 256 + z * 16 + x) & 7));
            for (int dy = 0; dy < 2; dy++)
            {
                var chunk = world.GetChunk(new ChunkPos(x0 >> 5, 2, 0))!;
                chunk.Set(x0 & 31, 10 + dy, 10, Chiseled.First);
                chunk.SetShape(x0 & 31, 10 + dy, 10, half);
                if (wet) chunk.SetWater(x0 & 31, 10 + dy, 10, 0);
            }
            int count = 0;
            for (int cx = 0; cx < 2; cx++)
            {
                var at = ChunkMesher.Build(world, new ChunkPos(cx, 2, 0)).Liquid.Positions;
                for (int i = 0; i < at.Count; i += 3)
                    if (at[i] + cx * S is var x && x > x0 - 2 && x < x0 + 3 && at[i + 1] is > 8 and < 14 && at[i + 2] is > 8 and < 13) count++;
            }
            return count;
        }
        foreach (int x in new[] { 10, 31, 32 }) // mitten im Chunk und an der Naht
        {
            Assert.Equal(0, Inside(true, x), $"Wasserflächen am nassen Rumpf bei {x}");
            Assert.True(Inside(false, x) > 0, "am trockenen Hohlraum endet das Wasser");
        }
    }

    [Test]
    public static void ModelsExistForEveryStateAndTurn()
    {
        for (ushort id = RelicIds.First; id < RelicIds.PartEnd; id++)
        {
            if (!BlockRegistry.Exists(id) || BlockRegistry.Get(id).Render != RenderKind.Model) continue;
            var boxes = Models.Block(id);
            Assert.True(boxes is { Count: > 2 }, $"{BlockRegistry.Get(id).Key}: {boxes?.Count} Teile");
        }
        for (int part = 0; part < RelicIds.Parts; part++)
            Assert.True(Models.Block(RelicIds.PartId(part))!.Count is > 8 and < 140, $"{Fossils.NameOf(part)}: {Models.Block(RelicIds.PartId(part))!.Count} Teile");
    }
}
