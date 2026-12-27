using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Paket Water (4): die Spielseite (ContentHooks.cs); der Probelauf steht in Probe.Water.cs

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void WaterClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is not null || held.Id is not (WaterCans.Empty or WaterCans.Full) || KeyMap.Held(GameAction.Sneak)) return;
            // zum Füllen geht der Blick ins Wasser, nicht hindurch auf den Grund
            if (_client.AimAtWater(_body.Eye, _body.LookDirection, Reach) is { } water)
            {
                _client.UseBlock(water);
                _placeTimer = 1e9;
                done = true;
                return;
            }
            if (held.Id != WaterCans.Full || hit is not { } h) return;
            ushort block = _client.World.GetBlock(h.Block);
            bool fire = block is BlockIds.CampfireLit or BlockIds.ForgeLit or BlockIds.PitKilnLit || Blazes.Near(_client.World, h.Block);
            if (!fire && WaterCans.Yields(block)) return; // Truhe und Co. öffnen
            _client.UseBlock(h.Block);
            _placeTimer = 0.25; // gehalten: gießt weiter, der Server zählt die Zeit
            done = true;
        }
    }
}
