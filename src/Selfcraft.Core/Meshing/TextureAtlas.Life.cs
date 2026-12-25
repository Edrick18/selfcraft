using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder aus Vintage-Treue 6, Teil 4: Birke, Kiefer, Zwiebel, Rübe, Roggen, Sensen und Kleidung.</summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) LifePixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case BlockRegistry.TileBirchSide:
            {
                // weiße Rinde mit schwarzen, waagrechten Querstreifen
                bool mark = Hashing.Unit(611, x / 3, y, 0) < 0.16 && Hashing.Unit(612, x / 5, y / 2, 0) < 0.7;
                return mark ? Shade(44, 40, 36, n * 10) : Shade(226, 222, 210, n * 8 + (x % 5 == 0 ? -10 : 0));
            }
            case BlockRegistry.TileBirchTop:
            {
                double dx = x - 7.5, dy = y - 7.5, ring = System.Math.Sqrt(dx * dx + dy * dy);
                if (ring > 6.6) return Shade(222, 218, 206, n * 8);
                return Shade(214, 190, 140, ((int)ring % 2 == 0 ? -10 : 0) + n * 5);
            }
            case BlockRegistry.TileBirchLeaves:
                // heller und gelblicher als Eichenlaub, kleine Blätter
                return Shade(104, 156, 56, n * 18 + (n2 > 0.5 ? -24 : 0));
            case BlockRegistry.TilePineSide:
            {
                // rotbraune Schuppenborke
                double plate = Hashing.Unit(621, x / 3, y / 4 + (x / 3) % 2, 0);
                return Shade(126, 70, 42, plate * 20 - 10 + n * 6 + (y % 4 == 0 ? -20 : 0));
            }
            case BlockRegistry.TilePineTop:
            {
                double dx = x - 7.5, dy = y - 7.5, ring = System.Math.Sqrt(dx * dx + dy * dy);
                if (ring > 6.6) return Shade(120, 68, 40, n * 8);
                return Shade(196, 160, 104, ((int)ring % 2 == 0 ? -14 : 0) + n * 5);
            }
            case BlockRegistry.TilePineLeaves:
                // dunkle, blaugrüne Nadeln in Büscheln
                return Shade(34, 84, 52, n * 14 + (n2 > 0.45 ? -20 : 0) + ((x + y * 3) % 5 == 0 ? 14 : 0));
            case >= BlockRegistry.TileOnion0 and < BlockRegistry.TileOnion0 + 4:
            {
                // hohle, aufrechte Röhrenblätter; reif eine Zwiebel am Boden, das Laub umgeknickt
                int stage = tile - BlockRegistry.TileOnion0;
                int height = 4 + stage * 3;
                bool leaf = (x is 4 or 7 or 10 or 12) && 16 - y <= height && y < 15;
                if (stage == 3 && y >= 11 && (x - 7.5) * (x - 7.5) / 9 + (y - 13.5) * (y - 13.5) / 4 <= 1) return Shade(200, 150, 90, n * 10);
                if (leaf) return stage == 3 ? Shade(150, 150, 70, n * 12) : Shade(84, 150, 70, n * 10 - (16 - y) * 1.5);
                return Clear;
            }
            case >= BlockRegistry.TileTurnip0 and < BlockRegistry.TileTurnip0 + 4:
            {
                // breite Blätter in einer Rosette; reif eine weiß-violette Rübe
                int stage = tile - BlockRegistry.TileTurnip0;
                int height = 3 + stage * 2;
                if (stage >= 2 && y >= 11 && (x - 7.5) * (x - 7.5) / 12 + (y - 13.5) * (y - 13.5) / 6 <= 1)
                    return y < 13 ? Shade(150, 70, 140, n * 10) : Shade(232, 226, 214, n * 8);
                double lx = System.Math.Abs(x - 7.5);
                // die Knolle hält die Blätter erst ab Stufe 2 hoch, vorher stehen sie auf dem Boden
                bool leaf = 16 - y <= height && (y < 12 || stage < 2) && lx <= 1 + (16 - y) * 0.6 && Hashing.Unit(721, x, y, 3) < 0.78;
                return leaf ? Shade(60, 132, 48, n * 14) : Clear;
            }
            case >= BlockRegistry.TileRye0 and < BlockRegistry.TileRye0 + 4:
            {
                // höher und blaugrüner als Dinkel, lange schlanke Ähren; reif graugolden
                int stage = tile - BlockRegistry.TileRye0;
                int height = 5 + stage * 3 + (int)(Hashing.Unit(731, x, 0, 15) * 2);
                bool stalk = x % 3 != 2 && Hashing.Unit(732, x, 0, 16) < 0.85;
                if (!stalk || 16 - y > height) return Clear;
                bool ear = stage >= 2 && 16 - y > height - 4;
                if (ear) return stage == 3 ? Shade(196, 172, 110, n * 14) : Shade(120, 160, 110, n * 12);
                return stage == 3 ? Shade(180, 164, 110, n * 12) : Shade(78, 140, 84, n * 12 - (16 - y) * 1.2);
            }
            case BlockRegistry.TileOnionItem:
            {
                double dx = (x - 7.5) / 5.5, dy = (y - 10) / 5.0;
                if (dx * dx + dy * dy <= 1) return Shade(206, 150, 84, n * 10 + (x % 3 == 0 ? -14 : 0) - dy * 10);
                if (Seg(x, y, 7.5, 5, 7.5, 1) <= 0.8) return Shade(150, 120, 70, n * 10);
                return Clear;
            }
            case BlockRegistry.TileTurnipItem:
            {
                double dx = (x - 7.5) / 5.5, dy = (y - 9.5) / 4.5;
                if (dx * dx + dy * dy <= 1) return y < 8 ? Shade(150, 70, 140, n * 10) : Shade(234, 228, 214, n * 8);
                if (Seg(x, y, 7.5, 14, 8.5, 15) <= 0.6) return Shade(214, 206, 190, 0);
                if (Seg(x, y, 6, 5, 4, 1) <= 0.8 || Seg(x, y, 9, 5, 11, 1) <= 0.8) return Shade(70, 140, 50, n * 10);
                return Clear;
            }
            case BlockRegistry.TileRyeItem:
                if (Seg(x, y, 4, 15, 9, 4) <= 0.6 || Seg(x, y, 7, 15, 10, 5) <= 0.6 || Seg(x, y, 10, 15, 11, 6) <= 0.6) return Shade(170, 156, 104, n * 10);
                if (Seg(x, y, 9, 4, 10, 0) <= 1.1 || Seg(x, y, 10, 5, 12, 1) <= 1.1 || Seg(x, y, 11, 6, 13, 2) <= 1.0) return Shade(176, 168, 132, n * 14);
                return Clear;
            case BlockRegistry.TileOnionSeeds:
            case BlockRegistry.TileTurnipSeeds:
            case BlockRegistry.TileRyeSeeds:
            {
                // Samentütchen-Ersatz: ein Häufchen Samen in der Farbe der Art
                if (Hashing.Unit(741 + tile, x / 2, y / 2, 31) > 0.3) return Clear;
                double dx = (x - 7.5) / 6.5, dy = (y - 9.5) / 5.0;
                if (dx * dx + dy * dy > 1) return Clear;
                var (r, g, b) = tile switch
                {
                    BlockRegistry.TileOnionSeeds => (40, 36, 34),
                    BlockRegistry.TileTurnipSeeds => (110, 60, 40),
                    _ => (150, 140, 104),
                };
                return Shade(r, g, b, n * 12 + ((x + y) % 2 == 0 ? -12 : 8));
            }
            case BlockRegistry.TileFurHat:
            {
                double dx = (x - 7.5) / 6, dy = (y - 9) / 5;
                if (y <= 11 && dx * dx + dy * dy <= 1) return Fur(x, y, n);
                if (y is 11 or 12 && x is >= 1 and <= 14) return Shade(150, 112, 70, n * 10);
                return Clear;
            }
            case BlockRegistry.TileFurCoat:
            {
                bool body = x is >= 4 and <= 11 && y is >= 2 and <= 14;
                bool sleeve = y is >= 3 and <= 10 && (x is >= 1 and <= 3 || x is >= 12 and <= 14);
                if (!body && !sleeve) return Clear;
                if (x is 7 or 8 && y >= 4) return Shade(90, 62, 38, n * 8); // Mitte
                return y <= 3 || y >= 13 || sleeve && y >= 9 ? Shade(214, 196, 160, n * 12) : Fur(x, y, n);
            }
            case BlockRegistry.TileFurLeggings:
            {
                bool legs = y is >= 2 and <= 14 && (x is >= 3 and <= 7 || x is >= 8 and <= 12) && (y <= 5 || x is not (7 or 8));
                return legs ? (y <= 3 ? Shade(120, 90, 56, n * 8) : Fur(x, y, n)) : Clear;
            }
            case BlockRegistry.TileFurBoots:
            {
                bool shaft = y is >= 3 and <= 12 && (x is >= 2 and <= 5 || x is >= 9 and <= 12);
                bool foot = y is >= 11 and <= 14 && (x is >= 2 and <= 7 || x is >= 9 and <= 14);
                if (!shaft && !foot) return Clear;
                return y <= 4 ? Shade(214, 196, 160, n * 12) : Fur(x, y, n);
            }
            case BlockRegistry.TileLinenShirt:
            {
                bool body = x is >= 4 and <= 11 && y is >= 2 and <= 14;
                bool sleeve = y is >= 3 and <= 8 && (x is >= 1 and <= 3 || x is >= 12 and <= 14);
                if (!body && !sleeve) return Clear;
                if (y == 2 && x is >= 6 and <= 9) return Clear; // Ausschnitt
                return Shade(222, 212, 186, n * 6 + ((x + y) % 2 == 0 ? 6 : -4) + (y == 14 ? -14 : 0));
            }
            default:
                return FieldsPixel(tile, x, y, n, n2);
        }
    }

    /// <summary>Fell: braun, in kurzen Strähnen.</summary>
    private static (byte R, byte G, byte B, byte A) Fur(int x, int y, double n) =>
        Shade(132, 96, 60, n * 14 + (Hashing.Unit(751, x, y / 2, 0) < 0.3 ? -22 : 0) + ((x + y) % 3 == 0 ? 10 : 0));
}
