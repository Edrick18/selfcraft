using System.Collections.Concurrent;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Regel „Startkreis“: Wer kein Bett hat, wacht irgendwo im Kreis um den Weltursprung auf, auf freiem, trockenem Boden, nie auf Bäumen oder über
/// einem Höhleneingang. Eine Stelle zu suchen dauert an unbekanntem Land bis zu einigen Zehntelsekunden, deshalb liegen immer ein paar bereit, die
/// ein Hintergrund-Thread gesucht hat. Mengen vorläufig, von Claude gesetzt.
/// </summary>
public sealed partial class GameServer
{
    private const int StartStock = 8, StartTries = 60, FirstStartWaitMs = 5000;

    private readonly ConcurrentQueue<(int Radius, BlockPos Feet)> _starts = new();
    private Task _startSearch = Task.CompletedTask;

    /// <summary>Wo jemand ohne Bett aufwacht; liegt gerade keine Stelle bereit, am Startpunkt.</summary>
    private Vec3d ScatteredSpawn()
    {
        int radius = _info.Settings.SpawnRadius;
        if (!_options.ScatterSpawns || radius <= 0) return SpawnPoint;
        for (int i = 0; i <= StartStock; i++)
        {
            FillStarts();
            // Der erste Spieler einer Welt wartet kurz darauf; sind schon andere da, darf der Takt nicht stehen bleiben
            if (_players.Count == 0) SpinWait.SpinUntil(() => !_starts.IsEmpty || _startSearch.IsCompleted, FirstStartWaitMs);
            if (!_starts.TryDequeue(out var start)) break;
            if (start.Radius == radius && StillFree(start.Feet)) return new Vec3d(start.Feet.X + 0.5, start.Feet.Y, start.Feet.Z + 0.5);
        }
        return SpawnPoint;
    }

    /// <summary>Den Vorrat im Hintergrund auffüllen, wenn nicht schon jemand sucht.</summary>
    private void FillStarts()
    {
        if (!_options.ScatterSpawns || _info.Settings.SpawnRadius <= 0 || !_startSearch.IsCompleted || _starts.Count >= StartStock) return;
        _startSearch = Task.Run(() =>
        {
            try
            {
                for (int i = 0; i < StartTries && _running && _starts.Count < StartStock; i++)
                {
                    int radius = _info.Settings.SpawnRadius; // jedes Mal neu gelesen: Die Regel kann sich inzwischen geändert haben
                    if (SearchStart(radius) is { } feet) _starts.Enqueue((radius, feet));
                }
            }
            catch (Exception e)
            {
                Write($"Suche nach Startstellen abgebrochen: {e.Message}");
            }
        });
    }

    /// <summary>Eine zufällige Stelle im Kreis, wenn man dort aufwachen kann. Läuft im Hintergrund, fasst die geladene Welt nicht an.</summary>
    private BlockPos? SearchStart(int radius)
    {
        double angle = Random.Shared.NextDouble() * System.Math.Tau, far = radius * System.Math.Sqrt(Random.Shared.NextDouble());
        int x = _info.SpawnX + (int)System.Math.Round(System.Math.Cos(angle) * far), z = _info.SpawnZ + (int)System.Math.Round(System.Math.Sin(angle) * far);
        if (_world.Generator.OpenGroundAt(x, z) is not { } ground) return null;
        var feet = new BlockPos(x, ground + 1, z);
        var chunks = new Dictionary<ChunkPos, Chunk>();
        return FreeToStand(feet, at =>
        {
            if (!chunks.TryGetValue(at.Chunk, out var chunk)) chunks[at.Chunk] = chunk = _world.Peek(at.Chunk);
            return BlockIn(chunk, at);
        }) ? feet : null;
    }

    /// <summary>Hat dort seit der Suche niemand gebaut oder gegraben? Liest nur, was geladen oder gespeichert ist; alles andere ist unberührt.</summary>
    private bool StillFree(BlockPos feet) => FreeToStand(feet, at =>
        _world.HasChunk(at.Chunk) ? _world.GetBlock(at)
        : _world.Storage.LoadChunk(at.Chunk) is { } saved ? BlockIn(saved, at)
        : at.Y < feet.Y ? BlockIds.Stone : BlockIds.Air);

    private static ushort BlockIn(Chunk chunk, BlockPos at) =>
        chunk.Get(at.X & WorldConstants.ChunkMask, at.Y & WorldConstants.ChunkMask, at.Z & WorldConstants.ChunkMask);

    private static bool FreeToStand(BlockPos feet, Func<BlockPos, ushort> blockAt)
    {
        bool Free(BlockPos at) => blockAt(at) is var id && !BlockRegistry.IsSolid(id) && !BlockRegistry.IsLiquid(id) && id - BlockIds.Blaze is < 0 or >= Blazes.States;
        return BlockRegistry.IsSolid(blockAt(feet.Offset(0, -1, 0))) && Free(feet) && Free(feet.Offset(0, 1, 0));
    }

    /// <summary>Für Tests: so viele Startstellen liegen bereit.</summary>
    public int StartPlacesForTest => _starts.Count;
}
