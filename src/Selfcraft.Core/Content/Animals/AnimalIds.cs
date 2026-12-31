namespace Selfcraft.Core.Content.Animals;

/// <summary>Nummern des Pakets Animals: Gegenstände 29100–29299, Blöcke 62000–62499, Rezepte 52000–52499, Probelauf ab 10000 (docs/BEREICHE.md).</summary>
public static class AnimalIds
{
    public const ushort FirstItem = 29100, EndItem = 29300;
    public const ushort FirstBlock = 62000, EndBlock = 62500;
    public const int FirstRecipe = 52000, Recipes = 500, FirstProbe = 10000;

    /// <summary>Geweihe der Hirsche (<see cref="AntlerGrowth.All"/>), ohne das Rehgehörn.</summary>
    public const ushort Antlers = FirstItem, AntlersEnd = Antlers + 12;

    /// <summary>Bootsausbau: Sitzbank, und Anbindepfosten.</summary>
    public const ushort BoatSeat = 29120, TiePost = 29121;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;
    public static bool IsBlock(ushort id) => id is >= FirstBlock and < EndBlock;
}
