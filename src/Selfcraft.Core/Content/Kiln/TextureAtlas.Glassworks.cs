using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.GlassworksTiles;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Pakets Kiln (<see cref="GlassworksTiles"/>): 32 × 32, nahtlos.</summary>
public static partial class TextureAtlas
{
    private static Texel? GlassworksTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileKilnware0;
        if (k < 0 || k >= T.Count) return null;
        int seed = 15300 + k * 7;
        double px = x + 0.5, py = y + 0.5, n = Hashing.Unit(seed, x, y, 7) - 0.5, soft = Value(seed + 1, px, py, 8), wide = Value(seed + 2, px, py, 16);
        switch (k)
        {
            case T.Marble: // glatt poliert: fast weiß, weiche graue Adern
            {
                double vein = System.Math.Abs(wide + soft * 0.45 + 0.12), line = System.Math.Clamp(1 - vein * 9, 0, 1), haze = System.Math.Clamp(1 - vein * 2.2, 0, 1);
                double v = 232 + soft * 5 + n * 4 - line * 46 - haze * 13;
                return Rgb(v, v - 1, v - 1 + line * 5);
            }
            case >= T.Hot and < T.Hot + 3: // zähflüssig und durchsichtig warm, mit hellen Schlieren
            {
                double swirl = System.Math.Sin((py + soft * 7) * System.Math.PI / 8) * 0.5 + 0.5;
                var (r, g, b, d) = (k - T.Hot) switch { 0 => (150.0, 46.0, 22.0, 26.0), 1 => (236.0, 104.0, 28.0, 30.0), _ => (255.0, 176.0, 74.0, 26.0) };
                return Rgb(r + swirl * d * 0.6 + n * 5, g + swirl * d + wide * 10 + n * 5, b + swirl * d * 0.8 + n * 4);
            }
            case T.Soot: // Ziegel im Ofen: schwarz verrußt, an den Kanten noch rot
            {
                int row = y / 8, sx = (x + row % 2 * 8) % 16;
                if (y % 8 == 0 || sx == 0) return Rgb(24 + n * 8, 21 + n * 8, 20 + n * 8);
                bool edge = y % 8 == 1 || sx == 1;
                return Rgb(48 + (edge ? 18 : 0) + soft * 12 + n * 12, 38 + (edge ? 8 : 0) + soft * 9 + n * 10, 34 + soft * 8 + n * 9);
            }
            case >= T.Slip and < T.Slip + 3: // nasser Ton mit Drehrillen: unten dunkel, auf dem Grat glänzt das Wasser
            {
                var (r, g, b) = (k - T.Slip) switch { 1 => (152.0, 78.0, 48.0), 2 => (186.0, 168.0, 128.0), _ => (112.0, 122.0, 138.0) };
                double ridge = System.Math.Sin((y + soft * 1.2) * System.Math.PI / 2), shine = y % 8 == 2 ? 26 + wide * 24 : 0;
                double v = ridge * 9 + shine + n * 6 + wide * 6;
                return Rgb(r + v, g + v, b + v);
            }
            default:
                return BlownGlass(k >= T.Rim, (k - T.Wall) % KilnIds.Colors, seed, x, y);
        }
    }

    /// <summary>Farbton des geblasenen Glases: satter als gefärbter Stoff, denn das Licht geht hindurch.</summary>
    private static (double R, double G, double B) BlownTone(int color) => color == 0 ? (206, 232, 226) : (Dye)(color - 1) switch
    {
        Dye.White => (240, 240, 234), Dye.Red => (186, 34, 38), Dye.Blue => (40, 84, 186), Dye.Yellow => (232, 184, 44), Dye.Green => (48, 142, 74), Dye.Orange => (226, 118, 32), Dye.Purple => (128, 54, 158),
        Dye.Brown => (126, 76, 36), Dye.Black => (36, 36, 44), _ => (138, 144, 150),
    };

    private static Texel BlownGlass(bool rim, int color, int seed, int x, int y)
    {
        var (r, g, b) = BlownTone(color);
        double v = Value(seed, x + 0.5, y + 0.5, 16) * 7;
        bool bubble = Hashing.Unit(seed, x, y, 9) > 0.993; // ein paar Bläschen bleiben im Glas
        double a = color == 0 ? 36 : color == (int)Dye.White + 1 ? 96 : color == (int)Dye.Black + 1 ? 104 : 74;
        if (rim) (v, a) = (v + 16, color == 0 ? 104 : System.Math.Min(122, a + 42));
        if (bubble) (v, a) = (v + 34, a + 22);
        var c = Rgb(r + v, g + v, b + v);
        return (c.R, c.G, c.B, (byte)System.Math.Clamp(a + v * 0.3, 0, 124));
    }

    /// <summary>Im Symbol ist nichts durchscheinend: derselbe Ton deckend, mit zwei schrägen Glanzstreifen.</summary>
    private static Texel BlownIcon(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileKilnware0;
        var (r, g, b) = BlownTone((k - T.Wall) % KilnIds.Colors);
        if (k >= T.Rim) return Rgb(r + (255 - r) * 0.35, g + (255 - g) * 0.35, b + (255 - b) * 0.35);
        int streak = Wrap(x + y, 32);
        double lit = streak is >= 8 and <= 11 or 14 ? 0.55 : 0;
        if (tile == T.WallOf(0)) (r, g, b) = (158, 204, 202);
        return Rgb(r + (255 - r) * lit, g + (255 - g) * lit, b + (255 - b) * lit);
    }
}
