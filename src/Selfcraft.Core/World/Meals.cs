using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Mahlzeiten: Steintopf, Suppe und Marmelade. Bisher nur Gegenstände (<see cref="Items.MealItems"/>); die Regeln stehen in
/// <see cref="Items.Cooking"/>. Hier die Oberflächen der Gruppe.
/// </summary>
public static class Meals
{
    public static readonly ModernKind[] Kinds = [];

    /// <summary>Oberflächen: Suppe und Marmelade von oben, das Siegel, am Steintopf Steinzeug, Glasur, Inneres und Schildchen.</summary>
    public const int TileSoup = 0, TileJam = 1, TileSeal = 2, TileStoneware = 3, TileGlaze = 4, TileCrockInside = 5, TileLabel = 6;

    public static int TileOf(int k) => Modern.Tile(ModernGroup.Meals, k);

    // ---------------- Haken der Gruppe (Modern) ----------------

    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";
}
