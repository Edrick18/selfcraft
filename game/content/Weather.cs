using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Paket Weather (10): die Spielseite (ContentHooks.cs); der Probelauf steht in Probe.Snow.cs

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void WeatherClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is null && !KeyMap.Held(GameAction.Sneak) && SkyClick(held, hit)) { done = true; return; } // PlayerController.Himmel.cs
            // Die Schneeschaufel schiebt auch mit der rechten Taste; mit Umschalt geschieht, was sonst geschieht
            if (creature is not null || hit is not { } h || KeyMap.Held(GameAction.Sneak)) return;
            if (ItemRegistry.Tool(held)?.Kind != WeatherPack.ShovelKind || !SnowLayers.Is(_client.World.GetBlock(h.Block))) return;
            _client.UseBlock(h.Block, face: FaceOf(h));
            _placeTimer = 0.25;
            done = true;
        }
    }
}
