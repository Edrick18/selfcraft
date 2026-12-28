namespace Selfcraft.Core.Content.Forage;

/// <summary>
/// Die Kacheln des Pakets (32 × 32, selbst gemalt): Symbole der neuen Dinge, die Häute der Larven und Termiten, die Schösslinge, der Käse mit und ohne Wachs und
/// Schimmel, das Bambusgeflecht, der morsche Stamm und der Termitenhügel.
/// </summary>
public static class ForageArt
{
    public const int GrubsIcon = 0, TermitesIcon = 1, ShootFoodIcon = 2, WaxedRawIcon = 3, WaxedIcon = 4, BlueIcon = 5, ConehatIcon = 6, LargeConehatIcon = 7,
        ShootIcon = 8, GrubSkin = 9, GrubHead = 10, TermiteSkin = 11, TermiteHead = 12, ShootGreenSkin = 13, ShootBrownSkin = 14, ShootCut = 15,
        WaxRind = 16, RawRind = 17, CheesePaste = 18, BlueRind = 19, BluePaste = 20, Straw = 21, StrawBand = 22, RottenBark = 23, RottenEnd = 24,
        Moss = 25, MoundRed = 26, MoundSand = 27, MoundHole = 28,
        StinkDoughIcon = 29, StinkMeatIcon = 30, StinkPoultryIcon = 31, StinkBushmeatIcon = 32, StinkFishIcon = 33,
        StinkDoughSkin = 34, StinkMeatSkin = 35, StinkPoultrySkin = 36, StinkBushmeatSkin = 37, StinkFishSkin = 38, StinkSpeck = 39;

    public const int Count = 40;

    /// <summary>Die Farben der Stinkköder in der Reihenfolge Teig, Fleisch, Geflügel, Raubtierfleisch, Fisch.</summary>
    private static readonly int[] StinkColors = [0xC9AE72, 0x9C4638, 0xD09A84, 0x6E302A, 0xA98E8A];

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => index switch
    {
        GrubsIcon => Grubs(x, y),
        TermitesIcon => Termites(x, y),
        ShootFoodIcon => Shoots(x, y),
        WaxedRawIcon => Wheel(x, y, 0xD7C67B, 0xEADB96, cut: false, spots: 0),
        WaxedIcon => Wheel(x, y, 0x9E2E24, 0xB6402F, cut: true, spots: 0),
        BlueIcon => Wheel(x, y, 0xC9C6B2, 0xE6E2CC, cut: true, spots: 1),
        ConehatIcon => Hat(x, y, 11),
        LargeConehatIcon => Hat(x, y, 15),
        ShootIcon => Shoot(x, y),
        >= StinkDoughIcon and <= StinkFishIcon => Lumps(x, y, StinkColors[index - StinkDoughIcon]),
        _ => Full(index, x, y),
    };

    private static (byte, byte, byte, byte) None => (0, 0, 0, 0);

    private static (byte, byte, byte, byte) Full(int index, int x, int y)
    {
        var c = index switch
        {
            GrubSkin => Shade(y % 6 is 0 ? 0xC9B48C : 0xE9DDBB, 0.92 + 0.14 * Noise(x, y, 1)),
            GrubHead => Shade(0x8A5A32, 0.9 + 0.2 * Noise(x, y, 2)),
            TermiteSkin => Shade(y % 8 is 0 ? 0xB99E72 : 0xDCC9A0, 0.92 + 0.16 * Noise(x, y, 3)),
            TermiteHead => Shade(0xA35A26, 0.88 + 0.22 * Noise(x, y, 4)),
            ShootGreenSkin => Sheath(x, y, 0x72963C, 0x4F6E2A),
            ShootBrownSkin => Sheath(x, y, 0xA07A42, 0x6E4F2A),
            ShootCut => Shade(0xE7E2B0, (x + y * 3) % 9 == 0 ? 0.85 : 0.96 + 0.08 * Noise(x, y, 5)),
            WaxRind => Shade(0xA8382B, (y % 16 < 2 ? 1.18 : 0.93) + 0.1 * Noise(x / 2, y / 2, 6)),
            RawRind => Shade(0xE3D28C, (x % 11 == 3 || y % 13 == 5 ? 0.9 : 1) + 0.12 * (Noise(x, y, 7) - 0.5)),
            CheesePaste => Shade(0xEFD874, Noise(x / 3, y / 3, 8) > 0.82 ? 0.85 : 0.97 + 0.07 * Noise(x, y, 9)),
            BlueRind => Noise(x / 3, y / 3, 10) > 0.7 ? Shade(0x7B8E7B, 0.9 + 0.2 * Noise(x, y, 11)) : Shade(0xD9D5C0, 0.92 + 0.12 * Noise(x, y, 12)),
            BluePaste => Veins(x, y),
            Straw => Weave(x, y, 0xC8B86A),
            StrawBand => Weave(x, y, 0x6E6A36),
            RottenBark => Bark(x, y),
            RottenEnd => Ring(x, y),
            Moss => Shade(0x5A7A2E, 0.8 + 0.4 * Noise(x, y, 13)),
            MoundRed => Earth(x, y, 0x9A5A34),
            MoundSand => Earth(x, y, 0xC09A62),
            >= StinkDoughSkin and <= StinkFishSkin => Shade(StinkColors[index - StinkDoughSkin], 0.82 + 0.18 * Noise(x / 3, y / 3, 40) + 0.16 * Noise(x, y, 41)),
            StinkSpeck => Shade(0x7C8A3A, 0.85 + 0.3 * Noise(x, y, 42)),
            _ => Shade(0x2B1C12, 0.85 + 0.3 * Noise(x, y, 14)),
        };
        return (c.R, c.G, c.B, 255);
    }

    // ---------------- Symbole ----------------

    private static bool Oval(int x, int y, double cx, double cy, double rx, double ry) =>
        (x + 0.5 - cx) * (x + 0.5 - cx) / (rx * rx) + (y + 0.5 - cy) * (y + 0.5 - cy) / (ry * ry) <= 1;

    private static (byte, byte, byte, byte) Solid(int rgb, double f)
    {
        var c = Shade(rgb, f);
        return (c.R, c.G, c.B, 255);
    }

    private static (byte, byte, byte, byte) Grubs(int x, int y)
    {
        (double X, double Y, double Bend)[] at = [(10, 11, 1), (20, 18, -1), (9, 23, -1)];
        foreach (var (cx, cy, bend) in at)
        {
            for (int k = 0; k < 6; k++)
            {
                double px = cx + k * 1.7, py = cy + bend * System.Math.Sin(k * 0.55) * 3;
                double r = k is 0 or 5 ? 2.1 : 2.8;
                if (Oval(x, y, px, py, r, r)) return k == 5 ? Solid(0x8A5A32, 1) : Solid(k % 2 == 0 ? 0xEADFC0 : 0xD9C89E, Oval(x, y, px, py - 1, r - 1, r - 1) ? 1.06 : 0.92);
            }
        }
        return None;
    }

    private static (byte, byte, byte, byte) Termites(int x, int y)
    {
        (double X, double Y)[] at = [(9, 9), (21, 15), (10, 23), (23, 25)];
        foreach (var (cx, cy) in at)
        {
            if (Oval(x, y, cx + 3.2, cy, 2.2, 2.0)) return Solid(0xA35A26, 1);
            if (Oval(x, y, cx, cy, 2.6, 2.2)) return Solid(0xDCC9A0, Oval(x, y, cx, cy - 0.6, 1.5, 1.2) ? 1.08 : 0.94);
            if (Oval(x, y, cx - 3.4, cy, 2.9, 2.5)) return Solid(0xD2BC8E, Oval(x, y, cx - 3.4, cy - 0.8, 1.8, 1.4) ? 1.08 : 0.92);
            // Beine
            int dx = (int)(x - cx), dy = (int)(y - cy);
            if (System.Math.Abs(dy) is 3 or 4 && dx is -4 or -1 or 2 && x >= cx - 5) return Solid(0x6A4A2E, 1);
        }
        return None;
    }

    /// <summary>Drei klebrige Klumpen mit Fenchelstückchen.</summary>
    private static (byte, byte, byte, byte) Lumps(int x, int y, int color)
    {
        foreach (var (cx, cy, r) in new[] { (20.5, 21.0, 8.0), (10.5, 20.0, 7.0), (16.0, 11.5, 7.0) })
        {
            if (!Oval(x, y, cx, cy, r, r * 0.85)) continue;
            if (Noise(x / 2, y / 2, 43) > 0.86) return Solid(0x7C8A3A, 0.9 + 0.2 * Noise(x, y, 44));
            double light = Oval(x, y, cx - 1.5, cy - 2, r * 0.5, r * 0.4) ? 1.15 : Oval(x, y, cx, cy - 0.5, r - 1.3, r * 0.85 - 1.3) ? 0.98 : 0.76;
            return Solid(color, light * (0.93 + 0.12 * Noise(x, y, 45)));
        }
        return None;
    }

    private static (byte, byte, byte, byte) Shoots(int x, int y)
    {
        foreach (var (cx, top, bottom, width) in new[] { (11.0, 5, 28, 6.0), (21.0, 11, 29, 5.0) })
        {
            if (y < top || y > bottom) continue;
            double half = width * (y - top + 1) / (bottom - top + 1.0);
            if (System.Math.Abs(x + 0.5 - cx) > half) continue;
            bool edge = System.Math.Abs(x + 0.5 - cx) > half - 1.2, band = (y - top) % 6 == 5;
            return Solid(band ? 0x9A9A52 : edge ? 0xB8AA68 : 0xE7E2B0, 0.95 + 0.1 * Noise(x, y, 30));
        }
        return None;
    }

    private static (byte, byte, byte, byte) Shoot(int x, int y)
    {
        if (y < 3 || y > 30) return None;
        double half = 7.0 * (y - 2) / 28.0;
        double cx = 16;
        if (System.Math.Abs(x + 0.5 - cx) > half) return None;
        bool band = (y + (x > 15 ? 3 : 0)) % 7 == 0;
        return Solid(band ? 0x4F6E2A : 0x72963C, x + 0.5 < cx ? 1.1 : 0.88);
    }

    private static (byte, byte, byte, byte) Wheel(int x, int y, int rind, int light, bool cut, int spots)
    {
        bool top = Oval(x, y, 16, 13, 13, 7.5);
        bool side = !top && (Oval(x, y, 16, 22, 13, 7.5) || y is >= 13 and <= 22 && System.Math.Abs(x + 0.5 - 16) <= 13);
        if (!top && !side) return None;
        if (cut && x >= 16 && y >= 12)
        {
            bool vein = spots == 1 && Noise(x / 2, y / 2, 31) > 0.7;
            return Solid(vein ? 0x4A6A8A : 0xEFD874, 0.95 + 0.08 * Noise(x, y, 32));
        }
        if (top) return Solid(spots == 1 && Noise(x / 3, y / 3, 33) > 0.72 ? 0x7B8E7B : light, 0.95 + 0.1 * Noise(x, y, 34));
        return Solid(spots == 1 && Noise(x / 3, y / 3, 35) > 0.75 ? 0x6E8270 : rind, 0.85 + 0.12 * Noise(x, y, 36));
    }

    private static (byte, byte, byte, byte) Hat(int x, int y, double half)
    {
        const double apex = 7, rim = 24;
        if (Oval(x, y, 16, rim, half, 3.5) && y >= rim - 1) return Solid(0x6E6A36, 0.95 + 0.1 * Noise(x, y, 37));
        if (y < apex || y > rim) return None;
        double w = half * (y - apex) / (rim - apex) + 0.8;
        if (System.Math.Abs(x + 0.5 - 16) > w) return None;
        var c = Weave(x, y, 0xC8B86A);
        double f = x + 0.5 < 16 ? 1.08 : 0.86;
        return ((byte)System.Math.Clamp(c.R * f, 0, 255), (byte)System.Math.Clamp(c.G * f, 0, 255), (byte)System.Math.Clamp(c.B * f, 0, 255), (byte)255);
    }

    // ---------------- Flächen ----------------

    private static (byte R, byte G, byte B) Sheath(int x, int y, int skin, int dark)
    {
        int step = (y + (x / 8 % 2) * 5) % 10;
        return Shade(step == 0 ? dark : skin, 0.9 + 0.2 * Noise(x, y / 4, 40) + (x % 8 == 3 ? -0.08 : 0));
    }

    private static (byte R, byte G, byte B) Weave(int x, int y, int rgb)
    {
        bool flat = (x / 4 + y / 4) % 2 == 0;
        int across = flat ? y % 4 : x % 4;
        double round = across == 0 ? 0.75 : across == 3 ? 0.88 : 1.05;
        return Shade(rgb, round * (0.92 + 0.14 * Noise(x, y, 41)));
    }

    private static (byte R, byte G, byte B) Veins(int x, int y)
    {
        double a = Noise(x / 4, y / 4, 42), b = Noise((x + 2) / 3, (y + 1) / 3, 43);
        if (a > 0.62 && b > 0.45) return Shade(0x4A6A8A, 0.85 + 0.3 * Noise(x, y, 44));
        return Shade(0xEDE0A4, 0.94 + 0.1 * Noise(x, y, 45));
    }

    private static (byte R, byte G, byte B) Bark(int x, int y)
    {
        double grain = 0.75 + 0.35 * Noise(x / 2, y / 9, 46);
        if (Noise(x / 3, y / 3, 47) > 0.86) return Shade(0x2E2218, 0.9 + 0.2 * Noise(x, y, 48));
        if (Noise(x / 5, y / 5, 49) > 0.8) return Shade(0x8C7048, grain);
        return Shade(0x5B4430, grain + (y % 11 == 0 ? -0.15 : 0));
    }

    private static (byte R, byte G, byte B) Ring(int x, int y)
    {
        double r = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
        if (r > 14.5) return Shade(0x4A3626, 0.9 + 0.2 * Noise(x, y, 50));
        if (r < 4 && Noise(x / 2, y / 2, 51) > 0.35) return Shade(0x33251A, 0.9 + 0.3 * Noise(x, y, 52));
        return Shade(0xA5825A, (int)(r + Noise(x / 3, y / 3, 53) * 1.5) % 4 == 0 ? 0.68 : 0.92 + 0.14 * Noise(x, y, 54));
    }

    private static (byte R, byte G, byte B) Earth(int x, int y, int rgb)
    {
        double grain = 0.85 + 0.3 * Noise(x, y, 55), lumps = 0.9 + 0.22 * Noise(x / 3, y / 3, 56);
        double pore = Noise(x / 2, y / 2, 57) > 0.93 ? 0.6 : 1;
        return Shade(rgb, grain * lumps * pore);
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
