using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Vorrats (<see cref="Larder"/>); jeder Teil in seiner eigenen Datei.</summary>
public static partial class Models
{
    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? LarderBlock(ushort id) => SaltBlock(id) ?? SmokeBlock(id) ?? DryBlock(id);

    private static IReadOnlyList<ModelBox>? LarderItem(ushort id) => SaltItem(id) ?? SmokeItem(id) ?? DryItem(id);
}
