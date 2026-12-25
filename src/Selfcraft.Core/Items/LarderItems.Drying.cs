using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Getrocknetes: 2870 und 2871, Rest bis 2879 frei
    public const ushort DriedMeat = LarderItemsFrom + 30, DriedFish = DriedMeat + 1;
}

// Getrocknetes (Steinzeit): 2870–2879, Rezepte 1850–1859
public static partial class LarderItems
{
    private static ushort[] DryIds => [ItemIds.DriedMeat, ItemIds.DriedFish];

    /// <summary>Etwas weniger als gebraten, damit sich Kochen und Räuchern weiter lohnen.</summary>
    public const float DriedMeatSatiety = 240, DriedFishSatiety = 210;

    private static IEnumerable<ItemDef> DryDefs() =>
    [
        new(ItemIds.DriedMeat, "dried_meat", "Trockenfleisch", Modern.IconTile(ItemIds.DriedMeat), new FoodInfo(DriedMeatSatiety, FoodGroup.Protein)),
        new(ItemIds.DriedFish, "dried_fish", "Trockenfisch", Modern.IconTile(ItemIds.DriedFish), new FoodInfo(DriedFishSatiety, FoodGroup.Protein)),
    ];

    private static IEnumerable<Recipe> DryRecipes()
    {
        ushort stick = ItemIds.Stick, cord = ItemIds.Cordage;
        // oben eine Stange, darunter die zweite, an beiden Pfosten festgebunden
        yield return new Recipe(1850, new ItemStack(BlockIds.DryRack, 1), [stick, stick, stick, cord, stick, cord, stick, stick]) { Shape = "###/###/#_#" };
    }

    /// <summary>Trocknen im Lexikon: ein Stück, was daraus wird und wie lang es bei gutem Wetter hängt.</summary>
    internal static IEnumerable<ProcessRecipe> DryProcesses()
    {
        foreach (var job in Larder.DryJobs)
        {
            bool fish = Fishes.OfItem(job.Raw) is not null;
            yield return new ProcessRecipe(ContainerKind.DryRack, job.Raw, job.Dried, 1, fish ? FishItems.FilletsOf(new ItemStack(job.Raw, 1)) : 1,
                Note: $"{job.Hours:0} Spielstunden bei trockenem Wetter und {Larder.DryTemperature:0} °C; Wärme macht es schneller, Regen hält es auf." + (fish ? " Je größer der Fisch, desto mehr Stücke." : ""));
        }
    }

    private static string? DryHelp(ushort id) => id switch
    {
        BlockIds.DryRack => $"Zwei Stangen auf Pfosten aus Ästen, mit Schnur gebunden. Hier trocknen Fleisch und Fisch ohne Feuer an der Luft. Rechtsklick hängt ein Stück auf, mit Umschalt so viele, "
                            + "wie passen; mit leerer Hand nimmst du ab, was fertig ist. Unter freiem Himmel hält Regen das Trocknen an, ein Dach hilft. Mehrere nebeneinander werden zu einem langen Gestell.",
        ItemIds.DriedMeat => "Dunkle, zähe Streifen von rohem Fleisch oder Geflügel, an der Luft getrocknet. Man isst es ohne Feuer, und es hält viel länger als gebratenes.",
        ItemIds.DriedFish => "Aufgeklappt und an der Luft getrocknet, aus Filets oder aus einem ganzen Fisch, der dann so viele Stücke gibt, wie er Filets hat.",
        _ => null,
    };
}
