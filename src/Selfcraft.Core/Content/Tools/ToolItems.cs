using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Tools (3): Schere, Schraubenschlüssel, Schleifstein und Schleifrad, Wurmgrunzstock, Lot und Winkel. Baulisten: items.md 1.
/// </summary>
public static class ToolItems
{
    private const ushort First = (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Tools * ContentPacks.ItemsPerPack);

    /// <summary>Scheren und Schraubenschlüssel in der Reihenfolge von <see cref="ToolMetals"/>.</summary>
    public const ushort Shears = First, Wrench = First + 10, Grindstone = First + 20, WormGrunter = First + 21, PlumbAndSquare = First + 22;

    public const ushort Wheel = (ushort)(BlockIds.ContentFrom + (int)ContentId.Tools * ContentPacks.BlocksPerPack);

    public const ToolKind ShearsKind = (ToolKind)72, WrenchKind = (ToolKind)73, GrunterKind = (ToolKind)74;

    /// <summary>In der Reihenfolge der Kennungen (neue nur hinten anfügen).</summary>
    public static readonly Metal[] ToolMetals = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel, Metal.BismuthBronze, Metal.BlackBronze, Metal.MeteoricIron, Metal.Silver, Metal.Gold];

    public static ushort ShearsOf(Metal m) => (ushort)(Shears + System.Array.IndexOf(ToolMetals, m));
    public static ushort WrenchOf(Metal m) => (ushort)(Wrench + System.Array.IndexOf(ToolMetals, m));

    public static bool IsShears(ushort id) => id >= Shears && id < Shears + ToolMetals.Length;
    public static bool IsWrench(ushort id) => id >= Wrench && id < Wrench + ToolMetals.Length;

    /// <summary>Metall einer Schere oder eines Schraubenschlüssels.</summary>
    public static Metal MetalOfTool(ushort id) => ToolMetals[IsShears(id) ? id - Shears : id - Wrench];

    /// <summary>Das Rad dreht sich um X (erste Kennung) oder um Z.</summary>
    public static bool IsWheel(ushort id) => id is Wheel or Wheel + 1;

    public static int WheelAxis(ushort id) => id == Wheel ? 0 : 2;

    /// <summary>Gesetzt liegt die Achse in Blickrichtung wie bei der Achse (<see cref="PowerNet.FlatAxis"/>).</summary>
    public static ushort WheelFor(double yaw) => PowerNet.FlatAxis(yaw) == 0 ? Wheel : (ushort)(Wheel + 1);
}
