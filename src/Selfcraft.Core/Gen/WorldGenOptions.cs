using Selfcraft.Core.Server;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was die Welteinstellungen an der Erzeugung ändern: Regen (Faktor), Wald (−1 bis 1 dazu), Menge der Lagerstätten (Faktor) und der losen
/// Kupfer- und Zinnbrocken über ihnen (Faktor, 1 = gewöhnlich). Dazu die Welteinstellungen aus Vintage Story: Erdwärme (Lava und heiße
/// Quellen, 0 = keine), Landanteil (−1 bis 1, 0 = gewöhnlich), Weite der Kontinente und Meere (Faktor), Gebirge (−1 = keine, 0 = gewöhnlich)
/// die Größe der Welt und die der Landschaftsformen (Faktor). Ohne eigene Wahl entsteht alles wie zuvor.
/// </summary>
public sealed record WorldGenOptions(double Precipitation = 1, double Forestation = 0, double OreRate = 1, double LooseCopper = 1, double LooseTin = 1,
    double Geology = 0, double LandShift = 0, double ContinentScale = 1, double Mountains = 0, int Width = World.WorldConstants.DefaultWorldSize,
    int Length = World.WorldConstants.DefaultWorldSize, double LandformScale = 1)
{
    public static WorldGenOptions From(WorldSettings s) => new(s.GlobalPrecipitation, s.GlobalForestation, s.OreDepositRate,
        s.SurfaceCopperDeposits / WorldRules.Defaults.SurfaceCopperDeposits, s.SurfaceTinDeposits / WorldRules.Defaults.SurfaceTinDeposits,
        s.GeologicActivity, s.LandShare, s.ContinentScale, s.MountainShare, s.WorldWidth, s.WorldLength, s.LandformScale);

    /// <summary>Faktor für die losen Brocken dieser Art.</summary>
    public double Loose(ushort hint) => hint switch
    {
        World.BlockIds.LooseCopper or World.Minerals.LooseMalachite => LooseCopper,
        World.BlockIds.LooseTin => LooseTin,
        _ => 1,
    };
}
