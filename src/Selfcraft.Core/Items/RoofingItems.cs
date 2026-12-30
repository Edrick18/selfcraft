using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Deckstoffe der Dächer: Holzschindel, roher und gebrannter Dachziegel, Schieferplatte.</summary>
    public const ushort WoodShingle = RoofingItemsFrom, RawRoofTile = RoofingItemsFrom + 1, RoofTile = RoofingItemsFrom + 2, SlatePlate = RoofingItemsFrom + 3;
}

/// <summary>Bauen und Einrichten: Deckstoffe der Dächer (3080–3119), Rezepte und Kurztexte der Dächer (<see cref="Roofs"/>). Rezeptnummern 2200–2249, die Bretterdächer ab 43000.</summary>
public static class RoofingItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.WoodShingle, ItemIds.RawRoofTile, ItemIds.RoofTile, ItemIds.SlatePlate];

    /// <summary>Rezeptnummern: Schindeln, Schieferplatten, dann je Deckung Schräge und First.</summary>
    public const int ShingleRecipe = 2200, SlateRecipe = 2201, RoofRecipes = 2210;

    /// <summary>Rezeptnummern der Bretterdächer (43000–43023; aus alten Brettern 40098 und 40099), je Holz Schräge und First, und wie viele Bretter in jedem der drei Felder liegen.</summary>
    public const int BoardRoofRecipes = 43000, BoardsPerField = 2;

    /// <summary>So viele Schindeln gibt ein Stamm, so viele Platten ein Block Schiefer (vorläufig).</summary>
    public const int ShinglesPerLog = 12, PlatesPerSlate = 3; // ein Block Schiefer gibt so viele Platten wie in Vintage Story Steine

    /// <summary>So viele Dachziegel formt man auf einmal, und so viele passen in eine Brenngrube (vorläufig).</summary>
    public const int TilesFormed = 8, TilesPerPit = 32;

    /// <summary>
    /// Was auf ein Dach kommt und was es trägt: drei Felder Deckung (je <c>Count</c> Stück), drei Felder Holz darunter (je <c>Wood</c> Stück); das gibt
    /// <c>Made</c> Schrägen oder Firste. Ziegel und Kupfer nach Vintage Story, das Strohdach hat eigene Mengen (<see cref="ThatchSlope"/>).
    /// </summary>
    public static readonly (RoofKind Kind, ushort Cover, int Count, ushort Frame, int Wood, int Made)[] Prices =
    [
        (RoofKind.Thatch, ItemIds.DryGrass, ThatchSlope / 4, ItemIds.Stick, 1, 4),
        (RoofKind.Shingle, ItemIds.WoodShingle, 4, ItemIds.Stick, 1, 2), // wie in Vintage Story: ein halber Stamm je Dachstück
        (RoofKind.Tile, ItemIds.RoofTile, 4, Items.Recipes.AnyBoard, 2, 8),
        (RoofKind.Slate, ItemIds.SlatePlate, 3, Items.Recipes.AnyClay, 1, 2), // wie in Vintage Story: neun Schiefersteine und ein Klumpen Ton
        (RoofKind.Copper, ItemIds.CopperPlate, 1, Items.Recipes.AnyBoard, 1, 4),
        (RoofKind.Sheet, ItemIds.SteelPlate, 1, Items.Recipes.AnyBoard, 1, 4),
        (RoofKind.Earth, Earthen.Packed, 1, ItemIds.Stick, 1, 6),
        // Paket Deko: die weiteren Ziegelfarben kosten wie das Ziegeldach; Bambus braucht wie in Vintage Story nur die Stangen (kein Holz darunter)
        .. Content.DecoRoofIds.Colored.Select((tile, i) => ((RoofKind)((int)RoofKind.TileBlack + i), tile, 4, Items.Recipes.AnyBoard, 2, 8)),
        (RoofKind.Bamboo, ItemIds.BambooStakes, 1, 0, 0, 2),
    ];

    /// <summary>Strohdach: so viel Trockengras liegt auf vier Schrägen, so viel auf vier Firsten (wie in Vintage Story), jeweils in vier Feldern.</summary>
    public const int ThatchSlope = 16, ThatchRidge = 24;

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.WoodShingle, "wood_shingle", "Holzschindel", Modern.IconTile(ItemIds.WoodShingle)),
        new(ItemIds.RawRoofTile, "raw_roof_tile", "Ungebrannter Dachziegel", Modern.IconTile(ItemIds.RawRoofTile)),
        new(ItemIds.RoofTile, "roof_tile", "Dachziegel", Modern.IconTile(ItemIds.RoofTile)),
        new(ItemIds.SlatePlate, "slate_plate", "Schieferplatte", Modern.IconTile(ItemIds.SlatePlate)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        // Das Beil liegt neben dem Stamm; über dem Stamm gibt es Feuerholz
        yield return new(ShingleRecipe, new ItemStack(ItemIds.WoodShingle, ShinglesPerLog), [Items.Recipes.AnyLog], ToolKind.Axe) { Shape = "#T" };
        yield return new(SlateRecipe, new ItemStack(ItemIds.SlatePlate, PlatesPerSlate), [BlockIds.Slate], ToolKind.Chisel) { Shape = "T/#" };
        for (int i = 0; i < Prices.Length; i++)
        {
            var (kind, cover, n, frame, wood, made) = Prices[i];
            if (kind == RoofKind.Thatch) // dick gedeckt: vier Felder Gras über drei Stangen
            {
                yield return new(RoofRecipes + 2 * i, new ItemStack(Roofs.Slope(kind), made), [cover, cover, cover, cover, frame, frame, frame])
                    { Shape = "_##/###/##_", Amounts = [n, n, n, n, wood, wood, wood] };
                yield return new(RoofRecipes + 1 + 2 * i, new ItemStack(Roofs.Ridge(kind), made), [cover, cover, cover, cover, frame, frame, frame])
                    { Shape = "_#_/###/###", Amounts = [ThatchRidge / 4, ThatchRidge / 4, ThatchRidge / 4, ThatchRidge / 4, wood, wood, wood] };
                continue;
            }
            if (kind == RoofKind.Slate) // Schiefer liegt in Ton: ein Klumpen statt des Holzes
            {
                yield return new(RoofRecipes + 2 * i, new ItemStack(Roofs.Slope(kind), made), [cover, frame, cover, cover])
                    { Shape = "__#/##_/#__", Amounts = [n, wood, n, n] };
                yield return new(RoofRecipes + 1 + 2 * i, new ItemStack(Roofs.Ridge(kind), made), [frame, cover, cover, cover])
                    { Shape = "##_/#_#", Amounts = [wood, n, n, n] };
                continue;
            }
            if (kind == RoofKind.Bamboo) // drei Stangen wie das Dach selbst gelegt
            {
                yield return new(RoofRecipes + 2 * i, new ItemStack(Roofs.Slope(kind), made), [cover, cover, cover]) { Shape = "__#/_#_/#__", Amounts = [n, n, n] };
                yield return new(RoofRecipes + 1 + 2 * i, new ItemStack(Roofs.Ridge(kind), made), [cover, cover, cover]) { Shape = "_#_/#_#", Amounts = [n, n, n] };
                continue;
            }
            // Die Deckung liegt im Raster wie auf dem Dach: schräg hinauf über dem Holz, beim First von beiden Seiten
            yield return new(RoofRecipes + 2 * i, new ItemStack(Roofs.Slope(kind), made), [cover, cover, frame, cover, frame, frame])
                { Shape = "__#/_##/###", Amounts = [n, n, wood, n, wood, wood] };
            yield return new(RoofRecipes + 1 + 2 * i, new ItemStack(Roofs.Ridge(kind), made), [cover, cover, frame, cover, frame, frame])
                { Shape = "_#_/###/#_#", Amounts = [n, n, wood, n, wood, wood] };
        }
        for (int w = 0; w < Roofs.Woods; w++) // wie in Vintage Story: nur Bretter, sechs je Dachstück
        {
            ushort board = Boards.Of(w);
            int no = w == WoodVariants.Aged ? MoreBlocks.FirstRecipe + 98 : BoardRoofRecipes + 2 * w;
            yield return new(no, new ItemStack(Roofs.Slope(Roofs.Wooden(w)), 1), [board, board, board])
                { Shape = "__#/_#_/#__", Amounts = [BoardsPerField, BoardsPerField, BoardsPerField], Exact = true };
            yield return new(no + 1, new ItemStack(Roofs.Ridge(Roofs.Wooden(w)), 1), [board, board, board])
                { Shape = "_#_/#_#", Amounts = [BoardsPerField, BoardsPerField, BoardsPerField], Exact = true };
        }
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.WoodShingle => $"Dünnes Brettchen, mit dem Beil aus einem Stamm gespalten: ein Stamm gibt {ShinglesPerLog}. Für Schindeldächer",
        ItemIds.RawRoofTile => $"Aus Ton geformt, {TilesFormed} auf einmal. In der Brenngrube werden daraus Dachziegel, bis zu {TilesPerPit} in einer Grube",
        ItemIds.RoofTile => "Gewölbter Ziegel aus gebranntem Ton. Für Ziegeldächer",
        ItemIds.SlatePlate => $"Dünne Platte, mit dem Meißel aus einem Block Schiefer gespalten: ein Block gibt {PlatesPerSlate}. Für Schieferdächer",
        _ when !Roofs.Is(id) => "",
        _ when Roofs.IsRidge(id) => $"{About(Roofs.KindOf(id))}. Der First ist die Spitze des Dachs: Er steigt von beiden Seiten an und passt, wenn das Haus eine ungerade Zahl Blöcke breit ist",
        _ => $"{About(Roofs.KindOf(id))}. Steigt vom Betrachter weg an; Ecken, Kehlen und Giebel entstehen von selbst",
    };

    private static string About(RoofKind kind) => kind switch
    {
        RoofKind.Thatch => "Dickes Dach aus Trockengras auf Stangen. Es brennt",
        RoofKind.Shingle => "Dach aus gespaltenen Holzschindeln. Es brennt",
        RoofKind.Tile => "Dach aus gebrannten Dachziegeln. Es brennt nicht",
        RoofKind.Slate => "Dach aus dünnen Schieferplatten. Es brennt nicht",
        RoofKind.Earth => "Dach aus dunkler Erde auf Stöcken, das erste, das man sich leisten kann. Es brennt nicht",
        RoofKind.Copper => "Dach aus Kupferblech mit hohen Falzen, grün angelaufen. Es brennt nicht",
        RoofKind.WoodAged => "Dach aus alten Brettern, verblichen und voller Wurmlöcher, wie an einem Haus, das schon lange steht. Es brennt",
        _ when Roofs.IsWooden(kind) => "Dach nur aus Brettern, über jeder Fuge liegt ein Deckbrett. Es brennt",
        _ when Roofs.IsCeramic(kind) => "Dach aus gebrannten Dachziegeln. Es brennt nicht",
        RoofKind.Bamboo => "Dach aus halben Bambusrohren, mit Querstangen festgebunden. Es brennt",
        RoofKind.AgedThatch => "Strohdach, das im Wasserfass grau und moosig geworden ist, wie an einem Haus, das schon lange steht. Es brennt",
        _ => "Dach aus Wellblech auf Trägern aus Stahl. Es brennt nicht",
    };
}
