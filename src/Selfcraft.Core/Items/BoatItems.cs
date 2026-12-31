using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Boote: 2560–2599. Die ersten acht in der Reihenfolge von BoatKind: das Floß, sonst der Kiel, mit dem der Bau beginnt
    public const ushort Raft = BoatItemsFrom, RowBoatKeel = BoatItemsFrom + 1, BargeKeel = BoatItemsFrom + 2, SailBoatKeel = BoatItemsFrom + 3,
        TrawlerKeel = BoatItemsFrom + 4, SteamerKeel = BoatItemsFrom + 5, ElectricKeel = BoatItemsFrom + 6, FoilKeel = BoatItemsFrom + 7;
    public const ushort Paddle = BoatItemsFrom + 8, Sailcloth = BoatItemsFrom + 9, TrawlNet = BoatItemsFrom + 10, Propeller = BoatItemsFrom + 11;
}

/// <summary>Gegenstände, Rezepte (1540–1579) und Kurztexte der Boote (<see cref="Boats"/>). Mengen und Werte vorläufig.</summary>
public static class BoatItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
    [
        ItemIds.Raft, ItemIds.RowBoatKeel, ItemIds.BargeKeel, ItemIds.SailBoatKeel, ItemIds.TrawlerKeel, ItemIds.SteamerKeel, ItemIds.ElectricKeel, ItemIds.FoilKeel,
        ItemIds.Paddle, ItemIds.Sailcloth, ItemIds.TrawlNet, ItemIds.Propeller,
    ];

    private static int Icon(ushort id) => Modern.IconTile(id);

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.Raft, "raft", "Floß", Icon(ItemIds.Raft)),
        new(ItemIds.RowBoatKeel, "keel_rowboat", "Kiel (Ruderboot)", Icon(ItemIds.RowBoatKeel)),
        new(ItemIds.BargeKeel, "keel_barge", "Kiel (Lastkahn)", Icon(ItemIds.BargeKeel)),
        new(ItemIds.SailBoatKeel, "keel_sailboat", "Kiel (Segelboot)", Icon(ItemIds.SailBoatKeel)),
        new(ItemIds.TrawlerKeel, "keel_trawler", "Kiel (Fischkutter)", Icon(ItemIds.TrawlerKeel)),
        new(ItemIds.SteamerKeel, "keel_steamer", "Kiel (Dampfboot)", Icon(ItemIds.SteamerKeel)),
        new(ItemIds.ElectricKeel, "keel_electric", "Kiel (Elektroboot)", Icon(ItemIds.ElectricKeel)),
        new(ItemIds.FoilKeel, "keel_foil", "Kiel (Tragflügelboot)", Icon(ItemIds.FoilKeel)),
        new(ItemIds.Paddle, "paddle", "Paddel", Icon(ItemIds.Paddle)),
        new(ItemIds.Sailcloth, "sailcloth", "Segeltuch", Icon(ItemIds.Sailcloth)),
        new(ItemIds.TrawlNet, "trawl_net", "Schleppnetz", Icon(ItemIds.TrawlNet)),
        new(ItemIds.Propeller, "propeller", "Schiffsschraube", Icon(ItemIds.Propeller)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort log = Items.Recipes.AnyLog, boards = Items.Recipes.AnyBoard, cord = ItemIds.Cordage, st = ItemIds.SteelPlate,
            cu = Metals.Ingot(Metal.Copper), bz = Metals.Ingot(Metal.Bronze), fe = Metals.Ingot(Metal.Iron);
        // Floß: zwölf Stämme, mit drei Seilen gebunden (Vintage Story ebenso); geht in den ersten Tagen, nur mit dem Beil
        yield return R(1540, ItemIds.Raft, 1, "###/###/###", (log, 2), (ItemIds.Rope, 1), (log, 2), (log, 2), (ItemIds.Rope, 1), (log, 2), (log, 2), (ItemIds.Rope, 1), (log, 2));
        yield return new(1541, new ItemStack(ItemIds.Paddle, 1), [log, ItemIds.Rope, log, ItemIds.Rope]) { Shape = "##/##" }; // wie in Vintage Story
        // Kiele liegen im Raster wie im Boot: unten der Balken, vorn der Steven, in der Mitte das Metall der Epoche
        const string keel = "__#/###";
        yield return R(1542, ItemIds.RowBoatKeel, 1, keel, (log, 1), (log, 1), (cu, 1), (log, 1));
        yield return R(1543, ItemIds.BargeKeel, 1, keel, (log, 2), (log, 2), (bz, 2), (log, 2));
        // Vintage Story (Segelboot): 9 Stämme, 8 Brennholz und 3 für die Rollbahn, 2 Lot mit Winkel; Metall steckt keines darin
        ushort plumb = Content.ToolItems.PlumbAndSquare;
        yield return R(1544, ItemIds.SailBoatKeel, 1, "#_#/_#_/###", (plumb, 1), (plumb, 1), (ItemIds.Firewood, 11), (log, 3), (log, 3), (log, 3));
        yield return R(1545, ItemIds.TrawlerKeel, 1, "#_#/###", (log, 2), (log, 2), (log, 2), (ItemIds.IronPlate, 2), (log, 2));
        yield return R(1546, ItemIds.SteamerKeel, 1, keel, (st, 2), (st, 2), (fe, 4), (st, 2));
        yield return R(1547, ItemIds.ElectricKeel, 1, keel, (st, 1), (st, 2), (boards, 4), (st, 2));
        yield return R(1548, ItemIds.FoilKeel, 1, keel, (st, 1), (st, 2), (ItemIds.CircuitBoard, 1), (st, 2)); // sie hält das Boot auf den Flügeln gerade
        yield return R(1549, ItemIds.Sailcloth, 1, "#/#/#", (cord, 1), (ItemIds.Linen, 2), (ItemIds.Tallow, 1)); // genäht und gegen die Nässe gefettet
        yield return R(1550, ItemIds.TrawlNet, 1, "###/###", (cord, 4), (cord, 4), (cord, 4), (boards, 2), (ItemIds.StoneChunk, 4), (boards, 2));
        yield return R(1551, ItemIds.Propeller, 1, "_#_/###", (ItemIds.BronzePlate, 1), (ItemIds.BronzePlate, 1), (fe, 1), (ItemIds.BronzePlate, 1));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.Raft => $"Schwimmt gleich, sobald es im Wasser liegt, und trägt {Boats.Get(BoatKind.Raft).Seats.Length} Leute. Zum Fahren gehört ein Paddel in die Hand.",
        ItemIds.Paddle => "Damit fährt man das Floß. Zwei davon sind die Riemen für Ruderboot und Lastkahn.",
        ItemIds.Sailcloth => "Festes, gefettetes Tuch aus Leinen für den Fischkutter.",
        ItemIds.TrawlNet => "Hängt am Heck des Fischkutters und fängt in Fahrt.",
        ItemIds.Propeller => "Treibt Elektroboot und Tragflügelboot an.",
        Content.LateIds.RubberBoat => $"Zusammengepackt passt es in ein Feld. Im Wasser ist es gleich fertig und trägt {Boats.Get(BoatKind.Rubber).Seats.Length} Leute, die Riemen sind dran. Ein Linksklick packt es wieder ein.",
        _ when Boats.OfItem(id) is { } boat => KeelHelp(boat),
        _ => "",
    };

    /// <summary>Beim Ansehen eines angefangenen Boots: was gerade daran kommt und wie viel davon fehlt; leer, wenn es fertig ist.</summary>
    public static string Missing(BoatDef boat, int step, int added) => step >= boat.Steps.Length ? ""
        : $"{boat.Steps[step].Name}: noch {boat.Steps[step].Count - added} × {Items.Recipes.IngredientName(boat.Steps[step].Item)}";

    /// <summary>Was aus dem Kiel wird und was der Reihe nach noch daran muss, aus den Werten des Boots.</summary>
    private static string KeelHelp(BoatDef boat)
    {
        string parts = string.Join(", ", boat.Steps.Select(s => $"{s.Count} × {Items.Recipes.IngredientName(s.Item)}"));
        string hold = boat.Storage > 0 ? $" und {boat.Storage} Fächer Laderaum" : "";
        return $"Schwimmt der Kiel, wird daraus Stück für Stück ein {boat.Name} mit {boat.SeatsAtFirst} Plätzen{hold}. Der Reihe nach kommt daran: {parts}.";
    }
}
