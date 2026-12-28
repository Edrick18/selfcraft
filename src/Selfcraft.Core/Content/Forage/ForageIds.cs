namespace Selfcraft.Core.Content.Forage;

/// <summary>
/// Kennungen des Pakets Forage (docs/BEREICHE.md). Als Konstanten, weil Blöcke beim Aufbau der Blockliste entstehen.
/// </summary>
public static class ForageIds
{
    private const int FirstItem = ItemIdsStart + (int)ContentId.Forage * ContentPacks.ItemsPerPack;
    private const int FirstBlock = World.BlockIds.ContentFrom + (int)ContentId.Forage * ContentPacks.BlocksPerPack;
    private const int ItemIdsStart = Items.ItemIds.SecondRowFrom;

    public const ushort Grubs = (ushort)(FirstItem + 0);
    public const ushort Termites = (ushort)(FirstItem + 1);
    public const ushort BambooShootFood = (ushort)(FirstItem + 2);
    public const ushort WaxedRawCheese = (ushort)(FirstItem + 3);
    public const ushort WaxedCheese = (ushort)(FirstItem + 4);
    public const ushort BlueCheese = (ushort)(FirstItem + 5);
    public const ushort Conehat = (ushort)(FirstItem + 6);
    public const ushort LargeConehat = (ushort)(FirstItem + 7);
    /// <summary>Stinkköder in der Reihenfolge Teig, Fleisch, Geflügel, Raubtierfleisch, Fisch (<see cref="StinkBait"/>).</summary>
    public const ushort StinkDough = (ushort)(FirstItem + 8), StinkMeat = (ushort)(FirstItem + 9), StinkPoultry = (ushort)(FirstItem + 10),
        StinkBushmeat = (ushort)(FirstItem + 11), StinkFish = (ushort)(FirstItem + 12);

    public const ushort ShootGreen = (ushort)(FirstBlock + 0);
    public const ushort ShootBrown = (ushort)(FirstBlock + 1);
    public const ushort RottenLogX = (ushort)(FirstBlock + 2);
    public const ushort RottenLogZ = (ushort)(FirstBlock + 3);
    public const ushort RottenStump = (ushort)(FirstBlock + 4);
    /// <summary>Termitenhügel: groß zu mittel +1, abgeerntet +2, Sandfarbe +4.</summary>
    public const ushort MoundFrom = (ushort)(FirstBlock + 5);
    public const ushort MoundEnd = (ushort)(MoundFrom + 8);

    public static ushort Mound(bool sandy, bool large, bool harvested = false) =>
        (ushort)(MoundFrom + (large ? 1 : 0) + (harvested ? 2 : 0) + (sandy ? 4 : 0));

    public static bool IsMound(ushort id) => id >= MoundFrom && id < MoundEnd;
    public static bool IsHarvested(ushort id) => IsMound(id) && ((id - MoundFrom) & 2) != 0;
    public static bool IsLarge(ushort id) => IsMound(id) && ((id - MoundFrom) & 1) != 0;
    public static bool IsSandy(ushort id) => IsMound(id) && ((id - MoundFrom) & 4) != 0;
    public static bool IsRotten(ushort id) => id is RottenLogX or RottenLogZ or RottenStump;
    public static bool IsShoot(ushort id) => id is ShootGreen or ShootBrown;
    public static bool IsConehat(ushort id) => id is Conehat or LargeConehat;
}
