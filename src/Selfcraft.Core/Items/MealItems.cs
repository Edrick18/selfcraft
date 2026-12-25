using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Mahlzeiten: 2880–2919, frei sind 2886, 2887, 2895 und ab 2903
    public const ushort RawCrock = MealItemsFrom, Crock = MealItemsFrom + 1, PotSoup = MealItemsFrom + 2, PotJam = MealItemsFrom + 3,
        BowlSoup = MealItemsFrom + 4, BowlJam = MealItemsFrom + 5;

    /// <summary>Steintopf mit Mahlzeit, offen (2888–2894) und versiegelt (2896–2902), je Art (<see cref="MealKind"/>); beim Tee bleibt die Nummer frei.</summary>
    public const ushort CrockMeal0 = MealItemsFrom + 8, SealedCrock0 = MealItemsFrom + 16;
}

/// <summary>Gegenstände (2880–2919) und Kurztexte der Mahlzeiten: Steintopf, Suppe und Marmelade. Regeln in <see cref="Cooking"/>.</summary>
public static class MealItems
{
    /// <summary>Was in den Steintopf kommt: alles aus dem Kochtopf außer Tee.</summary>
    public static readonly MealKind[] Kept = [.. Enum.GetValues<MealKind>().Where(k => k != MealKind.HerbTea)];

    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole.</summary>
    public static readonly ushort[] Ids = [ItemIds.RawCrock, ItemIds.Crock, ItemIds.PotSoup, ItemIds.PotJam, ItemIds.BowlSoup, ItemIds.BowlJam,
        .. Kept.Select(k => Cooking.CrockMeal(k)), .. Kept.Select(k => Cooking.CrockMeal(k, seal: true))];

    private static string Key(MealKind k) => k switch
    {
        MealKind.MeatStew => "meat_stew",
        MealKind.VegetableStew => "vegetable_stew",
        MealKind.Porridge => "porridge",
        MealKind.ScrambledEggs => "scrambled_eggs",
        MealKind.Soup => "soup",
        _ => "jam",
    };

    private static string NameOf(MealKind k) => Cooking.MealNames[(int)k];

    public static IEnumerable<ItemDef> Defs()
    {
        ItemDef Of(ushort id, string key, string name, int stack, FoodInfo? food = null) => new(id, key, name, Modern.IconTile(id), food, Stack: stack);
        yield return Of(ItemIds.RawCrock, "raw_crock", "Ungebrannter Steintopf", 4);
        yield return Of(ItemIds.Crock, "crock", "Steintopf", 4);
        MealKind[] fresh = [MealKind.Soup, MealKind.Jam];
        foreach (var k in fresh) yield return Of(Cooking.PotMeal(k), "pot_" + Key(k), "Kochtopf mit " + NameOf(k), 1);
        foreach (var k in fresh) yield return Of(Cooking.BowlMeal(k), "bowl_" + Key(k), "Schüssel mit " + NameOf(k), 1, Cooking.Serving(k));
        foreach (var k in Kept) yield return Of(Cooking.CrockMeal(k), "crock_" + Key(k), "Steintopf mit " + NameOf(k), 1);
        foreach (var k in Kept) yield return Of(Cooking.CrockMeal(k, seal: true), "sealed_crock_" + Key(k), "Versiegelter Steintopf mit " + NameOf(k), 1);
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.RawCrock => "Aus Ton geformt; erst in der Brenngrube wird er dicht.",
        ItemIds.Crock => $"Hebt gekochte Mahlzeiten auf, bis zu {Cooking.CrockServings} Portionen. Mit ihm in der Hand Rechtsklick auf den vollen Kochtopf füllt ihn; mit Bienenwachs oder Fett "
                         + $"versiegelt hält der Inhalt {Cooking.SealedKeeps}-mal so lange.",
        ItemIds.PotSoup => "Entsteht im Kochtopf aus einem Eimer Wasser und Gemüse, dazu nach Wunsch ein Feld Fleisch, Fisch oder Ei; mit der leeren Schüssel schöpfen.",
        ItemIds.PotJam => "Entsteht im Kochtopf aus einem Eimer Honig und mindestens zwei Feldern Obst; mit der leeren Schüssel schöpfen oder in den Steintopf füllen.",
        ItemIds.BowlSoup => "Eine Portion Suppe, aus dem Kochtopf oder Steintopf geschöpft.",
        ItemIds.BowlJam => "Eine Portion Marmelade, aus dem Kochtopf oder Steintopf geschöpft. Sie hält viel länger als jede andere Mahlzeit.",
        _ when Cooking.IsSealed(id) => $"Unter dem Siegel hält das Essen {Cooking.SealedKeeps}-mal so lange wie sonst. Sobald du eine Portion herausnimmst, ist das Siegel gebrochen.",
        _ when Cooking.IsCrockMeal(id) => "Stell ihn ab und klick mit der leeren Schüssel darauf: eine Portion. Mit Bienenwachs oder Fett in der Hand versiegelt ihn der Rechtsklick.",
        _ => "",
    };

    /// <summary>Füllen und Versiegeln im Lexikon.</summary>
    internal static IEnumerable<ProcessRecipe> Processes()
    {
        foreach (var k in Kept)
        {
            ushort open = Cooking.CrockMeal(k), closed = Cooking.CrockMeal(k, seal: true);
            yield return new ProcessRecipe(ContainerKind.Campfire, Cooking.PotMeal(k), open, Needs: ItemIds.Crock,
                Note: $"Mit dem Steintopf in der Hand auf den Kochtopf (in der Feuerstelle, im Herd oder abgestellt) rechtsklicken: bis zu {Cooking.CrockServings} Portionen.");
            yield return new ProcessRecipe(ContainerKind.GroundStorage, open, closed, Extra: ItemIds.Beeswax, ExtraCount: 1,
                Note: $"Den gefüllten Steintopf mit Umschalt + Rechtsklick abstellen, dann mit einem Bienenwachs oder Fett darauf rechtsklicken. Versiegelt hält er {Cooking.SealedKeeps}-mal so lange.");
        }
    }
}
