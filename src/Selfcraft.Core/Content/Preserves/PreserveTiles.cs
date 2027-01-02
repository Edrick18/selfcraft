using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln des Pakets Preserves (gemalt in <c>TextureAtlas.Preserves.cs</c>). Jede Füllung gibt es klar und trüb, dazu ein Etikett in ihrer Farbe. Was aus derselben Farbe
/// ist, teilt sich eine Füllung: So gibt es wenige Netze, auch wenn viele Gläser nebeneinanderstehen.
/// </summary>
public static class PreserveTiles
{
    /// <summary>Stücke nach Farbe; Gerichte aus dem Topf; Marmelade rot, golden, violett.</summary>
    public const int Red = 0, Orange = 1, Yellow = 2, Green = 3, Violet = 4, Pale = 5, Brown = 6, Meat = 7, Stew = 8, Greens = 9, Porridge = 10, Soup = 11, Jam = 12, JamGold = 13, JamViolet = 14,
        Fills = 15;

    public const int Clear = 0, Cloudy = Clear + Fills, Label = Cloudy + Fills;

    /// <summary>Verdorbenes, Schimmel, Schaum; Gummi; Weißblech, Dosendeckel, Rost; Kork, Wachs; Kupferkessel, Gusseisen, Druckmesser; heißes und kochendes Wasser; leeres Etikett.</summary>
    public const int Spoiled = Label + Fills, Mold = Spoiled + 1, Foam = Spoiled + 2, Gum = Spoiled + 3, Tin = Spoiled + 4, TinLid = Spoiled + 5, Rust = Spoiled + 6, Cork = Spoiled + 7, Wax = Spoiled + 8,
        Copper = Spoiled + 9, Iron = Spoiled + 10, Gauge = Spoiled + 11, Water = Spoiled + 12, Boil = Spoiled + 13, Paper = Spoiled + 14, Count = Spoiled + 15;

    /// <summary>Ohne im Verzeichnis nachzuschlagen: auch während die Blockliste entsteht.</summary>
    public static int Tile(int k) => World.BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Preserves) + k;

    public static bool IsTile(int tile) => tile >= Tile(0) && tile < Tile(Count);

    /// <summary>Die Füllung, der diese Zutat gleicht.</summary>
    public static int FillOf(ushort piece)
    {
        if (World.Mushrooms.Of(piece) is not null) return Brown;
        return piece switch
        {
            ItemIds.Carrot or ItemIds.PumpkinSlice => Orange,
            ItemIds.PineappleSlice => Yellow,
            ItemIds.Cabbage or ItemIds.Soybean or ItemIds.PickledVegetables or ItemIds.PickledSoybeans => Green,
            ItemIds.Grapes => Violet,
            ItemIds.Onion or ItemIds.Turnip or ItemIds.Parsnip or ItemIds.Cassava or ItemIds.Fennel or ItemIds.Sauerkraut or ItemIds.RawFillet or ItemIds.CuredFish or ItemIds.RawPoultry or ItemIds.CuredPoultry => Pale,
            ItemIds.Peanut or ItemIds.RawMussel => Brown,
            _ when Cooking.CanSortOf(piece) == CanSort.Meat => Meat,
            _ => FruitFill(piece),
        };
    }

    private static int FruitFill(ushort piece)
    {
        foreach (var (kind, fill) in Fruits)
            if (OrchardItems.Fruit(kind) == piece) return fill;
        return Red; // Beeren, Kirschen, Granatapfel, Kaktusfrucht
    }

    private static readonly (FruitKind Kind, int Fill)[] Fruits =
    [
        (FruitKind.PinkApple, Yellow), (FruitKind.YellowApple, Yellow), (FruitKind.Mango, Orange), (FruitKind.Olive, Green), (FruitKind.Orange, Orange), (FruitKind.Peach, Orange), (FruitKind.Pear, Yellow),
        (FruitKind.Breadfruit, Pale), (FruitKind.Lychee, Pale),
    ];

    /// <summary>Die vier Lagen im Gefäß von unten nach oben; −1, wo nichts ist. Ein Gericht füllt je Portion zwei Lagen.</summary>
    public static (int A, int B, int C, int D) Layers(ItemStack s)
    {
        Span<int> at = [-1, -1, -1, -1];
        if (Canning.MealIn(s) is { } meal)
        {
            int fill = meal switch { MealKind.MeatStew => Stew, MealKind.VegetableStew => Greens, MealKind.Porridge => Porridge, MealKind.Soup => Soup, _ => JamFill(s) };
            for (int i = 0; i < Canning.PortionsIn(s) * 2; i++) at[i] = fill;
        }
        else
        {
            var pieces = Canning.PiecesIn(s);
            for (int i = 0; i < pieces.Count && i < 4; i++) at[i] = FillOf(pieces[i]);
        }
        return (at[0], at[1], at[2], at[3]);
    }

    private static int JamFill(ItemStack s)
    {
        foreach (ushort id in Cooking.Ingredients(Canning.MixOf(s)))
            if (Cooking.CanSortOf(id) == CanSort.Fruit) return FillOf(id) switch { Violet => JamViolet, Orange or Yellow or Green or Pale => JamGold, _ => Jam };
        return Jam;
    }
}
