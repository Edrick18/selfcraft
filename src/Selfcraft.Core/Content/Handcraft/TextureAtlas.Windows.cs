using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Fenster je Epoche (<see cref="EpochWindows"/>): gewachstes Leinen, Pergament, Horn, Butzen, Isolierglas, Blei, Kitt, Dichtung und Profile.</summary>
public static partial class TextureAtlas
{
    private static Texel WindowTexel(int k, int x, int y) => k switch
    {
        HandcraftPack.TileLinen => WaxedLinen(x, y),
        HandcraftPack.TileParchment => ParchmentSkin(x, y),
        HandcraftPack.TileHorn => HornPlate(x, y),
        HandcraftPack.TileBullseye => BullseyeGlass(x, y),
        HandcraftPack.TileInsulated => ClearSheet(x, y), // zwei Scheiben hintereinander: jede etwas klarer
        HandcraftPack.TileLead => Metallic(16301, x, y, (112, 116, 124), 10),
        HandcraftPack.TilePutty => PuttySmear(x, y),
        HandcraftPack.TileSeal => Rubbery(x, y),
        _ => WindowProfile(k - HandcraftPack.TileProfile, x, y),
    };

    /// <summary>Klares Glas mit einem Hauch Blau von der Wärmeschicht.</summary>
    private static Texel ClearSheet(int x, int y)
    {
        double v = Value(16271, x + 0.5, y + 0.5, 16) * 5 + Value(16272, x + 0.5, y + 0.5, 8) * 3;
        var c = Rgb(182 + v, 216 + v * 0.7, 222 + v * 0.5);
        return (c.R, c.G, c.B, 26);
    }

    /// <summary>Schwarzes Dichtungsgummi, matt.</summary>
    private static Texel Rubbery(int x, int y)
    {
        double v = Value(16321, x + 0.5, y + 0.5, 8) * 5 + (Hashing.Unit(16322, x, y, 1) - 0.5) * 6;
        return Rgb(34 + v, 35 + v, 38 + v * 1.1);
    }

    /// <summary>Grobe Leinwand, mit Bienenwachs getränkt: honiggelb, die Fäden einzeln zu sehen, hier und da ein dunklerer Wachsfleck.</summary>
    private static Texel WaxedLinen(int x, int y)
    {
        const int seed = 16200;
        double px = x + 0.5, py = y + 0.5, warp = Hashing.Unit(seed, x, 0, 1) - 0.5, weft = Hashing.Unit(seed, y, 0, 2) - 0.5;
        double v = ((x + y) % 2 == 0 ? 5 : -5) + warp * 15 + weft * 15 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 9 + Fbm(seed + 4, px, py, 16) * 17;
        double wax = System.Math.Clamp(Value(seed + 5, px, py, 16) * 1.6 + Value(seed + 6, px, py, 8) * 0.7, -1, 1) * 11;
        return Rgb(214 + v - wax * 0.6, 186 + v - wax, 128 + v * 0.8 - wax * 1.5);
    }

    /// <summary>Geschabte Haut, straff gespannt: helles Elfenbein mit wolkigen Schattierungen, feinen Poren und wenigen blassen Adern.</summary>
    private static Texel ParchmentSkin(int x, int y)
    {
        const int seed = 16220;
        double px = x + 0.5, py = y + 0.5, v = Fbm(seed, px, py, 16) * 26 + Value(seed + 1, px, py, 8) * 7 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 7;
        double vein = System.Math.Abs(Fbm(seed + 3, px, py, 32));
        if (vein < 0.028) v -= 13;
        if (Hashing.Unit(seed, x, y, 4) < 0.035) v -= 15;
        return Rgb(226 + v, 208 + v, 168 + v * 1.1);
    }

    /// <summary>Gepresstes Horn: bernsteinfarben durchscheinend, in langen Schlieren von hell nach braun.</summary>
    private static Texel HornPlate(int x, int y)
    {
        const int seed = 16240;
        double px = x + 0.5, py = y + 0.5, bend = Value(seed, px, py, 16) * 5;
        double streak = Value(seed + 1, px * 0.5 + bend * 0.5 + 0.25, py * 2 + bend, 16) * 0.6 + System.Math.Sin((py + bend) * System.Math.PI / 8) * 0.35;
        double v = streak * 30 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 7;
        return Rgb(206 + v, 156 + v * 1.05, 88 + v * 0.95);
    }

    /// <summary>
    /// Vier Butzen in Blei: runde grünliche Scheiben mit Ringen vom Schleudern, die Mitte dick und dunkler, dazwischen Zwickel aus hellerem Glas.
    /// </summary>
    private static Texel BullseyeGlass(int x, int y)
    {
        const int seed = 16260;
        int cx = x / 16, cy = y / 16;
        double dx = x % 16 - 7.5, dy = y % 16 - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy), turn = System.Math.Atan2(dy, dx);
        double noise = (Hashing.Unit(seed, x, y, 1) - 0.5) * 8;
        if (r is > 5.45 and < 6.4 || r >= 6.4 && (x % 16 is 0 or 15 || y % 16 is 0 or 15)) // die Rute rundherum und am Stoß
        {
            double lit = (-dx - dy) / System.Math.Max(r, 1) * 12;
            return Rgb(92 + noise + lit, 96 + noise + lit, 104 + noise + lit);
        }
        if (r >= 6.4) return ((byte)(214 + noise), (byte)(206 + noise), (byte)(160 + noise), 78); // Zwickel, gelblich
        double tint = Hashing.Unit(seed, cx, cy, 2), ring = System.Math.Sin(r * 2.5 + System.Math.Sin(turn + tint * 6) * 0.7);
        double light = ring * 12 + (-dx - dy) * 1.4 + noise * 0.4;
        double alpha = 70 + ring * 12 + (r < 2.4 ? 34 : 0) + (r > 4.7 ? 16 : 0);
        if (r < 2.4) light -= 14 - (-dx - dy) * 5;
        var c = tint < 0.5 ? (R: 150.0, G: 196.0, B: 152.0) : (R: 164.0, G: 198.0, B: 138.0);
        var t = Rgb(c.R + light, c.G + light, c.B + light);
        return (t.R, t.G, t.B, (byte)System.Math.Clamp(alpha, 40, 120));
    }

    /// <summary>Leinölkitt: cremegrau, mit dem Messer glattgestrichen.</summary>
    private static Texel PuttySmear(int x, int y)
    {
        double v = Value(16311, x + 0.5, y * 2 + 0.5, 16) * 7 + (Hashing.Unit(16312, x, y, 1) - 0.5) * 6;
        return Rgb(206 + v, 198 + v, 178 + v);
    }

    /// <summary>Glatte Fensterprofile: weiß, anthrazit, und mit aufgedruckter Maserung.</summary>
    private static Texel WindowProfile(int colour, int x, int y)
    {
        if (colour == 2) return GateTimber(16341, x, y, (142, 92, 52), 32);
        double v = Value(16331 + colour, x + 0.5, y + 0.5, 16) * 6 + (Hashing.Unit(16333 + colour, x, y, 1) - 0.5) * 10;
        return colour == 0 ? Rgb(232 + v, 233 + v * 0.9, 229 + v * 1.2) : Rgb(94 + v, 98 + v, 104 + v);
    }
}
