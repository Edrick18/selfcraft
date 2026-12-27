namespace Selfcraft.Core.Content.Explore;

/// <summary>
/// Die Kacheln des Pakets (32 × 32, selbst gemalt): Ton der fünf Krüge, die Teile des Versetzers, morsche Steinplatten, Rost, Papier und Stoff sowie die
/// Symbole des Gleitschirms, seines Bauplans, der Schatzkarte und des Resonanzkerns.
/// </summary>
public static class ExploreArt
{
    public const int ClaySupply = 0, ClayCraft = 1, ClayOre = 2, ClayTreasure = 3, ClayTech = 4, JarMouth = 5, BandGold = 6, BandCopper = 7, Plate = 8,
        PlateRust = 9, Coil = 10, CoreGlow = 11, CoreDull = 12, Brittle = 13, Rust = 14, Paper = 15, Drawing = 16, Cloth = 17, Wood = 18, Strap = 19,
        MapIcon = 20, PlanIcon = 21, GliderIcon = 22, CoreIcon = 23;

    public const int Count = 24;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => index switch
    {
        MapIcon => Map(x, y),
        PlanIcon => Scroll(x, y),
        GliderIcon => Wing(x, y),
        CoreIcon => Core(x, y),
        _ => Full(index, x, y),
    };

    private static (byte, byte, byte, byte) None => (0, 0, 0, 0);

    private static (byte, byte, byte, byte) Full(int index, int x, int y)
    {
        var c = index switch
        {
            ClaySupply => Clay(x, y, 0x9A6236, 0x6E4022),
            ClayCraft => Clay(x, y, 0xA84B32, 0x7A2E1E),
            ClayOre => Clay(x, y, 0x605A56, 0x3E3935),
            ClayTreasure => Clay(x, y, 0x7A2C2C, 0x52181C),
            ClayTech => Clay(x, y, 0x4A6A74, 0x2E474F),
            JarMouth => Shade(0x1E140E, 0.8 + 0.4 * Noise(x, y, 1)),
            BandGold => Shade(0xD0A030, (y % 4 == 0 ? 1.2 : 0.95) + 0.1 * Noise(x, y, 2)),
            BandCopper => Shade(0xB86A3A, (x % 5 == 0 ? 1.18 : 0.94) + 0.12 * Noise(x, y, 3)),
            Plate => Metal(x, y, 0x6A6E72),
            PlateRust => Noise(x / 2, y / 2, 4) > 0.66 ? Shade(0xC05A1E, 0.85 + 0.3 * Noise(x, y, 5)) : Metal(x, y, 0x9A7458),
            Coil => Shade(y % 4 < 2 ? 0xC87438 : 0x8A4A24, 0.9 + 0.2 * Noise(x, y, 6)),
            CoreGlow => Glow(x, y, 0x60F0E0, 1.0),
            CoreDull => Glow(x, y, 0x2C5A5C, 0.75),
            Brittle => Cracked(x, y),
            Rust => Shade(0x7A3E20, 0.75 + 0.45 * Noise(x, y, 7) + (x % 9 == 4 ? 0.2 : 0)),
            Paper => Shade(0xD9C79A, 0.93 + 0.12 * Noise(x / 2, y / 2, 8)),
            Drawing => Sketch(x, y),
            Cloth => Shade(0xE3D9BF, ((x + y) % 2 == 0 ? 0.95 : 1.02) + (x % 16 == 0 ? -0.14 : 0)),
            Wood => Shade(0x7C5530, 0.85 + 0.3 * Noise(x / 8, y, 9)),
            _ => Shade(0x6A4426, 0.9 + 0.15 * Noise(x, y / 6, 10) + (y % 9 == 0 ? -0.2 : 0)),
        };
        return (c.R, c.G, c.B, 255);
    }

    // ---------------- Flächen ----------------

    private static (byte R, byte G, byte B) Clay(int x, int y, int body, int dark)
    {
        double f = 0.9 + 0.2 * Noise(x / 2, y / 2, 20) + (x % 16 < 4 ? 0.1 : x % 16 > 11 ? -0.12 : 0);
        if (Noise(x, y, 21) > 0.96) return Shade(dark, f);
        return Shade(y % 11 == 6 ? dark : body, f);
    }

    private static (byte R, byte G, byte B) Metal(int x, int y, int rgb)
    {
        int gx = x % 16, gy = y % 16;
        if ((gx is 2 or 13) && (gy is 2 or 13)) return Shade(rgb, 1.45); // Nieten
        double f = 0.92 + 0.14 * Noise(x / 3, y, 22);
        if (gx == 0 || gy == 0) f *= 0.62;
        else if (gx == 1 || gy == 1) f *= 1.16;
        return Shade(rgb, f);
    }

    private static (byte R, byte G, byte B) Glow(int x, int y, int rgb, double strength)
    {
        double r = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5)) / 22.0;
        double ring = System.Math.Abs(r * 22 % 7 - 3) < 1.1 ? 1.2 : 0.85;
        return Shade(rgb, strength * ring * (1.15 - r * 0.5) * (0.95 + 0.1 * Noise(x, y, 23)));
    }

    private static (byte R, byte G, byte B) Cracked(int x, int y)
    {
        double f = 0.85 + 0.2 * Noise(x / 4, y / 4, 30) + 0.08 * Noise(x, y, 31);
        // zwei Risse quer über die Platte
        int a = 9 + (int)(Noise(x / 3, 0, 32) * 7), b = 6 + (int)(Noise(0, y / 3, 33) * 9) + 10;
        if (System.Math.Abs(y - a - x / 4) < 1 || System.Math.Abs(x - b + y / 5) < 1) return Shade(0x231F1C, 1);
        if (x < 1 || y < 1) f *= 0.7;
        return Shade(0x6E6A62, f);
    }

    private static (byte R, byte G, byte B) Sketch(int x, int y)
    {
        var paper = Shade(0xD9C79A, 0.93 + 0.12 * Noise(x / 2, y / 2, 8));
        double cx = x - 15.5, cy = y - 15.5;
        bool arc = System.Math.Abs(System.Math.Sqrt(cx * cx + (cy + 3) * (cy + 3)) - 11) < 0.8 && y < 14;
        bool rib = y is >= 13 and <= 25 && System.Math.Abs(System.Math.Abs(cx) - (25 - y) * 0.8) < 0.7;
        bool spar = y == 13 && System.Math.Abs(cx) <= 11 || x == 16 && y is >= 4 and <= 26;
        return arc || rib || spar ? Shade(0x3A3A5A, 1) : paper;
    }

    // ---------------- Symbole ----------------

    private static (byte, byte, byte, byte) Solid(int rgb, double f)
    {
        var c = Shade(rgb, f);
        return (c.R, c.G, c.B, 255);
    }

    private static (byte, byte, byte, byte) Map(int x, int y)
    {
        if (x < 3 || x > 28 || y < 4 || y > 27) return None;
        if ((x < 5 || x > 26) && (y < 6 || y > 25)) return None; // abgestoßene Ecken
        if (x == 15 || x == 16) return Solid(0xB7A275, 0.9 + 0.2 * Noise(x, y, 40)); // Falz
        bool path = System.Math.Abs(y - (24 - (x - 6) * 0.55 + 3 * System.Math.Sin(x * 0.6))) < 0.9 && x is > 6 and < 23 && x % 3 != 0;
        bool cross = System.Math.Abs(x - 23) == System.Math.Abs(y - 11) && System.Math.Abs(x - 23) <= 3;
        if (cross) return Solid(0xA02818, 1);
        if (path) return Solid(0x5A3A22, 1);
        if (Noise(x / 4, y / 4, 41) > 0.83 && x > 7 && y > 14) return Solid(0x7E8C4A, 1);
        return Solid(0xD9C79A, 0.93 + 0.12 * Noise(x / 2, y / 2, 42));
    }

    private static (byte, byte, byte, byte) Scroll(int x, int y)
    {
        if (x < 4 || x > 27 || y < 5 || y > 26) return None;
        if (x < 7 || x > 24) return Solid(y is 5 or 26 ? 0x8E7A52 : 0xBFAA7C, x is 4 or 7 or 25 or 27 ? 0.8 : 1.05);
        var c = Sketch(x, y);
        return (c.R, c.G, c.B, 255);
    }

    private static (byte, byte, byte, byte) Wing(int x, int y)
    {
        double cx = x - 15.5, top = 4 + cx * cx / 26.0, bottom = 14 + cx * cx / 60.0;
        if (System.Math.Abs(cx) <= 14 && y >= top && y <= bottom)
            return (int)(System.Math.Abs(cx) / 4) % 2 == 0 ? Solid(0xE3D9BF, 0.92 + 0.1 * Noise(x, y, 43)) : Solid(0xB45A38, 0.92 + 0.1 * Noise(x, y, 43));
        if (y > 13 && y <= 27 && System.Math.Abs(System.Math.Abs(cx) - (27 - y) * 0.85) < 0.7) return Solid(0x3A2A1A, 1);
        if (y is >= 26 and <= 28 && System.Math.Abs(cx) <= 4) return Solid(0x7C5530, 1);
        return None;
    }

    private static (byte, byte, byte, byte) Core(int x, int y)
    {
        if (x is < 9 or > 22) return None;
        if (y < 5 || y > 27) return None;
        if (y < 9 || y > 23) return Solid(0xB86A3A, x < 13 ? 1.2 : x > 19 ? 0.75 : 1);
        if (x is 9 or 22) return Solid(0x4A3A30, 1);
        var g = Glow(x, y, 0x60F0E0, 1.0);
        return (g.R, g.G, g.B, 255);
    }

    private static (byte R, byte G, byte B) Shade(int rgb, double f) =>
        ((byte)System.Math.Clamp((rgb >> 16 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb >> 8 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb & 255) * f, 0, 255));

    private static double Noise(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) % 1024 / 1023.0;
        }
    }
}
