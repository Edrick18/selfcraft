namespace Selfcraft.Core.Content.Trade;

/// <summary>Die Kacheln des Handels, 32 × 32, selbst gemalt: Tresen, Stoff, Messing, Warenkiste, Zeltbahnen, Münze und Schatzskizze.</summary>
internal static class TradeArt
{
    public const int Wood = 0, Top = 1, Cloth = 2, Brass = 3, Crate = 4, Goods = 5, CanvasPlain = 6, CanvasRed = 7, CanvasBlue = 8, CanvasGreen = 9, Coin = 10, Sketch = 11;
    public const int Count = 12;

    private static float Noise(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 1023) / 1023f;
        }
    }

    private static (byte, byte, byte, byte) Shade(int rgb, float light, byte alpha = 255)
    {
        static byte C(float v) => (byte)System.Math.Clamp(v, 0, 255);
        return (C((rgb >> 16 & 255) * light), C((rgb >> 8 & 255) * light), C((rgb & 255) * light), alpha);
    }

    /// <summary>Bretter mit Maserung und Fugen.</summary>
    private static (byte, byte, byte, byte) Plank(int x, int y, int rgb, int seed)
    {
        int board = y / 8;
        float grain = 0.9f + 0.18f * Noise(x / 6 + board * 17, y, seed) + 0.06f * Noise(x, y, seed + 1);
        if (y % 8 == 0) grain *= 0.62f;
        if ((x + board * 11) % 24 == 0) grain *= 0.72f;
        return Shade(rgb, grain);
    }

    /// <summary>Zeltbahn: Gewebe mit senkrechten Falten und einer Naht.</summary>
    private static (byte, byte, byte, byte) Canvas(int x, int y, int rgb, int seed)
    {
        float fold = 0.94f + 0.08f * MathF.Sin((x + 3 * Noise(0, y / 7, seed)) * 0.55f);
        float weave = ((x + y) & 1) == 0 ? 1.03f : 0.97f;
        float light = fold * weave * (0.96f + 0.08f * Noise(x, y, seed));
        if (y == 15 || y == 16) light *= y == 15 ? 0.82f : 1.08f;
        return Shade(rgb, light);
    }

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        switch (index)
        {
            case Wood:
            {
                bool frame = x < 3 || x > 28 || y < 4 || y > 27;
                return frame ? Plank(y, x, 0x6E4A2A, 11) : Plank(x, y, 0x8C6238, 12);
            }
            case Top:
                return Plank(x, y, 0xA77B45, 21);
            case Cloth:
            {
                if (y < 3 || y > 28 || x < 2 || x > 29) return Shade(0xC9A34A, 0.92f + 0.16f * Noise(x, y, 31));
                bool diamond = System.Math.Abs(x % 8 - 4) + System.Math.Abs(y % 8 - 4) == 3;
                return diamond ? Shade(0xB8893A, 1f) : Shade(0x8E2F28, 0.9f + 0.16f * Noise(x, y, 32));
            }
            case Brass:
                return Shade(0xC39A3E, 0.85f + 0.25f * Noise(x / 2, y / 2, 41) + (x + y < 14 ? 0.18f : 0));
            case Crate:
            {
                bool brace = x < 4 || x > 27 || y < 4 || y > 27 || System.Math.Abs(x - y) < 3;
                return brace ? Plank(y, x, 0x7A5530, 51) : Plank(x, y, 0xA9804C, 52);
            }
            case Goods:
            {
                // Äpfel, Rüben, ein Sack und Käse: bunte Haufen mit Glanzlicht
                int cx = x / 8, cy = y / 8;
                int[] colors = [0xA8342B, 0xD9A23B, 0x6E8E3A, 0xC9B48A, 0x8E4A8A, 0xD26A2C, 0xB9562E];
                int color = colors[(int)(Noise(cx, cy, 61) * (colors.Length - 1) + 0.5f)];
                float dx = x % 8 - 3.5f, dy = y % 8 - 3.5f, far = dx * dx + dy * dy;
                if (far > 17) return Shade(0x5A3E22, 0.7f + 0.2f * Noise(x, y, 62));
                return Shade(color, 1.18f - far * 0.028f + (dx < -1 && dy < -1 ? 0.18f : 0) + 0.08f * Noise(x, y, 63));
            }
            case CanvasPlain: return Canvas(x, y, 0xD9CBA8, 71);
            case CanvasRed: return Canvas(x, y, 0xB04536, 72);
            case CanvasBlue: return Canvas(x, y, 0x46709E, 73);
            case CanvasGreen: return Canvas(x, y, 0x5E7F46, 74);
            case Coin:
            {
                float dx = x - 15.5f, dy = y - 15.5f, far = MathF.Sqrt(dx * dx + dy * dy);
                if (far > 14.5f) return (0, 0, 0, 0);
                float light = 0.92f + 0.16f * Noise(x / 2, y / 2, 81) - (dx + dy) * 0.012f;
                if (far > 12f) return Shade(0xB8933C, light * 0.82f);          // Rand
                if (far is > 9.5f and < 10.6f) return Shade(0x8F6F2A, light);   // Perlkreis
                // ein Baum als Prägung
                bool crown = (dx * dx + (dy + 3) * (dy + 3)) < 26, trunk = System.Math.Abs(dx) < 1.6f && dy is >= 0 and < 7, root = dy is >= 6 and < 8 && System.Math.Abs(dx) < 4;
                return Shade(0xD9B455, light * (crown || trunk || root ? 0.72f : 1f));
            }
            default: // Sketch: vergilbtes Pergament mit Küstenlinie, Weg und Kreuz
            {
                if (x < 2 || x > 29 || y < 3 || y > 28) return (0, 0, 0, 0);
                float paper = 0.93f + 0.12f * Noise(x / 3, y / 3, 91) + 0.04f * Noise(x, y, 92);
                if (x < 4 || x > 27 || y < 5 || y > 26) paper *= 0.82f;
                float coast = 10 + 4 * MathF.Sin(x * 0.3f) + 2 * MathF.Sin(x * 0.9f);
                if (System.Math.Abs(y - coast) < 0.9f) return Shade(0x6B5A3A, paper);
                if (System.Math.Abs(y - (22 - x * 0.35f)) < 0.8f && (x / 2) % 2 == 0 && x < 21) return Shade(0x8A3A24, paper);
                if (System.Math.Abs(System.Math.Abs(x - 23) - System.Math.Abs(y - 15)) < 1 && System.Math.Abs(x - 23) <= 3 && System.Math.Abs(y - 15) <= 3) return Shade(0xA82A20, paper);
                return Shade(0xD8C08A, paper);
            }
        }
    }
}
