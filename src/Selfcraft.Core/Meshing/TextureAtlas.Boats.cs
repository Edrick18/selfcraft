using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Boote“: 0–39 Oberflächen (<see cref="BoatTiles"/>), ab 40 Symbole (nur, wo das aus dem Modell gezeichnete nicht reicht).</summary>
public static partial class TextureAtlas
{
    private static Texel? BoatsTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 12600 + k * 191;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case BoatTiles.Bark: return BoatBark(seed, x, y, px, py, n);
            case BoatTiles.LogEnd: return BoatLogEnd(seed, x, y, n);
            case BoatTiles.Cord: // geschlagenes Seil: schräge Kardeele, dazwischen dunkel
            {
                int twist = Wrap(px + py * 2, 8);
                double strand = twist switch { 0 => -46, 1 => -16, 2 => 8, 3 => 20, 4 => 24, 5 => 14, 6 => 2, _ => -14 };
                return Tone((158, 134, 94), strand + n * 9 + Value(seed, x, y, 8) * 8);
            }
            case BoatTiles.Mat: // Schilfmatte: Halme im Wechsel über und unter der Schnur
            {
                bool over = ((px >> 3) + (py >> 2)) % 2 == 0;
                int reed = py & 3;
                double light = (over ? 9 : -9) + (reed == 0 ? -20 : reed == 2 ? 9 : 0) + n * 8 + ((px & 7) == 0 ? -12 : 0)
                    + (Hashing.Unit(seed, px >> 3, py >> 2, 5) - 0.5) * 24;
                return Rgb(162 + light, 148 + light, 98 + light * 0.8);
            }
            case BoatTiles.Clinker: // Lärche, geölt, mit Kupfernieten an der unteren Kante
                return BoatBoard(seed, x, y, px, py, n, (158, 116, 76), 22, rivet: (172, 104, 74), spacing: 8, edge: 0.55);
            case BoatTiles.Floor: // Bodenbretter, vom Barfußlaufen hell geschliffen
                return BoatGrain(seed, x, y, px, py, n, (180, 156, 118), 20, 0.10);
            case BoatTiles.Frame: // Spanten, Kiel, Bänke: dunkle Eiche
                return BoatGrain(seed, x, y, px, py, n, (104, 78, 54), 24, 0.16);
            case BoatTiles.Pitch: // Pech in der Naht: fast schwarz, mit zähen Glanzstellen
            {
                double gloss = Value(seed, x, y * 2, 8) > 0.45 ? 26 : 0;
                return Rgb(36 + gloss + n * 5, 29 + gloss * 0.8 + n * 5, 25 + gloss * 0.7 + n * 4);
            }
            case BoatTiles.Ash: // Esche: Riemen und Rahen, hell und glatt
                return BoatGrain(seed, x, y, px, py, n, (196, 172, 132), 14, 0.04);
            case BoatTiles.Blade: // Blatt mit grünem Rand, das Holz scheint durch
            {
                var wood = BoatGrain(seed, x, y, px, py, n, (192, 166, 124), 14, 0.03);
                double worn = Value(seed + 7, x, y, 8) + n * 0.25;
                return px is >= 20 and < 28 && worn < 0.62 ? Tone((62, 98, 74), n * 7 + Value(seed + 3, x, y, 8) * 10) : wood;
            }
            case BoatTiles.Leather: // Leder um den Schaft: Wickel mit Naht
            {
                double edge = Wrap(px + (py >> 2), 8) == 0 ? -28 : 0, stitch = (px & 7) == 4 && (py & 3) == 1 ? 46 : 0;
                return Tone((98, 66, 46), edge + stitch + n * 8 + Value(seed, x, y, 8) * 14);
            }
            case BoatTiles.Green: // grüner Anstrich der Dollborde; wo er durchgescheuert ist, sitzen eigene Stücke (Models.Worn)
            {
                double fibre = (Hashing.Unit(seed, py, 0, 4) - 0.5) * 16;
                return Tone((62, 98, 74), fibre + n * 5 + Value(seed, x, y, 16) * 8);
            }
            default: return k >= Modern.GroupSurfaces ? BoatsIconTexel(k, px, py) : BoatsTexelMore(k, seed, x, y, px, py, n);
        }
    }

    /// <summary>Holz mit waagerechter Maserung: Jahresringe als wellige Fasern, dazu selten ein Ast (<paramref name="knots"/>: Anteil der Felder).</summary>
    private static Texel BoatGrain(int seed, double x, double y, int px, int py, double n, (int R, int G, int B) wood, double depth, double knots)
    {
        double wave = Value(seed + 1, x, y, 16) * 2.4 + Value(seed + 2, x, y, 32) * 1.6, dark = 0;
        // Äste: Die Faser läuft um sie herum
        for (int c = 0; c < 4; c++)
        {
            if (Hashing.Unit(seed + 11, c, 0, 2) > knots * 4) continue;
            double kx = 4 + Hashing.Unit(seed + 12, c, 0, 2) * 24, ky = 4 + Hashing.Unit(seed + 13, c, 0, 2) * 24;
            double dx = (x - kx) / 1.9, dy = y - ky, d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d < 2.6) dark = System.Math.Max(dark, d < 1.2 ? 1 : 0.55);
            wave += System.Math.Sign(dy) * 2.6 * System.Math.Exp(-d * d / 14);
        }
        int line = Wrap((int)System.Math.Floor((y + wave) * 1.25), 40);
        double fibre = (Hashing.Unit(seed, line, 0, 4) - 0.5) * depth, pore = Hashing.Unit(seed + 6, px >> 2, line, 4) > 0.9 ? -depth * 0.5 : 0;
        double light = fibre + pore + n * 3.5 - dark * 38;
        return Rgb(wood.R + light, wood.G + light * 0.92, wood.B + light * 0.75);
    }

    /// <summary>
    /// Bretter von <see cref="BoatTiles.BoardPixels"/> Pixeln Höhe, jedes in eigenem Ton: oben eine helle Kante, unten Schatten und eine Reihe Nieten.
    /// </summary>
    private static Texel BoatBoard(int seed, double x, double y, int px, int py, double n, (int R, int G, int B) wood, double depth,
        (int R, int G, int B) rivet, int spacing, double edge)
    {
        const int high = BoatTiles.BoardPixels * 2;
        int board = py / high, row = py % high;
        double tone = (Hashing.Unit(seed + 21, board, 0, 3) - 0.5) * 22;
        int at = Wrap(px + board * 3, spacing);
        if (row == 5 && at == 0) return Tone(rivet, 26 + n * 6); // Kopf der Niete, darunter ihr Schatten
        var c = BoatGrain(seed + board * 7, x, y, px, py, n, wood, depth, 0.05);
        double light = tone + (row == 0 ? 20 * edge : row == high - 1 ? -46 * edge : 0) + (row == 6 && at == 0 ? -34 : 0);
        return Rgb(c.R + light, c.G + light * 0.92, c.B + light * 0.8);
    }

    /// <summary>Rinde der Stämme, der Länge nach: tiefe Furchen zwischen Platten, hier und da graugrünes Moos.</summary>
    private static Texel BoatBark(int seed, double x, double y, int px, int py, double n)
    {
        double bend = Value(seed + 1, x, y, 16) * 3 + Value(seed + 2, x, y, 8) * 1.2;
        double strip = (y + bend) / 4;
        int row = Wrap((int)System.Math.Floor(strip), 8);
        double at = strip - System.Math.Floor(strip);
        double across = x / 16 + Hashing.Unit(seed + 3, row, 0, 2);
        double seam = across - System.Math.Floor(across);
        double light = (Hashing.Unit(seed + 4, row, (int)System.Math.Floor(across) & 1, 2) - 0.5) * 30 + n * 9;
        if (at < 0.2) light -= 40;
        else if (at < 0.42) light += 13;
        if (seam < 0.09) light -= 30;
        double moss = Fbm(seed + 5, x, y, 16) + (at < 0.2 ? 0.08 : 0);
        return moss > 0.34 ? Tone((92, 98, 68), light * 0.8) : Tone((100, 80, 62), light);
    }

    /// <summary>Schnittfläche: Jahresringe um die Mitte der Kachel, Splint hell, Kern rötlich, ein Trockenriss.</summary>
    private static Texel BoatLogEnd(int seed, double x, double y, double n)
    {
        double dx = x - 16, dy = y - 16, angle = System.Math.Atan2(dy, dx);
        double r = System.Math.Sqrt(dx * dx + dy * dy) + System.Math.Sin(angle * 3 + 1) * 0.35;
        int ring = (int)System.Math.Floor(r * 1.15);
        double light = (ring % 2 == 0 ? 10 : -16) + (Hashing.Unit(seed, ring, 0, 3) - 0.5) * 12 + n * 6;
        if (System.Math.Abs(angle - 0.7) < 0.35 / System.Math.Max(r, 0.8) && r < 4.2) light -= 62;
        double heart = System.Math.Clamp(1 - r / 4, 0, 1);
        return Rgb(206 + light - heart * 26, 170 + light - heart * 44, 116 + light * 0.8 - heart * 40);
    }
}
