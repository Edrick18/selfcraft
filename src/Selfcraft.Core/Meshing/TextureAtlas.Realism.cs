using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder aus dem Umbau, Schritt 1: Gesteinsarten, lose Brocken, Raseneisenerz, Trockenmauer, Feuerstein-Teile, Waschpfanne.</summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) RealismPixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case BlockRegistry.TileGranite:
            {
                // grobkörnig: helle Feldspat-, dunkle Glimmerkörner auf rötlichem Grau
                double g = Hashing.Unit(301, x, y, 50);
                if (g < 0.12) return Shade(52, 48, 50, n * 8);
                if (g < 0.32) return Shade(206, 170, 158, n * 10);
                return Shade(158, 142, 140, n * 10 + n2 * 8);
            }
            case BlockRegistry.TileSandstone:
                return Shade(204, 176, 124, n * 7 + n2 * 5 + ((y + (x / 5)) % 4 == 0 ? -12 : 0));
            case BlockRegistry.TileSlate:
                return Shade(78, 84, 96, n * 6 + (y % 3 == 0 ? -14 : 4) + n2 * 4);
            case BlockRegistry.TileBasalt:
            {
                bool joint = x % 6 == 0 || (y + (x / 6) * 3) % 7 == 0;
                return Shade(54, 54, 58, n * 8 + (joint ? -16 : 0));
            }
            case BlockRegistry.TileLooseStones:
                return Shade(132, 128, 124, n * 18 + n2 * 10);
            case BlockRegistry.TileLooseCopper:
                return Hashing.Unit(302, x, y, 51) < 0.3 ? Shade(90, 150, 108, n * 10) : Shade(196, 112, 60, n * 16);
            case BlockRegistry.TileLooseTin:
                return Shade(70, 52, 42, n * 14 + (Hashing.Unit(303, x, y, 52) < 0.2 ? 70 : 0));
            case BlockRegistry.TileLooseIron:
                return Shade(140, 70, 46, n * 14 + n2 * 8);
            case BlockRegistry.TileBogIron:
            {
                // Erde mit rostbraunen Knollen
                double k = Hashing.Unit(304, x / 2, y / 2, 53);
                return k < 0.35 ? Shade(150, 82, 40, n * 12) : Shade(92, 70, 50, n * 10 + n2 * 6);
            }
            case BlockRegistry.TileDryStoneWall:
            {
                // unregelmäßig gesetzte Feldsteine ohne Mörtel, mit dunklen Fugen
                int row = y / 4;
                int off = (int)(Hashing.Unit(305, row, 0, 54) * 5);
                int stone = (x + off) / 5;
                bool gap = y % 4 == 3 || (x + off) % 5 == 4;
                if (gap) return Shade(46, 44, 42, n * 6);
                double tint = Hashing.Unit(306, stone, row, 55) * 40 - 20;
                return Shade(136, 132, 126, n * 10 + tint);
            }
            case BlockRegistry.TileStoneChunk:
                return Lump(tile, x, y, n, (132, 128, 124), (90, 88, 86), 0.15, 6);
            case BlockRegistry.TileRawWashPan:
            case BlockRegistry.TileWashPan:
            case BlockRegistry.TileWashPanSand:
            case BlockRegistry.TileWashPanGravel:
            {
                // flache Schale von schräg oben: Rand als Ellipse, innen der Inhalt
                double dx = (x - 7.5) / 7.2, dy = (y - 9) / 4.6;
                double d = dx * dx + dy * dy;
                if (d > 1) return Clear;
                bool raw = tile == BlockRegistry.TileRawWashPan;
                // Vintage-Treue 7, Teil 2: die Pfanne ist aus Holz (Maserung quer), nur die alte ungebrannte ist noch Ton
                var (r, g, b) = raw ? (146, 148, 164) : (150, 106, 62);
                double grain = raw ? 0 : (Hashing.Unit(308, 0, y, 57) < 0.35 ? -16 : 0);
                if (d > 0.62) return Shade(r, g, b, n * 6 + grain + (dy < 0 ? 18 : -14));
                if (tile == BlockRegistry.TileWashPanSand) return Shade(218, 205, 160, n * 10);
                if (tile == BlockRegistry.TileWashPanGravel)
                    return Hashing.Unit(307, x, y, 56) < 0.5 ? Shade(150, 140, 138, n * 12) : Shade(105, 98, 96, n * 10);
                return Shade(r * 80 / 100, g * 80 / 100, b * 80 / 100, n * 6);
            }
            // Umbau Schritt 2: Gussform am Boden (oben mit Hohlraum, glühend gefüllt), Tiegel
            case BlockRegistry.TileCastingMoldSide:
                return Shade(176, 100, 62, n * 10 + n2 * 6);
            case BlockRegistry.TileCastingMoldTop:
            case BlockRegistry.TileCastingMoldHot:
            {
                bool cavity = x is >= 4 and <= 11 && y is >= 3 and <= 12;
                if (!cavity) return Shade(186, 108, 68, n * 10);
                if (tile == BlockRegistry.TileCastingMoldTop) return Shade(96, 52, 32, n * 8);
                return Shade(255, 168, 60, n * 12 + n2 * 10);
            }
            case BlockRegistry.TileRawCrucible:
            case BlockRegistry.TileCrucible:
            case BlockRegistry.TileCrucibleMolten:
            {
                // Becher von der Seite, oben leicht von oben gesehen
                double half = 4.5 + (y - 3) * 0.12;
                if (y < 3 || y > 14 || System.Math.Abs(x - 7.5) > half) return Clear;
                var (r, g, b) = tile == BlockRegistry.TileRawCrucible ? (146, 148, 164) : (170, 96, 60);
                if (y <= 5 && System.Math.Abs(x - 7.5) < half - 1.2)
                    return tile == BlockRegistry.TileCrucibleMolten ? Shade(255, 176, 64, n * 14) : Shade(r * 55 / 100, g * 55 / 100, b * 55 / 100, n * 6);
                return Shade(r, g, b, n * 10 + (x < 6 ? 12 : x > 10 ? -14 : 0));
            }
            case >= BlockRegistry.TileSmithPiece0 and < BlockRegistry.TileSmithPiece0 + 4:
                return PiecePixel(MetalColor(Metals.ToolMetals[tile - BlockRegistry.TileSmithPiece0]), x, y, n);
            // Umbau Schritt 4: Rennofen-Kamin, Zementierkiste, Ofenklappe
            case BlockRegistry.TileChimneySide:
                return BrickPixel(x, y, n, n2, (150, 76, 56));
            case BlockRegistry.TileChimneyTop:
            {
                bool flue = x is >= 5 and <= 10 && y is >= 5 and <= 10;
                return flue ? Shade(26, 22, 22, n * 6) : BrickPixel(x, y, n, n2, (150, 76, 56));
            }
            case BlockRegistry.TileCementTop:
            {
                // Deckel aus Steinplatten, mit Lehm verstrichen
                bool seam = x == 7 || x == 8 || y == 0 || y == 15 || x == 0 || x == 15;
                return seam ? Shade(150, 110, 80, n * 6) : Shade(128, 124, 120, n * 10 + n2 * 6);
            }
            case BlockRegistry.TileCementSide:
            case BlockRegistry.TileCementLit:
            {
                // Steinkiste: Platten mit Lehmfugen; brennt sie, glüht es durch die Fugen
                bool seam = y == 0 || y == 15 || y == 7 || x == 0 || x == 15 || (y < 7 ? x == 5 : x == 10);
                if (seam && tile == BlockRegistry.TileCementLit)
                    return Shade(255, 120 + (int)(Hashing.Unit(321, x, y, 61) * 90), 36, n * 8);
                return seam ? Shade(150, 110, 80, n * 6) : Shade(124, 120, 116, n * 10 + n2 * 6);
            }
            // Hochofen-Weg B, Teil 1: Feuerziegelmauer (hell ocker) und die eiserne Koksofentür darin
            case BlockRegistry.TileFireBrickWall:
                return BrickPixel(x, y, n, n2, (214, 182, 124));
            case BlockRegistry.TileCokeDoor:
            case BlockRegistry.TileCokeDoorLit:
            {
                bool door = x is >= 2 and <= 13 && y is >= 2 and <= 14;
                if (!door) return BrickPixel(x, y, n, n2, (214, 182, 124));
                bool rim = x is 2 or 13 || y is 2 or 14;
                bool slit = y is 5 or 6 && x is >= 4 and <= 11 && x % 3 != 0; // Schlitze, durch die man die Glut sieht
                bool bar = y is 10 or 11 && x is >= 3 and <= 12;               // Riegel
                if (slit) return tile == BlockRegistry.TileCokeDoorLit
                    ? Shade(255, 110 + (int)(Hashing.Unit(441, x, y, 62) * 100), 30, n * 8)
                    : Shade(24, 22, 22, n * 4);
                return Shade(70, 68, 72, n * 8 + (rim ? 22 : 0) + (bar ? -18 : 0) + ((x * 7 + y * 3) % 11 == 0 ? 10 : 0));
            }
            // Teil 2: Herd von oben (Glutbett, glühend flüssiges Eisen) und Abstich (Loch mit Tonpfropfen und Rinne)
            case BlockRegistry.TileHearthTop:
            case BlockRegistry.TileHearthTopLit:
            {
                double dx = x - 7.5, dy = y - 7.5;
                if (dx * dx + dy * dy > 30) return BrickPixel(x, y, n, n2, (214, 182, 124));
                return tile == BlockRegistry.TileHearthTopLit
                    ? Shade(255, 120 + (int)(Hashing.Unit(442, x, y, 63) * 110), 30, n * 8)
                    : Shade(40, 36, 34, n * 10);
            }
            case BlockRegistry.TileFineryTop:
            case BlockRegistry.TileFineryTopLit:
            {
                // Hochofen-Weg B, Teil 3: eiserner Rand, darin das Kohlebett (brennend glühend)
                if (x is 0 or 15 || y is 0 or 15) return Shade(70, 68, 72, n * 6 + (x == 0 || y == 0 ? 14 : -10));
                if (x is 1 or 14 || y is 1 or 14) return BrickPixel(x, y, n, n2, (214, 182, 124));
                double h = Hashing.Unit(447, x / 2, y / 2, 9);
                return tile == BlockRegistry.TileFineryTopLit
                    ? (h < 0.45 ? Shade(255, 150 + (int)(h * 180), 40, n * 8) : Shade(120, 40, 20, n * 10))
                    : Shade(34 + (int)(h * 24), 32 + (int)(h * 20), 32 + (int)(h * 20), n * 8);
            }
            case BlockRegistry.TileFinerySide:
            {
                // Feuerziegel mit eisernem Band oben und dem Windloch für die Düse
                if (y is 1 or 2) return Shade(70, 68, 72, n * 6 + (y == 1 ? 12 : -8));
                if (x is >= 6 and <= 9 && y is >= 7 and <= 10) return Shade(30, 26, 24, n * 4);
                return BrickPixel(x, y, n, n2, (214, 182, 124));
            }
            case BlockRegistry.TileTapHole:
            {
                bool hole = x is >= 6 and <= 9 && y is >= 9 and <= 12;
                bool rim = x is >= 5 and <= 10 && y is >= 8 and <= 13;
                bool gutter = x is >= 6 and <= 9 && y >= 14;
                if (hole) return Shade(150, 118, 86, n * 8); // Tonpfropfen
                if (rim || gutter) return Shade(54, 48, 46, n * 6);
                return BrickPixel(x, y, n, n2, (214, 182, 124));
            }
            case BlockRegistry.TileHatch:
            {
                // eiserne Klappe in der Ziegelwand, mit Griff
                bool frame = x is >= 3 and <= 12 && y is >= 4 and <= 13;
                if (!frame) return BrickPixel(x, y, n, n2, (166, 70, 50));
                bool rivet = (x is 4 or 11) && (y is 5 or 12);
                bool handle = y is 8 or 9 && x is >= 6 and <= 9;
                return Shade(78, 76, 80, n * 8 + (y == 4 ? 20 : 0) + (rivet ? 40 : 0) + (handle ? -30 : 0));
            }
            // Vintage-Treue 1: Trockengras, Feuerholz, Schüssel, Kochtopf, Mahlzeiten, Feuerstelle im Bau, Glut, Brenngrube, Meiler
            case BlockRegistry.TileDryGrass:
            {
                // Büschel trockener Halme
                int stalk = (x * 5 + 3) % 7;
                bool on = y >= 3 + stalk / 2 && System.Math.Abs(x - 7.5 - (15 - y) * (x < 8 ? -0.25 : 0.25)) < 6 && (x + y / 3) % 3 != 0;
                return on ? Shade(196, 172, 104, n * 16 + (y > 12 ? -16 : 0)) : Clear;
            }
            case BlockRegistry.TileFirewood:
            {
                // gespaltenes Scheit von der Seite: hell gespaltene Fläche oben, Rinde unten
                if (y < 5 || y > 11 || x < 1 || x > 14) return Clear;
                if (x <= 2) return Shade(196, 160, 110, n * 8 + ((x * x + y * y) % 5 == 0 ? -20 : 0)); // Stirnholz
                return y <= 7 ? Shade(186, 146, 96, n * 10 + (x % 4 == 0 ? -10 : 0)) : Shade(96, 66, 42, n * 14);
            }
            case BlockRegistry.TileRawBowl:
            case BlockRegistry.TileBowl:
            case BlockRegistry.TileBowlMeal:
            {
                // Schüssel von schräg oben: niedrige Schale, gebrannt rötlich, roh grau; mit Mahlzeit braun gefüllt
                double dx = (x - 7.5) / 7.0, dy = (y - 8.5) / 4.8;
                double d = dx * dx + dy * dy;
                if (y > 13 || d > 1 && y < 9) return Clear;
                if (y >= 9 && System.Math.Abs(x - 7.5) > 7 - (y - 9) * 0.6) return Clear;
                var (r, g, b) = tile == BlockRegistry.TileRawBowl ? (146, 148, 164) : (176, 100, 62);
                if (d <= 0.6 && y < 9)
                    return tile == BlockRegistry.TileBowlMeal ? Shade(140, 92, 46, n * 16 + (Hashing.Unit(331, x, y, 9) < 0.2 ? 30 : 0))
                        : Shade(r * 70 / 100, g * 70 / 100, b * 70 / 100, n * 6);
                return Shade(r, g, b, n * 8 + (y < 9 ? 16 : -10));
            }
            case BlockRegistry.TileRawPot:
            case BlockRegistry.TilePot:
            case BlockRegistry.TilePotMeal:
            {
                // bauchiger Topf von der Seite mit Öffnung oben
                double half = 6.2 - System.Math.Abs(y - 9.5) * 0.28;
                if (y < 3 || y > 14 || System.Math.Abs(x - 7.5) > half) return Clear;
                var (r, g, b) = tile == BlockRegistry.TileRawPot ? (146, 148, 164) : (168, 94, 58);
                if (y <= 4 && System.Math.Abs(x - 7.5) < half - 1.3)
                    return tile == BlockRegistry.TilePotMeal ? Shade(150, 98, 50, n * 16) : Shade(r * 50 / 100, g * 50 / 100, b * 50 / 100, n * 6);
                return Shade(r, g, b, n * 10 + (x < 6 ? 12 : x > 10 ? -14 : 0) + (y == 5 ? 10 : 0));
            }
            case BlockRegistry.TileFirepitBuild:
            case BlockRegistry.TileEmbers:
            {
                // gekreuztes Bild: unten Gras und Scheite; Glut glimmt rot zwischen grauer Asche
                if (y < 9) return Clear;
                bool log = (y is 10 or 11 && x is >= 2 and <= 13) || (y is 13 or 14 && x is >= 1 and <= 14);
                if (tile == BlockRegistry.TileEmbers)
                {
                    if (!log && y < 12) return Clear;
                    double glow = Hashing.Unit(337, x, y, 11);
                    return glow < 0.35 ? Shade(230, 90 + (int)(glow * 200), 30, n * 10) : Shade(70, 66, 64, n * 14);
                }
                if (log) return Shade(110, 78, 50, n * 14 + (x % 5 == 0 ? -16 : 0));
                return (x + y) % 2 == 0 ? Shade(196, 172, 104, n * 14) : Clear;
            }
            case BlockRegistry.TileKilnGrass:
            {
                // Grubenbelag aus trockenem Gras, wirr
                double h = Hashing.Unit(341, x, y, 13);
                return Shade(186, 160, 96, n * 18 + (h < 0.3 ? -28 : h > 0.8 ? 18 : 0));
            }
            case BlockRegistry.TileKilnSticks:
            {
                // Stöcke kreuz und quer über dem Gras
                bool stick = (x + y) % 5 == 0 || (x - y + 16) % 6 == 0;
                return stick ? Shade(112, 80, 50, n * 12) : Shade(186, 160, 96, n * 16);
            }
            case BlockRegistry.TileFirewoodSide:
            {
                // gestapelte Scheite von vorn: Stirnseiten in Reihen
                int row = y / 4, col = (x + (row % 2) * 2) / 4;
                double cx = (x + (row % 2) * 2) % 4 - 1.5, cy = y % 4 - 1.5;
                if (cx * cx + cy * cy > 3.2) return Shade(54, 38, 26, n * 8);
                return Shade(190, 150, 100, n * 10 + ((row * 7 + col * 3) % 4) * 6 + (cx * cx + cy * cy < 0.6 ? -18 : 0));
            }
            case BlockRegistry.TileFirewoodTop:
                return Shade(150, 108, 66, n * 12 + (x % 4 == 0 ? -22 : 0));
            case BlockRegistry.TileCharcoalPile:
                return Hashing.Unit(347, x, y, 15) < 0.15 ? Shade(80, 80, 84, n * 8) : Shade(34, 32, 32, n * 14 + n2 * 8);
            case BlockRegistry.TileCharcoalPitLit:
            {
                // glimmender Stapel: Scheite schwarz verkohlt, rote Glut in den Fugen
                double cx = x % 4 - 1.5, cy = y % 4 - 1.5;
                if (cx * cx + cy * cy > 3.2) return Shade(230, 80 + (int)(Hashing.Unit(353, x, y, 17) * 90), 30, n * 8);
                return Shade(46, 40, 36, n * 12);
            }
            // Vintage-Treue 2: Steinzeit-Anfang
            case BlockRegistry.TileGrassCut:
            {
                // kurze Stummel nach dem Schnitt
                int height = 2 + (int)(Hashing.Unit(91, x, 0, 5) * 3);
                bool blade = Hashing.Unit(92, x, 0, 6) < 0.7;
                return blade && 16 - y <= height ? Shade(120, 150, 64, n * 14 - (16 - y) * 3) : Clear;
            }
            case BlockRegistry.TileBranchyLeaves:
            {
                // Laub mit Ästen darin
                bool twig = Seg(x, y, 0, 12, 15, 4) <= 0.7 || Seg(x, y, 4, 0, 9, 15) <= 0.6;
                return twig ? Shade(96, 70, 44, n * 10) : Shade(52, 108, 38, n * 16 + (n2 > 0.55 ? -26 : 0));
            }
            case BlockRegistry.TileLooseSticks:
            {
                // ein paar Stöcke auf Laubstreu
                bool stick = Seg(x, y, 1, 3, 14, 9) <= 0.8 || Seg(x, y, 3, 14, 12, 2) <= 0.8 || Seg(x, y, 0, 11, 9, 15) <= 0.7;
                return stick ? Shade(124, 90, 54, n * 10) : Shade(92, 74, 50, n * 14 + n2 * 10);
            }
            case BlockRegistry.TileSeedling:
            {
                // gekeimte Eichel: kurzer Trieb mit zwei Blättchen
                if (x is 7 or 8 && y >= 11) return Shade(110, 84, 48, n * 8);
                double l = System.Math.Min((x - 5) * (x - 5) + (y - 10) * (y - 10) * 2.2, (x - 10) * (x - 10) + (y - 10) * (y - 10) * 2.2);
                return l <= 5 ? Shade(80, 150, 56, n * 14) : Clear;
            }
            case BlockRegistry.TileTorchUnlit:
            case BlockRegistry.TileTorchBurned:
            {
                if (x < 7 || x > 8 || y < 6) return Clear;
                if (y <= 7)
                    return tile == BlockRegistry.TileTorchUnlit ? Shade(196, 172, 104, n * 14) : Shade(36, 32, 30, n * 10);
                return Shade(112, 82, 46, x == 7 ? 8 : -8);
            }
            case >= BlockRegistry.TileFlax0 and < BlockRegistry.TileFlax0 + 4:
            {
                // dünne, hohe Stängel; blühend blau, reif braun mit Kapseln
                int stage = tile - BlockRegistry.TileFlax0;
                int height = 4 + stage * 3 + (int)(Hashing.Unit(197, x, 0, 15) * 2);
                bool stalk = x % 2 == 0 && Hashing.Unit(198, x, 0, 16) < 0.8;
                if (!stalk || 16 - y > height) return Clear;
                bool top = 16 - y > height - 2;
                if (top && stage == 2) return Shade(96, 132, 214, n * 12);
                if (top && stage == 3) return Shade(150, 116, 62, n * 12);
                return stage == 3 ? Shade(176, 160, 96, n * 12) : Shade(96, 154, 70, n * 12 - (16 - y) * 1.2);
            }
            case BlockRegistry.TileFlaxSeeds:
            case BlockRegistry.TileFlaxGrain:
            {
                // kleine glänzende Leinsamen (braun) oder ein Häufchen Körner (golden)
                bool grain = tile == BlockRegistry.TileFlaxGrain;
                double dx = (x - 7.5) / 6.0, dy = (y - 10) / 4.0;
                if (grain ? dx * dx + dy * dy > 1 : Hashing.Unit(199, x / 2, y / 2, 19) > 0.3 || dx * dx + dy * dy > 1.4) return Clear;
                return grain ? Shade(206, 168, 90, n * 14 + (Hashing.Unit(200, x, y, 20) < 0.2 ? -24 : 0))
                    : Shade(128, 82, 44, n * 12 + ((x + y) % 3 == 0 ? 30 : 0));
            }
            case BlockRegistry.TileFlaxFibers:
            {
                for (int k = 0; k < 5; k++)
                {
                    double cx = 4 + k * 2 + System.Math.Sin(y * 0.4 + k) * 1.1;
                    if (System.Math.Abs(x - cx) < 0.6 && y >= 2 + k % 2 && y <= 14) return Shade(214, 196, 140, n * 10 - k * 5);
                }
                return Clear;
            }
            case BlockRegistry.TileOakSeed:
            {
                // Eichel: Hütchen oben, glatte Nuss darunter
                double dx = (x - 7.5) / 3.6, dyc = (y - 6) / 2.4, dyn = (y - 10) / 4.0;
                if (y <= 7 && dx * dx + dyc * dyc <= 1) return Shade(120, 96, 60, n * 14 + ((x + y) % 2 == 0 ? -16 : 0));
                if (y > 7 && dx * dx * 1.3 + dyn * dyn <= 1) return Shade(164, 118, 52, n * 10 + (x < 7 ? 18 : -6));
                return y == 3 && x is 7 or 8 ? Shade(96, 70, 44, 0) : Clear;
            }
            case BlockRegistry.TileWattleFence:
            {
                // Pfosten mit eingeflochtenen Ruten
                if (x is 0 or 1 or 14 or 15) return Shade(104, 80, 50, n * 8);
                if (x is 7 or 8) return Shade(110, 84, 52, n * 8);
                bool front = ((y / 2) + (x < 8 ? 0 : 1)) % 2 == 0;
                if (y % 2 == 1 && Hashing.Unit(203, x, y, 21) < 0.25) return Clear;
                return Shade(140, 108, 66, n * 10 + (front ? 10 : -22));
            }
            case BlockRegistry.TileDaub:
            {
                // Klumpen aus Lehm, Gras und Sand
                double dx = (x - 7.5) / 6.0, dy = (y - 9) / 5.0;
                if (dx * dx + dy * dy + Hashing.Unit(204, x, y, 22) * 0.15 > 1) return Clear;
                return Hashing.Unit(205, x, y, 23) < 0.12 ? Shade(196, 172, 104, n * 10) : Shade(150, 112, 72, n * 12 - (dx + dy) * 12);
            }
            case BlockRegistry.TileDaubWattleRaw:
            case BlockRegistry.TileDaubWattleCracked:
            {
                // frisch verputzt und noch feucht; dann mit Rissen
                if (x is 0 or 15) return Shade(104, 80, 50, n * 8);
                if (tile == BlockRegistry.TileDaubWattleCracked && (Seg(x, y, 2, 3, 7, 8) <= 0.5 || Seg(x, y, 7, 8, 6, 14) <= 0.5 || Seg(x, y, 9, 2, 13, 6) <= 0.5))
                    return Shade(96, 72, 48, n * 6);
                bool straw = Hashing.Unit(206, x, y, 24) < 0.06;
                return straw ? Shade(186, 160, 96, n * 8)
                    : tile == BlockRegistry.TileDaubWattleRaw ? Shade(132, 98, 64, n * 10 + n2 * 8) : Shade(170, 140, 100, n * 9 + n2 * 9);
            }
            case BlockRegistry.TileCob:
            {
                // gestampfter Lehm mit Halmen, waagrechte Lagen
                bool straw = Hashing.Unit(207, x / 2, y, 25) < 0.1;
                return straw ? Shade(198, 174, 104, n * 10) : Shade(146, 112, 76, n * 10 + n2 * 10 + (y % 5 == 0 ? -10 : 0));
            }
            case BlockRegistry.TileMudBrickDark:
            {
                int row = y / 4;
                int off = row % 2 == 0 ? 0 : 4;
                bool mortar = y % 4 == 3 || (x + off) % 8 == 7;
                return mortar ? Shade(160, 140, 110, n * 6) : Shade(110, 80, 56, n * 10 + n2 * 8);
            }
            // Vintage-Treue 3
            case BlockRegistry.TileDeadCrop:
            {
                // vertrocknete, umgeknickte Halme
                bool stalk = x % 3 == 1 && Hashing.Unit(209, x, 0, 27) < 0.85;
                int h = 4 + (int)(Hashing.Unit(210, x, 0, 28) * 7);
                if (!stalk || 16 - y > h) return Clear;
                return Shade(116, 92, 60, n * 12 - (16 - y) * 1.5);
            }
            case BlockRegistry.TileCarrotSeeds:
            {
                // winzige, gerippte Samen
                if (Hashing.Unit(213, x / 2, y / 2, 31) > 0.28) return Clear;
                double dx = (x - 7.5) / 6.5, dy = (y - 9.5) / 5.0;
                return dx * dx + dy * dy > 1 ? Clear : Shade(150, 124, 78, n * 12 + ((x + y) % 2 == 0 ? -18 : 6));
            }
            case BlockRegistry.TileFertileEgg:
            {
                // Ei mit einem rötlichen Fleck: befruchtet
                double dx = (x - 7.5) / 4.6, dy = (y - 8.5) / (y < 8 ? 6.0 : 5.0);
                if (dx * dx + dy * dy > 1) return Clear;
                bool spot = (x - 9) * (x - 9) + (y - 6) * (y - 6) <= 2;
                return spot ? Shade(196, 128, 96, n * 6) : Shade(226, 204, 170, n * 6 - dx * 12);
            }
            default:
                return ModelPixel(tile, x, y, n, n2);
        }
    }
}
