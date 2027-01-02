using Selfcraft.Core.Content;

namespace Selfcraft.Core.Items;

/// <summary>Was vom Kochen das Einmachen braucht (Paket Preserves): welche Zutat ins Glas darf und wie sie im Satz heißt.</summary>
public static partial class Cooking
{
    /// <summary>Gehört das als Stück ins Einmachglas? Obst, Gemüse, Fleisch und Fisch.</summary>
    public static CanSort CanSortOf(ushort id) => GroupOf(id) switch
    {
        Group.Fruit => CanSort.Fruit,
        Group.Vegetable => CanSort.Vegetable,
        Group.Meat => CanSort.Meat,
        _ => CanSort.None,
    };

    /// <summary>„Beeren“, „Kirschen“: so heißt eine Zutat im Namen eines Gerichts.</summary>
    public static string NameInDish(ushort id) => CodeOf(id) is var code and > 0 ? Pantry[code - 1].Name : ItemRegistry.Get(id).Name;
}
