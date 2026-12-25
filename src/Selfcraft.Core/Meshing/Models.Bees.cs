using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>
    /// Getränke, Teil 5: der wilde Bienenstock, eine dicke, unten spitz zulaufende Wabenmasse am Stamm. Nach Norden gebaut (der Stamm ist
    /// bei z = 0) und zum Stamm gedreht; vorn das Flugloch.
    /// </summary>
    private static ModelBox[] WildHive(ushort block)
    {
        int comb = BlockRegistry.TileHive;
        return TurnBoxes(Facings.Of(block),
        [
            new(6, 13.8f, 0, 10, 15.4f, 4, BlockRegistry.TileSkepHole), // Ansatz am Stamm
            new(4.2f, 11, 0, 11.8f, 13.8f, 7, comb),
            new(3, 6, 0, 13, 11, 9.4f, comb),
            new(4, 3.6f, 0, 12, 6, 8, comb),
            new(5.6f, 2, 0, 10.4f, 3.6f, 6, comb),
            new(6.9f, 6.8f, 9.4f, 9.1f, 8.8f, 9.6f, BlockRegistry.TileSkepHole),
        ]);
    }

    /// <summary>
    /// Bienenkorb aus Stroh: Wülste, die nach oben enger werden, mit einem Knopf. Nach Norden gebaut: das Flugloch zeigt nach Süden, zum
    /// Spieler, der ihn hingestellt hat. Beim vollen Korb leuchtet es honiggelb (Vintage Story).
    /// </summary>
    private static ModelBox[] Skep(ushort block)
    {
        int straw = BlockRegistry.TileSkepStraw;
        bool full = Facings.Base(block) == BlockIds.SkepFull;
        return TurnBoxes(Facings.Of(block),
        [
            new(2.6f, 0, 2.6f, 13.4f, 3, 13.4f, straw),
            new(2, 3, 2, 14, 6.4f, 14, straw),
            new(2.6f, 6.4f, 2.6f, 13.4f, 9, 13.4f, straw),
            new(3.6f, 9, 3.6f, 12.4f, 11, 12.4f, straw),
            new(5, 11, 5, 11, 12.4f, 11, straw),
            new(7, 12.4f, 7, 9, 13.6f, 9, straw),
            full ? new(5.6f, 0, 13.4f, 10.4f, 2.6f, 13.8f, BlockRegistry.TileSkepHoleFull)
                 : new(6.6f, 0, 13.4f, 9.4f, 1.8f, 13.6f, BlockRegistry.TileSkepHole),
        ]);
    }
}
