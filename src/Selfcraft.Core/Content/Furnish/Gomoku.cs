using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Gomoku: fünfzehn Linien je Richtung, gesetzt wird auf die Kreuzungen, fünf gleiche Steine in einer Reihe gewinnen. Das Brett ist ein Behälter mit einem
/// Feld je Kreuzung, zeilenweise von hinten links, vom Spieler vor dem Brett aus.
/// </summary>
public static class Gomoku
{
    public const int Size = 15, Points = Size * Size, Row = 5;

    /// <summary>Erste Linie und Abstand der Linien in Pixeln.</summary>
    public const double Start = 1.35, Step = (16 - 2 * Start) / (Size - 1);

    /// <summary>Höhe (Pixel), in der die Steine liegen: Dort trifft der Blick das Feld.</summary>
    public const double Height = 1.85;

    /// <summary>Die Kreuzung, die der Stelle (<paramref name="x"/>, <paramref name="z"/>) im Block (Pixel) am nächsten liegt; −1 außerhalb des Felds.</summary>
    public static int PointAt(int facing, double x, double z)
    {
        // zurückgedreht: so läge die Stelle auf einem Brett nach Norden
        (x, z) = (facing & 3) switch { 0 => (x, z), 1 => (z, 16 - x), 2 => (16 - x, 16 - z), _ => (16 - z, x) };
        int col = (int)System.Math.Round((x - Start) / Step), row = (int)System.Math.Round((z - Start) / Step);
        return col is < 0 or >= Size || row is < 0 or >= Size ? -1 : row * Size + col;
    }

    /// <summary>
    /// Welche Kreuzung der Blick trifft, als Stelle für <c>UseBlockMsg</c>: Die Linien liegen enger als ein Pixel, darum stehen in X und Z Spalte und Reihe
    /// und nicht die Pixel; Y ist 1 (0 = keine Kreuzung).
    /// </summary>
    public static PlaceSpot Aim(BlockPos pos, ushort block, Vec3d eye, Vec3d look)
    {
        if (look.Y > -1e-6) return PlaceSpot.None;
        double t = (pos.Y + Height / 16 - eye.Y) / look.Y;
        if (t <= 0) return PlaceSpot.None;
        int point = PointAt(FurnishIds.Facing(block), (eye.X + look.X * t - pos.X) * 16, (eye.Z + look.Z * t - pos.Z) * 16);
        return point < 0 ? PlaceSpot.None : SpotOf(point);
    }

    public static PlaceSpot SpotOf(int point) => new((byte)(point % Size), 1, (byte)(point / Size));

    public static int PointOf(PlaceSpot spot) => spot is { Y: 1, X: < Size, Z: < Size } ? spot.Z * Size + spot.X : -1;

    /// <summary>Der Stein, von dem fünf oder mehr in einer Reihe liegen; 0, solange niemand gewonnen hat.</summary>
    public static ushort Winner(IReadOnlyList<ItemStack> points)
    {
        for (int i = 0; i < points.Count && i < Points; i++)
        {
            ushort stone = points[i].Id;
            if (!FurnishIds.IsStone(stone)) continue;
            foreach (var (dc, dr) in new[] { (1, 0), (0, 1), (1, 1), (-1, 1) })
            {
                int n = 1, col = i % Size + dc, row = i / Size + dr;
                for (; col is >= 0 and < Size && row < Size && points[row * Size + col].Id == stone; col += dc, row += dr) n++;
                if (n >= Row) return stone;
            }
        }
        return 0;
    }

    /// <summary>Was das Infofeld sagt: wie viele Steine jeder Farbe liegen und ob jemand gewonnen hat.</summary>
    public static string Standing(IReadOnlyList<ItemStack> points)
    {
        var counts = points.Where(p => FurnishIds.IsStone(p.Id)).GroupBy(p => p.Id).OrderBy(g => g.Key).Select(g => $"{g.Count()} × {ItemRegistry.Get(g.Key).Name}");
        string text = string.Join(", ", counts);
        if (text.Length == 0) return "Das Brett ist leer";
        return Winner(points) is var won and not 0 ? $"{text}\nFünf in einer Reihe: {ItemRegistry.Get(won).Name} gewinnt" : text;
    }
}
