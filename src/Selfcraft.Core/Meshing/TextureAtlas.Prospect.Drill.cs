using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Handbohrer (Eisenzeit): Kacheln 0–9 ihres Bereichs
public static partial class TextureAtlas
{
    private static Texel? DrillTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9760 + k * 37;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Prospecting.DrillWood: // Eschenstangen: Maserung längs, ein paar dunkle Risse
            {
                double grain = Value(seed, x, y * 0.125, 16) * 16 + Value(seed + 1, x, y * 0.25, 4) * 9;
                double crack = Value(seed + 2, x, y * 0.125, 8) > 0.72 ? -26 : 0;
                return Tone((150, 116, 76), grain + crack + n * 5);
            }
            case Prospecting.DrillWoodEnd: // Stirnholz mit Jahresringen
            {
                double r = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16));
                return Tone((176, 140, 94), System.Math.Sin(r * 1.5) * 12 + n * 6 - r * 0.8);
            }
            case Prospecting.DrillIron: // geschmiedet: dunkel, mit flachen Hammerspuren
            {
                var c = Cells(seed, x, y, 8);
                return Tone((74, 74, 78), (Hashing.Unit(seed, c.Id, 0, 2) - 0.5) * 20 + (c.Cx - x + c.Cy - y) * 1.6 + n * 4);
            }
            case Prospecting.DrillBright: // blank gescheuert, feine Riefen rundum
                return Tone((146, 148, 154), Value(seed, x * 0.125, y, 4) * 16 + ((py & 3) == 0 ? -12 : 0) + n * 5);
            case Prospecting.DrillRope: // gedrehtes Seil, die Litzen schräg
            {
                int m = Wrap(px + py * 2, 8);
                return Tone((178, 146, 92), (m < 2 ? -44 : m < 4 ? 4 : m < 6 ? 18 : -8) + n * 8);
            }
            case Prospecting.DrillSteel: // Stahl: heller und bläulich, glatt
                return Tone((112, 122, 138), Fbm(seed, x, y, 8) * 9 + System.Math.Sin((x + y) * System.Math.PI / 8) * 7 + n * 3);
            case Prospecting.DrillTray: // Fichtenbretter der Kernkiste, die Maserung liegt waagerecht
                return Tone((186, 150, 100), Value(seed, x * 0.125, y, 8) * 13 + Value(seed + 1, x * 0.25, y, 2) * 7 + n * 4);
            case Prospecting.DrillGrip: // Griff: dunkel und glatt von den Händen
                return Tone((116, 78, 46), Value(seed, x * 0.125, y, 8) * 12 + System.Math.Sin(y * System.Math.PI / 8) * 8 + n * 3);
            case Prospecting.DrillMud: // Bohrschlamm: feuchte Krümel, darin Splitter vom Fels
                return Hashing.Unit(seed, px / 2, py / 2, 3) < 0.1 ? Tone((142, 136, 126), n * 10)
                    : Tone((88, 68, 50), Fbm(seed, x, y, 4) * 16 + n * 9);
            case Prospecting.DrillThread: // Gewinde: Gang an Gang
                return Tone((132, 132, 136), (Wrap(py + px / 8, 4) < 2 ? 26 : -40) + n * 5);
            default:
                return null;
        }
    }
}
