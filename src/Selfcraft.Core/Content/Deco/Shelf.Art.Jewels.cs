namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Schmucks: je Stoff ein Muster für die Form, je Stück ein gemaltes Bild mit dunklem Rand.</summary>
internal static partial class ShelfArt
{
    private static (byte R, byte G, byte B, byte A) Stuff(JewelStuff s, float shade)
    {
        int c = DecoJewels.Color(s);
        return Tone((c >> 16 & 255, c >> 8 & 255, c & 255), shade);
    }

    private static (byte R, byte G, byte B, byte A) SwatchTexel(JewelStuff s, int x, int y)
    {
        float grain = Noise(x, y, 100 + (int)s), patch = Soft(x, y, 8, 130 + (int)s);
        float shade = s switch
        {
            JewelStuff.Copper or JewelStuff.Bronze or JewelStuff.Silver or JewelStuff.Gold =>
                0.86f + patch * 0.2f + ((x + y) % 11 < 2 ? 0.16f : 0) + (grain - 0.5f) * 0.08f, // matt gebrauchtes Metall mit Schlieren
            JewelStuff.Pearl or JewelStuff.Jade or JewelStuff.Garnet => 0.9f + patch * 0.26f,
            JewelStuff.Feather => y % 3 == 0 ? 0.82f : 0.96f + grain * 0.08f,
            JewelStuff.Cord => ((x + y * 2) & 3) == 0 ? 0.72f : 0.98f + grain * 0.1f,
            _ => 0.84f + patch * 0.2f + grain * 0.14f,
        };
        return Stuff(s, shade);
    }

    internal static (byte R, byte G, byte B, byte A) JewelIcon(Jewel j, int x, int y)
    {
        if (Shape(j, x, y) is { } here) return Stuff(here.Stuff, here.Shade * (0.93f + Noise(x, y, 7) * 0.14f));
        for (int d = 0; d < 4; d++)
        {
            int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
            if (nx is >= 0 and < 32 && ny is >= 0 and < 32 && Shape(j, nx, ny) is not null) return (44, 32, 22, 255);
        }
        return default;
    }

    /// <summary>Was an diesem Pixel des Bildes liegt: Stoff und Helligkeit (oben links heller).</summary>
    private static (JewelStuff Stuff, float Shade)? Shape(Jewel j, int px, int py)
    {
        float x = px + 0.5f, y = py + 0.5f;
        (JewelStuff, float)? at = null;

        float Lit(float cx, float cy, float r) => 1 - System.Math.Clamp((x - cx + (y - cy)) / (r * 2.4f), -1, 1) * 0.24f;
        void Disc(float cx, float cy, float rx, float ry, JewelStuff s, float tone = 1)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            if (dx * dx + dy * dy <= 1) at = (s, Lit(cx, cy, System.MathF.Max(rx, ry)) * tone);
        }
        bool OnRing(float cx, float cy, float rx, float ry, float thick)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return System.MathF.Abs(System.MathF.Sqrt(dx * dx + dy * dy) - 1) * System.MathF.Min(rx, ry) <= thick / 2;
        }
        void Ring(float cx, float cy, float rx, float ry, float thick, JewelStuff s, float tone = 1)
        {
            if (OnRing(cx, cy, rx, ry, thick)) at = (s, Lit(cx, cy, System.MathF.Max(rx, ry)) * tone);
        }
        void Gem(float cx, float cy, float r, JewelStuff s)
        {
            float d = System.MathF.Abs(x - cx) + System.MathF.Abs(y - cy);
            if (d <= r) at = (s, (x < cx && y < cy ? 1.35f : x > cx && y > cy ? 0.75f : 1.02f));
        }
        static (float X, float Y) On(float cx, float cy, float rx, float ry, float degrees)
        {
            float r = degrees * System.MathF.PI / 180;
            return (cx + rx * System.MathF.Cos(r), cy + ry * System.MathF.Sin(r));
        }

        switch (j.Style)
        {
            case JewelStyle.Seeds:
                Ring(16, 15, 11, 8, 2, j.Main);
                for (int i = 0; i < 9; i++)
                {
                    var (sx, sy) = On(16, 15, 11, 8, 10 + i * 20);
                    if (j.Accent == JewelStuff.Feather)
                    {
                        if ((i & 1) == 0) Disc(sx, sy + 3.5f, 1.6f, 4.5f, j.Accent, i % 4 == 0 ? 1 : 0.82f);
                    }
                    else if (j.Accent == JewelStuff.Flint) Gem(sx, sy, 3.2f, j.Accent);
                    else if (j.Accent == JewelStuff.Bamboo) Disc(sx, sy, 2.6f, 1.9f, j.Accent, (i & 1) == 0 ? 1.1f : 0.85f);
                    else Disc(sx, sy, 2.1f, 2.6f, j.Accent, (i & 1) == 0 ? 1.06f : 0.9f);
                }
                Disc(16, 7, 1.8f, 1.6f, JewelStuff.Leather);
                break;
            case JewelStyle.Amulet:
                Ring(16, 12, 10.5f, 9.5f, 1.7f, j.Main);
                if (j.Accent == JewelStuff.Shell)
                    for (int i = 0; i < 5; i++)
                    {
                        var (sx, sy) = On(16, 12, 10.5f, 9.5f, 30 + i * 30);
                        Disc(sx, sy + 1.5f, 2.8f, 3, j.Accent, 1);
                        if (System.MathF.Abs(x - sx) < 0.6f && y > sy && y < sy + 4) at = (j.Accent, 0.72f);
                    }
                else if (j.Accent == JewelStuff.Acorn)
                {
                    Disc(16, 25, 3.6f, 4.6f, j.Accent);
                    Disc(16, 22, 4.3f, 2.6f, JewelStuff.Walnut, ((px + py) & 1) == 0 ? 1.1f : 0.85f);
                }
                else if (j.Accent == JewelStuff.Pine)
                    for (int i = 0; i < 4; i++) Disc(16, 22.5f + i * 2.2f, 4.2f - i * 0.9f, 1.7f, j.Accent, (i & 1) == 0 ? 1.12f : 0.86f);
                else
                {
                    Disc(16, 25, 3.8f, 4.8f, j.Accent);
                    if (px == 16 && py is >= 22 and <= 28) at = (j.Accent, 0.62f);
                }
                Disc(16, 21, 1.4f, 1.3f, JewelStuff.Leather);
                break;
            case JewelStyle.Bracers:
                for (int k = 0; k < 2; k++)
                {
                    float left = 4 + k * 13;
                    float wide = (y - 8) / 18f * 1.5f; // oben weiter als am Handgelenk
                    if (x >= left + wide && x <= left + 11 - wide && y >= 8 && y <= 26)
                    {
                        at = (j.Main, 1.1f - (x - left) / 11 * 0.3f);
                        if (y < 10.5f || y > 23.5f) at = (j.Main, 0.7f);
                        else if (System.MathF.Abs(x - (left + 5.5f) - (py % 4 < 2 ? 1 : -1)) < 1) at = (j.Accent, 1.15f);
                    }
                }
                break;
            case JewelStyle.Band:
            {
                float thick = j.Key == "bronze_armlet" ? 5.4f : 3.8f;
                Ring(16, 16, 11, 8.5f, thick, j.Main);
                if (OnRing(16, 16, 11, 8.5f, 1) && y < 16) at = (j.Main, 1.32f);
                if (j.Accent != j.Main)
                    for (int i = 0; i < 3; i++)
                    {
                        var (sx, sy) = On(16, 16, 11, 8.5f, 45 + i * 45);
                        Disc(sx, sy, 1.9f, 1.9f, j.Accent);
                    }
                break;
            }
            case JewelStyle.Chain:
                for (int i = 0; i < 16; i++)
                {
                    var (sx, sy) = On(16, 16, 11, 10.5f, i * 22.5f);
                    Ring(sx, sy, 2.4f, 2.4f, 1.4f, j.Main, (i & 1) == 0 ? 1.12f : 0.86f);
                }
                break;
            case JewelStyle.Torc:
                Ring(16, 16, 11, 10.5f, 3.2f, j.Main, ((px + py) % 3) == 0 ? 0.8f : 1.08f); // gedreht
                if (y < 10 && System.MathF.Abs(x - 16) < 5) at = null;
                Disc(10.6f, 7.4f, 2.6f, 2.6f, j.Accent, 1.15f);
                Disc(21.4f, 7.4f, 2.6f, 2.6f, j.Accent, 1.15f);
                break;
            case JewelStyle.Gem:
                Ring(16, 11.5f, 10, 8.5f, 1.6f, j.Main, ((px + py) & 1) == 0 ? 1.15f : 0.85f);
                Gem(16, 23, 6.4f, j.Main);
                Gem(16, 23, 4, j.Accent);
                break;
            case JewelStyle.Pearls:
                Ring(16, 16, 11, 10.5f, 0.8f, j.Accent);
                for (int i = 0; i < 16; i++)
                {
                    var (sx, sy) = On(16, 16, 11, 10.5f, i * 22.5f);
                    Disc(sx, sy, 2.2f, 2.2f, j.Main);
                }
                break;
            case JewelStyle.Collar:
            {
                float ox = (x - 16) / 14, oy = (y - 8) / 19, ix = (x - 16) / 8, iy = (y - 6) / 10;
                if (ox * ox + oy * oy <= 1 && ix * ix + iy * iy >= 1 && y >= 6)
                {
                    at = (j.Main, Lit(16, 16, 12));
                    if (ox * ox + oy * oy > 0.82f) at = (j.Main, 0.72f);
                }
                for (int i = 0; i < 5; i++)
                {
                    var (sx, sy) = On(16, 7, 11, 14.5f, 30 + i * 30);
                    Gem(sx, sy, i == 2 ? 3.4f : 2.4f, j.Accent);
                }
                break;
            }
            case JewelStyle.Diadem:
                Ring(16, 13, 13, 9, 2.6f, j.Main);
                if (y < 13) at = null;
                Gem(16, 21, 5.4f, j.Main);
                Gem(16, 21.5f, 3, j.Accent);
                Disc(9, 20.5f, 1.7f, 1.7f, j.Accent);
                Disc(23, 20.5f, 1.7f, 1.7f, j.Accent);
                break;
            default:
                if (x >= 5 && x <= 27 && y >= 18 && y <= 25) at = (j.Main, y < 19.5f ? 1.25f : y > 23.5f ? 0.72f : 1);
                for (int i = 0; i < 5; i++)
                {
                    float cx = 7 + i * 4.5f, top = i % 2 == 0 ? 8 : 12;
                    if (y >= top && y < 18 && System.MathF.Abs(x - cx) <= (y - top) / (18 - top) * 2.4f + 0.3f) at = (j.Main, x < cx ? 1.15f : 0.85f);
                    Disc(cx, top, 1.3f, 1.3f, j.Main, 1.2f);
                }
                for (int i = 0; i < 3; i++) Gem(9.5f + i * 6.5f, 21.5f, 2.3f, j.Accent);
                break;
        }
        return at;
    }
}
