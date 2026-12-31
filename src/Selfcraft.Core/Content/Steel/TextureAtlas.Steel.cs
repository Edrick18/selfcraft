using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.SteelTiles;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Pakets Steel (<see cref="SteelTiles"/>): 32 × 32, nahtlos, von vornherein in ihren endgültigen Farben.</summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> SteelIcons = new();

    private static Texel? SteelTexel(int tile, int x, int y)
    {
        if (!T.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileSteel0;
        return k < T.Surfaces ? SteelSurface(k, x, y) : SteelIcons.GetOrAdd(k - T.Surfaces, n => DrawSteelIcon(T.Icons[n]))[y * TileSize + x];
    }

    /// <summary>Für das 16er-Raster: bei den Symbolen deckend, sobald einer der vier feinen Punkte deckt.</summary>
    private static Texel? SteelCoarse(int tile, int x, int y)
    {
        if (!T.IsTile(tile)) return null;
        foreach (var (dx, dy) in new[] { (1, 1), (0, 0), (1, 0), (0, 1) })
            if (SteelTexel(tile, x * 2 + dx, y * 2 + dy) is { A: >= 128 } p) return p;
        return Clear;
    }

    private static Texel[] DrawSteelIcon(ushort item) => item switch
    {
        SteelIds.Cable => DrawRayIcon(Models.SuperCoilIcon, (0.45f, 0.4f, 0.8f), 0.95f),
        SteelIds.Rabble => DrawRayIcon(Models.ItemForm(item)!, (-0.3f, 0.35f, 0.89f), 0.98f),
        _ => DrawRayIcon(SteelIds.Is(item) ? Models.SteelItem(item)! : Models.ItemForm(item)!, (0.46f, 0.42f, 0.78f), 0.95f),
    };

    private static Texel SteelSurface(int k, int x, int y)
    {
        int seed = 9700 + k * 17;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8), wide = Value(seed + 2, x + 0.5, y + 0.5, 16);
        switch (k)
        {
            case T.Sheath: // gewelltes Edelstahlrohr mit Eishauch in den Tälern
            {
                double wave = 0.5 + 0.5 * System.Math.Sin(y * System.Math.PI / 2 + 0.6);
                return Rgb(168 + wave * 44 + n * 8, 180 + wave * 40 + n * 8, 190 + wave * 38 + n * 7);
            }
            case T.SheathBand: // blaue Muffe mit hellem Rand
                return y % 16 is 0 or 15 ? Tone(176, 204, 224, 1 + n * 0.05) : Tone(38, 104, 168, 1 + n * 0.08 + soft * 0.08);
            case T.Shell: // Kesselblech: Nietreihen an den Stößen, Hitze hat es bläulich und rostig anlaufen lassen
            {
                int rx = x % 8, ry = y % 16;
                double tint = wide * 0.5 + 0.5;
                if (ry is 2 or 3 && rx is 3 or 4 && ry is 2 or 3) return ry == 2 ? Tone(136, 134, 134, 1 + n * 0.06) : Tone(62, 60, 62, 1);
                if (ry == 4 && rx is 3 or 4 && ry == 4) return Tone(48, 47, 50, 1);
                if (ry == 0) return Tone(46, 45, 48, 1 + n * 0.1);
                return Rgb(88 + tint * 22 + n * 9 + soft * 7, 84 + tint * 8 + n * 9 + soft * 7, 88 - tint * 10 + n * 9 + soft * 7);
            }
            case T.Band: // dicker Reifen, an den Kanten blank gescheuert
                return y % 8 is 0 or 7 ? Tone(126, 124, 124, 1 + n * 0.08) : Tone(74, 73, 78, 1 + n * 0.1 + soft * 0.07);
            case T.Lining: // gestampfter Ganister, gesintert, mit Schlackennasen
                return Hashing.Unit(seed, x, y / 2, 6) > 0.93 ? Tone(84, 60, 50, 1 + n * 0.14) : Tone(134, 98, 78, 1 + n * 0.14 + soft * 0.2 + wide * 0.1);
            case T.Cast: // Grauguss mit Sandkorn und stumpfem Anstrich
                return Tone(82, 90, 92, 1 + n * 0.13 + soft * 0.09 + (Hashing.Unit(seed, x, y, 5) > 0.985 ? -0.3 : 0));
            case T.Machined: return Brush(seed, x, y, 172, 174, 178, 20);
            case T.MoldIron: // Kokille: dunkel, vom Zunder schuppig, wo der Stahl heruntertropfte rotbraun
                return wide > 0.32 && Hashing.Unit(seed, x / 2, y, 7) > 0.45 ? Tone(106, 72, 56, 1 + n * 0.16) : Tone(66, 62, 64, 1 + n * 0.18 + soft * 0.14);
            case T.Pig: // gelb, mit dunkleren Häuten, die sich darauf bilden
            {
                double skin = System.Math.Clamp(soft * 1.4 + wide * 0.7 + n * 0.15, -1, 1);
                return skin > 0.3 ? Rgb(232, 104 - skin * 30, 28) : Rgb(255, 176 - skin * 34, 66 - skin * 26);
            }
            case T.Steel: // fast weiß
            {
                double skin = System.Math.Clamp(soft * 1.2 + wide * 0.6 + n * 0.12, -1, 1);
                return Rgb(255, 232 - System.Math.Max(0, skin) * 46, 168 - skin * 52);
            }
            case T.Crust: // Schlacke auf dem Bad: schwarzgrau, in den Rissen glüht es
                return System.Math.Abs(soft) < 0.05 ? Rgb(236, 112 + n * 30, 38) : Tone(70, 62, 60, 1 + n * 0.2 + soft * 0.3);
            default: return Rgb(255, 0, 255);
        }
    }
}
