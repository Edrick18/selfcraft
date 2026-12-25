using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Torfstück (<see cref="Items.ItemIds.PeatPiece"/>): ein mit dem Spaten gestochener, angetrockneter Ziegel mit unebenen Kanten, aus dem Wurzelfasern stehen.</summary>
public static partial class Models
{
    private static List<ModelBox> MfPeat()
    {
        int peat = Peat.Tile(Peat.TilePiece), wet = Peat.Tile(Peat.TileSide), straw = MfTile(MaterialFormParts.Straw);
        return
        [
            MfB(0.3f, 0.4f, 0.3f, 10.1f, 3.3f, 4.6f, peat, top: peat),
            MfB(0, 0.9f, 0.7f, 10.5f, 2.9f, 4.1f, peat, top: peat), // die Enden bauchig
            MfB(0.8f, 0, 0.8f, 9.4f, 0.4f, 4.2f, wet, top: wet), // unten feucht und dunkler
            MfB(0.7f, 3.3f, 0.5f, 6.4f, 3.7f, 4.2f, peat, top: peat), MfB(6.0f, 3.3f, 1.1f, 9.6f, 3.55f, 4.4f, peat, top: peat), // oben uneben
            MfB(3.1f, 1.0f, 4.6f, 8.6f, 2.6f, 4.95f, peat, top: peat), MfB(1.4f, 0.8f, -0.05f, 5.2f, 2.8f, 0.3f, peat, top: peat),
            MfR(10.3f, 1.5f, 1.5f, 11.3f, 1.7f, 1.7f, straw, 0, 14, -12, 10.3f, 1.6f, 1.6f), MfR(10.2f, 2.2f, 3.1f, 11.0f, 2.4f, 3.3f, straw, 0, -20, 10, 10.2f, 2.3f, 3.2f),
            MfR(-0.8f, 2.0f, 2.6f, 0.2f, 2.2f, 2.8f, straw, 0, 18, 14, 0.2f, 2.1f, 2.7f), MfR(4.6f, 3.65f, 1.6f, 6.4f, 3.8f, 1.78f, straw, 0, -24, 2, 5.5f, 3.7f, 1.7f),
        ];
    }
}
