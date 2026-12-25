using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    public const ushort Sounder = HarborItemsFrom + 20; // 2700: Echolot
}

/// <summary>Der Gegenstand zum Echolot (<see cref="World.Sounder"/>); eingehängt in <see cref="HarborItems"/>.</summary>
public static class SounderItems
{
    public static ItemDef Def() => new(ItemIds.Sounder, "echo_sounder", "Echolot", Modern.IconTile(ItemIds.Sounder), Stack: 1);

    /// <summary>Oben Scheibe und Platine, unten Gehäuse und der Quarz, der den Ton gibt und wieder auffängt.</summary>
    public static Recipe Recipe() => new(1680, new ItemStack(ItemIds.Sounder, 1), [ItemIds.Glass, ItemIds.CircuitBoard, ItemIds.SteelPlate, ItemIds.Quartz]) { Shape = "##/##" };

    public static string Help => $"Gerät für ein Boot ab dem {World.Sounder.First.Name}. Am Steuer angebaut zeigt es den Grund unter dem Boot und die Fische darüber.";
}
