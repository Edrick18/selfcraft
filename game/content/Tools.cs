using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Paket Tools (3): die Spielseite (ContentHooks.cs); der Probelauf steht in Probe.Tools.cs

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void ToolsClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is null && ElevatorClick(held, hit)) { done = true; return; } // PlayerController.Elevator.cs
            if (creature is not null || hit is not { } h) return;
            if (CrowbarClick(held, h)) { done = true; return; } // Crowbar.cs
            ushort block = _client.World.GetBlock(h.Block);
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if ((ToolItems.IsWrench(held.Id) || held.Id == EpochIds.Driver) && ToolRules.CanTurn(block) || held.Id == EpochIds.Driver && sneak && EpochTools.CanSpin(block))
            {
                _client.UseBlock(h.Block, sneak: sneak);
                _placeTimer = 1e9; // je Druck ein Schritt
            }
            else if (held.Id == ToolItems.WormGrunter && sneak && ToolRules.CanGrunt(block) && _client.World.GetBlock(h.Block.Offset(0, 1, 0)) == BlockIds.Air
                || ToolItems.IsWheel(block) && !sneak && Sharpening.Can(held.Id))
            {
                _client.UseBlock(h.Block, sneak: sneak);
                _placeTimer = 0.25; // gehalten: der Server zählt die Zeit
            }
            else return;
            done = true;
        }
    }
}
