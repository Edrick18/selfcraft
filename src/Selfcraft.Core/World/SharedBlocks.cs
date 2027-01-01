using System.Collections.Concurrent;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// In der eigenen Welt laufen Server und Spiel im selben Programm, und jeder hielt dieselben Blöcke noch einmal (64 kB je Chunk). Der Server legt hier aus,
/// was er verschickt; das Spiel packt wie immer aus, was ankommt, und nimmt statt seines Felds das ausgelegte, wenn beide gleich sind. Wer danach einen Block
/// setzt, schreibt vorher ab (<see cref="Chunk.Set"/>): Ein geteiltes Feld ändert sich nie mehr. Auf einem fremden Server liegt hier nichts, und alles ist wie ohne.
/// </summary>
internal static class SharedBlocks
{
    private static readonly ConcurrentDictionary<ChunkPos, WeakReference<ushort[]>> Offered = new();

    public static void Offer(ChunkPos pos, ushort[] blocks) => Offered[pos] = new WeakReference<ushort[]>(blocks);

    /// <summary>Das ausgelegte Feld, wenn es genau diese Blöcke enthält; es liegt danach nicht mehr aus.</summary>
    public static ushort[]? Take(ChunkPos pos, ushort[] same) =>
        Offered.TryRemove(pos, out var offer) && offer.TryGetTarget(out var blocks) && blocks.AsSpan().SequenceEqual(same) ? blocks : null;

    public static void Withdraw(ChunkPos pos) => Offered.TryRemove(pos, out _);
}
