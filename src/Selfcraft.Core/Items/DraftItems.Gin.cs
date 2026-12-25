using Selfcraft.Core.Entities;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

// Göpel: 2800–2809, Rezepte 1780–1789. Er selbst ist ein Block und trägt dessen Nummer.
public static partial class DraftItems
{
    private static ushort[] GinIds => [];

    private static IEnumerable<ItemDef> GinDefs() => [];

    /// <summary>Gut dreimal so viel Holz wie ein kleines Wasserrad, dazu Bronze für die Lager, Leder und Schnur für die Bindungen und Talg zum Schmieren.</summary>
    private static IEnumerable<Recipe> GinRecipes() =>
    [
        new(1780, new ItemStack(BlockIds.Gin, 1),
            [
                Items.Recipes.AnyLog, Items.Recipes.AnyPlanks, Items.Recipes.AnyLog, ItemIds.Cordage, BlockIds.Axle, ItemIds.Leather, Items.Recipes.AnyGear, Metals.Ingot(Metal.Bronze),
                ItemIds.Tallow,
            ])
            { Shape = "###/###/###", Amounts = [2, 8, 2, 4, 2, 2, 3, 2, 2] },
    ];

    private static string? GinHelp(ushort id) => !Draft.IsGin(id) ? null
        : $"Kraftquelle: Ein Tier im Halfter läuft im Kreis und dreht die Welle (Kuh {Draft.Strength(EntityKind.Cattle, Livestock.Female)} Kraft, Ziege, Schaf und Schwein "
          + $"{Draft.Strength(EntityKind.Goat, Livestock.Female)}). Braucht {Draft.GinSize} × {Draft.GinSize} Blöcke ebenen Platz und Futter. Führ das Tier heran und klick den Göpel mit rechts an. "
          + "Die Welle geht oben und unten hinaus.";
}
