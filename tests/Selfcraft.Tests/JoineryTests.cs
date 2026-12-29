using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Joinery: Kerzenbund, Spinnennetz, hohe Vitrine, Gittertür und -falltür, Stocklage und Pfähle.</summary>
public static class JoineryTests
{
    /// <summary>Ein Server mit Bretterboden und Anna in der Mitte; sie greift auch durch Wände.</summary>
    private static void Stage(Action<GameServer, GameClient, BlockPos, Action> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            server.NoSightForTest = true;
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && server.PositionForTest("Anna") is not null, Pump, "Chunk");
            var floor = new List<(BlockPos, ushort)>();
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            {
                floor.Add((feet.Offset(dx, -1, dz), BlockIds.Planks));
                for (int dy = 0; dy < 4; dy++) floor.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            server.SetBlocks([.. floor]);
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(4, -1, 4)) == BlockIds.Planks, Pump, "Boden");
            body(server, a, feet, Pump);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static void Hold(GameServer server, GameClient a, Action pump, ItemStack stack, int slot = 0)
    {
        server.SetSlotForTest("Anna", slot, stack);
        a.SelectSlot(slot);
        Assert.Eventually(() => a.Inventory[slot].Id == stack.Id && a.Inventory[slot].Count == stack.Count, pump, "in der Hand");
    }

    [Test]
    public static void CandlesGatherUpToNineAndAllComeBack() => Stage((server, a, feet, pump) =>
    {
        var spot = feet.Offset(2, 0, 0);
        server.SetBlocks((spot, Lamps.Candle));
        Hold(server, a, pump, new ItemStack(Lamps.Candle, 12));
        for (int n = 2; n <= Lamps.MaxBunch; n++)
        {
            a.UseBlock(spot);
            Assert.Eventually(() => a.World.GetBlock(spot) == Lamps.Bunch(n) && a.Inventory[0].Count == 12 - (n - 1), pump, $"{n} Kerzen beisammen");
        }
        a.UseBlock(spot);
        for (int i = 0; i < 8; i++) { pump(); Thread.Sleep(40); }
        Assert.Equal(Lamps.Bunch(Lamps.MaxBunch), a.World.GetBlock(spot), "mehr geht nicht");
        Assert.Equal(12 - (Lamps.MaxBunch - 1), a.Inventory[0].Count, "die zehnte bleibt in der Hand");
        for (int n = 2; n <= Lamps.MaxBunch; n++)
            Assert.True(BlockRegistry.Get(Lamps.Bunch(n)).LightEmission > BlockRegistry.Get(Lamps.Bunch(n - 1)).LightEmission, $"{n} Kerzen leuchten heller als {n - 1}");
        var back = BlockDrops.Roll(Lamps.Bunch(Lamps.MaxBunch), null, new Random(1));
        Assert.True(back.Count == 1 && back[0].Id == Lamps.Candle && back[0].Count == Lamps.MaxBunch, "alle Kerzen kommen zurück");
    });

    [Test]
    public static void CobwebsCatchWhoeverStandsInThem()
    {
        var map = new ChunkMap();
        map.PutChunk(new Chunk(new ChunkPos(0, 0, 0), BlockIds.Air));
        var feet = new Vec3d(4.5, 4, 4.5);
        Assert.True(!Cobwebs.Caught(map, feet), "freie Luft");
        map.SetBlock(new BlockPos(4, 4, 4), JoineryIds.Cobweb);
        Assert.True(Cobwebs.Caught(map, feet), "Netz an den Füßen");
        map.SetBlock(new BlockPos(4, 4, 4), BlockIds.Air);
        map.SetBlock(new BlockPos(4, 5, 4), JoineryIds.Cobweb);
        Assert.True(Cobwebs.Caught(map, feet), "Netz am Kopf");
        Assert.True(!BlockRegistry.Get(JoineryIds.Cobweb).Solid, "man kommt durch");
        Assert.True(System.Math.Abs(Cobwebs.Slow - 0.25) < 1e-9, "aber nur mit einem Viertel Tempo");
    }

    [Test]
    public static void TheTallCaseShowsAndGivesBack() => Stage((server, a, feet, pump) =>
    {
        var spot = feet.Offset(2, 0, 0);
        server.SetBlocks((spot, JoineryIds.TallCase));
        Assert.Eventually(() => a.World.GetBlock(spot) == JoineryIds.TallCase, pump, "Vitrine steht");
        Hold(server, a, pump, new ItemStack(ItemIds.Flint, 1));
        a.UseBlock(spot);
        Assert.Eventually(() => server.ContainerSlotsForTest(spot).Any(s => s.Id == ItemIds.Flint) && a.Inventory[0].IsEmpty, pump, "Feuerstein liegt drin");
        a.UseBlock(spot);
        Assert.Eventually(() => server.ContainerSlotsForTest(spot).All(s => s.IsEmpty), pump, "und kommt mit leerer Hand heraus");
        Assert.Equal(ContainerKind.Showcase, ContainerRules.KindOf(JoineryIds.TallCase), "wie die flache Vitrine");
        var drops = BlockDrops.Roll((ushort)(JoineryIds.TallCase + 3), null, new Random(1));
        Assert.True(drops.Any(s => s.Id == JoineryIds.TallCase), "jede Richtung gibt dieselbe Vitrine zurück");
    });

    [Test]
    public static void FacedBlocksAndBarDoorsFollowTheBuilder() => Stage((server, a, feet, pump) =>
    {
        ushort[] items = [JoineryIds.StickLayer, JoineryIds.Stakes, JoineryIds.BarDoor];
        for (int i = 0; i < items.Length; i++)
        for (int facing = 0; facing < 4; facing++)
        {
            var (dx, dz) = Facings.Dir(facing);
            var spot = feet.Offset(dx * 2, 0, dz * 2);
            server.SetBlocks((spot, BlockIds.Air), (spot.Offset(0, 1, 0), BlockIds.Air));
            var at = new Vec3d(spot.X + 0.5 - dx * 1.6, spot.Y, spot.Z + 0.5 - dz * 1.6);
            a.SendMove(at, (float)(-facing * System.Math.PI / 2), 0);
            Assert.Eventually(() => server.PositionForTest("Anna") is { } p && (p - at).Length < 0.01 && a.World.GetBlock(spot) == BlockIds.Air, pump, "Anna steht");
            Hold(server, a, pump, new ItemStack(items[i], 1));
            a.RequestPlace(spot);
            ushort expected = items[i] == JoineryIds.BarDoor ? Doors.Make(JoineryIds.BarDoor, facing, false, false) : (ushort)(items[i] + facing);
            Assert.Eventually(() => a.World.GetBlock(spot) == expected, pump, $"{ItemRegistry.Get(items[i]).Name}, Richtung {facing}");
            if (items[i] != JoineryIds.BarDoor)
            {
                var got = BlockDrops.Roll(expected, null, new Random(1));
                if (items[i] == JoineryIds.Stakes) Assert.True(got.Count == 1 && got[0].Id == items[i] && got[0].Count == 1, "die Pfähle kommen ganz zurück");
                else Assert.True(got.Count == 1 && got[0].Id == ItemIds.Stick && got[0].Count == 9, "die Stocklage gibt ihre neun Stöcke zurück");
                continue;
            }
            a.UseBlock(spot);
            Assert.Eventually(() => Doors.IsOpen(a.World.GetBlock(spot)) && Doors.IsOpen(a.World.GetBlock(spot.Offset(0, 1, 0))), pump, "Gittertür geht auf");
        }
    });

    [Test]
    public static void SticksStakesCaseAndCobwebAlsoBurn()
    {
        foreach (ushort id in new[] { JoineryIds.StickLayer, JoineryIds.Stakes, JoineryIds.TallCase, JoineryIds.Cobweb })
            Assert.True(FireRules.FuelSeconds(id) > 0 && Heat.FuelTemperature(id) > 0, $"{ItemRegistry.Get(id).Name}: brennt als Brennstoff");
        var layer = BlockRegistry.Get(JoineryIds.StickLayer);
        Assert.True(!layer.Solid && layer.Box.Y1 == 3, "die Stocklage liegt flach, man geht darüber");
    }

    [Test]
    public static void ModelsAreDrawnAndStayInsideTheBlock()
    {
        foreach (ushort id in new[] { JoineryIds.StickLayer, JoineryIds.Stakes, JoineryIds.TallCase })
        for (int facing = 0; facing < 4; facing++)
        {
            var form = ContentPacks.Owner((ushort)(id + facing))!.BlockModel((ushort)(id + facing))!;
            Assert.True(form.Count > 6, "hat eine Form");
            Assert.True(form.Where(p => p is { RotX: 0, RotY: 0, RotZ: 0 }).All(p => p.X0 >= -0.01f && p.X1 <= 16.01f && p.Y0 >= -0.01f && p.Y1 <= 16.01f && p.Z0 >= -0.01f && p.Z1 <= 16.01f),
                $"{ItemRegistry.Get(id).Name} ({facing}): nichts ragt heraus");
        }
        Assert.True(ContentPacks.Owner(JoineryIds.HartsTongue)!.ItemForm(JoineryIds.HartsTongue) is { Count: > 3 }, "Farne haben in der Hand eine eigene Form");
    }
}
