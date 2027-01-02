namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Music, 32 × 32. Symbole braucht es keine: Alles steht im Fach als sein Körper.</summary>
public static class MusicTiles
{
    /// <summary>Lack des Klaviers, poliertes Nussholz, Fichtendecke, Elfenbein und Ebenholz der Tasten, Trommelfell, Darm- und Stahlsaite.</summary>
    public const int Lacquer = 0, Walnut = 1, Spruce = 2, Ivory = 3, Ebony = 4, Skin = 5, Gut = 6, Wire = 7;

    /// <summary>Glockenbronze, Notenblatt, Lautsprecherstoff, roter Filz, Schellack, rotes und blaues Leder der Saiten C und F, Zugseil mit Wolle.</summary>
    public const int Bell = 8, Sheet = 9, Cloth = 10, Felt = 11, Shellac = 12, StringRed = 13, StringBlue = 14, Sally = 15;

    /// <summary>Etikett je Platte: neun Stücke, leer (Wachs) und selbst bespielt.</summary>
    public const int Label = 16, Count = Label + MusicIds.Tunes + 2;

    public static int Tile(int k) => ContentPacks.Of(ContentId.Music).FirstTile + k;

    /// <summary>Die Farbe des Etiketts, hell genug für Schrift darauf.</summary>
    public static readonly (int R, int G, int B)[] Labels =
        [(214, 150, 78), (206, 176, 66), (176, 84, 58), (66, 78, 138), (72, 122, 140), (92, 128, 70), (112, 92, 78), (128, 78, 122), (54, 92, 98), (186, 172, 140), (164, 44, 42)];

    /// <summary>Rauschen, das an den Rändern der Kachel anschließt: Gitter von <paramref name="nx"/> × <paramref name="ny"/> Werten, −1 bis 1.</summary>
    private static double Soft(int x, int y, int nx, int ny, int seed)
    {
        static double Hash(int a, int b, int s)
        {
            uint h = (uint)(a * 374761393 + b * 668265263 + s * 1274126177);
            h = (h ^ h >> 13) * 1274126177;
            return ((h ^ h >> 16) & 0xffff) / 32767.5 - 1;
        }
        double u = x * nx / 32.0, v = y * ny / 32.0;
        int i = (int)u, j = (int)v;
        double fx = u - i, fy = v - j;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        double H(int a, int b) => Hash(a % nx, b % ny, seed);
        return (H(i, j) * (1 - fx) + H(i + 1, j) * fx) * (1 - fy) + (H(i, j + 1) * (1 - fx) + H(i + 1, j + 1) * fx) * fy;
    }

    private static (byte, byte, byte, byte) Shade((int R, int G, int B) c, double f)
    {
        static byte B(double v) => (byte)System.Math.Clamp(v, 0, 255);
        return (B(c.R * f), B(c.G * f), B(c.B * f), 255);
    }

    private static (byte, byte, byte, byte) Mix((int R, int G, int B) a, (int R, int G, int B) b, double t, double f = 1) =>
        Shade(((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)), f);

    public static (byte R, byte G, byte B, byte A) Texel(int k, int x, int y)
    {
        double fine = Soft(x, y, 32, 32, k), grain = Soft(x, y, 16, 2, k + 50) * 0.6 + Soft(x, y, 32, 4, k + 90) * 0.4, cloud = Soft(x, y, 3, 3, k + 130);
        switch (k)
        {
            case Lacquer: return Shade((43, 27, 20), 1 + 0.1 * grain + 0.05 * cloud);
            case Walnut:
            {
                double flame = Soft((x + (int)(3 * cloud) + 32) % 32, y, 8, 2, 7);
                return Mix((126, 78, 44), (82, 48, 27), 0.5 + 0.38 * flame + 0.2 * grain);
            }
            case Spruce: return Mix((222, 180, 116), (196, 148, 86), 0.4 + 0.4 * System.Math.Max(0, System.Math.Sin(x * System.Math.PI / 2 + cloud)) + 0.12 * grain);
            case Ivory: return Shade((236, 228, 206), 0.98 + 0.02 * grain);
            case Ebony: return Shade((30, 27, 27), 1 + 0.16 * grain);
            case Skin: return Mix((232, 216, 184), (206, 180, 138), 0.35 + 0.3 * cloud + 0.14 * Soft(x, y, 9, 9, 31) + 0.05 * fine);
            case Gut: return Shade((222, 200, 156), 1 + 0.05 * fine);
            case Wire: return Shade((190, 192, 196), 1 + 0.06 * fine);
            case Bell: return Mix((158, 116, 58), (108, 88, 52), 0.42 + 0.36 * cloud + 0.16 * Soft(x, y, 8, 8, 77) + 0.05 * fine);
            case Sheet:
            {
                var paper = Shade((238, 230, 208), 0.985 + 0.015 * fine);
                int row = y % 11;
                if (row is >= 2 and <= 6 && x is >= 2 and <= 29 && row % 2 == 0) return Shade((150, 142, 126), 1);
                // Notenköpfe mit Hals, in jeder Zeile andere
                int line = y / 11, note = x / 4, rise = (note * 5 + line * 3) % 5;
                if (x is < 3 or > 29 || (note + line) % 5 == 0) return paper;
                if (row == 2 + rise && x % 4 is 1 or 2 && row == 2 + rise) return Shade((40, 36, 34), 1);
                return row < 2 + rise && row > rise - 2 && x % 4 == 2 ? Shade((70, 64, 58), 1) : paper;
            }
            case Cloth: return Shade((150, 122, 82), (x + y & 1) == 0 ? 0.9 + 0.05 * cloud : ((x / 2 + y / 2) & 1) == 0 ? 1.08 : 0.72);
            case Felt: return Shade((132, 30, 32), 1 + 0.1 * fine + 0.06 * cloud);
            case Shellac: return Shade((26, 23, 24), y % 3 == 0 ? 1.45 : 1 + 0.1 * fine);
            case StringRed: return Shade((176, 52, 44), 1 + 0.05 * fine);
            case StringBlue: return Shade((48, 60, 104), 1 + 0.05 * fine);
            case Sally:
            {
                int twist = (x + y * 2) % 24 / 8;
                return Shade(twist switch { 0 => (164, 44, 40), 1 => (226, 214, 188), _ => (52, 76, 128) }, 0.96 + 0.1 * fine);
            }
            default: return Shade(Labels[System.Math.Clamp(k - Label, 0, Labels.Length - 1)], 1 + 0.05 * fine + 0.05 * cloud);
        }
    }
}
