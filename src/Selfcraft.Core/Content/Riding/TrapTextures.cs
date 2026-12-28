namespace Selfcraft.Core.Content.Riding;

/// <summary>
/// Die Kacheln der Fallen (32 × 32, selbst gemalt): Korbgeflecht, Rand, Schilf, Brett, Balken, Eisen, Köder und das Fell oder Gefieder jedes Tiers, das man
/// durch die Lücken sieht.
/// </summary>
public static class TrapTextures
{
    public const int Weave = 0, Rim = 1, Reed = 2, Plank = 3, Beam = 4, Iron = 5, Bait = 6, Eye = 7, Hide = 8;

    public static int Count => Hide + Traps.Prey.Count;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        var c = index switch
        {
            Weave => WeaveAt(x, y),
            Rim => Shade(0x8A6636, 0.82 + 0.3 * (((x + y * 2) / 4) % 2) + 0.12 * (Noise(x, y, 2) - 0.5)),
            Reed => Shade(0xC3A766, (x % 5 == 0 ? 0.62 : 1) * (0.88 + 0.22 * Noise(x, y / 6, 3))),
            Plank => Shade(0x9B7146, (y % 8 == 0 ? 0.55 : 1) * (0.86 + 0.2 * Noise(x / 7, y, 4) + 0.08 * (Noise(x, y, 5) - 0.5))),
            Beam => Shade(0x6B4A2D, (x % 16 == 0 ? 0.65 : 1) * (0.85 + 0.25 * Noise(x, y / 7, 6))),
            Iron => Shade(0x56524E, x % 16 is 3 or 4 && y % 16 is 3 or 4 ? 1.4 : 0.85 + 0.25 * Noise(x, y, 7)),
            Bait => BaitAt(x, y),
            Eye => x % 16 is >= 3 and < 7 && y % 16 is >= 3 and < 7 ? Shade(0xF2EEE4, 1) : Shade(0x17110D, 0.9 + 0.2 * Noise(x, y, 10)),
            _ => HideAt(index - Hide, x, y),
        };
        return (c.R, c.G, c.B, 255);
    }

    /// <summary>Streifen abwechselnd längs und quer, jeder an den Rändern dunkler.</summary>
    private static (byte R, byte G, byte B) WeaveAt(int x, int y)
    {
        bool flat = (x / 8 + y / 8) % 2 == 0;
        int across = flat ? y % 8 : x % 8;
        double round = across is 0 or 7 ? 0.55 : across is 1 or 6 ? 0.82 : 1.05;
        return Shade(flat ? 0xB48F58 : 0xA07D4A, round * (0.9 + 0.2 * Noise(x, y, 1)));
    }

    private static (byte R, byte G, byte B) BaitAt(int x, int y)
    {
        double n = Noise(x / 4, y / 4, 8);
        int rgb = n < 0.45 ? 0x5C8A32 : n < 0.7 ? 0x8DB23F : n < 0.88 ? 0xD97B28 : 0xC9B257;
        return Shade(rgb, 0.85 + 0.3 * Noise(x, y, 9));
    }

    private static (byte R, byte G, byte B) HideAt(int prey, int x, int y)
    {
        double fine = 0.88 + 0.24 * Noise(x, y, 20 + prey), patch = Noise(x / 6, y / 6, 40 + prey);
        bool spot = (x + (y / 6 % 2) * 4) % 8 < 3 && y % 6 < 2;
        return prey switch
        {
            0 => Shade(patch < 0.3 ? 0x9A6E45 : 0xD8CBB0, fine),           // Henne: hell mit braunen Federn
            1 => Shade(patch < 0.28 ? 0x23403A : 0xA34C27, fine),          // Hahn: rostrot, schwarzgrün
            2 => Shade(0xE9CD55, fine),                                    // Küken
            3 => Shade(0x8C755C, fine),                                    // Hase
            4 => Shade(patch < 0.25 ? 0xDAD2C0 : 0xA8845A, fine),          // Zicklein
            5 => Shade(0xE3DDCD, (x / 3 + y / 3) % 2 == 0 ? fine * 0.9 : fine * 1.05), // Lamm: Wolle
            6 => Shade(x % 8 < 3 ? 0xC6A475 : 0x74543A, fine),             // Frischling: gestreift
            7 => Shade(0x77767A, fine),                                    // Welpe
            8 => Shade(spot ? 0xEFE7D2 : 0xB3804E, fine),                  // Kitz: getupft
            9 => Shade(spot ? 0xF0E2C0 : 0xC07A42, fine),                  // Hirschkalb: getupft
            10 => Shade(patch < 0.2 ? 0xA89681 : 0x74634F, fine),          // Rentierkalb
            12 => Shade(patch < 0.3 ? 0xE9E1D2 : 0xBE5E28, fine),          // Fuchs: rot mit weißen Stellen
            13 => Shade(patch < 0.2 ? 0xC4BBAC : 0x7A5F4F, fine),          // Fuchswelpe
            14 => Shade(x % 12 < 4 ? 0x1F1C1A : 0x7B776F, fine),           // Waschbär: geringelt
            15 => Shade(patch < 0.3 ? 0x33271E : 0x5B4838, fine),          // Hyänenwelpe
            16 => Shade(patch < 0.25 ? 0xF0EADB : 0xC69C69, fine),         // Gazellenkitz
            17 => Shade(spot ? 0xF0E4C8 : 0xAD8057, fine),                 // Wapitikalb: getupft
            18 => Shade(patch < 0.25 ? 0x9A6A45 : 0x6E3F26, fine),         // Pudu
            19 => Shade(patch < 0.2 ? 0xD8C49C : 0xB18A58, fine),          // Wasserreh
            _ => Shade(patch < 0.22 ? 0xD6CDBB : 0x54382A, fine),          // Kalb
        };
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
