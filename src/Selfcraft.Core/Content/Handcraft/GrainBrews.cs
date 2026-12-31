using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Bier, Reiswein und ihre Brände aus Getreide- und Maniokmehl wie in Vintage Story (recipes/barrel/cider.json: ein Liter Wasser und ein Mehl geben in 14 Tagen
/// 0,2 Liter). Dort gärt das Mehl gleich im Wasser; hier ist es wie beim Malz erst die Maische, dann das Bier. Dazu der Brand aus Met. Gegenstände 29370–29429.
/// </summary>
public static class GrainBrews
{
    /// <summary>Eine Sorte: Mehl, Namen von Maische, Bier und Brand, Farben ihrer Spiegel; <paramref name="Foam"/>: Auf dem Bier steht Schaum.</summary>
    public sealed record Sort(string Key, ushort Flour, string Mash, string Brew, string Spirit, (byte R, byte G, byte B) MashColor, (byte R, byte G, byte B) BrewColor, (byte R, byte G, byte B) SpiritColor, bool Foam = true);

    /// <summary>Die Reihenfolge steckt in den Kennungen.</summary>
    public static readonly Sort[] All =
    [
        new("spelt", ItemIds.Flour, "Dinkelmaische", "Dinkelbier", "Dinkelkorn", (206, 178, 124), (214, 150, 50), (232, 224, 192)),
        new("rye", ItemIds.RyeFlour, "Roggenmaische", "Roggenbier", "Roggenkorn", (168, 136, 98), (142, 78, 32), (226, 208, 166)),
        new("rice", ItemIds.RiceFlour, "Reismaische", "Reiswein", "Reisbrand", (226, 220, 204), (232, 222, 170), (226, 232, 228), Foam: false),
        new("amaranth", ItemIds.AmaranthFlour, "Amaranthmaische", "Amaranthbier", "Amaranthbrand", (196, 142, 122), (186, 88, 58), (236, 212, 200)),
        new("cassava", ItemIds.CassavaFlour, "Maniokmaische", "Maniokbier", "Maniokbrand", (218, 208, 178), (226, 208, 144), (228, 230, 208)),
    ];

    public const int Count = 5;

    /// <summary>Farbe des Metbrands.</summary>
    private static readonly (byte R, byte G, byte B) MeadColor = (242, 206, 118);

    private const ushort First = HandIds.FirstItem + 70;

    public static ushort Mash(int k) => (ushort)(First + k);
    public static ushort MashBucket(int k) => (ushort)(First + 5 + k);
    public static ushort Brew(int k) => (ushort)(First + 10 + k);
    public static ushort BrewBucket(int k) => (ushort)(First + 15 + k);
    public static ushort BrewCup(int k) => (ushort)(First + 20 + k);

    /// <summary>Brände: die fünf Sorten, dahinter der aus Met.</summary>
    public const int Spirits = Count + 1;
    public static ushort Spirit(int k) => (ushort)(First + 25 + k);
    public static ushort SpiritBucket(int k) => (ushort)(First + 35 + k);
    public static ushort SpiritCup(int k) => (ushort)(First + 45 + k);

    public static string SpiritName(int k) => k < Count ? All[k].Spirit : "Metbrand";
    private static string SpiritKey(int k) => k < Count ? All[k].Key : "honey_wine";

    /// <summary>Kacheln der Spiegel: Maische, Bier, Brand.</summary>
    public const int Surfaces = Count + Count + Spirits;

    /// <summary>Farbe eines Spiegels, ob Schaum darauf steht und ob Schrot darin schwimmt.</summary>
    public static ((byte R, byte G, byte B) Color, bool Foam, bool Grist) SurfaceOf(int k) =>
        k < Count ? (All[k].MashColor, false, true) : k < 2 * Count ? (All[k - Count].BrewColor, All[k - Count].Foam, false)
        : (k < 3 * Count ? All[k - 2 * Count].SpiritColor : MeadColor, false, false);

    /// <summary>Steht auf dem Becher Schaum?</summary>
    public static bool Foams(ushort liquid) => liquid >= Brew(0) && liquid < Brew(Count) && All[liquid - Brew(0)].Foam;

    /// <summary>Kennt das Fass diese Maische?</summary>
    public static bool IsMash(ushort liquid) => liquid >= Mash(0) && liquid < Mash(Count);

    /// <summary>Hinten an <see cref="Drinks.All"/>.</summary>
    public static IEnumerable<Drinks.Drink> DrinkList()
    {
        for (int k = 0; k < Count; k++)
            yield return new(All[k].Mash, Mash(k), MashBucket(k), 0, Ferments: Brew(k), Hours: Drinks.AleHours, Per: Drinks.AleLiters) { Work = true, Surface = k };
        for (int k = 0; k < Count; k++)
            yield return new(All[k].Brew, Brew(k), BrewBucket(k), BrewCup(k), Alcohol: Drinks.FermentedAlcohol) { Work = true, Surface = Count + k, Distils = Spirit(k) };
        for (int k = 0; k < Spirits; k++)
            yield return new(SpiritName(k), Spirit(k), SpiritBucket(k), SpiritCup(k), Alcohol: Drinks.DistilledAlcohol, Distilled: true) { Work = true, Surface = 2 * Count + k };
    }

    /// <summary>Hinten an <see cref="Barrels.All"/>: ein Mehl je Liter Wasser, wie das Malz.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
        Enumerable.Range(0, Count).Select(k => new Barrels.Recipe(ItemIds.WaterLiquid, All[k].Flour, 1, Mash(k), 0, 1, Hours: Barrels.MashHours));

    public static IEnumerable<ItemDef> Defs()
    {
        for (int k = 0; k < Count; k++)
        {
            var s = All[k];
            int mash = HandcraftPack.Tile(HandcraftPack.TileBrew + k), brew = mash + Count;
            yield return new(Mash(k), $"{s.Key}_mash_liquid", $"{s.Mash} (Liter)", mash);
            yield return new(MashBucket(k), $"bucket_{s.Key}_mash", $"Eimer mit {s.Mash}", mash);
            yield return new(Brew(k), $"{s.Key}_ale_liquid", $"{s.Brew} (Liter)", brew);
            yield return new(BrewBucket(k), $"bucket_{s.Key}_ale", $"Eimer mit {s.Brew}", brew);
            yield return new(BrewCup(k), $"cup_{s.Key}_ale", $"Becher {s.Brew}", brew, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Grain));
        }
        for (int k = 0; k < Spirits; k++)
        {
            int tile = HandcraftPack.Tile(HandcraftPack.TileBrew + 2 * Count + k);
            yield return new(Spirit(k), $"{SpiritKey(k)}_spirit_liquid", $"{SpiritName(k)} (Liter)", tile);
            yield return new(SpiritBucket(k), $"bucket_{SpiritKey(k)}_spirit", $"Eimer mit {SpiritName(k)}", tile);
            yield return new(SpiritCup(k), $"cup_{SpiritKey(k)}_spirit", $"Becher {SpiritName(k)}", tile, new FoodInfo(Drinks.FermentedSatiety, k < Count ? FoodGroup.Grain : FoodGroup.Fruit));
        }
    }

    /// <summary>Für das Nachschlagewerk: vom Mehl zum Becher; das Brennen steht bei allen anderen Bränden.</summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        for (int k = 0; k < Count; k++)
            yield return new(ContainerKind.Barrel, All[k].Flour, BrewCup(k), Drinks.AleLiters, 1, ItemIds.Cup,
                $"{All[k].Mash} (Wasser und Mehl im Fass) {Drinks.AleHours / 24:0} Spieltage stehen lassen: je {Drinks.AleLiters} l wird 1 l {All[k].Brew}. "
                + "Mit dem Tonbecher schöpfen. Es steigt leicht zu Kopf.");
    }
}
