using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;

// Paket Garden (29): die Spielseite (ContentHooks.cs); der Probelauf steht in Probe.Garden.cs

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Beton in die Schalung, Schere an die Hecke, Pflanze ans Gitter: Blöcke, an denen die rechte Taste sonst baut.</summary>
        partial void GardenClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is not null || hit is not { } at) return;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (GardenRules.Job(_client.World.GetBlock(at.Block), held.IsEmpty ? (ushort)0 : held.Id, sneak) is null) return;
            _client.UseBlock(at.Block, sneak);
            _placeTimer = 1e9; // einmal je Klick
            done = true;
        }
    }
}
