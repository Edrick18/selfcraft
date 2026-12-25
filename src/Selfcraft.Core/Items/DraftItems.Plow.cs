using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Hakenpflug: 2810, Rest bis 2819 frei
    public const ushort Plow = DraftItemsFrom + 10;
}

// Pflug: 2810–2819, Rezepte 1790–1799
public static partial class DraftItems
{
    private static ushort[] PlowIds => [ItemIds.Plow];

    // Keine Handarbeit damit: Die Schar nutzt sich hinter dem Tier ab (Draft.PlowUses), in der Hand gilt die Faust
    private static IEnumerable<ItemDef> PlowDefs() =>
        [new(ItemIds.Plow, "hook_plow", "Hakenpflug", Modern.IconTile(ItemIds.Plow), Stack: 1, Tool: new ToolInfo(ToolKind.None, 1, Draft.PlowUses, ItemRegistry.FistDamage))];

    private static IEnumerable<Recipe> PlowRecipes() =>
    [
        // Sterz oben, darunter Baum und Haken aus Stämmen mit der Schnur, unten die Schar
        new(1790, new ItemStack(ItemIds.Plow, 1), [ItemIds.Stick, Items.Recipes.AnyLog, Items.Recipes.AnyLog, ItemIds.Cordage, Metals.Ingot(Metal.Bronze)], ToolKind.Axe)
            { Shape = "#_T/###/_#_", Amounts = [2, 1, 1, 2, 2] },
    ];

    private static string? PlowHelp(ushort id) => id != ItemIds.Plow ? null
        : $"Rechtsklick auf ein Tier im Halfter hängt ihn an, der nächste nimmt ihn wieder ab. Geh dahinter her: Das Tier läuft voraus, und unter der Schar wird der Boden "
          + $"zu Acker, hinter einem Rind {Draft.PlowRows(Entities.EntityKind.Cattle)} Felder breit. Hält {Draft.PlowUses} Felder.";
}
