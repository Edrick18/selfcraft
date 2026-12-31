using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Am Reittier (wie in Vintage Story): vorn an jeder Schulter ein Halter für eine Waffe, ein Werkzeug oder einen Topf, hinten eine Bettrolle statt des
/// Sozius-Sitzes. Die Plätze gehören zum Sattelzeug (<see cref="Riding.Mounts.RightHolder"/>).
/// </summary>
public static class Holders
{
    /// <summary>Passt in einen der beiden Halter vorn: Waffen und Werkzeuge mit Griff, der Kochtopf, auch mit Essen darin.</summary>
    public static bool Takes(ushort id) => IsPot(id) || GunState.Has(id) || ItemRegistry.Exists(id) && ItemRegistry.Tool(id) is { Kind: ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Knife
        or ToolKind.Spear or ToolKind.Hoe or ToolKind.Sword or ToolKind.Hammer or ToolKind.Scythe or ToolKind.Tongs or ToolKind.Bow or ToolKind.Crossbow or ToolKind.GeoHammer or ToolKind.Rammer or ToolKind.Saw };

    public static bool IsPot(ushort id) => id == ItemIds.CookingPot || Cooking.IsPotMeal(id);

    /// <summary>Lässt sich als Rolle hinter den Sattel schnallen: jeder tragbare Schlafsack.</summary>
    public static bool IsBedroll(ushort id) => id != 0 && Sleeping.Is(id) && Sleeping.Of(id) is { SetsSpawn: false, Hanging: false } spot && spot.Item == id;
}
