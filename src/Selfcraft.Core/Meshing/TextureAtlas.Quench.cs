using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Flächen von heißem und gehärtetem Metall (<see cref="BlockRegistry.TileQuench0"/>): Abgeschreckt schimmert es kühl graublau, angelassen ist die Schneide
/// matt strohgelb und läuft zum Körper hin blassblau an, glühend geht es von Dunkelrot bis Weißgelb. Es bleibt dasselbe geschmiedete Metall, nur die Farbe
/// ist eine andere.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Glutfarben in den Stufen von <see cref="Heat.GlowStep"/>, wie auf dem Amboss.</summary>
    private static readonly (int R, int G, int B)[] GlowColors = [(112, 28, 18), (196, 48, 20), (246, 116, 28), (255, 182, 64), (255, 228, 152)];

    private static Texel QuenchTexel(int k, int x, int y)
    {
        if (k >= BlockRegistry.QuenchGlow0) return GlowTexel(System.Math.Min(k - BlockRegistry.QuenchGlow0, GlowColors.Length - 1), x, y);
        bool steel = k % 2 == 1;
        var look = steel ? SteelLook : IronLook;
        switch (k / 2)
        {
            case 0:
                return ToolFace(look with { Body = steel ? (128, 135, 149) : (75, 82, 94), Dull = steel ? (107, 114, 128) : (59, 65, 76), Crusted = 0 }, x, y, edge: false);
            case 1:
                return ToolFace(look with { Body = steel ? (139, 146, 159) : (97, 104, 116), Dull = steel ? (119, 126, 139) : (81, 87, 99), Crusted = 0 }, x, y, edge: true);
            case 2: // Schneide: Stahl mit einem Hauch Stroh
                return Rolled(7720 + k, y, x, look with { Body = steel ? (194, 184, 160) : (148, 139, 114), Dull = steel ? (176, 166, 143) : (130, 121, 98), Crusted = 0 }, 0, 0.6);
            default: // der Saum zum Körper hin: blassblau
                return Rolled(7730 + k, y, x, look with { Body = steel ? (168, 177, 194) : (108, 115, 128), Dull = steel ? (152, 161, 178) : (95, 102, 115), Crusted = 0 }, 0, 0.5);
        }
    }

    /// <summary>Glühendes Metall: innen heller, darauf ein paar dunklere Flecken Zunder.</summary>
    private static Texel GlowTexel(int step, int px, int py)
    {
        var (r, g, b) = GlowColors[step];
        double light = Value(7711, px + 0.5, py + 0.5, 8) * 0.12 + (Hashing.Unit(7712, px, py, 1) - 0.5) * 0.1;
        if (Hashing.Unit(7713, px / 2, py / 2, 2) < 0.06) light -= 0.24;
        double k = 1 + light;
        return Rgb(r * k, g * k * (1 + light * 0.6), b * k); // dunkler heißt kühler, also röter
    }

    /// <summary>
    /// Bild eines Werkzeugs in diesem Zustand (<see cref="Hardening.Look"/>) fürs Fach, als RGBA in <see cref="TileSize"/>: gezeichnet wie sein Symbol
    /// (<see cref="DrawModelIcon"/>), nur mit den anderen Flächen.
    /// </summary>
    public static byte[] ToolIconRgba(ushort item, byte look)
    {
        var icon = DrawModelIcon(ItemRegistry.Get(item).Tile, item, wood: 0, look);
        var data = new byte[icon.Length * 4];
        for (int i = 0; i < icon.Length; i++) (data[i * 4], data[i * 4 + 1], data[i * 4 + 2], data[i * 4 + 3]) = icon[i];
        return data;
    }
}
