using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Kacheln des Teils „Shelf“ (32 × 32), aus Rauschen gemalt: Bucheinbände, Schnitt, Rollen, Bänder.</summary>
internal static partial class ShelfArt
{
    public const int Cover0 = 0; // zehn Einbände in der Reihenfolge von Dye, Braun ist das ungefärbte Leder
    public const int Pages = 10, Gold = 11, Roll = 12, RollEnd = 13, MapRoll = 14, PlanRoll = 15, RibbonRed = 16, RibbonBlue = 17, Band = 18;
    public const int BlanketCloth0 = 19, BlanketIcon0 = 29; // je zehn Satteldecken
    public const int JewelIcon0 = 39, Swatch0 = 79; // vierzig Schmuckbilder, dahinter die Stoffe (JewelStuff)
    public const int Count = Swatch0 + 27;

    /// <summary>Körnung je Pixel, gleichbleibend (0 bis 1).</summary>
    internal static float Noise(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 362437);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 1023) / 1023f;
        }
    }

    /// <summary>Weiches Rauschen mit dem Raster <paramref name="cell"/> (kachelt über 32 Pixel).</summary>
    internal static float Soft(int x, int y, int cell, int seed)
    {
        int n = 32 / cell, cx = x / cell, cy = y / cell;
        float fx = (x % cell) / (float)cell, fy = (y % cell) / (float)cell;
        float a = Noise(cx % n, cy % n, seed), b = Noise((cx + 1) % n, cy % n, seed), c = Noise(cx % n, (cy + 1) % n, seed), d = Noise((cx + 1) % n, (cy + 1) % n, seed);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }

    internal static (byte, byte, byte, byte) Tone((int R, int G, int B) c, float f) =>
        ((byte)System.Math.Clamp((int)(c.R * f), 0, 255), (byte)System.Math.Clamp((int)(c.G * f), 0, 255), (byte)System.Math.Clamp((int)(c.B * f), 0, 255), 255);

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        float grain = Noise(x, y, index + 3), patch = Soft(x, y, 8, index + 11);
        float matte = 0.9f + patch * 0.18f + (grain - 0.5f) * 0.1f;
        switch (index)
        {
            case >= Cover0 and < Pages:
            {
                var dye = (Dye)(index - Cover0);
                var (r, g, b) = Dyes.Rgb(dye);
                if (dye == Dye.Brown) (r, g, b) = (112, 76, 48);
                // Leder: Poren und blanke Stellen an den Kanten
                float pore = Noise(x, y, 61) < 0.08f ? 0.84f : 1;
                return Tone((r, g, b), matte * pore);
            }
            case Pages:
                return Tone((206, 193, 163), matte * (y % 3 == 0 ? 0.86f : 1));
            case Gold:
                return Tone((168, 136, 74), 0.88f + grain * 0.24f);
            case Roll:
                return Tone((201, 184, 146), matte * (x % 9 == 4 ? 0.93f : 1));
            case RollEnd:
            {
                float dx = x - 15.5f, dy = y - 15.5f;
                float ring = (System.MathF.Sqrt(dx * dx + dy * dy) + System.MathF.Atan2(dy, dx) * 0.64f) % 4;
                return Tone((190, 172, 132), ring < 1.4f ? 0.62f : matte);
            }
            case MapRoll:
                return Tone((176, 148, 100), matte * (Soft(x, y, 4, 71) > 0.68f ? 0.8f : 1));
            case PlanRoll:
                return Tone((108, 122, 142), matte * (x % 8 == 3 || y % 8 == 3 ? 1.22f : 1));
            case RibbonRed:
                return Tone((140, 56, 48), matte);
            case RibbonBlue:
                return Tone((58, 72, 112), matte);
            case Band:
                return Tone((108, 78, 50), matte);
            case >= BlanketCloth0 and < BlanketIcon0:
                return ClothTexel(DecoBlankets.All[index - BlanketCloth0], x, y);
            case >= BlanketIcon0 and < JewelIcon0:
                return IconTexel(DecoBlankets.All[index - BlanketIcon0], x, y);
            case >= JewelIcon0 and < Swatch0:
                return JewelIcon(DecoJewels.All[index - JewelIcon0], x, y);
            case >= Swatch0 and < Count:
                return SwatchTexel((JewelStuff)(index - Swatch0), x, y);
            default:
                return default;
        }
    }
}
