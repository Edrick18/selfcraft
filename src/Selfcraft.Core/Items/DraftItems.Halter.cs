using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Halfter: 2830, Rest bis 2839 frei
    public const ushort Halter = DraftItemsFrom + 30;
}

// Halfter: 2830–2839, Rezepte 1810–1819
public static partial class DraftItems
{
    private static ushort[] HalterIds => [ItemIds.Halter];

    private static IEnumerable<ItemDef> HalterDefs() => [new(ItemIds.Halter, "halter", "Halfter", Modern.IconTile(ItemIds.Halter), Stack: 4)];

    private static IEnumerable<Recipe> HalterRecipes() =>
    [
        new(1810, new ItemStack(ItemIds.Halter, 1), [ItemIds.Leather, ItemIds.Leather, ItemIds.Cordage, ItemIds.Cordage, Metals.Ingot(Metal.Bronze)]),
    ];

    private static string? HalterHelp(ushort id) => id != ItemIds.Halter ? null
        : "Für ein ausgewachsenes, gefüttertes Tier: Rechtsklick legt es an, das Tier folgt dir dann am Seil. Rechtsklick mit leerer Hand lässt es stehen oder "
          + "nimmt es wieder mit, mit Umschalt nimmst du ihm das Halfter ab.";
}
