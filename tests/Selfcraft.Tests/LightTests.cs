using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class LightTests
{
    /// <summary>Eine flache Steinplatte auf Höhe 100 über vier Chunks, darüber Luft.</summary>
    internal static ChunkMap Floor()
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

    /// <summary>Nebenher gerechnet kommt an jeder Stelle dasselbe heraus wie sofort, auch dort, wo der Ausschnitt in Nachbarchunks reicht.</summary>
    [Test]
    public static void LightAskedLaterIsTheSame()
    {
        var map = Floor();
        map.SetBlock(new BlockPos(1, 101, 1), BlockIds.Torch);
        BlockPos[] places = [new(1, 102, 1), new(-3, 101, 31), new(14, 99, 14), new(31, 105, -1)];
        var later = LightRegion.AtLater(map, places).Result;
        for (int i = 0; i < places.Length; i++)
            Assert.Equal(LightRegion.At(map, places[i].X, places[i].Y, places[i].Z), later[i], $"Licht bei {places[i]}");
        Assert.True(later[0].Block > 0 && later[0].Sky == LightRegion.MaxLight, "über der Fackel unter freiem Himmel");
    }

    /// <summary>Auch nebenher gilt ein Dach weit oben (Höhle, hohe Halle): Gebraucht werden die Chunks bis zum Himmel, nicht nur die ringsum.</summary>
    [Test]
    public static void LightAskedLaterSeesTheRoofFarAbove()
    {
        var map = Floor();
        for (int x = -32; x < 64; x++)
        for (int z = -32; z < 64; z++)
            map.SetBlock(new BlockPos(x, 160, z), BlockIds.Stone);
        BlockPos[] places = [new(1, 102, 1), new(14, 101, 14)];
        var later = LightRegion.AtLater(map, places).Result;
        for (int i = 0; i < places.Length; i++)
        {
            Assert.Equal(0, LightRegion.At(map, places[i].X, places[i].Y, places[i].Z).Sky, $"unter dem Dach ist es dunkel bei {places[i]}");
            Assert.Equal(LightRegion.At(map, places[i].X, places[i].Y, places[i].Z), later[i], $"nebenher ebenso bei {places[i]}");
        }
    }

    /// <summary>Ausschnitte verwenden die Felder ihrer Vorgänger; davon darf nichts übrig bleiben, weder Blöcke noch Licht.</summary>
    [Test]
    public static void ReusedRegionsStartClean()
    {
        var map = Floor();
        for (int x = 0; x < 30; x += 3)
        for (int z = 0; z < 30; z += 3)
            map.SetBlock(new BlockPos(x, 101, z), BlockIds.Torch);
        const int n = 64;
        LightRegion Sky() => LightRegion.Compute(map, -16, 150, -16, n, n, n);
        LightRegion Ground() => LightRegion.Compute(map, -16, 80, -16, n, n, n);
        var (sky, ground) = (Sky(), Ground());
        Assert.True(sky.Blocks.All(b => b == BlockIds.Air), "oben ist nur Luft");
        for (int round = 0; round < 4; round++)
        {
            Ground().Recycle();
            var high = Sky();
            Assert.True(high.Blocks.AsSpan().SequenceEqual(sky.Blocks), "Blöcke des Vorgängers stehen noch in der Luft");
            Assert.True(high.Sky.AsSpan().SequenceEqual(sky.Sky) && high.Block.AsSpan().SequenceEqual(sky.Block), "Licht des Vorgängers");
            high.Recycle();
            var low = Ground();
            Assert.True(low.Blocks.AsSpan().SequenceEqual(ground.Blocks) && low.Sky.AsSpan().SequenceEqual(ground.Sky) && low.Block.AsSpan().SequenceEqual(ground.Block), "und umgekehrt");
        }
        // auch einzelne Stellen, wie sie die Spielregeln fragen
        for (int round = 0; round < 3; round++)
        {
            Assert.Equal((15, 0), LightRegion.At(map, 5, 140, 5), "hoch in der Luft");
            Assert.Equal((0, 0), LightRegion.At(map, 5, 60, 5), "tief im Stein");
        }
    }

    /// <summary>
    /// Was auf Regalen und am Boden liegt, nimmt sein Licht aus dem Ausschnitt, mit dem der Chunk gebaut wurde (DisplayRenderer), statt es je Stelle auszurechnen:
    /// Beides muss überall dasselbe sein, auch am Rand des Chunks und mit Lampen im Nachbarn.
    /// </summary>
    [Test]
    public static void TheLightOfAChunkFitsEveryPlaceInIt()
    {
        var map = Floor();
        for (int x = -6; x <= 40; x++)
        for (int z = -6; z <= 40; z++)
            if ((x + z) % 11 != 0) map.SetBlock(new BlockPos(x, 105, z), BlockIds.Stone); // löchriges Dach
        foreach (var (x, z) in ((int X, int Z)[])[(-3, 4), (10, 10), (31, 20), (34, 30)]) map.SetBlock(new BlockPos(x, 101, z), BlockIds.Torch);
        for (int x = 2; x < 30; x += 3) map.SetBlock(new BlockPos(x, 101, 15), (ushort)(GroundPiles.From + 7));
        var chunk = new BlockPos(0, 101, 0).Chunk;
        var built = Core.Meshing.ChunkMesher.Build(map, chunk).Light!;
        const int m = LightRegion.Margin, size = WorldConstants.ChunkSize + 2 * m;
        var asked = LightRegion.Compute(map, chunk.Origin.X - m, chunk.Origin.Y - m, chunk.Origin.Z - m, size, size, size);
        for (int x = 0; x < 32; x += x is 0 or 30 ? 1 : 5)
        for (int z = 0; z < 32; z += z is 0 or 30 ? 1 : 5)
        for (int y = 101; y <= 106; y += 2)
        {
            if (BlockRegistry.IsOpaque(map.GetBlock(x, y, z))) continue;
            var alone = LightRegion.At(map, x, y, z);
            Assert.Equal(alone, (built.SkyAt(x, y, z), built.BlockLightAt(x, y, z)), $"mit dem Netz bei {x}, {y}, {z}");
            Assert.Equal(alone, (asked.SkyAt(x, y, z), asked.BlockLightAt(x, y, z)), $"nebenher bei {x}, {y}, {z}");
        }
    }

    [Test]
    public static void SkyLightUnderOpenSkyAndRoof()
    {
        var map = Floor();
        Assert.Equal(15, LightRegion.At(map, 10, 101, 10).Sky, "unter freiem Himmel volles Licht");

        // Dach 9 × 9 auf Höhe 104 über (0..8, 0..8): Mitte ist 5 Schritte vom Rand entfernt.
        for (int x = 0; x <= 8; x++)
        for (int z = 0; z <= 8; z++)
            map.SetBlock(new BlockPos(x, 104, z), BlockIds.Stone);
        Assert.Equal(15 - 5, LightRegion.At(map, 4, 101, 4).Sky, "unter dem Dach dunkler, je weiter vom Rand");
        Assert.Equal(15 - 1, LightRegion.At(map, 8, 101, 4).Sky, "am Rand des Dachs fast hell");

        // Wände drumherum: geschlossener Raum ist völlig dunkel.
        for (int i = -1; i <= 9; i++)
        for (int y = 101; y <= 104; y++)
        {
            map.SetBlock(new BlockPos(i, y, -1), BlockIds.Stone);
            map.SetBlock(new BlockPos(i, y, 9), BlockIds.Stone);
            map.SetBlock(new BlockPos(-1, y, i), BlockIds.Stone);
            map.SetBlock(new BlockPos(9, y, i), BlockIds.Stone);
        }
        Assert.Equal(0, LightRegion.At(map, 4, 101, 4).Sky, "geschlossener Raum ohne Himmelslicht");

        // Fackel im Raum
        map.SetBlock(new BlockPos(4, 101, 4), BlockIds.Torch);
        Assert.Equal(14, LightRegion.At(map, 4, 101, 4).Block, "Fackel leuchtet mit 14");
        Assert.Equal(11, LightRegion.At(map, 7, 101, 4).Block, "drei Schritte weiter 11");
        Assert.Equal(0, LightRegion.At(map, 12, 101, 4).Block, "hinter der Wand kein Fackellicht");
    }

    [Test]
    public static void LeavesAndWaterDimLight()
    {
        var map = Floor();
        // Ein Laubdach 7 × 7 schwächt, lässt aber Licht durch.
        for (int x = 0; x <= 6; x++)
        for (int z = 0; z <= 6; z++)
            map.SetBlock(new BlockPos(x, 105, z), BlockIds.Leaves);
        int under = LightRegion.At(map, 3, 101, 3).Sky;
        Assert.True(under is > 8 and < 15, $"unter Laub halbschattig ({under})");

        // Wasserbecken: nach unten wird es dunkler.
        for (int y = 101; y <= 110; y++)
        for (int x = 20; x <= 30; x++)
        for (int z = 20; z <= 30; z++)
            map.SetBlock(new BlockPos(x, y, z), x == 20 || x == 30 || z == 20 || z == 30 ? BlockIds.Stone : BlockIds.Water);
        int top = LightRegion.At(map, 25, 110, 25).Sky, deep = LightRegion.At(map, 25, 103, 25).Sky;
        Assert.True(top > deep, $"im Wasser wird es mit der Tiefe dunkler ({top} oben, {deep} unten)");
    }

    [Test]
    public static void MeshLightMatchesAcrossChunkBorder()
    {
        // Licht über einer Chunkgrenze muss auf beiden Seiten gleich berechnet werden.
        var map = Floor();
        for (int x = 25; x <= 40; x++)
        for (int z = -10; z <= 20; z++)
            map.SetBlock(new BlockPos(x, 104, z), BlockIds.Stone);
        var left = LightRegion.At(map, 31, 101, 5);
        var right = LightRegion.At(map, 32, 101, 5);
        Assert.Equal(left.Sky - 1, right.Sky, "ein Schritt weiter ins Dunkle, ein Licht weniger");
    }

    [Test]
    public static void CalendarAndDaylight()
    {
        var cal = new GameCalendar(48, 9);
        cal.TotalDays = cal.StartTime;
        Assert.Equal("Mai", cal.MonthName, "Start im Mai");
        Assert.Equal(1, cal.DayOfMonth, "am ersten Tag");
        Assert.Equal("08:00", cal.ClockText, "um 8 Uhr");
        Assert.Equal(Season.Spring, cal.Season, "im Frühling");
        Assert.Equal(108, cal.DaysPerYear, "108 Tage im Jahr");

        cal.TotalDays += cal.DaysUntilHour(12);
        Assert.True(cal.Daylight > 0.99, $"mittags hell ({cal.Daylight:0.00})");
        cal.TotalDays += cal.DaysUntilHour(0);
        Assert.True(System.Math.Abs(cal.Daylight - GameCalendar.NightLight) < 0.01, $"um Mitternacht Mondlicht ({cal.Daylight:0.00})");

        // Ein Spieltag dauert 48 echte Minuten.
        Assert.True(System.Math.Abs(cal.DaysPerSecond * 48 * 60 - 1) < 1e-9, "48 Minuten je Tag");

        // Im Winter geht die Sonne später auf als im Sommer.
        var summer = new GameCalendar(48, 9) { TotalDays = 6 * 9 + 6.5 / 24 };
        var winter = new GameCalendar(48, 9) { TotalDays = 0 * 9 + 6.5 / 24 };
        Assert.True(summer.Daylight > winter.Daylight, $"halb sieben im Sommer heller als im Winter ({summer.Daylight:0.00} gegen {winter.Daylight:0.00})");
    }
    /// <summary>
    /// Modelle holen ihr Licht je Ecke wie volle Blöcke aus den Feldern, in die die Fläche zeigt (vorher bekam jede Seite das Licht des
    /// eigenen Felds). Eine Truhe neben einer Fackel: Jede Ecke nah am Blockrand hat das Mittel der Felder vor ihr (dazwischen bilinear),
    /// die abgewandte Seite ist dunkler als das Feld der Truhe selbst.
    /// </summary>
    [Test]
    public static void ModelFacesLitLikeFullBlocks()
    {
        var map = Floor();
        map.SetBlock(new BlockPos(4, 101, 4), BlockIds.Torch);
        map.SetBlock(new BlockPos(5, 101, 4), BlockIds.Chest);
        var m = Selfcraft.Core.Meshing.ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
        float own = LightRegion.At(map, 5, 101, 4).Block / 15f;
        foreach (int nx in new[] { 1, -1 })
        {
            // Lage im Chunk in Blöcken: der Block liegt bei x 5..6, y 5..6 (Welt 101), z 4..5; vor der Fläche das Feld bei x 6 bzw. 4
            float edge = nx > 0 ? 6 : 5;
            int front = nx > 0 ? 6 : 4;
            // wie ein voller Block: Mittel der Felder vor der Ecke, die Licht durchlassen
            float Corner(int y, int z) => new[] { (y - 1, z - 1), (y - 1, z), (y, z - 1), (y, z) }
                .Where(c => !BlockRegistry.IsOpaque(map.GetBlock(new BlockPos(front, 96 + c.Item1, c.Item2))))
                .Average(c => LightRegion.At(map, front, 96 + c.Item1, c.Item2).Block / 15f);
            float Expected(float y, float z)
            {
                float ty = System.Math.Clamp(y - 5, 0, 1), tz = System.Math.Clamp(z - 4, 0, 1);
                return (Corner(5, 4) * (1 - tz) + Corner(5, 5) * tz) * (1 - ty) + (Corner(6, 4) * (1 - tz) + Corner(6, 5) * tz) * ty;
            }
            var corners = Enumerable.Range(0, m.VertexCount)
                .Where(i => m.Normals[i * 3] == nx && System.MathF.Abs(m.Positions[i * 3] - edge) < 0.1f
                            && m.Positions[i * 3 + 1] >= 5 - 0.01f && m.Positions[i * 3 + 2] >= 4 - 0.01f && m.Positions[i * 3 + 2] <= 5.01f)
                .Select(i => (Y: m.Positions[i * 3 + 1], Z: m.Positions[i * 3 + 2], Light: m.BlockLight[i])).ToList();
            Assert.True(corners.Count >= 4, $"Truhe hat Flächen am Rand (Seite {nx})");
            float worst = corners.Max(c => System.MathF.Abs(c.Light - Expected(c.Y, c.Z)));
            Console.WriteLine($"        Seite {nx:+0;-0}: eigenes Feld {own:0.00}, Truhe im Mittel {corners.Average(c => c.Light):0.00}, "
                              + $"höchstens {worst:0.00} neben der Regel für volle Blöcke");
            Assert.True(worst <= 0.03f, $"Truhe auf Seite {nx} weicht um {worst:0.00} vom Licht eines vollen Blocks ab");
            if (nx > 0) Assert.True(corners.Max(c => c.Light) < own - 0.03f, "abgewandte Seite hat das Licht des ganzen Blocks");
        }
    }
}

public static class MesherSpeedTests
{
    [Test]
    public static void MeshingWithLightIsFastEnough()
    {
        var gen = new Selfcraft.Core.Gen.TerrainGenerator(20261202);
        var spawn = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        var center = spawn.Chunk;
        var map = new ChunkMap();
        for (int dx = -2; dx <= 2; dx++)
        for (int dz = -2; dz <= 2; dz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(gen.Generate(new ChunkPos(center.X + dx, cy, center.Z + dz)));

        // Alle Chunks der mittleren 3 × 3 Säulen, wie beim Laden.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int meshed = 0, faces = 0;
        for (int dx = -1; dx <= 1; dx++)
        for (int dz = -1; dz <= 1; dz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
        {
            var r = Selfcraft.Core.Meshing.ChunkMesher.Build(map, new ChunkPos(center.X + dx, cy, center.Z + dz));
            if (!r.IsEmpty) { meshed++; faces += r.Opaque.Indices.Count / 6; }
        }
        double ms = sw.Elapsed.TotalMilliseconds;
        Console.WriteLine($"        Flächenbau mit Licht: {ms / 72:0.0} ms je Chunk im Mittel, {meshed} von 72 mit Flächen, {faces} Flächen");
        Assert.True(ms / 72 < 40, $"Flächenbau zu langsam ({ms / 72:0.0} ms je Chunk)");
    }

}
