using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder aus Vintage-Treue 7, Teil 1: Ahorn, Lärche, Walnuss, Akazie und sechs Feldfrüchte.</summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) FieldsPixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            // ---------------- Bäume ----------------
            case BlockRegistry.TileMapleSide:
                // graubraune, glatte Rinde mit feinen Längsrissen
                return Shade(118, 104, 88, n * 10 + (Hashing.Unit(811, x, y / 5, 0) < 0.18 ? -26 : 0));
            case BlockRegistry.TileLarchSide:
                // rötlich-braune, grobe Schuppenborke
                return Shade(120, 76, 56, Hashing.Unit(812, x / 3, y / 3 + (x / 3) % 2, 0) * 22 - 11 + n * 6 + (y % 3 == 0 ? -16 : 0));
            case BlockRegistry.TileWalnutSide:
            {
                // dunkle, tief gefurchte Rinde im Rautenmuster
                bool furrow = (x + y / 2) % 4 == 0 || (x - y / 2 + 64) % 4 == 0;
                return Shade(78, 66, 56, n * 8 + (furrow ? -22 : 6));
            }
            case BlockRegistry.TileAcaciaSide:
                // graue Rinde, in den Rissen orange
                return Hashing.Unit(814, x / 2, y / 4, 0) < 0.15 ? Shade(178, 104, 56, n * 10) : Shade(132, 124, 112, n * 10 + (x % 4 == 0 ? -12 : 0));
            case BlockRegistry.TileMapleTop:
            case BlockRegistry.TileLarchTop:
            case BlockRegistry.TileWalnutTop:
            case BlockRegistry.TileAcaciaTop:
            {
                double dx = x - 7.5, dy = y - 7.5, ring = System.Math.Sqrt(dx * dx + dy * dy);
                var (br, bg, bb, wr, wg, wb) = tile switch
                {
                    BlockRegistry.TileMapleTop => (118, 104, 88, 222, 196, 150),
                    BlockRegistry.TileLarchTop => (120, 76, 56, 200, 140, 96),
                    BlockRegistry.TileWalnutTop => (78, 66, 56, 120, 84, 56),
                    _ => (132, 124, 112, 196, 108, 64),
                };
                if (ring > 6.6) return Shade(br, bg, bb, n * 8);
                return Shade(wr, wg, wb, ((int)ring % 2 == 0 ? -12 : 0) + n * 5);
            }
            case BlockRegistry.TileMapleLeaves:
                // satt grün, große gelappte Blätter
                return Shade(62, 128, 44, n * 16 + (n2 > 0.55 ? -26 : 0) + ((x / 3 + y / 3) % 2 == 0 ? 6 : 0));
            case BlockRegistry.TileLarchLeaves:
                // zartes, helles Grün in weichen Büscheln (färbt sich im Herbst gelb)
                return Shade(118, 164, 76, n * 14 + (n2 > 0.5 ? -18 : 0) + ((x + y * 2) % 4 == 0 ? 12 : 0));
            case BlockRegistry.TileWalnutLeaves:
                return Shade(74, 120, 48, n * 16 + (n2 > 0.5 ? -22 : 0));
            case BlockRegistry.TileAcaciaLeaves:
                // olivgrün, kleine gefiederte Blätter mit Lücken
                return n2 > 0.72 ? Shade(60, 76, 36, n * 10) : Shade(120, 138, 58, n * 16 + ((x + y) % 3 == 0 ? -14 : 0));

            // ---------------- Feldfrüchte (je vier Stufen) ----------------
            case >= BlockRegistry.TileCabbage0 and < BlockRegistry.TileCabbage0 + 4:
            {
                // blaugrüne Blätter, ab Stufe 2 ein runder Kopf am Boden
                int stage = tile - BlockRegistry.TileCabbage0;
                double head = stage switch { 0 => 0, 1 => 2, 2 => 4, _ => 5.5 };
                double dx = (x - 7.5) / System.Math.Max(0.1, head), dy = (y - (15.5 - head)) / System.Math.Max(0.1, head * 0.85);
                if (head > 0 && dx * dx + dy * dy <= 1) return Shade(150, 196, 140, n * 10 + (x % 3 == 0 ? -10 : 0));
                // Hüllblätter: breit, vom Fuß schräg nach außen
                double wide = 1.5 + stage * 0.55, reach = 1.6 + stage * 1.35;
                int at = LeafAt(x, y, 7.5 - reach, 14 - stage * 0.9, wide + 0.4, wide * 0.8, 35) ? 1 : LeafAt(x, y, 7.5 + reach, 14 - stage * 0.9, wide + 0.4, wide * 0.8, -35) ? 1
                    : LeafAt(x, y, 7.5 - reach * 0.5, 13.4 - stage * 1.7, wide * 0.8, wide, 15) || LeafAt(x, y, 7.5 + reach * 0.5, 13.4 - stage * 1.7, wide * 0.8, wide, -15) ? 2 : 0;
                return at == 0 ? Clear : at == 1 ? Shade(74, 134, 98, n * 12) : Shade(96, 160, 118, n * 12);
            }
            case >= BlockRegistry.TileParsnip0 and < BlockRegistry.TileParsnip0 + 4:
            {
                // gefiederte Blätter wie bei der Möhre, reif ein heller Wurzelkopf
                int stage = tile - BlockRegistry.TileParsnip0;
                int height = 4 + stage * 3;
                if (stage >= 2 && y >= 13 && System.Math.Abs(x - 7.5) <= 2.5 - (y - 13) * 0.5) return Shade(232, 220, 176, n * 8);
                for (int k = 0; k < 3 + stage / 2; k++) // Wedel vom Fuß nach oben und außen, an jedem Paare kleiner Fiedern
                {
                    double lean = k switch { 0 => 0, 1 => -1, 2 => 1, 3 => -0.5, _ => 0.55 } * (2 + stage * 1.35), tall = height * (k == 0 ? 1 : k < 3 ? 0.78 : 0.95) - 2;
                    double up = (13.5 - y) / tall;
                    if (up is < 0 or > 1.05) continue;
                    double stem = 7.5 + lean * up * up, side = System.Math.Abs(x - stem);
                    if (side < 0.5) return Shade(104, 150, 74, n * 8);
                    if (up > 0.25 && side < 2.4 * (1.1 - up) + 0.6 && (y + (int)(side + 0.5)) % 3 != 0) return k == 0 ? Shade(86, 152, 62, n * 12) : Shade(70, 130, 52, n * 12);
                }
                return Clear;
            }
            case >= BlockRegistry.TileSoybean0 and < BlockRegistry.TileSoybean0 + 4:
            {
                // buschig mit Dreiblättern, reif gelbbraun mit Hülsen
                int stage = tile - BlockRegistry.TileSoybean0;
                int height = 4 + stage * 3;
                for (int k = 0; k < 2 + stage * 2; k++) // Dreiblätter abwechselnd links und rechts am Stängel hinauf
                {
                    double cy = 14.2 - (k + 1) * (height - 2.5) / (2 + stage * 2), out_ = (k % 2 == 0 ? -1 : 1) * (1.7 + stage * 0.5 - k * 0.1);
                    if (stage >= 2 && k is 1 or 2 && LeafAt(x, y, 7.5 - out_ * 0.55, cy + 1.6, 0.6, 1.5, 0)) return Shade(188, 172, 104, n * 8); // Hülsen
                    if (LeafAt(x, y, 7.5 + out_, cy, 1.5, 1.05, 0) || LeafAt(x, y, 7.5 + out_ * 1.5, cy + 1, 1.25, 0.9, 0) || LeafAt(x, y, 7.5 + out_ * 0.8, cy + 1.3, 1.1, 0.9, 0))
                        return stage == 3 ? Shade(168, 150, 70, n * 12 - k % 3 * 7) : Shade(74, 140, 54, n * 12 - k % 3 * 9);
                }
                return System.Math.Abs(x - 7.5) < 0.6 && 16 - y <= height - 1 ? stage == 3 ? Shade(134, 116, 62, n * 8) : Shade(92, 128, 60, n * 8) : Clear;
            }
            case >= BlockRegistry.TilePeanut0 and < BlockRegistry.TilePeanut0 + 4:
            {
                // niedriger Busch mit kleinen ovalen Blättern, gelbe Blüten, reif vergilbt
                int stage = tile - BlockRegistry.TilePeanut0;
                int height = 3 + stage * 2;
                int arms = 2 + stage; // flache Triebe zu beiden Seiten, an jedem Paare ovaler Blätter
                for (int k = 0; k < arms; k++)
                {
                    double lean = arms == 1 ? 0 : (k / (arms - 1.0) * 2 - 1) * (2.4 + stage * 1.35), top = 15 - height * (1 - 0.35 * System.Math.Abs(lean) / (2.4 + stage * 1.35));
                    for (int j = 1; j <= 1 + stage; j++)
                    {
                        double up = j / (1.0 + stage), cx = 7.5 + lean * up, cy = 15 + (top - 15) * up;
                        if (stage == 2 && j == 1 && k % 2 == 1 && LeafAt(x, y, cx, cy - 0.6, 0.75, 0.75, 0)) return Shade(240, 200, 60, 0); // Blüten
                        if (LeafAt(x, y, cx - 0.9, cy, 1.15, 0.8, 25) || LeafAt(x, y, cx + 0.9, cy - 0.3, 1.15, 0.8, -25))
                            return stage == 3 ? Shade(152, 150, 70, n * 12 - (j + k) % 2 * 14) : Shade(82, 148, 60, n * 12 - (j + k) % 2 * 16);
                    }
                    if (y > top + 0.5 && y < 16 && System.Math.Abs(x - (7.5 + lean * (15 - y) / (15 - top))) < 0.5) return Shade(110, 126, 66, n * 8);
                }
                return Clear;
            }
            case >= BlockRegistry.TileAmaranth0 and < BlockRegistry.TileAmaranth0 + 4:
            {
                // aufrechte Stängel, oben ein roter Blütenstand, reif dunkelrot
                int stage = tile - BlockRegistry.TileAmaranth0;
                int height = 5 + stage * 3 + (int)(Hashing.Unit(851, x, 0, 9) * 2);
                bool stalk = x % 4 is 1 or 2 && Hashing.Unit(852, x / 4, 0, 10) < 0.9;
                if (!stalk || 16 - y > height) return Clear;
                bool plume = stage >= 1 && 16 - y > height - (stage + 1) * 2;
                if (plume) return stage == 3 ? Shade(140, 40, 50, n * 14) : Shade(196, 60, 90, n * 14);
                return Shade(90, 130, 60, n * 10);
            }
            case >= BlockRegistry.TileSunflower0 and < BlockRegistry.TileSunflower0 + 4:
            {
                // ein dicker Stängel mit großen Blättern, ab Stufe 2 die Blüte, reif gelb mit braunem Korb
                int stage = tile - BlockRegistry.TileSunflower0;
                int height = 5 + stage * 3;
                if (stage >= 2)
                {
                    double fx = x - 7.5, fy = y - (16 - height + 2.5), r = System.Math.Sqrt(fx * fx + fy * fy);
                    if (r <= 1.8) return stage == 3 ? Shade(80, 52, 30, n * 10) : Shade(110, 130, 60, n * 10);
                    if (r <= 3.4) return stage == 3 ? Shade(244, 196, 40, n * 10) : Shade(200, 200, 80, n * 10);
                }
                if (x is 7 or 8 && 16 - y <= height) return Shade(84, 130, 52, n * 8);
                bool leaf = 16 - y <= height - 2 && y % 5 is 1 or 2 && System.Math.Abs(x - 7.5) <= 4 && System.Math.Abs(x - 7.5) >= 1;
                return leaf ? Shade(70, 136, 48, n * 12) : Clear;
            }

            // ---------------- Gegenstände ----------------
            case BlockRegistry.TileCabbageItem:
            {
                double dx = (x - 7.5) / 6.5, dy = (y - 8.5) / 6.0;
                if (dx * dx + dy * dy > 1) return Clear;
                return Shade(150, 196, 140, n * 10 + (System.Math.Abs(x - 7.5) < 0.8 || (x + y) % 5 == 0 ? -18 : 0));
            }
            case BlockRegistry.TileParsnipItem:
                if (Seg(x, y, 5, 3, 11, 14) <= 2.2 - (y - 3) * 0.15) return Shade(232, 220, 176, n * 8 + (y % 3 == 0 ? -10 : 0));
                if (Seg(x, y, 4, 2, 2, 0) <= 0.8 || Seg(x, y, 5, 2, 6, 0) <= 0.8) return Shade(78, 140, 56, n * 10);
                return Clear;
            case BlockRegistry.TileSoybeanItem:
            case BlockRegistry.TilePeanutItem:
            case BlockRegistry.TileAmaranthItem:
            case BlockRegistry.TileSunflowerItem:
            {
                // ein Häufchen Bohnen, Nüsse, Körner oder Kerne
                bool big = tile is BlockRegistry.TileSoybeanItem or BlockRegistry.TilePeanutItem;
                int cell = big ? 3 : 2;
                double dx = (x - 7.5) / 6.5, dy = (y - 10) / 4.5;
                if (dx * dx + dy * dy > 1 || Hashing.Unit(861 + tile, x / cell, y / cell, 0) > 0.75) return Clear;
                return tile switch
                {
                    BlockRegistry.TileSoybeanItem => Shade(214, 196, 128, n * 10 + ((x + y) % cell == 0 ? -16 : 0)),
                    BlockRegistry.TilePeanutItem => Shade(196, 156, 100, n * 10 + (x % 3 == 0 ? -18 : 0)),
                    BlockRegistry.TileAmaranthItem => Shade(170, 96, 70, n * 12 + ((x + y) % 2 == 0 ? -12 : 6)),
                    _ => x % 2 == 0 ? Shade(40, 38, 36, n * 6) : Shade(208, 206, 196, n * 6), // gestreifte Kerne
                };
            }
            case BlockRegistry.TileCabbageSeeds:
            case BlockRegistry.TileParsnipSeeds:
            case BlockRegistry.TileSoybeanSeeds:
            case BlockRegistry.TilePeanutSeeds:
            case BlockRegistry.TileAmaranthSeeds:
            case BlockRegistry.TileSunflowerSeeds:
            {
                // Samentütchen-Ersatz wie bei Zwiebel und Rübe: ein Häufchen in der Farbe der Art
                if (Hashing.Unit(871 + tile, x / 2, y / 2, 31) > 0.3) return Clear;
                double dx = (x - 7.5) / 6.5, dy = (y - 9.5) / 5.0;
                if (dx * dx + dy * dy > 1) return Clear;
                var (r, g, b) = tile switch
                {
                    BlockRegistry.TileCabbageSeeds => (60, 40, 34),
                    BlockRegistry.TileParsnipSeeds => (170, 150, 104),
                    BlockRegistry.TileSoybeanSeeds => (200, 184, 120),
                    BlockRegistry.TilePeanutSeeds => (168, 96, 80),
                    BlockRegistry.TileAmaranthSeeds => (226, 214, 180),
                    _ => (60, 58, 56),
                };
                return Shade(r, g, b, n * 12 + ((x + y) % 2 == 0 ? -12 : 8));
            }
            default:
                return WoodsPixel(tile, x, y, n, n2);
        }
    }

    /// <summary>Liegt der Bildpunkt in einem ovalen Blatt um (cx, cy) mit den Halbachsen rx und ry, gedreht um <paramref name="turn"/> Grad?</summary>
    private static bool LeafAt(int x, int y, double cx, double cy, double rx, double ry, double turn)
    {
        var (sin, cos) = System.Math.SinCos(turn * System.Math.PI / 180);
        double dx = x - cx, dy = y - cy, u = (dx * cos + dy * sin) / rx, v = (dy * cos - dx * sin) / ry;
        return u * u + v * v <= 1;
    }
}
