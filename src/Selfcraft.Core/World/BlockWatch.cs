using Selfcraft.Core.Math;
namespace Selfcraft.Core.World;

/// <summary>
/// Findet in einem neuen Chunk alles, was außer seinem Netz noch ein eigenes Teil hat (Flammen, Räder, Zeiger, Deckel …).
/// Alle, die so etwas suchen, melden sich einmal an; der Chunk wird dann ein einziges Mal durchgesehen statt für jeden von vorn.
/// </summary>
public sealed class BlockWatch
{
    private readonly ushort[] _wanted = new ushort[ushort.MaxValue + 1]; // je Kennung ein Bit für jeden, der sie sucht
    private readonly List<Action<BlockPos>> _found = [];

    /// <param name="wanted">Sucht er diesen Block? Darf nur von der Kennung abhängen; wird einmal je Block gefragt.</param>
    /// <param name="found">Bekommt jede Stelle, in der Reihenfolge von unten nach oben.</param>
    public void Add(Func<ushort, bool> wanted, Action<BlockPos> found)
    {
        if (_found.Count == 16) throw new InvalidOperationException("Höchstens 16 Suchende");
        ushort bit = (ushort)(1 << _found.Count);
        _found.Add(found);
        foreach (var def in BlockRegistry.All)
            if (wanted(def.Id)) _wanted[def.Id] |= bit;
    }

    public void Look(Chunk chunk)
    {
        var blocks = chunk.Blocks;
        var o = chunk.Pos.Origin;
        const int s = WorldConstants.ChunkSize;
        for (int i = 0; i < blocks.Length; i++)
        {
            int who = _wanted[blocks[i]];
            for (int k = 0; who != 0; k++, who >>= 1)
                if ((who & 1) != 0) _found[k](new BlockPos(o.X + i % s, o.Y + i / (s * s), o.Z + i / s % s));
        }
    }
}
