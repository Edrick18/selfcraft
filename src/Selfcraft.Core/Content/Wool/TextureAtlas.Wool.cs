using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Oberflächen des Pakets Wool: Vlies, Garn, Tuch, Filz und Gestrick in allen Farben, Kratzenbelag und Maschinenlack.</summary>
public static partial class TextureAtlas
{
    private static Texel? WoolTexel(int tile, int x, int y)
    {
        if (!WoolTiles.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileWool0;
        double N(int cx, int cy, int salt) => Hashing.Unit(15100 + salt, cx, cy, 7) - 0.5;
        switch (k)
        {
            case WoolTiles.Teeth: // Leder, dicht mit schrägen Drahthäkchen besetzt
            {
                bool hook = y % 2 == 0 && (x + y / 2 % 2 * 2) % 4 == 0;
                double t = N(x, y, 1) * 14;
                return hook ? Rgb(134 + t, 128 + t, 118 + t) : Rgb(86 + t, 68 + t, 54 + t);
            }
            case WoolTiles.Paint: // Gusseisen unter dunkelgrünem Lack, an ein paar Stellen abgestoßen
            {
                double t = N(x / 5, y / 5, 2) * 12 + N(x, y, 3) * 7;
                return Hashing.Unit(15110, x / 2, y / 2, 7) > 0.985 ? Rgb(72 + t, 84 + t, 74 + t) : Rgb(44 + t, 74 + t, 58 + t);
            }
        }
        var stuff = (WoolStuff)(k / WoolTiles.PerStuff);
        int hue = k % WoolTiles.PerStuff, plain = WoolTiles.Plain(stuff);
        var (r, g, b) = hue == 0 ? ((double)(plain >> 16 & 255), (double)(plain >> 8 & 255), (double)(plain & 255)) : Rgb3(Dyes.Rgb((Dye)(hue - 1)));
        if (hue > 0) // Wolle nimmt Farbe satter an als Leinen; der Bund und der Filz sind dunkler
        {
            double mid = (r + g + b) / 3, deep = stuff switch { WoolStuff.Rib => 0.74, WoolStuff.Felt => 0.88, WoolStuff.Fibre => 1.05, _ => 0.97 };
            (r, g, b) = ((mid + (r - mid) * 1.12) * deep, (mid + (g - mid) * 1.12) * deep, (mid + (b - mid) * 1.12) * deep);
        }
        Texel Lit(double tone) => Rgb(r + tone, g + tone * 0.96, b + tone * 0.9);
        switch (stuff)
        {
            case WoolStuff.Fibre: // lose Locken: Wirbel aus hellen und dunklen Strähnen
            {
                double a = System.Math.Sin((x + N(x / 7, y / 7, 4) * 12) * 0.8 + System.Math.Sin(y * 0.55) * 2.2), c = System.Math.Cos((y + N(x / 6, y / 6, 5) * 10) * 0.7 + x * 0.2);
                return Lit(a * c * 15 + N(x, y, 6) * 14 + N(x / 4, y / 4, 7) * 16);
            }
            case WoolStuff.Yarn: // dicke Fäden nebeneinander, jeder schräg gedreht
            {
                int across = x % 4;
                return Lit((across == 0 ? -30 : across == 3 ? -12 : 6) + ((x + y) % 4 < 2 ? 8 : -6) + N(x, y, 8) * 10);
            }
            case WoolStuff.Cloth: // Köper mit weichem Flor
                return Lit(((x + y) % 4 < 2 ? 8 : -8) + ((x - y + 64) % 8 == 0 ? -5 : 0) + N(x / 3, y / 3, 9) * 11 + N(x, y, 10) * 11);
            case WoolStuff.Felt: // kein Faden mehr zu sehen, nur kurze Fasern kreuz und quer
                return Lit(N(x / 5, y / 5, 11) * 13 + N(x / 2, y, 12) * 11 + N(x, y / 2, 13) * 11 + (Hashing.Unit(15120, x, y / 3, 7) > 0.94 ? 14 : 0));
            case WoolStuff.Knit: // glatt rechts: Reihen aus kleinen V
            {
                int col = x % 8, row = (y + (col < 4 ? 3 - col : col - 4)) % 5; // die beiden Schenkel laufen nach unten zusammen
                return Lit((col is 0 or 7 ? -20 : 0) + (row == 0 ? -24 : row == 2 ? 11 : 3) + N(x, y, 14) * 9);
            }
            default: // Rippen: zwei rechts, zwei links
                return Lit((x % 8 < 4 ? 12 : -24) + (y % 4 == 0 ? -9 : 0) + N(x, y, 15) * 9);
        }
    }

    private static (double R, double G, double B) Rgb3((byte R, byte G, byte B) c) => (c.R, c.G, c.B);
}
