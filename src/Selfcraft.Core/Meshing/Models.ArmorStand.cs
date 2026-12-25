using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Rüstungs-Baukasten: der Rüstungsständer aus Holz, zwei Blöcke hoch (<see cref="ArmorStands"/>): Standfuß und Stange, oben das
/// Querholz in Schulterhöhe und ein Knauf als Kopf. Die Maße passen zur Spielerfigur, denn was am Ständer steckt, zeichnet das Spiel
/// in deren Formen darüber. Gebaut mit der Vorderseite nach −Z (Richtung 0).
/// </summary>
public static partial class Models
{
    private static ModelBox[] ArmorStand(ushort id) => TurnBoxes(ArmorStands.Facing(id), ArmorStands.IsUpper(id) ? StandTop() : StandFoot());

    /// <summary>Zwei gekreuzte Bretter (flacher als der unterste Rand der Beinschienen) und die Stange.</summary>
    private static ModelBox[] StandFoot() =>
    [
        new(2, 0, 6.5f, 14, 1, 9.5f, BlockRegistry.TilePlanks),
        new(6.5f, 0, 2, 9.5f, 0.9f, 14, BlockRegistry.TilePlanks),
        new(7, 0.9f, 7, 9, 16, 9, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
    ];

    private static ModelBox[] StandTop() =>
    [
        new(7, 0, 7, 9, 9, 9, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
        new(2, 5, 7.25f, 14, 7, 8.75f, BlockRegistry.TilePlanks, BlockRegistry.TileLogTop), // Schultern
        new(6, 8.5f, 6, 10, 12.5f, 10, BlockRegistry.TilePlanks),                          // Kopf
    ];

    /// <summary>Als Gegenstand steht der ganze Ständer halb so groß in einem Block.</summary>
    private static ModelBox[] ArmorStandItem() =>
    [
        .. StandFoot().Concat(StandTop().Select(p => p with { Y0 = p.Y0 + 16, Y1 = p.Y1 + 16 })).Select(p => p with
        {
            X0 = 8 + (p.X0 - 8) / 2, X1 = 8 + (p.X1 - 8) / 2, Y0 = p.Y0 / 2, Y1 = p.Y1 / 2, Z0 = 8 + (p.Z0 - 8) / 2, Z1 = 8 + (p.Z1 - 8) / 2,
        }),
    ];
}
