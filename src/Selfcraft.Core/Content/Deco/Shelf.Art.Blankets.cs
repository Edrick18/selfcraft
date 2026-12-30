namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln der Satteldecken: das Tuch für die Form in der Hand und am Boden, und das Bild der gefalteten Decke.</summary>
internal static partial class ShelfArt
{
    /// <summary>Farbe des Musters an der Stelle (u quer, v von oben, je 0 bis 1).</summary>
    private static int Pattern(Blanket b, float u, float v, int x, int y)
    {
        bool edge = u < 0.08f || u > 0.92f || v < 0.09f || v > 0.91f;
        switch (b.Look)
        {
            case BlanketLook.Hide:
                return Soft(x, y, 8, 51) > 0.6f ? b.Trim : Soft(x, y, 4, 53) < 0.3f ? b.Hem : b.Body;
            case BlanketLook.Plain:
                return edge ? b.Hem : v is > 0.18f and < 0.24f or > 0.76f and < 0.82f ? b.Trim : b.Body;
            case BlanketLook.Banded:
                return edge ? b.Hem : v is > 0.38f and < 0.6f or > 0.68f and < 0.74f ? b.Trim : b.Body;
            case BlanketLook.Plaid:
                return edge ? b.Hem : (u % 0.3f) is > 0.17f and < 0.23f || (v % 0.33f) is > 0.24f and < 0.31f ? b.Trim : b.Body;
            case BlanketLook.Embroidered:
                if (edge) return b.Hem;
                float dx = System.MathF.Abs((u - 0.08f) % 0.21f - 0.105f), dy = System.MathF.Abs(v - 0.48f);
                return dx + dy < 0.11f || v is > 0.72f and < 0.77f ? b.Trim : b.Body;
            case > BlanketLook.Fringed:
                return MorePattern(b, u, v, x, y); // Content/Homeware
            default:
                return v is > 0.26f and < 0.34f or > 0.5f and < 0.56f ? b.Hem : v is > 0.34f and < 0.5f ? b.Trim : b.Body;
        }
    }

    private static (byte, byte, byte, byte) Weave(int rgb, int x, int y, int seed, float shade)
    {
        float grain = Noise(x, y, seed) - 0.5f, patch = Soft(x, y, 8, seed + 5);
        float weave = ((x + y) & 1) == 0 ? 1.02f : 0.96f;
        return Tone((rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255), shade * weave * (0.92f + patch * 0.14f + grain * 0.1f));
    }

    private static (byte R, byte G, byte B, byte A) ClothTexel(Blanket b, int x, int y) => Weave(Pattern(b, x / 31f, y / 31f, x, y), x, y, 90, 1);

    /// <summary>Die gefaltete Decke von schräg oben: unten die Fläche, oben die umgeschlagene Lage.</summary>
    private static (byte R, byte G, byte B, byte A) IconTexel(Blanket b, int x, int y)
    {
        const int left = 3, right = 28, top = 6, fold = 12, bottom = 26;
        if (x < left || x > right || y < top || y > bottom) return Fringe(b, x, y, bottom);
        bool corner = (x == left || x == right) && (y == top || y == bottom);
        if (corner) return default;
        if (b.Look == BlanketLook.Hide && (x == left || x == right || y == bottom) && Noise(x, y, 77) < 0.45f) return default;
        float u = (x - left) / (float)(right - left);
        if (y < fold) // die umgeschlagene Lage liegt obenauf, heller
            return Weave(Pattern(b, u, (y - top) / (float)(fold - top) * 0.22f + 0.74f, x, y), x, y, 90, 1.12f);
        float shade = y == fold ? 0.6f : y == fold + 1 ? 0.82f : x >= right - 1 ? 0.84f : 1;
        return Weave(Pattern(b, u, (y - fold) / (float)(bottom - fold), x, y), x, y, 90, shade);
    }

    private static (byte R, byte G, byte B, byte A) Fringe(Blanket b, int x, int y, int bottom) =>
        b.Look == BlanketLook.Fringed && y > bottom && y <= bottom + 3 && x >= 4 && x <= 27 && x % 3 != 0 ? Weave(b.Trim, x, y, 93, 1) : default;
}
