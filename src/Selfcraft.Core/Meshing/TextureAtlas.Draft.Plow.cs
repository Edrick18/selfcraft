using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Pflug: Kacheln 0–9 ihres Bereichs
public static partial class TextureAtlas
{
    private static Texel? PlowTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9840 + k * 37;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case 0: // Eiche, mit dem Beil behauen: Maserung längs, breite flache Schläge
            {
                double chop = System.Math.Floor((y + Value(seed + 1, x, y, 16) * 3) / 6);
                double light = (Hashing.Unit(seed, (int)chop, px / 11, 4) - 0.5) * 18 + Value(seed + 2, x, y * 0.125, 8) * 12;
                return Tone((134, 98, 60), light + (Value(seed + 3, x, y * 0.125, 4) > 0.7 ? -24 : 0) + n * 5);
            }
            case 1: // Stirnholz mit Jahresringen
            {
                double r = System.Math.Sqrt((x - 15) * (x - 15) + (y - 17) * (y - 17));
                return Tone((166, 128, 82), System.Math.Sin(r * 1.4) * 13 + n * 6 - r * 0.9);
            }
            case 2: // Bronze, vorn blank gescheuert, in den Riefen Erde
                return Hashing.Unit(seed + 5, px / 2, py, 3) < 0.05 ? Tone((104, 74, 42), n * 8)
                    : Tone((190, 138, 66), Value(seed, x, y * 0.125, 4) * 20 + Fbm(seed + 1, x, y, 16) * 12 + n * 5);
            case 3: // Bastschnur, Lage an Lage
            {
                int m = Wrap(py + (int)(Value(seed, x, y, 16) * 1.5), 5);
                return Tone((172, 140, 88), (m == 0 ? -52 : m < 3 ? 12 : -8) + (Wrap(px + py, 4) == 0 ? -12 : 0) + n * 8);
            }
            case 4: // Griff: dunkel und glatt von den Händen
                return Tone((104, 70, 42), Value(seed, x, y * 0.125, 8) * 11 + n * 3);
            case 5: // Streichbrett: Maserung waagerecht, unten feuchte Erde
            {
                double mud = Fbm(seed + 2, x, y, 8) * 9 + y;
                return mud > 21 ? Tone((86, 62, 42), Fbm(seed, x, y, 4) * 16 + n * 8)
                    : Tone((150, 112, 70), Value(seed, x * 0.125, y, 8) * 14 + Value(seed + 1, x * 0.25, y, 2) * 6 + n * 4);
            }
            case 6: // Geschirrleder: breit und dunkel, Naht an beiden Kanten
                return (py & 15) is 2 or 13 && (px & 3) < 2 ? Tone((178, 142, 94), n * 6) : Tone((92, 56, 32), Fbm(seed, x, y, 8) * 13 + n * 4);
            case 7: // Filzpolster
                return Tone((150, 138, 116), Fbm(seed, x, y, 4) * 16 + n * 9);
            case 8: // Zugseil, die Litzen schräg
            {
                int m = Wrap(px + py * 2, 8);
                return Tone((170, 138, 88), (m < 2 ? -46 : m < 4 ? 2 : m < 6 ? 18 : -8) + n * 8);
            }
            case 9: // Bretter des Karrens: vier verschiedene übereinander, waagerecht gemasert, mit dem Dechsel geglättet
            {
                int plank = py / 8;
                double wavy = y + Value(seed + 1, x, y, 16) * 1.4;
                double grain = Value(seed + 2 + plank, x * 0.125, wavy, 4) * 15 + Value(seed + 7, x * 0.0625, wavy, 2) * 9;
                double dent = Value(seed + 9, x * 1.6, y + plank * 5, 8) > 0.55 ? 9 : 0;
                double kx = x - (7 + plank * 11 % 28), ky = (y - plank * 8 - 4) * 1.7, knot = System.Math.Sqrt(kx * kx + ky * ky);
                double dark = plank is 1 or 2 && knot < 3.2 ? -34 + knot * 7 : 0;
                return Tone((156, 117, 73), grain + dent + dark + n * 4 + (plank switch { 0 => 4, 1 => -13, 2 => 12, _ => -5 }));
            }
            default:
                return null;
        }
    }
}
