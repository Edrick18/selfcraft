using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Einfarbige Kacheln für Bündel, Kräuter in der Hand und Speisen der Gruppe Wiese. Dahinter liegt jede noch einmal getrocknet.</summary>
public enum Tint
{
    White, Yellow, Gold, Orange, Red, Pink, PalePink, Magenta, Purple, Violet, PaleViolet, Lavender, BlueViolet, Blue, PaleBlue, SkyBlue, GreenWhite, Straw,
    Leaf, BrightLeaf, DarkLeaf, GreyLeaf, WoolLeaf, Needle, Stem, RedStem, Wood, Cord, DryLeaf, Butter, SaltButter, HerbButter, Cream, Whey, Pemmikan, SaltPemmikan, Fat, Berry, Spice,
}

// Waldboden (Vintage Story: forestfloor): Gras, auf dem in vier Dichten Laub oder Nadeln liegen
public static partial class Meadow
{
    public const int Tints = 2 * 39, FloorDensities = 4;

    /// <summary>Kachel einer Farbe, auf Wunsch die getrocknete.</summary>
    public static int Of(Tint tint, bool dried = false) => Tile(TileSwatch + (int)tint + (dried ? Tints / 2 : 0));

    /// <summary>Härte wie Grasboden; in Vintage Story ist er etwas zäher als dieser (1,8 gegen 1,5).</summary>
    public const float FloorHardness = 0.9f;

    /// <summary>Waldboden trägt wie karge Erde (Vintage Story: gibt arme Erde).</summary>
    public const int FloorTier = 1;

    public static bool IsFloor(ushort id) => id is >= BlockIds.ForestFloor0 and < BlockIds.ForestFloor0 + 2 * FloorDensities;

    public static bool IsNeedleFloor(ushort id) => id is >= BlockIds.ForestFloor0 + FloorDensities and < BlockIds.ForestFloor0 + 2 * FloorDensities;

    /// <summary>Waldboden mit Laub oder Nadeln, <paramref name="density"/> 0 (ein paar Blätter) bis 3 (geschlossene Decke).</summary>
    public static ushort Floor(bool needles, int density) => (ushort)(BlockIds.ForestFloor0 + (needles ? FloorDensities : 0) + System.Math.Clamp(density, 0, FloorDensities - 1));

    /// <summary>
    /// Was auf dieser Fläche über dem Gras liegt: oben und auf bewachsenen Stufen die Streu, an einer hohen Kante nur ihr Rand; 0 = nichts (unten, andere Blöcke).
    /// </summary>
    public static int FloorCover(ushort id, int face, bool bank) => !IsFloor(id) || face == 1 ? 0
        : face == 0 || bank ? Tile(TileFloor + id - BlockIds.ForestFloor0) : Tile(TileFloorFringe + (IsNeedleFloor(id) ? 1 : 0));

    private static IEnumerable<BlockDef> FloorDefs()
    {
        for (int k = 0; k < 2 * FloorDensities; k++)
            yield return new BlockDef((ushort)(BlockIds.ForestFloor0 + k), (k < FloorDensities ? "forest_floor_leaves_" : "forest_floor_needles_") + k % FloorDensities,
                k < FloorDensities ? "Waldboden mit Laub" : "Waldboden mit Nadeln", RenderKind.Opaque, true, FloorHardness, Soil.Dirt(FloorTier),
                BlockRegistry.TileGrassTop, BlockRegistry.TileGrassSide, BlockRegistry.TileDirt)
                { Material = BlockMaterial.Soil, SeasonTinted = true };
    }

    /// <summary>Nur in der Welt, nicht als Gegenstand zu bekommen: Waldboden gibt Erde, Teile des Aufzugs kommen in ihrer ersten Richtung.</summary>
    public static bool WorldOnly(ushort id) => IsFloor(id) || IsElevatorPart(id) && ElevatorFacing(id) != 0;
}
