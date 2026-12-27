using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Imkerei: Rauchgerät, Imkerhut mit Schleier, Imkerjacke mit Handschuhen, Imkerhose.</summary>
    public const ushort Smoker = ApiaryItemsFrom, BeeHat = ApiaryItemsFrom + 1, BeeJacket = ApiaryItemsFrom + 2, BeeTrousers = ApiaryItemsFrom + 3;
}

/// <summary>Gruppe „Imkerei“ (<see cref="Apiary"/>): Gegenstände (3880–3919), Rezepte (3320–3359) und Kurztexte. Alle Zahlen vorläufig (Claude).</summary>
public static class ApiaryItems
{
    /// <summary>Alle Gegenstände der Gruppe. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
    [
        ItemIds.Smoker, ItemIds.BeeHat, ItemIds.BeeJacket, ItemIds.BeeTrousers, ItemIds.WaxCloth, ItemIds.WrappedFood, ItemIds.WrappedSandwich, ItemIds.WrappedOpenBread, ItemIds.WrappedPie,
        ItemIds.WrappedPieSlice, ItemIds.WrappedCake, ItemIds.WrappedCakeSlice,
    ];

    private const int ClothesDurability = 200;

    public static IEnumerable<ItemDef> Defs()
    {
        static ItemDef Wear(ushort id, string key, string name, ArmorPiece piece, float warmth, float cooling = 0) =>
            new(id, key, name, Modern.IconTile(id), Armor: new(piece, 0, ClothesDurability, Warmth: warmth, Cooling: cooling));
        yield return new(ItemIds.Smoker, "bee_smoker", "Rauchgerät", Modern.IconTile(ItemIds.Smoker), Tool: new(ToolKind.None, 1, Apiary.SmokerUses, ItemRegistry.FistDamage));
        yield return Wear(ItemIds.BeeHat, "bee_hat", "Imkerhut", ArmorPiece.Helmet, 1, 5);
        yield return Wear(ItemIds.BeeJacket, "bee_jacket", "Imkerjacke", ArmorPiece.Chest, 4);
        yield return Wear(ItemIds.BeeTrousers, "bee_trousers", "Imkerhose", ArmorPiece.Legs, 4);
        yield return new(ItemIds.WaxCloth, "wax_cloth", "Wachstuch", Modern.IconTile(ItemIds.WaxCloth), Tool: new(ToolKind.None, 1, Wrapping.Uses, ItemRegistry.FistDamage));
        foreach (var (id, key, name) in new[]
                 {
                     (ItemIds.WrappedFood, "wrapped_food", "Essen im Wachstuch"), (ItemIds.WrappedSandwich, "wrapped_sandwich", "Belegtes Brot im Wachstuch"),
                     (ItemIds.WrappedOpenBread, "wrapped_open_bread", "Offenes Brot im Wachstuch"), (ItemIds.WrappedPie, "wrapped_pie", "Pastete im Wachstuch"),
                     (ItemIds.WrappedPieSlice, "wrapped_pie_slice", "Pastetenstück im Wachstuch"), (ItemIds.WrappedCake, "wrapped_cake", "Kuchen im Wachstuch"),
                     (ItemIds.WrappedCakeSlice, "wrapped_cake_slice", "Kuchenstück im Wachstuch"),
                 })
            yield return new(id, key, name, Modern.IconTile(id));
    }

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        const ushort linen = ItemIds.Linen, cord = ItemIds.Cordage, grass = ItemIds.DryGrass, leather = ItemIds.Leather;
        // Rauchgerät: die Tülle, darunter der Topf aus Blech, daneben der Blasebalg aus Leder zwischen zwei Brettchen
        yield return R(3320, ItemIds.Smoker, 1, "_#/##", (ItemIds.CopperPlate, 1), (leather, 1), (ItemIds.CopperPlate, 1));
        // Imkerkleidung: ein Strohhut, an dessen Krempe ein geknüpfter Schleier hängt; helles Leinen, an der Jacke Handschuhe aus Leder
        yield return R(3321, ItemIds.BeeHat, 1, "_#_/###/#_#", (grass, 2), (grass, 2), (grass, 2), (grass, 2), (cord, 2), (cord, 2));
        yield return R(3322, ItemIds.BeeJacket, 1, "#_#/###/###", (linen, 1), (linen, 1), (linen, 1), (cord, 1), (linen, 1), (leather, 1), (linen, 1), (leather, 1));
        yield return R(3323, ItemIds.BeeTrousers, 1, "###/#_#", (linen, 1), (cord, 1), (linen, 1), (linen, 1), (linen, 1));
        // Automatikbeute: um eine Magazinbeute mit ihren Rähmchen kommt ein Gehäuse aus Edelstahl und Glas, darunter Pumpe, Rohr und Steuerung
        ushort sheet = ItemIds.StainlessSheet;
        yield return R(3324, BlockIds.AutoHive, 1, "###/###/###", (sheet, 4), (ItemIds.ControlBoard, 1), (sheet, 4), (ItemIds.Glass, 3), (BlockIds.MagazineHive, 1), (ItemIds.Glass, 3),
            (ItemIds.CastIronPipe, 2), (BlockIds.ElectricMotor, 1), (ItemIds.HiveFrame, AutoHives.Combs));
        // Wachstuch: Wachs auf Leinen; 3326 und 3327 sind Einwickeln und Auspacken (Wrapping.Match)
        yield return R(3325, ItemIds.WaxCloth, 1, "#/#", (ItemIds.Beeswax, 1), (linen, 1));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.Smoker => $"Rechtsklick auf einen Bienenstock beruhigt das Volk für {Apiary.CalmHours:0} Spielstunden, so lange sticht keine Biene. Jedes Mal verschwelt ein Trockengras",
        ItemIds.BeeHat => $"Strohhut mit Schleier. Hält {Apiary.Guard(id) * 100:0} % der Bienenstiche ab",
        ItemIds.BeeJacket => $"Jacke aus hellem Leinen mit Handschuhen aus Leder. Hält {Apiary.Guard(id) * 100:0} % der Bienenstiche ab",
        ItemIds.BeeTrousers => $"Hose aus hellem Leinen. Hält {Apiary.Guard(id) * 100:0} % der Bienenstiche ab",
        BlockIds.AutoHive => $"Ein Stock für bis zu {AutoHives.Cap:N0} Bienen, der seinen Honig selbst ablässt: in einen Eimer am Hahn, ein Fass darunter oder hinten über Rohre in einen "
                             + $"Edelstahltank. Braucht {AutoHives.Watts:0} W, lässt den Wintervorrat stehen und gibt kein Wachs",
        ItemIds.WaxCloth => $"Mit Essen ins Handwerksfeld gelegt, wickelt es bis zu {Wrapping.Pieces} gleiche Stücke ein; darin verdirbt es mit {Wrapping.Rate * 100:0} % der Geschwindigkeit. "
                            + $"Hält {Wrapping.Uses}-mal, danach bleibt das Leinen",
        >= ItemIds.WrappedFood and <= ItemIds.WrappedCakeSlice => "Wachstuch und Essen ins Handwerksfeld legen. Rechte Maustaste halten isst direkt daraus, allein im Handwerksfeld wird es ausgepackt",
        _ => "",
    };
}
