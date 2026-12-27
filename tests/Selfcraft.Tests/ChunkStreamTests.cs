using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class ChunkStreamTests
{
    private const int View = 5;

    /// <summary>
    /// Lädt alles in Sichtweite um diese Stelle auf einmal, damit nicht die Erzeugung bremst, sondern nur das Maß je Takt. Die gesetzte Luft
    /// ganz oben in jedem Chunk ändert für diesen Test nichts.
    /// </summary>
    private static List<ChunkPos> LoadAround(GameServer server, Vec3d at)
    {
        var home = at.ToBlockPos().Chunk;
        var all = new List<ChunkPos>();
        for (int dz = -View; dz <= View; dz++)
        for (int dx = -View; dx <= View; dx++)
            if (dx * dx + dz * dz <= View * View + View)
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                    all.Add(new ChunkPos(home.X + dx, cy, home.Z + dz));
        server.SetBlocks([.. all.Select(p => (new BlockPos(p.X * 32 + 16, p.Y * 32 + 31, p.Z * 32 + 16), BlockIds.Air))]);
        return all;
    }

    /// <summary>Beim Beitritt kommt das Land schneller, aber nur, solange man allein ist, und nur, bis es einmal da war.</summary>
    [Test]
    public static void LandComesFasterOnlyWhenJoiningAlone()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir,
                WorldName = "Testwelt",
                Seed = 4711,
                Port = 0,
                BindAddress = IPAddress.Loopback,
                ViewDistance = View,
                SpawnCreatures = false,
            });
            server.Start();

            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var all = LoadAround(server, anna.StartPosition);
            Assert.Eventually(() => anna.World.Count >= all.Count, () => anna.Poll(_ => { }), "Anna bekommt alles", 60000);
            int alone = server.MostChunksInTickForTest("Anna");
            Assert.True(alone > GameServer.ChunksPerTick && alone <= GameServer.JoinChunksPerTick, $"allein beim Beitritt mehr als sonst: {alone} je Takt");

            using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
            LoadAround(server, bernd.StartPosition);
            Assert.Eventually(() => bernd.World.Count >= all.Count / 2, () => { anna.Poll(_ => { }); bernd.Poll(_ => { }); }, "Bernd bekommt Land", 60000);
            int joining = server.MostChunksInTickForTest("Bernd");
            Assert.True(joining > 0 && joining <= GameServer.ChunksPerTick, $"mit Mitspieler nicht mehr als sonst: {joining} je Takt");

            // Später, wieder allein: Was nach einer kleineren Sichtweite neu kommt, kommt im gewohnten Maß
            bernd.Dispose();
            Thread.Sleep(2500);
            anna.WishViewDistance(ViewRange.Min);
            Assert.Eventually(() => anna.World.Count < all.Count * 2 / 3, () => anna.Poll(_ => { }), "das ferne Land wird abgemeldet", 30000);
            server.MostChunksInTickForTest("Anna");
            anna.WishViewDistance(View);
            Assert.Eventually(() => anna.World.Count >= all.Count, () => anna.Poll(_ => { }), "und kommt wieder", 60000);
            int later = server.MostChunksInTickForTest("Anna");
            Assert.True(later > 0 && later <= GameServer.ChunksPerTick, $"im laufenden Spiel nicht mehr als sonst: {later} je Takt");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
