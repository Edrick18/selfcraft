using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Zugtiere (<see cref="Draft"/>); jeder Teil in seiner eigenen Datei.</summary>
public static partial class Models
{
    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? DraftBlock(ushort id) => GinBlock(id) ?? DraftWorksBlock(id);

    private static IReadOnlyList<ModelBox>? DraftItem(ushort id) => GinItem(id) ?? PlowItem(id) ?? DraftWorksItem(id) ?? HalterItem(id);
}
