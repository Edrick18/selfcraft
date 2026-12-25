using Selfcraft.Core.Gen;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Grafik-Plan, Teil 1: Der Block-Shader trennt Sonne und Umgebung. Er rechnet den Eckenschatten aus dem Schatten im Netz zurück, indem er
/// durch den Seitenschatten der Flächenrichtung teilt (oben 1, unten 0,55, X 0,8, Z 0,7); Pflanzen zeigen für die Sonne nach oben.
/// </summary>
public static class GraphicsTests
{
    private static ChunkMap Floor()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        for (int x = -32; x < 64; x++)
        for (int z = -32; z < 64; z++)
        for (int y = 96; y <= 100; y++)
            map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
        return map;
    }

    [Test]
    public static void FaceShadesMatchTheShaderAndPlantsFaceUp()
    {
        var map = Floor();
        map.SetBlock(new BlockPos(10, 105, 10), BlockIds.Planks); // frei in der Luft: kein Eckenschatten
        map.SetBlock(new BlockPos(14, 101, 14), BlockIds.TallGrass);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;

        static float Expected(float nx, float ny, float nz) => ny > 0.5f ? 1f : ny < -0.5f ? 0.55f : MathF.Abs(nx) > MathF.Abs(nz) ? 0.8f : 0.7f;
        int block = 0, plant = 0;
        for (int v = 0; v < m.VertexCount; v++)
        {
            float x = m.Positions[v * 3], y = m.Positions[v * 3 + 1], z = m.Positions[v * 3 + 2];
            float nx = m.Normals[v * 3], ny = m.Normals[v * 3 + 1], nz = m.Normals[v * 3 + 2];
            if (x is >= 10 and <= 11 && y is >= 9 and <= 10 && z is >= 10 and <= 11)
            {
                block++;
                Assert.True(MathF.Abs(m.Shades[v] - Expected(nx, ny, nz)) < 1e-4f, $"Seitenschatten ({nx}, {ny}, {nz}): {m.Shades[v]}");
            }
            else if (x is >= 13.7f and <= 15.3f && y > 5.5f && y <= 5 + ChunkMesher.TallGrassMaxHeight + 1e-3f && z is >= 13.7f and <= 15.3f) // obere Ecken: nur das Gras, nicht der Boden (seit Teil 23 breiter und höher als sein Block)
            {
                plant++;
                Assert.True(nx == 0 && ny == 1 && nz == 0, $"Gras zeigt nach oben ({nx}, {ny}, {nz})");
                Assert.True(m.Shades[v] <= Expected(nx, ny, nz), "Schatten der Pflanze nicht heller als oben");
            }
        }
        Assert.Equal(24, block, "sechs Flächen des freien Blocks");
        Assert.True(plant >= 4, $"obere Ecken des Grases gefunden ({plant})");
    }

    /// <summary>
    /// Teil 2: Der Mond ist zur Monatsmitte voll und steht der Sonne gegenüber, bei Neumond neben ihr; Morgennebel nur am Morgen;
    /// die Wolkendecke wechselt von Tag zu Tag, bleibt aber zwischen 0,1 und 0,75.
    /// </summary>
    [Test]
    public static void MoonMistAndClouds()
    {
        var cal = new GameCalendar(48, 9);
        static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b)
        {
            double la = System.Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z), lb = System.Math.Sqrt(b.X * b.X + b.Y * b.Y + b.Z * b.Z);
            return (a.X * b.X + a.Y * b.Y + a.Z * b.Z) / (la * lb);
        }
        cal.TotalDays = 4 * 9 + 5; // Mai, Mitternacht nach der Monatsmitte
        Assert.True(System.Math.Abs(SkyCycle.MoonPhase(cal) - 0.5) < 0.12, $"Vollmond zur Monatsmitte ({SkyCycle.MoonPhase(cal):0.00})");
        // beide laufen etwas südlich über den Himmel (z 0,35), deshalb nicht ganz −1
        Assert.True(Dot(SkyCycle.ToSun(cal), SkyCycle.ToMoon(cal)) < -0.6, $"Vollmond steht der Sonne gegenüber ({Dot(SkyCycle.ToSun(cal), SkyCycle.ToMoon(cal)):0.00})");
        Assert.True(SkyCycle.ToMoon(cal).Y > 0, "nachts ist der Vollmond über dem Horizont");
        cal.TotalDays = 4 * 9 + 0.02 + 12.0 / 24; // Monatsanfang, Mittag
        Assert.True(Dot(SkyCycle.ToSun(cal), SkyCycle.ToMoon(cal)) > 0.9, "Neumond steht neben der Sonne");

        for (int day = 0; day < 40; day++)
        {
            Assert.True(SkyCycle.Mist(day + 12.0 / 24) == 0 && SkyCycle.Mist(day + 20.0 / 24) == 0, $"kein Nebel mittags und abends (Tag {day})");
            Assert.True(SkyCycle.Mist(day + 6.5 / 24) > 0.1, $"Nebel am Morgen (Tag {day})");
            float cover = SkyCycle.CloudCover(day + 0.5);
            Assert.True(cover is >= 0.1f and <= 0.75f, $"Wolkendecke im Rahmen ({cover})");
        }
        Assert.True(System.Math.Abs(SkyCycle.CloudCover(3.5) - SkyCycle.CloudCover(5.5)) > 0.05
            || System.Math.Abs(SkyCycle.CloudCover(5.5) - SkyCycle.CloudCover(7.5)) > 0.05, "die Wolkendecke wechselt");
    }

    /// <summary>
    /// Teil 3: Die Oberfläche fließt von der Quelle zu den flacheren Stufen (Richtung im Fach „Färbung“, 2,5 + Winkel / 2π), die Seiten
    /// fließenden Wassers fallen (4), ein stiller See steht (0).
    /// </summary>
    [Test]
    public static void WaterFlowsDownhillAndLakesStand()
    {
        var map = Floor();
        map.SetBlock(new BlockPos(4, 101, 4), BlockIds.Water);
        map.SetBlock(new BlockPos(5, 101, 4), BlockRegistry.WaterOfLevel(1));
        map.SetBlock(new BlockPos(6, 101, 4), BlockRegistry.WaterOfLevel(2));
        for (int x = 20; x <= 22; x++)
        for (int z = 20; z <= 22; z++)
            map.SetBlock(new BlockPos(x, 101, z), BlockIds.Water);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Liquid;

        // je vier Ecken eine Fläche; die Mitte sagt, zu welchem Block sie gehört
        int flowingTop = 0, fallingSide = 0, lakeTop = 0;
        for (int q = 0; q < m.VertexCount / 4; q++)
        {
            float cx = 0, cz = 0, ny = m.Normals[q * 12 + 1];
            for (int c = 0; c < 4; c++) { cx += m.Positions[(q * 4 + c) * 3] / 4; cz += m.Positions[(q * 4 + c) * 3 + 2] / 4; }
            float code = m.Tints[q * 4];
            bool inFlowing = cx is > 5 and < 6 && cz is >= 4 and <= 5;
            if (inFlowing && ny > 0.5f)
            {
                flowingTop++;
                Assert.True(MathF.Abs(code - 2.5f) < 1e-3f, $"fließt nach +x ({code})");
            }
            else if (inFlowing && MathF.Abs(ny) < 0.5f)
            {
                fallingSide++;
                Assert.Equal(ChunkMesher.FlowFalling, code, "Seite fließenden Wassers fällt");
            }
            else if (cx is > 21 and < 22 && cz is > 21 and < 22 && ny > 0.5f)
            {
                lakeTop++;
                Assert.Equal(0f, code, "mitten im See steht das Wasser");
            }
        }
        Assert.Equal(1, flowingTop, "Oberfläche des fließenden Wassers");
        Assert.Equal(2, fallingSide, "zwei Seiten des fließenden Wassers zur Luft");
        Assert.Equal(1, lakeTop, "Mitte des Sees");
    }

    /// <summary>
    /// Wasser-Ecken: Jede Ecke der Oberfläche liegt auf der mittleren Höhe der Säulen um sie herum, darum treffen sich benachbarte
    /// Wasserflächen an jeder gemeinsamen Ecke (kein Spalt zwischen verschieden hohen Stufen), fließendes Wasser fällt zu seiner Spitze ab,
    /// ein See bleibt eben, und hinter Laub mit Lücken wird die Seite des Wassers gezeichnet.
    /// </summary>
    [Test]
    public static void WaterSurfaceJoinsWithoutGaps()
    {
        var map = Floor();
        for (int x = 4; x <= 6; x++)
        for (int z = 4; z <= 6; z++)
            map.SetBlock(new BlockPos(x, 101, z), BlockIds.Water);
        for (int level = 1; level <= 3; level++) map.SetBlock(new BlockPos(6 + level, 101, 5), BlockRegistry.WaterOfLevel(level));
        map.SetBlock(new BlockPos(5, 101, 5).Offset(0, 0, -2), BlockIds.Leaves); // (5, 101, 3) neben dem See
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Liquid;

        var heights = new Dictionary<(float, float), List<float>>();
        int leafSide = 0;
        for (int v = 0; v < m.VertexCount; v++)
        {
            float x = m.Positions[v * 3], y = m.Positions[v * 3 + 1], z = m.Positions[v * 3 + 2];
            if (m.Normals[v * 3 + 1] > 0.5f)
            {
                if (!heights.TryGetValue((x, z), out var list)) heights[(x, z)] = list = [];
                list.Add(y);
            }
            if (m.Normals[v * 3 + 2] < -0.5f && z == 4 && x is >= 4 and <= 7) leafSide++;
        }
        foreach (var ((x, z), ys) in heights)
            Assert.True(ys.Max() - ys.Min() < 1e-4f, $"Ecke ({x}, {z}): alle Flächen gleich hoch, kein Spalt ({string.Join(" ", ys.Select(y => y.ToString("0.000")))})");

        // Höhen über dem Chunk-Boden (y 101 liegt bei 5 im Chunk 3)
        float H(float x, float z) => heights[(x, z)][0] - 5;
        Assert.True(System.Math.Abs(H(5, 5) - 0.88f) < 1e-4f && System.Math.Abs(H(6, 6) - 0.88f) < 1e-4f, $"See eben auf 0,88 ({H(5, 5)}, {H(6, 6)})");
        Assert.True(H(7, 5) > H(8, 5) && H(8, 5) > H(9, 5) && H(9, 5) > H(10, 5), $"fließendes Wasser fällt zur Spitze ab ({H(7, 5):0.00} {H(8, 5):0.00} {H(9, 5):0.00} {H(10, 5):0.00})");
        Assert.True(H(10, 5) < 0.5f, $"an der Spitze zur Luft hin flach ({H(10, 5):0.00})");
        Assert.Equal(12, leafSide, "alle drei Seiten des Sees zu z hin, auch die hinter dem Laub");
    }

    /// <summary>
    /// Teil 4: Das Klima je Säule kommt heil durchs Netz, Gras und Laub tragen es in ihren Ecken (Laub mit Herbstkennung), andere
    /// Blöcke nicht. Laub schwingt überall gleich, Gras nur oben, sein Fuß und feste Blöcke stehen still.
    /// </summary>
    [Test]
    public static void ClimateTintsAndWindSway()
    {
        var climate = ColumnClimate.Build(0, 0, (x, z) => x < 8 ? -10 : 20, (x, z) => z * 8);
        var (t, rain) = ColumnClimate.At(climate, 3, 5);
        Assert.True(System.Math.Abs(t + 10) < 0.2, $"Temperatur zurück: {t}");
        Assert.True(System.Math.Abs(rain - 40 / 255.0) < 1e-9, $"Regen zurück: {rain}");

        var chunk = new Chunk(new ChunkPos(0, 3, 0), BlockIds.Air) { Climate = climate };
        var back = (ChunkDataMsg)Protocol.Decode(Protocol.Encode(new ChunkDataMsg(chunk)).AsSpan(4));
        Assert.True(back.Chunk.Climate is { } c && c.AsSpan().SequenceEqual(climate), "Klima im Netz unverändert");

        var map = Floor();
        map.GetChunk(new ChunkPos(0, 3, 0))!.Climate = climate;
        map.SetBlock(new BlockPos(3, 100, 3), BlockIds.Grass);
        map.SetBlock(new BlockPos(14, 101, 14), BlockIds.TallGrass);
        map.SetBlock(new BlockPos(10, 106, 10), BlockIds.Leaves);
        map.SetBlock(new BlockPos(20, 106, 20), BlockIds.Planks);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        Assert.Equal(m.VertexCount, m.Wind.Count, "Windanteil für jede Ecke");

        int grassTop = 0, plantTop = 0, plantFoot = 0, leaves = 0, planks = 0;
        for (int v = 0; v < m.VertexCount; v++)
        {
            float x = m.Positions[v * 3], y = m.Positions[v * 3 + 1], z = m.Positions[v * 3 + 2];
            if (x is >= 3 and <= 4 && z is >= 3 and <= 4 && y == 5 && m.Normals[v * 3 + 1] > 0.5f && m.Tints[v] > 0.5f // nicht die Steine daneben
                && m.Layers[v] is < BlockRegistry.TileMossSide0 or >= BlockRegistry.TileWeathered0) // Teil 42: auch nicht ihr Moos
            {
                grassTop++;
                Assert.Equal(ColumnClimate.Code(climate, 3, 3, false, 3, 3), m.Tints[v], "Gras trägt das Klima seiner Säule (und seine Wiesenfläche)");
                Assert.Equal(0f, m.Wind[v], "Grasblock steht still");
            }
            else if (x is > 13.7f and < 15.3f && z is > 13.7f and < 15.3f && (x != MathF.Floor(x) || z != MathF.Floor(z))) // Teil 23: hohes Gras reicht über seinen Block (Ecken der Böden daneben liegen ganzzahlig)
            {
                // Teil 24: Halme mit Knick; der Knick schwingt nach seiner Höhe, die höchste Spitze voll
                if (y > 5.001f) { Assert.True(m.Wind[v] is > 0 and <= ChunkMesher.PlantWind, "Halm schwingt nach der Höhe"); if (m.Wind[v] == ChunkMesher.PlantWind) plantTop++; }
                else { plantFoot++; Assert.Equal(0f, m.Wind[v], "Fuß des Grases steht"); }
                Assert.Equal(ColumnClimate.Code(climate, 14, 14, false, 14, 14), m.Tints[v], "hohes Gras nach Klima");
            }
            else if (x is >= 10 and <= 11 && y is >= 10 and <= 11 && z is >= 10 and <= 11)
            {
                leaves++;
                Assert.Equal(ChunkMesher.LeafWind, m.Wind[v], "Laub schwingt");
                Assert.True(m.Tints[v] > 65536, "Laub mit Herbstkennung");
            }
            else if (x is >= 20 and <= 21 && y is >= 10 and <= 11 && z is >= 20 and <= 21)
            {
                planks++;
                Assert.Equal(0f, m.Wind[v], "Bretter stehen still");
                Assert.True(m.Tints[v] < 0.5f, "Bretter ungefärbt");
            }
        }
        Assert.Equal(4, grassTop, "Deckel des Grasblocks");
        Assert.True(plantTop >= 4 && plantFoot >= 4, $"Gras oben {plantTop}, unten {plantFoot}");
        Assert.Equal(24, leaves, "sechs Flächen des Laubs");
        Assert.Equal(24, planks, "sechs Flächen der Bretter");
    }

    /// <summary>
    /// Teil 5: Texturen sind 32 × 32. Die Gelände-Kacheln sind nahtlos (die Naht zwischen rechter und linker Spalte ist nicht stärker als
    /// zwei Nachbarspalten im Bild) und haben zwei Abwandlungen mit eigenem Bild. Der Flächenbau mischt Abwandlungen und Drehungen;
    /// die Grasnarbe an der Seite bleibt oben.
    /// </summary>
    [Test]
    public static void TexturesAre32SeamlessAndVaried()
    {
        Assert.Equal(32, TextureAtlas.TileSize, "Texturgröße");
        Assert.Equal(BlockRegistry.TileVariant0 + 2 * TextureAtlas.VariedTiles.Length, BlockRegistry.TileVariantEnd, "Platz für alle Abwandlungen");
        static double Diff(byte[] a, int x0, int y0, int x1, int y1)
        {
            int i = (y0 * 32 + x0) * 4, j = (y1 * 32 + x1) * 4;
            return System.Math.Abs(a[i] - a[j]) + System.Math.Abs(a[i + 1] - a[j + 1]) + System.Math.Abs(a[i + 2] - a[j + 2]);
        }
        foreach (int tile in TextureAtlas.VariedTiles)
        {
            for (int v = 0; v < 3; v++)
            {
                var rgba = TextureAtlas.BuildTileRgba(TextureAtlas.VariantTile(tile, v));
                double seam = 0, seamV = 0, inner = 0, innerV = 0;
                for (int k = 0; k < 32; k++) { seam += Diff(rgba, 31, k, 0, k); seamV += Diff(rgba, k, 31, k, 0); }
                for (int c = 0; c < 31; c++)
                {
                    double col = 0, row = 0;
                    for (int k = 0; k < 32; k++) { col += Diff(rgba, c, k, c + 1, k); row += Diff(rgba, k, c, k, c + 1); }
                    inner = System.Math.Max(inner, col); innerV = System.Math.Max(innerV, row);
                }
                Assert.True(seam <= inner * 1.35 + 32 && seamV <= innerV * 1.35 + 32, $"Kachel {tile}/{v} nahtlos: Naht {seam}/{seamV}, stärkste Kante innen {inner}/{innerV}");
            }
            Assert.True(!TextureAtlas.BuildTileRgba(tile).AsSpan().SequenceEqual(TextureAtlas.BuildTileRgba(TextureAtlas.VariantTile(tile, 1))), $"Abwandlung von {tile} ist anders");
            Assert.Equal(tile, TextureAtlas.BaseTile(TextureAtlas.VariantTile(tile, 2)), "Grundbild der Abwandlung");
        }

        // Eine erhöhte Wiese aus Grasblöcken: verschiedene Kacheln und Drehungen oben, die Narbe an der Seite immer oben (v = 0 an der Oberkante)
        var map = Floor();
        for (int x = 0; x < 12; x++)
        for (int z = 0; z < 12; z++)
            map.SetBlock(new BlockPos(x, 101, z), BlockIds.Grass);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        var tops = new HashSet<(int, float, float)>();
        int sides = 0;
        for (int v = 0; v < m.VertexCount; v++)
        {
            int tile = (int)m.Layers[v];
            float y = m.Positions[v * 3 + 1];
            if (m.Normals[v * 3 + 1] > 0.5f && TextureAtlas.BaseTile(tile) == BlockRegistry.TileGrassTop)
            {
                // je Fläche (4 Ecken hintereinander) die UV an der Ecke mit kleinstem x und z: zeigt Drehung und Spiegelung
                if (v % 4 != 0) continue;
                int c = Enumerable.Range(v, 4).OrderBy(i => m.Positions[i * 3] + m.Positions[i * 3 + 2]).First();
                tops.Add((tile, m.Uvs[c * 2], m.Uvs[c * 2 + 1]));
            }
            else if (System.Math.Abs(m.Normals[v * 3 + 1]) < 0.5f && TextureAtlas.BaseTile(tile) == BlockRegistry.TileGrassSide)
            {
                sides++;
                Assert.Equal(y == 6 ? 0f : 1f, m.Uvs[v * 2 + 1], "Grasnarbe an der Seite oben");
            }
        }
        Assert.True(tops.Select(t => t.Item1).Distinct().Count() == 3, "alle drei Abwandlungen des Grases kommen vor");
        Assert.True(tops.Count >= 10, $"Abwandlungen mit verschiedenen Drehungen ({tops.Count} von 12)");
    }

    /// <summary>
    /// Teil 6: Laub hat Lücken (etwa ein Fünftel bis ein Viertel jeder Laubkachel durchsichtig) und wird deshalb auch zu anderem Laub und
    /// von Nachbarn zu ihm hin gezeichnet; Gras steht verschieden hoch und schwingt an der Spitze voll; Kronen haben Lücken und Ausbuchtungen,
    /// bleiben aber im Rand der Welterzeugung.
    /// </summary>
    [Test]
    public static void SeeThroughLeavesVariedGrassAndRaggedCrowns()
    {
        Assert.True(BlockRegistry.IsCutout(BlockIds.Leaves) && !BlockRegistry.Hides(BlockIds.Leaves) && BlockRegistry.Hides(BlockIds.Stone), "Laub verdeckt nicht");
        foreach (ushort id in new[] { BlockIds.Leaves, BlockIds.BranchyLeaves, BlockIds.BirchLeaves, BlockIds.PineLeaves })
        {
            var rgba = TextureAtlas.BuildTileRgba(BlockRegistry.Get(id).TileSide);
            int clear = 0;
            for (int i = 3; i < rgba.Length; i += 4) if (rgba[i] < 128) clear++;
            double share = clear / 1024.0;
            Assert.True(share is > 0.12 and < 0.35, $"{BlockRegistry.Get(id).Name}: {share:P0} Lücken");
        }

        var map = Floor();
        map.SetBlock(new BlockPos(10, 106, 10), BlockIds.Leaves);
        map.SetBlock(new BlockPos(11, 106, 10), BlockIds.Leaves);
        map.SetBlock(new BlockPos(20, 106, 20), BlockIds.Stone);
        map.SetBlock(new BlockPos(21, 106, 20), BlockIds.Leaves);
        for (int x = 0; x < 8; x++)
        for (int z = 0; z < 8; z++)
            map.SetBlock(new BlockPos(x, 101, z), BlockIds.TallGrass);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        int leafFaces = 0, stoneTowardLeaf = 0;
        var tops = new HashSet<float>();
        for (int v = 0; v < m.VertexCount; v += 4)
        {
            float cx = (m.Positions[v * 3] + m.Positions[v * 3 + 6]) / 2, cy = (m.Positions[v * 3 + 1] + m.Positions[v * 3 + 7]) / 2;
            float cz = (m.Positions[v * 3 + 2] + m.Positions[v * 3 + 8]) / 2;
            // Teil 32: nur Würfelflächen (Ecken auf ganzen Zahlen), nicht die Blattbüschel
            bool cubeFace = true;
            for (int k = 0; k < 12; k++) cubeFace &= MathF.Abs(m.Positions[v * 3 + k] - MathF.Round(m.Positions[v * 3 + k])) < 1e-4f;
            if (cubeFace && cx is >= 10 and <= 12 && cy is >= 10 and <= 11 && cz is >= 10 and <= 11) leafFaces++;
            if (cx == 21 && cy is > 10 and < 11 && cz is > 20 and < 21 && m.Normals[v * 3] > 0.5f) stoneTowardLeaf++;
        }
        // Teil 24: Büschel aus Halmen mit Knick: alles über dem Fuß schwingt, die höchste Spitze jedes Büschels voll
        for (int v = 0; v < m.VertexCount; v++)
            if (m.Positions[v * 3 + 1] > 5.01f && m.Positions[v * 3 + 1] <= 5 + ChunkMesher.TallGrassMaxHeight + 1e-3f
                && m.Positions[v * 3] < 8.4f && m.Positions[v * 3 + 2] < 8.4f)
            {
                Assert.True(m.Wind[v] is > 0 and <= ChunkMesher.PlantWind, "Halm schwingt nach der Höhe");
                if (m.Wind[v] == ChunkMesher.PlantWind) tops.Add(MathF.Round(m.Positions[v * 3 + 1], 3));
            }
        Assert.Equal(12, leafFaces, "zwei Laubblöcke: alle zwölf Flächen, auch die zwischen ihnen");
        Assert.Equal(1, stoneTowardLeaf, "Stein zeigt seine Seite zum Laub");
        Assert.True(tops.Count >= 10 && tops.All(t => t >= 5 + ChunkMesher.GrassMinHeight - 1e-3f), $"Gras verschieden hoch ({tops.Count} Höhen)");

        // Kronen aus Lagen (seit Teil 17 an der Birke, die Eiche hat Ballen): mit Zufall aus der Welt Lücken und Ausbuchtungen, im Rand
        // der Welterzeugung; ohne Zufall (0,9) wie vorher
        int gaps = 0, bulges = 0;
        for (int i = 0; i < 40; i++)
        {
            var regular = Trees.Shape(TreeKind.Birch, 6, (_, _, _) => 0.9).Select(b => (b.Dx, b.Dy, b.Dz)).ToHashSet();
            var shape = Trees.Shape(TreeKind.Birch, 6, (x, y, z) => Selfcraft.Core.Gen.Hashing.Unit(i, x, y, z)).ToList();
            Assert.True(shape.Select(b => (b.Dx, b.Dy, b.Dz)).Distinct().Count() == shape.Count, "kein Block doppelt");
            Assert.True(shape.All(b => System.Math.Abs(b.Dx) <= Trees.MaxReach && System.Math.Abs(b.Dz) <= Trees.MaxReach), "im Rand der Welterzeugung");
            bulges += shape.Count(b => !regular.Contains((b.Dx, b.Dy, b.Dz)) && System.Math.Abs(b.Dx) + System.Math.Abs(b.Dz) >= 3);
            gaps += shape.Count < regular.Count ? 1 : 0;
        }
        Assert.True(bulges > 5 && gaps > 5, $"Kronen unregelmäßig: {bulges} Ausbuchtungen, {gaps} Kronen mit Lücken");
    }

    /// <summary>
    /// Grafik-Plan, Teil 7: Splitter fallen und bleiben auf dem Boden liegen, Blätter trudeln langsamer, ziehen mit dem Wind und schwimmen
    /// auf dem Wasser, Tropfen verschwinden im Wasser, es gibt nie mehr als die Höchstzahl, ein harter Sprung spritzt mehr als ein leichter.
    /// Splitter haben die Farben des Blocks, Erde staubt, Stein nicht, und die Dampfmaschine pufft Dampf am Zylinder, mit ihr gedreht.
    /// </summary>
    [Test]
    public static void ParticlesFallLandFloatAndFade()
    {
        // Boden bei y = 10 (fest bis einschließlich 9), Wasser bei x >= 20 in y 9
        bool Solid(int x, int y, int z) => y <= 9 && x < 20 || y <= 8;
        bool Liquid(int x, int y, int z) => x >= 20 && y == 9;

        var sim = new ParticleSim(3);
        var stone = ParticleSim.BlockColors(BlockIds.Stone);
        sim.Burst(new BlockPos(5, 12, 5), stone, 30, dusty: false);
        Assert.Equal(30, sim.Count, "Splitter eines Steins (ohne Staub)");
        for (int i = 0; i < 40; i++) sim.Update(0.02f, Solid, Liquid, 0, 0);
        var items = sim.Items.ToArray();
        Assert.True(items.All(p => p.Y >= 9.99), $"kein Splitter fällt durch den Boden (tiefster {items.Min(p => p.Y):0.00})");
        Assert.True(items.Count(p => p.Resting && System.Math.Abs(p.Y - 10.002) < 0.01) >= 20, $"Splitter liegen auf dem Boden: {items.Count(p => p.Resting)} von 30");
        for (int i = 0; i < 100; i++) sim.Update(0.02f, Solid, Liquid, 0, 0);
        Assert.Equal(0, sim.Count, "nach 2,8 s sind alle Splitter verblasst");

        // Blatt gegen Splitter aus 30 Blöcken Höhe, mit Wind in +x
        var leaves = new ParticleSim(4);
        leaves.Leaf(5.5, 40, 5.5, (80, 120, 40));
        leaves.Add(new Particle { X = 6.5, Y = 40, Z = 5.5, Kind = ParticleKind.Chip, Life = 5, Size = 0.05f });
        for (int i = 0; i < 50; i++) leaves.Update(0.02f, Solid, Liquid, 1.0f, 0);
        var leaf = leaves.Items.ToArray().First(p => p.Kind == ParticleKind.Leaf);
        var chip = leaves.Items.ToArray().First(p => p.Kind == ParticleKind.Chip);
        Assert.True(40 - leaf.Y < 1.2 && chip.Y < leaf.Y - 1, $"Blatt sinkt langsam ({40 - leaf.Y:0.00} Blöcke in 1 s), Splitter schneller (bei {chip.Y:0.0})");
        Assert.True(leaf.X > 5.9, $"Blatt zieht mit dem Wind (x {leaf.X:0.00})");

        // Blatt und Tropfen über dem Wasser
        var pond = new ParticleSim(5);
        pond.Leaf(24.5, 11, 24.5, (80, 120, 40));
        pond.Splash(24.5, 9.9, 24.5, 0.5f);
        int drops = pond.Items.ToArray().Count(p => p.Kind == ParticleKind.Drop);
        for (int i = 0; i < 150; i++) pond.Update(0.02f, Solid, Liquid, 0, 0);
        var left = pond.Items.ToArray();
        Assert.True(drops > 10, $"ein Spritzer hat viele Tropfen ({drops})");
        Assert.True(left.Length == 1 && left[0].Kind == ParticleKind.Leaf, $"Tropfen ({drops}) sind im Wasser verschwunden, das Blatt nicht ({left.Length} übrig)");
        Assert.True(left[0].Y is > 9 and < 10.1, $"Blatt schwimmt an der Oberfläche (y {left[0].Y:0.00})");

        var soft = new ParticleSim(6);
        soft.Splash(0, 20, 0, 0.05f);
        int weak = soft.Count;
        soft.Clear();
        soft.Splash(0, 20, 0, 1f);
        Assert.True(soft.Count > 3 * weak, $"harter Sprung spritzt mehr ({soft.Count}) als leichtes Waten ({weak})");

        var full = new ParticleSim(7);
        for (int i = 0; i < 60; i++) full.Burst(new BlockPos(0, 50, 0), stone, 30, dusty: true);
        Assert.Equal(ParticleSim.Capacity, full.Count, "nie mehr Teilchen als die Höchstzahl");

        // Funken beim Schmieden: sie starten im Feld des Ambosses (fest), bleiben sichtbar und sterben erst, wenn sie anderswo aufschlagen
        var sparks = new ParticleSim(8);
        sparks.Sparks(5.5, 10.7, 5.5, 20);
        sparks.SparkRing(5.5, 10.72, 5.5, 0.3f, 24);
        bool Anvil(int x, int y, int z) => y <= 9 || x == 5 && y == 10 && z == 5;
        for (int i = 0; i < 6; i++) sparks.Update(0.02f, Anvil, Liquid, 0, 0);
        Assert.True(sparks.Count == 44 && sparks.Items.ToArray().Count(p => p.Y > 10.75) > 30, $"Funken fliegen vom Amboss hoch ({sparks.Count} von 44)");
        for (int i = 0; i < 60; i++) sparks.Update(0.02f, Anvil, Liquid, 0, 0);
        Assert.Equal(0, sparks.Count, "und sind nach gut einer Sekunde weg");

        // Farben und Staub
        Assert.True(stone.Count >= 6 && stone.All(c => System.Math.Abs(c.R - c.G) < 40), $"Steinsplitter grau ({stone.Count} Farben)");
        var grass = ParticleSim.BlockColors(BlockIds.Grass);
        Assert.True(grass.Any(c => c.G > c.R + 15) && grass.Any(c => c.R > c.G), "Grasblock: grüne und erdige Splitter");
        Assert.True(ParticleSim.IsDusty(BlockIds.Dirt) && ParticleSim.IsDusty(BlockIds.Sand) && !ParticleSim.IsDusty(BlockIds.Stone), "Erde und Sand stauben, Stein nicht");

        // Dampfmaschine: Rauch am Schornstein und Dampf am Zylinder, mit der Maschine gedreht
        var steam = Enumerable.Range(0, 4).Select(f => Flames.Of(Facings.Make(BlockIds.SteamEngineLit, f)).Single(s => s.Look == FireLook.Steam)).ToList();
        Assert.True(steam.All(s => s.Y > 12 && !s.Smoke) && steam.Select(s => (s.X, s.Z)).Distinct().Count() == 4, "Dampfstöße am Zylinder, je Richtung woanders");
        Assert.True(Flames.Of(BlockIds.SteamEngine).Count == 0, "kalte Maschine dampft nicht");
    }

    /// <summary>
    /// Grafik-Plan, Teil 8: Ein stehendes Monster bewegt die Beine nicht und wippt nicht, sieht sich aber um. Im Lauf schwingen die Beine
    /// voll, der Körper wippt und der Kopf sieht geradeaus (Tiere prüft <see cref="AnimalFigureTests"/>). Der Arm in der Ich-Sicht holt beim Schlag nach vorn unten aus, wippt beim Gehen und taucht beim Wechsel ab.
    /// </summary>
    [Test]
    public static void FiguresWalkLookAroundAndArmSwings()
    {
        float maxLook = 0, minPitch = 0, maxLegRest = 0, maxBobRest = 0;
        for (double t = 0; t < 300; t += 0.25)
        {
            var stand = Motion.Creature(t * 3, 0, t, 7);
            maxLook = MathF.Max(maxLook, MathF.Abs(stand.HeadYaw));
            minPitch = MathF.Min(minPitch, stand.HeadPitch);
            maxLegRest = MathF.Max(maxLegRest, MathF.Abs(stand.Leg));
            maxBobRest = MathF.Max(maxBobRest, stand.Bob);
        }
        Assert.True(maxLegRest == 0 && maxBobRest == 0, "stehend: Beine still, kein Wippen");
        Assert.True(maxLook is > 0.4f and < 0.9f, $"stehend sieht es sich um (bis {maxLook:0.00} rad)");
        Assert.True(minPitch is < -0.02f and > -0.2f, $"es nickt dabei nur leicht ({minPitch:0.00})");

        float maxLeg = 0, maxBob = 0, maxYaw = 0;
        for (double ph = 0; ph < 20; ph += 0.05)
        {
            var run = Motion.Creature(ph, 1, ph / 3, 7);
            maxLeg = MathF.Max(maxLeg, MathF.Abs(run.Leg));
            maxBob = MathF.Max(maxBob, run.Bob);
            maxYaw = MathF.Max(maxYaw, MathF.Abs(run.HeadYaw));
            Assert.True(run.HeadPitch > -0.1f, "im Lauf bleibt der Kopf oben");
        }
        Assert.True(maxLeg > 0.65f && maxBob > 0.03f && maxYaw < 1e-4f, $"Lauf: Beine {maxLeg:0.00}, Wippen {maxBob:0.000}, Kopf geradeaus");

        var rest = Motion.Hand(0, 0, 0, 0);
        Assert.True(rest == default(HandPose), "Arm in Ruhe in der Ruhelage");
        var hit = Motion.Hand(1, 0, 0, 0);
        Assert.True(hit.Wrist < -0.7f && hit.Pitch is < -0.1f and > -0.5f && hit.Z < -0.05f && hit.Yaw > 0.2f,
            $"Schlag: Handgelenk kippt nach vorn unten, der Arm bleibt im Bild und geht zur Mitte ({hit})");
        float minY = 0, maxX = 0;
        for (double ph = 0; ph < 7; ph += 0.1)
        {
            var w = Motion.Hand(0, ph, 1, 0);
            minY = MathF.Min(minY, w.Y);
            maxX = MathF.Max(maxX, MathF.Abs(w.X));
        }
        Assert.True(minY < -0.015f && maxX > 0.01f, $"Arm wippt beim Gehen ({minY:0.000}, {maxX:0.000})");
        Assert.True(Motion.Hand(0, 0, 0, 1).Y < -0.3f, "beim Wechsel taucht der Arm ab");
    }

    /// <summary>
    /// Grafik-Plan, Teil 11: Unterwuchs. Farn und Blumen wie Gras (ersetzbar, unter Schnee), Gebüsch bleibt stehen; alle nur in der Welt.
    /// Im Wald Farne und Gebüsch, auf Wiesen Blumen und kein Farn, in der Kälte weniger Farn; im Wald mehr Bäume als vorher.
    /// </summary>
    [Test]
    public static void UndergrowthFernsShrubsAndFlowers()
    {
        var fern = BlockRegistry.Get(BlockIds.Fern);
        var shrub = BlockRegistry.Get(BlockIds.Shrub);
        Assert.True(fern.Render == RenderKind.Plant && fern.Replaceable && fern.SeasonTinted && !fern.Solid, "Farn wie Gras");
        Assert.True(shrub.Render == RenderKind.Plant && !shrub.Replaceable && !shrub.Solid, "Gebüsch nicht ersetzbar, begehbar");
        Assert.True(Weather.Buries(BlockIds.Fern) && !Weather.Buries(BlockIds.Shrub), "Schnee deckt Farn zu, Gebüsch nicht");
        string[] names = ["Mohn", "Kornblume", "Margerite", "Hahnenfuß", "Lavendel", "Schafgarbe"];
        for (int i = 0; i < BlockIds.FlowerKinds; i++)
        {
            var d = BlockRegistry.Get((ushort)(BlockIds.Flower0 + i));
            Assert.True(d.Name == names[i] && d.Replaceable && d.Render == RenderKind.Plant && Weather.Buries(d.Id), $"Blume {names[i]}");
        }
        Assert.True(!Selfcraft.Core.Items.ItemCatalog.Listed.Any(d => d.Id is >= BlockIds.Fern and < BlockIds.Flower0 + BlockIds.FlowerKinds && !Selfcraft.Core.Items.DyeItems.IsPicked(d.Id)),
            "Unterwuchs nicht in der Gegenstandsliste, nur die Blumen zum Färben");

        double Filled(int tile)
        {
            var rgba = TextureAtlas.BuildTileRgba(tile);
            int n = 0;
            for (int i = 3; i < rgba.Length; i += 4) if (rgba[i] >= 128) n++;
            return n / 1024.0;
        }
        Assert.True(Filled(BlockRegistry.TileFern) is > 0.2 and < 0.8, $"Farn mit Wedeln und Lücken ({Filled(BlockRegistry.TileFern):P0})");
        Assert.True(Filled(BlockRegistry.TileShrub) is > 0.4 and < 0.9, $"Gebüsch dicht ({Filled(BlockRegistry.TileShrub):P0})");
        (int R, int G, int B)[] petals = [(188, 46, 38), (76, 108, 214), (240, 238, 228), (244, 204, 44), (150, 112, 192), (236, 232, 214)];
        for (int i = 0; i < BlockIds.FlowerKinds; i++)
        {
            var rgba = TextureAtlas.BuildTileRgba(BlockRegistry.TileFlower0 + i);
            int petal = 0;
            for (int k = 0; k < rgba.Length; k += 4)
                if (rgba[k + 3] >= 128 && System.Math.Abs(rgba[k] - petals[i].R) + System.Math.Abs(rgba[k + 1] - petals[i].G) + System.Math.Abs(rgba[k + 2] - petals[i].B) < 60) petal++;
            Assert.True(petal >= 12, $"{names[i]}: {petal} Blütenpunkte");
        }

        // Gebüsch: drei Flächen im Stern, nicht höher als der Block
        var map = Floor();
        map.SetBlock(new BlockPos(8, 101, 8), BlockIds.Shrub);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        int shrubVerts = 0;
        float shrubTop = 0;
        for (int v = 0; v < m.VertexCount; v++)
        {
            float x = m.Positions[v * 3], y = m.Positions[v * 3 + 1], z = m.Positions[v * 3 + 2];
            if (x is > 7.3f and < 9.7f && z is > 7.3f and < 9.7f && y >= 5) { shrubVerts++; shrubTop = System.Math.Max(shrubTop, y); }
        }
        Assert.True(shrubVerts >= 12 && shrubTop is >= 5 + ChunkMesher.ShrubMinHeight and <= 5 + ChunkMesher.ShrubMaxHeight + 1e-3f, $"Gebüsch: {shrubVerts} Ecken, Höhe {shrubTop - 5:0.00}");

        // Welterzeugung: Unterwuchs nach Wald, Wiese und Kälte
        (double Fern, double Shrub, double Flower, double Trees) Sample(TerrainGenerator g, bool forest)
        {
            int n = 0, ferns = 0, shrubs = 0, flowers = 0, trees = 0;
            for (int x = 0; x < 4096; x += 3)
            for (int z = 0; z < 4096; z += 3)
            {
                double f = g.Forest01(x, z);
                if (forest ? f < 0.8 : f > 0.2 || g.IsSteppe(x, z)) continue;
                int h = g.SurfaceHeight(x, z);
                if (h < WorldConstants.SeaLevel + 3) continue;
                n++;
                if (g.HasTree(x, z, h)) trees++;
                ushort id = g.Undergrowth(x, z, h, f - 0.5);
                if (id == BlockIds.Fern) ferns++;
                else if (id == BlockIds.Shrub) shrubs++;
                else if (id >= BlockIds.Flower0 && id < BlockIds.Flower0 + BlockIds.FlowerKinds) flowers++;
            }
            Assert.True(n > 500, $"genug Säulen ({n})");
            return ((double)ferns / n, (double)shrubs / n, (double)flowers / n, (double)trees / n);
        }
        var mild = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 12 };
        var cold = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -8 };
        var wood = Sample(mild, forest: true);
        var meadow = Sample(mild, forest: false);
        var frozen = Sample(cold, forest: true);
        Assert.True(wood.Fern > 0.06 && wood.Shrub > 0.025, $"Wald: {wood.Fern:P1} Farn, {wood.Shrub:P1} Gebüsch");
        // Neuer Wald: Jeder Baum hält Platz für seine Krone frei (vorher würfelte jede Säule für sich), und Sonnenlücken bleiben ganz ohne
        // Stamm. Es sind also weniger, aber größere Bäume: gemessen 3,0 % mit den gewachsenen Kronen, 3,3 % mit den einfachen davor.
        Assert.True(wood.Trees > 0.028, $"Wald: {wood.Trees:P1} Bäume");
        // Teil 27: Blumenfelder (vorher etwa 2–3 % der Wiese, jetzt um 10 %)
        Assert.True(meadow.Fern == 0 && meadow.Shrub < 0.01 && meadow.Flower > 0.03, $"Wiese: {meadow.Flower:P1} Blumen, {meadow.Fern:P1} Farn, {meadow.Shrub:P1} Gebüsch");
        Assert.True(frozen.Fern < wood.Fern * 0.5, $"Kälte: {frozen.Fern:P1} Farn statt {wood.Fern:P1}");
    }

    /// <summary>
    /// Grafik-Plan, Teil 29: Im Wald liegt Laubstreu (der Server schickt sie mit dem Klima der Säulen, Boden trägt sie statt der
    /// Wiesenfläche in der Kennung, Laub nicht), auf der Wiese keine. Im Wald wachsen Pilze, wenig hohes Gras und liegen mehr Steine.
    /// </summary>
    [Test]
    public static void ForestFloorLitterAndMushrooms()
    {
        var g = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 12 };
        int forestCols = 0, meadowCols = 0, shrooms = 0;
        double litterWood = 0, litterMeadow = 0;
        for (int x = 0; x < 4096; x += 3)
        for (int z = 0; z < 4096; z += 3)
        {
            double f = g.Forest01(x, z);
            bool wood = f > 0.85, open = f < 0.3 && !g.IsSteppe(x, z);
            if (!wood && !open) continue;
            int h = g.SurfaceHeight(x, z);
            if (h < WorldConstants.SeaLevel + 3) continue;
            ushort id = g.Undergrowth(x, z, h, f - 0.5);
            if (wood)
            {
                forestCols++;
                litterWood += g.ForestFloor(x, z);
                if (BlockIds.IsMushroom(id)) shrooms++;
            }
            else
            {
                meadowCols++;
                litterMeadow += g.ForestFloor(x, z);
                Assert.True(!BlockIds.IsMushroom(id), "keine Pilze auf der Wiese");
            }
        }
        Assert.True(forestCols > 500 && meadowCols > 500, $"genug Säulen ({forestCols} Wald, {meadowCols} Wiese)");
        Assert.True(litterWood / forestCols > 0.6, $"Wald: Laubstreu im Mittel {litterWood / forestCols:0.00}");
        Assert.True(litterMeadow / meadowCols < 0.05, $"Wiese: Laubstreu im Mittel {litterMeadow / meadowCols:0.00}");
        Assert.True(shrooms > forestCols * 0.003, $"Wald: {shrooms} Pilze auf {forestCols} Säulen");

        // Kennung: Boden mit Streu ab Stufe 32, Laub behält die Wiesenfläche; das Klima mit Streu kommt heil durchs Netz
        var climate = ColumnClimate.Build(0, 0, (_, _) => 12, (_, _) => 120, (x, _) => x < 8 ? 0 : 1);
        Assert.True(ColumnClimate.Litter(climate, 12, 3) > 0.99 && ColumnClimate.Litter(climate, 3, 3) == 0, "Streu zurück");
        int Level(float code) => (int)((code - 1) / ColumnClimate.PatchFactor);
        Assert.Equal(ColumnClimate.LitterLevel + 31, Level(ColumnClimate.Code(climate, 12, 3, false, 12, 3)), "Boden im Wald: volle Streu");
        Assert.True(Level(ColumnClimate.Code(climate, 12, 3, true, 12, 3)) is >= 1 and <= 31, "Laub: Wiesenfläche");
        Assert.True(Level(ColumnClimate.Code(climate, 3, 3, false, 3, 3)) is >= 1 and <= 31, "Wiese: Wiesenfläche");
        Assert.True(ColumnClimate.Code(climate, 12, 3, false, 12, 3) <= 1 << 24, "Kennung bleibt in einer float-Ecke genau");
        var chunk = new Chunk(new ChunkPos(0, 3, 0), BlockIds.Air) { Climate = climate };
        var back = (ChunkDataMsg)Protocol.Decode(Protocol.Encode(new ChunkDataMsg(chunk)).AsSpan(4));
        Assert.True(back.Chunk.Climate is { } c && c.AsSpan().SequenceEqual(climate), "Klima mit Streu im Netz unverändert");

        // Pilze: Pflanzen ohne Wind, mit eigener Zeichnung
        for (int i = 0; i < BlockIds.MushroomKinds; i++)
        {
            var def = BlockRegistry.Get((ushort)(BlockIds.Mushroom0 + i));
            Assert.True(def.Render == RenderKind.Plant && def.NeedsSupport && !def.Solid, $"{def.Name}: Pflanze am Boden");
            int seen = 0;
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
                if (TextureAtlas.PixelHi(BlockRegistry.TileMushroom0 + i, x, y).A > 0) seen++;
            Assert.True(seen > 60, $"{def.Name}: Zeichnung ({seen} Punkte)");
        }
        var map = Floor();
        map.SetBlock(new BlockPos(5, 101, 5), BlockIds.Mushroom0);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        Assert.True(m.Wind.All(w => w == 0), "Pilze stehen still");
    }

    /// <summary>
    /// Grafik-Plan, Teil 34: Die Seite einer einblockhohen Grasstufe (davor eins tiefer wieder Gras) ist ganz bewachsen; eine freie
    /// Seite ohne Gras darunter und die obere Seite einer zweiblockhohen Wand behalten die Grasseite mit Erde.
    /// </summary>
    [Test]
    public static void GrassBanksOnOneBlockSteps()
    {
        var map = Floor();
        ushort grass = Soil.Grass(Soil.DefaultTier), dirt = Soil.Dirt(Soil.DefaultTier);
        map.SetBlock(new BlockPos(5, 101, 5), dirt);
        map.SetBlock(new BlockPos(5, 102, 5), grass);
        map.SetBlock(new BlockPos(6, 101, 5), grass);    // eine Stufe tiefer Gras: Seite +x bewachsen
        map.SetBlock(new BlockPos(10, 101, 5), dirt);
        map.SetBlock(new BlockPos(10, 102, 5), dirt);
        map.SetBlock(new BlockPos(10, 103, 5), grass);
        map.SetBlock(new BlockPos(11, 101, 5), grass);   // Teil 36: zwei Blöcke tiefer: beide Seiten bewachsen
        for (int y = 101; y <= 103; y++) map.SetBlock(new BlockPos(15, y, 5), dirt);
        map.SetBlock(new BlockPos(15, 104, 5), grass);
        map.SetBlock(new BlockPos(16, 101, 5), grass);   // drei Blöcke tiefer: Wand bleibt Erde
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        var banks = new List<(float X, float Y, float Nx)>();
        for (int v = 0; v < m.VertexCount; v += 4)
            if ((int)m.Layers[v] == BlockRegistry.TileGrassBank)
            {
                banks.Add(((m.Positions[v * 3] + m.Positions[v * 3 + 6]) / 2, (m.Positions[v * 3 + 1] + m.Positions[v * 3 + 7]) / 2 + 96, m.Normals[v * 3]));
                // Teil 40: bewachsene Stufenseiten werden wie ein Hang beleuchtet (Normale schräg nach oben, kaum Seitenschatten)
                // Teil 42: jede bewachsene Seite färbt sich wie Gras, auch die der Erde unter einer zweiblockhohen Stufe (sonst rohes Hellgrün)
                Assert.True(m.Tints.Skip(v).Take(4).All(t => t > 0.5f), "Stufenseite färbt sich wie Gras");
                Assert.True(m.Normals[v * 3 + 1] > 0.7f && m.Shades.Skip(v).Take(4).Max() > 0.85f,
                    $"Stufenseite wie ein Hang beleuchtet (Normale oben {m.Normals[v * 3 + 1]}, Schatten {m.Shades.Skip(v).Take(4).Max()})");
            }
        banks.Sort((a, b) => (a.X, a.Y).CompareTo((b.X, b.Y)));
        Assert.Equal(3, banks.Count, "eine bewachsene Seite an der einblockhohen, zwei an der zweiblockhohen Stufe");
        Assert.True(banks[0].X == 6 && banks[0].Y == 102.5f && banks[0].Nx > 0.5f, $"an der Stufe ({banks[0].X}, {banks[0].Y})");
        Assert.True(banks[1].X == 11 && banks[1].Y == 102.5f && banks[2].X == 11 && banks[2].Y == 103.5f && banks[2].Nx > 0.5f,
            $"an der zweiblockhohen Stufe ({banks[1].X}, {banks[1].Y}) und ({banks[2].X}, {banks[2].Y})");
        Assert.Equal(3, TerrainGenerator.BareDrop, "Fels liegt erst ab drei Blöcken offen");
        int seen = 0, green = 0;
        long bankLight = 0, topLight = 0;
        for (int y = 0; y < TextureAtlas.TileSize; y++)
        for (int x = 0; x < TextureAtlas.TileSize; x++)
        {
            var p = TextureAtlas.PixelHi(BlockRegistry.TileGrassBank, x, y);
            var q = TextureAtlas.PixelHi(BlockRegistry.TileGrassTop, x, y);
            seen++;
            if (p.G > p.R + 15 && p.G > p.B + 15) green++;
            bankLight += p.R + p.G + p.B;
            topLight += q.R + q.G + q.B;
        }
        Assert.True(green > seen * 0.8, $"Stufenseite fast ganz grün ({green} von {seen})");
        // Teil 42: seit Teil 40 wird die Seite wie ein Hang beleuchtet, die Kachel darf nicht heller sein als die Oberseite
        Assert.True(bankLight < topLight, $"Stufenseite nicht heller als die Oberseite ({bankLight / seen} gegen {topLight / seen})");
    }

    /// <summary>
    /// Grafik-Plan, Teil 33: In einem geschlossenen Felsraum (kein Himmelslicht) zeigt ein Teil der Wände die Fleckkachel ihres Gesteins,
    /// außen am Licht keine. Kristalle stehen nur auf Fels oder hängen nur unter Fels, tief genug unter dem Gelände, Amethyst nur tief
    /// unter dem Meer; hängende Gruppen sind die stehenden gespiegelt, alle leuchten schwach.
    /// </summary>
    /// <summary>
    /// Grafik-Plan, Teil 42: Fels unter freiem Himmel trägt Moos (Seiten unter freien Absätzen meist, sonst in Gruppen), in einem
    /// geschlossenen Felsraum nicht. Das Moos färbt sich wie Gras; an Seiten sitzt es oben, auf Oberseiten deckt es den Fels fleckig.
    /// </summary>
    [Test]
    public static void MossOnRockUnderOpenSky()
    {
        var map = Floor();
        // Treppe aus Sandstein (jede Spalte einen Block höher) und daneben ein geschlossener Raum aus Stein
        for (int x = 0; x <= 20; x++)
        for (int z = 0; z <= 20; z++)
        for (int y = 101; y <= 101 + x / 2; y++)
            map.SetBlock(new BlockPos(x, y, z), BlockIds.Sandstone);
        for (int x = 30; x <= 44; x++)
        for (int y = 101; y <= 110; y++)
        for (int z = 0; z <= 14; z++)
            map.SetBlock(new BlockPos(x, y, z), x is >= 32 and <= 42 && y is >= 102 and <= 108 && z is >= 2 and <= 12 ? BlockIds.Air : BlockIds.Stone);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        int k = System.Array.IndexOf(BlockRegistry.StainedRocks, BlockIds.Sandstone);
        int mossTop = 0, mossSide = 0, plainSand = 0;
        var sideVariants = new System.Collections.Generic.HashSet<int>();
        var topVariants = new System.Collections.Generic.HashSet<int>();
        for (int v = 0; v < m.VertexCount; v += 4)
        {
            int layer = (int)m.Layers[v];
            float x = (m.Positions[v * 3] + m.Positions[v * 3 + 6]) / 2, y = (m.Positions[v * 3 + 1] + m.Positions[v * 3 + 7]) / 2 + 96;
            float z = (m.Positions[v * 3 + 2] + m.Positions[v * 3 + 8]) / 2;
            bool isMoss = layer >= BlockRegistry.TileMossSide0 && layer < BlockRegistry.TileWeathered0;
            int baseLayer = TextureAtlas.BaseTile(layer); // Teil 42, neunter Vergleich: je Block eine von drei Abwandlungen
            if (isMoss)
            {
                Assert.True(!(x is >= 32 and <= 43 && y is >= 102 and <= 109 && z is >= 2 and <= 13), $"kein Moos im geschlossenen Raum ({x}, {y}, {z})");
                Assert.True(m.Tints[v] > 0.5f, "Moos färbt sich wie Gras");
                if (baseLayer == BlockRegistry.TileMossTop0 + k) mossTop++;
                else if (baseLayer == BlockRegistry.TileMossSide0 + k) mossSide++;
                if (baseLayer == BlockRegistry.TileMossSide0 + k) sideVariants.Add(layer);
                if (baseLayer == BlockRegistry.TileMossTop0 + k) topVariants.Add(layer);
            }
            else if (baseLayer == BlockRegistry.TileWeathered0 + k) plainSand++;
            else Assert.True(TextureAtlas.BaseTile(layer) != BlockRegistry.TileSandstone || y < 101.5f, $"Sandstein unter freiem Himmel verwittert ({x}, {y})");
        }
        int all = mossTop + mossSide + plainSand;
        Assert.True(mossTop > 0 && mossSide > 0 && mossTop + mossSide > all * 0.25 && mossTop + mossSide < all * 0.85,
            $"Moos auf {mossTop} Ober- und {mossSide} Seitenflächen von {all}");

        // Neunter Vergleich: das Moos wiederholte sich als gleiche Zackenform von Block zu Block; jetzt mischen sich alle drei Abwandlungen
        Assert.Equal(BlockRegistry.MossVariants, sideVariants.Count, "alle Abwandlungen an Seiten");
        Assert.Equal(BlockRegistry.MossVariants, topVariants.Count, "alle Abwandlungen auf Oberseiten");

        static bool Green((byte R, byte G, byte B, byte A) p) => p.G > p.R + 15 && p.G > p.B + 15;
        int tile = TextureAtlas.TileSize * TextureAtlas.TileSize, row = TextureAtlas.TileSize * 6;
        var sideShapes = new System.Collections.Generic.List<string>();
        for (int vi = 0; vi < BlockRegistry.MossVariants; vi++)
        {
            int topGreen = 0, sideHigh = 0, sideLow = 0;
            var shape = new System.Text.StringBuilder();
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
            {
                if (Green(TextureAtlas.PixelHi(BlockRegistry.TileMossTop0 + vi * 6 + k, x, y))) topGreen++;
                bool side = Green(TextureAtlas.PixelHi(BlockRegistry.TileMossSide0 + vi * 6 + k, x, y));
                shape.Append(side ? '#' : '.');
                if (!side) continue;
                if (y < 6) sideHigh++;
                else if (y >= TextureAtlas.TileSize - 6) sideLow++;
            }
            sideShapes.Add(shape.ToString());
            Assert.True(topGreen > tile * 0.3 && topGreen < tile * 0.9, $"Oberseite {vi} fleckig bemoost ({topGreen} von {tile})");
            // Teil 42: oben in Bärten (nicht durchgehend), unten kaum
            Assert.True(sideHigh > row * 0.3 && sideHigh < row * 0.9 && sideLow < row * 0.25,
                $"Seite {vi} oben in Bärten bemoost ({sideHigh} von {row}), unten kaum ({sideLow})");
        }
        // die Moosbilder unterscheiden sich deutlich (nicht nur gespiegelt oder leicht verschoben)
        for (int a = 0; a < sideShapes.Count; a++)
        for (int b = a + 1; b < sideShapes.Count; b++)
        {
            int differ = 0;
            for (int i = 0; i < sideShapes[a].Length; i++) if (sideShapes[a][i] != sideShapes[b][i]) differ++;
            Assert.True(differ > tile * 0.12, $"Moosbild {a} und {b} verschieden ({differ} von {tile} Bildpunkten)");
        }
    }

    [Test]
    public static void CaveStainsAndCrystals()
    {
        var map = Floor();
        for (int x = 0; x <= 24; x++)
        for (int y = 101; y <= 112; y++)
        for (int z = 0; z <= 24; z++)
        {
            bool inside = x is >= 2 and <= 22 && y is >= 102 and <= 110 && z is >= 2 and <= 22;
            map.SetBlock(new BlockPos(x, y, z), inside ? BlockIds.Air : BlockIds.Stone);
        }
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        int stained = 0, stone = 0;
        for (int v = 0; v < m.VertexCount; v += 4)
        {
            int layer = (int)m.Layers[v];
            float x = (m.Positions[v * 3] + m.Positions[v * 3 + 6]) / 2, y = (m.Positions[v * 3 + 1] + m.Positions[v * 3 + 7]) / 2 + 96;
            float z = (m.Positions[v * 3 + 2] + m.Positions[v * 3 + 8]) / 2;
            bool room = x is >= 2 and <= 23 && y is >= 102 and <= 111 && z is >= 2 and <= 23;
            if (layer == BlockRegistry.TileStain0) { stained++; Assert.True(room, $"Flecken nur im Felsraum ({x}, {y}, {z})"); }
            else if (room && TextureAtlas.BaseTile(layer) == BlockRegistry.TileStone) stone++;
        }
        int faces = stained + stone;
        Assert.True(faces > 1000 && stained > faces * 0.05 && stained < faces * 0.35, $"Flecken an {stained} von {faces} Wandflächen");

        int seen = 0, diff = 0;
        for (int y = 0; y < TextureAtlas.TileSize; y++)
        for (int x = 0; x < TextureAtlas.TileSize; x++)
        {
            var a = TextureAtlas.PixelHi(BlockRegistry.TileStain0, x, y);
            var b = TextureAtlas.PixelHi(BlockRegistry.TileStone, x, y);
            if (System.Math.Abs(a.R - b.R) + System.Math.Abs(a.G - b.G) + System.Math.Abs(a.B - b.B) > 30) diff++;
            if (TextureAtlas.PixelHi(BlockRegistry.TileCrystalQuartz, x, y).A == 255 && TextureAtlas.PixelHi(BlockRegistry.TileCrystalAmethyst, x, y).A == 255) seen++;
        }
        Assert.True(diff > 500 && seen == TextureAtlas.TileSize * TextureAtlas.TileSize, $"Kacheln gezeichnet ({diff} Flecken, {seen} Kristallpunkte)");

        var gen = new TerrainGenerator(4711);
        int crystals = 0, hanging = 0, amethyst = 0;
        for (int i = 0; i < 900 && crystals < 60; i++)
        {
            int cx = i % 30, cz = i / 30, top = gen.SurfaceHeight(cx * 32 + 16, cz * 32 + 16);
            for (int cy = 1; (cy + 1) * 32 < top - TerrainGenerator.CrystalDepth; cy++)
            {
                var ch = gen.Generate(new ChunkPos(cx, cy, cz));
                for (int ly = 1; ly < 31; ly++)
                for (int lz = 0; lz < 32; lz++)
                for (int lx = 0; lx < 32; lx++)
                {
                    ushort id = ch.Get(lx, ly, lz);
                    if (!BlockIds.IsCrystal(id)) continue;
                    crystals++;
                    int wy = cy * 32 + ly;
                    bool hang = id is BlockIds.QuartzHanging or BlockIds.AmethystHanging;
                    if (hang) hanging++;
                    if (id is BlockIds.Amethyst or BlockIds.AmethystHanging) { amethyst++; Assert.True(wy < WorldConstants.SeaLevel - 16, $"Amethyst tief ({wy})"); }
                    Assert.True(BlockRegistry.IsRock(ch.Get(lx, hang ? ly + 1 : ly - 1, lz)), $"Kristall {BlockRegistry.Get(id).Name} bei {wy} sitzt am Fels");
                    Assert.True(wy <= gen.SurfaceHeight(cx * 32 + lx, cz * 32 + lz) - TerrainGenerator.CrystalDepth, "Kristalle tief genug");
                }
            }
        }
        Assert.True(crystals >= 60 && hanging > 0 && hanging < crystals, $"Kristalle in Höhlen ({crystals}, davon {hanging} hängend, {amethyst} Amethyst)");

        for (int v = 0; v < Models.CrystalVariants; v++)
        {
            var up = Models.Bounds(Models.Crystal(BlockIds.Quartz, v));
            var down = Models.Bounds(Models.Crystal(BlockIds.QuartzHanging, v));
            Assert.True(up.Y0 < 0.01f && up.Y1 is > 0.5f and < 1.2f, $"stehende Gruppe {v}: {up.Y0} bis {up.Y1}");
            Assert.True(System.Math.Abs(down.Y1 - (1 - up.Y0)) < 0.02f && System.Math.Abs(down.Y0 - (1 - up.Y1)) < 0.02f, $"hängende Gruppe {v} gespiegelt");
        }
        foreach (ushort id in new[] { BlockIds.Quartz, BlockIds.QuartzHanging, BlockIds.Amethyst, BlockIds.AmethystHanging })
            Assert.Equal(BlockRegistry.CrystalLight, BlockRegistry.Get(id).LightEmission, "Kristalle leuchten schwach");
    }

    /// <summary>
    /// Grafik-Plan, Teil 32: Ein freier Laubblock franst aus (Blattbüschel ragen über seine Seiten hinaus, hängen unter ihm herab und
    /// stehen über ihm auf), ein Laubblock mitten in der Krone bekommt keine; die Büschel schwingen wie Laub.
    /// </summary>
    [Test]
    public static void LeafTuftsAtOpenSides()
    {
        var map = Floor();
        map.SetBlock(new BlockPos(5, 110, 5), BlockIds.Leaves);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        float minX = 99, maxX = -99, minY = 999, maxY = -999;
        for (int i = 0; i < m.VertexCount; i++)
        {
            float x = m.Positions[i * 3], y = m.Positions[i * 3 + 1];
            if (y < 8) continue; // Boden (Ecken im Chunk, der bei 96 beginnt)
            minX = System.Math.Min(minX, x); maxX = System.Math.Max(maxX, x); minY = System.Math.Min(minY, y); maxY = System.Math.Max(maxY, y);
        }
        Assert.True(minX < 5 - ChunkMesher.TuftMinOut * 0.9f && maxX > 6 + ChunkMesher.TuftMinOut * 0.9f, $"Büschel zur Seite ({minX}, {maxX})");
        Assert.True(minY < 14 - ChunkMesher.TuftBelowMin * 0.9f && maxY > 15 + ChunkMesher.TuftAboveMin * 0.9f, $"Büschel unten und oben ({minY}, {maxY})");
        Assert.True(m.Wind.All(w => w == 0 || System.Math.Abs(w - ChunkMesher.LeafWind) < 1e-6f), "Büschel schwingen wie Laub");

        var cube = Floor();
        for (int x = 10; x < 13; x++)
        for (int y = 110; y < 113; y++)
        for (int z = 10; z < 13; z++)
            cube.SetBlock(new BlockPos(x, y, z), BlockIds.Leaves);
        var c = ChunkMesher.Build(cube, new ChunkPos(0, 3, 0)).Opaque;
        for (int i = 0; i < c.VertexCount; i++)
        {
            float x = c.Positions[i * 3], y = c.Positions[i * 3 + 1] + 96, z = c.Positions[i * 3 + 2];
            bool inside = x > 11.05f && x < 11.95f && y > 111.05f && y < 111.95f && z > 11.05f && z < 11.95f;
            Assert.True(!inside, $"kein Büschel im Innern der Krone ({x}, {y}, {z})");
        }
    }

    /// <summary>
    /// Grafik-Plan, Teil 31: In warmen, feuchten Gegenden wachsen Großblatt und Bromelien, im gemäßigten Wald nicht; unter den Kronen
    /// tropischer Bäume hängen Lianen, die oben am Laub oder an einer Liane hängen. Lianen schwingen wie Laub, die Kacheln sind gezeichnet.
    /// </summary>
    [Test]
    public static void TropicalPlantsAndVines()
    {
        Assert.True(TerrainGenerator.Tropic(28, 230) > 0.99 && TerrainGenerator.Tropic(12, 230) == 0 && TerrainGenerator.Tropic(28, 100) == 0, "Tropen: warm und feucht");
        (int Big, int Brom, int N) Count(TerrainGenerator g)
        {
            int big = 0, brom = 0, n = 0;
            for (int x = 0; x < 3000; x += 3)
            for (int z = 0; z < 3000; z += 3)
            {
                double f = g.Forest01(x, z);
                if (f < 0.85 || g.IsSteppe(x, z)) continue;
                int h = g.SurfaceHeight(x, z);
                if (h < WorldConstants.SeaLevel + 3) continue;
                n++;
                ushort id = g.Undergrowth(x, z, h, f - 0.5);
                if (id == BlockIds.BigLeaf) big++;
                else if (id == BlockIds.Bromeliad) brom++;
            }
            return (big, brom, n);
        }
        var hot = Count(new TerrainGenerator(4711) { MeanTemperature = (_, _) => 28 });
        var mild = Count(new TerrainGenerator(4711) { MeanTemperature = (_, _) => 12 });
        Assert.True(hot.N > 300 && mild.N > 300, $"genug Säulen ({hot.N}, {mild.N})");
        Assert.True(mild.Big == 0 && mild.Brom == 0, "gemäßigter Wald ohne Tropenpflanzen");
        // nur in den feuchten Teilen (Regen über 140) Tropen; dort Großblatt deutlich häufiger als Bromelien
        Assert.True(hot.Big > hot.N * 0.01 && hot.Brom > hot.N * 0.003 && hot.Big > hot.Brom, $"Tropenwald: {hot.Big} Großblatt, {hot.Brom} Bromelien auf {hot.N}");

        // Lianen in erzeugten Chunks eines warmen Walds: jede hängt an Laub, an Holz (ein Nachbarstamm wächst durch die Krone) oder an einer Liane
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 28 };
        int vines = 0;
        for (int cx = 0; cx < 40 && vines < 20; cx++)
        {
            int wx = cx * 97 + 16, wz = 3000 + cx * 53;
            if (gen.Forest01(wx, wz) < 0.85 || gen.Tropic(wx, wz, gen.SurfaceHeight(wx, wz)) < 0.5) continue;
            int cy = (gen.SurfaceHeight(wx, wz) + 4) >> 5;
            var map = new ChunkMap();
            for (int y = cy - 1; y <= cy + 1; y++) map.PutChunk(gen.Generate(new ChunkPos(wx >> 5, y, wz >> 5)));
            int x0 = (wx >> 5) * 32, z0 = (wz >> 5) * 32;
            for (int y = (cy - 1) * 32; y < (cy + 2) * 32 - 1; y++)
            for (int z = z0; z < z0 + 32; z++)
            for (int x = x0; x < x0 + 32; x++)
            {
                if (map.GetBlock(new BlockPos(x, y, z)) != BlockIds.Vine) continue;
                vines++;
                ushort above = map.GetBlock(new BlockPos(x, y + 1, z));
                Assert.True(above == BlockIds.Vine || BlockRegistry.Get(above).Material == BlockMaterial.Leaves || Trees.IsLog(above), $"Liane bei {x}, {y}, {z} hängt an {BlockRegistry.Get(above).Name}");
            }
        }
        Assert.True(vines >= 20, $"Lianen im Tropenwald ({vines})");

        foreach (int tile in new[] { BlockRegistry.TileBigLeaf, BlockRegistry.TileBromeliad, BlockRegistry.TileVine })
        {
            int seen = 0;
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
                if (TextureAtlas.PixelHi(tile, x, y).A > 0) seen++;
            Assert.True(seen > 80, $"Kachel {tile}: Zeichnung ({seen} Punkte)");
        }
        var floor = Floor();
        floor.SetBlock(new BlockPos(5, 104, 5), BlockIds.Vine);
        var m = ChunkMesher.Build(floor, new ChunkPos(0, 3, 0)).Opaque;
        Assert.True(m.Wind.Any(w => System.Math.Abs(w - ChunkMesher.LeafWind) < 1e-6f) && m.Wind.All(w => w == 0 || System.Math.Abs(w - ChunkMesher.LeafWind) < 1e-6f), "Liane schwingt wie Laub");
    }

    /// <summary>
    /// Grafik-Plan, Teil 30: Jede Krone trägt den Ton ihres Baums: Säulen am selben Stamm haben denselben Ton, verschiedene Bäume
    /// verschiedene, weit weg von Bäumen keinen. Laub bekommt ihn statt der Wiesenfläche in die Kennung, der Boden nicht.
    /// </summary>
    [Test]
    public static void TreeTonesPerCrown()
    {
        var g = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 12 };
        var seen = new HashSet<int>();
        int checkedTrees = 0, empty = 0, columns = 0;
        for (int cz = 0; cz < 12; cz++)
        for (int cx = 0; cx < 12; cx++)
        {
            var tones = g.TreeTones(cx, cz);
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
            {
                int wx = cx * 32 + x, wz = cz * 32 + z, tone = tones[z * 32 + x];
                columns++;
                if (tone == 0) empty++;
                Assert.True(tone <= 31, "Ton 0 bis 31");
                if (!g.HasTree(wx, wz, g.SurfaceHeight(wx, wz))) continue;
                // am Stamm selbst: Ton gesetzt, und der Nachbar trägt denselben, wenn kein anderer Stamm näher ist
                Assert.True(tone > 0, $"Stamm bei {wx}, {wz} hat einen Ton");
                seen.Add(tone);
                checkedTrees++;
                if (x < 31 && !g.HasTree(wx + 1, wz, g.SurfaceHeight(wx + 1, wz)) && !g.HasTree(wx + 2, wz, g.SurfaceHeight(wx + 2, wz))
                    && !g.HasTree(wx + 1, wz + 1, g.SurfaceHeight(wx + 1, wz + 1)) && !g.HasTree(wx + 1, wz - 1, g.SurfaceHeight(wx + 1, wz - 1)))
                    Assert.Equal(tone, (int)tones[z * 32 + x + 1], "Nachbarsäule gehört zur selben Krone");
            }
        }
        Assert.True(checkedTrees > 50, $"genug Bäume ({checkedTrees})");
        Assert.True(seen.Count >= 20, $"Bäume verschieden getönt ({seen.Count} Töne)");
        Assert.True(empty > columns / 20, $"weit weg von Bäumen kein Ton ({empty} von {columns})");

        var data = ColumnClimate.Build(0, 0, (_, _) => 12, (_, _) => 120, null, Enumerable.Repeat((byte)29, 32 * 32).ToArray());
        int Level(float code) => (int)((code - 1) / ColumnClimate.PatchFactor);
        Assert.Equal(29, Level(ColumnClimate.Code(data, 4, 4, true, 4, 4)), "Laub trägt den Ton seines Baums");
        Assert.Equal(ColumnClimate.Patch(4, 4), Level(ColumnClimate.Code(data, 4, 4, false, 4, 4)), "Boden behält die Wiesenfläche");
    }

    /// <summary>
    /// Grafik-Plan, Teil 17: Laubbäume tragen Äste aus Holz mit eigenen Laubballen und reichen weiter als früher (bis 5 Blöcke), alte
    /// Bäume sind höher und größer, alles Laub bleibt nah am Holz (zerfällt nicht). Kiefern wachsen in Etagen, unten breiter, mit
    /// kahlem Stamm. Himmelslicht fällt durch Laub gefiltert und darunter ohne Verlust bis zum Boden, auch wenn die Krone über dem
    /// berechneten Ausschnitt liegt.
    /// </summary>
    [Test]
    public static void TreesWithBranchesAndLightUnderCanopy()
    {
        int wide = 0;
        for (int i = 0; i < 40; i++)
        {
            int trunk = Trees.TrunkHeight(TreeKind.Oak, (ulong)i);
            var shape = Trees.Shape(TreeKind.Oak, trunk, (x, y, z) => Hashing.Unit(i, x, y, z)).ToList();
            var wood = shape.Where(b => Trees.IsLog(b.Id)).ToList();
            Assert.True(shape.Select(b => (b.Dx, b.Dy, b.Dz)).Distinct().Count() == shape.Count, "kein Block doppelt");
            Assert.True(wood.Count(b => b.Dx != 0 || b.Dz != 0) >= 6, $"Eiche {i}: Äste aus Holz ({wood.Count - trunk} Blöcke)");
            Assert.True(shape.All(b => System.Math.Abs(b.Dx) <= Trees.MaxReach && System.Math.Abs(b.Dz) <= Trees.MaxReach
                                       && b.Dy <= trunk - 1 + Trees.MaxAboveTop), "im Rand der Welterzeugung");
            Assert.True(shape.Where(b => Trees.IsLeaves(b.Id)).All(l => wood.Any(w => System.Math.Max(System.Math.Abs(l.Dx - w.Dx),
                System.Math.Max(System.Math.Abs(l.Dy - w.Dy), System.Math.Abs(l.Dz - w.Dz))) <= 4)), $"Eiche {i}: Laub nah am Holz");
            if (shape.Max(b => System.Math.Max(System.Math.Abs(b.Dx), System.Math.Abs(b.Dz))) >= 4) wide++;
        }
        Assert.True(wide >= 30, $"Kronen breiter als früher ({wide} von 40 reichen 4 Blöcke weit)");

        // seit dem neuen Wald ist ein alter Baum keine Laune des Würfels mehr, sondern der Wuchs
        TreePlan young = new(TreeKind.Oak, 0.5, 0), old = young with { Size = 1 };
        Assert.True(Trees.TrunkHeight(old) >= Trees.TrunkHeight(young) + 4, "alte Eiche höher");
        int Size(TreePlan p) => Trees.Shape(p, (_, _, _) => 0.5).Count;
        Assert.True(Size(old) > Size(young) * 1.5, "alte Eiche größer");

        int pineTrunk = Trees.TrunkHeight(TreeKind.Pine, 0);
        var pine = Trees.Shape(TreeKind.Pine, pineTrunk, (_, _, _) => 0.9).Where(b => Trees.IsLeaves(b.Id)).ToList();
        int Width(int dy) => pine.Where(b => b.Dy == dy).Select(b => System.Math.Max(System.Math.Abs(b.Dx), System.Math.Abs(b.Dz))).DefaultIfEmpty(-1).Max();
        int low = pine.Min(b => b.Dy);
        Assert.True(low >= pineTrunk / 3, $"Kiefer: unten kahler Stamm (Laub ab {low})");
        Assert.True(Width(low) >= 3 && Width(pine.Max(b => b.Dy)) == 0, "Kiefer: unten breit, oben spitz");
        Assert.True(Enumerable.Range(low, pine.Max(b => b.Dy) - low).Any(dy => Width(dy) < Width(dy - 1) && Width(dy) < Width(dy + 1)),
            "Kiefer: Etagen (eine Lage schmaler als beide Nachbarn)");

        // Licht: Boden bei y 96, drei Lagen Laub bei 110 bis 112 und noch eine hoch über dem Ausschnitt einer Abfrage
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        for (int x = 0; x <= 12; x++)
        for (int z = 0; z <= 12; z++)
        {
            for (int y = 110; y <= 112; y++) map.SetBlock(new BlockPos(x, y, z), BlockIds.Leaves);
            map.SetBlock(new BlockPos(x, 140, z), BlockIds.Leaves);
        }
        int expected = LightRegion.MaxLight - 4 * BlockDef.LeafOpacity;
        Assert.Equal(expected, LightRegion.At(map, 6, 97, 6).Sky, "am Boden unter dem Laub nur um das Laub gedämpft");
        Assert.Equal(expected, LightRegion.At(map, 6, 105, 6).Sky, "zwischen Stamm und Krone ebenso");
    }

    /// <summary>Grafik-Plan, Teil 15: Halme hängen an offenen Seiten eines Grasblocks über die Kante, nicht unter Schnee oder an verdeckten Seiten.</summary>
    [Test]
    public static void GrassFringeHangsOverOpenEdges()
    {
        // Kachel: oben fast voll, unten meist frei
        var rgba = TextureAtlas.BuildTileRgba(BlockRegistry.TileGrassFringe);
        int size = TextureAtlas.TileSize, topRow = 0, bottomRow = 0;
        for (int x = 0; x < size; x++)
        {
            if (rgba[(1 * size + x) * 4 + 3] >= 128) topRow++;
            if (rgba[((size - 2) * size + x) * 4 + 3] >= 128) bottomRow++;
        }
        Assert.True(topRow >= size * 0.75 && bottomRow <= size * 0.4, $"Halmkachel: oben {topRow}, unten {bottomRow} von {size} Pixeln");

        static (int Count, float Low, float Out, float Wind) Fringe(ChunkMap map)
        {
            var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
            int n = 0;
            float low = 99, outMax = 0, wind = 0;
            for (int v = 0; v < m.VertexCount; v++)
            {
                if ((int)m.Layers[v] != BlockRegistry.TileGrassFringe) continue;
                n++;
                float x = m.Positions[v * 3], y = m.Positions[v * 3 + 1], z = m.Positions[v * 3 + 2];
                low = System.Math.Min(low, y);
                outMax = System.Math.Max(outMax, System.Math.Max(System.Math.Max(8 - x, x - 9), System.Math.Max(8 - z, z - 9)));
                wind = System.Math.Max(wind, m.Wind[v]);
            }
            return (n, low, outMax, wind);
        }
        var map = Floor();
        map.SetBlock(new BlockPos(8, 101, 8), BlockIds.Grass);
        var all = Fringe(map);
        Assert.Equal(16, all.Count, "vier offene Seiten, je ein Streifen");
        Assert.True(all.Low >= 6 - ChunkMesher.FringeMaxLength - 1e-4 && all.Low <= 6 - ChunkMesher.FringeMinLength + 1e-4, $"hängt herab (bis {6 - all.Low:0.00})");
        Assert.True(all.Out is > 0.02f and <= ChunkMesher.FringeOut * 1.2f + 1e-4f, $"ragt hinaus ({all.Out:0.00})");
        Assert.True(System.Math.Abs(all.Wind - ChunkMesher.FringeWind) < 1e-4, "freier Rand schwingt");

        map.SetBlock(new BlockPos(9, 101, 8), BlockIds.Stone);
        Assert.Equal(12, Fringe(map).Count, "verdeckte Seite ohne Halme");
        map.SetBlock(new BlockPos(8, 102, 8), BlockIds.SnowLayer);
        Assert.Equal(0, Fringe(map).Count, "unter Schnee keine Halme");
        map.SetBlock(new BlockPos(8, 102, 8), BlockIds.Stone);
        Assert.Equal(0, Fringe(map).Count, "unter einem Block keine Halme");
    }
}
