using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

internal sealed partial class ServerWorld
{
    /// <summary>Viele Stellen eines Chunks auf einmal (<see cref="Chunk.Apply"/>): Er wird gespeichert, neu verschickt, und das Fernland sieht ihn sich an.</summary>
    public void ApplyBuild(Chunk chunk, ReadOnlySpan<ushort> at, ReadOnlySpan<ushort> ids, IReadOnlyDictionary<ushort, CellMore>? more)
    {
        chunk.Apply(at, ids, more);
        chunk.Modified = true;
        chunk.Dirty = true;
        _packed.Remove(chunk.Pos);
        Touched[(chunk.Pos.X, chunk.Pos.Z)] = true;
    }
}
