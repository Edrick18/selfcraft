using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Furnish: eigene Kacheln. Sie liegen am Ende des Atlas (<see cref="BlockRegistry.TileFurnish0"/>), nicht bei denen der anderen Pakete, sonst
/// verschöben sich alle dahinter.
/// </summary>
public sealed partial class FurnishPack
{
    /// <summary>Erst die Motive (<see cref="Hangings"/>), dann je Metall eine Tafel, vier Truhenflächen, Spielbrett, altes Eisen.</summary>
    public static readonly int TilePlaque = Hangings.Tiles, TileTreasure = TilePlaque + FurnishIds.PlaqueMetals.Length, TileBoard = TileTreasure + 2 * FurnishIds.TreasureKinds,
        TileScrap = TileBoard + 1,
        AllTiles = TileScrap + 1;

    public static int Tile(int k) => BlockRegistry.TileFurnish0 + k;

    public static int PlaqueTile(Metal m) => Tile(TilePlaque + System.Array.IndexOf(FurnishIds.PlaqueMetals, m));

    /// <summary>Farbe eines Pixels (32 × 32), wenn die Kachel zu diesem Paket gehört.</summary>
    public static (byte R, byte G, byte B, byte A)? OwnTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileFurnish0;
        if (k < 0 || k >= AllTiles) return null;
        if (k < TilePlaque) return HangingArt.Texel(k, x, y);
        if (k < TileTreasure) return Sheet(FurnishIds.PlaqueMetals[k - TilePlaque], 9500 + k, x, y);
        return k < TileBoard ? Treasure((k - TileTreasure) / 2, (k - TileTreasure) % 2 == 1, x, y) : k == TileBoard ? Board(x, y) : OldIron(x, y);
    }

    /// <summary>Behält die Kachel ihre gemalten Farben (Bilder, Teppiche, Spielbrett)?</summary>
    public static bool KeepsColor(int tile) => tile >= BlockRegistry.TileFurnish0 && tile < BlockRegistry.TileFurnish0 + AllTiles;

    /// <summary>Glatt gehämmertes Blech: breite, schwache Dellen, feine Schleifspuren längs, oben etwas heller.</summary>
    private static (byte, byte, byte, byte) Sheet(Metal metal, int seed, int x, int y)
    {
        var (r, g, b) = metal == Metal.Lead ? (122, 126, 140) : TextureAtlas.MetalColor(metal); // Blei hat keinen Werkzeugwerkstoff
        double light = 1.03 - y * 0.003 + (Hashing.Unit(seed, x / 9, y, 1) - 0.5) * 0.05 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 0.025;
        for (int i = 0; i < 7; i++) // Dellen
        {
            double cx = Hashing.Unit(seed, i, 0, 3) * 32, cy = Hashing.Unit(seed, i, 0, 4) * 32, rr = 3 + Hashing.Unit(seed, i, 0, 5) * 3;
            double dx = System.Math.Abs(x - cx), dy = System.Math.Abs(y - cy);
            (dx, dy) = (System.Math.Min(dx, 32 - dx), System.Math.Min(dy, 32 - dy));
            double d = System.Math.Sqrt(dx * dx + dy * dy) / rr;
            if (d < 1) light += (y > cy ? 0.05 : -0.05) * (1 - d);
        }
        return (Byte(r * light), Byte(g * light), Byte(b * light), 255);
    }

    /// <summary>
    /// Truhenfläche: 0 getriebenes Gold mit Buckeln und Rankenlinien, 1 Eulentruhe aus dunklem, federartig geschnittenem Holz mit Goldstaub in den Kerben.
    /// Gealtert: Staub, Kratzer, abgegriffen.
    /// </summary>
    private static (byte, byte, byte, byte) Treasure(int kind, bool aged, int x, int y)
    {
        int seed = 9540 + kind;
        double r, g, b;
        if (kind == 0)
        {
            double light = 1 + (Hashing.Unit(seed, x, y, 1) - 0.5) * 0.06 + (16 - y) * 0.006;
            int dx = x % 8 - 4, dy = y % 8 - 4;
            double d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d < 2.6) light += dy < 0 && dx <= 0 ? 0.22 : 0.02; // Buckel
            else if (d < 3.4) light -= 0.2;
            if (System.Math.Abs(System.Math.Sin((x + y * 0.5) * 0.39) * 3 - (y % 16 - 8)) < 0.7) light += 0.12;
            (r, g, b) = (208 * light, 163 * light, 80 * light);
        }
        else
        {
            int row = y / 4, sx = (x + row % 2 * 4) % 8, dy = y % 4; // Federn, Reihe um Reihe versetzt
            double edge = System.Math.Abs(sx - 3.5) - (3.6 - dy * 0.7), light = 1 + (Hashing.Unit(seed, (x + row % 2 * 4) / 8, row, 1) - 0.5) * 0.24 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 0.08;
            if (sx is 3 or 4) light *= 0.82; // Kiel
            if (edge > 0) light *= 0.62;
            (r, g, b) = (126 * light, 92 * light, 62 * light);
            if (edge is > 0 and < 0.7 && dy == 2) (r, g, b) = (206, 160, 76);
        }
        if (aged)
        {
            double dust = 0.24 + Hashing.Unit(seed + 7, x / 4, y / 4, 3) * 0.3 + Hashing.Unit(seed + 7, x, y, 4) * 0.1;
            (r, g, b) = (r + (118 - r) * dust, g + (108 - g) * dust, b + (92 - b) * dust);
            if ((x * 3 + y * 7) % 41 == 0 || (x * 5 - y * 2 + 64) % 37 == 0) (r, g, b) = (r * 0.84, g * 0.84, b * 0.84);
        }
        return (Byte(r), Byte(g), Byte(b), 255);
    }

    /// <summary>Spielfläche: helles Holz; die Linien liegen als Körper darauf (Models.Furnish.cs).</summary>
    private static (byte, byte, byte, byte) Board(int x, int y)
    {
        double grain = System.Math.Sin(x * 0.55 + System.Math.Sin(y * 0.12) * 2.2) * 0.035 + (Hashing.Unit(9560, x, y / 7, 1) - 0.5) * 0.07;
        double light = 1 + grain;
        return (Byte(206 * light), Byte(170 * light), Byte(118 * light), 255);
    }

    /// <summary>Altes Eisen: dunkel und narbig, mit Flecken aus stumpfem Rost, an wenigen Stellen heller ausgeblüht.</summary>
    private static (byte, byte, byte, byte) OldIron(int x, int y)
    {
        double Spot(int size, int salt) // weiche Flecken, an den Rändern der Kachel anschließend
        {
            double fx = (double)x / size, fy = (double)y / size;
            int n = 32 / size, ix = (int)fx, iy = (int)fy;
            double At(int a, int b) => Hashing.Unit(salt, a % n, b % n, 1);
            double u = fx - ix, v = fy - iy;
            (u, v) = (u * u * (3 - 2 * u), v * v * (3 - 2 * v));
            return (At(ix, iy) * (1 - u) + At(ix + 1, iy) * u) * (1 - v) + (At(ix, iy + 1) * (1 - u) + At(ix + 1, iy + 1) * u) * v;
        }
        double rust = System.Math.Clamp((Spot(8, 9571) * 0.65 + Spot(4, 9572) * 0.35 - 0.36) * 3.2, 0, 1), bloom = System.Math.Clamp((Spot(4, 9573) - 0.74) * 4, 0, 0.7);
        double light = 1 + (Hashing.Unit(9574, x, y, 1) - 0.5) * 0.16 + (Hashing.Unit(9575, x / 2, y / 2, 1) - 0.5) * 0.1;
        double r = 74 + (112 - 74) * rust, g = 68 + (72 - 68) * rust, b = 64 + (47 - 64) * rust;
        (r, g, b) = (r + (150 - r) * bloom, g + (92 - g) * bloom, b + (54 - b) * bloom);
        return (Byte(r * light), Byte(g * light), Byte(b * light), 255);
    }

    private static byte Byte(double v) => (byte)System.Math.Clamp(v, 0, 255);
}
