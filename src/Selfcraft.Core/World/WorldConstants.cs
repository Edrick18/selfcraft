namespace Selfcraft.Core.World;

/// <summary>Feste Maße der Welt. Standardwerte nach Vintage Story (Größe 1.024.000 Blöcke, Höhe 256).</summary>
public static class WorldConstants
{
    public const int ChunkShift = 5;
    public const int ChunkSize = 1 << ChunkShift;          // 32
    public const int ChunkMask = ChunkSize - 1;
    public const int ChunkVolume = ChunkSize * ChunkSize * ChunkSize;

    public const int WorldHeight = 256;
    public const int ChunkColumnHeight = WorldHeight / ChunkSize; // 8

    public const int DefaultWorldSize = 1_024_000;
    public const int SeaLevel = 110;

    /// <summary>Weltmitte, dort liegt der Startpunkt wie bei Vintage Story.</summary>
    public const int WorldCenter = DefaultWorldSize / 2;

    public static bool IsInsideHeight(int y) => y >= 0 && y < WorldHeight;
}
