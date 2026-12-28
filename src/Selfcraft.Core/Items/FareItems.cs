namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Speisen wie in Vintage Story in der zweiten Reihe: 24300–24399
    public const ushort CuredPoultry = 24300, RawBushmeat = 24301, CookedBushmeat = 24302, CuredBushmeat = 24303, PickledSoybeans = 24304;

    // Krüge mit Verderblichem (Brot steht in Breads.cs: 24305–24335)
    public const ushort JugJuice = 24336, JugWine = 24337;

    /// <summary>Im Kochtopf ausgelassener Talg.</summary>
    public const ushort RenderedFat = 24338;
}

/// <summary>
/// Speisen, die erst mit der zweiten Reihe dazukamen: gepökeltes Geflügel, Raubtierfleisch (Wolf, Bär, Fuchs, Hyäne, Waschbär; roh, gebraten,
/// gepökelt) und eingelegte Sojabohnen. Sättigung und Haltbarkeit wie in Vintage Story.
/// </summary>
public static class FareItems
{
    public const float CuredPoultrySatiety = 150, CookedBushmeatSatiety = 120, CuredBushmeatSatiety = 90, PickledSoySatiety = 150;

    /// <summary>Was ein Stück Raubtierfleisch je Portion im Topf bringt.</summary>
    public const float BushmeatPotSatiety = 180;

    public static readonly ushort[] Ids = [ItemIds.CuredPoultry, ItemIds.RawBushmeat, ItemIds.CookedBushmeat, ItemIds.CuredBushmeat, ItemIds.PickledSoybeans];

    public static ItemDef[] Defs() =>
    [
        new(ItemIds.CuredPoultry, "cured_poultry", "Pökelgeflügel", World.BlockRegistry.TileCookedPoultry, new FoodInfo(CuredPoultrySatiety, FoodGroup.Protein)),
        new(ItemIds.RawBushmeat, "raw_bushmeat", "Rohes Raubtierfleisch", World.BlockRegistry.TileMeat, new FoodInfo(0, FoodGroup.Protein)),
        new(ItemIds.CookedBushmeat, "cooked_bushmeat", "Gebratenes Raubtierfleisch", World.BlockRegistry.TileCookedMeat, new FoodInfo(CookedBushmeatSatiety, FoodGroup.Protein)),
        new(ItemIds.CuredBushmeat, "cured_bushmeat", "Gepökeltes Raubtierfleisch", World.BlockRegistry.TileCookedMeat, new FoodInfo(CuredBushmeatSatiety, FoodGroup.Protein)),
        new(ItemIds.PickledSoybeans, "pickled_soybeans", "Eingelegte Sojabohnen", World.BlockRegistry.TileCookedMeat, new FoodInfo(PickledSoySatiety, FoodGroup.Protein)),
        new(ItemIds.JugJuice, "jug_juice", "Krug mit Saft", World.BlockRegistry.TileFiredClay),
        new(ItemIds.JugWine, "jug_wine", "Krug mit Gegorenem", World.BlockRegistry.TileFiredClay),
        new(ItemIds.RenderedFat, "rendered_fat", "Ausgelassenes Fett", World.BlockRegistry.TileCookedMeat),
    ];
}
