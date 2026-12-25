using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    public const ushort Ferrochrome = StainlessItemsFrom, StainlessIngot = StainlessItemsFrom + 1, StainlessSheet = StainlessItemsFrom + 2;

    /// <summary>Speiseeis: je Sorte erst die weiche Masse, dahinter das gefrorene Eis (<see cref="IceCream"/>).</summary>
    public const ushort IceMix0 = StainlessItemsFrom + 3, IceCream0 = IceMix0 + IceCream.SortCount;
}

/// <summary>
/// Moderne, Gruppe „Edelstahl“ (<see cref="Stainless"/>): Gegenstände (3480–3519), Rezepte (2750–2799) und Kurztexte. Die Kette: Chromitbrocken →
/// Ferrochrom → Edelstahlbarren im Elektroofen, dann Blech im Walzwerk. Werkzeug und Rüstung gibt es daraus nicht. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class StainlessItems
{
    /// <summary>Alle Gegenstände der Gruppe. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.Ferrochrome, ItemIds.StainlessIngot, ItemIds.StainlessSheet, .. IceCream.Mixes, .. IceCream.Ices];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.Ferrochrome, "ferrochrome", "Ferrochrom", Modern.IconTile(ItemIds.Ferrochrome)),
        new(ItemIds.StainlessIngot, "stainless_ingot", "Edelstahlbarren", Modern.IconTile(ItemIds.StainlessIngot)),
        new(ItemIds.StainlessSheet, "stainless_sheet", "Edelstahlblech", Modern.IconTile(ItemIds.StainlessSheet)),
        .. IceCream.Defs(),
    ];

    /// <summary>
    /// Elektroofen, erster Gang: so viele Chromitbrocken und so viel Koks geben einen Barren Ferrochrom. Ein Lager von 60 bis 150 Blöcken zu je drei
    /// Brocken reicht damit für 48 bis 120 Barren Edelstahl, also für Truhe, Tank und ein paar Wände.
    /// </summary>
    public const int ChromitePerFerrochrome = 15, CokePerFerrochrome = 2;

    /// <summary>Zweiter Gang: so viele Stahlbarren mit einem Ferrochrom geben ebenso viele Edelstahlbarren.</summary>
    public const int SteelPerFerrochrome = 4;

    public const double FerrochromeSeconds = 40, StainlessSeconds = 40;

    /// <summary>So viele Blöcke Edelstahlwand aus so vielen Blechen.</summary>
    public const int SheetsPerWalls = 2, WallsPerCraft = 4;

    /// <summary>Was der Elektroofen macht; Teil von <see cref="Mechanics.Recipes"/>.</summary>
    public static IEnumerable<MachineRecipe> MachineRecipes()
    {
        yield return new(ContainerKind.ElectricFurnace, ItemIds.Chromite, ItemIds.Ferrochrome, 1, FerrochromeSeconds, ChromitePerFerrochrome,
            Extra: ItemIds.Coke, ExtraCount: CokePerFerrochrome);
        yield return new(ContainerKind.ElectricFurnace, Metals.Ingot(Metal.Steel), ItemIds.StainlessIngot, SteelPerFerrochrome, StainlessSeconds, SteelPerFerrochrome,
            Extra: ItemIds.Ferrochrome, ExtraCount: 1);
    }

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort sheet = ItemIds.StainlessSheet;
        // die Wanne aus Blech, dahinter Bretter gegen die Wärme, unten Motor und Kühlrohre
        yield return R(2750, BlockIds.Freezer, 1, "###/###", (sheet, 5), (ItemIds.ControlBoard, 1), (sheet, 5),
            (ItemIds.CastIronPipe, 4), (BlockIds.ElectricMotor, 1), (Items.Recipes.AnyPlanks, 6));
        yield return R(2751, BlockIds.Tank, 1, "##/##", (sheet, 6), (ItemIds.Glass, 1), (sheet, 6), (ItemIds.CastIronPipe, 1));
        yield return R(2752, BlockIds.StainlessWall, WallsPerCraft, "#/#", (sheet, SheetsPerWalls), (Items.Recipes.AnyPlanks, 1));
        foreach (var r in IceCream.Recipes(2760)) yield return r;
    }

    /// <summary>Was die Gefriertruhe macht, fürs Nachschlagen.</summary>
    public static IEnumerable<ProcessRecipe> Processes() => IceCream.Processes();

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.Ferrochrome => $"Im Elektroofen aus {ChromitePerFerrochrome} Chromitbrocken und {CokePerFerrochrome} Koks; macht aus Stahl Edelstahl",
        ItemIds.StainlessIngot => $"Im Elektroofen: {SteelPerFerrochrome} Stahlbarren und ein Ferrochrom geben {SteelPerFerrochrome} Edelstahlbarren. Für den Amboss ist er zu zäh, er kommt glühend ins Walzwerk",
        ItemIds.StainlessSheet => $"Aus dem Walzwerk, Programm „{Rolling.Name(RollProgram.Sheet)}“: eines aus einem Edelstahlbarren. Rostet nie; für Gefriertruhe, Tank und Wände",
        BlockIds.Freezer => $"Hält {Stainless.Degrees(Stainless.FreezerTemperature)}: Essen darin verdirbt praktisch nicht. Zwei Blöcke breit, {Stainless.FreezerSlots} Fächer, braucht {Stainless.FreezerWatts:0} W. "
                            + "Ohne Strom wird sie langsam warm. Macht aus Eismasse Speiseeis",
        BlockIds.Tank => $"Fasst {Stainless.TankLiters} l einer Flüssigkeit, so viel wie {Stainless.TankLiters / Barrels.Liters} Fässer, und hält sie, wie sie ist. Zwei Blöcke hoch; "
                         + "füllen und zapfen mit dem Eimer, das Standrohr zeigt den Stand",
        BlockIds.StainlessWall => "Gebürstete Blechtafeln, an den Ecken vernietet",
        BlockIds.StainlessWallCut => "Edelstahlwand, mit dem Meißel gestaltet",
        _ => IceCream.Help(id),
    };
}
