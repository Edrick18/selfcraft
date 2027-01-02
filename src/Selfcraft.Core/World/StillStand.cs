using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Worauf Destille und Siedepfanne stehen: beide auf einer Feuerstelle, die Destille auch auf jedem Kochherd. Ein offener Kamin ist keiner:
/// Er hat keine Platte. Server, Spiel und Modell fragen hier.
/// </summary>
public static class StillStand
{
    /// <summary>Trägt der Block <paramref name="below"/> dieses Gerät?</summary>
    public static bool Carries(ushort item, ushort below) =>
        ContainerRules.KindOf(below) == ContainerKind.Campfire || (Facings.Base(item) is BlockIds.Still or BlockIds.StillBoiling || Content.DyeingIds.IsKettle(item) || Content.PreserveIds.IsKettle(item)) && IsRange(below);

    /// <summary>Ist das ein Kochherd mit Platte oder Ring?</summary>
    public static bool IsRange(ushort id) => Stoves.Is(id) && !Content.HouseIds.IsFireplace(id) && !Content.VariantIds.IsBrazier(id);

    /// <summary>Heizt der Block darunter gerade?</summary>
    public static bool Heats(ushort below) => below == BlockIds.CampfireLit || IsRange(below) && Stoves.IsLit(below);
}
