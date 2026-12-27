namespace Selfcraft.Core.Content.Chemistry;

/// <summary>Die Kacheln des Pakets (32 × 32, eigene Entwürfe): Häute, Leder, Pulver, Brocken, die beiden Gesteine und die Spiegel der vier Flüssigkeiten.</summary>
public static class ChemistryTiles
{
    public const int SturdyLeather = 0, ChromeHide = 1, SaltedFur = 2, SaltedFlesh = 3, OiledFur = 4, OiledFlesh = 5, PeltFur = 6, PeltFlesh = 7,
        SulfurPowder = 8, CrushedChromite = 9, BoraxLump = 10, BoraxPowder = 11, AlumLump = 12, CrushedAlum = 13, BoraxOre = 14, AlumOre = 15,
        Surface0 = 16, Count = 20;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        double n = Noise(x, y, index), soft = Noise(x / 4, y / 4, index + 31), big = Noise(x / 8, y / 8, index + 57);
        int c;
        double f;
        switch (index)
        {
            case SturdyLeather: // dunkles, genarbtes Leder mit zwei Nähten
                c = y is 5 or 26 && x % 4 < 2 ? 0xC9A877 : 0x5C3222;
                f = y is 5 or 26 && x % 4 < 2 ? 1 : 0.82 + 0.22 * soft + 0.12 * n;
                break;
            case ChromeHide: // nach dem Chrombad blaugrau
                c = 0x6F8791;
                f = 0.86 + 0.18 * soft + 0.08 * n;
                break;
            case SaltedFur:
            case SaltedFlesh: // Fell oder Fleischseite, mit Salzkörnern
                c = Noise(x, y, 77) > 0.83 ? 0xF1EEE6 : index == SaltedFur ? 0x7A5634 : 0xC79A8C;
                f = 0.84 + 0.14 * Noise(x / 2, y, index) + 0.14 * n;
                break;
            case OiledFur: // speckig glänzend
                c = (x + y * 2) % 23 < 2 ? 0xB98C55 : 0x61401F;
                f = 0.85 + 0.2 * Noise(x / 2, y / 3, index) + 0.1 * n;
                break;
            case OiledFlesh:
                c = 0xC9A066;
                f = 0.86 + 0.16 * soft + 0.08 * n;
                break;
            case PeltFur: // dichtes Fell mit hellen Spitzen
                c = Noise(x, y / 3, 91) > 0.72 ? 0xC79A61 : big > 0.5 ? 0x6B4526 : 0x7E5530;
                f = 0.82 + 0.3 * Noise(x, y / 4, index) + 0.06 * n;
                break;
            case PeltFlesh: // weich und hell
                c = 0xD9BE92;
                f = 0.9 + 0.1 * soft + 0.08 * n;
                break;
            case SulfurPowder:
                c = 0xE7D33A;
                f = 0.78 + 0.34 * n + 0.08 * soft;
                break;
            case CrushedChromite: // dunkle Körner mit grünem Schimmer
                c = Noise(x / 2, y / 2, 13) > 0.72 ? 0x4E7A55 : 0x2F2E33;
                f = 0.78 + 0.45 * n;
                break;
            case BoraxLump:
                c = soft > 0.62 ? 0xF4F2EA : 0xCFCBBE;
                f = 0.9 + 0.14 * n;
                break;
            case BoraxPowder:
                c = 0xEFEDE6;
                f = 0.9 + 0.12 * n;
                break;
            case AlumLump: // glasig, leicht rosa
                c = soft > 0.6 ? 0xF0E4E2 : (x + y) % 11 < 2 ? 0xF7F4F2 : 0xCDB9B8;
                f = 0.9 + 0.14 * n;
                break;
            case CrushedAlum:
                c = n > 0.6 ? 0xF5EDEC : 0xCFC0C0;
                f = 0.9 + 0.14 * soft;
                break;
            case BoraxOre: // grauer Fels mit weißen Adern und Knollen
            case AlumOre:
            {
                bool crystal = index == BoraxOre
                    ? Noise(x / 3, y / 3, 3) > 0.66 || System.Math.Abs((x + y / 2) % 19 - 9) < 1 && Noise(x, y, 5) > 0.35
                    : Noise(x / 2, y / 3, 8) > 0.74;
                c = !crystal ? 0x807C75 : index == BoraxOre ? 0xEAE7DC : 0xD9C3C4;
                f = crystal ? 0.88 + 0.2 * n : 0.82 + 0.18 * soft + 0.12 * n;
                break;
            }
            default: // Spiegel der Flüssigkeiten: Säure gelblich, Chromsulfat blaugrün, Borax milchig, Alaun klar
            {
                c = (index - Surface0) switch { 0 => 0xC9C24E, 1 => 0x1F5E57, 2 => 0xDCD9CE, _ => 0xAFC9CF };
                f = 0.9 + 0.1 * soft + ((x + y * 3) % 17 < 2 ? 0.14 : 0);
                break;
            }
        }
        return ((byte)System.Math.Clamp((c >> 16 & 255) * f, 0, 255), (byte)System.Math.Clamp((c >> 8 & 255) * f, 0, 255),
            (byte)System.Math.Clamp((c & 255) * f, 0, 255), 255);
    }

    /// <summary>Rauschen zwischen 0 und 1, je Stelle und Saat fest.</summary>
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
