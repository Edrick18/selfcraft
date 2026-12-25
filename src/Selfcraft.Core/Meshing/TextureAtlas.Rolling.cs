using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Industrie: Oberflächen der Gruppe „Walzwerk“ (Kacheln 0–63 der Gruppe, keine Symbole). Ein Modellpixel sind zwei Bildpunkte.</summary>
public static partial class TextureAtlas
{
    // Der Guss des Gerüsts ist bläulich dunkel; Walzgut trägt die graublaue Walzhaut, das Kesselblech ist am dunkelsten, das Rohr am hellsten
    private static readonly MetalLook
        MillCast = new((80, 83, 88), (65, 68, 73), (104, 78, 60), 0.05),
        MillSkin = new((112, 118, 126), (90, 96, 105), (118, 92, 74), 0.03),
        MillPlateSkin = new((70, 76, 88), (56, 61, 72), (112, 78, 58), 0.07),
        MillTubeSkin = new((136, 143, 150), (112, 119, 128), (120, 102, 88), 0.02);

    private static Texel? RollingTexel(int k, int px, int py)
    {
        int seed = 12440 + k * 41;
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        switch (k)
        {
            case Rolling.TileIron:
                return Casting(seed, px, py, MillCast);
            case Rolling.TileEdge: // bearbeitete Kanten: blanker, mit Riefen
                return Rolled(seed, px, py, IronLook, 14);
            case Rolling.TileRoll: // Walzenballen aus dunklem Stahl: in der Mitte vom heißen Metall angelaufen und stumpf, außen blank gelaufen; Riefen laufen rundum
            {
                double off = System.Math.Min(x, 32 - x) / 2; // Pixel ab der Mitte der Walze
                double ring = (Hashing.Unit(seed, px, 0, 3) - 0.5) * 24, scar = Hashing.Unit(seed, px / 3, py, 4) < 0.05 ? -18 : 0;
                double burnt = System.Math.Clamp((3.6 - off) / 1.6 + Value(seed + 5, x, y, 8) * 0.35, 0, 1);
                var c = Blend((112, 121, 133), (66, 71, 80), burnt);
                if (burnt is > 0.12 and < 0.5) c = Blend(c, (78, 76, 98), 0.45); // Anlauffarbe am Rand: blau, wie Stahl um 300 Grad
                return MetalLit(c, ring + scar + grit * 12 + Value(seed + 6, x, y, 4) * 8);
            }
            case Rolling.TileRollEnd:
                return Rolled(seed, px, py, SteelLook, -44);
            case Rolling.TileBrass: // Lagerschalen, vom Fett dunkel
                return Rolled(seed, px, py, BrassLook, Fbm(seed + 3, x, y, 8) > 0.3 ? -34 : -6);
            case Rolling.TileBrick:
            {
                int row = py / 4, shift = (row & 1) * 4, brick = Wrap(px + shift, 32) / 8;
                bool joint = py % 4 == 3 || Wrap(px + shift, 8) == 7;
                double soot = 0.16 + System.Math.Max(0, Fbm(seed + 3, x, y, 16)) * 0.5;
                if (joint) return MetalLit(Blend((132, 120, 106), (52, 47, 44), soot), grit * 22);
                double tone = Hashing.Unit(seed, brick, row, 7);
                var c = Blend((160, 92, 70), (116, 70, 58), tone);
                return MetalLit(Blend(c, (54, 46, 42), soot), grit * 26 + Value(seed + 4, x, y, 4) * 9 + (py % 4 == 0 ? 8 : 0));
            }
            case Rolling.TileBrickTop: // Rollschicht: die Ziegel stehen hochkant nebeneinander
            {
                bool joint = px % 4 == 3 || py % 16 == 15;
                double soot = 0.2 + System.Math.Max(0, Fbm(seed + 3, x, y, 16)) * 0.55;
                if (joint) return MetalLit(Blend((130, 118, 104), (50, 46, 43), soot), grit * 20);
                var c = Blend((156, 92, 70), (112, 70, 58), Hashing.Unit(seed, px / 4, py / 16, 7));
                return MetalLit(Blend(c, (52, 45, 41), soot), grit * 24 + Value(seed + 4, x, y, 4) * 8);
            }
            case Rolling.TileScale: // Zunder: blauschwarze Schuppen, dazwischen rostiger Staub
            {
                double flake = Hashing.Unit(seed, px / 2, py, 2), dust = Fbm(seed + 3, x, y, 8);
                if (flake > 0.9) return MetalLit((96, 102, 114), grit * 30);
                if (flake < 0.16) return MetalLit((112, 70, 50), grit * 26);
                return MetalLit(Blend((42, 42, 47), (74, 54, 44), System.Math.Clamp(dust * 1.4 + 0.25, 0, 1)), grit * 34);
            }
            case Rolling.TileGear: // Zahnkranz: dunkler Guss, vom Fett speckig, die Flanken blank gelaufen
            {
                double rub = Value(seed + 2, x, y, 4);
                return rub > 0.42 ? MetalLit((132, 132, 130), grit * 26) : MetalLit(Blend((82, 82, 83), (56, 49, 43), System.Math.Clamp(0.4 - rub, 0, 1)), grit * 24 + rub * 16);
            }
            case Rolling.TileWheel: // Handrad: abgegriffener roter Lack
                return Lacquer(seed, px, py, (138, 46, 36), 0.55);
            case Rolling.TileCase: // Wendekasten: stumpfer grüner Lack
                return Lacquer(seed, px, py, (72, 84, 66), 0.6);
            case Rolling.TileGrease:
                return MetalLit((46, 39, 33), grit * 16 + Value(seed + 2, x, y, 8) * 22);
            case Rolling.TileRail:
                return Rolled(seed, px, py, MillSkin, 0, 0.8);
            case Rolling.TileCut: // frische Schnittfläche
                return Rolled(seed, px + py, py, SteelLook, 22);
            case Rolling.TilePlate: // Kesselblech: dunkelblaue Walzhaut, in Schuppen abgesprungen, darunter Rostansatz
            {
                double off = Fbm(seed + 3, x, y, 8) + grit * 0.25;
                return off > 0.46 ? MetalLit(Blend((96, 84, 80), (118, 78, 56), (off - 0.46) * 3), grit * 26) : Beaten(seed, px, py, MillPlateSkin, off > 0.4 ? -16 : 0, 0.35);
            }
            case Rolling.TileTube: // gezogene, helle Längsriefen
                return Rolled(seed, px, py, MillTubeSkin, py % 8 == 3 ? 12 : 0, 1.1);
            case Rolling.TileBore:
                return MetalLit((24, 24, 27), grit * 10);
            case Rolling.TileRivet:
                return Beaten(seed, px, py, IronLook, 18, 0.5);
            default:
                return null;
        }
    }
}
