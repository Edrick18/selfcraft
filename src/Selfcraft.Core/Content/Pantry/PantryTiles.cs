using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln des Pakets Pantry, gemalt in <c>TextureAtlas.Pantry.cs</c>. Es sind Oberflächen für die Modelle; Symbole braucht es keine, alles steht im Fach als sein Körper.
/// Nur hinten anfügen.
/// </summary>
public static class PantryTiles
{
    public const int CoffeeLeaf = 0, YoungLeaf = 1, CherryGreen = 2, CherryRed = 3, Blossom = 4, Bark = 5, CaneStem = 6, CaneLeaf = 7, CanePlume = 8, Foliage = 9, CocoaLeaf = 10, Flush = 11,
        PodGreen = 12, PodRipe = 13, Pulp = 14, BeetLeaf = 15, BeetRoot = 16;

    /// <summary>Bohnen: Rohkaffee bis verbrannt (fünf Stufen), nass aus dem Fass, Kakao roh und geröstet; Pulver hell bis dunkel.</summary>
    public const int Beans = 17, WetBeans = Beans + 5, CocoaRaw = Beans + 6, CocoaRoast = Beans + 7, Powder = Beans + 8;

    public const int Coffee = Powder + 3, MilkCoffee = Coffee + 1, Dark = Coffee + 2, MilkChoc = Coffee + 3, Drink = Coffee + 4;

    public const int Sugar = Drink + 1, Loaf = Sugar + 1, Massecuite = Sugar + 2, Charred = Sugar + 3;

    /// <summary>Spiegel der Flüssigkeiten in der Reihenfolge von <see cref="PantryRules.DrinkList"/>.</summary>
    public const int Sap = Charred + 1, Syrup = Sap + 1, Molasses = Sap + 2, Vinegar = Sap + 3;

    public const int Copper = Vinegar + 1, Tin = Copper + 1, Steel = Copper + 2, Shell = Copper + 3, Filter = Copper + 4, Glaze = Copper + 5, Mother = Copper + 6;

    public const int Amber = Mother + 1, HerbSweet = Amber + 1, RedSweet = Amber + 2, Wine = Amber + 3, Crust = Amber + 4, Compote = Crust + 1, Wilted = Compote + 1;

    /// <summary>Spiegel der übrigen Becher, damit man sie im Fach unterscheidet: milder Kaffee hell und durchscheinend, kräftiger fast schwarz, Espresso unter Crema.</summary>
    public const int MildCoffee = Wilted + 1, StrongCoffee = MildCoffee + 1, Crema = MildCoffee + 2;

    public const int Count = Crema + 1;

    public static int First => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Pantry);
    public static int Tile(int k) => First + k;
    public static bool IsTile(int tile) => tile >= First && tile < First + Count;
}
