using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Zweite Ausführungen“ (<see cref="LateTiles"/>): 32 × 32, nahtlos, von vornherein in ihren endgültigen Farben.</summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> LateIcons = new();

    private static Texel? LateTexel(int tile, int x, int y)
    {
        if (!LateTiles.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileLate0;
        return k < LateTiles.Surfaces ? LateSurface(k, x, y) : LateIcons.GetOrAdd(k - LateTiles.Surfaces, n => DrawLateIcon(LateTiles.Icons[n]))[y * TileSize + x];
    }

    /// <summary>Für das 16er-Raster: bei den Symbolen deckend, sobald einer der vier feinen Punkte deckt.</summary>
    private static Texel? LateCoarse(int tile, int x, int y)
    {
        if (!LateTiles.IsTile(tile)) return null;
        foreach (var (dx, dy) in new[] { (1, 1), (0, 0), (1, 0), (0, 1) })
            if (LateTexel(tile, x * 2 + dx, y * 2 + dy) is { A: >= 128 } p) return p;
        return Clear;
    }

    private static Texel[] DrawLateIcon(ushort item) => LateIds.IsWeapon(item)
        ? DrawRayIcon(Models.Tool(item)!, (-0.22f, 0.3f, 0.93f), 0.95f)
        : DrawRayIcon(Models.ItemForm(item)!, (0.42f, 0.3f, 0.86f), 0.95f);

    /// <summary>Poliertes Metall: feine Politurschlieren, darüber ein breiter weicher Glanz.</summary>
    private static Texel Polished(int seed, int x, int y, double r, double g, double b, double glint = 0.16)
    {
        double wave = System.Math.Sin((x + y * 0.5) * System.Math.PI / 16) * glint * 0.5;
        double line = (Hashing.Unit(seed, x / 11, y, 1) - 0.5) * 0.07 + (Hashing.Unit(seed, x / 4, y, 2) - 0.5) * 0.04;
        return Tone(r, g, b, 1 + wave + line + Speck(seed, x, y, 0.03));
    }

    /// <summary>Geschliffener Stein: helle und dunkle Facetten über Kreuz.</summary>
    private static Texel Facet(int seed, int x, int y, double r, double g, double b)
    {
        int u = (x + y) % 16, v = (x - y + 32) % 16;
        double k = (u < 8 ? 1.12 : 0.86) * (v < 8 ? 1.1 : 0.88);
        if (u is 7 or 15 || v is 7 or 15) k *= 1.28;
        return Tone(r, g, b, k + Speck(seed, x, y, 0.05));
    }

    private static Texel LateSurface(int k, int x, int y)
    {
        int seed = 9700 + k * 17;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8), wide = Value(seed + 2, x + 0.5, y + 0.5, 16);
        switch (k)
        {
            case LateTiles.NickelSteel: return Polished(seed, x, y, 154, 158, 158, 0.12); // etwas wärmer und heller als Werkzeugstahl
            case LateTiles.Titan: // matt gestrahlt, warmes Grau
                return Tone(142, 138, 134, 1 + n * 0.05 + soft * 0.05 + wide * 0.04);
            case LateTiles.TitanBlue: // angelaufenes Titan: Stahlblau, an den Rändern ein Hauch Violett
            {
                double t = System.Math.Clamp(0.5 + wide * 1.1, 0, 1);
                return Rgb(70 + 22 * t + n * 7, 108 - 10 * t + n * 7, 148 + 2 * t + n * 8);
            }
            case LateTiles.Nickel: return Polished(seed, x, y, 206, 200, 184);
            case LateTiles.Cupronickel: return Polished(seed, x, y, 196, 190, 184, 0.2);
            case LateTiles.Electrum: return Polished(seed, x, y, 226, 206, 128, 0.2); // blasses Gold
            case LateTiles.LeadBronze: // graubraun vom vielen Blei, matt gegossen, kaum fleckig
                return Tone(132, 108, 80, 1 + n * 0.05 + soft * 0.07 + wide * 0.05 + (Hashing.Unit(seed, x / 6, y, 1) - 0.5) * 0.05);
            case LateTiles.Emerald: return Facet(seed, x, y, 34, 146, 88);
            case LateTiles.Peridot: return Facet(seed, x, y, 148, 184, 62);
            case LateTiles.Sponge: // poröse graue Krümel, wie sie aus der Reduktion kommen
            {
                var g = EpochGrains(seed, x, y, (134, 132, 130), (176, 174, 170), (84, 82, 82));
                return Hashing.Unit(seed, x / 2, y / 2, 7) > 0.88 ? Rgb(52, 50, 52) : g;
            }
            case LateTiles.White: return Tone(244, 245, 243, 1 + n * 0.02 + soft * 0.025); // das hellste Weiß im Spiel

            case LateTiles.Glow: // Farbe aus Leuchtpilzen, unregelmäßig aufgetragen
                return Tone(88, 226, 214, 0.92 + soft * 0.16 + n * 0.05);
            case LateTiles.Jar: // Glas über den Pilzen
            {
                int d = (x + y) % 32;
                return Tone(150, 196, 194, (d is >= 5 and <= 8 or 11 ? 1.26 : 1) + n * 0.02);
            }
            case LateTiles.Dial: return LateDial(x, y);

            case LateTiles.Padding or LateTiles.PaddingLit: // Polster mit Abnähern, darin die Massagerollen; eingeschaltet schimmern sie warm
            {
                int px = x % 16, py = y % 16;
                bool seam = px == 0 || py == 0;
                double dx = px - 8, dy = py - 8, dome = 1.12 - (dx * dx + dy * dy) / 260;
                if (k == LateTiles.PaddingLit && dx * dx + dy * dy < 10) return Rgb(255, 176 + n * 14, 96);
                return seam ? Tone(66, 78, 96, 1 + n * 0.06) : Tone(104, 122, 148, dome + n * 0.05);
            }
            case LateTiles.CapsuleShell: return Tone(226, 229, 231, 1 + n * 0.02 + wide * 0.03);
            case LateTiles.CapsuleGlass:
            {
                int d = (x + 2 * y) % 64;
                return Tone(94, 134, 152, (d is >= 12 and <= 18 ? 1.32 : d is 23 or 24 ? 1.18 : 1) + n * 0.02);
            }
            case LateTiles.Flock: // beflockte Oberseite: samtig, mit Heizstegen
                return Tone(58, 104, 158, 1 + Speck(seed, x, y, 0.16) + soft * 0.08);
            case LateTiles.Tent: // leichter Stoff mit Karofaden
                return Tone(214, 122, 44, (x % 8 == 0 || y % 8 == 0 ? 1.1 : 0.98) + n * 0.03 + soft * 0.04);
            case LateTiles.TentInner: return Tone(224, 208, 172, Woven2(x, y, 2, 0.1) + n * 0.03);
            case LateTiles.Screen: // Bedienfeld: helle Zeichen auf dunklem Glas
            {
                bool sign = y % 8 is >= 3 and <= 5 && x % 8 is >= 2 and <= 5 && (x / 8 + y / 8) % 3 != 1;
                return sign ? Rgb(142, 236, 232) : Tone(26, 44, 56, 1 + n * 0.08);
            }

            case LateTiles.Fluid: // klare Lösung im Beutel, oben ein Lichtstreif
                return Tone(206, 226, 230, (x % 32 is >= 6 and <= 9 ? 1.1 : 0.97) + n * 0.02 + soft * 0.02);
            case LateTiles.Label: // Teilstriche und ein blaues Kreuz
            {
                if (x < 8) return y % 4 == 0 && (y % 16 == 0 || x < 5) ? Rgb(66, 82, 98) : Tone(240, 242, 242, 1 + n * 0.02);
                bool cross = x is >= 18 and <= 21 && y is >= 9 and <= 22 || x is >= 13 and <= 26 && y is >= 14 and <= 17;
                return cross ? Tone(52, 118, 190, 1 + n * 0.04) : Tone(240, 242, 242, 1 + n * 0.02);
            }
            case LateTiles.Injector: return Tone(232, 196, 40, 1 + n * 0.03 + soft * 0.03);

            case LateTiles.Hypalon: return Tone(206, 74, 44, 1 + n * 0.05 + soft * 0.05 + wide * 0.03); // Bootshaut
            case LateTiles.HypalonGrey: return Tone(96, 100, 106, (y % 8 == 0 ? 0.86 : 1) + n * 0.05 + soft * 0.04);
            case LateTiles.Skirt: // Schürze des Luftkissens: senkrechte Falten
                return Tone(44, 46, 50, 0.92 + System.Math.Abs(x % 8 - 4) * 0.07 + n * 0.06);
            case LateTiles.Hull: return Tone(224, 226, 222, 1 + n * 0.025 + wide * 0.03);

            case LateTiles.Diving: return Tone(196, 168, 112, 1 + n * 0.06 + soft * 0.09 + wide * 0.05); // gummierter Drillich
            case LateTiles.DivingSeam: return Tone(74, 66, 58, (x % 4 == 1 && y % 2 == 0 ? 1.4 : 1) + n * 0.06);
            case LateTiles.Porthole: // dickes Glas im Helm
            {
                int d = (x + y) % 32;
                return Tone(60, 96, 104, (d is >= 7 and <= 11 ? 1.6 : d == 15 ? 1.3 : 1) + n * 0.03);
            }
            case LateTiles.DriedJelly: // dünn, bernsteinfarben, mit Adern vom Rand zur Mitte
                return Tone(204, 158, 98, 1 + System.Math.Sin((x + soft * 6) * 0.78) * 0.09 + n * 0.07 + wide * 0.06);
            default: return Rgb(255, 0, 255);
        }
    }

    /// <summary>Zifferblatt: weißes Email, zwölf Striche, zwei blaue Zeiger auf zehn nach zehn.</summary>
    private static Texel LateDial(int x, int y)
    {
        double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dx, -dy);
        if (r > 15.4) return Rgb(196, 176, 104);
        double part = a / (System.Math.PI / 6), off = System.Math.Abs(part - System.Math.Round(part)) * r * System.Math.PI / 6;
        if (r is > 11 and < 14.5 && off < 1) return Rgb(44, 44, 52);
        bool Hand(double angle, double length)
        {
            double ux = System.Math.Sin(angle), uy = -System.Math.Cos(angle), along = dx * ux + dy * uy;
            return along >= -2 && along <= length && System.Math.Abs(dx * uy - dy * ux) < 1.1;
        }
        if (Hand(-System.Math.PI / 3 + 0.09, 7) || Hand(System.Math.PI / 3, 10.5) || r < 1.8) return Rgb(34, 58, 128);
        return Tone(244, 243, 236, 1 + Speck(9999, x, y, 0.02));
    }
}
