using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Paket Weather: Eine Schneeschicht zeichnet nur, was man sieht. Sonst kostete jeder verschneite Block sechs Flächen, und im Winter liegt Schnee überall
public static partial class ChunkMesher
{
    // je Höhe und verdeckten Seiten ein Quader, einmal angelegt (Bit 1 unten, 2 −Z, 3 +Z, 4 −X, 5 +X wie Models.EmitBox)
    private static readonly ModelBox[]?[] SnowBoxes = new ModelBox[]?[SnowLayers.Full * 64];

    private static void AddSnow(MeshData m, LightRegion region, ushort[] blocks, int x, int y, int z, ushort id)
    {
        ushort below = blocks[I(x, y - 1, z)];
        if (Roofs.Is(below)) return; // den Schnee auf dem Dach zeichnet das Dach, schräg
        int layers = SnowLayers.Of(id), hide = BlockRegistry.Hides(below) ? 1 << 1 : 0;
        if (SnowCovers(blocks, x, y, z - 1, layers)) hide |= 1 << 2;
        if (SnowCovers(blocks, x, y, z + 1, layers)) hide |= 1 << 3;
        if (SnowCovers(blocks, x - 1, y, z, layers)) hide |= 1 << 4;
        if (SnowCovers(blocks, x + 1, y, z, layers)) hide |= 1 << 5;
        var box = SnowBoxes[layers * 64 + hide] ??= [new ModelBox(0, 0, 0, 16, layers * 2, 16, BlockRegistry.TileSnow, Hide: hide)];
        Models.Emit(m, box, x, y, z, ModelLight(region, x, y, z));
    }

    /// <summary>Verdeckt der Nachbar diese Seite: ein voller Block oder Schnee, mindestens so hoch.</summary>
    private static bool SnowCovers(ushort[] blocks, int x, int y, int z, int layers)
    {
        ushort n = blocks[I(x, y, z)];
        return BlockRegistry.Hides(n) || SnowLayers.Of(n) >= layers && !Roofs.Is(blocks[I(x, y - 1, z)]);
    }
}
