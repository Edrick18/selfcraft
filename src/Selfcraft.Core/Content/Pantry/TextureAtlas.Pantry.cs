using Selfcraft.Core.Gen;
using T = Selfcraft.Core.Content.PantryTiles;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Die Oberflächen des Pakets Pantry (<see cref="T"/>), 32 × 32.</summary>
public static partial class TextureAtlas
{
    private static readonly (int R, int G, int B)[] RoastTones = [(154, 158, 112), (146, 98, 54), (96, 58, 32), (56, 33, 22), (30, 26, 25)];

    internal static Texel PantryTexel(int k, int x, int y)
    {
        int seed = 11300 + k * 23;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8), wide = Value(seed + 2, x + 0.5, y + 0.5, 16);
        switch (k)
        {
            case T.CoffeeLeaf: return Blade(x, y, n, (38, 78, 36), (92, 128, 66), 0.34, soft, 0.10);
            case T.YoungLeaf: return Blade(x, y, n, (92, 136, 52), (150, 176, 92), 0.3, soft, 0.07);
            case T.CocoaLeaf: return Blade(x, y, n, (52, 92, 38), (116, 140, 70), 0.42, soft, 0.10);
            case T.Flush: return Blade(x, y, n, (152, 84, 52), (196, 136, 88), 0.34, soft, 0.07); // junges Kakaolaub kommt kupferrot
            case T.BeetLeaf: return Blade(x, y, n, (58, 108, 40), (172, 190, 132), 0.5, soft, 0.13);
            case T.CherryGreen: return Berry(x, y, n, (108, 140, 62), soft);
            case T.CherryRed: return Berry(x, y, n, (172, 30, 34), soft);
            case T.Blossom: return LsTone(242, 242, 230, 1 + n * 0.03 + soft * 0.04 - (x % 8 == 0 ? 0.07 : 0));
            case T.Bark: // graubraun mit hellen Flechten und feinen Längsrissen
            {
                double crack = System.Math.Abs(Value(seed + 3, x * 1.6, y * 0.35, 8));
                if (wide > 0.34 && soft > 0) return LsTone(150, 148, 130, 1 + n * 0.08);
                return LsTone(104, 84, 66, 1 + n * 0.12 + soft * 0.1 - (crack < 0.07 ? 0.25 : 0));
            }
            case T.CaneStem: // Glieder: heller Wachsring, dunkler Knoten
            {
                int row = y % 11;
                double k2 = 1 + n * 0.05 + soft * 0.07 + (Speck(seed + 4, x, 0, 1) > 0.3 ? 0.05 : 0);
                if (row == 0) return LsTone(96, 84, 44, k2);
                if (row == 1) return LsTone(206, 204, 158, k2);
                double red = System.Math.Clamp((wide + 0.2) * 0.9, 0, 0.55);
                return LsTone(164 + red * 10, 158 - red * 74, 70 - red * 6, k2 - (row > 8 ? 0.06 : 0));
            }
            case T.CaneLeaf: // langes Blatt: helle Mittelrippe, feine Längsadern
                return x is 15 or 16 ? LsTone(194, 200, 144, 1 + n * 0.05) : LsTone(96, 140, 54, 1 + n * 0.06 + (x % 3 == 0 ? -0.1 : 0.03) + wide * 0.12 + (y > 26 ? 0.1 : 0));
            case T.CanePlume: // silbrige Fahne
                return LsTone(206, 190, 176, 1 + n * 0.12 + (x + y * 2) % 7 * 0.012 + soft * 0.06);
            case T.Foliage: return CocoaCrown(x, y, seed, n);
            case T.PodGreen: return PodRidges(x, y, n, soft, (112, 138, 56), (72, 100, 40));
            case T.PodRipe: return PodRidges(x, y, n, soft, (212, 142, 40), (160, 82, 28));
            case T.Pulp: // weißes Fruchtfleisch, darin die Bohnen
            {
                int cx = x / 8, cy = y / 8;
                double dx = (x % 8 - 3.5) / 3.3, dy = (y % 8 - 3.5) / 2.4, d = dx * dx + dy * dy;
                double tone = Hashing.Unit(seed, cx, cy, 2);
                return d < 0.95 ? LsTone(226 + tone * 14, 214 + tone * 14, 196, 1 + n * 0.03 + (0.5 - d) * 0.08) : LsTone(196, 178, 152, 1 + n * 0.05);
            }
            case T.BeetRoot: // helle, erdige Rübe mit Ringfurchen
                return soft > 0.42 ? LsTone(132, 106, 78, 1 + n * 0.1) : LsTone(206, 190, 158, 1 + n * 0.06 + wide * 0.08 - (y % 9 == 0 ? 0.13 : 0));
            case >= T.Beans and < T.Beans + 5: return BeanBed(x, y, seed, RoastTones[k - T.Beans], k - T.Beans == 3 ? 0.35 : 0.18, n);
            case T.WetBeans: return BeanBed(x, y, seed, (192, 172, 124), 0.3, n);
            case T.CocoaRaw: return BeanBed(x, y, seed, (138, 86, 56), 0.12, n);
            case T.CocoaRoast: return BeanBed(x, y, seed, (78, 44, 32), 0.2, n);
            case >= T.Powder and < T.Powder + 3:
            {
                var (r, g, b) = RoastTones[k - T.Powder + 1];
                double grain = Hashing.Unit(seed + 5, x, y, 7);
                return LsTone(r, g, b, 0.94 + n * 0.2 + soft * 0.09 + (grain > 0.9 ? 0.25 : grain < 0.08 ? -0.25 : 0));
            }
            case T.Coffee: // dunkel, am Rand ein Hauch Crema
            {
                double foam = System.Math.Max(0, wide) + System.Math.Max(0, soft) * 0.5;
                return LsTone(58 + foam * 58, 34 + foam * 38, 20 + foam * 18, 1 + n * 0.04);
            }
            case T.MildCoffee: return LsTone(112 + soft * 22, 62 + soft * 16, 28 + soft * 10, 1 + n * 0.04 + wide * 0.08); // rotbraun, fast wie Tee
            case T.StrongCoffee: return LsTone(30, 18, 13, 1 + n * 0.05 + soft * 0.14);
            case T.Crema: // haselnussbrauner Schaum, dunkel getigert
                return System.Math.Abs(wide + soft * 0.3) < 0.07 ? LsTone(118, 68, 32, 1 + n * 0.06) : LsTone(186, 122, 62, 1 + n * 0.07 + soft * 0.1);
            case T.MilkCoffee: return LsTone(176 + soft * 20, 128 + soft * 18, 86 + soft * 14, 1 + n * 0.03);
            case T.Dark: return LsTone(62, 36, 26, 1 + n * 0.035 + soft * 0.08 + wide * 0.06);
            case T.MilkChoc: return LsTone(124, 78, 48, 1 + n * 0.03 + soft * 0.06 + wide * 0.05);
            case T.Drink: return LsTone(112 + soft * 20, 70 + soft * 16, 48 + soft * 14, 1 + n * 0.03);
            case T.Sugar: // Kristalle: fast weiß, einzelne blitzen, graue Schatten dazwischen
            {
                double c = Hashing.Unit(seed + 6, x, y, 3);
                return c > 0.94 ? Rgb(255, 255, 255) : LsTone(232, 228, 216, 0.97 + n * 0.1 + soft * 0.04 - (c < 0.1 ? 0.1 : 0));
            }
            case T.Loaf: return LsTone(228, 212, 176, 1 + n * 0.06 + soft * 0.05 + (y - 16) * -0.004); // oben heller, wo die Melasse schon fort ist
            case T.Massecuite: return Hashing.Unit(seed + 7, x, y, 3) > 0.8 ? LsTone(224, 178, 106, 1) : LsTone(172, 108, 44, 1 + n * 0.12 + soft * 0.09);
            case T.Charred: return LsTone(40, 32, 28, 1 + n * 0.25 + (soft > 0.3 ? 0.5 : 0));
            case T.Sap: return LsTone(150, 150, 84, 1 + n * 0.02 + soft * 0.08 + wide * 0.06);
            case T.Syrup: return LsTone(202, 138, 46, 1 + n * 0.02 + soft * 0.09 + wide * 0.08);
            case T.Molasses: return LsTone(54, 29, 18, 1 + n * 0.03 + soft * 0.16 + wide * 0.12);
            case T.Vinegar: return LsTone(206, 168, 92, 1 + n * 0.02 + soft * 0.06 + wide * 0.05);
            case T.Copper: // getrieben: Hammerschläge, oben Glanz, kaum Anlauf
            {
                int cx = (x + y / 8 % 2 * 4) % 8, cy = y % 8;
                double dent = ((cx - 3.5) * (cx - 3.5) + (cy - 3.5) * (cy - 3.5)) / 24;
                return LsTone(196, 112, 72, 1 + n * 0.03 + (0.5 - dent) * 0.11 + (cy < 3 && cx < 4 ? 0.05 : 0) + wide * 0.1);
            }
            case T.Tin: return LsTone(188, 186, 180, 1 + n * 0.05 + soft * 0.08 + wide * 0.06);
            case T.Steel: return LsTone(178, 182, 188, 1 + Speck(seed + 8, 0, y, 1) * 0.07 + n * 0.025 + wide * 0.05); // gebürstet
            case T.Shell: return LsTone(52, 54, 58, 1 + n * 0.05 + soft * 0.05);
            case T.Filter: return LsTone(222, 206, 172, 1 + n * 0.05 + ((x + y) % 4 == 0 ? -0.05 : 0) + soft * 0.03);
            case T.Glaze: // Steinzeug: graubraune Salzglasur
                return LsTone(138, 116, 88, 1 + n * 0.07 + soft * 0.1 + (Hashing.Unit(seed + 9, x, y, 1) > 0.93 ? -0.2 : 0) + (y < 7 ? 0.12 : 0));
            case T.Mother: return LsTone(222, 200, 158, 1 + soft * 0.12 + n * 0.03 + (System.Math.Abs(wide) < 0.05 ? -0.12 : 0));
            case T.Amber: return LsTone(204, 122, 38, 1 + soft * 0.14 + n * 0.02 + (x + y < 14 ? 0.18 : 0));
            case T.HerbSweet: return LsTone(112, 138, 62, 1 + soft * 0.14 + n * 0.02 + (x + y < 14 ? 0.2 : 0));
            case T.RedSweet: return LsTone(160, 54, 56, 1 + soft * 0.14 + n * 0.02 + (x + y < 14 ? 0.25 : 0));
            case T.Wine: return LsTone(96, 26, 44, 1 + soft * 0.1 + n * 0.02 + wide * 0.08);
            case T.Compote: // goldener Sud, darin weiche Obststücke
            {
                int cx = x / 11, cy = y / 11;
                double dx = (x % 11 - 5 + (Hashing.Unit(seed, cx, cy, 1) - 0.5) * 3) / 4.4, dy = (y % 11 - 5 + (Hashing.Unit(seed, cx, cy, 2) - 0.5) * 3) / 3.8, d = dx * dx + dy * dy;
                double kind = Hashing.Unit(seed, cx, cy, 3);
                if (d > 1) return LsTone(206, 130, 58, 1 + n * 0.03 + soft * 0.09 - (d < 1.35 ? 0.1 : 0));
                var (r, g, b) = kind > 0.6 ? (172, 46, 52) : kind > 0.3 ? (232, 190, 104) : (196, 92, 56);
                return LsTone(r, g, b, 1 + n * 0.05 + (dx + dy < -0.5 ? 0.16 : 0) - d * 0.1);
            }
            case T.Wilted: return Blade(x, y, n, (104, 78, 42), (150, 120, 74), 0.4, soft, 0.16);
            default: // Zuckerkruste auf kandiertem Obst
                return Hashing.Unit(seed + 7, x, y, 3) > 0.55 ? LsTone(236, 222, 206, 1 + n * 0.05) : LsTone(206, 92, 64, 1 + soft * 0.16 + n * 0.04);
        }
    }

    /// <summary>Ein Blatt über die ganze Kachel: Mittelrippe längs, schräge Seitenadern, zum Rand dunkler.</summary>
    private static Texel Blade(int x, int y, double n, (int R, int G, int B) leaf, (int R, int G, int B) vein, double ribs, double soft, double rough)
    {
        double off = System.Math.Abs(x - 15.5);
        if (off < 1) return LsTone(vein.R, vein.G, vein.B, 1 + n * 0.05);
        double slant = (y + off * 0.75) % 7;
        double k = 1 + n * rough + soft * 0.1 - off * 0.008 + (x < 16 ? 0.05 : -0.03);
        if (slant < 1) return LsTone(leaf.R + (vein.R - leaf.R) * ribs, leaf.G + (vein.G - leaf.G) * ribs, leaf.B + (vein.B - leaf.B) * ribs, k);
        return LsTone(leaf.R, leaf.G, leaf.B, k - (slant > 6 ? 0.07 : 0));
    }

    /// <summary>Glatte Kirsche: Glanz oben links, unten satter.</summary>
    private static Texel Berry(int x, int y, double n, (int R, int G, int B) c, double soft)
    {
        double hx = (x % 16 - 5) / 4.0, hy = (y % 16 - 4) / 3.0, shine = System.Math.Max(0, 1 - hx * hx - hy * hy);
        return LsTone(c.R + shine * 60, c.G + shine * 60, c.B + shine * 56, 1 + n * 0.05 + soft * 0.08 - (y % 16) * 0.012);
    }

    /// <summary>Bohnen dicht an dicht: versetzte Ovale mit Furche, dazwischen Schatten.</summary>
    private static Texel BeanBed(int x, int y, int seed, (int R, int G, int B) c, double gloss, double n)
    {
        int row = y / 5, sx = (x + row % 2 * 4) % 32, cx = sx / 8;
        double tone = Hashing.Unit(seed, cx, row, 2) - 0.5, tilt = (Hashing.Unit(seed, cx, row, 5) - 0.5) * 0.9;
        double dx = (sx % 8 - 3.5) / 3.9, dy = (y % 5 - 2 + dx * tilt * 1.4) / 2.5, d = dx * dx + dy * dy;
        if (d > 1) return LsTone(c.R, c.G, c.B, 0.46 + n * 0.08);
        double k = 1 + tone * 0.22 + n * 0.06 + (0.4 - d) * 0.2;
        if (System.Math.Abs(dy) < 0.22 && System.Math.Abs(dx) < 0.8 && Hashing.Unit(seed, cx, row, 9) > 0.35) return LsTone(c.R, c.G, c.B, k * 0.66); // Furche
        if (dy < -0.25 && dx < 0.1 && d < 0.6) k += gloss;
        return LsTone(c.R, c.G, c.B, k);
    }

    /// <summary>Kakaofrucht: Längsrippen, dazwischen Furchen, warzig.</summary>
    private static Texel PodRidges(int x, int y, double n, double soft, (int R, int G, int B) high, (int R, int G, int B) low)
    {
        double wave = 0.5 + 0.5 * System.Math.Cos((x + 0.5) / 32 * System.Math.PI * 2 * 5), k = 1 + n * 0.1 + soft * 0.08;
        if (Hashing.Unit(61, x / 2, y / 2, 4) > 0.9) k -= 0.14;
        return LsTone(low.R + (high.R - low.R) * wave, low.G + (high.G - low.G) * wave, low.B + (high.B - low.B) * wave, k);
    }

    /// <summary>Krone: große hängende Blätter mit Lücken, einzelne junge kupferrot.</summary>
    private static Texel CocoaCrown(int x, int y, int seed, double n)
    {
        for (int layer = 3; layer >= 0; layer--)
        for (int i = 0; i < 7; i++)
        {
            double cx = Hashing.Unit(seed, i, layer, 1) * 32, top = Hashing.Unit(seed, i, layer, 2) * 32, lean = (Hashing.Unit(seed, i, layer, 3) - 0.5) * 0.7, size = 10 + Hashing.Unit(seed, i, layer, 4) * 6;
            double dy = ((y - top) % 32 + 32) % 32;
            if (dy >= size) continue;
            double t = dy / size, w = System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.8)) * 2.9 + 0.35, dx = x - cx - lean * dy;
            dx -= System.Math.Round(dx / 32) * 32;
            if (System.Math.Abs(dx) > w) continue;
            bool young = Hashing.Unit(seed, i, layer, 5) > 0.88;
            double k = 0.68 + layer * 0.12 + n * 0.08 + (dx < 0 ? 0.07 : -0.05);
            if (System.Math.Abs(dx) < 0.6) return young ? LsTone(206, 150, 98, k) : LsTone(122, 146, 74, k);
            return young ? LsTone(164, 92, 56, k) : LsTone(62, 104, 42, k);
        }
        return Hashing.Unit(seed, x / 2, y / 2, 8) > 0.42 ? LsTone(34, 58, 26, 0.9 + n * 0.1) : default; // hinten dunkles Laub, sonst Luft
    }
}
