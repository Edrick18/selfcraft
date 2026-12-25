using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class WorldTests
{
    [Test]
    public static void SetBlocksLoadsMissingChunks()
    {
        // Der Startpunkt liegt auf einer Chunk-Grenze: ein Block nebenan darf nicht still verloren gehen, nur weil sein Chunk noch fehlt
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            var (startX, startZ) = server.Generator.Start!.Value;
            var beside = new BlockPos(startX + 2, server.Generator.SurfaceHeight(startX, startZ) + 1, startZ - 1);
            server.SetBlocks((beside, BlockIds.Granite)); // noch kein Spieler da, also ist kein Chunk geladen
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(beside.Chunk), Pump, "Chunk");
            Assert.Eventually(() => a.World.GetBlock(beside) == BlockIds.Granite, Pump, "der Block ist da");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void ChunkStartsUniformAndExpandsOnChange()
    {
        var c = new Chunk(new ChunkPos(0, 0, 0));
        Assert.True(c.IsUniform, "neuer Chunk ist gleichförmig");
        c.Set(3, 4, 5, BlockIds.Stone);
        Assert.True(!c.IsUniform, "nach Änderung nicht mehr gleichförmig");
        Assert.Equal(BlockIds.Stone, c.Get(3, 4, 5), "gesetzter Block");
        Assert.Equal(BlockIds.Air, c.Get(5, 4, 3), "anderer Block");
        c.Set(3, 4, 5, BlockIds.Air);
        c.Compact();
        Assert.True(c.IsUniform, "nach Zurücksetzen wieder gleichförmig");
    }

    [Test]
    public static void ChunkSerializationRoundTrip()
    {
        var c = new Chunk(new ChunkPos(1, 2, 3), BlockIds.Stone);
        var uniform = Chunk.Deserialize(c.Pos, c.Serialize());
        Assert.True(uniform.IsUniform && uniform.UniformBlock == BlockIds.Stone, "gleichförmig bleibt gleichförmig");

        for (int i = 0; i < 32; i++) c.Set(i, i, 31 - i, (ushort)(i % BlockRegistry.Count));
        var copy = Chunk.Deserialize(c.Pos, c.Serialize());
        for (int i = 0; i < 32; i++)
            Assert.Equal(c.Get(i, i, 31 - i), copy.Get(i, i, 31 - i), $"Block {i}");
        Assert.Equal(c.Get(0, 31, 0), copy.Get(0, 31, 0), "unveränderter Block");
    }

    [Test]
    public static void TerrainIsDeterministic()
    {
        var a = new TerrainGenerator(12345);
        var b = new TerrainGenerator(12345);
        var other = new TerrainGenerator(999);
        var pos = a.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter).Chunk; // am Start liegt sicher Land mit Bewuchs; genau in der Weltmitte ist bei dieser Startzahl Meer
        var ca = a.Generate(pos);
        var cb = b.Generate(pos);
        var co = other.Generate(pos);
        bool differs = false;
        for (int y = 0; y < 32; y++)
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++)
        {
            if (ca.Get(x, y, z) != cb.Get(x, y, z)) throw new Exception("gleiche Startzahl, anderes Gelände");
            if (ca.Get(x, y, z) != co.Get(x, y, z)) differs = true;
        }
        Assert.True(differs, "andere Startzahl ergibt anderes Gelände");
    }

    [Test]
    public static void SoilFertilityFollowsMoistureWithRarePatches()
    {
        var gen = new Selfcraft.Core.Gen.TerrainGenerator(4711);
        var count = new int[Soil.Tiers];
        int land = 0;
        for (int z = -3000; z < 3000; z += 7)
        for (int x = -3000; x < 3000; x += 7)
        {
            int h = gen.SurfaceHeight(x, z);
            if (h <= WorldConstants.SeaLevel + 2) continue;
            count[gen.SoilTier(x, z, h)]++;
            land++;
        }
        string text = string.Join(", ", count.Select((c, t) => $"{Soil.Percent(t)} %: {100.0 * c / land:0.0} %"));
        Console.WriteLine($"        Böden: {text}");
        Assert.True(count.All(c => c > 0), "alle Stufen kommen vor");
        double rich = (double)count[4] / land, barren = (double)count[0] / land;
        Assert.True(rich is > 0.005 and < 0.06, $"100 % ist selten ({rich:P1})");
        Assert.True(barren < 0.3, $"karger Boden nicht überall ({barren:P1})");
        Assert.True(count[2] + count[3] > land / 3, "meist mittlere bis gute Erde");

        // 100 % liegt in Flecken: Nachbarn eines 100-%-Blocks sind oft auch 100 %.
        int richSeen = 0, richNext = 0;
        for (int z = -1500; z < 1500 && richSeen < 400; z += 3)
        for (int x = -1500; x < 1500 && richSeen < 400; x += 3)
        {
            int h = gen.SurfaceHeight(x, z);
            if (h <= WorldConstants.SeaLevel + 2 || gen.SoilTier(x, z, h) != 4) continue;
            richSeen++;
            if (gen.SoilTier(x + 1, z, gen.SurfaceHeight(x + 1, z)) == 4) richNext++;
        }
        Assert.True(richSeen > 20 && richNext > richSeen / 2, $"100 % in Flecken ({richNext} von {richSeen} Nachbarn auch 100 %)");
    }

    [Test]
    public static void TerrainHasSensibleLayers()
    {
        var gen = new TerrainGenerator(42);
        var spawn = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        Assert.True(spawn.Y > WorldConstants.SeaLevel, $"Startpunkt über dem Meer (y={spawn.Y})");

        var map = new ChunkMap();
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(gen.Generate(new ChunkPos(spawn.X >> 5, cy, spawn.Z >> 5)));

        Assert.Equal(BlockIds.Bedrock, map.GetBlock(spawn.X, 0, spawn.Z), "Grundfels ganz unten");
        ushort surface = map.GetBlock(spawn.X, spawn.Y - 1, spawn.Z);
        Assert.True(Soil.IsGrass(surface) || surface == BlockIds.Sand, $"Oberfläche Gras oder Sand, ist {BlockRegistry.Get(surface).Name}");
        Assert.Equal(BlockIds.Air, map.GetBlock(spawn.X, spawn.Y + 3, spawn.Z), "Luft über dem Startpunkt");
        Assert.Equal(BlockIds.Air, map.GetBlock(spawn.X, 250, spawn.Z), "Luft ganz oben");
    }

    [Test]
    public static void TerrainSpeedIsReasonable()
    {
        // Dieselben Säulen viermal, jedes Mal von vorn; es zählt der schnellste Durchgang: Der erste misst vor allem das Übersetzen des Programms, und auf einem
        // vollen Rechner bremst mal der eine, mal der andere
        double ms = double.MaxValue;
        for (int round = 0; round < 4; round++)
        {
            var gen = new TerrainGenerator(7);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int n = 0;
            for (int cx = 0; cx < 4; cx++)
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            {
                gen.Generate(new ChunkPos(16000 + cx, cy, 16000));
                n++;
            }
            ms = System.Math.Min(ms, sw.Elapsed.TotalMilliseconds / n);
        }
        Console.WriteLine($"        Gelände: {ms:0.0} ms je Chunk");
        Assert.True(ms < 30, $"Chunk-Erzeugung zu langsam: {ms:0.0} ms");
    }

    [Test]
    public static void RaycastFindsBlockAndFace()
    {
        var map = new ChunkMap();
        map.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
        map.SetBlock(new BlockPos(5, 5, 2), BlockIds.Stone);
        var hit = VoxelRaycast.Cast(map, new Vec3d(5.5, 5.5, 8.5), new Vec3d(0, 0, -1), 10, VoxelRaycast.IsSelectable);
        Assert.True(hit is not null, "Block wird getroffen");
        Assert.Equal(new BlockPos(5, 5, 2), hit!.Value.Block, "getroffener Block");
        Assert.Equal(new BlockPos(5, 5, 3), hit.Value.PlacePos, "Setzposition vor der Seite");
        var miss = VoxelRaycast.Cast(map, new Vec3d(5.5, 5.5, 8.5), new Vec3d(0, 0, 1), 10, VoxelRaycast.IsSelectable);
        Assert.True(miss is null, "in die andere Richtung nichts");
    }

    [Test]
    public static void PlayerFallsAndLandsOnGround()
    {
        var map = new ChunkMap();
        var floor = new Chunk(new ChunkPos(0, 0, 0));
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++)
            floor.Set(x, 9, z, BlockIds.Stone);
        map.PutChunk(floor);

        var body = new PlayerBody { Position = new Vec3d(10.5, 20, 10.5) };
        for (int i = 0; i < 200; i++) body.Step(map, new MoveInput(0, 0, false, false, false), 0.02);
        Assert.True(body.OnGround, "steht auf dem Boden");
        Assert.True(System.Math.Abs(body.Position.Y - 10) < 0.01, $"Füße auf Höhe 10, sind {body.Position.Y:0.000}");

        // Gegen eine Wand laufen
        map.SetBlock(new BlockPos(10, 10, 8), BlockIds.Stone);
        map.SetBlock(new BlockPos(10, 11, 8), BlockIds.Stone);
        for (int i = 0; i < 100; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 0.02);
        Assert.True(body.Position.Z >= 9 + PlayerBody.HalfWidth - 0.01, $"bleibt vor der Wand stehen (z={body.Position.Z:0.000})");
    }

    [Test]
    public static void MesherBuildsOnlyVisibleFaces()
    {
        var map = new ChunkMap();
        var c = new Chunk(new ChunkPos(0, 1, 0));
        c.Set(4, 4, 4, BlockIds.Stone);
        map.PutChunk(c);
        var single = ChunkMesher.Build(map, c.Pos);
        Assert.Equal(6 * 4, single.Opaque.VertexCount, "einzelner Block: sechs Flächen");
        Assert.Equal(6 * 6, single.Opaque.Indices.Count, "einzelner Block: zwölf Dreiecke");

        c.Set(5, 4, 4, BlockIds.Stone);
        var two = ChunkMesher.Build(map, c.Pos);
        Assert.Equal(10 * 4, two.Opaque.VertexCount, "zwei Blöcke nebeneinander: zehn Flächen");
    }

    [Test]
    public static void InventoryStacksAndOverflows()
    {
        var inv = new Inventory();
        Assert.Equal(0, inv.Add(BlockIds.Dirt, 100), "100 Erde passen");
        Assert.Equal(ItemStack.MaxStack, inv[0].Count, "erster Stapel voll");
        Assert.Equal(36, inv[1].Count, "Rest im zweiten Feld");
        Assert.Equal(BlockIds.Dirt, inv.TakeOne(1), "einen nehmen");
        Assert.Equal(35, inv[1].Count, "einer weniger");
        int rest = inv.Add(BlockIds.Stone, 64 * 40);
        Assert.Equal(64 * 32, rest, "was nicht passt, kommt zurück (zehn Felder ohne Tasche)");
        rest = Luggage.Pack().Add(BlockIds.Stone, 64 * 60);
        Assert.Equal(64 * 2, rest, "mit vier großen Rucksäcken sind es 58");
    }

    [Test]
    public static void TextureAtlasHasAllTiles()
    {
        for (int t = 0; t < BlockRegistry.TileCount; t++)
            Assert.Equal(TextureAtlas.TileSize * TextureAtlas.TileSize * 4, TextureAtlas.BuildTileRgba(t).Length, $"Größe der Kachel {t}");
        var (r, g, b) = TextureAtlas.AverageColor(BlockRegistry.TileGrassTop);
        Assert.True(g > r && g > b, "Gras ist grün");
    }

    /// <summary>
    /// Zwischen den Schilden und den neuen Materialien liegen Lager-, Rotor- und Ofenkacheln. Die Schildkacheln werden aus Modellen
    /// gezeichnet; reichte ihr Bereich bis zu den Materialien, wurden diese Kacheln zu leeren Schildern und die Blöcke durchsichtig.
    /// </summary>
    [Test]
    public static void TilesBehindTheShieldsAreNotEmpty()
    {
        for (int t = BlockRegistry.TileShields0 + Selfcraft.Core.Items.Shields.NewItems; t < BlockRegistry.TileMaterials0; t++)
        {
            int solid = 0;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    if (TextureAtlas.PixelHi(t, x, y).A >= 128) solid++;
            Assert.True(solid > 0, $"Kachel {t} ist leer");
        }
    }
}
