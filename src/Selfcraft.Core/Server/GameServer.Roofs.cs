using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Bauteile: Dächer setzen (<see cref="Roofs"/>).</summary>
public sealed partial class GameServer
{
    /// <summary>Kennung, die Dachschräge oder First beim Setzen bekommt; null, wenn es hier nicht geht.</summary>
    private ushort? PlaceRoof(BlockPos pos, ushort item, int look, byte face, PlaceSpot spot, out string refusal)
    {
        refusal = "";
        return Roofs.IsRidge(item) ? Roofs.Ridge(Roofs.KindOf(item), Roofs.AxisFor(_world, pos, look)) : Roofs.Slope(Roofs.KindOf(item), look);
    }
}
