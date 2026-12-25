using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Deckstoffe der Dächer: Holzschindel, roher und gebrannter Dachziegel, Schieferplatte.</summary>
    public const ushort WoodShingle = RoofingItemsFrom, RawRoofTile = RoofingItemsFrom + 1, RoofTile = RoofingItemsFrom + 2, SlatePlate = RoofingItemsFrom + 3;
}

/// <summary>Bauen und Einrichten: Deckstoffe der Dächer (3080–3119), Rezepte und Kurztexte der Dächer (<see cref="Roofs"/>). Rezeptnummern 2200–2249.</summary>
public static class RoofingItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.WoodShingle, ItemIds.RawRoofTile, ItemIds.RoofTile, ItemIds.SlatePlate];

    /// <summary>Rezeptnummern: Schindeln, Schieferplatten, dann je Deckung Schräge und First.</summary>
    public const int ShingleRecipe = 2200, SlateRecipe = 2201, RoofRecipes = 2210;

    /// <summary>So viele Schindeln gibt ein Stamm, so viele Platten ein Block Schiefer (vorläufig).</summary>
    public const int ShinglesPerLog = 12, PlatesPerSlate = 12;

    /// <summary>So viele Dachziegel formt man auf einmal, und so viele passen in eine Brenngrube (vorläufig).</summary>
    public const int TilesFormed = 8, TilesPerPit = 32;

    /// <summary>
    /// Was auf ein Dach kommt und was es trägt: drei Felder Deckung (je <c>Cover</c> Stück), drei Felder Holz darunter; das gibt
    /// <c>Made</c> Schrägen oder Firste (vorläufig).
    /// </summary>
    public static readonly (RoofKind Kind, ushort Cover, int Count, ushort Frame, int Made)[] Prices =
    [
        (RoofKind.Thatch, ItemIds.DryGrass, 2, ItemIds.Stick, 4),
        (RoofKind.Shingle, ItemIds.WoodShingle, 4, ItemIds.Stick, 4),
        (RoofKind.Tile, ItemIds.RoofTile, 2, Items.Recipes.AnyPlanks, 8),
        (RoofKind.Slate, ItemIds.SlatePlate, 4, Items.Recipes.AnyPlanks, 4),
        (RoofKind.Copper, ItemIds.CopperPlate, 1, Items.Recipes.AnyPlanks, 8),
        (RoofKind.Sheet, ItemIds.SteelPlate, 1, Items.Recipes.AnyPlanks, 8),
        (RoofKind.Earth, Earthen.Packed, 1, ItemIds.Stick, 6),
    ];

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
            var (kind, cover, n, frame, made) = Prices[i];
            // Die Deckung liegt im Raster wie auf dem Dach: schräg hinauf über dem Holz, beim First von beiden Seiten
            yield return new(RoofRecipes + 2 * i, new ItemStack(Roofs.Slope(kind), made), [cover, cover, frame, cover, frame, frame])
                { Shape = "__#/_##/###", Amounts = [n, n, 1, n, 1, 1] };
            yield return new(RoofRecipes + 1 + 2 * i, new ItemStack(Roofs.Ridge(kind), made), [cover, cover, frame, cover, frame, frame])
                { Shape = "_#_/###/#_#", Amounts = [n, n, 1, n, 1, 1] };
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
        _ => "Dach aus Wellblech auf Trägern aus Stahl. Es brennt nicht",
    };
}
