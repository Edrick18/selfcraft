using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Höhlen: Kacheln ab BlockRegistry.TileCave0
public static partial class TextureAtlas
{
    /// <summary>Kachel <paramref name="k"/> der Gruppe (0 bis <see cref="BlockRegistry.CaveTiles"/> − 1) an der Stelle (x, y) im 32er-Raster.</summary>
    private static Texel? CaveTexel(int k, int x, int y) => k switch
    {
        0 => Drip(9301, x, y, (214, 202, 176), (150, 128, 96)),
        1 => Drip(9302, x, y, (146, 143, 140), (96, 90, 84)),
        2 => Drip(9303, x, y, (82, 82, 90), (50, 48, 52)),
        3 => ShroomCap(x, y),
        4 => Tone((150, 176, 172), Value(9305, x, y, 4) * 14 + (x % 4 == 0 ? -16 : 0)),
        5 => Tone((112, 150, 160), Value(9306, x, y, 4) * 12),
        _ => Tone((120, 255, 235), Value(9307, x, y, 4) * 14),
    };

    /// <summary>
    /// Tropfstein: waagrechte Zuwachsringe, darüber senkrechte Rinnen, in denen das Wasser läuft (dunkler, mit einzelnen nassen
    /// Glanzpunkten), stellenweise in der dunkleren Tönung <paramref name="stain"/>.
    /// </summary>
    private static Texel Drip(int seed, int px, int py, (int R, int G, int B) body, (int R, int G, int B) stain)
    {
        double x = px + 0.5, y = py + 0.5;
        double layer = (y + Fbm(seed, x, y, 16) * 2.4) / 4, f = layer - System.Math.Floor(layer);
        double ring = (Hashing.Unit(seed, Wrap((int)System.Math.Floor(layer), 8), 0, 3) - 0.5) * 20 + (f < 0.2 ? -14 : f < 0.45 ? 8 : 0);
        double gutter = Value(seed + 1, x, y * 0.25, 4), light = ring + (gutter < -0.25 ? -16 : gutter * 7) + Value(seed + 2, x, y, 2) * 5;
        double s = System.Math.Clamp(Fbm(seed + 3, x, y * 0.5, 16) * 1.5 - 0.1, 0, 0.75);
        if (Hashing.Unit(seed, px, py, 5) < 0.02) light += 38;
        return Rgb(body.R + (stain.R - body.R) * s + light, body.G + (stain.G - body.G) * s + light, body.B + (stain.B - body.B) * s + light);
    }

    /// <summary>Hut des Leuchtpilzes: blaugrün leuchtend mit helleren Tupfen. Der Shader legt die Farbe des kühlen Lichts darüber.</summary>
    private static Texel ShroomCap(int px, int py)
    {
        var (d1, _, id, _, _) = Cells(9304, px + 0.5, py + 0.5, 8);
        double spot = d1 < 1.6 + Hashing.Unit(9304, id, 0, 2) ? 60 : 0;
        double v = Value(9304, px, py, 8) * 18;
        return Rgb(40 + spot * 1.4 + v * 0.5, 190 + spot + v, 225 + spot * 0.5 + v);
    }
}
