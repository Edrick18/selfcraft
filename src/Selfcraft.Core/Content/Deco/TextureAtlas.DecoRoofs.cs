using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Deko: die Kacheln der Deckungen (<see cref="DecoRoofTiles"/>). Wie bei allen Deckungen läuft die Schräge von oben nach unten.</summary>
public static partial class TextureAtlas
{
    internal static Texel DecoRoofTexel(int k, int x, int y)
    {
        switch (k)
        {
            case DecoRoofTiles.Culm: return BambooCulm(x, y, 1);
            case DecoRoofTiles.CulmEnd: return BambooCulmEnd(x, y);
            case DecoRoofTiles.CulmUnder: return BambooCulm(x, y, 0.6);
            case DecoRoofTiles.AgedStraw: return AgedThatch(x, y);
            case DecoRoofTiles.AgedEnds: return Weathered(ThatchEnds(x, y), 0.8);
            case DecoRoofTiles.AgedFringe: return Weathered(ThatchFringe(x, y), 0.82);
            case DecoRoofTiles.AgedUnder: return Thatch(x, y, (112, 102, 80), 0.8);
        }
        var c = DecoRoofTiles.Colors[k / DecoRoofTiles.PerColor];
        int part = k % DecoRoofTiles.PerColor;
        double grain = 1 + Fbm(9500 + k / DecoRoofTiles.PerColor, x + 0.5, y + 0.5, 8) * 0.14 + (Hashing.Unit(9510, x, y, 1) - 0.5) * 0.12;
        Texel t = part switch
        {
            DecoRoofTiles.Edge => MfMul(((int)(c.R * 0.71), (int)(c.G * 0.72), (int)(c.B * 0.73)), grain + (Hashing.Unit(9511, x, y, 1) - 0.5) * 0.05),
            DecoRoofTiles.Under => TilesFromBelow(x, y, c),
            DecoRoofTiles.Cap => MfMul(((int)(c.R * 0.95), (int)(c.G * 0.96), (int)(c.B * 0.97)), grain),
            _ => RoofTile(x, y, part, c),
        };
        // Feuerton trägt dunkle Eisenflecken, so sieht er nicht wie cremefarbener Ziegel aus
        if (k / DecoRoofTiles.PerColor == 3 && part != DecoRoofTiles.Under && Hashing.Unit(9512, x, y, 2) < 0.045) t = Rgb(t.R * 0.66, t.G * 0.62, t.B * 0.58);
        return t;
    }

    /// <summary>Getrocknetes Bambusrohr, vier nebeneinander: rund schattiert, mit Fasern und Knoten an wechselnden Stellen.</summary>
    private static Texel BambooCulm(int x, int y, double light)
    {
        int culm = x / 8, col = x % 8;
        double[] round = [0.62, 0.82, 1.02, 1.16, 1.11, 0.98, 0.84, 0.66];
        double green = Hashing.Unit(9520, culm, 0, 1), tone = (Hashing.Unit(9521, culm, 0, 2) - 0.5) * 20 + (Hashing.Unit(9522, x, y / 5, 3) - 0.5) * 12
            + Value(9523, x + 0.5, (y + 0.5) * 0.4, 8) * 8 + (Hashing.Unit(9524, x, y, 4) - 0.5) * 6;
        double r = 192 + (156 - 192) * green * 0.6 + tone, g = 168 + (164 - 168) * green * 0.6 + tone, b = 100 + (92 - 100) * green * 0.6 + tone * 0.6;
        int node = (y + (int)(Hashing.Unit(9525, culm, 0, 5) * 16)) % 16;
        double shade = round[col] * light * (node == 0 ? 0.6 : node == 1 ? 1.22 : node == 15 ? 0.86 : 1);
        if (node == 0 && col is > 0 and < 7) return Rgb(92 * light, 68 * light, 38 * light);
        if (Hashing.Unit(9526, x, y, 6) < 0.015) shade *= 0.7; // dunkle Flecken im Alter
        return Rgb(r * shade, g * shade, b * shade);
    }

    /// <summary>Schnittfläche eines Rohrs an der Traufe: heller Ring um die dunkle Höhlung (Mitte bei Zeile 24).</summary>
    private static Texel BambooCulmEnd(int x, int y)
    {
        double dx = x + 0.5 - 16, dy = y + 0.5 - 24, d = System.Math.Sqrt(dx * dx + dy * dy), v = (Hashing.Unit(9527, x, y, 1) - 0.5) * 16;
        if (d < 5.5) return Rgb(72 + v, 52 + v * 0.8, 30 + v * 0.6);
        if (d < 7) return Rgb(148 + v, 118 + v, 70 + v * 0.7);
        if (d < 11.5) return Rgb(214 + v, 192 + v, 132 + v * 0.8);
        return Rgb(158 + v, 138 + v, 78 + v * 0.7);
    }

    /// <summary>Stroh, das Jahre im Wetter lag: ausgeblichen grau mit Moospolstern.</summary>
    private static Texel AgedThatch(int x, int y)
    {
        var c = Thatch(x, y, (128, 118, 96), 1);
        double moss = Fbm(9530, x + 0.5, y + 0.5, 8);
        if (moss < 0.1 || Hashing.Unit(9531, x, y, 1) > 0.35 + moss * 1.6) return c;
        double v = (Hashing.Unit(9532, x, y, 2) - 0.5) * 30 + (c.R - 118) * 0.25;
        return Rgb(84 + v, 102 + v, 56 + v * 0.7);
    }

    /// <summary>Dieselbe Form, ergraut und dunkler; was durchsichtig ist, bleibt es.</summary>
    private static Texel Weathered(Texel c, double light)
    {
        double mean = (c.R + c.G + c.B) / 3.0;
        return ((byte)((c.R + (mean - c.R) * 0.65) * light), (byte)((c.G + (mean - c.G) * 0.65) * light), (byte)((c.B + (mean * 0.94 - c.B) * 0.65) * light), c.A);
    }
}
