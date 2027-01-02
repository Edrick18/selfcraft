using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

// Weidezaun im Spiel: das Warnschild an die Litze hängen. Geräte und Torgriff gehen wie jeder bedienbare Block.
public partial class PlayerController
{
    private bool PastureClick(ItemStack held, RayHit? hit)
    {
        if (hit is not { } h || !PastureRules.HangsSign(_client.World.GetBlock(h.Block), held.Id)) return false;
        _client.UseBlock(h.Block);
        _placeTimer = 1e9; // einmal je Druck
        return true;
    }
}
