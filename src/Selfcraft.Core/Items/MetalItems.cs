using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Gegenstände und Rezepte der Gruppe Metall: Rüstung, Kettenringe, Plättchen, Schilde und Sägen aus Schwarzbronze, Meteoreisen, Silber und Gold, dazu der
/// Metallbruch (Items/MetalItems.Scrap.cs). Gegenstände 28800–29099, Rezepte 51000–51999. Zahlen aus Vintage Story (armor.json, roundshield.json, saw.json).
/// Die Kennungen stecken in Spielständen: nie umsortieren, nur anhängen.
/// </summary>
public static partial class MetalItems
{
    public const ushort First = 28800, End = 29100;

    /// <summary>Die Teile des Baukastens (<see cref="ArmorParts"/>), je Metall ein Block mit Luft dahinter.</summary>
    public const ushort BlackArmor0 = First, MeteorArmor0 = First + 50, SilverArmor0 = First + 90, GoldArmor0 = First + 110;

    public const ushort Rings0 = First + 130, Platelets0 = First + 134;

    /// <summary>Buckler, Rundschild und Turmschild je Metall, Sägeblätter und Sägen.</summary>
    public const ushort Shield0 = First + 140, SawBlade0 = First + 155, Saw0 = First + 160;

    /// <summary>Das geschneiderte Polster je Stelle; seine Farbe steht in <see cref="ItemStack.Hue"/> (Content/Clothing/Wardrobe.Tailored.cs).</summary>
    public const ushort Tailored0 = First + 200;

    public const int FirstRecipe = 51000;

    private const int ShieldRecipe = FirstRecipe + 130, SawRecipe = FirstRecipe + 150, BellowsRecipe = FirstRecipe + 180, TailorRecipe = FirstRecipe + 182;

    /// <summary>In der Reihenfolge der Kennungen (neue nur hinten anfügen).</summary>
    public static readonly Metal[] ArmorMetals = [Metal.BlackBronze, Metal.MeteoricIron, Metal.Silver, Metal.Gold];

    public static bool Is(ushort id) => id is >= First and < End;

    /// <summary>Die erste Kennung der Rüstungsteile aus diesem Metall.</summary>
    internal static ushort ArmorOf(Metal m) => m switch
    {
        Metal.BlackBronze => BlackArmor0,
        Metal.MeteoricIron => MeteorArmor0,
        Metal.Silver => SilverArmor0,
        _ => GoldArmor0,
    };

    /// <summary>
    /// Die Bauarten je Metall wie in Vintage Story: Schuppen und Brigantine nicht aus den weichen Edelmetallen, Lamellen nur aus Kupfer und den Bronzen.
    /// </summary>
    internal static ArmorForm[] FormsOf(Metal m) => m switch
    {
        Metal.BlackBronze => [ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine],
        Metal.MeteoricIron => [ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Brigandine],
        _ => [ArmorForm.Chain, ArmorForm.Plate],
    };

    private static ushort Row(ushort first, Metal m, int count = 4) => Array.IndexOf(ArmorMetals, m) is var i && i >= 0 && i < count ? (ushort)(first + i) : (ushort)0;

    /// <summary>Kettenringe, Plättchen, Säge und Sägeblatt aus diesem Metall; 0, wenn es die hier nicht gibt.</summary>
    internal static ushort RingsOf(Metal m) => Row(Rings0, m);

    internal static ushort PlateletsOf(Metal m) => Row(Platelets0, m, 2);

    internal static ushort SawOf(Metal m) => Row(Saw0, m);

    internal static ushort BladeOf(Metal m) => Row(SawBlade0, m);

    internal static bool IsRings(ushort id) => id >= Rings0 && id < Rings0 + 4;

    internal static bool IsPlatelets(ushort id) => id >= Platelets0 && id < Platelets0 + 2;

    internal static Metal? SawMetal(ushort id) => id >= Saw0 && id < Saw0 + 4 ? ArmorMetals[id - Saw0] : null;

    internal static Metal? BladeMetal(ushort id) => id >= SawBlade0 && id < SawBlade0 + 4 ? ArmorMetals[id - SawBlade0] : null;

    /// <summary>Schutz je Bauart: Anteil, Abzug und Stufe aus armor.json. Null: das Material gehört nicht hierher.</summary>
    internal static Entities.Guard? GuardOf(ArmorForm form, ArmorStuff stuff) => (stuff, form) switch
    {
        (ArmorStuff.BlackBronze, ArmorForm.Chain) => new(0.83, 1.25, 2),
        (ArmorStuff.BlackBronze, ArmorForm.Lamellar) => new(0.78, 0.65, 2),
        (ArmorStuff.BlackBronze, ArmorForm.Brigandine) => new(0.81, 1.15, 2),
        (ArmorStuff.BlackBronze, ArmorForm.Scale) => new(0.87, 1.4, 2),
        (ArmorStuff.BlackBronze, _) => new(Metals.SetProtection(Metal.BlackBronze), 1.65, 2, Beyond: 0.5),
        (ArmorStuff.MeteoricIron, ArmorForm.Chain) => new(0.845, 1.35, 3),
        (ArmorStuff.MeteoricIron, ArmorForm.Brigandine) => new(0.825, 1.22, 3),
        (ArmorStuff.MeteoricIron, ArmorForm.Scale) => new(0.885, 1.55, 3),
        (ArmorStuff.MeteoricIron, _) => new(Metals.SetProtection(Metal.MeteoricIron), 1.72, 3, Beyond: 0.5),
        (ArmorStuff.Silver, ArmorForm.Chain) => new(0.82, 1.2, 2),
        (ArmorStuff.Silver, _) => new(Metals.SetProtection(Metal.Silver), 1.5, 2, Beyond: 0.5),
        (ArmorStuff.Gold, ArmorForm.Chain) => new(0.82, 1.2, 1),
        (ArmorStuff.Gold, _) => new(Metals.SetProtection(Metal.Gold), 1.5, 1, Beyond: 0.5),
        _ => null,
    };

    /// <summary>Alle Gegenstände der Gruppe; hängt in der Gegenstandsliste hinter der Wiese.</summary>
    internal static IEnumerable<ItemDef> Defs() => [.. ArmorParts.MetalGroupDefs(), .. Shields.MetalGroupDefs(), .. Boards.MetalGroupDefs(), .. ScrapDefs()];

    /// <summary>Kleiner und großer Blasebalg: Nägel über Leder über Brettern, die Mengen aus Vintage Story (dort ist das Rezept des großen noch abgeschaltet).</summary>
    private static IEnumerable<Recipe> BellowsRecipes()
    {
        ushort nails = Items.Recipes.AnyNails, leather = ItemIds.Leather, board = Items.Recipes.AnyBoard;
        yield return new Recipe(BellowsRecipe, new ItemStack(World.BlockIds.SmallBellows, 1), [nails, nails, nails, leather, leather, leather, board, board])
            { Shape = "###/###/#_#", Amounts = [1, 1, 1, 2, 2, 2, 3, 3] };
        yield return new Recipe(BellowsRecipe + 1, new ItemStack(World.BlockIds.LargeBellows, 1), [nails, nails, nails, leather, leather, leather, board, board, board])
            { Shape = "###/###/###", Amounts = [4, 4, 4, 8, 8, 8, 8, 8, 8] };
    }

    internal static IEnumerable<Recipe> Recipes()
    {
        foreach (var bellows in BellowsRecipes()) yield return bellows;
        foreach (var padding in Items.Recipes.TailoredRecipes(TailorRecipe)) yield return padding;
        for (int i = 0; i < ArmorMetals.Length; i++)
        {
            var m = ArmorMetals[i];
            foreach (var r in Items.Recipes.MetalArmorRecipes(FirstRecipe + ArmorOf(m) - First, m)) yield return r;
            // Schilde wie bei den anderen Metallen: Bretter und Barren, die größeren aus Blech
            ushort bar = Metals.Ingot(m), sheet = Forging.Plate(m), board = Items.Recipes.AnyBoard;
            Recipe Shield(ShieldSize size, ushort part, int count) =>
                new(ShieldRecipe + i * 3 + (int)size, new ItemStack(Shields.Of(m, size), 1), [.. Enumerable.Repeat(part, count), bar, bar]);
            yield return Shield(ShieldSize.Buckler, board, 3);
            yield return Shield(ShieldSize.Round, sheet, 2);
            yield return Shield(ShieldSize.Tower, sheet, 4);
            yield return Boards.HandleSaw(SawRecipe + i, m);
        }
        foreach (var r in ScrapRecipes()) yield return r;
    }
}
