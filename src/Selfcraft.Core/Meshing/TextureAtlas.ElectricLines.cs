using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Werkstoffe von Kabeln, Schalter, Durchführung, Akku und Lampen. Die Stränge laufen in alle Richtungen über dieselbe Kachel, deshalb sind
/// Draht, Gewebe und Mantel in beiden Achsen gleich gemustert (Schrägen statt Längsstreifen).
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? ElectricLineTexel(int k, int px, int py)
    {
        int tile = BlockRegistry.TileElectric0 + k, seed = tile * 211;
        double x = px + 0.5, y = py + 0.5, n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        if (tile == Electrics.TileCopperWire)
        {
            // verdrillte Litze: schräge Drähte, blank mit etwas brauner Haut
            int twist = (px + py) & 3;
            double light = Fbm(seed, x, y, 8) * 10 + n * 4 + (twist == 0 ? 30 : twist == 1 ? 8 : twist == 2 ? -20 : -4);
            return Rgb(212 + light, 122 + light * 0.85, 66 + light * 0.6);
        }
        if (tile == Electrics.TileCloth)
        {
            // gewachstes Leinen, über Kreuz geflochten, mit einem umlaufenden dunkelroten Kennfaden; helles Garn, damit es sich von Brettern abhebt
            int a = (px + py) & 31, b = (px - py) & 31;
            bool over = ((a >> 2) + (b >> 2) & 1) == 0; // welcher der beiden schrägen Fäden obenauf liegt
            int across = over ? a & 3 : b & 3;
            double light = (over ? 6 : -8) + (across is 0 ? -18 : across is 3 ? -8 : 6) + Fbm(seed, x, y, 8) * 8 + n * 4;
            if ((a & 15) < 3) return Rgb(146 + light, 40 + light * 0.6, 36 + light * 0.5);
            return Rgb(216 + light, 194 + light * 0.95, 146 + light * 0.8);
        }
        if (tile == Electrics.TileSheath)
        {
            // schwarzer Mantel: matt, mit feinem Schimmer und Schrammen
            double light = Fbm(seed, x, y, 8) * 7 + n * 3 + System.Math.Sin((x + y) * System.Math.PI / 8) * 5;
            if (Hashing.Unit(seed, px / 2, py / 2, 5) < 0.03) light += 16;
            return Rgb(42 + light, 42 + light, 47 + light);
        }
        if (tile == Electrics.TileBrass)
        {
            double light = Fbm(seed, x, y, 8) * 10 + n * 4 + System.Math.Sin((x - y) * System.Math.PI / 8) * 14 + (Hashing.Unit(seed, px / 3, py, 3) - 0.5) * 8;
            if (Fbm(seed + 9, x, y, 8) > 0.5) light -= 18; // angelaufene Stellen
            return Rgb(212 + light, 168 + light * 0.95, 76 + light * 0.6);
        }
        if (tile == Electrics.TileCeramic)
        {
            // glasierte Keramik: gebrochenes Weiß, Glanzbahn, feine Haarrisse
            var cell = Cells(seed, x, y, 16);
            double light = Fbm(seed, x, y, 16) * 7 + n * 2 + ((px + py) % 16 is 3 or 4 ? 12 : 0);
            if (cell.D2 - cell.D1 < 0.5) light -= 10;
            return Rgb(232 + light, 227 + light, 212 + light);
        }
        if (tile == Electrics.TileGlassOff)
        {
            // klares Glas: kühles Grau, zwei schräge Glanzstreifen und der dunkle Glühfaden dahinter
            double light = Value(seed, x, y, 8) * 7 + n * 2;
            int d = (px + py) & 15;
            if (d is 5 or 6) light += 44;
            else if (d == 8) light += 22;
            if (((px + 1) & 7) is 2 or 5 && (py & 7) is >= 2 and <= 5 || (py & 7) == 2 && ((px + 1) & 7) is 3 or 4) light -= 30;
            return Rgb(150 + light, 168 + light, 172 + light);
        }
        if (tile == Electrics.TileGlassOn)
        {
            // der Faden brennt: weißgelb, zum Rand der Windungen hin etwas goldener
            double d = System.Math.Min(System.Math.Abs((px & 7) - 3.5), System.Math.Abs((py & 7) - 3.5));
            return Rgb(255, 252 - d * 4 + n * 2, 226 - d * 14 + n * 4);
        }
        if (tile == Electrics.TileBatteryCase)
        {
            // gebeizte Bretter, liegend, mit Maserung, Fugen und Firnisglanz
            int board = py >> 3, row = py & 7;
            double wave = Value(seed + board, x, y, 16) * 2.2 + Value(seed + 7, x, y, 8);
            double grain = System.Math.Sin((row + wave) * 1.9 + board * 2.3) * 9 + (Hashing.Unit(seed, px / 5, py, 4) - 0.5) * 10;
            double light = grain + n * 4 + (Hashing.Unit(seed, board, 0, 6) - 0.5) * 18 + (row == 1 ? 10 : 0) - (row == 0 ? 34 : row == 7 ? 10 : 0);
            return Rgb(118 + light, 74 + light * 0.8, 42 + light * 0.6);
        }
        if (tile == Electrics.TileCellOff || tile == Electrics.TileCellOn)
        {
            // Glaslinse: dunkelgrün, oder hell; die Lampen sind nur wenige Bildpunkte groß, deshalb kaum Zeichnung
            double gloss = (px + py) % 6 == 0 ? 1 : 0;
            return tile == Electrics.TileCellOn ? Rgb(176 + gloss * 50 + n * 4, 255, 120 + gloss * 60 + n * 6) : Rgb(30 + gloss * 34 + n * 3, 54 + gloss * 40 + n * 4, 40 + gloss * 34 + n * 3);
        }
        if (tile == Electrics.TileDuctBrick) return DuctBrick(seed, px, py, n);
        if (tile == Electrics.TileShade || tile == Electrics.TileShadeOn)
        {
            // Stoffschirm in senkrechten Falten; leuchtend ist er auf Höhe des Kolbens am hellsten
            int fold = px & 3;
            double pleat = fold == 0 ? -26 : fold == 1 ? -4 : fold == 2 ? 14 : 4, weave = ((px + py) & 1) * 5 + n * 4 + Fbm(seed, x, y, 8) * 6;
            if (tile == Electrics.TileShade) return Rgb(206 + pleat + weave, 184 + pleat + weave, 142 + pleat * 0.9 + weave);
            double near = System.Math.Max(0, 1 - System.Math.Abs(y - 12) / 13);
            return Rgb(250 + near * 5, 196 + near * 44 + pleat * 0.8 + weave * 0.6, 116 + near * 72 + pleat + weave * 0.6);
        }
        return null;
    }

    /// <summary>
    /// Durchführung: das Mauerwerk der Ziegelmauer, in der Mitte eine Keramikhülse mit Schraubring und dunklem Loch. Licht von links oben.
    /// </summary>
    private static Texel DuctBrick(int seed, int px, int py, double n)
    {
        double dx = px + 0.5 - 16, dy = py + 0.5 - 16, d = System.Math.Sqrt(dx * dx + dy * dy), lit = -(dx + dy);
        if (d < 3.3) return Rgb(24 + n * 3 + System.Math.Max(0, -lit) * 3, 22 + n * 3 + System.Math.Max(0, -lit) * 3, 24 + n * 3);
        if (d < 7.4)
        {
            double light = lit * (d < 4.6 ? -5 : 3.2) + n * 3 + (d is > 4.6 and < 5.4 ? -22 : 0);
            return Rgb(226 + light, 220 + light, 204 + light);
        }
        var wall = Drawn(BlockRegistry.TileBrickWall, px, py);
        double shade = d < 8.6 ? lit > 0 ? 0.72 : 0.5 : d < 9.8 && lit < 0 ? 0.76 : 1; // Fuge um die Hülse, ihr Schatten unten rechts
        return Rgb(wall.R * shade, wall.G * shade, wall.B * shade);
    }
}
