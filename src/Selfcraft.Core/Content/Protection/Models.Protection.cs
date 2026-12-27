using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

// Paket Protection: das Vorhängeschloss. Die Nägel aus Gold, Silber und so weiter zeichnet Models.Nails.cs mit.
public static partial class Models
{
    /// <summary>Gehäuse mit Schlüsselloch, darüber der Bügel.</summary>
    internal static IReadOnlyList<ModelBox>? ProtectionItemForm(ushort id)
    {
        if (ProtectionItems.PadlockMetalOf(id) is not { } metal) return null;
        int face = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal), hole = MfTile(MaterialFormParts.DarkHole);
        List<ModelBox> list =
        [
            MfB(0, 0, 0, 7, 5, 2.4f, face, edge),                 // Gehäuse
            MfB(0, 4.6f, 0, 7, 5.2f, 2.4f, edge),                 // Rand oben
            MfB(1, 5.2f, 0.7f, 2.2f, 8.4f, 1.7f, edge),           // Bügel links
            MfB(4.8f, 5.2f, 0.7f, 6, 8.4f, 1.7f, edge),           // Bügel rechts
            MfB(1, 8.4f, 0.7f, 6, 9.6f, 1.7f, edge),              // Bügel oben
            MfB(2.9f, 2.1f, 2.3f, 4.1f, 3.3f, 2.7f, hole),        // Schlüsselloch
            MfB(3.2f, 0.9f, 2.3f, 3.8f, 2.1f, 2.7f, hole),
        ];
        return MfFit(list, 10);
    }
}
