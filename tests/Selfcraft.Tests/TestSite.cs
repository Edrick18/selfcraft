using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bauplätze am Startpunkt der Testwelt.</summary>
internal static class TestSite
{
    /// <summary>
    /// Nimmt Baumkronen und Hänge über dem Platz weg: Der Startpunkt der Testwelt liegt mitten im Wald (Kronen bis 17 Blöcke hoch), der Wind, Regen und freien Himmel
    /// abhielte. Der Platz selbst (die ersten drei Blöcke) bleibt, ihn räumt jeder Test, wie er ihn braucht.
    /// </summary>
    public static void ClearSky(GameServer server, GameClient client, BlockPos feet, Action pump, int radius = 14, int height = 34) =>
        Clear(server, client, feet.Offset(-radius, 3, -radius), feet.Offset(radius, height, radius), pump);

    /// <summary>
    /// Räumt den Quader zwischen diesen beiden Ecken (beide mit) leer und wartet, bis auch der Spieler ihn leer sieht: für Plätze, die länger sind als
    /// das freie Stück am Start. Ein Windrad braucht außerdem freien Himmel (<see cref="Rotors.OpenSky"/>), also genug Höhe für die Kronen darüber.
    /// </summary>
    public static void Clear(GameServer server, GameClient client, BlockPos low, BlockPos high, Action pump)
    {
        ChunkPos a = low.Chunk, b = high.Chunk;
        var chunks = new List<ChunkPos>();
        for (int cx = a.X; cx <= b.X; cx++)
        for (int cy = a.Y; cy <= b.Y; cy++)
        for (int cz = a.Z; cz <= b.Z; cz++) chunks.Add(new ChunkPos(cx, cy, cz));
        Assert.Eventually(() => chunks.All(client.World.HasChunk), pump, "der ganze Platz ist geladen");
        var taken = new List<(BlockPos, ushort)>();
        for (int y = low.Y; y <= high.Y; y++)
        for (int z = low.Z; z <= high.Z; z++)
        for (int x = low.X; x <= high.X; x++)
            if (client.World.GetBlock(x, y, z) != BlockIds.Air) taken.Add((new BlockPos(x, y, z), BlockIds.Air));
        if (taken.Count == 0) return;
        server.SetBlocks([.. taken]);
        Assert.Eventually(() => taken.All(t => client.World.GetBlock(t.Item1) == BlockIds.Air), pump, "der Platz ist frei");
    }
}
