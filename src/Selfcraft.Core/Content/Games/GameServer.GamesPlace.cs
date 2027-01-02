using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public sealed partial class GameServer
{
    /// <summary>
    /// Richtung eines Geräts beim Setzen: wie der Spieler blickt. Bahn, Kegelstand und Kugelfang richten sich nach dem Stück, an das man anbaut, damit man
    /// auch von der Seite bauen kann. Die Tafel braucht eine Wand.
    /// </summary>
    private ushort? GamePlaceFor(BlockPos pos, ushort item, int look, out string refusal)
    {
        refusal = "";
        var block = GameIds.Of(item);
        ushort Near(int f, int steps) => GameIds.Step(f) is var (x, z) ? _world.GetBlock(pos.Offset(x * steps, 0, z * steps)) : BlockIds.Air;
        var ways = Enumerable.Range(0, 4).Select(i => look + i & 3).ToList();
        int Aligned(Func<ushort, bool> behind) => ways.FindIndex(f => behind(Near(f, -1)) && (GameIds.Facing(Near(f, -1)) & 1) == (f & 1)) is var at && at >= 0 ? ways[at] : look;
        switch (block)
        {
            case GameBlock.ScoreBoard:
                _boardOf.Clear();
                foreach (int f in ways)
                    if (BlockRegistry.IsSolid(Near(f, 1))) return GameIds.Make(block, f);
                refusal = "Die Tafel braucht eine Wand.";
                return null;
            case GameBlock.Lane:
                int axis = ways.FindIndex(f => (GameIds.IsLane(Near(f, -1)) || GameIds.IsDeck(Near(f, -1))) && (GameIds.Facing(Near(f, -1)) & 1) == (f & 1));
                return GameIds.Make(block, axis < 0 ? look : GameIds.Facing(Near(ways[axis], -1)));
            case GameBlock.PinDeck: return GameIds.Make(block, Aligned(GameIds.IsLane));
            case GameBlock.Catcher: return GameIds.Make(block, Aligned(GameIds.IsDeck));
            case GameBlock.SetterShaft or GameBlock.SetterMotor:
                return GameIds.Make(block, GameIds.IsDeck(_world.GetBlock(pos.Offset(0, -1, 0))) ? Lanes.FacingOf(_world, pos.Offset(0, -1, 0)) : look);
            default: return GameIds.Make(block, look);
        }
    }
}
