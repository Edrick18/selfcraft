using Godot;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Paket Orchard (docs/BEREICHE.md): Stecklinge setzen und pfropfen, und was ein Obstbaum beim Ansehen sagt.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private BlockPos _fruitAsked;
        private ulong _fruitAskedAt;

        /// <summary>Wie weit der angesehene Obstbaum ist; beim Server wird jede Sekunde nachgefragt. Leer für alles andere.</summary>
        private string OrchardLine(BlockPos pos, ushort id)
        {
            if (!FruitTrees.IsPart(id)) return "";
            ulong now = Time.GetTicksMsec();
            if (pos != _fruitAsked || now - _fruitAskedAt > 1000)
            {
                (_fruitAsked, _fruitAskedAt) = (pos, now);
                _client.SendContent(new OrchardAskMsg(pos));
            }
            return _client.OrchardInfo is { } info && info.Pos == pos ? info.Text : "";
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void OrchardClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (done || creature is not null || hit is not { } t || OrchardItems.CuttingKind(held.Id) is null) return;
            byte? face = t.NormalY == 1 ? (byte)0 : t.NormalX == 1 ? (byte)1 : t.NormalX == -1 ? (byte)2 : t.NormalZ == 1 ? (byte)3 : t.NormalZ == -1 ? (byte)4 : null;
            if (face is not { } side) return;
            ushort block = _client.World.GetBlock(t.Block);
            // auf einen Ast pfropfen oder oben in den Boden setzen; alles andere (Truhe, reifes Laub) geschieht wie sonst
            if (!FruitTrees.IsWood(block) && !(side == 0 && (Soil.CanPlant(block) || Falling.IsLoose(block)))) return;
            _client.SendContent(new OrchardPlantMsg(t.Block, side));
            _placeTimer = 1e9; // einmal je Druck
            done = true;
        }
    }
}
