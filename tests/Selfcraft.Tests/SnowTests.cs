using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Weather: Schneeschichten, Wege, Schneeschaufel.</summary>
public static class SnowTests
{
    [Test]
    public static void LayersAndPathsKnowTheirNumbers()
    {
        for (int n = 1; n <= SnowLayers.Max; n++)
        {
            ushort id = SnowLayers.Block(n);
            var def = BlockRegistry.Get(id);
            Assert.True(SnowLayers.Of(id) == n && !def.Solid && def.Replaceable && def.NeedsSupport, $"{n} Schichten");
            Assert.True(Models.Block(id) is [{ } box] && box.Y1 == n * 2, $"{n} Schichten sind {n * 2} Pixel hoch");
            Assert.True(Weather.Buries(BlockIds.TallGrass, BlockIds.Dirt) && !Weather.HoldsSnow(id), "auf Schnee legt sich kein zweiter Block Schnee");
        }
        Assert.True(SnowLayers.Block(0) == BlockIds.Air && SnowLayers.Block(SnowLayers.Full) == SnowLayers.SnowBlock && BlockRegistry.Get(SnowLayers.SnowBlock).Solid,
            "acht Schichten sind ein Schneeblock");
        Assert.True(!Weather.Buries(BlockIds.Blaze, BlockIds.Stone) && Weather.Buries(BlockIds.TallGrass, BlockIds.Stone), "Schnee deckt Gras zu, kein Feuer");
        Assert.True(SnowLayers.Cap(BlockIds.Stone) == 3 && SnowLayers.Cap(BlockIds.Leaves) == 1, "auf Laub nur eine");
        Assert.True(Footing.PaceOf(Paths.Stone) == 1.3 && Footing.PaceOf(Paths.Wood(0)) == 1.12 && Footing.PaceOf(SnowLayers.Block(3)) == 0.85, "Tempo wie in Vintage Story");
        int material = Array.FindIndex(Shapes.Materials, m => m.Block == Paths.Stone);
        Assert.True(material >= 0 && Footing.PaceOf(Shapes.Stair(material)) == 1.3 && Footing.PaceOf(Shapes.Slab(material)) == 1.3, "Treppen und Halbblöcke daraus sind Weg");
        Assert.True(BlockRegistry.Get(Shapes.Stair(material)).Name.Contains("Steinweg"), "Treppe heißt nach dem Weg");

        foreach (int w in Enumerable.Range(0, Paths.Woods).Append(WoodVariants.Aged))
        {
            ushort path = Paths.Wood(w);
            Assert.True(Models.Block(path) is [{ Y1: 1, X1: 16 }] && Models.Tool(path) is null && ItemRegistry.Tool(path) is null,
                $"Holzweg {w} ({path}) ist eine Bohlenlage: {string.Join(";", Models.Block(path)!.Select(b => $"{b.Tile} {b.X0},{b.Y0},{b.Z0}-{b.X1},{b.Y1},{b.Z1}"))}; Werkzeugform {Models.Tool(path)?.Count}; Schaufel {WeatherPack.Shovel}");
        }
        ushort wood = Paths.Wood(3);
        bool Listed(ushort id) => ItemCatalog.Listed.Any(d => d.Id == id);
        Assert.True(Paths.Turned(wood, 1) == Paths.Wood(3, true) && Paths.Turned(wood, 0) == wood && !Listed(Paths.Wood(3, true)), "Bohlen quer zum Blick, ein Gegenstand");
        Assert.True(!Listed(SnowLayers.Block(4)) && Listed(SnowLayers.SnowBlock) && Listed(Paths.Stone) && Listed(Paths.Wood(3)), "im Katalog nur, was man haben kann");
    }

    [Test]
    public static void TheShovelPicturePaintsOverNoBlock()
    {
        int picture = ItemRegistry.Get(WeatherPack.Shovel).Tile;
        Assert.True(BlockRegistry.All.All(b => b.TileTop != picture && b.TileSide != picture && b.TileBottom != picture), "die Schaufel hat eine eigene Kachel");
        int clear = 0, painted = 0, holes = 0;
        for (int y = 0; y < TextureAtlas.TileSize; y++)
        for (int x = 0; x < TextureAtlas.TileSize; x++)
        {
            if (TextureAtlas.PixelHi(picture, x, y).A == 0) clear++; else painted++;
            if (TextureAtlas.PixelHi(BlockRegistry.TilePlanks, x, y).A != 255) holes++;
        }
        Assert.True(clear > 0 && painted > 60, $"auf der eigenen Kachel steht eine Schaufel ({painted} Bildpunkte)");
        Assert.True(holes == 0, "Bretter bleiben Bretter");
    }

    [Test]
    public static void SnowDropsNeedTheShovelAndTheSnowShovelRecipes()
    {
        var rng = new Random(1);
        var shovel = ItemRegistry.Tool(WeatherPack.Shovel)!;
        var spade = new ToolInfo(ToolKind.Shovel, 1, 100, 1);
        Assert.True(BlockDrops.Roll(SnowLayers.Block(3), null, rng).Count == 0 && BlockDrops.Roll(SnowLayers.Block(3), spade, rng) is [{ Id: ItemIds.Snow, Count: 3 }],
            "drei Schichten geben drei Schnee, ohne Schaufel nichts");
        Assert.True(BlockDrops.Roll(SnowLayers.SnowBlock, null, rng) is [{ Id: SnowLayers.SnowBlock }] && BlockDrops.Roll(SnowLayers.SnowBlock, spade, rng) is [{ Id: ItemIds.Snow, Count: 8 }],
            "der Schneeblock bleibt von Hand ein Block");
        Assert.True(shovel.Kind == WeatherPack.ShovelKind && BlockDrops.Suits(BlockRegistry.Get(BlockIds.SnowLayer), shovel)
            && !BlockDrops.Suits(BlockRegistry.Get(BlockIds.Dirt), shovel), "die Schneeschaufel passt nur zu Schnee");

        ushort board = ItemIds.Board0;
        var grid = new ItemStack[9];
        foreach (int i in new[] { 1, 4, 6, 7, 8 }) grid[i] = new ItemStack(board, 1);
        Assert.True(Recipes.Match(grid) is { Id: WeatherPack.ShovelRecipe }, "Schneeschaufel aus fünf Brettern");
        grid = new ItemStack[9];
        grid[0] = new ItemStack(ItemIds.StoneChunk, 4);
        grid[3] = new ItemStack(BlockIds.Dirt, 1);
        Assert.True(Recipes.Match(grid) is { Id: WeatherPack.StonePathRecipe, Output.Id: Paths.Stone }, "Steinweg aus vier Steinen und Erde");
        grid = new ItemStack[9];
        grid[0] = new ItemStack(Boards.SawOf(Metal.Copper), 1);
        grid[1] = new ItemStack((ushort)(board + 1), 2);
        Assert.True(Recipes.Match(grid) is { } made && made.Output.Id == Paths.Wood(1) && made.Output.Count == 1, "Holzweg aus Birkenbrettern mit der Säge");
        grid[1] = new ItemStack(ItemIds.OldBoard0, 2);
        Assert.Equal(new ItemStack(Paths.Wood(WoodVariants.Aged), 1), Recipes.Match(grid)?.Output ?? default, "und aus alten Brettern");
        grid[1] = new ItemStack(ItemIds.OldBoard0 + 1, 2);
        Assert.True(Recipes.Match(grid) is null, "uralte Bretter taugen dafür nicht");
    }

    /// <summary>Boden aus <paramref name="ground"/> auf y = 99, darauf <paramref name="cover"/>.</summary>
    private static ChunkMap Field(ushort ground, ushort cover)
    {
        var map = new ChunkMap();
        for (int c = 0; c < 9 * WorldConstants.ChunkColumnHeight; c++) map.PutChunk(new Chunk(new ChunkPos(c % 3 - 1, c / 9, c / 3 % 3 - 1), BlockIds.Air));
        for (int x = -32; x < 64; x++)
        for (int z = -32; z < 64; z++)
        {
            map.SetBlock(new BlockPos(x, 99, z), ground);
            if (cover != BlockIds.Air) map.SetBlock(new BlockPos(x, 100, z), cover);
        }
        return map;
    }

    [Test]
    public static void SnowSlowsAndPathsSpeedUpWalking()
    {
        double Walked(ushort ground, ushort cover)
        {
            var map = Field(ground, cover);
            var body = new PlayerBody { Position = new Vec3d(8.5, 100, 40.5) };
            var walk = new MoveInput(1, 0, false, false, false);
            for (int i = 0; i < 90; i++) body.Step(map, walk, 1.0 / 60);
            var from = body.Position;
            for (int i = 0; i < 120; i++) body.Step(map, walk, 1.0 / 60);
            var d = body.Position - from;
            return System.Math.Sqrt(d.X * d.X + d.Z * d.Z);
        }
        double bare = Walked(BlockIds.Stone, BlockIds.Air);
        double one = Walked(BlockIds.Stone, SnowLayers.Block(1)) / bare, three = Walked(BlockIds.Stone, SnowLayers.Block(3)) / bare;
        double stone = Walked(Paths.Stone, BlockIds.Air) / bare, planks = Walked(BlockIds.Stone, Paths.Wood(0)) / bare;
        Assert.True(System.Math.Abs(one - 0.95) < 0.02 && System.Math.Abs(three - 0.85) < 0.02, $"Schnee bremst ({one:0.000}, {three:0.000})");
        Assert.True(System.Math.Abs(stone - 1.3) < 0.03 && System.Math.Abs(planks - 1.12) < 0.02, $"Wege beschleunigen ({stone:0.000}, {planks:0.000})");
    }

    [Test]
    public static void SnowCostsTheMeshHardlyMoreThanBareGround()
    {
        int Vertices(ushort cover) => ChunkMesher.Build(Field(BlockIds.Stone, cover), new ChunkPos(0, 3, 0)).Opaque.VertexCount;
        int bare = Vertices(BlockIds.Air);
        foreach (int layers in new[] { 1, 3 })
        {
            int snowy = Vertices(SnowLayers.Block(layers));
            Assert.True(snowy <= bare + bare / 20, $"{layers} Schichten: {snowy} Ecken, ohne Schnee {bare}");
        }
    }

    private static GameServer Start(string dir)
    {
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
            Admins = ["Anna"], SpawnCreatures = false,
        });
        server.Start();
        return server;
    }

    [Test]
    public static void SnowGrowsMeltsAndTheShovelPushesIt()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            BlockPos spot, grass, leaf, keep;
            using (var server = Start(dir))
            {
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                // Eine steinerne Fläche mit freiem Himmel rund um den Spieler
                var floor = new List<(BlockPos, ushort)>();
                for (int x = -5; x <= 5; x++)
                for (int z = -5; z <= 5; z++)
                {
                    floor.Add((feet.Offset(x, -1, z), BlockIds.Stone));
                    for (int y = 0; y <= 40; y++) floor.Add((feet.Offset(x, y, z), BlockIds.Air));
                }
                server.SetBlocks([.. floor]);
                spot = feet.Offset(3, 0, 3);
                grass = feet.Offset(-3, 0, 3);
                leaf = feet.Offset(-3, 1, -3);
                keep = feet.Offset(3, 0, -3);
                server.SetBlocks((grass, BlockIds.TallGrass), (grass.Offset(0, -1, 0), BlockIds.Grass), (leaf.Offset(0, -1, 0), BlockIds.Leaves),
                    (keep.Offset(0, -1, 0), BlockIds.Grass), (keep, BlockIds.TallGrass));
                Assert.Eventually(() => a.World.GetBlock(grass) == BlockIds.TallGrass && a.World.GetBlock(leaf.Offset(0, -1, 0)) == BlockIds.Leaves, Pump, "Boden steht");

                server.AirTemperatureForTest = -6;
                a.SendChat("/wetter regen");
                Assert.Eventually(() => a.Weather.Precipitation > 0, Pump, "es schneit");
                for (int layers = 1; layers <= 4; layers++)
                {
                    server.SettleSnowForTest(feet, 5);
                    int want = System.Math.Min(layers, 3);
                    Assert.Eventually(() => a.World.GetBlock(spot) == SnowLayers.Block(want), Pump, $"nach {layers} Güssen {want} Schichten");
                }
                Assert.True(a.World.GetBlock(grass) == SnowLayers.Block(3) && a.World.GetBlock(leaf) == BlockIds.SnowLayer, "Gras ist zugedeckt, auf Laub eine Schicht");

                server.AirTemperatureForTest = 10;
                a.SendChat("/wetter klar");
                Assert.Eventually(() => a.Weather.Precipitation == 0, Pump, "klar");
                server.SettleSnowForTest(feet, 5);
                Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.Air && a.World.GetBlock(grass) == BlockIds.TallGrass, Pump, "getaut, das Gras ist wieder da");
                server.AirTemperatureForTest = -6;

                // Schieben: Der Spieler schaut nach Norden (Gier 0), der Schnee wandert einen Block dorthin
                var (dx, dz) = Facings.Dir(Doors.FacingFromYaw(0));
                var from = feet.Offset(1, 0, 0);
                var to = from.Offset(dx, 0, dz);
                server.SetSlotForTest("Anna", 0, new ItemStack(WeatherPack.Shovel, 1));
                server.SetBlocks((from, SnowLayers.Block(3)), (to, BlockIds.TallGrass), (to.Offset(0, -1, 0), BlockIds.Grass));
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == WeatherPack.Shovel && a.World.GetBlock(from) == SnowLayers.Block(3), Pump, "bereit zum Schieben");
                a.SendMove(a.StartPosition, 0, 0);
                a.UseBlock(from);
                Assert.Eventually(() => a.World.GetBlock(from) == BlockIds.Air && a.World.GetBlock(to) == SnowLayers.Block(3), Pump, "Rechtsklick schiebt drei Schichten");
                Assert.Eventually(() => a.Inventory[0].Data > 0, Pump, "die Schaufel nutzt sich ab");

                // Abbauen mit der Schaufel schiebt auch: zurück auf sechs Schichten häufen gibt einen Schneeblock
                var on = to.Offset(dx, 0, dz);
                server.SetBlocks((on, SnowLayers.Block(6)));
                Assert.Eventually(() => a.World.GetBlock(on) == SnowLayers.Block(6), Pump, "sechs Schichten dahinter");
                a.RequestBreak(to);
                Assert.Eventually(() => a.World.GetBlock(on) == SnowLayers.SnowBlock && SnowLayers.Of(a.World.GetBlock(to)) == 0, Pump, "Schneeblock, der Rest weicht aus");
                int around = new[] { on.Offset(-dz, 0, dx), on.Offset(dz, 0, -dx) }.Sum(p => SnowLayers.Of(a.World.GetBlock(p)));
                Assert.True(around == 1, $"eine Schicht ist zur Seite ({around})");
                Assert.True(a.World.GetBlock(to) == BlockIds.TallGrass, "was unter dem Schnee lag, steht wieder da");

                // Schneeblock abbauen: mit der Hand bleibt er ein Block, der Schnee darunter ist längst fort
                // Für das Neuladen: Schnee über Gras, und eine Stelle zum Speichern
                server.SetBlocks((keep, BlockIds.TallGrass));
                Assert.Eventually(() => a.World.GetBlock(keep) == BlockIds.TallGrass, Pump, "Gras");
                a.SendChat("/wetter regen");
                Assert.Eventually(() => a.Weather.Precipitation > 0, Pump, "es schneit wieder");
                server.SettleSnowForTest(keep, 0);
                Assert.Eventually(() => a.World.GetBlock(keep) == BlockIds.SnowLayer, Pump, "zugedeckt");

                // Wird ein Block in den Schnee gesetzt, ist das Gras darunter fort und kommt nicht später aus einem Schneeblock wieder
                var gone = feet.Offset(0, 0, 3);
                server.SetBlocks((gone.Offset(0, -1, 0), BlockIds.Grass), (gone, BlockIds.TallGrass));
                server.SettleSnowForTest(gone, 0);
                Assert.Eventually(() => a.World.GetBlock(gone) == BlockIds.SnowLayer, Pump, "auch hier zugedeckt");
                server.SetBlocks((gone, BlockIds.Stone));
                server.SetBlocks((gone, SnowLayers.SnowBlock));
                Assert.Eventually(() => a.World.GetBlock(gone) == SnowLayers.SnowBlock, Pump, "Schneeblock an der Stelle");
                a.RequestBreak(gone);
                Assert.Eventually(() => a.World.GetBlock(gone) != SnowLayers.SnowBlock, Pump, "abgebaut");
                Assert.True(a.World.GetBlock(gone) == BlockIds.Air, $"kein Gras aus dem Nichts ({a.World.GetBlock(gone)})");
                server.SetBlocks((spot, SnowLayers.Block(5)));
                Assert.Eventually(() => a.World.GetBlock(spot) == SnowLayers.Block(5), Pump, "fünf Schichten");
            }

            // Neu geladen und warm: Was niemand mehr anschneit, taut beim Laden, und das Gras kommt wieder
            using (var server = new GameServer(new ServerOptions
                   { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false }))
            {
                server.AirTemperatureForTest = 15;
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(keep.Chunk) && a.World.HasChunk(spot.Chunk), Pump, "Chunks");
                Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.Air && a.World.GetBlock(keep) == BlockIds.TallGrass, Pump,
                    "getaut, das Gras aus dem Spielstand ist wieder da");
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); }
            catch (IOException) { }
        }
    }
}
