using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Erzsuche (<see cref="Prospecting"/>); jedes Mittel in seiner eigenen Datei.</summary>
public static partial class Models
{
    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? ProspectBlock(ushort id) => DrillBlock(id);

    private static IReadOnlyList<ModelBox>? ProspectItem(ushort id) => HammerItem(id) ?? DrillItem(id) ?? PanItem(id);
}
