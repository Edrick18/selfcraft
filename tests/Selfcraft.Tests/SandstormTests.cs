using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Sandsturm (Paket Weather): wo und wie oft er weht, was gegen ihn hilft, Sandlagen und Besen.</summary>
public static class SandstormTests
{
    private const int C = WorldConstants.WorldCenter;

    [Test]
    public static void OnlyDryWarmLandHasThem()
    {
        var climate = new Climate(4711, new WorldSettings(), C);
        var gen = new TerrainGenerator(4711) { MeanTemperature = climate.MeanTemperature };
        var field = new WeatherField(WeatherField.SeedOf(4711));
        var share = new Dictionary<ClimateZone, (int Storm, int Rain, int All)>();
        for (int z = C - 9000; z <= C + 9000; z += 600)
        for (int x = C - 3000; x <= C + 3000; x += 1500)
        {
            var g = gen.GroundAt(x, z);
            if (g.Flooded) continue;
            var zone = gen.ZoneAt(x, z);
            double rain = gen.Rain(x, z, g.Height) / 255, mean = climate.MeanTemperature(x, z);
            var (storm, wet, all) = share.GetValueOrDefault(zone);
            for (int k = 0; k < 1500; k++)
            {
                var w = Weather.At(field, x, z, 40 + k * 0.13, rain, mean + 4, WeatherForce.None, true);
                Assert.True(!w.Sandstorm || w.Precipitation < 0.5f, "im Sandsturm regnet es nicht stark");
                all++;
                if (w.Sandstorm) storm++;
                if (w.Raining) wet++;
            }
            share[zone] = (storm, wet, all);
        }
        string found = string.Join(", ", share.Select(p => $"{p.Key} {100.0 * p.Value.Storm / p.Value.All:0.0} % (Regen {100.0 * p.Value.Rain / p.Value.All:0.0} %)"));
        double Of(ClimateZone z) => share.TryGetValue(z, out var s) ? (double)s.Storm / s.All : 0;
        Assert.True(Of(ClimateZone.Desert) is > 0.02 and < 0.09, "Wüste: " + found);
        Assert.True(Of(ClimateZone.Temperate) < 0.005 && Of(ClimateZone.Tundra) == 0 && Of(ClimateZone.Firn) == 0, "anderswo nicht: " + found);
        Assert.True(Of(ClimateZone.Savanna) < Of(ClimateZone.Desert), "in der Steppe seltener: " + found);
        field.Dusty = false;
        for (int k = 0; k < 3000; k++) Assert.True(Weather.At(field, C, C, 40 + k * 0.1, 0.05, 30, WeatherForce.None, true).Dust == 0, "die Weltregel stellt ihn ab");
    }

    [Test]
    public static void ItArrivesSteeplyAndTravelsInTheMessage()
    {
        Assert.Equal(0f, Weather.DustIn(Weather.DustFront, 0.1, 30), "davor klar");
        Assert.True(Weather.DustIn(Weather.DustFrontFull, 0.1, 30) > 0.9f, "dahinter dicht");
        Assert.Equal(0f, Weather.DustIn(0.9, 0.1, 2), "nicht im Frost");
        Assert.Equal(0f, Weather.DustIn(0.9, 0.5, 30), "nicht im feuchten Land");
        var field = new WeatherField(7);
        Assert.True(Weather.At(field, 0, 0, 1, 0.1, 28, WeatherForce.Sandstorm, false) is { Sandstorm: true, Precipitation: 0 }, "erzwungen");
        Assert.True(Weather.At(field, 0, 0, 1, 0.6, 28, WeatherForce.Sandstorm, false) is { Dust: 0 }, "auch erzwungen nur, wo es trocken ist");
        var msg = WeatherMsg.From(new WeatherState(0, false, false, 0, 0, 0.1f, 0.8f), true, WeatherForce.Sandstorm, 0) with { Latitude = 97 };
        var back = (WeatherMsg)Protocol.Decode(Protocol.Encode(msg).AsSpan(4));
        Assert.Equal(msg, back, "kommt an, wie sie abging");
        Assert.True(back.State.Sandstorm && back.Force == WeatherForce.Sandstorm && back.Latitude == 97, "Staub, Befehl und Breite");
        Assert.Equal("Sandsturm", InfoBoard.Sky(back.State).Text, "steht auf der Info-Tafel");
    }

    [Test]
    public static void ClothGogglesAndWallsHelp()
    {
        ItemStack S(ushort id) => new(id, 1);
        Assert.True(Sandstorms.CoversMouth([S(ItemIds.FaceCloth)]) && Sandstorms.CoversMouth([S(Wardrobe.Of("wool_mask"))]) && Sandstorms.CoversMouth([S(Wardrobe.Of("neckerchief"))]), "Tücher");
        Assert.True(!Sandstorms.CoversMouth([S(SkyIds.SandGoggles), default]) && Sandstorms.CoversEyes([S(SkyIds.SandGoggles)]) && !Sandstorms.CoversEyes([S(ItemIds.FaceCloth)]), "Brille für die Augen");
        Assert.True(ArmorRules.SlotOf(SkyIds.SandGoggles) == Garments.FaceSlot, "die Brille kommt ins Gesicht");
        var south = new Wind(Math.PI, 1); // weht nach +Z
        Assert.True(Sandstorms.Pace(1, south, 0, 1, false) > 0.999 && Math.Abs(Sandstorms.Pace(1, south, 0, -1, false) - (1 - Sandstorms.Headwind)) < 1e-6, "nur gegen den Wind");
        Assert.True(Sandstorms.Pace(1, south, 0, -1, true) > Sandstorms.Pace(1, south, 0, -1, false) && Sandstorms.Pace(0, south, 0, -1, false) == 1, "geschützt leichter");
        var world = new ChunkMap();
        var air = new Chunk(new ChunkPos(0, 3, 0));
        world.PutChunk(air);
        var head = new BlockPos(16, 110, 16);
        Assert.True(Sandstorms.Exposed(world, head, south), "im Freien");
        air.Set(16, 110 - 96, 14, BlockIds.Stone);
        Assert.True(!Sandstorms.Exposed(world, head, south) && Sandstorms.Exposed(world, head, new Wind(0, 1)), "im Windschatten, aber nur auf der richtigen Seite");
    }

    [Test]
    public static void SandLiesOnPathsAndTheBroomSweepsIt() => SmokeTests.In(dir =>
    {
        using var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 2025, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, NaturalWeather = false,
        });
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Pump() => a.Poll(_ => { });
        var feet = a.StartPosition.ToBlockPos();
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
        server.AirTemperatureForTest = 28;
        server.RainClimateOverrideForTest = 0.1;
        // Ein Platz aus Stein hoch über den Bäumen, mit einer Mauer, einem Beet und einer Truhe
        int y = 190;
        var at = new BlockPos(feet.X, y, feet.Z);
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -4; dz <= 4; dz++)
        for (int dx = -4; dx <= 4; dx++) blocks.Add((at.Offset(dx, 0, dz), dz == 4 ? Soil.Farmland(1) : dz == 3 ? BlockIds.Leaves : BlockIds.Stone));
        for (int dx = -4; dx <= 4; dx++) blocks.Add((at.Offset(dx, 1, -4), BlockIds.Stone));
        blocks.Add((at.Offset(1, 1, 1), BlockIds.Torch));
        server.SetBlocks([.. blocks]);
        server.WeatherForce = WeatherForce.Sandstorm;
        Assert.True(server.WeatherForTest(at.Offset(0, 1, 0)).Sandstorm, "es stürmt");
        server.DriftForTest(at, 4);
        ushort At(int dx, int dy, int dz) => server.BlockForTest(at.Offset(dx, dy, dz));
        int thin = 0, deep = 0;
        for (int dz = -3; dz <= 2; dz++)
        for (int dx = -4; dx <= 4; dx++)
        {
            ushort id = At(dx, 1, dz);
            if (id == SkyIds.Drift) thin++;
            else if (id == SkyIds.DeepDrift) { deep++; Assert.True(dz == -3, "zwei Lagen nur an der Wand"); }
            Assert.True(!SkyIds.IsDrift(At(dx, 2, dz)) || At(dx, 1, dz) == BlockIds.Stone, "höher wird es nie");
        }
        Assert.True(deep == 9 && thin is >= 2 and <= 24, $"an der Wand {deep} hohe, im Freien {thin} dünne Lagen");
        for (int dx = -4; dx <= 4; dx++) Assert.True(!SkyIds.IsDrift(At(dx, 1, 3)) && !SkyIds.IsDrift(At(dx, 1, 4)), "nicht auf Laub und Acker");
        Assert.Equal(BlockIds.Torch, At(1, 1, 1), "was dort steht, bleibt");

        // Der Besen fegt drei mal drei
        a.SendChat($"/tp {at.X + 0.5} {y + 1.1} {at.Z + 0.5}".Replace(',', '.'));
        Assert.Eventually(() => server.PositionForTest("Anna") is { } p && Math.Abs(p.Y - y - 1) < 1, Pump, "Anna steht oben");
        server.SetSlotForTest("Anna", 0, new ItemStack(SkyIds.Broom, 1));
        Assert.Eventually(() => a.Inventory[0].Id == SkyIds.Broom && SkyIds.IsDrift(a.World.GetBlock(at.Offset(0, 1, -3))), Pump, "Besen und Sand");
        a.SelectSlot(0);
        a.UseBlock(at.Offset(0, 1, -3));
        Assert.Eventually(() => At(-1, 1, -3) == BlockIds.Air && At(0, 1, -3) == BlockIds.Air && At(1, 1, -3) == BlockIds.Air, Pump, "gefegt");
        Assert.Equal(SkyIds.DeepDrift, At(3, 1, -3), "weiter weg liegt er noch");

        // Nach dem Sturm trägt ihn der Wind fort
        server.WeatherForce = WeatherForce.Clear;
        server.DriftForTest(at, 4, visits: 400);
        for (int dz = -3; dz <= 2; dz++)
        for (int dx = -4; dx <= 4; dx++) Assert.True(!SkyIds.IsDrift(At(dx, 1, dz)), "alles wieder fort");
    });

    [Test]
    public static void BreathingSandHurtsALittle() => SmokeTests.In(dir =>
    {
        using var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 2025, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, NaturalWeather = false,
        });
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Pump() => a.Poll(_ => { });
        var feet = a.StartPosition.ToBlockPos();
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
        server.AirTemperatureForTest = 24;
        server.RainClimateOverrideForTest = 0.1;
        server.SetBlocks((feet.Offset(0, 189 - feet.Y, 0), BlockIds.Stone));
        a.SendChat($"/tp {feet.X + 0.5} 190.1 {feet.Z + 0.5}".Replace(',', '.'));
        server.WeatherForce = WeatherForce.Sandstorm;
        Assert.Eventually(() => a.Weather.Sandstorm && a.Stats is not null, Pump, "es stürmt auch beim Spieler");
        server.SetSandBreathForTest("Anna", (int)Sandstorms.Grace);
        float full = a.Stats!.Health;
        Assert.Eventually(() => a.Stats!.Health < full - 0.1f, Pump, "der Staub schadet", timeoutMs: 20000);
        server.SetArmorForTest("Anna", Garments.FaceSlot, ItemIds.FaceCloth);
        Assert.Eventually(() => server.SandBreathForTest("Anna") == 0, Pump, "mit dem Tuch erholt sich die Lunge", timeoutMs: 40000);
    });
}
