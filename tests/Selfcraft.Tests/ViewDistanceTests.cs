using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Sichtweite im laufenden Spiel: Jeder Spieler wählt seine eigene, der Server setzt die Obergrenze.</summary>
public static class ViewDistanceTests
{
    [Test]
    public static void GrantStaysWithinTheLimit()
    {
        Assert.Equal(6, ViewRange.Grant(12, 6), "Der Server erlaubt nicht mehr");
        Assert.Equal(4, ViewRange.Grant(4, 6), "weniger geht immer");
        Assert.Equal(ViewRange.Min, ViewRange.Grant(0, 6), "ganz blind ist niemand");
        Assert.Equal(ViewRange.Max, ViewRange.Grant(200, 99), "mehr bietet das Spiel nicht an");
        Assert.Equal(1, ViewRange.Grant(8, 1), "ein Server darf auch weniger erlauben als die kleinste Stufe");
    }

    [Test]
    public static void EachPlayerSeesAsFarAsHeChose()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 5, SpawnCreatures = false });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            using var b = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
            Assert.True(a.ViewLimit == 5 && a.ViewDistance == 5, "Der Server nennt seine Obergrenze");
            int unloaded = 0;
            void Pump()
            {
                a.Poll(e => { if (e is ClientEvent.ChunkUnloaded) unloaded++; });
                b.Poll(_ => { });
            }
            var home = a.StartPosition.ToBlockPos().Chunk;
            bool Sees(GameClient c, int far) => c.World.HasChunk(new ChunkPos(home.X + far, 2, home.Z)) && c.World.HasChunk(new ChunkPos(home.X - far, 2, home.Z));

            a.WishViewDistance(2);
            Assert.Equal(2, a.ViewDistance, "gilt sofort");
            Assert.Eventually(() => Sees(a, 2) && Sees(b, 5), Pump, "Anna sieht 2 Chunks weit, Bernd 5");
            Thread.Sleep(200);
            Pump();
            Assert.True(!Sees(a, 5), "Annas Land endet früher");

            a.WishViewDistance(4);
            Assert.Eventually(() => Sees(a, 4), Pump, "weiter: das Land kommt nach");
            unloaded = 0;
            a.WishViewDistance(3);
            Thread.Sleep(300);
            Pump();
            Assert.Equal(0, unloaded, "gleich dahinter bleibt es, damit es am Rand nicht flackert");
            a.WishViewDistance(2);
            Assert.Eventually(() => unloaded > 0 && !Sees(a, 4), Pump, "enger: das ferne Land geht wieder");
            Assert.True(Sees(b, 5), "Bernds Land bleibt");

            a.WishViewDistance(16);
            Assert.Equal(5, a.ViewDistance, "höchstens die Obergrenze");
            Assert.Eventually(() => Sees(a, 5), Pump, "bis an die Obergrenze");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
