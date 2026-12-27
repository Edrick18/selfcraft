using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Paket Ores (6): die Spielseite (ContentHooks.cs); der Probelauf steht in Probe.Ores.cs

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void OresClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            // Prospektierhacke auf Fels oder Erz: Nahsuche (der Server sagt im Chat, was im Umkreis steckt)
            if (creature is not null || hit is not { } h || OreIds.PickMetal(held.Id) is null || KeyMap.Held(GameAction.Sneak)) return;
            ushort block = _client.World.GetBlock(h.Block);
            if (!BlockRegistry.IsRock(block) && OreSearch.NameOf(block) is null) return;
            _client.UseBlock(h.Block);
            _placeTimer = 1e9;
            done = true;
        }
    }
}
