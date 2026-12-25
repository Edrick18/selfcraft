using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using MfMetal = Selfcraft.Core.Items.Metal;

namespace Selfcraft.Core.Meshing;

/// <summary>Was am Boden liegt (<see cref="GroundPiles"/>): jedes Ding als sein Körper, bis zu vier in den Vierteln des Blocks, Barren kreuzweise geschichtet, Kohle geschüttet.</summary>
public static partial class Models
{
    /// <summary>Wie viele Felder hier Körper zeigen (nicht Geschirr, das zeichnet <see cref="Shown"/>).</summary>
    public static int GoodsShown(ushort block, IReadOnlyList<ItemStack> items) =>
        ContainerRules.KindOf(block) == ContainerKind.GroundStorage ? items.Count(i => !i.IsEmpty && GroundPiles.LiesDown(i.Id)) : 0;

    public static void EmitGoods(MeshData m, IReadOnlyList<ItemStack> items, float sky, float light, GunBook? guns = null)
    {
        for (int i = 0; i < items.Count && i < ContainerRules.GroundSlots; i++)
        {
            var it = items[i];
            if (it.IsEmpty || !GroundPiles.LiesDown(it.Id)) continue;
            var body = GoodsBody(it, guns);
            if (body.IsEmpty) continue;
            if (GroundPiles.PileSize(it.Id) == GroundPiles.Bars) BarPile(m, body, it.Count, sky, light);
            else if (GroundPiles.PileSize(it.Id) > 0) CoalPile(m, body, it.Count, sky, light);
            else Pile(m, Laid(body, GoodsBody(SizedLike(it.Id))), 1, 1, i * 7 + it.Id, 0, (i % 2 == 0 ? 4.1f : 11.9f, 0, i < 2 ? 4.1f : 11.9f), (7.4f, 9, 7.4f), 0.75f, sky, light, SizeOf(it.Id, true));
        }
    }

    /// <summary>Das Bild eines Haufens, solange das Spiel noch nicht weiß, was darauf liegt: drei Barren.</summary>
    private static readonly ModelBox[] PileSign = Separate(
        [.. new[] { (0f, 1.8f), (0f, 8.6f), (3.1f, 5.2f) }.SelectMany(at => MfIngot(ToolMaterials.SurfaceTile(MfMetal.Copper), ToolMaterials.EdgeTile(MfMetal.Copper))
            .Select(b => b with { X0 = b.X0 + 2, X1 = b.X1 + 2, Y0 = b.Y0 + at.Item1, Y1 = b.Y1 + at.Item1, Z0 = b.Z0 + at.Item2, Z1 = b.Z1 + at.Item2 }))]).ToArray();

    /// <summary>Acht Barren je Lage, die nächste quer darüber.</summary>
    private static void BarPile(MeshData m, MeshData body, int count, float sky, float light)
    {
        var (low, high) = BoundsOf(body);
        float scale = MathF.Min(7.8f / ((high.X - low.X) * 16), 3.8f / ((high.Z - low.Z) * 16));
        (float X, float Y, float Z) foot = ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2);
        for (int n = 0; n < count; n++)
        {
            int layer = n / 8, row = n % 8 / 2, side = n % 2;
            float jitter = ((float)Gen.Hashing.Unit(5103, layer, n, 1) - 0.5f) * 3;
            Put(m, body, scale, jitter, layer % 2, (side == 0 ? 4 : 12, layer * 2, 2 + row * 4), foot, sky, light);
        }
    }

    /// <summary>Vier Brocken je Lage, versetzt und verdreht; sie greifen ineinander, damit es ein Haufen ist und kein Turm.</summary>
    private static void CoalPile(MeshData m, MeshData body, int count, float sky, float light)
    {
        var (low, high) = BoundsOf(body);
        float wide = MathF.Max(high.X - low.X, high.Z - low.Z) * 16, tall = (high.Y - low.Y) * 16, scale = MathF.Min(8.4f / wide, 5.5f / tall);
        (float X, float Y, float Z) foot = ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2);
        for (int n = 0; n < count; n++)
        {
            int layer = n / 4, k = n % 4;
            float Off(int salt) => (float)Gen.Hashing.Unit(5107, layer, k, salt) - 0.5f;
            float lift = MathF.Max(0, MathF.Min(layer * 2, 16 - tall * scale)); // die oberste Lage ragt nicht aus dem Block
            Put(m, body, scale, Off(1) * 360, 0, ((k % 2 == 0 ? 4.4f : 11.6f) + Off(2) * 1.6f, lift, (k < 2 ? 4.4f : 11.6f) + Off(3) * 1.6f), foot, sky, light);
        }
    }
}
