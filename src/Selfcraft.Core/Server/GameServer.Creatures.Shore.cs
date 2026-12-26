using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Landtiere und Monster in der Strömung: Sie treiben mit und halten dabei auf das nächste Ufer zu, statt sich ins Meer tragen zu lassen.</summary>
public sealed partial class GameServer
{
    /// <summary>So weit (Blöcke) sehen sie sich nach Land um, und nach so vielen Sekunden wieder, weil sie weitergetrieben sind.</summary>
    private const int ShoreSight = 16;
    private const double ShoreSeconds = 1.5;

    /// <summary>Das nächste Ufer für ein Landtier, das die Strömung mitnimmt; null, wenn es ihr standhält oder nirgends Land ist.</summary>
    private Vec3d? ToShore(ServerEntity e)
    {
        var body = e.Body;
        if (!body.Swept || WaterCreatures.Is(e.Kind)) return null;
        var from = body.Position;
        int top = (int)System.Math.Floor(from.Y + body.Height * 0.4);
        while (BlockRegistry.IsLiquid(_world.GetBlock((int)System.Math.Floor(from.X), top + 1, (int)System.Math.Floor(from.Z)))) top++;
        for (int far = 1; far <= ShoreSight; far++)
        for (int k = 0; k < 16; k++)
        {
            double turn = k * System.Math.Tau / 16;
            int x = (int)System.Math.Floor(from.X + System.Math.Cos(turn) * far), z = (int)System.Math.Floor(from.Z + System.Math.Sin(turn) * far);
            if (!_world.IsLoaded(x, top, z)) continue;
            // Land: fester Grund gleich unter dem Wasserspiegel, auf seiner Höhe oder eine Stufe darüber, oben Platz
            int ground = top + 1;
            while (ground >= top - 1 && !BlockRegistry.IsSolid(_world.GetBlock(x, ground, z))) ground--;
            if (ground >= top - 1 && Free(x, ground + 1, z) && Free(x, ground + 2, z)) return new Vec3d(x + 0.5, ground + 1, z + 0.5);
        }
        return null;

        bool Free(int x, int y, int z) => _world.GetBlock(x, y, z) is var id && !BlockRegistry.IsSolid(id) && !BlockRegistry.IsLiquid(id);
    }
}
