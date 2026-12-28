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
            new(4.4f, 0, 4.4f, 11.6f, 2, 11.6f, straw), // 8 breit, 9 hoch wie in Vintage Story
            new(4, 2, 4, 12, 4.3f, 12, straw),
            new(4.4f, 4.3f, 4.4f, 11.6f, 6, 11.6f, straw),
            new(5.1f, 6, 5.1f, 10.9f, 7.3f, 10.9f, straw),
            new(6, 7.3f, 6, 10, 8.3f, 10, straw),
            new(7.3f, 8.3f, 7.3f, 8.7f, 9, 8.7f, straw),
            full ? new(6.4f, 0, 11.6f, 9.6f, 1.7f, 11.9f, BlockRegistry.TileSkepHoleFull)
                 : new(7.1f, 0, 11.6f, 8.9f, 1.2f, 11.7f, BlockRegistry.TileSkepHole),
        ]);
    }
}
