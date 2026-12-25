using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Schöpfrad und Pochwerk: Kacheln 0–9 ihres Bereichs
public static partial class TextureAtlas
{
    private static Texel? DraftWorksTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9640 + k * 37;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Draft.WorksBronze: // gehämmert: flache Dellen, an ihren Rändern hell, vereinzelt grüne Patina
            {
                double dent = Value(seed, x, y, 4), patina = Fbm(seed + 1, x, y, 16);
                if (patina > 0.42) return Tone((128, 126, 78), dent * 13 + n * 6);
                return Tone((170, 118, 54), dent * 22 + Value(seed + 2, x, y, 16) * 11 + n * 6);
            }
            case Draft.WorksClay: // gebrannter Ton mit Drehrillen, zum Rand der Kachel hin etwas verrußt
            {
                double ridge = (py & 3) == 0 ? -13 : (py & 3) == 1 ? 6 : 0;
                double stain = Fbm(seed + 1, x, y, 16) > 0.36 ? -16 : 0;
                return Tone((154, 100, 74), ridge + stain + Value(seed, x, y, 8) * 12 + n * 6);
            }
            case Draft.WorksClayDark: // im Topf ist es dunkel und nass
                return Tone((58, 32, 24), Value(seed, x, y, 8) * 6 + n * 4);
            case Draft.WorksWetWood: // Bretter, die ständig nass sind: dunkler, mit etwas Grün in den Fugen
            {
                var wood = Timber32(9751, px, py, (118, 86, 56));
                double moss = Fbm(seed + 1, x, y, 16);
                return moss > 0.5 ? Tone((86, 88, 52), n * 7 + Value(seed, x, y, 4) * 9) : wood;
            }
            case Draft.WorksButt: // Kopf der Stempel: ausgefranstes Hirnholz, vom Schlagen zerfasert
            {
                double d = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16)) + Value(seed, x, y, 8) * 1.4;
                return Tone(d % 3.2 < 1.2 ? (126, 92, 58) : (170, 132, 88), n * 12);
            }
            case Draft.WorksLeather: // dickes, gefettetes Leder: speckig, an den Kanten dunkel
                return (py & 15) is 0 or 15 ? Tone((58, 36, 22), n * 5) : Tone((98, 62, 36), Fbm(seed, x, y, 8) * 15 + n * 5);
            case Draft.WorksRubble: // Grus im Trog: Körner in drei Größen, einzelne glitzern
            {
                double grain = Value(seed, x, y, 4), fine = Hashing.Unit(seed + 3, px / 2, py / 2, 0);
                if (Hashing.Unit(seed + 4, px, py, 0) > 0.985) return Tone((206, 204, 190), n * 8);
                return Tone((112, 104, 94), grain * 30 + (fine - 0.5) * 44 + n * 8);
            }
            case Draft.WorksWater: // Wasserstrahl aus den Töpfen: hell, mit Schlieren in Fallrichtung
                return Tone((150, 190, 206), Value(seed, x, y, 4) * 30 + n * 8);
            case Draft.WorksPost:
                return Timber32(9771, py, px, (112, 78, 48));
            case Draft.WorksBeech:
                return Timber32(9791, py, px, (196, 154, 106));
            default:
                return null;
        }
    }
}
