using Selfcraft.Core.Gen;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln zum Bienenkorbofen: je Farbton eine Ziegelfläche und eine Ziegelmauer, der rohe Ziegel aus rotem Ton, das Bild der Ofentür und
/// die verrußte Ziegelfüllung ihrer unteren und oberen Hälfte. Gemalt wird in TextureAtlas.Kiln.cs.
/// </summary>
public static class KilnTiles
{
    /// <summary>Reihenfolge wie <see cref="OreIds.ColoredBricks"/>: creme, grau, schwarz, Klinker, hellbraun, orange, braun.</summary>
    public const int Brick0 = 0, Wall0 = 7, RawRed = 14, Door = 15, DoorLow = 16, DoorHigh = 17, Count = 18;

    private static readonly (int R, int G, int B)[] Colors =
        [(212, 194, 152), (132, 130, 126), (66, 60, 61), (108, 64, 68), (190, 148, 104), (196, 116, 58), (128, 82, 56)];

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index < Wall0) return TextureAtlas.KilnBrickFace(Colors[index - Brick0], 9600 + index * 3, x, y, glaze: index == 3);
        if (index < RawRed) return TextureAtlas.KilnBrickWall(index - Wall0, x, y);
        if (index == RawRed) return TextureAtlas.KilnBrickFace((158, 92, 66), 9621, x, y, glaze: false);
        if (index == Door) return DoorIcon(x, y);
        return TextureAtlas.KilnDoorBricks(index == DoorHigh, x, y);
    }

    /// <summary>Die Ziegelfläche zu einem Ziegel aus dem Bienenkorbofen oder zum rohen aus rotem Ton.</summary>
    public static int TileOf(ushort brick) => Tile(brick == OreIds.RawRedBrick ? RawRed : Brick0 + System.Array.IndexOf(OreIds.ColoredBricks, brick));

    /// <summary>Kachel des Pakets mit der Nummer <paramref name="index"/> dieser Gruppe im Atlas.</summary>
    public static int Tile(int index) => ContentPacks.Of(ContentId.Ores).FirstTile + OreTiles.Kiln0 + index;

    private static double U(int seed, int x, int y) => Hashing.Unit(seed, x, y, 23);

    private static (byte, byte, byte, byte) Rgb(double r, double g, double b) =>
        ((byte)System.Math.Clamp(r, 0, 255), (byte)System.Math.Clamp(g, 0, 255), (byte)System.Math.Clamp(b, 0, 255), 255);

    /// <summary>Die Ofentür als Bild: Eisenrahmen mit Nieten um die Ziegelfüllung, zwei Angelbänder von links, Guckloch oben und Griff rechts.</summary>
    private static (byte, byte, byte, byte) DoorIcon(int x, int y)
    {
        if (x is < 8 or > 23 || y is < 1 or > 30) return (0, 0, 0, 0);
        double v = (U(9650, x, y) - 0.5) * 14;
        var iron = Rgb(68 + v, 68 + v, 72 + v);
        var bright = Rgb(150 + v, 152 + v, 158 + v);
        if (x is 8 or 23 || y is 1 or 30) return Rgb(34, 30, 30);
        if (x is 9 or 22 || y is 2 or 15 or 16 or 29) return (x is 9 or 22 ? y % 5 == 3 : x % 5 == 2) && y != 16 ? bright : iron;
        double dx = x - 15.5, dy = y - 9, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r <= 2) return System.Math.Abs(dx) < 1 ? iron : Rgb(20, 14, 12);
        if (r <= 3.6) return dy < 0 ? bright : iron;
        if (y is >= 5 and <= 6 && x <= 12 || y is >= 22 and <= 23 && x <= 18) return x % 4 == 2 ? bright : iron;
        if (x is >= 19 and <= 20 && y is >= 18 and <= 26) return x == 19 ? bright : iron;
        int row = y / 4, offset = row % 2 * 4;
        double soot = y < 14 ? System.Math.Max(0, 1 - y / 12.0) * 0.5 : System.Math.Max(0, (y - 24) / 8.0) * 0.4;
        var (r0, g0, b0) = y % 4 == 0 || (x + offset) % 7 == 0 ? (112.0, 96.0, 80.0) : (182.0 + v, 142.0 + v, 102.0 + v);
        return Rgb(r0 * (1 - soot), g0 * (1 - soot), b0 * (1 - soot));
    }
}
