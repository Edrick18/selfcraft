using Selfcraft.Core.Content;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des farbigen Lehmputzes (32 × 32, selbst gezeichnet): glatter Putz mit Fingerstrichen und Strohhäcksel, je Farbe eigene Züge.</summary>
public static partial class TextureAtlas
{
    /// <summary>In der Reihenfolge von <see cref="DaubColor"/>.</summary>
    private static readonly (int R, int G, int B)[] DaubTones =
    [
        (170, 166, 158), (96, 124, 170), (122, 88, 62), (172, 122, 54), (182, 144, 108), (128, 116, 104), (112, 140, 94),
        (202, 112, 52), (208, 138, 148), (214, 188, 142), (214, 176, 62),
    ];

    internal static Texel DecoDaubTexel(int k, int x, int y)
    {
        var c = Daubed(8900 + k * 23, x, y, new Loam(DaubTones[k], Straw: 0.17, Cracks: 0.2, Strokes: 1.35, Grit: 0.9));
        if (k != (int)DaubColor.BrownWeathered) return c;
        // verwittert: dunkle Regenschlieren von oben und ein paar ausgewaschene Stellen
        double streak = Value(8990, x * 0.45 + 0.5, y * 0.09 + 0.5, 8), pale = Fbm(8991, x + 0.5, y + 0.5, 8);
        double v = (streak > 0.15 ? -(streak - 0.15) * 70 : 0) + (pale > 0.25 ? (pale - 0.25) * 55 : 0);
        return Rgb(c.R + v, c.G + v, c.B + v);
    }
}
