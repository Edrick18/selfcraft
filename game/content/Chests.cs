using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Paket Chests (11): die Spielseite (ContentHooks.cs); der Probelauf steht in Probe.Chests.cs

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void ChestsClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is not null) return;
            bool sneak = KeyMap.Held(GameAction.Sneak), many = KeyMap.Held(GameAction.Sprint);
            // Leerer Krug aufs Wasser: füllen (der Blick ginge sonst durch das Wasser auf den Grund)
            if ((held.Id == Stowage.Jug || held.Id == Selfcraft.Core.Content.KilnIds.Bottle) && !sneak && _client.AimAtWater(AimEye, AimLook, Reach) is { } water)
            {
                _client.UseBlock(water, many: many);
                _placeTimer = 1e9;
                done = true;
                return;
            }
            if (!sneak || hit is not { } h) return;
            ushort block = _client.World.GetBlock(h.Block);
            if (!Stowage.IsCrate(block)) return;
            // Kiste mit Umschalt: hinein oder heraus. Eine Kiste oder ein Block anderer Sorte wird stattdessen wie gewohnt angebaut
            ushort there = _client.Displays.TryGetValue(h.Block, out var shown) && shown.Length > 0 && !shown[0].IsEmpty ? shown[0].Id : (ushort)0;
            if (!held.IsEmpty && BlockRegistry.Exists(held.Id) && (Stowage.IsCrate(held.Id) || there != 0 && there != held.Id)) return;
            _client.UseBlock(h.Block, sneak: true, many: many, face: FaceOf(h));
            _placeTimer = 0.25;
            done = true;
        }
    }
}
