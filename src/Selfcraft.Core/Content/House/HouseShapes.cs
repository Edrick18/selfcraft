using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wie sich Küchenzeile, Hängeschrank und Sofa nach ihren Nachbarn richten, und die Körper der Stücke, die kein einfacher Kasten sind.</summary>
public static class HouseShapes
{
    /// <summary>
    /// Nachbarn mit Blick auf die Wand: links und rechts geht die Reihe weiter. <see cref="CornerLeft"/>: Das Stück steht in der Ecke, die Reihe geht vor ihm an der linken Wand
    /// weiter; <see cref="CornerRight"/> ebenso rechts.
    /// </summary>
    public const int Left = 1, Right = 2, CornerLeft = 4, CornerRight = 8;

    /// <summary>Hat ein Bild je Nachbarschaft (<see cref="Meshing.Models.Connected"/>).</summary>
    public static bool Joins(ushort id) => HouseIds.Is(id) && Family(id) != 0;

    private static int Family(ushort id) => HouseIds.PartOf(id) switch
    {
        HousePart.Base or HousePart.Drawers or HousePart.Sink => 1,
        HousePart.WallCabinet => 2,
        HousePart.Sofa => 3,
        _ => 0,
    };

    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        int family = Family(id), f = HouseIds.Facing(id);
        var (rx, rz) = Facings.Dir(f + 1);
        var (bx, bz) = Facings.Dir(f);
        int Way(int x, int z) => near(x, 0, z) is var other && HouseIds.Is(other) && Family(other) == family ? HouseIds.Facing(other) - f & 3 : -1;
        int left = Way(-rx, -rz), right = Way(rx, rz), front = Way(-bx, -bz);
        int mask = 0;
        if (left is 0 or 3) mask |= Left;   // daneben steht dasselbe, oder die Ecke, deren Vorderseite hierher zeigt
        if (right is 0 or 1) mask |= Right;
        if (front == 3) mask |= CornerLeft;
        else if (front == 1) mask |= CornerRight;
        return mask;
    }

    // ---------------- Körper ----------------

    /// <summary>Feste Stücke (<see cref="World.Bodies"/>): Wanne, Dusche und Sofa aus mehreren Kästen, die Schränke als ganzer Block, damit oben etwas stehen kann.</summary>
    public static bool HasBoxes(ushort id) => HouseIds.Is(id) && IsSolid(HouseIds.PartOf(id));

    public static bool IsSolid(HousePart part) => HouseIds.IsBlocky(part) || part is HousePart.Tub or HousePart.Shower or HousePart.Sofa;

    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, Math.BlockPos p, ushort id) =>
        BoxesOf(id, Joins(id) ? Mask(id, (x, y, z) => world.GetBlock(p.X + x, p.Y + y, p.Z + z)) : 0);

    public static IReadOnlyList<GateBox> BoxesOf(ushort id, int mask)
    {
        var s = HouseIds.Of(id);
        if (HouseIds.IsBlocky(s.Kind.Part)) return Bodies.Whole;
        var list = new List<GateBox>();
        void Box(int x0, int y0, int z0, int x1, int y1, int z1)
        {
            var (ax, az, bx, bz) = Anvils.TurnRect(s.Facing, x0, z0, x1, z1);
            list.Add(new((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz));
        }
        switch (s.Kind.Part)
        {
            case HousePart.Tub: // Boden und Wannenrand; die Naht zwischen den Hälften ist offen
                Box(0, 0, 0, 16, 3, 16);
                Box(0, 3, 1, 16, 9, 3);
                Box(0, 3, 13, 16, 9, 15);
                if (s.Half == 0) Box(0, 3, 3, 2, 9, 13);
                else Box(14, 3, 3, 16, 9, 13);
                break;
            case HousePart.Shower: // Wanne, Rückwand und die beiden Glasscheiben; vorn geht man hinein
                if (s.Half == 0) Box(0, 0, 0, 16, 2, 16);
                Box(0, 0, 0, 16, 16, 1);
                Box(0, 0, 1, 1, 16, 15);
                Box(15, 0, 1, 16, 16, 15);
                break;
            default: // Sofa: Sitz, Lehne, Armlehnen an den freien Enden
                Box(0, 0, 0, 16, 7, 15);
                Box(0, 7, 0, 16, 14, 4);
                if ((mask & (Left | CornerLeft)) == 0) Box(0, 7, 4, 3, 10, 15);
                if ((mask & (Right | CornerRight)) == 0) Box(13, 7, 4, 16, 10, 15);
                if ((mask & CornerLeft) != 0) Box(0, 7, 4, 4, 14, 16);
                if ((mask & CornerRight) != 0) Box(12, 7, 4, 16, 14, 16);
                break;
        }
        return list;
    }
}
