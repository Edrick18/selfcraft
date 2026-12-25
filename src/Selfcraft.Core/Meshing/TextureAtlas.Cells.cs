using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Gruppe „Denkendes Lager“ (32er-Raster): 0–39 Oberflächen, ab 40 Symbole (nur, wo das aus dem Modell gezeichnete nicht
/// reicht; hier keines). Die Kacheln liegen nach Blockpixeln auf den Modellen, zwei Bildpunkte je Blockpixel; Muster sind deshalb
/// gespiegelt und um 16 verschoben gleich, damit sie nach jeder Drehung des Blocks stimmen.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? CellsTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9100 + k * 173;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Models.ClShell: // Gehäuse: pulverbeschichtetes Blech, graublau, feiner Orangenhaut-Glanz
                return Tone((128, 144, 156), Fbm(seed, x, y, 8) * 6 + n * 3.5 + (Hashing.Unit(seed, px, py, 5) < 0.05 ? 9 : 0));
            case Models.ClDark: // Rahmen und Schächte: Graphit, matt
                return Tone((52, 57, 66), Fbm(seed, x, y, 8) * 5 + n * 3);
            case Models.ClCell: // Speicherzelle: petrolblauer Kunststoff mit feinen Griffrillen
            {
                double rib = (px & 3) switch { 0 => -15, 1 => 7, _ => 0 };
                return Tone((34, 104, 116), rib + n * 2.5 + Fbm(seed, x, y, 8) * 5);
            }
            case Models.ClLabel: // Beschriftung: helles Schild mit Strichen wie ein Strichcode
            {
                bool bar = Hashing.Unit(seed, px >> 1, 0, 2) < 0.4 && (py & 7) is > 0 and < 6;
                return bar ? Tone((58, 62, 70), n * 4) : Tone((226, 226, 214), n * 3);
            }
            case Models.ClContacts: // Goldkontakte nebeneinander auf dunklem Träger
                return (px & 3) is 1 or 2 ? Tone((226, 178, 66), n * 6 + ((px & 3) == 1 ? 16 : -6)) : Tone((30, 66, 48), n * 3);
            case Models.ClLampOff:
                return Tone((44, 58, 60), n * 3 + ((px + py) % 8 < 2 ? 14 : 0));
            case Models.ClLampOn: // Füllstand: grün
                return Tone((104, 242, 138), n * 4 + ((px + py) % 8 < 2 ? 40 : 0));
            case Models.ClLampFull: // Zelle voll: rot
                return Tone((255, 92, 62), n * 4 + ((px + py) % 8 < 2 ? 46 : 0));
            case Models.ClScreenOff:
                return Tone((28, 36, 44), n * 2 + ((px + py) % 16 < 2 ? 10 : 0));
            case Models.ClScreenOn: // Anzeige: Liste mit hellen Kästchen und Zeilen verschiedener Länge
            {
                int row = py >> 2, m = py & 3, col = px & 15;
                if (m == 0) return Tone((12, 44, 56), n * 3);
                if (col is >= 1 and <= 3 && m <= 3) return Tone((112, 226, 214), n * 5);
                int length = 5 + (int)(Hashing.Unit(seed, row, px >> 4, 4) * 7);
                return m == 2 && col >= 5 && col < 5 + length ? Tone((168, 240, 226), n * 5) : Tone((12, 44, 56), n * 3);
            }
            case Models.ClVent: // Lüftungsschlitze, waagerecht: dunkler Spalt, unten heller Grat
                return (py & 3) switch
                {
                    0 or 1 => Tone((22, 25, 30), n * 2),
                    2 => Tone((150, 164, 174), n * 4),
                    _ => Tone((112, 126, 136), n * 4),
                };
            case Models.ClGrid: // Werkplatte: geschliffener Stahl mit dem Raster 3 × 3 (Linien bei 3, 6⅓, 9⅔ und 13 Blockpixeln)
            {
                double light = Value(seed, 0.5, y, 4) * 9 + n * 4;
                foreach (double at in (double[])[6, 12.67, 19.33, 26])
                    if (System.Math.Abs(x - at) < 0.75 || System.Math.Abs(y - at) < 0.75) return Tone((58, 66, 74), n * 3);
                return Tone((164, 170, 174), light);
            }
            case Models.ClHazard: // Warnstreifen, schräg gelb und schwarz
                return ((px + py) & 7) < 4 ? Tone((236, 184, 42), n * 5) : Tone((38, 36, 36), n * 3);
            case Models.ClRack: // Zahnstange: blanker Stahl mit Zahnlücken quer
                return (px & 3) == 0 || (py & 3) == 0 ? Tone((74, 80, 88), n * 4) : Tone((186, 192, 198), n * 5 + ((px & 3) == 1 ? 14 : 0));
            case Models.ClHead: // Werkzeugkopf: orangefarbener Lack
                return Tone((222, 112, 34), Fbm(seed, x, y, 8) * 7 + n * 4);
            case Models.ClKeys: // Tastenfeld: helle Tasten auf dunkler Matte
            {
                bool key = (px & 3) != 0 && (py & 3) != 0;
                return key ? Tone((206, 212, 214), n * 4 + ((py & 3) == 1 ? 12 : -4)) : Tone((40, 44, 52), n * 3);
            }
            case Models.ClGrip: // Griffschale: gelbes Gummi mit Noppen
                return Tone((232, 176, 48), ((px & 3) is 1 or 2 && (py & 3) is 1 or 2 ? 12 : -14) + n * 4);
            default:
                return null;
        }
    }
}
