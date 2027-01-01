namespace Selfcraft.Core.Content;

/// <summary>Kacheln fürs Fotografieren und Drucken, 32 × 32, hinter denen des Schreibens. Die Motive sitzen so, wie ein Blatt von 14 × 9⅓ Pixeln sie zeigt.</summary>
public static class StudioArt
{
    public const int Photo = 0, Negative = 1, Plate = 2, Paper = 3, Bellows = 4, Letters = 5, Text = 6, Notice = 7, Map = 8, Cut = 9, Print = 10, Body = 11, Film = 12,
        Album = 13, RedGlass = 14, Powder = 15, Bath = 16, Enamel = 17, Lens = 18, Count = 19;

    /// <summary>Die erste Kachel liegt hinter dem Symbol des Siebs.</summary>
    public const int First = WritingArt.Count + 1;

    public static int Tile(int index) => ContentPacks.Of(ContentId.Writing).FirstTile + First + index;

    private static int Noise(int x, int y, int seed) => (int)((uint)(x * 73856093 ^ y * 19349663 ^ (seed + 31) * 83492791) >> 6) % 15 - 7;

    private static (byte, byte, byte, byte) Tone(float r, float g, float b, float add = 0) =>
        ((byte)System.Math.Clamp(r + add, 0, 255), (byte)System.Math.Clamp(g + add, 0, 255), (byte)System.Math.Clamp(b + add, 0, 255), 255);

    /// <summary>Helligkeit der kleinen Landschaft (Himmel, Sonne, Berge, Baum), 0 bis 1; u von links, v von oben.</summary>
    private static float Scene(float u, float v)
    {
        float hill = 0.52f + 0.13f * MathF.Sin(u * 5.2f + 0.6f) + 0.05f * MathF.Sin(u * 13), near = 0.78f + 0.05f * MathF.Sin(u * 7 + 2);
        float trunk = MathF.Abs(u - 0.27f), crown = (u - 0.27f) * (u - 0.27f) * 1.9f + (v - 0.44f) * (v - 0.44f);
        if (crown < 0.026f) return 0.2f + (u > 0.27f ? 0 : 0.1f);
        if (trunk < 0.025f && v is > 0.44f and < 0.84f) return 0.16f;
        if ((u - 0.74f) * (u - 0.74f) * 2.2f + (v - 0.24f) * (v - 0.24f) < 0.011f) return 1;
        return v > near ? 0.36f : v > hill ? 0.55f - (v - hill) * 0.3f : 0.86f - v * 0.16f;
    }

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        int n = Noise(x, y, index);
        float u = (x - 4) / 24f, v = (y - 9) / 14f; // das Motiv, innen ein heller Rand
        bool inside = x is >= 4 and < 28 && y is >= 9 and < 23;
        switch (index)
        {
            case Photo:
            {
                if (!inside) return Tone(240, 234, 220, n * 0.4f);
                var (r, g, b) = PictureCodec.Sepia(Scene(u, v));
                return Tone(r, g, b, n * 0.5f);
            }
            case Negative:
            {
                float d = inside ? 1 - Scene(u, v) : 0.1f;
                return Tone(28 + d * 168, 31 + d * 164, 36 + d * 166, n * 0.4f);
            }
            case Plate: // Glas mit matter, silbergrauer Schicht
                return Tone(150, 156, 158, (x + y is > 20 and < 26 ? 34 : 0) + n * 0.7f + (x is < 3 or > 28 || y is < 7 or > 24 ? -26 : 0));
            case Paper:
                return Tone(238, 232, 214, n * 0.5f + (Noise(x / 2, y, 5) > 5 ? -5 : 0));
            case Bellows: // schwarzes Leder in Falten
                return Tone(40, 34, 34, n * 0.7f + (y % 4) switch { 0 => 20, 1 => 8, 2 => -6, _ => -14 });
            case Letters:
            {
                int cx = x % 4, cy = y % 5; // Lettern in Zeilen, dazwischen Blindmaterial
                bool face = cx is 1 or 2 && cy is >= 1 and <= 3 && (Noise(x / 4, y / 5, 9) & 1) + (cx + cy & 1) > 0;
                return face ? Tone(196, 198, 204, n) : Tone(104, 108, 118, n + (cy == 0 ? -24 : 0));
            }
            case Text:
            case Notice:
            {
                bool big = index == Notice;
                float shade = Noise(x / 5, y / 5, 11) * 0.7f + n * 0.4f;
                bool head = big ? y is >= 8 and <= 12 && x is >= 5 and <= 26 && Noise(x / 2, 3, 7) > -5 : y is 8 or 9 && x is >= 8 and <= 23;
                bool line = !head && y > (big ? 14 : 11) && y < 25 && y % (big ? 3 : 2) == 0 && x is >= 5 and <= 26 && !(y > 21 && x > 17) && Noise(x / 2, y, 21) > -6;
                return head || line ? Tone(44, 38, 36, n) : Tone(228, 213, 174, shade);
            }
            case Map:
            {
                float land = MathF.Sin(x * 0.42f + 1) * MathF.Cos(y * 0.5f) + Noise(x / 3, y / 3, 2) * 0.05f;
                bool coast = MathF.Abs(land - 0.05f) < 0.14f, rim = x is 3 or 28 || y is 8 or 23;
                if (x is < 3 or > 28 || y is < 8 or > 23) return Tone(222, 204, 160, n * 0.6f);
                if (rim) return Tone(92, 66, 42, n);
                if (System.Math.Abs(x - y) < 1 && x is > 12 and < 20) return Tone(150, 48, 38, n);
                return coast ? Tone(104, 78, 52, n) : land > 0 ? Tone(190, 182, 120, n) : Tone(150, 176, 176, n);
            }
            case Cut:
            {
                bool stands = inside && Scene(1 - u, v) < 0.5f;
                int grain = Noise(x / 7, y, 6) * 2;
                return !inside ? Tone(166, 124, 78, grain + n * 0.5f) : stands ? Tone(74, 48, 32, n * 0.6f) : Tone(206, 166, 110, grain + n * 0.5f + (y % 4 == 0 ? -10 : 0));
            }
            case Print:
            {
                bool dark = inside && Scene(u, v) switch { < 0.5f => true, < 0.62f => (x + y) % 2 == 0, < 0.8f => (x + y * 2) % 5 == 0, _ => false };
                return dark ? Tone(36, 32, 36, n) : Tone(232, 220, 188, n * 0.6f);
            }
            case Body: // genarbter Kunststoff
                return Tone(48, 50, 56, n + (Noise(x / 2, y / 2, 3) > 3 ? 8 : 0));
            case Film:
            {
                if (y is >= 13 and < 19) return Tone(226, 222, 214, n * 0.4f);
                return y is 11 or 12 ? Tone(214, 92, 48) : y is 19 or 20 ? Tone(66, 132, 164) : Tone(52, 54, 62, n);
            }
            case Album:
            {
                bool rim = x is 4 or 27 && y is >= 4 and <= 27 || y is 4 or 27 && x is >= 4 and <= 27;
                float oval = (x - 15.5f) * (x - 15.5f) / 49 + (y - 15.5f) * (y - 15.5f) / 25;
                if (rim || oval is > 0.8f and < 1.25f) return Tone(190, 152, 78, n);
                return oval <= 0.8f ? Tone(206, 188, 150, n) : Tone(104, 36, 34, n + (Noise(x / 2, y / 2, 4) >> 1));
            }
            case RedGlass:
                return Tone(214 + (y is > 10 and < 22 ? 32 : 0), 46, 30, n);
            case Bath: // Entwickler und Fixierbad, ruhig, mit ein paar hellen Streifen
                return Tone(118, 142, 138, n * 0.3f + 9 * MathF.Sin(x * 0.45f + MathF.Sin(y * 0.6f) * 1.6f) + (Noise(x / 6, y / 2, 13) > 6 ? 16 : 0));
            case Enamel: // weißes Email, am Rand abgestoßen
                return Tone(226, 226, 218, n * 0.5f) is var white && Noise(x, y / 2, 15) > 6 && y % 11 < 2 ? Tone(92, 84, 80, n) : white;
            case Lens: // dunkles Glas mit einem Lichtfleck
            {
                float far = MathF.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16;
                return (x - 10) * (x - 10) + (y - 10) * (y - 10) < 12 ? Tone(214, 226, 236) : Tone(34 + far * 26, 46 + far * 34, 74 + far * 40, n * 0.4f);
            }
            default: // Pulver im Glas
                return Tone(222, 222, 216, n * 1.4f + (Noise(x / 3, y / 3, 8) > 4 ? -18 : 0));
        }
    }
}
