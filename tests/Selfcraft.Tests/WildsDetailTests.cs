using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kleine Formen der Wildnis: Findlinge, Geröll, liegende Stämme, Stümpfe, Strandgut, Maulwurfshügel.</summary>
public static class WildsDetailTests
{
    private const int S = WorldConstants.ChunkSize, C = WorldConstants.WorldCenter;

    /// <summary>So weit darf eine Form von ihrem Ursprung reichen; so viel Rand kennt jeder Chunk um sich herum.</summary>
    private const int Reach = Trees.MaxReach;

    private static TerrainGenerator Gen(long seed = 4711, double temperature = 10) => new(seed) { MeanTemperature = (_, _) => temperature, StoneBeds = false }; // über Linsen aus Schieferton sind Findlinge aus diesem

    /// <summary>Fertige Chunks eines Ausschnitts, erst beim Hineinschauen erzeugt.</summary>
    private sealed class Land(TerrainGenerator gen)
    {
        private readonly Dictionary<ChunkPos, Chunk> _chunks = new();

        public ushort this[int x, int y, int z]
        {
            get
            {
                var pos = new BlockPos(x, y, z).Chunk;
                if (!_chunks.TryGetValue(pos, out var chunk)) _chunks[pos] = chunk = gen.Generate(pos);
                return chunk.Get(x - pos.X * S, y - pos.Y * S, z - pos.Z * S);
            }
        }
    }

    private static DetailForm[] Forms(TerrainGenerator gen, int half) => gen.DetailsIn(C - half, C - half, C + half - 1, C + half - 1).ToArray();

    [Test]
    public static void SameBlocksInAnyOrder()
    {
        var a = Gen();
        var b = Gen();
        var places = new List<ChunkPos>();
        for (int x = -5; x < 5; x++)
        for (int z = -5; z < 5; z++)
        for (int y = 3; y < 5; y++) places.Add(new ChunkPos(C / S + x, y, C / S + z));
        var first = places.ToDictionary(p => p, p => a.Generate(p).Serialize());
        places.Reverse();
        var second = new System.Collections.Concurrent.ConcurrentDictionary<ChunkPos, byte[]>();
        Parallel.ForEach(places, p => second[p] = b.Generate(p).Serialize());
        foreach (var p in places) Assert.True(first[p].AsSpan().SequenceEqual(second[p]), $"Chunk {p} ist in anderer Reihenfolge und auf mehreren Kernen gleich");
        Assert.True(places.Any(p => Holds(a.Generate(p), BlockIds.IsErratic)), "im Ausschnitt liegt ein Findling");

        static bool Holds(Chunk chunk, Func<ushort, bool> what)
        {
            for (int i = 0; i < S * S * S; i++)
                if (what(chunk.Get(i % S, i / S / S, i / S % S))) return true;
            return false;
        }
    }

    /// <summary>Jede Form steht in der fertigen Welt vollständig da, auch über Chunk-Grenzen; nur ein Ast oder Stamm darf ihr im Weg sein.</summary>
    [Test]
    public static void FormsAreWholeAcrossChunks()
    {
        var gen = Gen();
        var land = new Land(gen);
        int across = 0, missing = 0, all = 0;
        foreach (var form in Forms(gen, 200))
        {
            if (form.Blocks.Select(b => new BlockPos(b.X, b.Y, b.Z).Chunk).Distinct().Count() > 1) across++;
            foreach (var b in form.Blocks)
            {
                all++;
                ushort there = land[b.X, b.Y, b.Z];
                if (there == b.Id) continue;
                missing++;
                Assert.True(b.Y > gen.SurfaceHeight(b.X, b.Z) && BlockRegistry.Get(there).Material == BlockMaterial.Wood,
                    $"{form.Kind} bei ({b.X}, {b.Y}, {b.Z}): erwartet {BlockRegistry.Get(b.Id).Name}, da ist {BlockRegistry.Get(there).Name}");
            }
        }
        Assert.True(across > 10, $"nur {across} Formen über Chunk-Grenzen, der Test sagt nichts aus");
        Assert.True(missing * 100 < all, $"{missing} von {all} Blöcken verdeckt");
    }

    [Test]
    public static void FormsKeepAwayFromTreesWaterRuinsAndStart()
    {
        foreach (long seed in new[] { 4711L, 1200474843721639755L })
        {
            var gen = Gen(seed);
            var start = gen.FindSpawn(C, C);
            var used = new HashSet<(int, int)>();
            int shore = 0;
            // rund um die Mitte gibt es nur Flüsse, die Küste liegt weiter draußen
            foreach (var form in Forms(gen, 500).Concat(gen.DetailsIn(C - 960, C - 1100, C - 530, C - 530)))
            {
                int cx = form.X / TerrainGenerator.DetailCellSize, cz = form.Z / TerrainGenerator.DetailCellSize;
                foreach (var (x, z) in form.Blocks.Select(b => (b.X, b.Z)).Distinct())
                {
                    string where = $"{form.Kind} bei ({x}, {z}), Startzahl {seed}";
                    Assert.True(System.Math.Abs(x - form.X) <= Reach && System.Math.Abs(z - form.Z) <= Reach, $"{where}: reicht zu weit von ({form.X}, {form.Z})");
                    Assert.True(x / TerrainGenerator.DetailCellSize == cx && z / TerrainGenerator.DetailCellSize == cz, $"{where}: ragt aus seinem Feld");
                    Assert.True(used.Add((x, z)), $"{where}: überschneidet eine andere Form");
                    var g = gen.GroundAt(x, z);
                    if (g.Flooded) shore++;
                    Assert.True(g.Water - g.Height <= (form.Kind == DetailKind.Boulder ? TerrainGenerator.BoulderShore : 0), $"{where}: im Wasser");
                    Assert.True(!gen.HasTree(x, z, g.Height), $"{where}: auf einem Baum");
                    Assert.True(!gen.IsCaveMouth(x, z), $"{where}: auf einem Höhleneingang");
                    Assert.True(gen.Structures.PlanAt(x, z) is null, $"{where}: auf einem Bauwerk");
                    Assert.True(System.Math.Max(System.Math.Abs(x - start.X), System.Math.Abs(z - start.Z)) >= TerrainGenerator.StartClear * 0.7, $"{where}: am Startpunkt");
                }
            }
            Assert.True(used.Count > 1500 && shore > 0, $"Startzahl {seed}: nur {used.Count} Säulen, davon {shore} im flachen Wasser");
        }
    }

    /// <summary>
    /// Nichts schwebt: ein Findling ist in jeder Säule bis zum Boden voll, ein Stamm ruht auf wenigstens zwei Säulen und ist nirgends höher als
    /// zwei Blöcke über dem Boden, alles andere steht auf festem Grund. Das gilt für die fertige Welt, also auch über Höhlen.
    /// </summary>
    [Test]
    public static void NothingFloats()
    {
        var gen = Gen();
        var land = new Land(gen);
        foreach (var form in Forms(gen, 200))
        {
            var logs = form.Blocks.Where(b => BlockIds.IsFallenLog(b.Id) || b.Id is BlockIds.DriftLog or BlockIds.DriftLog + 1).ToArray();
            if (logs.Length > 0)
            {
                int resting = logs.Count(b => BlockRegistry.IsSolid(land[b.X, b.Y - 1, b.Z]));
                Assert.True(resting >= 2, $"Stamm bei ({form.X}, {form.Z}) ruht nur auf {resting} Säulen");
                foreach (var b in logs) Assert.True(b.Y - gen.SurfaceHeight(b.X, b.Z) <= 3, $"Stamm bei ({b.X}, {b.Y}, {b.Z}) hängt hoch über dem Boden");
            }
            foreach (var column in form.Blocks.Except(logs).Where(b => b.Id != BlockIds.Air).GroupBy(b => (b.X, b.Z)))
            {
                // im Boden darf unter der Rundung Erde stehen bleiben, darüber ist jede Säule voll
                int ground = gen.SurfaceHeight(column.Key.X, column.Key.Z), high = column.Max(b => b.Y), low = System.Math.Min(ground + 1, column.Min(b => b.Y));
                Assert.Equal(high - ground, column.Count(b => b.Y > ground), $"{form.Kind} bei {column.Key}: Blöcke über dem Boden");
                Assert.True(BlockRegistry.IsSolid(land[column.Key.X, low - 1, column.Key.Z]), $"{form.Kind} bei {column.Key}: hängt in der Luft");
            }
        }
        for (int x = C - 160; x < C + 160; x++)
        for (int z = C - 160; z < C + 160; z++)
        {
            int y = gen.SurfaceHeight(x, z) + 1;
            ushort id = land[x, y, z];
            if (id < BlockIds.DetailFrom || id >= BlockIds.DetailFrom + BlockIds.DetailCount || BlockIds.IsFallenLog(id) || id is BlockIds.DriftLog or BlockIds.DriftLog + 1) continue;
            Assert.True(BlockRegistry.IsSolid(land[x, y - 1, z]), $"{BlockRegistry.Get(id).Name} bei ({x}, {y}, {z}) steht auf nichts");
        }
    }

    /// <summary>
    /// <see cref="TerrainGenerator.TopAt"/> rechnet den obersten Block einer Säule ein zweites Mal aus. Wer die Bodenwahl in der Erzeugung
    /// ändert, muss sie dort nachziehen; dieser Test merkt es.
    /// </summary>
    [Test]
    public static void TopMatchesFinishedGround()
    {
        foreach (var (seed, temperature, cx, cz) in new[] { (4711L, 10.0, C, C), (4711L, 33.0, C, C), (4711L, -8.0, C, C), (4711L, 10.0, C - 600, C + 370), (1200474843721639755L, 22.0, C - 300, C + 250) })
        {
            var gen = Gen(seed, temperature);
            var land = new Land(gen);
            var covered = gen.DetailsIn(cx - 80, cz - 80, cx + 80, cz + 80).SelectMany(f => f.Blocks).Select(b => (b.X, b.Z)).ToHashSet();
            for (int x = cx - 80; x < cx + 80; x++)
            for (int z = cz - 80; z < cz + 80; z++)
            {
                int h = gen.FinishedGroundAt(x, z).Height; // an einem Ausweg aus einer Grube liegt derselbe Boden versetzt
                ushort real = land[x, h, z], expected = gen.TopAt(x, z);
                if (Soil.IsGrass(expected) && gen.ForestFloorAt(x, z, gen.SurfaceHeight(x, z)) is var floor && floor == real && floor != BlockIds.Air) continue; // Laub und Nadeln kommen spät, TopAt nennt das Gras darunter
                if (MoreSands.IsSand(real)) real = BlockIds.Sand; // TopAt rechnet mit gewöhnlichem Sand, die Sorte kommt zuletzt
                // Ton, Torf, Kies unter Wänden, offenes Steinsalz in der Wüste, Höhlen, Erz im Fels, Bauwerke und Holz (ein Baum am Hang ragt in den Boden) kommen erst danach
                if (real == expected || MoreSands.IsGravel(real) || real is BlockIds.Clay or BlockIds.RedClay or BlockIds.Peat or BlockIds.SparsePeat or MoreEarth.MuddyGravel or MoreEarth.FireClay or Larder.RockSalt or BlockIds.Air || covered.Contains((x, z))) continue;
                if (BlockRegistry.Get(real).Material is BlockMaterial.Wood or BlockMaterial.Leaves) continue;
                if (BlockRegistry.IsLiquid(real) && gen.RivuletNear(x, z).Any(p => System.Math.Abs(p.X - x) + System.Math.Abs(p.Z - z) <= 1)) continue; // ein Rinnsal tritt aus dem Hang
                if (gen.FossilBedOf((int)System.Math.Floor(x / (double)TerrainGenerator.FossilCell), (int)System.Math.Floor(z / (double)TerrainGenerator.FossilCell))?.Outcrop.Any(o => o.Pos.X == x && o.Pos.Z == z) == true) continue; // Felsbuckel über einer Fundschicht
                if (gen.IsCaveMouth(x, z) || BlockRegistry.IsRock(real) && gen.EntrancesNear(x, z, 24).Count > 0) continue; // Höhleneingang und sein Felssaum
                if (BlockRegistry.IsRock(expected) && BlockRegistry.Get(real).Material == BlockMaterial.Stone || gen.Structures.PlansNear(x, z, 3).Count > 0) continue;
                Assert.True(false, $"Boden bei ({x}, {h}, {z}), {temperature} °C: erwartet {BlockRegistry.Get(expected).Name}, da ist {BlockRegistry.Get(real).Name}");
            }
        }
    }

    /// <summary>Moos nur auf feuchtem Gras: in großer Hitze und Kälte, auf Sand und in der Steppe bleiben Findlinge und Stämme kahl.</summary>
    [Test]
    public static void MossOnlyWhereItGrows()
    {
        static bool Mossy(ushort id) => BlockIds.IsMossyErratic(id) || BlockIds.IsFallenLog(id) && (id - BlockIds.FallenLog0) % 4 >= 2;

        foreach (double temperature in new[] { 34.0, -9.0 })
            foreach (var form in Forms(Gen(4711, temperature), 400))
                Assert.True(!form.Blocks.Any(b => Mossy(b.Id)), $"Moos bei {temperature} °C an ({form.X}, {form.Z})");
        var gen = Gen();
        int mossy = 0, bare = 0;
        foreach (var form in Forms(gen, 500).Where(f => f.Kind is DetailKind.Boulder or DetailKind.FallenLog))
        {
            if (!form.Blocks.Any(b => Mossy(b.Id))) bare++;
            else
            {
                mossy++;
                Assert.True(Soil.IsGrass(gen.TopAt(form.X, form.Z)) && !gen.IsSteppe(form.X, form.Z), $"Moos bei ({form.X}, {form.Z}) ohne Gras darunter");
            }
        }
        Assert.True(mossy > 40 && bare > 40, $"{mossy} bemooste und {bare} kahle Formen");
    }

    /// <summary>Holz liegt nur, wo Wald ist, und stammt von der Baumart der Stelle; Strandgut liegt nur auf Sand.</summary>
    [Test]
    public static void FormsFitTheirSurroundings()
    {
        foreach (double temperature in new[] { 10.0, 27.0, -4.0 })
        {
            var gen = Gen(4711, temperature);
            foreach (var form in Forms(gen, 400))
            {
                ushort top = gen.TopAt(form.X, form.Z);
                if (form.Kind == DetailKind.FallenLog)
                {
                    ushort log = form.Blocks.First(b => BlockIds.IsFallenLog(b.Id)).Id;
                    Assert.Equal(WildWood.Of(gen.TreeKindAt(form.X, form.Z)), (log - BlockIds.FallenLog0) / 4, $"Holzart bei ({form.X}, {form.Z}), {temperature} °C");
                    Assert.True(gen.Forest01(form.X, form.Z) >= 0.5 + TerrainGenerator.WoodForest - 1e-6 && Soil.IsGrass(top), $"Stamm bei ({form.X}, {form.Z}) nicht im Wald");
                }
                if (form.Kind == DetailKind.DriftLog) Assert.Equal(BlockIds.Sand, top, $"Boden unter dem Treibholz bei ({form.X}, {form.Z})");
                if (form.Kind == DetailKind.Molehills)
                    Assert.True(Soil.IsGrass(top) && gen.Forest01(form.X, form.Z) < 0.5 && temperature == 10.0, $"Maulwurfshügel bei ({form.X}, {form.Z}), {temperature} °C");
            }
        }
    }

    /// <summary>
    /// Merkpunkte ja, Hindernislauf nein: ein auffälliger Findling (ab zwei Blöcken Höhe über dem Boden) im Mittel alle 60 bis 100 Blöcke, im
    /// Wald ein liegender Stamm alle 40 bis 60, und auf 100 Säulen Wald oder Wiese kommt höchstens eine mit einem Hindernis.
    /// </summary>
    [Test]
    public static void DensityStaysModerate()
    {
        foreach (long seed in new[] { 4711L, 1200474843721639755L })
        {
            var gen = Gen(seed);
            var forms = Forms(gen, 512);
            double land = 0, forest = 0;
            for (int x = C - 512; x < C + 512; x += 8)
            for (int z = C - 512; z < C + 512; z += 8)
            {
                if (gen.GroundAt(x, z).Flooded) continue;
                land += 64;
                if (gen.Forest01(x, z) > 0.5 + TerrainGenerator.WoodForest) forest += 64;
            }
            int big = forms.Count(f => f.Kind == DetailKind.Boulder && f.Blocks.Max(b => b.Y - gen.SurfaceHeight(b.X, b.Z)) >= 2);
            int logs = forms.Count(f => f.Kind == DetailKind.FallenLog);
            double boulderEvery = System.Math.Sqrt(land / big), logEvery = System.Math.Sqrt(forest / logs);
            Console.WriteLine($"    Startzahl {seed}: Findling alle {boulderEvery:0} Blöcke ({big}), Stamm im Wald alle {logEvery:0} ({logs})");
            Assert.True(boulderEvery is > 55 and < 105, $"Startzahl {seed}: ein Findling alle {boulderEvery:0} Blöcke");
            Assert.True(logEvery is > 38 and < 62, $"Startzahl {seed}: ein Stamm alle {logEvery:0} Blöcke Wald");
            int blocked = forms.SelectMany(f => f.Blocks).Where(b => BlockRegistry.IsSolid(b.Id) && b.Y > gen.SurfaceHeight(b.X, b.Z)).Select(b => (b.X, b.Z)).Distinct().Count();
            Assert.True(blocked < land * 0.01, $"Startzahl {seed}: {blocked} von {land:0} Säulen versperrt");
        }
    }

    /// <summary>Die nächste Stelle mitten im Gebirge, um die herum das Land am stärksten steigt und fällt.</summary>
    private static (int X, int Z) SteepMountains(TerrainGenerator gen)
    {
        var (best, at) = (0, (C, C));
        for (int j = -1800; j <= 1800; j += 120)
        for (int i = -1800; i <= 1800; i += 120)
        {
            if (gen.MountainAt(C + i, C + j) < 0.9) continue;
            int walls = 0;
            for (int dz = -60; dz < 60; dz += 6)
            for (int dx = -60; dx < 60; dx += 6)
                if (gen.SurfaceHeight(C + i + dx + 2, C + j + dz) - gen.SurfaceHeight(C + i + dx, C + j + dz) is var step && System.Math.Abs(step) >= TerrainGenerator.ScreeWall) walls++;
            if (walls > best) (best, at) = (walls, (C + i, C + j));
        }
        return at;
    }

    /// <summary>Geröll liegt nur am Fuß von Wänden, dort aber wirklich.</summary>
    [Test]
    public static void ScreeLiesUnderWalls()
    {
        var gen = Gen();
        var land = new Land(gen);
        var (cx, cz) = SteepMountains(gen);
        int found = 0;
        var forms = gen.DetailsIn(cx - 60, cz - 60, cx + 60, cz + 60).SelectMany(f => f.Blocks).Select(b => (b.X, b.Y, b.Z)).ToHashSet();
        for (int x = cx - 60; x < cx + 60; x++)
        for (int z = cz - 60; z < cz + 60; z++)
        {
            int h = gen.SurfaceHeight(x, z);
            if (!BlockIds.IsRubble(land[x, h + 1, z]) || forms.Contains((x, h + 1, z))) continue;
            found++;
            int above = 0;
            for (int dx = -TerrainGenerator.ScreeReach; dx <= TerrainGenerator.ScreeReach; dx++)
            for (int dz = -TerrainGenerator.ScreeReach; dz <= TerrainGenerator.ScreeReach; dz++) above = System.Math.Max(above, gen.SurfaceHeight(x + dx, z + dz) - h);
            Assert.True(above >= TerrainGenerator.ScreeWall - 1, $"Geröll bei ({x}, {h + 1}, {z}) liegt an keiner Wand");
        }
        Assert.True(found > 60, $"nur {found} Häufchen Geröll im Gebirge");
    }

    /// <summary>Alles gibt etwas Vorhandenes und Passendes: Findlinge ihr Gestein, Stämme das Holz ihrer Art, Stümpfe weniger als ein Stamm.</summary>
    [Test]
    public static void DropsAreExistingItems()
    {
        var pick = ItemRegistry.All.First(i => i.Tool is { Kind: ToolKind.Pickaxe } t && t.Tier >= BlockRegistry.Get(BlockIds.Granite).MinTier).Tool;
        var axe = ItemRegistry.All.First(i => i.Tool is { Kind: ToolKind.Axe }).Tool;
        for (int k = 0; k < BlockIds.DetailCount; k++)
        {
            ushort id = (ushort)(BlockIds.DetailFrom + k);
            var def = BlockRegistry.Get(id);
            var rng = new Random(k);
            var got = new Dictionary<ushort, int>();
            for (int n = 0; n < 200; n++)
                foreach (var stack in BlockDrops.Roll(id, def.Material == BlockMaterial.Stone ? pick : axe, rng))
                    got[stack.Id] = got.GetValueOrDefault(stack.Id) + stack.Count;
            Assert.True(got.Count > 0, $"{def.Name} gibt nichts");
            foreach (ushort item in got.Keys)
            {
                // Muscheln hebt man wie in Vintage Story als Muscheln auf (in der Mühle wird Kalk daraus)
                Assert.True(item == BlockIds.Shells || item < BlockIds.DetailFrom || item >= BlockIds.DetailFrom + BlockIds.DetailCount, $"{def.Name} gibt sich selbst");
                Assert.True(ItemRegistry.All.Any(i => i.Id == item), $"{def.Name}: Gegenstand {item} gibt es nicht");
            }
            if (BlockIds.IsErratic(id)) Assert.Equal(200, got.GetValueOrDefault(BlockRegistry.StainedRocks[BlockIds.RockIn(id)]), $"{def.Name}: Gestein");
            if (BlockIds.IsFallenLog(id)) Assert.Equal(200, got.GetValueOrDefault(WildWood.Look((id - BlockIds.FallenLog0) / 4).Drop), $"{def.Name}: Holz");
            if (BlockIds.IsStump(id)) Assert.True(got.GetValueOrDefault(ItemIds.Firewood) <= 400, $"{def.Name}: mehr als halb so viel Feuerholz wie ein Stamm");
        }
        Assert.True(BlockDrops.Roll(BlockIds.ErraticOf(BlockIds.Granite, false), null, new Random(1)).Count == 0, "ein Findling gibt der bloßen Hand nichts");
    }

    /// <summary>Jede Abwandlung jedes Modells: keine flimmernden Flächen, Kacheln gibt es, und nichts ragt weit aus dem Block.</summary>
    [Test]
    public static void ModelVariantsAreSound()
    {
        for (int k = 0; k < BlockIds.DetailCount; k++)
        {
            ushort id = (ushort)(BlockIds.DetailFrom + k);
            if (BlockIds.IsErratic(id))
            {
                Assert.True(Models.Wild(id, 0) is null && BlockRegistry.IsOpaque(id), $"{BlockRegistry.Get(id).Name}: voller Würfel ohne Modell");
                continue;
            }
            for (int variant = 0; variant < Models.WildVariants(id); variant++)
            {
                string what = $"{BlockRegistry.Get(id).Name}, Abwandlung {variant}";
                var boxes = Models.Wild(id, variant);
                Assert.True(boxes is { Count: > 0 }, $"{what}: kein Modell");
                var m = new MeshData();
                Models.Emit(m, boxes!, -0.5f, -0.5f, -0.5f, 1, 0, 4);
                var hits = FlickerTests.Pairs(m, Enumerable.Range(0, m.VertexCount / 4).Select(q => $"#{q / 6}").ToList()).ToList();
                Assert.True(hits.Count == 0, $"{what}: {hits.Count} flimmernde Paare, zuerst {hits.FirstOrDefault()}");
                foreach (float layer in m.Layers) Assert.True(layer >= 0 && layer < BlockRegistry.TileCount, $"{what}: Kachel {layer}");
                for (int v = 0; v < m.Positions.Count; v++) Assert.True(m.Positions[v] is > -1.3f and < 1.3f, $"{what}: ragt bis {m.Positions[v]:0.00}");
            }
        }
    }

    /// <summary>
    /// Findlinge sind eckig: alle Ecken liegen auf dem Blockgitter, jede offene Seite ist genau ein Quadrat, auch an der Chunk-Grenze. Sie sehen
    /// aus wie verwitterter Fels ihres Gesteins, und Moos tragen nur die bemoosten.
    /// </summary>
    [Test]
    public static void BouldersAreBlocks()
    {
        foreach (bool mossy in new[] { false, true })
            for (int rock = 0; rock < BlockRegistry.StainedRocks.Length; rock++)
            {
                var (map, stone) = Lump(BlockIds.ErraticOf(BlockRegistry.StainedRocks[rock], mossy));
                int open = stone.Sum(p => Sides.Count(d => !stone.Contains(p.Offset(d.X, d.Y, d.Z)))), quads = 0, moss = 0;
                foreach (int cx in new[] { 0, 1 })
                {
                    var m = ChunkMesher.Build(map, new ChunkPos(cx, 3, 0)).Opaque;
                    foreach (float at in m.Positions) Assert.True(at == MathF.Round(at), $"Ecke bei {at} neben dem Blockgitter");
                    quads += m.VertexCount / 4;
                    // an den Seiten läuft das Bild nur längs oder kopfüber: Schichten bleiben waagerecht
                    for (int v = 0; v < m.VertexCount; v += 4)
                        for (int k = 1; m.Normals[v * 3 + 1] == 0 && k < 4; k++)
                            if (m.Positions[(v + k) * 3 + 1] == m.Positions[v * 3 + 1])
                                Assert.True(m.Uvs[(v + k) * 2 + 1] == m.Uvs[v * 2 + 1], $"Gestein {rock}: Schichten stehen senkrecht");
                    foreach (float layer in m.Layers)
                    {
                        if (rock >= Rocks.Count) // Gesteine der Erze, Schieferton, Schlackegestein: je Gestein drei Bilder hintereinander
                        {
                            int seen = (int)layer, own = rock - Rocks.Count;
                            bool Among(int start) => seen >= start && seen < start + MoreRocks.Looks;
                            bool green = Among(MoreRocks.MossTile(own, true)) || Among(MoreRocks.MossTile(own, false));
                            Assert.True(green || Among(MoreRocks.WeatheredTile(own, 0)), $"Gestein {rock}: Kachel {seen}");
                            if (green) moss++;
                            continue;
                        }
                        int tile = (int)layer, n = rock < Rocks.Grouped ? 6 : Selfcraft.Core.Content.StoneRocks.Count, // Travertin und Tuff: eigene Kacheln
                            first = rock < Rocks.Old ? BlockRegistry.TileMossSide0 : rock < Rocks.Grouped ? BlockRegistry.TileRockMoss0 : Selfcraft.Core.Content.StoneRocks.Tile(Selfcraft.Core.Content.StoneRocks.TileMoss0), off = tile - first;
                        Assert.True(off >= 0 && off < 3 * n * BlockRegistry.MossVariants && off % n == rock % n, $"Gestein {rock}: Kachel {tile}");
                        if (off < 2 * n * BlockRegistry.MossVariants) moss++;
                    }
                }
                Assert.Equal(open, quads, $"Gestein {rock}: Flächen");
                Assert.True(mossy ? moss > 0 : moss == 0, $"Gestein {rock}, {(mossy ? "bemoost" : "kahl")}: {moss} Ecken mit Moos");
            }
    }

    /// <summary>Auf Findlingen bleibt Schnee liegen, und unter ihm verschwindet das Moos wie an Felswänden.</summary>
    [Test]
    public static void SnowCoversMossyBoulders()
    {
        ushort id = BlockIds.ErraticOf(BlockIds.Limestone, mossy: true);
        Assert.True(Selfcraft.Core.Time.Weather.HoldsSnow(id), "Schnee bleibt auf dem Findling liegen");
        foreach (bool snow in new[] { false, true })
        {
            var map = new ChunkMap();
            for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz)));
            for (int x = 2; x < 30; x += 3)
            for (int z = 2; z < 30; z += 3)
            {
                map.SetBlock(new BlockPos(x, 104, z), id);
                if (snow) map.SetBlock(new BlockPos(x, 105, z), BlockIds.SnowLayer);
            }
            int moss = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque.Layers.Count(l => (int)l >= BlockRegistry.TileMossSide0 && (int)l < BlockRegistry.TileWeathered0);
            Assert.True(snow ? moss == 0 : moss > 0, $"{(snow ? "mit" : "ohne")} Schnee: {moss} Ecken mit Moos");
        }
    }

    private static readonly (int X, int Y, int Z)[] Sides = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    /// <summary>Ein unregelmäßiger Klumpen aus einem Block in der Luft, quer über eine Chunk-Grenze.</summary>
    private static (ChunkMap Map, HashSet<BlockPos> Blocks) Lump(ushort id)
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 2; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz)));
        var rng = new Random(5);
        var blocks = new HashSet<BlockPos>();
        for (int x = 28; x < 36; x++)
        for (int y = 104; y < 110; y++)
        for (int z = 10; z < 18; z++)
        {
            double dx = (x - 31.5) / 3.6, dy = (y - 106.5) / 2.9, dz = (z - 13.5) / 3.6;
            if (dx * dx + dy * dy + dz * dz > 0.75 + 0.4 * rng.NextDouble()) continue;
            blocks.Add(new BlockPos(x, y, z));
            map.SetBlock(new BlockPos(x, y, z), id);
        }
        return (map, blocks);
    }

    /// <summary>
    /// Die Erde eines Wurzelballens ist ein geschlossener Körper: an jeder Kante treffen sich gleich viele Dreiecke von beiden Seiten, auch wo er über die
    /// Chunk-Grenze reicht. Alle Dreiecke zeigen nach außen, sonst sähe man hinein.
    /// </summary>
    [Test]
    public static void RoundedSoilHasNoHoles()
    {
        var (map, soil) = Lump(BlockIds.RootPlate);
        var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
        double volume = 0;
        foreach (int cx in new[] { 0, 1 })
        {
            var m = ChunkMesher.Build(map, new ChunkPos(cx, 3, 0)).Opaque;
            int earth = BlockRegistry.TileDetail0 + BlockRegistry.DetailRoots;
            (float X, float Y, float Z) At(int i) => (m.Positions[3 * i] + cx * S, m.Positions[3 * i + 1], m.Positions[3 * i + 2]);
            static (int, int, int) Key((float X, float Y, float Z) p) => ((int)MathF.Round(p.X * 500), (int)MathF.Round(p.Y * 500), (int)MathF.Round(p.Z * 500));
            for (int t = 0; t < m.Indices.Count; t += 3)
            {
                if ((int)m.Layers[m.Indices[t]] != earth) continue; // die Wurzeln sind eigene Modelle
                var (a, b, c) = (At(m.Indices[t]), At(m.Indices[t + 1]), At(m.Indices[t + 2]));
                foreach (var (from, to) in new[] { (a, b), (b, c), (c, a) })
                {
                    var (i, j) = (Key(from), Key(to));
                    bool swap = i.CompareTo(j) > 0;
                    var key = swap ? (j, i) : (i, j);
                    edges[key] = edges.GetValueOrDefault(key) + (swap ? -1 : 1);
                }
                volume += (a.X * (double)(b.Y * c.Z - b.Z * c.Y) - a.Y * (double)(b.X * c.Z - b.Z * c.X) + a.Z * (double)(b.X * c.Y - b.Y * c.X)) / 6;
            }
        }
        int open = edges.Count(e => e.Value != 0);
        Assert.True(open == 0, $"{open} von {edges.Count} Kanten offen");
        // vorne liegen die Ecken eines Dreiecks im Uhrzeigersinn, darum ist der umschlossene Raum hier negativ
        Assert.True(-volume > soil.Count * 0.6 && -volume < soil.Count * 1.1, $"Rauminhalt {-volume:0.0} bei {soil.Count} Blöcken");
    }
}
