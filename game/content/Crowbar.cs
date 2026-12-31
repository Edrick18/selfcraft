using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

// Brechstange (Items/Crowbars.cs): Rechtsklick auf einen Stützbalken oder einen Block, an dem welche sitzen

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        private bool CrowbarClick(ItemStack held, RayHit h)
        {
            if (!Crowbars.Is(held.Id)) return false;
            if (PryAimedBeam(held)) return true; // frei gesetzt (Handcraft.cs)
            bool Beam(int x, int y, int z) => TimberworkPack.IsBeam(_client.World.GetBlock(h.Block.Offset(x, y, z)));
            if (!(Beam(0, 0, 0) || Beam(0, 1, 0) || Beam(0, -1, 0) || Beam(1, 0, 0) || Beam(-1, 0, 0) || Beam(0, 0, 1) || Beam(0, 0, -1))) return false;
            _client.UseBlock(h.Block);
            _placeTimer = 1e9; // je Druck ein Balken
            return true;
        }
    }
}
