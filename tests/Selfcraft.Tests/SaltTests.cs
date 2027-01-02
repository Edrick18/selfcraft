using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vorrat, Teil Salz: Steinsalz in der Welt, was es gibt und wie man es findet.</summary>
public static class SaltTests
{
    private const int C = WorldConstants.WorldCenter;

    /// <summary>Gemäßigtes Land ohne Klima und heißes, in dem es Savanne und Wüste gibt.</summary>
    private static TerrainGenerator Mild(bool salt = true, bool rich = true) => new(4711) { SaltBeds = salt, RichLodes = rich, ChemistryBeds = false };

    private static TerrainGenerator Hot(bool salt = true, bool rich = true) => new(4711) { MeanTemperature = (_, _) => 26, SaltBeds = salt, RichLodes = rich, ChemistryBeds = false };

    private static void EachBlock(TerrainGenerator gen, SaltBed bed, Action<BlockPos, ushort> look)
    {
        var lo = new BlockPos(bed.X - TerrainGenerator.SaltReach, bed.Y - 13, bed.Z - TerrainGenerator.SaltReach).Chunk;
        var hi = new BlockPos(bed.X + TerrainGenerator.SaltReach, bed.Y + 13, bed.Z + TerrainGenerator.SaltReach).Chunk;
        for (int cx = lo.X; cx <= hi.X; cx++)
        for (int cz = lo.Z; cz <= hi.Z; cz++)
        for (int cy = System.Math.Max(lo.Y, 0); cy <= hi.Y; cy++)
        {
            var pos = new ChunkPos(cx, cy, cz);
            var chunk = gen.Generate(pos);
            var o = pos.Origin;
            for (int y = 0; y < 32; y++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++) look(new BlockPos(o.X + x, o.Y + y, o.Z + z), chunk.Get(x, y, z));
        }
    }

    /// <summary>Verschüttete Lager liegen im Schichtgestein, nah genug zum Graben, groß genug, dass eines lange reicht.</summary>
    [Test]
    public static void BuriedBedsLieBetweenTheLayers()
    {
        var gen = Mild();
        var beds = gen.SaltBedsNear(C, C, 1500).ToList();
        double per = beds.Count / 9.0;
        Assert.True(per is > 5 and < 20, $"Lager je km²: {per:0.0}");
        Assert.True(beds.All(b => !b.Open), "offen liegt Salz nur in trockenem Land");
        double blocks = 0;
        foreach (var b in beds.Take(8))
        {
            int depth = gen.SurfaceHeight(b.X, b.Z) - b.Y, here = 0;
            Assert.True(depth is >= TerrainGenerator.SaltShallow and <= TerrainGenerator.SaltDeep, $"Tiefe {depth}");
            Assert.Equal(Province.Sediment, gen.ProvinceAt(b.X, b.Z, gen.SurfaceHeight(b.X, b.Z)), "Schichtgestein");
            EachBlock(gen, b, (p, id) =>
            {
                if (id == Larder.RockSalt) here++;
                else Assert.True(!BlockRegistry.IsRock(id) || !gen.InSaltBed(b, p.X, p.Y, p.Z, 0), "im Lager bleibt kein Gestein stehen");
            });
            Assert.True(here > 250, $"Lager bei {b.X},{b.Y},{b.Z}: {here} Blöcke");
            blocks += here;
        }
        Console.WriteLine($"    {per:0.0} Lager je km², im Mittel {blocks / 8:0} Blöcke, das sind {blocks / 8 * Larder.LumpsPerBlock * Larder.SaltPerLump:0} Salz");
        Assert.True(!new TerrainGenerator(4711) { Options = new WorldGenOptions(OreRate: 0) }.SaltBedsNear(C, C, 1500).Any(), "ohne Erz in den Welteinstellungen auch kein Salz");
    }

    /// <summary>In Savanne und Wüste liegt Salz offen als Fläche am Boden, oft genug, dass man es beim Durchqueren sieht.</summary>
    [Test]
    public static void DryLandHasOpenSalt()
    {
        var gen = Hot();
        var beds = gen.SaltBedsNear(C, C, 2500).ToList();
        var open = beds.Where(b => b.Open).ToList();
        // Fläche des trockenen Landes in Quadratkilometern, grob abgetastet
        int dry = 0, all = 0;
        for (int z = -2500; z < 2500; z += 100)
        for (int x = -2500; x < 2500; x += 100, all++)
            if (gen.ZoneAt(C + x, C + z) is ClimateZone.Savanna or ClimateZone.Desert && !gen.GroundAt(C + x, C + z).Flooded) dry++;
        double area = 25.0 * dry / all, per = open.Count / area;
        Console.WriteLine($"    {open.Count} offene von {beds.Count} Lagern, {area:0.0} km² trockenes Land: {per:0.0} je km², also im Mittel alle {1000 / System.Math.Sqrt(per):0} Blöcke");
        Assert.True(per is > 4 and < 25, $"offene Lager je km² trockenen Landes: {per:0.0}");
        // eine Ruine auf dem Lager bringt ihren eigenen Boden mit
        foreach (var b in open.Where(b => gen.Structures.PlansNear(b.X, b.Z, TerrainGenerator.SaltReach).Count == 0).Take(6))
        {
            Assert.True(gen.ZoneAt(b.X, b.Z) is ClimateZone.Savanna or ClimateZone.Desert, "nur in Savanne und Wüste");
            int shown = 0, covered = 0, below = 0;
            var ground = new Dictionary<(int, int), ushort>();
            var above = new Dictionary<(int, int), ushort>();
            EachBlock(gen, b, (p, id) =>
            {
                int h = gen.SurfaceHeight(p.X, p.Z);
                if (id == Larder.RockSalt) { if (p.Y == h) shown++; else below++; }
                if (p.Y == h + 1) above[(p.X, p.Z)] = id;
                if (p.Y == h && id != Larder.RockSalt && gen.InSaltBed(b, p.X, h, p.Z, h)) ground[(p.X, p.Z)] = id;
            });
            covered = ground.Count;
            string left = string.Join(", ", ground.GroupBy(g => $"{BlockRegistry.Get(g.Value).Name} unter {BlockRegistry.Get(above[g.Key]).Name}").Select(g => $"{g.Count()} {g.Key}"));
            Assert.True(shown > 150 && covered < shown / 6, $"offenes Lager bei {b.X},{b.Y},{b.Z}: {shown} Blöcke zu sehen, {covered} nicht ({left})");
            Assert.True(below > 40 && below < shown * 2.5, $"dünne Schicht: {below} darunter");
        }
    }

    /// <summary>Dieselbe Welt mit und ohne Salz: Nur Gestein (offen auch Boden) ist zu Steinsalz geworden, und nur auf dem Salz fehlt das Gras.</summary>
    [Test]
    public static void RestOfTheLandIsUnchanged()
    {
        foreach (bool hot in new[] { false, true })
        {
            // ohne Zuwachs: Der kommt danach, und ohne Salz nähmen sich die Lager das Gestein, das hier das Salz hat (RichLodeTests)
            TerrainGenerator gen = hot ? Hot(rich: false) : Mild(rich: false), plain = hot ? Hot(salt: false, rich: false) : Mild(salt: false, rich: false);
            var beds = gen.SaltBedsNear(C, C, 2500).Where(b => b.Open == hot).Take(3).ToList();
            Assert.Equal(3, beds.Count, "drei Lager");
            int salt = 0, grass = 0, same = 0;
            foreach (var column in beds.Select(b => new BlockPos(b.X, 0, b.Z).Chunk).Append(new BlockPos(C, 0, C).Chunk))
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                {
                    var pos = new ChunkPos(column.X, cy, column.Z);
                    Chunk with = gen.Generate(pos), without = plain.Generate(pos);
                    for (int y = 0; y < 32; y++)
                    for (int z = 0; z < 32; z++)
                    for (int x = 0; x < 32; x++)
                    {
                        ushort now = with.Get(x, y, z), before = without.Get(x, y, z);
                        if (now == before) { same++; continue; }
                        if (now == Larder.RockSalt)
                        {
                            salt++;
                            Assert.True(BlockRegistry.IsRock(before) || hot && BlockRegistry.Get(before) is { Material: BlockMaterial.Soil, Render: RenderKind.Opaque }, $"{BlockRegistry.Get(before).Name} wurde Steinsalz");
                            continue;
                        }
                        grass++;
                        Assert.True(now == BlockIds.Air && (hot && BlockRegistry.Get(before).Render == RenderKind.Plant || Minerals.OreOfLoose(before) != 0), // ein Brocken zeigt das Erz darunter an, und dort liegt jetzt Salz
                             $"{BlockRegistry.Get(before).Name} wurde {BlockRegistry.Get(now).Name}");
                        Assert.True(Enumerable.Range(1, 2).Any(d => y - d >= 0 && with.Get(x, y - d, z) == Larder.RockSalt), "nur über dem Salz");
                    }
                }
            Console.WriteLine($"    {(hot ? "trocken" : "gemäßigt")}: {salt} Blöcke Salz, {grass} Pflanzen weniger, {same} Blöcke gleich");
            Assert.True(salt > 400, $"{salt} Blöcke Salz in den drei Säulen");
        }
    }

    [Test]
    public static void SaltIsMinedAndGround()
    {
        var rng = new Random(5);
        double Mean(ToolInfo? tool) => Enumerable.Range(0, 3000).Sum(_ => BlockDrops.Roll(Larder.RockSalt, tool, rng).Where(s => s.Id == ItemIds.SaltLump).Sum(s => s.Count)) / 3000.0;
        var pick = ItemRegistry.Get(Metals.Tool(Metal.Copper, MetalTool.Pickaxe)).Tool;
        Assert.True(System.Math.Abs(Mean(pick) - Larder.LumpsPerBlock) < 0.1, "Brocken je Block mit der Kupferspitzhacke");
        Assert.Equal(0.0, Mean(null), "nicht mit der Hand");
        Assert.True(BlockDrops.BreakSeconds(BlockRegistry.Get(Larder.RockSalt), pick) < BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Sandstone), pick), "weicher als Sandstein");
        Assert.True(ElectricItems.Drills(Larder.RockSalt) && Prospecting.IsHammerRock(Larder.RockSalt), "Bohrer und Geologenhammer kennen es als Fels");
        var grind = Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.SaltLump);
        Assert.True(grind is { Output: ItemIds.Salt, OutputCount: Larder.SaltPerLump }, "die Mühle macht Salz daraus");
    }

    /// <summary>Die Bänder an den Seiten laufen waagerecht von Block zu Block durch: je Höhe überall dieselbe Kachel, nie auf die Seite gedreht.</summary>
    [Test]
    public static void BandsRunThroughAtEveryHeight()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Air));
        for (int x = 8; x < 16; x++)
        for (int z = 8; z < 16; z++)
        for (int y = 100; y < 112; y++) map.SetBlock(new BlockPos(x, y, z), Larder.RockSalt);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        var layers = new Dictionary<int, (float Tile, bool Head)>();
        int faces = 0;
        for (int b = 0; b < m.VertexCount; b += 4)
        {
            if (m.Normals[b * 3 + 1] != 0) continue;
            faces++;
            float low = Enumerable.Range(b, 4).Min(k => m.Positions[k * 3 + 1]);
            var up = Enumerable.Range(b, 4).Where(k => m.Positions[k * 3 + 1] > low + 0.5f).Select(k => m.Uvs[k * 2 + 1]).Distinct().ToArray();
            Assert.Equal(1, up.Length, "oben an der Fläche überall dieselbe Höhe der Kachel, sonst liegen die Bänder senkrecht");
            var look = (m.Layers[b], up[0] == 0);
            Assert.True(layers.TryAdd((int)low, look) || layers[(int)low] == look, $"Höhe {low}: überall dieselbe Schicht");
        }
        Assert.Equal(8 * 4 * 12, faces, "vier Seiten, zwölf hoch");
        Assert.True(layers.Values.Distinct().Count() >= 4, "verschiedene Schichten übereinander, keine Tapete");
        // links und rechts liegt jedes Band gleich hoch, oben und unten ist jede Abwandlung hell
        foreach (int tile in new[] { Larder.TileOf(Larder.TileRockSalt), Larder.RockSaltVariant(1), Larder.RockSaltVariant(2) })
        {
            double Row(int x, int y) => Enumerable.Range(0, 3).Sum(i => (double)TextureAtlas.PixelHi(tile, x + i, y).G) / 3;
            for (int y = 2; y < 30; y++)
                Assert.True(System.Math.Abs((Row(0, y) + Row(0, y + 1)) - (Row(29, y) + Row(29, y + 1))) < 44, $"Kachel {tile}, Zeile {y}: links {Row(0, y):0}, rechts {Row(29, y):0}");
            double Bright(int y) => Enumerable.Range(0, 32).Average(x => (double)TextureAtlas.PixelHi(tile, x, y).G);
            double mean = Enumerable.Range(0, 32).Average(Bright); // die dunklen Bänder liegen weit unter dem Mittel
            foreach (int y in new[] { 0, 31 }) Assert.True(Bright(y) > 200 && Bright(y) > mean + 4, $"Kachel {tile}: Rand hell ({Bright(y):0}, Mittel {mean:0})");
        }
    }

    /// <summary>Hammer und Handbohrer zeigen Salz, die Waschpfanne nicht: Es löst sich im Wasser.</summary>
    [Test]
    public static void OreSearchFindsSalt()
    {
        Assert.Equal(7, OreScan.Salt, "hinten angehängt");
        Assert.True(OreScan.Kinds[OreScan.Salt].Name == "Salz" && OreScan.KindOf(Larder.RockSalt) == OreScan.Salt, "Name und Block");
        Assert.Equal(ItemIds.SaltLump, Prospecting.HammerSign(OreScan.Salt), "Bild auf dem Zettel");
        var gen = Mild();
        var bed = gen.SaltBedsNear(C, C, 1500).First();
        Assert.Equal(OreTraces.MaxLevel, (int)OreTraces.At(gen, bed.X, bed.Z)[OreScan.Salt], "genau darüber die höchste Stufe");
        int last = OreTraces.MaxLevel;
        foreach (int step in new[] { 10, 30, 60, 90 })
        {
            int x = bed.X + (int)bed.RadiusH + step;
            if (gen.SaltBedsNear(x, bed.Z, OreTraces.Reach[^1] + TerrainGenerator.SaltReach).Count() != 1) break; // ein zweites Lager in der Nähe
            int level = OreTraces.At(gen, x, bed.Z)[OreScan.Salt];
            Assert.True(level <= last, $"{step} Blöcke daneben: Stufe {level} nach {last}");
            last = level;
        }
        Assert.Equal(0, (int)OreTraces.At(Mild(salt: false), bed.X, bed.Z)[OreScan.Salt], "ohne Lager keine Spur");
        var core = new DrillCore(0, 80, 0, [BlockIds.Sandstone, BlockIds.Slate, Larder.RockSalt, Larder.RockSalt]);
        Assert.True(DrillCore.LabelText(core.Label()).Contains("Salz ab 3"), $"Bohrkern: {DrillCore.LabelText(core.Label())}");
        var levels = new byte[OreScan.Kinds.Length];
        levels[OreScan.Salt] = OreTraces.MaxLevel;
        Assert.Equal(0, Panning.Grains(levels), "keine Körner in der Waschpfanne");
        Assert.Equal(OreTraces.Unknown, Panning.Sample(levels)[OreScan.Salt], "die Pfanne kann es nicht sagen");
    }
}
