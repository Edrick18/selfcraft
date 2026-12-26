using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Gerbkette (<see cref="Tanning"/>): die Haut in ihren Stufen, im Umriss des Rohfells, und ein gerolltes Stück Eichenrinde.</summary>
public static partial class Models
{
    private static (List<ModelBox>, float)? TanneryForm(ushort id) => id switch
    {
        ItemIds.SoakedHide => (MfHide(TanneryParts.Tile(TanneryParts.WetHair), TanneryParts.Tile(TanneryParts.WetFlesh)), 11.5f),
        ItemIds.ScrapedHide => (MfHide(TanneryParts.Tile(TanneryParts.Bare), TanneryParts.Tile(TanneryParts.Bare)), 11.5f),
        ItemIds.TannedHide => (MfHide(TanneryParts.Tile(TanneryParts.HalfTanned), TanneryParts.Tile(TanneryParts.HalfTanned)), 11.5f),
        ItemIds.OakBark => (BarkPieces(), 12),
        _ => null,
    };

    /// <summary>Eichenrinde: drei leicht gewölbte Stücke übereinander; außen die rissige Borke, innen glatt und rotbraun. Das oberste liegt mit der Innenseite nach oben.</summary>
    private static List<ModelBox> BarkPieces()
    {
        int bark = MfTile(MaterialFormParts.Bark), inside = TanneryParts.Tile(TanneryParts.BarkInside);
        var list = new List<ModelBox>();
        void Piece(float cx, float y, float cz, float yaw, float half, bool insideUp)
        {
            const float radius = 3.4f;
            // die Wölbung liegt auf einem Kreis um eine Achse unter dem Stück (Borke oben) oder darüber (Innenseite oben)
            float axis = insideUp ? y + radius + 0.55f : y - radius + 0.85f, side = insideUp ? -1 : 1;
            for (int k = -1; k <= 1; k++)
            {
                void Board(float from, float to, int tile)
                {
                    float a = axis + side * from, b = axis + side * to, end = half - System.MathF.Abs(k) * 0.35f;
                    list.Add(MfR(cx - end, System.MathF.Min(a, b), cz - 1.0f, cx + end, System.MathF.Max(a, b), cz + 1.0f, tile, k * 29, yaw, 0, cx, axis, cz));
                }
                Board(radius, radius + 0.55f, bark);
                Board(radius - 0.45f, radius, inside);
            }
        }
        Piece(0, 0, -2.2f, 8, 5.0f, false);
        Piece(0.4f, 0, 2.2f, -16, 4.5f, false);
        Piece(-0.2f, 1.9f, 0.2f, 58, 4.0f, true);
        return list;
    }
}
