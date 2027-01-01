using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Kleidung gegen den Sand, eine weitere Tabelle der <see cref="Wardrobe"/>: die Staubbrille. Ein Gesichtstuch gab es schon.</summary>
public static class DustClothes
{
    private static readonly Garb Goggles = new("sand_goggles", "Staubbrille", Garments.FaceSlot, GarbCut.Goggles, Fab.LeatherTan, Fab.Glass, Fab.Bronze, 0.5f, 1, 300, Trimming.Wide);

    public static Garb? Info(ushort id) => id == SkyIds.SandGoggles ? Goggles : null;

    public static IEnumerable<ushort> Ids => [SkyIds.SandGoggles];
}
