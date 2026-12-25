using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Salz und Gepökeltes: 2840–2847, Rest bis 2859 frei
    public const ushort Salt = LarderItemsFrom, SaltLump = LarderItemsFrom + 1;

    /// <summary>Lake im Fass (Liter) und im Eimer.</summary>
    public const ushort BrineLiquid = LarderItemsFrom + 2, BucketBrine = LarderItemsFrom + 3;

    public const ushort CuredMeat = LarderItemsFrom + 4, CuredFish = LarderItemsFrom + 5, PickledVegetables = LarderItemsFrom + 6, Sauerkraut = LarderItemsFrom + 7;
}

// Salz und Gepökeltes: 2840–2859, Rezepte 1820–1839
public static partial class LarderItems
{
    /// <summary>Sättigung: etwas weniger als frisch gebraten oder gekocht, dafür braucht es kein Feuer.</summary>
    public const float CuredMeatSatiety = 240, CuredFishSatiety = 210, PickledSatiety = 130, SauerkrautSatiety = 260;

    private static ushort[] SaltIds => [ItemIds.Salt, ItemIds.SaltLump, ItemIds.BrineLiquid, ItemIds.BucketBrine, ItemIds.CuredMeat, ItemIds.CuredFish,
        ItemIds.PickledVegetables, ItemIds.Sauerkraut];

    private static IEnumerable<ItemDef> SaltDefs() =>
    [
        new(ItemIds.Salt, "salt", "Salz", Modern.IconTile(ItemIds.Salt)),
        new(ItemIds.SaltLump, "salt_lump", "Steinsalzbrocken", Modern.IconTile(ItemIds.SaltLump)),
        new(ItemIds.BrineLiquid, "brine", "Lake", Modern.IconTile(ItemIds.BrineLiquid)),
        new(ItemIds.BucketBrine, "bucket_brine", "Eimer mit Lake", Modern.IconTile(ItemIds.BucketBrine), Stack: 1),
        new(ItemIds.CuredMeat, "cured_meat", "Pökelfleisch", Modern.IconTile(ItemIds.CuredMeat), new FoodInfo(CuredMeatSatiety, FoodGroup.Protein)),
        new(ItemIds.CuredFish, "cured_fish", "Pökelfisch", Modern.IconTile(ItemIds.CuredFish), new FoodInfo(CuredFishSatiety, FoodGroup.Protein)),
        new(ItemIds.PickledVegetables, "pickled_vegetables", "Eingelegtes Gemüse", Modern.IconTile(ItemIds.PickledVegetables),
            new FoodInfo(PickledSatiety, FoodGroup.Vegetable)),
        new(ItemIds.Sauerkraut, "sauerkraut", "Sauerkraut", Modern.IconTile(ItemIds.Sauerkraut), new FoodInfo(SauerkrautSatiety, FoodGroup.Vegetable)),
    ];

    /// <summary>Siedepfannen: vier Bleche, mit dem Hammer zur Wanne gebogen.</summary>
    private static IEnumerable<Recipe> SaltRecipes() =>
    [
        new(1820, new ItemStack(Larder.CopperPan, 1), [ItemIds.CopperPlate, ItemIds.CopperPlate, ItemIds.CopperPlate, ItemIds.CopperPlate], ToolKind.Hammer) { Shape = "#T#/_##" },
        new(1821, new ItemStack(Larder.BronzePan, 1), [ItemIds.BronzePlate, ItemIds.BronzePlate, ItemIds.BronzePlate, ItemIds.BronzePlate], ToolKind.Hammer) { Shape = "#T#/_##" },
    ];

    /// <summary>Was die Mühle aus Steinsalz macht (<see cref="Mechanics"/>).</summary>
    public static IEnumerable<MachineRecipe> MillRecipes() => [new(ContainerKind.Mill, ItemIds.SaltLump, ItemIds.Salt, Larder.SaltPerLump, Larder.GrindSeconds)];

    /// <summary>Wege im Nachschlagewerk: Pfanne, Lake, Pökeln und Einlegen.</summary>
    public static IEnumerable<ProcessRecipe> SaltProcesses()
    {
        foreach (var pan in new[] { Larder.CopperPan, Larder.BronzePan })
            yield return new ProcessRecipe(ContainerKind.SaltPan, ItemIds.BucketWater, ItemIds.Salt, 1, (int)(Barrels.BucketLiters * Larder.SaltPerLiter), pan,
                $"Die Siedepfanne auf eine brennende Feuerstelle setzen und Meerwasser hineingießen (fasst {Larder.PanLiters(pan)} l). Je Eimer bleiben "
                + $"{Barrels.BucketLiters * Larder.SaltPerLiter:0} Salz übrig, ein Liter braucht {Larder.BoilSeconds:0} Sekunden. Süßwasser gibt kein Salz.");
        yield return new ProcessRecipe(ContainerKind.Barrel, ItemIds.Salt, ItemIds.BrineLiquid, 1, Larder.LitersPerSalt, ItemIds.Bucket,
            $"Wasser ins Fass gießen und je {Larder.LitersPerSalt} l ein Salz ins Feld „Salz“ legen. Es muss für die ganze Flüssigkeit reichen; dann wird sie sofort zu Lake.");
        foreach (var c in Larder.Cures)
            yield return c.Salt > 0
                ? new ProcessRecipe(ContainerKind.Barrel, c.Raw, c.Cured, 1, 1, ItemIds.Salt,
                    $"Ins trockene Fass legen, dazu {c.Salt} Salz je Stück (höchstens {Larder.CureLimit(c)} Stück). Nach {c.Days:0} Spieltagen ist es {ItemRegistry.Get(c.Cured).Name}.")
                : new ProcessRecipe(ContainerKind.Barrel, c.Raw, c.Cured, 1, 1, ItemIds.BrineLiquid,
                    $"Ins Fass mit Lake legen, {c.Brine} l je Stück (höchstens {Larder.CureLimit(c)} Stück). Nach {c.Days:0} Spieltagen ist es {ItemRegistry.Get(c.Cured).Name}.");
    }

    private static string? SaltHelp(ushort id) => id switch
    {
        Larder.RockSalt => "Rosa und weiß gebändertes Gestein in flachen Lagern zwischen den Schichten, in trockenen Gegenden offen als weiße Fläche. "
                           + "Braucht eine Kupferspitzhacke und gibt Brocken",
        Larder.CopperPan or Larder.BronzePan => $"Flache Wanne auf der Feuerstelle: Aus Meerwasser wird Salz. Fasst {Larder.PanLiters(id)} l; mit leerer Hand nimmt man das Salz heraus",
        ItemIds.SaltLump => $"Steinsalz abbauen; in der Mühle wird ein Brocken zu {Larder.SaltPerLump} Salz",
        ItemIds.Salt => "Steinsalzbrocken mahlen oder Meerwasser in der Siedepfanne einkochen; pökelt Fleisch und Fisch, macht aus Wasser Lake",
        ItemIds.BrineLiquid or ItemIds.BucketBrine => "Salzwasser aus dem Fass, zum Einlegen von Gemüse",
        ItemIds.CuredMeat => "Rohes Fleisch oder Geflügel mit Salz im Fass. Hält ein Jahr und schmeckt ohne Feuer",
        ItemIds.CuredFish => "Fischfilet mit Salz im Fass. Hält ein Jahr und schmeckt ohne Feuer",
        ItemIds.PickledVegetables => "Möhren, Zwiebeln, Rüben oder Pastinaken in Lake. Hält ein halbes Jahr",
        ItemIds.Sauerkraut => "Kohl in Lake vergoren. Hält ein halbes Jahr und bringt Gemüse durch den Winter",
        _ => null,
    };
}
