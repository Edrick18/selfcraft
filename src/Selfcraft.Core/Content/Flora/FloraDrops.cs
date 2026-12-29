using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Was die Blöcke des Pakets Flora beim Abbauen hergeben (Aufruf in <see cref="BlockDrops.Roll"/>).</summary>
public static class FloraDrops
{
    /// <summary>Feuerholz je Glied eines Baumfarns (Vintage Story: ferntree.json, 2,5 ± 1,5).</summary>
    public const double FernWood = 2.5;

    /// <summary>Knochen aus einem Gerippe (Vintage Story: bonyremains.json, 4 ± 2).</summary>
    public const double RibBones = 4;

    /// <summary>Früchte eines reifen Saguaro (Vintage Story: saguarocactus.json, 2 ± 1).</summary>
    public const double SaguaroFruits = 2;

    /// <summary>Was fällt; null: wie bei jedem Block sein fester Fund.</summary>
    public static List<ItemStack>? Roll(ushort id, Random rng)
    {
        if (!FloraIds.Is(id)) return null;
        var list = new List<ItemStack>();
        void Add(ushort item, double average, double spread = 0)
        {
            int count = BlockDrops.Amount(rng, average, spread);
            if (count > 0) list.Add(new ItemStack(item, count));
        }

        switch (id)
        {
            case FloraIds.TreeFernTrunk or FloraIds.TreeFernCrown or FloraIds.TreeFernCrownYoung:
                Add(ItemIds.Firewood, FernWood, 1.5);
                break;
            case FloraIds.SaguaroStem or FloraIds.SaguaroArms or FloraIds.SaguaroTop or FloraIds.SaguaroBloom: // wie die anderen Säulenkakteen: das Holzgerippe
                Add(ItemIds.Stick, ClimateDrops.CactusSticks, 0.5);
                break;
            case FloraIds.SaguaroRipe:
                Add(OrchardItems.SaguaroFruit, SaguaroFruits, 1);
                Add(ItemIds.Stick, ClimateDrops.CactusSticks, 0.5);
                break;
            case var _ when FloraIds.FacingBase(id) == FloraIds.Ribcage:
                Add(ItemIds.Bone, RibBones, 2);
                break;
            case FloraIds.Papyrus or FloraIds.PapyrusInWater: // wie Rohrkolben ein Halm
                list.Add(new ItemStack(ItemIds.ReedStalk, 1));
                break;
            default:
                return null;
        }
        return list;
    }
}
