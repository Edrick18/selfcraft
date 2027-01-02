using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Oberflächen der Garderobe: je Stoff (<see cref="Fab"/>) eine Kachel, dahinter Leinen und Saum in den zehn Pflanzenfarben. Die Art des Stoffs bestimmt das Muster.</summary>
public static partial class TextureAtlas
{
    internal static Texel WardrobeTexel(int index, int x, int y)
    {
        int first = Wardrobe.FirstDyeTile;
        if (index >= first)
        {
            var (r, g, b) = Dyes.Rgb((Dye)((index - first) % Shades.Count));
            double dark = index - first >= Shades.Count ? 0.72 : 1;
            return Woven(Weave.Linen, r * dark, g * dark, b * dark, x, y, index);
        }
        var (weave, rgb) = Wardrobe.Fabrics[index];
        return Woven(weave, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255, x, y, index);
    }

    private static Texel Woven(Weave weave, double r, double g, double b, int x, int y, int seed)
    {
        double N(int cx, int cy, int salt) => Hashing.Unit(9100 + salt, cx, cy, 60 + seed) - 0.5;
        Texel Lit(double tone) => Rgb(r + tone, g + tone * 0.95, b + tone * 0.9);
        switch (weave)
        {
            case Weave.Linen: // Leinwandbindung: Kett- und Schussfäden im Wechsel, einzelne dicke Fäden
                return Lit(((x / 2 + y / 2) % 2 == 0 ? 6 : -6) + N(x, y / 3, 1) * 12 + (Hashing.Unit(9102, y / 2, 0, seed) > 0.86 ? -9 : 0));
            case Weave.Wool: // Köper, schräg und filzig
                return Lit(((x + y) % 6 < 3 ? 7 : -7) + N(x / 2, y / 2, 3) * 18 + N(x, y, 4) * 12);
            case Weave.Silk: // glatt mit weichem Schimmer
                return Lit(System.Math.Sin((x + y * 0.4) * 0.39) * 13 + N(x, y / 6, 5) * 6);
            case Weave.Leather: // Narben und einzelne Falten
                return Lit(N(x / 3, y / 3, 6) * 18 + N(x, y, 7) * 10 + (Hashing.Unit(9108, x / 5, y / 2, seed) > 0.93 ? -16 : 0));
            case Weave.Fur: // Strähnen mit hellen Spitzen
            {
                double strand = Hashing.Unit(9109, x, (y + x % 3 * 2) / 6, seed);
                return Lit((strand < 0.28 ? -19 : strand > 0.76 ? 19 : 0) + N(x, y, 10) * 12 + (y % 6 == 5 ? -8 : 0));
            }
            case Weave.Straw: // geflochtene Reihen
                return Lit((y % 4 == 0 ? -30 : 0) + ((x + y / 4 * 3) % 6 < 3 ? 10 : -8) + N(x, y, 11) * 14);
            case Weave.Wood:
                return Lit(System.Math.Sin(x * 1.5 + N(x, y / 7, 12) * 2) * 8 + N(x, y, 13) * 8);
            case Weave.Metal: // gehämmert, oben heller
                return Lit(N(x / 4, y / 4, 14) * 26 + (16 - y) * 0.8 + N(x, y, 15) * 8);
            case Weave.Petal:
                return Lit(N(x / 3, y / 3, 16) * 24 + N(x, y, 17) * 10);
            case Weave.Glass: // ein heller Streif schräg über die Scheibe
                return Lit((x + y) % 32 is > 9 and < 15 ? 45 : (y - 16) * -0.8);
            case Weave.Bone:
                return Lit(N(x / 2, y / 6, 18) * 16 + (Hashing.Unit(9119, x / 2, y / 5, seed) > 0.95 ? -30 : 0));
            case Weave.Denim: // Köper: blaue Kette, heller Schuss schräg darüber, in Streifen ausgewaschen
                return Lit(((x + y * 2) % 4 == 0 ? 20 : (x + y * 2) % 4 == 2 ? -9 : 0) + N(x, y / 5, 22) * 14 + N(x / 9, y / 9, 23) * 10);
            case Weave.Nylon: // glatt, mit dem Karofaden gegen Reißen
                return Lit((x % 8 == 0 || y % 8 == 0 ? 11 : 0) + (x + y) % 2 * 3 + N(x / 6, y / 6, 24) * 10);
            case Weave.Check: // Karo: breite dunkle Bahnen längs und quer, dazwischen ein heller Faden
            {
                int dark = (x % 16 < 7 ? 1 : 0) + (y % 16 < 7 ? 1 : 0);
                double k = dark == 2 ? 0.2 : dark == 1 ? 0.55 : 1, thread = x % 16 == 11 || y % 16 == 11 ? 46 : 0, twill = (x + y) % 4 < 2 ? 5 : -5;
                return Rgb(r * k + thread + twill, g * k + thread * 0.9 + twill, b * k + thread * 0.7 + twill);
            }
            case Weave.Plastic: // gespritzt: fein genarbt, oben ein Schimmer
                return Lit(N(x, y, 25) * 7 + (16 - y) * 0.5);
            case Weave.Reflex: // Rückstrahler: Waben aus Glasperlen
                return Lit(((x + y / 4 % 2 * 2) % 4 == 0 || y % 4 == 0 ? -24 : 10) + N(x, y, 26) * 8);
            default: // Ringel: Marineblau auf Ecru, waagrecht
                return y % 8 < 3 ? Rgb(52 + N(x, y, 20) * 12, 68 + N(x, y, 20) * 12, 104 + N(x, y, 20) * 12) : Lit(((x / 2 + y / 2) % 2 == 0 ? 4 : -4) + N(x, y, 21) * 8);
        }
    }
}
