using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Moos auf Fels in der Kälte: wird mit Breite und Höhe spärlicher und fehlt an Schnee und Eis
public static partial class ChunkMesher
{
    /// <summary>
    /// Jahresmittel in °C, unter dem kein Moos mehr auf dem Fels wächst, und ab dem es voll wächst (vorläufig von Claude). Bei 10 °C auf
    /// Meereshöhe dünnt es damit erst ab 79 Blöcken über dem Meer aus und fehlt ab 98, etwa dort, wo der Firn beginnt.
    /// </summary>
    public const double MossColdest = 3, MossFull = 4.5;

    /// <summary>Welcher Anteil des Mooses an dieser Stelle die Kälte aushält: Säule (x, z) im Chunk, <paramref name="wy"/> Höhe in der Welt.</summary>
    private static double MossShare(byte[]? climate, int x, int wy, int z)
    {
        if (climate is null) return 1;
        double t = ColumnClimate.At(climate, x, z).Temperature - Climate.HeightCooling(wy);
        return System.Math.Clamp((t - MossColdest) / (MossFull - MossColdest), 0, 1);
    }

    /// <summary>Liegt neben, über oder unter dem Block (auch über Eck) Firn, Schnee oder Eis? Dort ist der Fels kahl.</summary>
    private static bool TouchesFrost(ushort[] blocks, int x, int y, int z)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (blocks[I(x + dx, y + dy, z + dz)] is var id && (id is BlockIds.Firn or BlockIds.SnowLayer || BlockIds.IsIce(id))) return true;
        return false;
    }
}
