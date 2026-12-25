using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Handbohrer: 2780–2789
    public const ushort IronDrillBit = ProspectItemsFrom + 20, SteelDrillBit = ProspectItemsFrom + 21, DrillRod = ProspectItemsFrom + 22,
        DrillCore = ProspectItemsFrom + 23;
}

// Handbohrer (Eisenzeit): 2780–2789, Rezepte 1760–1769. Mengen vorläufig.
public static partial class ProspectItems
{
    private static ushort[] DrillIds => [ItemIds.IronDrillBit, ItemIds.SteelDrillBit, ItemIds.DrillRod, ItemIds.DrillCore];

    private static IEnumerable<ItemDef> DrillDefs() =>
    [
        Bit(ItemIds.IronDrillBit, "iron_drill_bit", "Eisenbohrkopf"),
        Bit(ItemIds.SteelDrillBit, "steel_drill_bit", "Stahlbohrkopf"),
        new(ItemIds.DrillRod, "drill_rod", "Verlängerungsstange", Modern.IconTile(ItemIds.DrillRod)),
        new(ItemIds.DrillCore, "drill_core", "Bohrkern", Modern.IconTile(ItemIds.DrillCore), Stack: 1),
    ];

    /// <summary>Ein Bohrkopf nutzt sich ab wie ein Werkzeug, taugt in der Hand aber zu nichts.</summary>
    private static ItemDef Bit(ushort id, string key, string name) =>
        new(id, key, name, Modern.IconTile(id), Tool: new ToolInfo(ToolKind.None, 1, Prospecting.BitOf(id)!.Uses, ItemRegistry.FistDamage));

    private static IEnumerable<Recipe> DrillRecipes()
    {
        const ushort log = Items.Recipes.AnyLog;
        ushort fe = Metals.Ingot(Metal.Iron), st = Metals.Ingot(Metal.Steel), stick = ItemIds.Stick;
        // oben Stange und Quergriff, in der Mitte das Seil um die Köpfe der drei Beine
        yield return new(1760, new ItemStack(BlockIds.CoreDrill, 1), [stick, fe, stick, ItemIds.Cordage, log, log, log])
            { Shape = "###/_#_/###", Amounts = [1, 3, 1, 3, 1, 1, 1] };
        yield return new(1761, new ItemStack(ItemIds.IronDrillBit, 1), [fe], ToolKind.Hammer) { Shape = "T/#", Amounts = [2] };
        yield return new(1762, new ItemStack(ItemIds.SteelDrillBit, 1), [st], ToolKind.Hammer) { Shape = "T/#", Amounts = [2] };
        yield return new(1763, new ItemStack(ItemIds.DrillRod, 2), [fe, fe], ToolKind.Hammer) { Shape = "T#/_#" };
    }

    private static string? DrillHelp(ushort id) => id switch
    {
        BlockIds.CoreDrill => $"Bohrt ein Loch senkrecht nach unten und holt den Kern herauf: bis zu {Prospecting.DrillReach} Blöcke tief, mit Verlängerungsstangen "
                              + $"bis {Prospecting.MaxDrillReach}. Zwei Blöcke hoch, steht auf festem Grund, auch unter der Erde. Bohrkopf einsetzen, dann die rechte Maustaste halten",
        ItemIds.IronDrillBit => $"Kommt mit Rechtsklick in den Handbohrer. Schafft {Uses(id)} Blöcke Gestein (harter Fels zählt doppelt) und geht bis {Reach(id)} Blöcke tief",
        ItemIds.SteelDrillBit => $"Kommt mit Rechtsklick in den Handbohrer. Schafft {Uses(id)} Blöcke Gestein (harter Fels zählt doppelt) und geht bis {Reach(id)} Blöcke tief",
        ItemIds.DrillRod => $"Macht den Handbohrer um {Prospecting.RodReach} Blöcke länger, höchstens {Prospecting.MaxRods} passen daran. Beim Abbauen des Bohrers kommen sie zurück",
        ItemIds.DrillCore => "Was der Handbohrer aus der Erde geholt hat, Schicht für Schicht. Rechtsklick zeigt ihn groß",
        _ => null,
    };

    private static int Uses(ushort bit) => Prospecting.BitOf(bit)!.Uses;

    private static int Reach(ushort bit) => Prospecting.BitOf(bit)!.Reach;
}
