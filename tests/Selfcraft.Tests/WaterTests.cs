using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class WaterTests
{
    [Test]
    public static void WaterFlowsAlongTrenchAndRecedes()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Ein Graben aus Stein in der Luft: Boden, Seitenwände, Enden. Rinne bei z = 0, x = 0 … 10.
            var o = feet.Offset(-5, 12, 0);
            TestSite.Clear(server, a, o.Offset(-1, -6, -1), o.Offset(11, 2, 1), Pump); // dort stehen Baumkronen
            var build = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 11; x++)
            for (int z = -1; z <= 1; z++)
            {
                build.Add((o.Offset(x, -1, z), BlockIds.Stone));
                if (z != 0 || x is -1 or 11) build.Add((o.Offset(x, 0, z), BlockIds.Stone));
            }
            server.SetBlocks(build.ToArray());
            Assert.Eventually(() => a.World.GetBlock(o.Offset(11, 0, 0)) == BlockIds.Stone, Pump, "Graben gebaut");

            server.SetBlocks((o, BlockIds.Water));
            for (int x = 1; x <= BlockIds.WaterFlowLevels; x++)
            {
                var p = o.Offset(x, 0, 0);
                int level = x;
                Assert.Eventually(() => BlockRegistry.FlowLevel(a.World.GetBlock(p)) == level, Pump, $"Stufe {level} bei x = {x}", timeoutMs: 15000);
            }
            Pump();
            Assert.Equal(BlockIds.Air, a.World.GetBlock(o.Offset(BlockIds.WaterFlowLevels + 1, 0, 0)), "nach sieben Blöcken ist Schluss");

            // Quelle weg: das fließende Wasser läuft aus.
            server.SetBlocks((o, BlockIds.Stone));
            Assert.Eventually(() => Enumerable.Range(1, 8).All(x => a.World.GetBlock(o.Offset(x, 0, 0)) == BlockIds.Air), Pump, "Wasser zieht sich zurück", timeoutMs: 15000);

            // Zwei Quellen mit einer Lücke dazwischen: die Lücke wird zu stehendem Wasser.
            server.SetBlocks((o.Offset(2, 0, 0), BlockIds.Water), (o.Offset(4, 0, 0), BlockIds.Water));
            Assert.Eventually(() => a.World.GetBlock(o.Offset(3, 0, 0)) == BlockIds.Water, Pump, "neue Quelle zwischen zweien", timeoutMs: 15000);

            // Wasser fällt: ein Loch im Grabenboden, darunter Luft.
            server.SetBlocks((o.Offset(4, -1, 0), BlockIds.Air));
            Assert.Eventually(() => BlockRegistry.IsLiquid(a.World.GetBlock(o.Offset(4, -2, 0))), Pump, "Wasser fällt nach unten", timeoutMs: 15000);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>Ein See, dessen Ufer einen Block über der Wasserfläche liegt: mit Sprungtaste gegen die Kante kommt man heraus.</summary>
    [Test]
    public static void SwimmerClimbsOutAtHighBank()
    {
        var world = new TestWorld();
        var body = new PlayerBody { Position = new Vec3d(-4.5, 1.5, 0.5), Yaw = -System.Math.PI / 2 };
        var input = new MoveInput(Forward: 1, Strafe: 0, Jump: true, Sprint: false, Sneak: false);
        for (int i = 0; i < 20 * 8 && body.Position.X < 1; i++) body.Step(world, input, 0.05);
        Assert.True(body.Position.X > 0.5 && body.Position.Y >= TestWorld.BankTop - 0.01,
            $"aus dem Wasser aufs Ufer geklettert (Position {body.Position})");

        // Im offenen Wasser hebt die Sprungtaste nicht aus dem Wasser heraus (kein Fliegen).
        var swimmer = new PlayerBody { Position = new Vec3d(-8.5, 1.5, 0.5), Yaw = 0 };
        for (int i = 0; i < 20 * 4; i++) swimmer.Step(world, new MoveInput(0, 0, true, false, false), 0.05);
        Assert.True(swimmer.Position.Y < TestWorld.WaterTop + 0.5, $"schwimmt an der Oberfläche ({swimmer.Position.Y:0.00})");
    }

    /// <summary>Wasser bei x &lt; 0 (y 0–3), Ufer aus Stein bei x ≥ 0 bis y 4 (Oberkante 5), darunter überall Stein.</summary>
    private sealed class TestWorld : IBlockAccess
    {
        public const double WaterTop = 4, BankTop = 5;

        public ushort GetBlock(int x, int y, int z)
        {
            if (y < 0) return BlockIds.Stone;
            if (x >= 0) return y < BankTop ? BlockIds.Stone : BlockIds.Air;
            if (x < -12) return BlockIds.Stone;
            return y < WaterTop ? BlockIds.Water : BlockIds.Air;
        }

        public bool IsLoaded(int x, int y, int z) => true;
    }
}
