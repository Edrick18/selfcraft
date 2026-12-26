using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Ein Schlag geht durch Gras (Wunsch des Nutzers): Mit etwas in der Hand, das zuschlägt, hält alles ohne festen Körper den Hieb nicht auf.
/// Steht ein Tier dahinter, trifft er das Tier. In Vintage Story ist es laut Fehlerverzeichnis ab 1.23 ebenso.
/// </summary>
public static class Blows
{
    /// <summary>
    /// Schlägt man damit durch Pflanzen hindurch? Alles, was härter trifft als die Faust. Sichel und Sense sind zum Mähen da, und mit leerer
    /// Hand pflückt man, da gilt, was man anschaut.
    /// </summary>
    public static bool Pass(ushort held) =>
        ItemRegistry.Tool(held) is { } tool && tool.Damage > ItemRegistry.FistDamage && tool.Kind != ToolKind.Scythe && tool.Form != ToolForm.Sickle;

    /// <summary>
    /// Hält dieser Block einen Schlag auf? Alles Feste, alles mit eigenem Körper (<see cref="Bulk"/>), dazu was man anklickt, ohne dass es eine Pflanze ist (Schild, offenes Tor),
    /// und das Werkstück am Boden: Wer mit dem Messer Bogenholz schnitzt, meint nicht das Tier dahinter.
    /// Gras, Farn, Blumen, Schilf, Feldfrüchte, Seegras und die dünne Schneedecke halten nichts auf.
    /// </summary>
    public static bool Stops(ushort id)
    {
        if (!VoxelRaycast.IsSelectable(id)) return false;
        var def = BlockRegistry.Get(id);
        return def.Solid || Bulk.Has(id) || id == BlockIds.WorkSpot || def.Interactable && def.Material is not (BlockMaterial.Plant or BlockMaterial.Leaves);
    }
}
