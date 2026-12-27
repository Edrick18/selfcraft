using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

// Paket Protection: das Vorhängeschloss. Die Nägel aus Gold, Silber und so weiter zeichnet Models.Nails.cs mit.
public static partial class Models
{
    /// <summary>
    /// Gehäuse mit Schlüsselloch, darüber der Bügel. So breit wie hoch und ein Drittel so tief wie die Schmiedevorlage (6 × 6 × 2), damit das Schloss am
    /// Boden so groß liegt, wie man es geschmiedet hat.
    /// </summary>
    internal static IReadOnlyList<ModelBox>? ProtectionItemForm(ushort id)
    {
        if (ProtectionItems.PadlockMetalOf(id) is not { } metal) return null;
        int face = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal), hole = MfTile(MaterialFormParts.DarkHole);
        List<ModelBox> list =
        [
            MfB(0, 0, 0, 10, 4.6f, 2.9f, face, edge),             // Gehäuse
            MfB(0, 4.4f, 0, 10, 5.1f, 2.9f, edge),                // Rand oben
            MfB(1.6f, 5.1f, 0.7f, 3.3f, 8.3f, 2.2f, edge),        // Bügel links
            MfB(6.7f, 5.1f, 0.7f, 8.4f, 8.3f, 2.2f, edge),        // Bügel rechts
            MfB(1.6f, 8.3f, 0.7f, 8.4f, 10, 2.2f, edge),          // Bügel oben
            MfB(4.1f, 2.1f, 2.8f, 5.9f, 3.5f, 3.33f, hole),       // Schlüsselloch
            MfB(4.6f, 0.8f, 2.8f, 5.4f, 2.1f, 3.33f, hole),
        ];
        return MfFit(list, 10);
    }
}
