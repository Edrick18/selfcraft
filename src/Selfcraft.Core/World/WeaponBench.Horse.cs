using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Schnitzbock, vier Richtungen: die einfache Bank der Steinzeit (<see cref="WeaponBench.IsHorse"/>).</summary>
    public const ushort CarvingHorse = GunsFrom;
}

// Der Schnitzbock (Steinzeit): dieselbe Bedienung wie die Waffenbank, aber ganz aus Holz. Hier entstehen die Bögen bis zur Kupferzeit
public static partial class WeaponBench
{
    public static readonly ModernKind[] HorseKinds =
    [
        new(BlockIds.CarvingHorse, "carving_horse", "Schnitzbock")
        {
            Faced = true, Container = ContainerKind.WeaponBench, Hardness = 1.2f, Material = BlockMaterial.Wood, Tile = Bowyer.TileHewn,
            Box = _ => (0, 0, 0, 16, 14, 16),
        },
    ];

    public static bool IsHorse(ushort id) => Modern.ItemOf(id) == BlockIds.CarvingHorse;

    /// <summary>
    /// Was man an diesem Block bauen kann, in der Reihenfolge der Auswahl: vorn das Ausbessern des abgenutzten Stücks in der Hand, dann alle Baupläne.
    /// </summary>
    public static IEnumerable<BenchPlan> PlansAt(ushort block, ItemStack held) =>
        (Worn(held) ? Plans.Prepend(Repair(held.Id)!) : Plans).Where(p => Allows(block, p));
}
