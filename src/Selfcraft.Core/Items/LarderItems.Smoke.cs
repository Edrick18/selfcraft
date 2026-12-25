using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Geräuchertes: 2860–2864, Rest bis 2879 frei
    public const ushort SmokedMeat = LarderItemsFrom + 20, SmokedHam = SmokedMeat + 1, SmokedPoultry = SmokedMeat + 2, SmokedFish = SmokedMeat + 3,
        SmokedCheese = SmokedMeat + 4;
}

// Geräuchertes: 2860–2879, Rezepte 1840–1859
public static partial class LarderItems
{
    private static ushort[] SmokeIds => [ItemIds.SmokedMeat, ItemIds.SmokedHam, ItemIds.SmokedPoultry, ItemIds.SmokedFish, ItemIds.SmokedCheese];

    /// <summary>
    /// Sättigung wie gebraten; Schinken verliert im Salz und im Rauch Wasser und macht darum etwas satter. Käse sättigt wie vorher.
    /// </summary>
    public const float SmokedMeatSatiety = 280, SmokedHamSatiety = 300, SmokedPoultrySatiety = 200;

    private static IEnumerable<ItemDef> SmokeDefs()
    {
        static ItemDef Food(ushort id, string key, string name, float satiety, FoodGroup group = FoodGroup.Protein, int stack = 0) =>
            new(id, key, name, Modern.IconTile(id), new FoodInfo(satiety, group), Stack: stack);
        yield return Food(ItemIds.SmokedMeat, "smoked_meat", "Räucherfleisch", SmokedMeatSatiety);
        yield return Food(ItemIds.SmokedHam, "smoked_ham", "Räucherschinken", SmokedHamSatiety);
        yield return Food(ItemIds.SmokedPoultry, "smoked_poultry", "Räuchergeflügel", SmokedPoultrySatiety);
        yield return Food(ItemIds.SmokedFish, "smoked_fish", "Räucherfisch", FishItems.FriedSatiety);
        yield return Food(ItemIds.SmokedCheese, "smoked_cheese", "Räucherkäse", Dairy.CheeseSatiety, FoodGroup.Dairy, stack: 16);
    }

    private static IEnumerable<Recipe> SmokeRecipes()
    {
        static Recipe R(int id, ushort output, string shape, ToolKind tool, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, 1), [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort stick = ItemIds.Stick, cord = ItemIds.Cordage, bz = Metals.Ingot(Metal.Bronze);
        // Rahmen aus Stangen, mit Schnur gebunden, in der Mitte die Bronze für die vier Haken
        yield return R(1840, BlockIds.SmokeRack, "###/###/#_#", ToolKind.None, (stick, 1), (cord, 1), (stick, 1), (stick, 1), (bz, 1), (stick, 1), (stick, 1), (stick, 1));
        // flach ausgehämmerte Bronze: ein Boden mit hochgezogenem Rand
        yield return R(1841, BlockIds.SmokePan, "T__/#_#/_#_", ToolKind.Hammer, (bz, 1), (bz, 1), (bz, 1));
    }

    /// <summary>Räuchern im Lexikon: ein Stück, was daraus wird und wie lang es im dichten Rauch hängt. Ganze Fische stehen nur im Hinweis.</summary>
    internal static IEnumerable<ProcessRecipe> SmokeProcesses()
    {
        foreach (var job in Larder.SmokeJobs)
        {
            bool fish = Fishes.OfItem(job.Raw) is not null;
            yield return new ProcessRecipe(ContainerKind.SmokeRack, job.Raw, job.Smoked, 1, fish ? FishItems.FilletsOf(new ItemStack(job.Raw, 1)) : 1, BlockIds.SmokePan,
                $"{job.Hours:0} Spielstunden im dichten Rauch einer geschlossenen Kammer, unter freiem Himmel {Larder.SpaceFactor(SmokeSpace.Open):0}-mal so lang." + (fish ? " Je größer der Fisch, desto mehr Stücke." : ""));
        }
    }

    private static string? SmokeHelp(ushort id) => id switch
    {
        BlockIds.SmokeRack => $"Holzrahmen mit {Larder.Hooks} Haken aus Bronze. Er hängt unter der Decke, steckt zwischen zwei Wänden oder steht auf seinen Beinen. "
                              + "Rechtsklick mit Fleisch, Fisch oder Käse hängt ein Stück auf, mit Umschalt so viele, wie passen; mit leerer Hand nimmst du ab, was fertig ist. "
                              + "Geräuchert wird, solange darunter eine Räucherpfanne schwelt, am schnellsten in einer kleinen, geschlossenen Kammer.",
        BlockIds.SmokePan => $"Flache Pfanne aus Bronze, in der Holz oder Torf schwelt, statt zu brennen. Rechtsklick mit Feuerholz, einem Stamm oder Torfstücken legt sie hinein, für höchstens {Larder.PanHours:0} Spielstunden; "
                             + "mit Feuerbohrer oder Fackel zündest du sie an. Laubholz gibt den besten Rauch.",
        ItemIds.SmokedMeat => "Rohes Fleisch aus dem Rauch, dunkel und fest. Hält ohne Salz viel länger als gebratenes und schmeckt ohne Feuer.",
        ItemIds.SmokedHam => "Erst gepökelt, dann geräuchert: Nichts hält länger.",
        ItemIds.SmokedPoultry => "Ein Vogel, der im Rauch golden geworden ist. Hält so lang wie Räucherfleisch.",
        ItemIds.SmokedFish => "Aus Filets oder aus einem ganzen Fisch, der dann so viele Stücke gibt, wie er Filets hat. Fisch ist schneller fertig als Fleisch.",
        ItemIds.SmokedCheese => $"Käse mit brauner Rinde. Er hält {Larder.SmokedCheeseTimes}-mal so lang wie vorher.",
        _ => null,
    };
}
