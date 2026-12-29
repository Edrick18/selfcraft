using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>Der dünne Stamm: achteckig aus vier flachen Kästen, acht Pixel dick, aufrecht oder liegend.</summary>
    private static ModelBox[] ThinLog(ushort id)
    {
        const float r = MoreWoods.ThinHalf, half = r * 0.4142f; // halbe Seite des Achtecks
        var def = BlockRegistry.Get(id);
        int axis = id - MoreWoods.ThinCypress;
        return [.. Enumerable.Range(0, 4).Select(i =>
        {
            float end = i * 0.02f, turn = 45 * i; // die Enden liegen um eine Spur versetzt, sonst flimmern sie
            return axis switch
            {
                LaidLogs.AlongX => new ModelBox(end, 8 - r, 8 - half, 16 - end, 8 + r, 8 + half, def.TileSide, def.TileTop, RotX: turn, Ox: 8, Oy: 8, Oz: 8, Grain: ModelBox.TurnedX, Dv: i * 0.25f),
                LaidLogs.AlongZ => new ModelBox(8 - r, 8 - half, end, 8 + r, 8 + half, 16 - end, def.TileSide, def.TileTop, RotZ: turn, Ox: 8, Oy: 8, Oz: 8, Grain: 1, Dv: i * 0.25f),
                _ => new ModelBox(8 - r, end, 8 - half, 8 + r, 16 - end, 8 + half, def.TileSide, def.TileTop, RotY: turn, Ox: 8, Oy: 8, Oz: 8, Du: i * 0.25f),
            };
        })];
    }
}
