using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Beute der Monster (<see cref="MonsterItems"/>): der lange Dorn.</summary>
public static partial class Models
{
    /// <summary>So weit liegt die Spitze des Dorns über der Mitte (Pixel).</summary>
    private const float ThornTip = 7;

    private static int MonsterTile(int k) => Modern.Tile(ModernGroup.Monsters, k);

    /// <summary>Aufrecht, die Spitze oben: unten holzig und dick mit einem Rest der Hülle, nach oben schlank und blass, seitlich zwei Widerhaken.</summary>
    private static List<ModelBox> ThornShape()
    {
        int bark = MonsterTile(TextureAtlas.TileThornBark), pale = MonsterTile(TextureAtlas.TileThorn), tip = MonsterTile(TextureAtlas.TileThornTip);
        return
        [
            Block(-1.15f, -7, -1.15f, 1.15f, -5.4f, 1.15f, bark),
            Block(-0.95f, -5.6f, -0.95f, 0.95f, -2.4f, 0.95f, pale),
            Block(-0.75f, -2.4f, -0.75f, 0.75f, 1.2f, 0.75f, pale),
            Block(-0.52f, 1.2f, -0.52f, 0.52f, 4.2f, 0.52f, tip),
            Block(-0.28f, 4.2f, -0.28f, 0.28f, ThornTip, 0.28f, tip),
            Block(0.6f, -1.6f, -0.3f, 1.5f, -0.9f, 0.3f, tip),
            Block(1.1f, -2.4f, -0.25f, 1.7f, -1.5f, 0.25f, tip),
            Block(-1.45f, -4.2f, -0.3f, -0.8f, -3.5f, 0.3f, tip),
            Block(-1.7f, -5, -0.25f, -1.15f, -4.1f, 0.25f, tip),
        ];
    }

    private static IReadOnlyList<ModelBox>? MonsterItem(ushort id) =>
        id == ItemIds.Thorn && Tool(id) is { } thorn ? [.. thorn.Select(ToCorner)] : null;
}
