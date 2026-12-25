namespace Selfcraft.Core.World;

// Waschpfanne (Steinzeit): die Regeln stehen in Items/Panning.cs und Items/Panning.Grains.cs, hier nur die Kacheln der schweren Körner
public static partial class Prospecting
{
    /// <summary>Kachel der Körner eines Erzes (<see cref="OreScan.Kinds"/>) in der Waschpfanne.</summary>
    public static int GrainTile(int ore) => TileOf(PanTiles + ore switch
    {
        OreScan.Copper => 0,
        OreScan.Tin => 1,
        OreScan.Iron => 2,
        OreScan.Coal => 3,
        OreScan.Zinc => 6,
        OreScan.Bismuth => 7,
        OreScan.Chrome => 8,
        OreScan.Lead => Minerals.Tile2(Minerals.Tile2LeadGrain) - TileOf(PanTiles),
        _ => 4, // Gold
    });

    /// <summary>Die Bruchfläche der Steinkohle: Sie glänzt, daran erkennt man sie neben dem stumpf schwarzen Zinnstein.</summary>
    public static int CoalGlintTile => TileOf(PanTiles + 5);

    /// <summary>Oben schimmern einzelne Chromitkörner dunkelgrün, sonst hielte man sie für Zinnstein.</summary>
    public static int ChromeGlintTile => TileOf(PanTiles + 9);
}
