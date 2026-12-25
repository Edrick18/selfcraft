using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Nahrung, Teil 3: Brot, Belag, Pasteten, Kuchen, Honig, Quark und Käse (siehe <see cref="FoodParts"/>).</summary>
public static partial class TextureAtlas
{
    // ---------------- Brot ----------------

    /// <summary>Goldbraune Kruste mit hellen Mehlpünktchen: Rand und Seiten von Fladen, Laib und Scheibe.</summary>
    private static Texel FdCrustSide(int x, int y)
    {
        double k = 1 + FdN(8701, x, y) * 0.10 + Value(8702, x, y, 8) * 0.07;
        if (FdU(8703, x, y) < 0.03) return Rgb(238, 208, 152);
        return Rgb(198 * k, 130 * k, 58 * k);
    }

    /// <summary>Oberseite des Fladenbrots: goldbraun mit dunklen Blasen, die einen hellen Rand haben, und Mehlstaub.</summary>
    private static Texel FdCrustFlat(int x, int y)
    {
        var c = Cells(8711, x + 0.5, y + 0.5, 8);
        double n = FdN(8712, x, y), k = 1 + n * 0.10 + Value(8713, x, y, 8) * 0.06;
        if (c.D1 < 1.7 && Hashing.Unit(8714, c.Id, 0, 5) < 0.6) return Rgb(120 + n * 16, 70 + n * 10, 28);
        if (c.D1 < 2.5 && Hashing.Unit(8714, c.Id, 0, 5) < 0.6) return Rgb(234 * k, 180 * k, 96 * k);
        if (FdU(8715, x, y) < 0.03) return Rgb(240, 214, 164);
        return Rgb(206 * k, 144 * k, 72 * k);
    }

    /// <summary>Oberseite des Laibs: dunkle Kruste mit schrägen, aufgeplatzten Schnitten und Mehl.</summary>
    private static Texel FdCrustLoaf(int x, int y)
    {
        double n = FdN(8721, x, y), k = 1 + n * 0.10 + Value(8722, x, y, 8) * 0.06;
        int d = (x + y) % 16;
        if (d is 0 or 1 or 2) return Rgb(242 * (1 + n * 0.1), 202 * (1 + n * 0.1), 130 * (1 + n * 0.1));
        if (d is 3 or 15) return Rgb(116, 58, 22);
        if (FdU(8723, x, y) < 0.04) return Rgb(238, 214, 170);
        return Rgb(174 * k, 100 * k, 40 * k);
    }

    /// <summary>Krume: hell, mit kleinen Poren.</summary>
    private static Texel FdCrumb(int x, int y)
    {
        var c = Cells(8731, x + 0.5, y + 0.5, 4);
        double k = 1 + FdN(8732, x, y) * 0.05;
        if (c.D1 < 0.78 && Hashing.Unit(8733, c.Id, 0, 3) < 0.55) return Rgb(206 * k, 172 * k, 112 * k);
        return Rgb(248 * k, 230 * k, 182 * k);
    }

    private static Texel FdLettuce(int x, int y)
    {
        double n = FdN(8741, x, y) * 0.08, v = Value(8742, x, y, 8);
        if (x % 7 == 3 || (x + y) % 9 == 0) return Rgb(198 * (1 + n), 234 * (1 + n), 142 * (1 + n));
        if (v < -0.1) return Rgb(104 * (1 + n), 166 * (1 + n), 58 * (1 + n));
        return Rgb(150 * (1 + n), 206 * (1 + n), 86 * (1 + n));
    }

    /// <summary>Käse angeschnitten: gelb mit großen, unregelmäßigen Löchern.</summary>
    private static Texel FdCheeseCut(int x, int y)
    {
        var c = Cells(8751, x + 0.5, y + 0.5, 4);
        double k = 1 + FdN(8752, x, y) * 0.04;
        if (c.D1 < 1.5 && Hashing.Unit(8753, c.Id, 0, 7) < 0.6)
            return c.D1 < 0.9 ? Rgb(206 * k, 150 * k, 20 * k) : Rgb(236 * k, 184 * k, 44 * k);
        return Rgb(254 * k, 216 * k, 82 * k);
    }

    /// <summary>Wachsrinde: orangegelb, glatt, feine Rillen und ein paar dunkle Sprenkel.</summary>
    private static Texel FdCheeseRind(int x, int y)
    {
        double k = 1 + FdN(8761, x, y) * 0.06 + Value(8762, x, y, 8) * 0.04;
        if (y % 9 == 0) k *= 0.88;
        if (FdU(8763, x, y) < 0.03) return Rgb(168, 104, 28);
        if (FdU(8764, x, y) < 0.03) return Rgb(246, 204, 108);
        return Rgb(232 * k, 156 * k, 46 * k);
    }

    private static Texel FdHam(int x, int y)
    {
        double n = FdN(8771, x, y) * 0.08;
        if (y % 12 < 2) return Rgb(248 * (1 + n), 214 * (1 + n), 204 * (1 + n));
        double k = 1 + n + (y % 4 == 0 ? -0.05 : 0);
        return Rgb(232 * k, 140 * k, 140 * k);
    }

    private static Texel FdButter(int x, int y)
    {
        double k = 1 + FdN(8781, x, y) * 0.04 + Value(8782, x, y, 8) * 0.04 + (y % 5 == 0 ? -0.06 : 0);
        return Rgb(252 * k, 238 * k, 152 * k);
    }

    // ---------------- Pasteten ----------------

    /// <summary>Roher Teigdeckel: blassgrau-beige, mit Gabelstichen und ein paar eingeschnittenen Schlitzen.</summary>
    private static Texel FdPieRaw(int x, int y)
    {
        double k = 1 + FdN(8801, x, y) * 0.04 + Value(8802, x, y, 8) * 0.04;
        if (x % 8 == 3 && y % 8 == 3) return Rgb(170, 148, 110);
        if (y % 16 == 8 && x % 16 is >= 5 and <= 10) return Rgb(188, 166, 128);
        return Rgb(230 * k, 210 * k, 174 * k);
    }

    /// <summary>Goldbrauner, glasierter Deckel mit dunklen Dampfschlitzen.</summary>
    private static Texel FdPieBaked(int x, int y)
    {
        double n = FdN(8811, x, y), v = Value(8812, x, y, 8), k = 1 + n * 0.08;
        if (y % 16 == 8 && x % 16 is >= 5 and <= 10) return Rgb(96, 52, 22);
        if (x % 8 == 3 && y % 8 == 3) return Rgb(150, 90, 38);
        if (v > 0.45) return Rgb(240 * k, 188 * k, 102 * k);
        if (v < -0.4) return Rgb(156 * k, 90 * k, 32 * k);
        return Rgb(208 * k, 132 * k, 54 * k);
    }

    /// <summary>Gerippter Teigrand: senkrechte Riefen, die hellen oben im Licht.</summary>
    private static Texel FdPieSide(int x, int y)
    {
        double n = FdN(8821, x, y) * 0.08;
        return x % 4 < 2 ? Rgb(218 * (1 + n), 148 * (1 + n), 68 * (1 + n)) : Rgb(162 * (1 + n), 96 * (1 + n), 34 * (1 + n));
    }

    /// <summary>Schnitt durch eine Pastete: goldene Kruste, darin eine braune Füllung mit hellen Gemüsestückchen und roten Beeren.</summary>
    private static Texel FdPieCut(int x, int y)
    {
        int r = y % 8;
        double n = FdN(8831, x, y) * 0.10;
        if (r < 2) return Rgb(204 * (1 + n), 138 * (1 + n), 62 * (1 + n));
        if (r == 2) return Rgb(150 * (1 + n), 96 * (1 + n), 40 * (1 + n));
        double h = FdU(8832, x, y);
        if (h < 0.07) return Rgb(214, 170, 78);
        if (h < 0.12) return Rgb(176, 58, 46);
        return Rgb(128 * (1 + n), 70 * (1 + n), 44 * (1 + n));
    }

    // ---------------- Kuchen ----------------

    private static Texel FdCakeRaw(int x, int y)
    {
        double k = 1 + FdN(8841, x, y) * 0.025 + Value(8842, x, y, 8) * 0.06;
        if (FdU(8843, x, y) < 0.025) return Rgb(252, 244, 210);
        return Rgb(242 * k, 224 * k, 158 * k);
    }

    private static Texel FdCakeSide(int x, int y)
    {
        double k = 1 + FdN(8851, x, y) * 0.07 + Value(8852, x, y, 8) * 0.05;
        if (FdU(8853, x, y) < 0.10) return Rgb(192, 136, 62);
        return Rgb(228 * k, 178 * k, 98 * k);
    }

    /// <summary>Oberseite: goldbrauner Teig mit Puderzucker und eingebackenen roten Beeren.</summary>
    private static Texel FdCakeTop(int x, int y)
    {
        var c = Cells(8861, x + 0.5, y + 0.5, 8);
        double n = FdN(8862, x, y), k = 1 + n * 0.06 + Value(8863, x, y, 8) * 0.05;
        if (c.D1 < 2.1 && Hashing.Unit(8864, c.Id, 0, 7) < 0.32)
        {
            if (c.D1 < 0.9 && x % 2 == 0 && y % 2 == 0) return Rgb(250, 150, 150);
            return Rgb(198 * (1 + n * 0.1), 32 * (1 + n * 0.1), 54 * (1 + n * 0.1));
        }
        if (FdU(8865, x, y) < 0.07) return Rgb(252, 240, 212);
        return Rgb(210 * k, 146 * k, 68 * k);
    }

    /// <summary>Schnittfläche des Kuchens: hellgelber Teig mit Poren und ein paar roten Beerenstückchen.</summary>
    private static Texel FdCakeCut(int x, int y)
    {
        var c = Cells(8871, x + 0.5, y + 0.5, 4);
        double k = 1 + FdN(8872, x, y) * 0.04;
        if (FdU(8873, x, y) < 0.02) return Rgb(192, 36, 58);
        if (c.D1 < 0.75 && Hashing.Unit(8874, c.Id, 0, 3) < 0.5) return Rgb(224 * k, 192 * k, 110 * k);
        return Rgb(250 * k, 230 * k, 152 * k);
    }

    private static Texel FdCakeJam(int x, int y)
    {
        double k = 1 + FdN(8881, x, y) * 0.08 + Value(8882, x, y, 4) * 0.10;
        if (Value(8883, x, y, 8) > 0.5) return Rgb(214, 78, 92);
        return Rgb(182 * k, 32 * k, 58 * k);
    }

    // ---------------- Honig, Milch, Tuch ----------------

    /// <summary>Wabe von vorn: sechseckige Zellen mit Wachswänden, die einen Teil golden offen, einen Teil mit hellem Wachsdeckel verschlossen.</summary>
    private static Texel FdCombFace(int x, int y)
    {
        var c = Cells(8901, x + 0.5, y + 0.5, 8);
        double n = FdN(8902, x, y) * 0.06;
        double wall = c.D2 - c.D1;
        if (wall < 1.2) return Rgb(206 * (1 + n), 150 * (1 + n), 50 * (1 + n));
        if (Hashing.Unit(8903, c.Id, 0, 7) < 0.25) return wall < 2.0 ? Rgb(236 * (1 + n), 204 * (1 + n), 124 * (1 + n)) : Rgb(250 * (1 + n), 232 * (1 + n), 164 * (1 + n));
        if (c.D1 < 1.8 && x % 2 == 0 && y % 2 == 0) return Rgb(255, 220, 104);
        return Rgb(232 * (1 + n), 148 * (1 + n), 20 * (1 + n));
    }

    /// <summary>Schnittrand der Wabe: hellgelbes Wachs mit dunkleren Zickzacklinien.</summary>
    private static Texel FdCombEdge(int x, int y)
    {
        double n = FdN(8911, x, y) * 0.08;
        double k = x % 4 < 2 ? 1 : 0.90;
        if ((x + y) % 7 == 0) k *= 0.82;
        return Rgb(236 * k * (1 + n), 198 * k * (1 + n), 108 * k * (1 + n));
    }

    private static Texel FdHoneyDrip(int x, int y)
    {
        double k = 1 + FdN(8921, x, y) * 0.06;
        if (x % 8 == 2 && y % 8 < 3) return Rgb(255, 232, 142);
        return Rgb(238 * k, 168 * k, 32 * k);
    }

    /// <summary>Quark: weiß, körnig, kleine helle Krümel in dunkleren Fugen.</summary>
    private static Texel FdCurd(int x, int y)
    {
        var c = Cells(8931, x + 0.5, y + 0.5, 4);
        double k = 1 + FdN(8932, x, y) * 0.02;
        if (c.D1 < 1.2) return Rgb(255 * k, 254 * k, 248 * k);
        return Rgb(238 * k, 235 * k, 222 * k);
    }

    /// <summary>Frischer Käse: blass wie Sahne, feucht und fest; das Gewebe des Tuchs hat sich fein eingedrückt, dazu ein paar weiche Falten.</summary>
    private static Texel FdCheeseFresh(int x, int y)
    {
        double k = 1 + (((x >> 1) + (y >> 1) & 1) == 0 ? 0.012 : -0.014) + FdN(8941, x, y) * 0.02;
        double fold = System.Math.Abs(Value(8942, x, y, 16)); // wo der Verlauf durch null geht, lag eine Falte
        if (fold < 0.05) return Rgb(222 * k, 206 * k, 160 * k);
        if (fold < 0.11) return Rgb(236 * k, 222 * k, 180 * k);
        return Value(8943, x, y, 8) > 0.3 ? Rgb(242 * k, 228 * k, 184 * k) : Rgb(247 * k, 236 * k, 200 * k);
    }
}
