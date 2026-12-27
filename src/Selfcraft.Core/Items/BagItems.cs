using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Taschen und Rucksäcke in der Reihenfolge von <see cref="Bags.All"/>.</summary>
    public const ushort Basket = BagItemsFrom, HidePouch = BagItemsFrom + 1, LinenBag = BagItemsFrom + 2, Backpack = BagItemsFrom + 3, SturdyBackpack = BagItemsFrom + 4,
        OreBag = BagItemsFrom + 5, Quiver = BagItemsFrom + 6, ToolBelt = BagItemsFrom + 7, HerbBag = BagItemsFrom + 8, PackFrame = BagItemsFrom + 9, SyntheticPack = BagItemsFrom + 10,
        SturdyOreBag = BagItemsFrom + 11;

    /// <summary>Schilfhalme für den Handkorb und Garn aus Kunstfaser. Hinter den Taschen ist noch Platz für vier weitere, bevor sie beginnen.</summary>
    public const ushort ReedStalk = BagItemsFrom + 15, SyntheticFiber = BagItemsFrom + 16;
}

/// <summary>
/// Gruppe „Taschen und Rucksäcke“ (<see cref="Bags"/>): Gegenstände (3960–3999), Rezepte (3400–3449) und Kurztexte. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class BagItems
{
    /// <summary>Alle Gegenstände der Gruppe. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [.. Bags.All.Select(b => b.Id), ItemIds.ReedStalk, ItemIds.SyntheticFiber];

    public static IEnumerable<ItemDef> Defs() =>
    [
        .. Bags.All.Select(b => new ItemDef(b.Id, b.Key, b.Name, Modern.IconTile(b.Id))),
        new(ItemIds.ReedStalk, "reed_stalk", "Schilfhalm", Modern.IconTile(ItemIds.ReedStalk)),
        new(ItemIds.SyntheticFiber, "synthetic_fiber", "Kunstfaser", Modern.IconTile(ItemIds.SyntheticFiber)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        yield return R(3400, ItemIds.Basket, 1, "# #/###", (ItemIds.ReedStalk, 2), (ItemIds.ReedStalk, 2), (ItemIds.ReedStalk, 2), (ItemIds.ReedStalk, 2), (ItemIds.ReedStalk, 2));
        // 3401 bleibt frei: Einen Korb aus Gras gibt es nicht mehr, loses Heu hält ihn nicht zusammen
        // Fellbeutel: drei Felle in einem geflochtenen Gestell aus 15 Halmen, die auch den Riemen geben
        yield return R(3402, ItemIds.HidePouch, 1, "# #/###/###", (ItemIds.ReedStalk, 2), (ItemIds.ReedStalk, 2), (ItemIds.ReedStalk, 2), (ItemIds.Hide, 3), (ItemIds.ReedStalk, 2),
            (ItemIds.ReedStalk, 2), (ItemIds.ReedStalk, 3), (ItemIds.ReedStalk, 2));
        yield return R(3403, ItemIds.LinenBag, 1, "##", (ItemIds.Linen, 1), (ItemIds.Cordage, 1));
        yield return R(3404, ItemIds.Backpack, 1, "###/# #/###", (ItemIds.Cordage, 1), (ItemIds.Leather, 1), (ItemIds.Cordage, 1), (ItemIds.Leather, 2), (ItemIds.Leather, 2),
            (ItemIds.Leather, 1), (ItemIds.Leather, 1), (ItemIds.Leather, 1));
        // Fester Rucksack wie in Vintage Story: zehn robustes Leder, je zwei in fünf Feldern (Paket Chemistry)
        const ushort sturdy = Content.Chemistry.ChemistryItems.SturdyLeather;
        yield return R(3405, ItemIds.SturdyBackpack, 1, "#_/##/##", (sturdy, 2), (sturdy, 2), (sturdy, 2), (sturdy, 2), (sturdy, 2));
        // Feste Erztasche (Vintage Story): Zwirn, zwei Leinen zwischen Eisen- oder Stahlblech, darunter neun robustes Leder
        for (int i = 0; i < 2; i++)
        {
            ushort plate = i == 0 ? ItemIds.IronPlate : ItemIds.SteelPlate;
            yield return R(3412 + i, ItemIds.SturdyOreBag, 1, "_#_/###/###", (ItemIds.Cordage, 1), (plate, 1), (ItemIds.Linen, 2), (plate, 1), (sturdy, 3), (sturdy, 3), (sturdy, 3));
        }
        // Erztasche: eine Leinentasche, mit Bronzeblech verstärkt
        yield return R(3406, ItemIds.OreBag, 1, "###", (ItemIds.BronzePlate, 1), (ItemIds.LinenBag, 1), (ItemIds.BronzePlate, 1));
        yield return R(3407, ItemIds.Quiver, 1, "##/##", (ItemIds.Cordage, 1), (ItemIds.Hide, 2), (ItemIds.Stick, 1), (ItemIds.Hide, 2));
        yield return R(3408, ItemIds.ToolBelt, 1, "###/# #", (ItemIds.Leather, 1), (ItemIds.CopperPlate, 1), (ItemIds.Leather, 1), (ItemIds.Leather, 1), (ItemIds.Leather, 1));
        yield return R(3409, ItemIds.HerbBag, 1, " # /# #/ # ", (ItemIds.Cordage, 1), (ItemIds.Linen, 1), (ItemIds.Linen, 1), (ItemIds.Leather, 1));
        yield return R(3410, ItemIds.PackFrame, 1, "###/###/# #", (ItemIds.SteelTube, 1), (ItemIds.Leather, 1), (ItemIds.SteelTube, 1), (ItemIds.SteelTube, 1), (ItemIds.Linen, 4),
            (ItemIds.SteelTube, 1), (ItemIds.Leather, 1), (ItemIds.Leather, 1));
        yield return R(3411, ItemIds.SyntheticPack, 1, "###/###/###", (ItemIds.SyntheticFiber, 4), (ItemIds.SyntheticFiber, 4), (ItemIds.SyntheticFiber, 4), (ItemIds.SyntheticFiber, 4),
            (ItemIds.StainlessSheet, 1), (ItemIds.SyntheticFiber, 4), (ItemIds.SyntheticFiber, 4), (ItemIds.SyntheticFiber, 4), (ItemIds.SyntheticFiber, 4));
    }

    /// <summary>Kunstfaser im Elektroofen: aus Steinkohle und Kalk, so viel auf einmal, so lange dauert es.</summary>
    public const int CoalPerFiber = 4, FiberPerRun = 4;
    public const double FiberSeconds = 40;

    /// <summary>Was der Elektroofen macht; Teil von <see cref="Mechanics.Recipes"/>.</summary>
    public static IEnumerable<MachineRecipe> MachineRecipes()
    {
        yield return new(ContainerKind.ElectricFurnace, ItemIds.Coal, ItemIds.SyntheticFiber, FiberPerRun, FiberSeconds, CoalPerFiber, Extra: ItemIds.Lime, ExtraCount: 1);
    }

    /// <summary>Wozu man es braucht (<see cref="ItemCatalog.OtherUses"/>), null für alles andere.</summary>
    public static string? Use(ushort id) => id switch
    {
        ItemIds.ReedStalk => $"Aus zehn Halmen flicht man einen Handkorb, aus {StuffItems.ReedPerRope} dreht man ein Seil",
        ItemIds.SyntheticFiber => "Leicht und reißfest: der Stoff für den Kunstfaserrucksack",
        _ => Bags.Of(id) is { } b ? UseOf(b) : null,
    };

    private static string UseOf(BagDef b)
    {
        string what = b.Use switch
        {
            BagUse.Ore => "nur für Gestein, Erz, Mineralien und Metall",
            BagUse.Ammo => "nur für Pfeile und Bolzen",
            BagUse.Tools => "nur für Werkzeug",
            BagUse.Herbs => "nur für Saatgut und Kräuter",
            _ => "",
        };
        var good = new List<string>();
        if (b.Spoil < 1) good.Add($"Essen verdirbt darin {Slower(b.Spoil)}");
        if (b.Melt < 1) good.Add($"Eis und Schnee schmelzen {Slower(b.Melt)}");
        if (b.Cool < 1) good.Add($"glühendes Metall kühlt {Slower(b.Cool)} ab");
        return $"Steckt in einem Taschenplatz und bringt {b.Slots} Plätze mit{(what.Length > 0 ? ", " + what : "")}{(good.Count > 0 ? ". " + string.Join(", ", good).UpperFirst() : "")}";
    }

    private static string Slower(double factor) => factor switch { 0.5 => "halb so schnell", 0.25 => "viermal so langsam", _ => $"um {(1 - factor) * 100:0} % langsamer" };

    private static string UpperFirst(this string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>Kurztext im Nachschlagewerk; die Gegenstände sagen es über <see cref="Use"/>.</summary>
    public static string Help(ushort id) => "";

    /// <summary>Wo man es findet (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    public static string? Source(ushort id) => id switch
    {
        ItemIds.ReedStalk => "Schilf und Rohrkolben am Ufer mit einem Messer schneiden",
        _ => null,
    };
}
