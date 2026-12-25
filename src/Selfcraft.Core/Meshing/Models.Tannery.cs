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
        ItemIds.OakBark => (BarkCurl(), 12),
        _ => null,
    };

    /// <summary>Eichenrinde: ein langes Stück, der Länge nach eingerollt; außen die rissige Borke, innen glatt und rotbraun. Davor liegt ein kleiner Span.</summary>
    private static List<ModelBox> BarkCurl()
    {
        int bark = MfTile(MaterialFormParts.Bark), inside = TanneryParts.Tile(TanneryParts.BarkInside);
        var list = new List<ModelBox>();
        // fünf Bretter im Halbrund, jedes aus Borke (außen) und Bast (innen)
        for (int k = -2; k <= 2; k++)
        {
            float turn = k * 34f, long_ = 6 - System.Math.Abs(k) * 0.5f;
            list.Add(MfR(-1.15f, -long_, -2.9f, 1.15f, long_, -2.1f, bark, 0, turn, 0, 0, 0, 0));
            list.Add(MfR(-1.0f, -long_ + 0.2f, -2.1f, 1.0f, long_ - 0.2f, -1.7f, inside, 0, turn, 0, 0, 0, 0));
        }
        list.Add(MfR(2.6f, -5.4f, 0.6f, 4.4f, 1.8f, 1.2f, bark, 0, -20, 0, 3.5f, 0, 1));
        list.Add(MfR(2.75f, -5.2f, 1.2f, 4.25f, 1.6f, 1.5f, inside, 0, -20, 0, 3.5f, 0, 1));
        return list;
    }
}
