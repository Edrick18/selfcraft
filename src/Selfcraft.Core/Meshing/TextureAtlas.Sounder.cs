using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Echolots (<see cref="Sounder"/>).</summary>
public static partial class TextureAtlas
{
    private static Texel? SounderTexel(int k, int x, int y)
    {
        int px = x % 32, py = y % 32, seed = 92700 + k * 97;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1, wear = Value(seed + 1, x, y, 16);
        switch (k)
        {
            case Sounder.TileCase: // Hammerschlaglack: helles Seegrün, blinde Stellen, unten eine Naht
            {
                double dent = Value(seed + 2, x, y, 4) * 12, seam = py == 30 ? -22 : py == 31 ? 10 : 0;
                return Tone((150, 172, 164), dent + n * 4 + wear * 7 + seam);
            }
            case Sounder.TileTrim: // Gummi in Signalfarbe, geriffelt
                return Tone((226, 112, 38), (py % 4 == 0 ? 16 : py % 4 == 2 ? -16 : 0) + n * 4 + wear * 8);
            case Sounder.TileKnob: // gerändelt, mit hellem Strich
                return px % 16 == 7 && py % 16 < 9 ? Tone((236, 230, 214), n * 3) : Tone((58, 60, 66), (px % 2 == 0 ? 12 : -10) + n * 4);
            case Sounder.TilePicture:
                return SounderPicture(px, py, n);
            case Sounder.TileGlass: // aus: dunkles Glas mit einem Schimmer
                return Tone((16, 24, 32), (((px + py) % 32) is > 9 and < 14 ? 9 : 0) + n * 1.5);
            case Sounder.TileCable:
                return Tone((40, 42, 46), ((px + py) % 4 < 2 ? 12 : -6) + n * 3);
            case Sounder.TileBracket: // eloxiertes Blech, längs gebürstet
                return Tone((112, 120, 128), (Hashing.Unit(seed + 5, 0, py, 2) - 0.5) * 22 + n * 4 + (py == 0 ? 14 : py == 31 ? -18 : 0));
            case Sounder.TileKeys:
                return Tone((206, 208, 200), (py % 8 == 7 ? -40 : py % 8 == 0 ? 16 : 0) + n * 3);
            case Sounder.TileCone: // vergossener Geber mit Ring
                return py % 16 is 5 or 6 ? Tone((214, 176, 86), n * 6) : Tone((52, 70, 92), n * 4 + wear * 8);
            default: return null;
        }
    }

    /// <summary>Das Bild auf der Scheibe des Gegenstands: Grund mit einer Kuppe, zwei Sicheln darüber. Es liegt da, wo die Scheibe die Kachel trifft.</summary>
    private static Texel SounderPicture(int px, int py, double n)
    {
        const int left = 8, top = 11;
        int c = px - left, r = py - top; // etwa 13 mal 9 Punkte
        double ground = 6.2 - 1.6 * System.Math.Exp(-(c - 9) * (c - 9) / 5.0);
        if (r >= ground) return r < ground + 1 ? Rgb(255, 232, 160) : Rgb(224 - (r - ground) * 50, 128 - (r - ground) * 34, 50);
        double big = 2.6 + (c - 4) * (c - 4) * 0.22, small = 1.4 + (c - 10) * (c - 10) * 0.4;
        if (System.Math.Abs(c - 4) < 3.2 && System.Math.Abs(r - big) < 0.75) return Rgb(250, 120, 52);
        if (System.Math.Abs(c - 10) < 1.8 && System.Math.Abs(r - small) < 0.6) return Rgb(250, 206, 70);
        return r % 3 == 0 ? Rgb(26, 58, 88) : Rgb(8 + n, 20 + n, 42 + n);
    }
}
