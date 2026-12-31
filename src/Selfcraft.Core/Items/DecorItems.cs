using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Schmuck: ungebrannter Blumentopf, ungebrannte Blumenschale, Geweih.</summary>
    public const ushort RawFlowerPot = DecorItemsFrom, RawFlowerBowl = DecorItemsFrom + 1, Antler = DecorItemsFrom + 2;
}

/// <summary>Bauen und Einrichten, Gruppe „Schmuck“ (<see cref="Decor"/>): Gegenstände (3120–3159), Rezepte und Kurztexte. Rezeptnummern 2350–2399.</summary>
public static class DecorItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.RawFlowerPot, ItemIds.RawFlowerBowl, ItemIds.Antler];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.RawFlowerPot, "raw_flower_pot", "Ungebrannter Blumentopf", Modern.IconTile(ItemIds.RawFlowerPot)),
        new(ItemIds.RawFlowerBowl, "raw_flower_bowl", "Ungebrannte Blumenschale", Modern.IconTile(ItemIds.RawFlowerBowl)),
        new(ItemIds.Antler, "antler", "Rehgehörn", Modern.IconTile(ItemIds.Antler)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort grass = ItemIds.DryGrass, stick = ItemIds.Stick;
        // Schilfmatte: acht Halme, mit dem Messer auf Länge geschnitten (Vintage Story ebenso)
        yield return new(2350, new ItemStack(Decor.ReedMat, 1), [ItemIds.ReedStalk, ItemIds.ReedStalk, ItemIds.ReedStalk, ItemIds.ReedStalk], ToolKind.Knife)
            { Shape = "##T/##_", Amounts = [2, 2, 2, 2] };
        yield return R(2351, Decor.StrawMat, 3, "##/##", (grass, 1), (grass, 1), (grass, 1), (grass, 1));
        yield return new(2352, new ItemStack(Decor.FurRug, 1), [ItemIds.Hide], ToolKind.Knife) { Shape = "T/#", Amounts = [2] };
        foreach (var d in Dyes.All) // 2353–2362
            yield return R(2353 + (int)d, Decor.RugOf(d), 6, "##", (ItemIds.LinenOf(d), 1), (ItemIds.LinenOf(d), 1));
        for (int i = 0; i < Decor.PictureCount; i++) // 2363–2371: Farbe, Leinwand, Rahmen
            yield return R(2363 + i, Decor.PictureOf(i), 1, "#/#/#", (ItemIds.DyeOf(Decor.Motifs[i].Dyes[0]), 1), (ItemIds.Linen, 1), (Items.Recipes.AnyBoard, 1));
        for (int i = Decor.PictureCount; i < Decor.Motifs.Length; i++) // 2372, 2373
            yield return R(2363 + i, Decor.PictureOf(i), 1, "##/##/##", (ItemIds.DyeOf(Decor.Motifs[i].Dyes[0]), 1), (ItemIds.DyeOf(Decor.Motifs[i].Dyes[1]), 1),
                (ItemIds.Linen, 1), (ItemIds.Linen, 1), (Items.Recipes.AnyBoard, 1), (Items.Recipes.AnyBoard, 1));
        ushort boards = Items.Recipes.AnyBoard;
        yield return R(2374, Decor.Planter, 2, "###/###", (boards, 1), (BlockIds.Dirt, 1), (boards, 1), (boards, 1), (boards, 1), (boards, 1));
        foreach (var d in Dyes.All) // 2375–2384: das Tuch an der Stange
            yield return R(2375 + (int)d, Decor.HangingOf(d), 2, "#/#", (stick, 1), (ItemIds.LinenOf(d), 1));
        yield return R(2385, Decor.Antlers, 1, "#/#", (ItemIds.Antler, 1), (boards, 4));
        yield return R(2386, Decor.Wreath, 1, "_#_/###/_#_", (grass, 1), (grass, 1), (ItemIds.Berries, 2), (grass, 1), (grass, 1));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        Decor.ReedMat => "Matte aus Schilfhalmen, dicht an dicht verflochten. Liegt auf dem Boden, man läuft darüber; mehrere wachsen zu einer großen zusammen",
        Decor.StrawMat => "Geflochtene Matte aus Trockengras. Liegt auf dem Boden, man läuft darüber; mehrere wachsen zu einer großen zusammen",
        Decor.FurRug => "Ein Fell für den Boden; mehrere nebeneinander werden zu einem großen",
        ItemIds.RawFlowerPot => "Aus Ton geformt; wird in der Brenngrube zum Blumentopf",
        ItemIds.RawFlowerBowl => "Aus Ton geformt; wird in der Brenngrube zur Blumenschale",
        _ when Clays.Base(id) == Decor.FlowerPot => "Für eine Pflanze. Rechtsklick mit Blume, Farn, Pilz, Kaktus oder Eichensamen stellt sie hinein, mit leerer Hand nimmst du sie heraus",
        _ when Clays.Base(id) == Decor.FlowerBowl => "Flache Schale für drei kleine Pflanzen. Rechtsklick stellt sie hinein, mit leerer Hand nimmst du sie heraus",
        Decor.Planter => "Kübel aus Brettern für drei Pflanzen. Mehrere nebeneinander bilden einen Kasten",
        ItemIds.Antler => "Vom Rehbock: im März abgeworfen am Boden oder aus dem Kadaver. Auf ein Brett gesetzt, schmückt es die Wand",
        Decor.Antlers => "Jagdbeute auf einem Brett, für die Wand",
        Decor.Wreath => "Aus Stroh gebunden, mit Beeren. Hängt an der Wand",
        _ when Decor.IsHanging(id) => "Gewebtes Tuch an einer Stange für die Wand. Rechtsklick mit demselben Behang verlängert ihn nach unten; gleiche nebeneinander werden zu einem breiten",
        _ when Decor.IsWidePicture(id) => "Gemälde über zwei Blöcke an einer Wand. Rechtsklick mit leerer Hand zeigt ein anderes Motiv",
        _ when Decor.IsPicture(id) => "Gemälde im Holzrahmen für die Wand. Rechtsklick mit leerer Hand zeigt ein anderes Motiv",
        _ when Decor.IsWoven(id) => "Gewebter Teppich mit Bordüre und Fransen. Gleiche nebeneinander wachsen zu einem großen zusammen",
        _ => "",
    };
}
