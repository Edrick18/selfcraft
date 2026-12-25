using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Waschpfanne (Steinzeit): Kacheln 0–9 ihres Bereichs. Ein Korn zeigt nur ein oder zwei Bildpunkte seiner Kachel, darum wechselt die Farbe fein.
public static partial class TextureAtlas
{
    private static Texel? PanTexel(int k, int x, int y)
    {
        double n = Hashing.Unit(9700 + k * 131, x, y, 1) * 2 - 1;
        return k switch
        {
            0 => Tone((58, 168, 104), n * 26),   // Kupfer: Malachitgrün
            1 => Tone((40, 34, 32), n * 9),      // Zinnstein: stumpf, bräunlich schwarz
            2 => Tone((172, 66, 34), n * 22),    // Eisen: rostrot
            3 => Tone((24, 25, 30), n * 6),      // Steinkohle: tiefschwarz
            4 => Tone((250, 200, 46), n * 24),   // Gold
            5 => Tone((104, 112, 130), n * 58),  // Bruchfläche der Kohle: glänzt
            6 => Tone((168, 108, 44), n * 24),   // Zinkblende: honigbraun
            7 => Tone((196, 204, 206), n * 30),  // Wismutglanz: silbrig
            8 => Tone((34, 38, 36), n * 8),      // Chromit: schwarz
            9 => Tone((54, 80, 64), n * 22),     // Chromit, einzelne Körner von oben: dunkelgrüner Schimmer
            _ => null,
        };
    }
}
