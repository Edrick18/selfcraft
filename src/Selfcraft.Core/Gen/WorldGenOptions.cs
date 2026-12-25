using Selfcraft.Core.Server;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was die Welteinstellungen an der Erzeugung ändern: Regen (Faktor), Wald (−1 bis 1 dazu), Menge der Lagerstätten (Faktor) und der losen
/// Kupfer- und Zinnbrocken über ihnen (Faktor, 1 = gewöhnlich).
/// </summary>
public sealed record WorldGenOptions(double Precipitation = 1, double Forestation = 0, double OreRate = 1, double LooseCopper = 1, double LooseTin = 1)
{
    public static WorldGenOptions From(WorldSettings s) => new(s.GlobalPrecipitation, s.GlobalForestation, s.OreDepositRate,
        s.SurfaceCopperDeposits / WorldRules.Defaults.SurfaceCopperDeposits, s.SurfaceTinDeposits / WorldRules.Defaults.SurfaceTinDeposits);

    /// <summary>Faktor für die losen Brocken dieser Art.</summary>
    public double Loose(ushort hint) => hint switch
    {
        World.BlockIds.LooseCopper or World.Minerals.LooseMalachite => LooseCopper,
        World.BlockIds.LooseTin => LooseTin,
        _ => 1,
    };
}
