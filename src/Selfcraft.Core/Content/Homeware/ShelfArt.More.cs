namespace Selfcraft.Core.Content;

/// <summary>Muster der weiteren Satteldecken (<see cref="DecoBlankets.More"/>).</summary>
internal static partial class ShelfArt
{
    internal static (byte R, byte G, byte B, byte A) MoreCloth(Blanket b, int x, int y) => ClothTexel(b, x, y);

    /// <summary>Farbe an der Stelle (u quer, v von oben, je 0 bis 1).</summary>
    private static int MorePattern(Blanket b, float u, float v, int x, int y)
    {
        float in_ = MathF.Min(MathF.Min(u, 1 - u), MathF.Min(v, 1 - v)); // Abstand zum Rand
        switch (b.Look)
        {
            case BlanketLook.Chevron:
                if (in_ < 0.08f) return b.Hem;
                float w = (v + MathF.Abs(u - 0.5f) * 0.9f) % 0.3f;
                return w is > 0.06f and < 0.17f ? b.Trim : w is > 0.2f and < 0.23f ? b.Hem : b.Body;
            case BlanketLook.Halved:
                return in_ < 0.07f || MathF.Abs(u - 0.5f) < 0.03f ? b.Hem : u < 0.5f ? b.Body : b.Trim;
            case BlanketLook.Striped:
                if (in_ < 0.07f) return b.Hem;
                float s = u % 0.2f;
                return s is > 0.05f and < 0.1f ? b.Trim : s is > 0.13f and < 0.155f ? b.Hem : b.Body;
            case BlanketLook.Ermine:
                if (in_ >= 0.2f) return in_ < 0.235f || MathF.Abs(u - 0.5f) + MathF.Abs(v - 0.5f) is > 0.1f and < 0.16f ? b.Trim : b.Body;
                int k = v is < 0.2f or > 0.8f ? x : y, across = v is < 0.2f or > 0.8f ? y < 16 ? y : 31 - y : x < 16 ? x : 31 - x;
                return k % 5 == 2 && across is >= 1 and <= 4 || k % 5 is 1 or 3 && across == 4 ? 0x2A2326 : b.Hem;
            case BlanketLook.Damask:
                if (in_ < 0.07f) return b.Hem;
                if (in_ is > 0.1f and < 0.13f) return b.Hem;
                float a = MathF.Abs(u * 3 % 1 - 0.5f), c = MathF.Abs((v * 3 + (int)(u * 3) % 2 * 0.5f) % 1 - 0.5f), d = a * 1.3f + c;
                return d is > 0.34f and < 0.46f || d < 0.12f || a < 0.05f && c < 0.34f ? b.Trim : b.Body;
            case BlanketLook.Starred:
                if (in_ < 0.07f) return b.Hem;
                foreach (var (sx, sy, r) in Stars)
                    if (MathF.Abs(x - sx) + MathF.Abs(y - sy) is var far && far <= r && (x == sx || y == sy || far <= r - 1)) return b.Trim;
                return b.Body;
            default: // Flicken mit Nähten
                int px = x / 8, py = y / 8, tone = (px * 7 + py * 5 + px * py) % 5;
                if ((x % 8 == 0 || y % 8 == 0) && (x + y) % 3 != 0) return b.Hem;
                return tone switch { 0 => b.Body, 1 => b.Trim, 2 => 0x5F7058, 3 => 0x5A6880, _ => 0xB09A6C };
        }
    }

    private static readonly (int X, int Y, int R)[] Stars = [(7, 7, 3), (17, 5, 2), (25, 9, 3), (12, 14, 2), (21, 16, 3), (6, 19, 2), (14, 23, 3), (25, 24, 2), (28, 17, 1), (4, 26, 1), (19, 27, 1)];
}
