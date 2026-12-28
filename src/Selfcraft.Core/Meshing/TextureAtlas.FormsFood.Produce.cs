using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Nahrung, Teil 2: Obst, Gemüse, Wurzeln, Hülsenfrüchte und Körner (siehe <see cref="FoodParts"/>).</summary>
public static partial class TextureAtlas
{
    // ---------------- Obst ----------------

    /// <summary>Beere (Himbeere): versetzte Reihen kleiner Kügelchen, jedes mit hellem Punkt oben links und dunklem Rand rechts unten.</summary>
    private static Texel FdBerry(int x, int y)
    {
        int row = y / 3, cx = (x + row % 2 * 2) % 4, cy = y % 3;
        double n = FdN(8301, x, y) * 0.10;
        if (cx == 3 || cy == 2) return Rgb(124 * (1 + n), 14 * (1 + n), 36 * (1 + n));
        if (cx == 0 && cy == 0) return Rgb(252, 150, 150);
        return Rgb(204 * (1 + n), 32 * (1 + n), 56 * (1 + n));
    }

    private static Texel FdLeaf(int x, int y)
    {
        double n = FdN(8311, x, y) * 0.10, v = Value(8312, x, y, 8);
        if (x % 8 == 3 || (x + 2 * y) % 10 == 0) return Rgb(128 * (1 + n), 200 * (1 + n), 94 * (1 + n));
        if (v < -0.4) return Rgb(46, 108, 40);
        return Rgb(72 * (1 + n + v * 0.1), 150 * (1 + n + v * 0.1), 56 * (1 + n + v * 0.1));
    }

    /// <summary>Weintraube: dunkles Violett mit einem hellen Hauch (Reif) und glänzenden Stellen.</summary>
    private static Texel FdGrape(int x, int y)
    {
        double v = Value(8321, x, y, 4), k = 1 + v * 0.18 + FdN(8322, x, y) * 0.08;
        if (v > 0.5) return Rgb(178, 122, 210);
        if (FdU(8323, x, y) < 0.12) return Rgb(136 * k, 104 * k, 172 * k);
        return Rgb(100 * k, 42 * k, 138 * k);
    }

    private static Texel FdStem(int x, int y)
    {
        double k = 1 + FdN(8331, x, y) * 0.12 + (x % 4 < 2 ? 0.08 : -0.10);
        return Rgb(114 * k, 82 * k, 50 * k);
    }

    // ---------------- Wurzeln, Knollen, Köpfe ----------------

    /// <summary>Möhre: kräftiges Orange mit Ringen quer zur Wurzel.</summary>
    private static Texel FdCarrot(int x, int y)
    {
        double k = 1 + FdN(8341, x, y) * 0.08;
        int r = y % 6;
        if (r == 0) k *= 0.76; else if (r == 3) k *= 1.08;
        if (x % 9 == 0) k *= 0.93;
        return Rgb(242 * k, 130 * k, 26 * k);
    }

    /// <summary>Zwiebel: goldbraune, papierne Haut mit senkrechten Rippen.</summary>
    private static Texel FdOnion(int x, int y)
    {
        double k = 1 + FdN(8351, x, y) * 0.08;
        int r = x % 6;
        if (r == 0) k *= 0.74; else if (r == 3) k *= 1.10;
        return Rgb(210 * k, 152 * k, 68 * k);
    }

    private static Texel FdOnionPaper(int x, int y)
    {
        double k = 1 + FdN(8361, x, y) * 0.12 + (x % 3 == 0 ? -0.08 : 0);
        return Rgb(224 * k, 190 * k, 130 * k);
    }

    private static Texel FdTurnipWhite(int x, int y)
    {
        double k = 1 + FdN(8371, x, y) * 0.04 + Value(8372, x, y, 8) * 0.03 + (x % 7 == 0 ? -0.07 : 0);
        return Rgb(242 * k, 236 * k, 224 * k);
    }

    /// <summary>Violette Schulter der Rübe, nach hellen Stellen hin ausgewaschen.</summary>
    private static Texel FdTurnipPurple(int x, int y)
    {
        double v = Value(8381, x, y, 8), n = FdN(8382, x, y) * 0.08;
        double t = System.Math.Clamp(v * 0.9, 0, 0.8);
        double k = 1 + n + (x % 7 == 0 ? -0.10 : 0);
        return Rgb((152 + (216 - 152) * t) * k, (62 + (162 - 62) * t) * k, (146 + (206 - 146) * t) * k);
    }

    /// <summary>Kohlblatt mit hellen Adern und dunkleren Falten; die äußeren Blätter dunkler.</summary>
    private static Texel FdCabbage(int x, int y, bool dark)
    {
        double n = FdN(8391, x, y) * 0.08, v = Value(8392, x, y, 8);
        bool vein = x % 11 == 5 || (x + y) % 13 == 0 || (x - y + 64) % 13 == 0;
        if (vein) return dark ? Rgb(142 * (1 + n), 188 * (1 + n), 102 * (1 + n)) : Rgb(198 * (1 + n), 232 * (1 + n), 158 * (1 + n));
        double k = 1 + v * 0.14 + n;
        return dark ? Rgb(80 * k, 132 * k, 58 * k) : Rgb(116 * k, 172 * k, 82 * k);
    }

    private static Texel FdParsnip(int x, int y)
    {
        double k = 1 + FdN(8401, x, y) * 0.05 + Value(8402, x, y, 8) * 0.03;
        int r = y % 7;
        if (r == 0) k *= 0.86; else if (r == 3) k *= 1.04;
        if (FdU(8403, x, y) < 0.03) return Rgb(198, 172, 122);
        return Rgb(244 * k, 228 * k, 188 * k);
    }

    // ---------------- Hülsenfrüchte, Nüsse ----------------

    /// <summary>Sojabohne: blass gelbbeige, glatt, mit einem dunklen Nabel und einem Glanzpunkt.</summary>
    private static Texel FdBean(int x, int y)
    {
        if (x % 4 == 1 && y % 4 == 1) return Rgb(142, 112, 62);
        if (x % 4 == 0 && y % 4 == 0) return Rgb(252, 240, 184);
        double k = 1 + FdN(8411, x, y) * 0.05 + Value(8412, x, y, 4) * 0.04;
        return Rgb(228 * k, 208 * k, 134 * k);
    }

    /// <summary>Behaarte grüne Hülse mit Längsfurchen.</summary>
    private static Texel FdPod(int x, int y)
    {
        double k = 1 + FdN(8421, x, y) * 0.16 + (y % 5 == 0 ? -0.16 : 0);
        return Rgb(152 * k, 168 * k, 88 * k);
    }

    /// <summary>Erdnussschale: hellbraun mit rautenförmigem Netz.</summary>
    private static Texel FdPeanut(int x, int y)
    {
        double k = 1 + FdN(8431, x, y) * 0.08 + Value(8432, x, y, 8) * 0.05;
        if ((x + y) % 9 == 0 || (x - y + 63) % 9 == 0) return Rgb(176 * k, 132 * k, 78 * k);
        return Rgb(228 * k, 188 * k, 128 * k);
    }

    /// <summary>Erdnusskern: rotbraunes Häutchen mit hellen Stellen, in der Mitte eine dunkle Naht.</summary>
    private static Texel FdPeanutKernel(int x, int y)
    {
        double n = FdN(9441, x, y), v = Value(9442, x, y, 4);
        if (x is 15 or 16) return Rgb(98 + n * 20, 46 + n * 14, 30 + n * 10);
        if (v > 0.38) return Rgb(214 + n * 20, 150 + n * 20, 104 + n * 16);
        return Rgb(156 * (1 + n * 0.16), 80 * (1 + n * 0.16), 52 * (1 + n * 0.16));
    }

    /// <summary>Das Innere der aufgebrochenen Schote: weiches, helles Papier mit feinen Längsfasern.</summary>
    private static Texel FdPeanutInner(int x, int y)
    {
        double k = 1 + FdN(9451, x, y) * 0.05 + (y % 3 == 0 ? -0.07 : 0) + Value(9452, x, y, 8) * 0.04;
        return Rgb(240 * k, 226 * k, 190 * k);
    }

    // ---------------- Ananas, Kürbis ----------------

    /// <summary>Ananashaut: goldene Rauten, durch Furchen getrennt, in jeder ein grünlicher Dorn.</summary>
    private static Texel FdPineappleSkin(int x, int y)
    {
        double n = FdN(8441, x, y) * 0.10;
        int d1 = (x + y) % 8, d2 = (x - y + 64) % 8;
        if (d1 == 0 || d2 == 0) return Rgb(134 * (1 + n), 88 * (1 + n), 20 * (1 + n));
        if (d1 == 4 && d2 == 4) return Rgb(98, 120, 42);
        double k = 1 + n + (d1 < 4 ? 0.06 : -0.04);
        return Rgb(222 * k, 170 * k, 48 * k);
    }

    private static Texel FdPineappleLeaf(int x, int y)
    {
        double k = 1 + FdN(8451, x, y) * 0.10;
        int r = x % 5;
        if (r == 0) k *= 1.28; else if (r == 3) k *= 0.75;
        return Rgb(68 * k, 142 * k, 54 * k);
    }

    /// <summary>Saftiges gelbes Fruchtfleisch mit Fasern und feuchten Glanzpunkten.</summary>
    private static Texel FdPineappleFlesh(int x, int y)
    {
        if ((x * 3 + y) % 9 == 0) return Rgb(240, 198, 54);
        if (FdU(8461, x, y) < 0.025) return Rgb(255, 248, 178);
        double k = 1 + FdN(8462, x, y) * 0.05 + Value(8463, x, y, 8) * 0.03;
        return Rgb(252 * k, 224 * k, 96 * k);
    }

    private static Texel FdPumpkinSkin(int x, int y)
    {
        double k = 1 + FdN(8471, x, y) * 0.07;
        int r = x % 8;
        if (r == 0) k *= 0.72; else if (r == 1) k *= 0.88; else if (r is 4 or 5) k *= 1.10;
        return Rgb(228 * k, 112 * k, 24 * k);
    }

    private static Texel FdPumpkinFlesh(int x, int y)
    {
        if (FdU(8481, x, y) < 0.012) return Rgb(244, 230, 180);
        double k = 1 + FdN(8482, x, y) * 0.06 + (x % 5 == 0 ? 0.08 : 0) + Value(8483, x, y, 8) * 0.05;
        return Rgb(246 * k, 162 * k, 44 * k);
    }

    // ---------------- Maniok, Fenchel, Süßholz ----------------

    private static Texel FdCassavaBark(int x, int y)
    {
        double k = 1 + FdN(8491, x, y) * 0.10;
        if (y % 7 == 0 && FdU(8492, x / 3, y) < 0.7) return Rgb(78, 50, 30);
        if (FdU(8493, x, y) < 0.04) return Rgb(178, 142, 102);
        return Rgb(124 * k, 88 * k, 56 * k);
    }

    /// <summary>Eingeweichter Maniok: grau und aufgeweicht, mit dunklen, nassen Stellen.</summary>
    private static Texel FdCassavaSoaked(int x, int y)
    {
        double v = Value(8501, x, y, 8), k = 1 + FdN(8502, x, y) * 0.07;
        if (FdU(8503, x, y) < 0.025) return Rgb(216, 208, 182);
        if (v > 0.25) return Rgb(102 * k, 90 * k, 66 * k);
        return Rgb(158 * k, 144 * k, 112 * k);
    }

    private static Texel FdCassavaWhite(int x, int y)
    {
        double k = 1 + FdN(8511, x, y) * 0.03 + (x % 6 == 0 ? -0.06 : 0);
        if (FdU(8512, x, y) < 0.02) return Rgb(216, 202, 170);
        return Rgb(246 * k, 242 * k, 226 * k);
    }

    private static Texel FdFennel(int x, int y)
    {
        double k = 1 + FdN(8521, x, y) * 0.04;
        int r = x % 6;
        if (r == 0) return Rgb(172 * k, 202 * k, 142 * k);
        if (r == 3) return Rgb(246 * k, 252 * k, 228 * k);
        return Rgb(230 * k, 240 * k, 206 * k);
    }

    /// <summary>Süßholzwurzel: dunkelbraun, längs gefasert, mit helleren Streifen.</summary>
    private static Texel FdLicorice(int x, int y)
    {
        double k = 1 + FdN(8531, x, y) * 0.14;
        if (y % 6 == 0) return Rgb(98 * k, 66 * k, 42 * k);
        if (FdU(8532, x, y) < 0.05) return Rgb(132, 94, 56);
        return Rgb(64 * k, 42 * k, 28 * k);
    }

    /// <summary>Schnittfläche einer Süßholzwurzel: gelbes Holz mit Jahresringen.</summary>
    private static Texel FdLicoriceCut(int x, int y)
    {
        double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r < 1.5) return Rgb(122, 86, 32);
        bool ring = (int)(r / 2.2) % 2 == 0;
        double k = 1 + FdN(8541, x, y) * 0.06;
        return ring ? Rgb(216 * k, 178 * k, 82 * k) : Rgb(172 * k, 130 * k, 46 * k);
    }

    // ---------------- Körner ----------------

    /// <summary>
    /// Haufen einzelner Körner: Zellen mit verschobenen Mitten, in jeder ein ovales Korn (Halbachsen <paramref name="rx"/>, <paramref name="ry"/>, je Zelle leicht verdreht um
    /// <paramref name="tilt"/>), dazwischen dunkle Fugen. Die Körner haben einen helleren Glanzpunkt links oben und einen dunkleren Rand.
    /// </summary>
    private static Texel FdKernels(int x, int y, int seed, int cell, (int R, int G, int B) body, (int R, int G, int B) rim, (int R, int G, int B) glint,
        double rx, double ry, double tilt, bool groove = false)
    {
        var c = Cells(seed, x + 0.5, y + 0.5, cell);
        double dx = x + 0.5 - c.Cx, dy = y + 0.5 - c.Cy;
        double a = (Hashing.Unit(seed + 5, c.Id, 0, 17) - 0.5) * 1.3 * tilt;
        double ca = System.Math.Cos(a), sa = System.Math.Sin(a);
        double u = (dx * ca + dy * sa) / rx, v = (-dx * sa + dy * ca) / ry;
        double r2 = u * u + v * v;
        if (r2 > 1) return Rgb(rim.R * 0.74, rim.G * 0.74, rim.B * 0.74);
        double shade = 1 - r2 * 0.22 + (-u - v) * 0.08 + (Hashing.Unit(seed + 7, c.Id, 1, 19) - 0.5) * 0.2;
        if (u < -0.3 && v < -0.15 && r2 < 0.6) return Rgb(glint.R * shade, glint.G * shade, glint.B * shade);
        if (r2 > 0.64 || groove && System.Math.Abs(v) < 0.12) return Rgb(rim.R * shade, rim.G * shade, rim.B * shade);
        return Rgb(body.R * shade, body.G * shade, body.B * shade);
    }

    /// <summary>Sonnenblumenkerne: große, spitze, schwarze Kerne mit weißen Längsstreifen.</summary>
    private static Texel FdSunflower(int x, int y)
    {
        var c = Cells(8551, x + 0.5, y + 0.5, 4);
        double dx = x + 0.5 - c.Cx, dy = y + 0.5 - c.Cy;
        double a = (Hashing.Unit(8556, c.Id, 0, 17) - 0.5) * 1.4;
        double ca = System.Math.Cos(a), sa = System.Math.Sin(a);
        double u = (dx * ca + dy * sa) / 2.7, v = (-dx * sa + dy * ca) / 1.55;
        double taper = 1 + u * 0.35;
        double r2 = u * u + v * v / System.Math.Max(0.25, taper * taper);
        if (r2 > 1) return Rgb(92, 88, 84);
        double k = 1 + (Hashing.Unit(8557, c.Id, 1, 19) - 0.5) * 0.2;
        double av = System.Math.Abs(v);
        if (r2 > 0.78) return Rgb(52 * k, 50 * k, 54 * k);
        if (av is > 0.30 and < 0.78 && u < 0.75) return Rgb(238 * k, 234 * k, 224 * k);
        return Rgb(46 * k, 44 * k, 50 * k);
    }

    private static Texel FdSprout(int x, int y)
    {
        double k = 1 + FdN(8561, x, y) * 0.06 + (y % 5 == 0 ? -0.06 : 0);
        return Rgb(240 * k, 246 * k, 214 * k);
    }

    // ---------------- Mehl, Teig ----------------

    private static Texel FdFlour(int x, int y)
    {
        double k = 1 + FdN(8601, x, y) * 0.035 + Value(8602, x, y, 8) * 0.03;
        if (Value(8603, x, y, 4) > 0.5) k *= 0.94;
        return Rgb(252 * k, 248 * k, 238 * k);
    }

    /// <summary>Mehl eines anderen Getreides: eigener Ton und Kleie.</summary>
    private static Texel FdFlourOf(int x, int y, int seed, (int R, int G, int B) flour, (int R, int G, int B) bran, double share)
    {
        double k = 1 + FdN(seed, x, y) * 0.04 + Value(seed + 1, x, y, 8) * 0.03;
        if (FdU(seed + 2, x, y) < share) return Rgb(bran.R, bran.G, bran.B);
        return Rgb(flour.R * k, flour.G * k, flour.B * k);
    }

    /// <summary>Teig eines anderen Getreides.</summary>
    private static Texel FdDoughOf(int x, int y, int seed, (int R, int G, int B) dough, (int R, int G, int B) fleck, double share)
    {
        double k = 1 + FdN(seed, x, y) * 0.04 + Value(seed + 1, x, y, 8) * 0.05;
        if (FdU(seed + 2, x, y) < share) return Rgb(fleck.R, fleck.G, fleck.B);
        if (Value(seed + 3, x, y, 4) < -0.55) k *= 0.90;
        return Rgb(dough.R * k, dough.G * k, dough.B * k);
    }

    /// <summary>Sackleinen: grobes Gewebe aus 2 × 2 Bildpunkten, Fasern dunkler und ein wenig ausgefranst.</summary>
    private static Texel FdSackcloth(int x, int y)
    {
        bool warp = ((x >> 1) + (y >> 1) & 1) == 0;
        double k = 1 + (warp ? 0.07 : -0.07) + ((x & 1) == 0 ? 0.04 : -0.03) + FdN(8611, x, y) * 0.08;
        if (FdU(8612, x, y) < 0.03) k *= 0.7;
        return Rgb(180 * k, 144 * k, 92 * k);
    }

    /// <summary>Teig: weich und blass, wenige Dellen, hier und da ein Mehlpunkt.</summary>
    private static Texel FdDough(int x, int y)
    {
        double k = 1 + FdN(8621, x, y) * 0.03 + Value(8622, x, y, 8) * 0.05;
        if (FdU(8623, x, y) < 0.04) return Rgb(252, 246, 232);
        if (Value(8624, x, y, 4) < -0.55) k *= 0.90;
        return Rgb(234 * k, 208 * k, 154 * k);
    }

    private static Texel FdTwine(int x, int y)
    {
        double k = (x * 2 + y) % 8 < 4 ? 1.10 : 0.82;
        return Rgb(178 * (k + FdN(8631, x, y) * 0.10), 132 * (k + FdN(8631, x, y) * 0.10), 80 * (k + FdN(8631, x, y) * 0.10));
    }
}
