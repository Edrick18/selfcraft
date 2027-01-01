using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.LeisureTiles;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Die Oberflächen des Pakets Leisure (<see cref="LeisureTiles"/>), 32 × 32.</summary>
public static partial class TextureAtlas
{
    private static Texel? LeisureTexel(int tile, int x, int y)
    {
        if (!T.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileLeisure0, seed = 9900 + k * 19;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8), wide = Value(seed + 2, x + 0.5, y + 0.5, 16);
        if (k is >= T.Wrap and < T.Cord) return Wrapping(k - T.Wrap, x, y, n, soft);
        switch (k)
        {
            case T.Mosaic: // kleine Glassteine, blau bis türkis, einzelne hell, dazwischen Mörtelfugen
            {
                int cx = x / 4, cy = y / 4;
                if (x % 4 == 3 || y % 4 == 3) return LsTone(92, 116, 118, 1 + n * 0.08);
                double pick = Selfcraft.Core.Gen.Hashing.Unit(seed, cx, cy, 3);
                var (r, g, b) = pick < 0.14 ? (196, 214, 206) : pick < 0.45 ? (52, 128, 148) : pick < 0.8 ? (38, 102, 138) : (72, 156, 156);
                return LsTone(r, g, b, 1 + n * 0.07 + (y % 4 == 0 ? 0.1 : 0) + (x % 4 == 0 ? 0.05 : 0));
            }
            case T.Copper: // getriebenes Kupfer, in den Tiefen und Läufern grün
            {
                double green = System.Math.Clamp(wide * 0.9 + soft * 0.5 - 0.1 + (Speck(seed + 3, x, 0, 1) > 0.45 ? 0.3 : 0), 0, 1);
                return LsTone(178 + (84 - 178) * green, 104 + (150 - 104) * green, 72 + (126 - 72) * green, 1 + n * 0.06 + soft * 0.09);
            }
            case T.Bronze: // warm, dunkel, auf den Kanten blank gegriffen
                return LsTone(132 + wide * 16, 96 + wide * 12, 52 + wide * 6, 1 + n * 0.06 + soft * 0.13);
            case T.Iron: // Grauguss: körnig, fast schwarz, mit einem Hauch Rost
                return LsTone(74 + System.Math.Max(0, wide) * 22, 74 + System.Math.Max(0, wide) * 6, 78 - System.Math.Max(0, wide) * 6, 1 + n * 0.13 + soft * 0.07);
            case T.Ice: // klar mit milchigen Schlieren und feinen Sprüngen
            {
                double streak = Value(seed + 4, x + y * 0.5, y * 0.35, 8), crack = System.Math.Abs(Value(seed + 5, x + 0.5, y + 0.5, 16) + n * 0.05);
                if (crack < 0.018) return LsTone(198, 226, 241, 1);
                return LsTone(158 + streak * 34, 200 + streak * 24, 226 + streak * 14, 1 + n * 0.025);
            }
            case T.Snow: // gerollter Schnee: gepresste Lagen, kleine Dellen mit blauem Schatten
            {
                double lay = System.Math.Sin((y + wide * 5) * 0.78) * 0.018, dent = soft > 0.5 ? -0.05 : 0;
                return LsTone(232, 239, 248, 1 + n * 0.022 + lay + dent + wide * 0.025);
            }
            case T.Cord: // gedrehte Schnur, schwarz von Pulver
            {
                bool twist = (x + y) % 6 < 2;
                return twist ? LsTone(58, 52, 46, 1 + n * 0.12) : LsTone(150, 128, 92, 1 + n * 0.1 - ((x + y) % 6 == 5 ? 0.2 : 0));
            }
            case T.Paper: // handgeschöpft: Fasern, ungleich dick
                return n > 0.47 ? LsTone(206, 190, 152, 1) : LsTone(232, 222, 192, 1 + n * 0.03 + soft * 0.05);
            case T.Frog: // grün, dunkle Flecken, der helle Streif
                return soft > 0.3 ? LsTone(56, 84, 36, 1 + n * 0.1) : x is 15 or 16 ? LsTone(176, 190, 92, 1 + n * 0.06) : LsTone(98, 138, 54, 1 + n * 0.1 + wide * 0.1);
            case T.Crayfish: // brauner Panzer in Ringen
                return y % 8 == 0 ? LsTone(58, 38, 26, 1) : LsTone(126, 78, 48, 1 + n * 0.12 + (4 - y % 8) * 0.03);
            case T.Crab: // olivgrün, gekörnt, der Rand heller
                return n > 0.4 ? LsTone(178, 158, 96, 1) : LsTone(108, 110, 62, 1 + n * 0.16 + soft * 0.14);
            case T.Dial: // heller, geschliffener Stein: dort läuft der Schatten
                return LsTone(214, 206, 186, 1 + n * 0.03 + wide * 0.04);
            case T.Shell: // Perlmutt: Schmelz, der ins Rosa und Grüne spielt
            {
                double turn = System.Math.Sin(y * 0.55 + wide * 4);
                return LsTone(224 + turn * 14, 214 - turn * 10, 214 + soft * 20, 1 + n * 0.03 - (y % 7 == 0 ? 0.08 : 0));
            }
        }
        return LsTone(200, 200, 200, 1);
    }

    /// <summary>Für das 16er-Raster.</summary>
    private static Texel? LeisureCoarse(int tile, int x, int y) => LeisureTexel(tile, x * 2 + 1, y * 2 + 1);

    private static Texel LsTone(double r, double g, double b, double k) => Rgb(r * k, g * k, b * k);

    /// <summary>Hülsenpapier: gedruckte Bänder in der Farbe des Sternsatzes, ein heller Streif mit kleinen Sternen, der Stoß der Papierbahn.</summary>
    private static Texel Wrapping(int color, int x, int y, double n, double soft)
    {
        var (r, g, b) = Fireworks.Paint[color];
        double k = 1 + n * 0.05 + soft * 0.06;
        int row = y % 16;
        if (x == 31) k *= 0.82; // hier ist die Bahn geklebt
        if (row is 0 or 9) return LsTone(r * 0.5, g * 0.5, b * 0.5, k);
        if (row is > 0 and < 9) // helles Band mit Stern
        {
            int sx = System.Math.Abs(x % 10 - 4), sy = System.Math.Abs(row - 5);
            return sx + sy <= 1 || sx == 0 && sy <= 2 || sy == 0 && sx <= 2 ? LsTone(r, g, b, k) : LsTone(228, 214, 178, k);
        }
        return LsTone(r, g, b, k * ((x + y) % 8 < 2 ? 0.86 : 1)); // schräge Schraffur
    }
}
