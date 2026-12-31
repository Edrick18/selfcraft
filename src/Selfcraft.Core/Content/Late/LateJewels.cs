namespace Selfcraft.Core.Content;

/// <summary>
/// Schmuck aus Elektrum, Nickel, Smaragd und Peridot. Er wird getragen wie der Schmuck des Pakets Deco (<see cref="DecoJewels"/>, dort auch die Felder);
/// nur diese Stücke macht man selbst. Die Armbanduhr sagt dazu die Zeit.
/// </summary>
public static class LateJewels
{
    /// <summary>In der Reihenfolge der Kennungen ab <see cref="LateIds.Jewels"/>.</summary>
    public static readonly Jewel[] All =
    [
        new("nickel_watch", "Armbanduhr", JewelPlace.Wrist, JewelStyle.Watch, JewelStuff.Nickel, JewelStuff.Dial, Craft: true),
        new("emerald_bracelet", "Smaragdarmreif", JewelPlace.Wrist, JewelStyle.Band, JewelStuff.Electrum, JewelStuff.Emerald, Craft: true),
        new("peridot_necklace", "Peridotkette", JewelPlace.Neck, JewelStyle.Gem, JewelStuff.Nickel, JewelStuff.Peridot, Craft: true),
        new("electrum_diadem", "Elektrumdiadem", JewelPlace.Head, JewelStyle.Diadem, JewelStuff.Electrum, JewelStuff.Emerald, Craft: true),
    ];

    public const ushort Watch = LateIds.Jewels;

    /// <summary>Wer die Uhr in der Hand hält oder am Handgelenk trägt, sieht die Zeit auch bei ausgeschalteter Info-Tafel.</summary>
    public static bool TellsTime(ushort held, IReadOnlyList<Items.ItemStack> worn) => held == Watch || worn.Count > DecoJewels.WristSlot && worn[DecoJewels.WristSlot].Id == Watch;

    /// <summary>Die Kachel zu einem Stoff, den es beim Schmuck des Pakets Deco nicht gibt.</summary>
    public static int Surface(JewelStuff s) => s switch
    {
        JewelStuff.Electrum => LateTiles.Electrum,
        JewelStuff.Nickel => LateTiles.Nickel,
        JewelStuff.Emerald => LateTiles.Emerald,
        JewelStuff.Peridot => LateTiles.Peridot,
        _ => LateTiles.Dial,
    };
}
