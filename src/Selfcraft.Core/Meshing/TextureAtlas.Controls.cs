using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Gruppe „Steuerungen“: 0–39 Oberflächen, ab 40 Symbole (nur, wo das aus dem Modell gezeichnete nicht reicht). 32er-Raster, ein
/// Blockpixel sind zwei Bildpunkte. Was im Fenster des Steuerkastens sitzt, hat seine Mitte bei Bildpunkt (16 | 11,6)
/// (<see cref="Models.SensorHeight"/>) und ist links und rechts gleich, damit es nach jeder Drehung des Blocks richtig steht.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? ControlsTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9400 + k * 197;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        double dx = System.Math.Abs(x - 16), dy = y - (16 - Models.SensorHeight) * 2, d = System.Math.Sqrt(dx * dx + dy * dy);
        switch (k)
        {
            case Controls.TileCase: // Hammerschlaglack, graugrün: helle Buckel, dunkle Täler
            {
                var cell = Cells(seed, x, y, 4);
                return Tone((92, 112, 102), (cell.D2 - cell.D1) * 7 - 11 + n * 2 + Fbm(seed, x, y, 16) * 6);
            }
            case Controls.TileRim: // gebürsteter dunkler Stahl
                return Tone((74, 78, 84), Value(seed, x * 0.25, y, 4) * 14 + n * 4 + (py % 8 == 0 ? 10 : 0));
            case Controls.TilePanel: // Tafel hinter dem Fenster: fast schwarzer Kräusellack mit feiner heller Linie am Rand
            {
                bool line = System.Math.Abs(dx - 6.5) < 0.6 && System.Math.Abs(dy) < 5 || System.Math.Abs(System.Math.Abs(dy) - 4.4) < 0.6 && dx < 7;
                return line ? Tone((122, 132, 118), n * 6) : Tone((32, 38, 38), Fbm(seed, x, y, 4) * 12 + n * 5);
            }
            case Controls.TileLampOff: // Meldeglas, dunkelgrün
                return Tone((30, 62, 44), n * 4 + ((px + py) % 5 == 0 ? 24 : 0) + Fbm(seed, x, y, 4) * 10);
            case Controls.TileLampOn:
                return Tone((150, 255, 140), n * 4 + ((px + py) % 5 == 0 ? 70 : 0) + Fbm(seed, x, y, 4) * 14);
            case Controls.TileFlagOff: // Email, ziegelrot
                return Tone((158, 54, 42), Fbm(seed, x, y, 8) * 9 + n * 3 + (Hashing.Unit(seed, px, py, 6) < 0.03 ? -40 : 0));
            case Controls.TileFlagOn: // Email, grün
                return Tone((44, 132, 76), Fbm(seed, x, y, 8) * 9 + n * 3 + (Hashing.Unit(seed, px, py, 6) < 0.03 ? -36 : 0));
            case Controls.TilePhoto: // Fotozelle: rotbraune Schicht, darüber die Goldkämme, die von oben und unten ineinandergreifen
            {
                int row = (int)System.Math.Floor(dy + 100) % 4;
                bool comb = dx < 3.4 && row is 0 || dx is > 3.2 and < 4.2;
                return comb ? Tone((226, 186, 92), n * 10) : Tone((146, 62, 40), Fbm(seed, x, y, 4) * 10 + n * 5);
            }
            case Controls.TileDrop: // weißes Emailschild mit blauem Tropfen
            {
                // halbe Breite Zeile für Zeile: oben spitz und hell, unten rund und dunkel
                int row = (int)System.Math.Round(dy + 3.1);
                int w = row switch { 0 or 1 => 1, 2 or 6 => 2, >= 3 and <= 5 => 3, _ => 0 };
                if (dx < w) return Tone((44, 112, 186), n * 4 + 26 - row * 8);
                return dx > 3.7 || System.Math.Abs(dy) > 4.2 ? Tone((70, 96, 116), n * 5) : Tone((230, 232, 226), n * 3);
            }
            case Controls.TileScale: // Skala: Striche zu beiden Seiten der Röhre, jeder dritte lang
            {
                int row = (int)System.Math.Floor(dy + 60);
                bool tick = row % 2 == 0 && dx > 1.6 && dx < (row % 6 == 0 ? 3.8 : 2.8);
                return tick ? Tone((62, 50, 44), n * 6) : Tone((238, 228, 200), n * 4 + Fbm(seed, x, y, 8) * 5);
            }
            case Controls.TileMercury: // gefärbter Weingeist in Glas
                return Tone((198, 34, 30), n * 5 + (dx < 0.6 ? 46 : 0));
            case Controls.TileDigits: // Walze: cremeweiß, zu den Rändern oben und unten dunkler, weil sie rund ist
                return Tone((236, 228, 206), n * 3 - dy * dy * 4.2);
            case Controls.TileClock: // Zifferblatt mit zwölf Strichen
            {
                double turn = System.Math.Atan2(dx, -dy) * 6 / System.Math.PI; // 0 oben, 6 unten: Stunden
                double off = System.Math.Abs(turn - System.Math.Round(turn)) * System.Math.PI / 6 * d;
                return d is > 2.9 and < 4.1 && off < 0.5 ? Tone((48, 44, 46), n * 5) : Tone((240, 238, 226), n * 3 - d * 1.4);
            }
            case Controls.TileDome: // milchige Linse aus lauter kleinen Feldern
            {
                bool seam = (int)(dx * 10) % 20 < 5 || (int)(System.Math.Abs(dy) * 10) % 20 < 5;
                return Tone((224, 230, 236), n * 3 + (seam ? -34 : 8) - d * 2);
            }
            case Controls.TileGlass: // leeres Glasrohr
                return Tone((186, 206, 208), n * 4 + (dx < 0.6 ? 44 : 0));
            case Controls.TileCast: // blau gestrichener Guss, an den Kanten blank gestoßen
            {
                double light = Fbm(seed, x, y, 8) * 10 + n * 4;
                if (Hashing.Unit(seed, px / 2, py / 2, 6) < 0.035) return Tone((138, 142, 148), light);
                return Tone((44, 82, 122), light + (py % 8 == 0 ? 14 : 0));
            }
            case Controls.TileHead: // gedrehtes Messing: feine Rillen
                return Tone((206, 164, 78), (py % 3 == 0 ? -22 : 8) + (px % 3 == 0 ? -10 : 3) + Fbm(seed, x, y, 8) * 12 + n * 5);
            case Controls.TileNozzle: // Düse aus dunkler Bronze
                return Tone((104, 74, 48), Fbm(seed, x, y, 4) * 14 + n * 7 + (px % 4 == 0 ? 18 : 0));
            case Controls.TileRime: // Reif: weiße Nadeln auf Eis
            {
                var cell = Cells(seed, x, y, 4);
                return Tone((206, 226, 240), (cell.D2 - cell.D1 < 0.7 ? 34 : -12) + n * 9);
            }
            default:
                return null;
        }
    }
}
