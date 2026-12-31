using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Teil „Monster“ des Pakets Wildlife: Rechtsklick mit den Geräten und Mitteln aus Beute (Content/Wildlife/MonsterLoot.cs)

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void WildlifeClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (!MonsterLoot.IsUsed(held.Id)) return;
            // Türen, Truhen und Werkstätten gehen vor; geduckt nimmt man trotzdem das Gerät
            if (creature is null && hit is { } h && !KeyMap.Held(GameAction.Sneak) && BlockRegistry.Get(_client.World.GetBlock(h.Block)).Interactable) return;
            byte face = hit is { } side ? (byte)(side.NormalX > 0 ? 0 : side.NormalX < 0 ? 1 : side.NormalY > 0 ? 2 : side.NormalY < 0 ? 3 : side.NormalZ > 0 ? 4 : 5) : UseLootMsg.NoFace;
            _client.SendContent(new UseLootMsg(hit?.Block ?? default, face));
            _placeTimer = 1e9; // je Druck einmal
            done = true;
        }
    }
}
