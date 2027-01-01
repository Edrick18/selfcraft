using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Server, Teil Arbeitsspeicher: was er mit dem Spiel im selben Programm teilt (<see cref="SharedBlocks"/>).</summary>
public sealed partial class GameServer
{
    /// <summary>Für Prüfungen und den Probelauf: wie viele Chunks des Spiels ein eigenes Blockfeld brauchen und wie viele davon auf dem Feld des Servers liegen.</summary>
    public (int Full, int Shared) SharedForTest(ChunkMap game)
    {
        (int, int) result = default;
        var theirs = game.All.Where(c => !c.IsUniform).ToList();
        RunOnTick(() => result = (theirs.Count, theirs.Count(c => _world.GetChunk(c.Pos) is { } mine && mine.SharesWith(c))));
        return result;
    }

    /// <summary>Für Prüfungen: viele Stellen auf einmal wie die Bauwerkzeuge (<see cref="Chunk.Apply"/>), ohne es jemandem zu melden.</summary>
    public void ApplyForTest(Math.ChunkPos chunk, ushort[] at, ushort[] ids) => RunOnTick(() => _world.GetChunk(chunk)!.Apply(at, ids, null));
}
