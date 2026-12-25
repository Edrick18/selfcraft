using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Bogenbaus: Horn, Sehnen, Leim und grob behauenes Holz.</summary>
public static partial class TextureAtlas
{
    private static Texel? BowyerTexel(int k, int x, int y) => k switch
    {
        Bowyer.TileHorn => HornTexel(x, y),
        Bowyer.TileSinew => StrandTexel(8911, x, y, (222, 200, 158), 20),
        Bowyer.TileFlax => StrandTexel(8921, x, y, (188, 170, 128), 13),
        Bowyer.TileGlue => GlueTexel(x, y),
        Bowyer.TileHewn => Planed(8941, x, y, (172, 130, 82)),
        _ => null,
    };

    /// <summary>Horn: dunkelbraun, der Länge nach von hellen, durchscheinenden Schlieren durchzogen.</summary>
    private static Texel HornTexel(int x, int y)
    {
        double wave = Value(8901, x + 0.5, y * 0.3 + 0.5, 8) * 3 + Value(8902, x + 0.5, y * 0.15 + 0.5, 16) * 4;
        double streak = System.Math.Sin((x + wave) * 0.8), n = (Hashing.Unit(8903, x, y / 3, 1) - 0.5) * 9;
        return streak > 0.72 ? Shade(168, 122, 70, n) : streak > 0.3 ? Shade(116, 78, 46, n) : Shade(72, 48, 34, n);
    }

    /// <summary>Gedrehte Fasern: schräge Stränge, dazwischen die dunkle Furche.</summary>
    private static Texel StrandTexel(int seed, int x, int y, (int R, int G, int B) c, double spread)
    {
        int turn = (x + y) & 7, strand = (x + y) >> 3;
        double tone = turn is 0 or 1 ? -spread * 1.7 : turn is 4 or 5 ? spread * 0.7 : 0;
        return Shade(c.R, c.G, c.B, tone + (Hashing.Unit(seed, strand & 3, x, 1) - 0.5) * spread * 0.7 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 7);
    }

    /// <summary>Erstarrter Hautleim: Bernstein mit hellen Bläschen.</summary>
    private static Texel GlueTexel(int x, int y)
    {
        double deep = Value(8931, x + 0.5, y + 0.5, 8) * 15, n = (Hashing.Unit(8932, x, y, 1) - 0.5) * 6;
        return Hashing.Unit(8933, x / 2, y / 2, 2) < 0.06 ? Shade(232, 190, 116, n) : Shade(188, 124, 48, deep + n);
    }
}
