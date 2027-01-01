namespace Selfcraft.Core.World;

/// <summary>
/// Der Rand der Wiese: Wo Erde, Sand, Kies oder Fels auf gleicher Höhe an Gras stößt, liegt auf dem Boden ein Saum aus Halmen, statt dass beide an einer geraden Kante aneinander
/// stoßen. Fünf Zeichnungen reichen für alle Nachbarschaften, gedreht wird im Flächenbau (<c>ChunkMesher.Turf.cs</c>).
/// </summary>
public static class TurfEdges
{
    /// <summary>Seiten der Zeichnung, an denen Gras steht, als Bits: +u, +v, −u, −v.</summary>
    public static readonly int[] Sides = [0b0001, 0b0011, 0b0101, 0b0111, 0b1111];

    public const int TileCount = 5;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileTurf0 && tile < BlockRegistry.TileTurf0 + TileCount;

    /// <summary>Zeichnung und Vierteldrehungen für die Seiten <paramref name="sides"/> (Bits wie <see cref="Sides"/>); ohne Gras −1.</summary>
    public static (int Shape, int Turns) For(int sides)
    {
        for (int shape = 0; shape < TileCount; shape++)
        for (int turn = 0; turn < 4; turn++)
            if (((Sides[shape] << turn | Sides[shape] >> 4 - turn) & 15) == sides) return (shape, turn);
        return (-1, 0);
    }
}
