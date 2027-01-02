using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;

// Paket Pantry (39): die Spielseite (ContentHooks.cs); gezeichnet wird in game/world/PantryRenderer.cs, der Probelauf steht in Probe.Pantry.cs

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Pflücken, einfüllen, aufgießen, einschenken, ausklopfen: einmal je Druck. Drehen und Rühren läuft über die Kurbel (<c>AimingAtCrank</c>).</summary>
        partial void PantryClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (done || creature is not null || hit is not { } at) return;
            ushort block = _client.World.GetBlock(at.Block), hand = held.IsEmpty ? (ushort)0 : held.Id;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (PantryRules.Job(block, hand, sneak) is null) return;
            if (PantryRules.Plants(hand) is not null && Selfcraft.Core.World.Soil.CanPlant(block) && at.NormalY != 1) return; // gepflanzt wird von oben
            if (hand == 0 && !sneak && PantryRules.Cranks(block, PantryNumber(at.Block))) return;
            _client.UseBlock(at.Block, sneak);
            _placeTimer = 1e9;
            SwingHand();
            done = true;
        }

        /// <summary>Was in diesem Gerät zu sehen ist (<see cref="PantryLook"/>).</summary>
        private int PantryNumber(Selfcraft.Core.Math.BlockPos pos) => _client.Displays.TryGetValue(pos, out var items) && items.Length > 0 ? items[0].Extra : 0;
    }
}
