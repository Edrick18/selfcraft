using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln von Meilenstein 5: Mechanik, Industrie, Lager Stufe 4 und neue Gegenstände.</summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) Wood(double n, int x, int y) =>
        Shade(160, 122, 74, n * 6 + (y % 4 == 3 ? -18 : 0));

    private static (byte R, byte G, byte B, byte A) Iron(double n, double extra = 0) => Shade(128, 130, 138, n * 6 + extra);

    private static (byte R, byte G, byte B, byte A) MechanicPixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case BlockRegistry.TileAxle:
                return Shade(132, 98, 58, n * 6 + (y % 5 == 0 ? -20 : 0) + (x is 7 or 8 ? 10 : 0));
            case BlockRegistry.TileWaterWheel:
            {
                // Rad mit Speichen und Schaufeln auf Holzgrund
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r < 1.6) return Iron(n, 20);
                if (r > 6 && r < 7.6) return Shade(110, 80, 48, n * 6);
                if (r <= 6 && (System.Math.Abs(dx) < 0.8 || System.Math.Abs(dy) < 0.8 || System.Math.Abs(dx - dy) < 0.9 || System.Math.Abs(dx + dy) < 0.9))
                    return Shade(120, 88, 52, n * 6);
                if (r >= 7.6) return Shade(70, 110, 150, n * 10 + n2 * 6);
                return Shade(60, 92, 120, n * 8);
            }
            case BlockRegistry.TileWaterWheelItem:
            {
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r > 7.6) return Clear;
                if (r < 1.6) return Iron(n, 20);
                if (r > 6) return Shade(110, 80, 48, n * 6);
                if (System.Math.Abs(dx) < 0.8 || System.Math.Abs(dy) < 0.8 || System.Math.Abs(dx - dy) < 0.9 || System.Math.Abs(dx + dy) < 0.9)
                    return Shade(140, 104, 62, n * 6);
                return Clear;
            }
            case BlockRegistry.TileWindmill:
            {
                // vier Flügel aus Segeltuch auf Holzrahmen
                double dx = x - 7.5, dy = y - 7.5;
                if (dx * dx + dy * dy < 2.5) return Shade(110, 80, 48, n * 6);
                bool blade = (dx > 0 && dy < 0 && dx < 7 && -dy < 3.2) || (dx < 0 && dy > 0 && -dx < 7 && dy < 3.2)
                             || (dy > 0 && dx > 0 && dy < 7 && dx < 3.2) || (dy < 0 && dx < 0 && -dy < 7 && -dx < 3.2);
                if (blade) return (x + y) % 4 == 0 ? Shade(110, 80, 48, 0) : Shade(232, 224, 200, n * 8);
                return Shade(150, 112, 66, n * 6 + (x % 4 == 3 ? -18 : 0));
            }
            case BlockRegistry.TileWindmillTop:
                return Shade(150, 112, 66, n * 6 + (x % 4 == 3 ? -18 : 0));
            case BlockRegistry.TileMillTop:
            {
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r < 1.5) return Shade(110, 80, 48, n * 6);
                if (r < 7.5) return Shade(156, 154, 150, n * 10 + (System.Math.Abs(dx - dy) < 0.6 || System.Math.Abs(dx + dy) < 0.6 ? -22 : 0));
                return Shade(120, 118, 114, n * 8);
            }
            case BlockRegistry.TileMillSide:
                return y < 7 ? Shade(150, 148, 144, n * 10 + (y == 6 ? -24 : 0)) : Shade(136, 134, 130, n * 10 + n2 * 6 + (y == 13 ? -20 : 0));
            case BlockRegistry.TileSawTop:
            {
                // Holztisch mit kreisrundem Sägeblatt in der Mitte
                double dx = x - 7.5, dy = y - 7.5;
                if (System.Math.Abs(dx) < 4.5 && System.Math.Abs(dy) < 1.2) return Iron(n, (x % 2 == 0 ? 30 : 0));
                return Wood(n, x, y);
            }
            case BlockRegistry.TileSawSide:
            {
                double dx = x - 7.5, dy = y - 2;
                if (dx * dx + dy * dy < 20 && y < 6) return Iron(n, ((int)(System.Math.Atan2(dy, dx) * 4) % 2 == 0 ? 24 : 0));
                return Wood(n, x, y);
            }
            case BlockRegistry.TileHammerTop:
                return x is >= 5 and <= 10 && y is >= 3 and <= 12 ? Shade(64, 66, 72, n * 6 + (y == 3 ? 20 : 0)) : Wood(n, x, y);
            case BlockRegistry.TileHammerSide:
            {
                if (x >= 3 && x <= 12 && y >= 2 && y <= 5) return Shade(64, 66, 72, n * 6 + (y == 2 ? 24 : 0)); // Hammerkopf
                if (x is 7 or 8 && y > 5 && y < 13) return Shade(118, 84, 50, n * 6);                         // Stiel
                if (y >= 13) return Shade(70, 72, 78, n * 6);                                                   // Amboss
                return Wood(n, x, y);
            }
            case BlockRegistry.TileBlastTop:
            {
                double dx = x - 7.5, dy = y - 7.5;
                return dx * dx + dy * dy < 14 ? Shade(30, 26, 24, n * 6) : BrickPixel(x, y, n, n2, (128, 64, 50));
            }
            case BlockRegistry.TileBlastSide:
            case BlockRegistry.TileBlastLit:
            {
                if (x is 0 or 15) return Iron(n, -10);
                if (y is 2 or 9) return Iron(n, 10);
                bool mouth = x >= 5 && x <= 10 && y >= 11 && y <= 14;
                if (mouth) return tile == BlockRegistry.TileBlastLit ? Shade(255, 130 + (int)(Hashing.Unit(301, x, y, 50) * 100), 30, n * 8) : Shade(30, 26, 24, 0);
                return BrickPixel(x, y, n, n2, (128, 64, 50));
            }
            case BlockRegistry.TileHopperTop:
            {
                bool rim = x < 2 || x > 13 || y < 2 || y > 13;
                if (rim) return Iron(n, x is 0 or 15 || y is 0 or 15 ? -16 : 6);
                double d = System.Math.Max(System.Math.Abs(x - 7.5), System.Math.Abs(y - 7.5));
                return Shade(40, 36, 32, n * 6 + (6 - d) * 4);
            }
            case BlockRegistry.TileHopperSide:
            {
                if (y < 3) return Iron(n, y == 0 ? 20 : 0);
                return Wood(n, x, y);
            }
            case >= BlockRegistry.TileChute0 and < BlockRegistry.TileChute0 + 4:
                return ArrowTop(tile - BlockRegistry.TileChute0, x, y, n, (150, 112, 66), (90, 66, 40));
            case BlockRegistry.TileLever:
            case BlockRegistry.TileLeverOn:
            {
                bool on = tile == BlockRegistry.TileLeverOn;
                if (y >= 11) return Shade(124, 124, 128, n * 8);
                return on ? Shade(80, 170, 70, n * 6) : Shade(118, 84, 50, n * 6);
            }
            case BlockRegistry.TileLeverItem:
            {
                if (y >= 11 && y <= 14 && x >= 3 && x <= 12) return Shade(124, 124, 128, n * 8);
                if (Seg(x, y, 7.5, 11, 11, 3) <= 1.0) return Shade(118, 84, 50, n * 6);
                if (Seg(x, y, 11, 3, 11.5, 2.5) <= 1.6) return Shade(180, 60, 50, n * 6);
                return Clear;
            }
            case BlockRegistry.TileCoalOre:
            {
                double blob = Hashing.Unit(311, x / 3, y / 3, 51) + Hashing.Unit(312, x, y, 52) * 0.35;
                if (blob > 0.95) return Shade(30, 30, 34, n * 10 + (Hashing.Unit(313, x, y, 53) < 0.15 ? 40 : 0));
                return Shade(124, 124, 128, n * 9 + n2 * 10 - (n2 < -0.85 ? 22 : 0));
            }
            case BlockRegistry.TileSteamTop:
            {
                double dx = x - 7.5, dy = y - 7.5;
                if (dx * dx + dy * dy < 6) return Shade(40, 40, 44, n * 6);
                return Iron(n, x is 0 or 15 || y is 0 or 15 ? -20 : 0);
            }
            case BlockRegistry.TileSteamSide:
            case BlockRegistry.TileSteamLit:
            {
                // Kessel mit Nieten, unten eine Feuertür
                bool rivet = (x is 1 or 14) && y % 4 == 1;
                if (rivet) return Shade(190, 190, 196, 0);
                bool door = x >= 5 && x <= 10 && y >= 10 && y <= 14;
                if (door) return tile == BlockRegistry.TileSteamLit ? Shade(255, 120 + (int)(Hashing.Unit(321, x, y, 54) * 100), 30, n * 8) : Shade(40, 40, 44, 0);
                if (y is 3 or 8) return Shade(184, 104, 60, n * 6); // Kupferbänder
                return Iron(n, -(System.Math.Abs(x - 7.5) * 2));
            }
            case BlockRegistry.TilePumpTop:
            {
                double dx = x - 7.5, dy = y - 7.5;
                return dx * dx + dy * dy < 9 ? Shade(184, 104, 60, n * 6) : Iron(n);
            }
            case BlockRegistry.TilePumpSide:
            {
                if (x is 7 or 8 && y < 8) return Shade(184, 104, 60, n * 6); // Kolbenstange
                if (y >= 8) return Iron(n, y == 8 ? 20 : -(System.Math.Abs(x - 7.5) * 2));
                return Iron(n, -20);
            }
            case BlockRegistry.TileWaterPipe:
                return Shade(184, 104, 60, n * 6 + (x % 4 == 0 ? -16 : 0) + (y is 7 or 8 ? 14 : 0));
            case BlockRegistry.TileIrrigator:
            case BlockRegistry.TileIrrigatorWet:
            {
                bool hole = x % 4 == 2 && y % 4 == 2;
                if (hole) return tile == BlockRegistry.TileIrrigatorWet ? Shade(90, 150, 220, n * 10) : Shade(50, 36, 30, 0);
                return Shade(184, 104, 60, n * 6);
            }
            case BlockRegistry.TileWireTop:
            {
                if (y is 7 or 8) return Shade(206, 118, 60, n * 6 + 10); // Draht läuft durch
                return x is >= 6 and <= 9 ? Iron(n, 10) : Wood(n, x, y);
            }
            case BlockRegistry.TileWireSide:
            {
                double dx = x - 7.5, dy = y - 6.5;
                if (dx * dx + dy * dy < 16) return (dx * dx + dy * dy) % 3 < 1 ? Shade(206, 118, 60, n * 6) : Shade(150, 88, 50, n * 6);
                return Iron(n, y > 12 ? -20 : 0);
            }
            case >= BlockRegistry.TileConveyor0 and < BlockRegistry.TileConveyor0 + 4:
                return ArrowTop(tile - BlockRegistry.TileConveyor0, x, y, n, (56, 52, 50), (110, 104, 96));
            case BlockRegistry.TileBelt:
            {
                // Schritt 6: Riemen aus Leder, längs gemasert, an den Rändern genäht
                if (x is 0 or 15) return Shade(40, 30, 24, n * 4);
                double h = Hashing.Unit(509, x, y / 3, 3);
                return Shade(78 + (int)(h * 14), 54 + (int)(h * 10), 36 + (int)(h * 8), n * 5 + (y % 4 == 0 ? -6 : 0));
            }
            case BlockRegistry.TileWaterJet:
            {
                // Schritt 6: Wasserstrahl, hell und in Streifen
                double h = Hashing.Unit(510, x, y / 2, 5);
                return h < 0.35 ? Shade(200, 226, 246, n * 4) : Shade(70, 130, 210, n * 8 + h * 20);
            }
            case BlockRegistry.TileConveyorSide:
            {
                if (y < 3) return Shade(56, 52, 50, n * 6);
                if (y is 6 or 7 && x % 5 == 2) return Iron(n, 20); // Rollen
                return Wood(n, x, y);
            }
            case >= BlockRegistry.TileGrabber0 and < BlockRegistry.TileGrabber0 + 4:
                return ArrowTop(tile - BlockRegistry.TileGrabber0, x, y, n, (128, 130, 138), (230, 140, 40));
            case BlockRegistry.TileGrabberSide:
            {
                if (y < 4 && x >= 4 && x <= 11) return Shade(230, 140, 40, n * 6);
                return Iron(n, x is 0 or 15 ? -16 : 0);
            }
            case BlockRegistry.TileCoal:
                return Lump(tile, x, y, n, (34, 34, 38), (90, 90, 100), 0.12, 6);
            case BlockRegistry.TilePigIron:
                return IngotPixel((86, 84, 88), x, y, n); // Roheisen: dunkle, matte Massel
            case BlockRegistry.TileSlag:
                return Lump(tile, x, y, n, (58, 62, 70), (120, 140, 150), 0.18, 9); // glasig dunkel mit hellen Blasen
            case BlockRegistry.TileCoke:
                // Koks: grau-silbern und porös (viele dunkle Poren), heller als Steinkohle
                return Lump(tile, x, y, n, (104, 104, 110), (40, 40, 44), 0.3, 8);
            case BlockRegistry.TileFlour:
                return Pile(tile, x, y, n, (240, 232, 210), (214, 200, 170), 0.1);
            case BlockRegistry.TileDough:
                return Lump(tile, x, y, n, (232, 206, 160), (250, 236, 200), 0.1, 7);
            case BlockRegistry.TileQuark:
            {
                // Quark: weißer Berg in einer flachen Tonschale
                if (y is >= 10 and <= 13)
                    return System.Math.Abs(x + 0.5 - 8) <= 6.6 - (y - 10) * 0.9 ? Shade(150, 96, 60, n * 8 - (y - 10) * 7) : Clear;
                double dx = (x + 0.5 - 8) / 5.4, dy = (y + 0.5 - 10) / 4.8;
                if (y >= 10 || dx * dx + dy * dy > 1) return Clear;
                return Shade(244, 242, 232, n * 10 - dx * 9 - (y - 7) * 3);
            }
            case BlockRegistry.TileCheeseYoung:
            {
                // Käse im Tuch: Leinenbündel mit Schnur und zwei Zipfeln
                if (y is >= 2 and <= 4 && (x is 6 or 9 || y == 4 && x is 7 or 8)) return Shade(226, 214, 188, n * 8);
                if (y == 5 && x is >= 6 and <= 9) return Shade(116, 88, 54, n * 6);
                double dx = (x + 0.5 - 8) / 5.8, dy = (y + 0.5 - 10) / 4.4;
                if (y < 6 || dx * dx + dy * dy > 1) return Clear;
                bool fold = x is 5 or 10 && y >= 7;
                return Shade(fold ? 188 : 222, fold ? 174 : 210, fold ? 146 : 182, n * 8 - dy * 14);
            }
            case BlockRegistry.TileCheese:
            {
                // Käse: angeschnittener Laib mit Rinde und Löchern
                double top = 4 + (13 - x) * 0.4;
                if (x < 2 || x > 13 || y > 12 || y < top) return Clear;
                if (y >= 12 || x == 13 || y < top + 1) return Shade(206, 140, 36, n * 8);
                bool hole = (x, y) is (5, 10) or (6, 10) or (9, 8) or (10, 8) or (11, 11);
                return hole ? Shade(184, 132, 34, 0) : Shade(246, 204, 82, n * 8);
            }
            // Koch-Plan, Schritt 2: Lehmbackofen und Brot
            case BlockRegistry.TileOvenClay:
                // gebrannter Lehm: warm sandfarben, glatt gestrichen, mit feinen Rissen und Strohstückchen
                return Shade(182, 134, 92, n * 8 + n2 * 9 + ((x * 5 + y * 3) % 23 == 0 ? -34 : 0) + (Hashing.Unit(431, x, y, 3) < 0.05 ? 30 : 0));
            case BlockRegistry.TileOvenSoot:
                return Shade(48, 38, 32, n * 9 + n2 * 7);
            case BlockRegistry.TileOvenItem:
            {
                // Symbol: Kuppelofen mit dunkler Bogenöffnung auf einem Sockel
                double dx = (x + 0.5 - 8) / 7.0, dy = (y + 0.5 - 12) / 9.0;
                if (y >= 12) return y <= 14 && x >= 1 && x <= 14 ? Shade(128, 100, 78, n * 9 - (y - 12) * 9) : Clear;
                if (dx * dx + dy * dy > 1) return Clear;
                double mx = (x + 0.5 - 8) / 3.2, my = (y + 0.5 - 12) / 4.6;
                if (mx * mx + my * my <= 1) return y >= 10 && x is >= 6 and <= 9 ? Shade(240, 130, 40, n * 20) : Shade(40, 30, 26, n * 8);
                return Shade(188, 140, 96, n * 8 - dx * 22 - (y - 6) * 2);
            }
            case BlockRegistry.TileLoafRaw:
                return Shade(232, 208, 164, n * 7 + n2 * 6);
            case BlockRegistry.TileLoafCrust:
                return Shade(168, 100, 42, n * 10 + n2 * 14);
            case BlockRegistry.TileLoaf:
            {
                // Brotlaib: hoch gewölbt, braune Kruste mit drei schrägen Schnitten
                double dx = (x + 0.5 - 8) / 7.0, dy = (y + 0.5 - 11) / 6.0;
                if (y > 13 || dx * dx + dy * dy > 1) return Clear;
                if (y == 13) return Shade(112, 66, 28, n * 6);
                bool cut = y is >= 6 and <= 9 && (x + y) % 4 == 0 && x is >= 3 and <= 12;
                return cut ? Shade(234, 194, 126, n * 6) : Shade(182, 112, 48, n * 8 - dy * 26 - dx * 10);
            }
            case BlockRegistry.TileBreadSlice:
            {
                // Scheibe: gewölbt oben, unten gerade, braune Rinde um helle Krume mit Poren
                bool Inside(int px, int py) => py is >= 3 and <= 13 && (py >= 7 ? px is >= 3 and <= 12
                    : (px + 0.5 - 8) * (px + 0.5 - 8) / 32.0 + (py + 0.5 - 7) * (py + 0.5 - 7) / 17.0 <= 1);
                if (!Inside(x, y)) return Clear;
                if (!Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1)) return Shade(160, 96, 40, n * 8);
                return Hashing.Unit(432, x, y, 4) < 0.14 ? Shade(214, 180, 122, n * 6) : Shade(244, 220, 166, n * 7);
            }
            // Koch-Plan, Schritt 3: Brotbrett und Beläge
            // Koch-Plan, Schritt 4: Pasteten und Rührkuchen
            case BlockRegistry.TilePieTop:
                // Deckel: goldbraun mit kurzen Schlitzen
                return (x + y) % 5 == 0 && x % 4 is 1 or 2 ? Shade(120, 72, 30, n * 6) : Shade(204, 144, 68, n * 9 + n2 * 10);
            case BlockRegistry.TileBatter:
                return Shade(240, 214, 130, n * 6 + n2 * 8);
            case BlockRegistry.TileCakeCrumb:
                return Hashing.Unit(437, x, y, 7) < 0.12 ? Shade(212, 166, 76, n * 6) : Shade(238, 198, 100, n * 7);
            case BlockRegistry.TileRawMeatFill:
                return (x + 2 * y) % 6 == 0 ? Shade(226, 150, 146, n * 6) : Shade(182, 72, 76, n * 12);
            case BlockRegistry.TileRawPoultryFill:
                return (x + 2 * y) % 6 == 0 ? Shade(244, 208, 196, n * 6) : Shade(224, 166, 150, n * 10);
            case BlockRegistry.TileRawPie:
            case BlockRegistry.TilePie:
            {
                // flache Pastete schräg von oben: Rand mit Wellen, roh hell, gebacken goldbraun
                double dx = (x + 0.5 - 8) / 7.0, dy = (y + 0.5 - 8.5) / 4.5;
                bool side = y is >= 9 and <= 13 && dx * dx + (y - 9 + 0.5) * (y - 9 + 0.5) / 20.0 <= 1;
                if (dx * dx + dy * dy > 1 && !side) return Clear;
                var c = tile == BlockRegistry.TilePie ? (R: 190, G: 126, B: 56) : (R: 228, G: 204, B: 160);
                if (dx * dx + dy * dy > 1) return Shade(c.R - 50, c.G - 40, c.B - 24, n * 8);
                if (dx * dx + dy * dy > 0.62) return Shade(c.R, c.G, c.B, n * 8 + (x % 3 == 0 ? -26 : 8));
                return (x + y) % 5 == 0 && x % 3 == 1 ? Shade(c.R - 60, c.G - 50, c.B - 30, 0) : Shade(c.R + 14, c.G + 12, c.B + 8, n * 8);
            }
            case BlockRegistry.TileRawCake:
            case BlockRegistry.TileCake:
            {
                // runder Kuchen: roh in der Tonform, gebacken mit brauner Haube und Obst
                bool baked = tile == BlockRegistry.TileCake;
                double dx = (x + 0.5 - 8) / 6.6, dy = (y + 0.5 - 7) / 3.6;
                if (baked)
                {
                    bool body = y is >= 7 and <= 13 && x is >= 2 and <= 13 && !(y == 13 && x is 2 or 13);
                    if (dx * dx + dy * dy > 1 && !body) return Clear;
                    if (dx * dx + dy * dy <= 1)
                        return (x, y) is (6, 6) or (10, 5) or (8, 8) ? Shade(170, 36, 60, n * 8) : Shade(182, 112, 46, n * 9 + n2 * 8);
                    return Shade(236, 196, 100, n * 8 - (y - 9) * 5);
                }
                bool dish = y is >= 7 and <= 12 && x is >= 2 and <= 13 && !(y == 12 && x is 2 or 13);
                if (dx * dx + dy * dy <= 0.8) return (x, y) is (6, 6) or (10, 7) ? Shade(170, 36, 60, n * 8) : Shade(240, 214, 130, n * 6);
                if (dx * dx + dy * dy <= 1.1 || dish) return Shade(176, 92, 58, n * 8 - (y - 7) * 5);
                return Clear;
            }
            case BlockRegistry.TilePieSlice:
            {
                // Tortenstück von der Seite: Boden, dunkle Füllung, heller Deckel, Spitze nach links
                if (x < 2 || x > 13) return Clear;
                int top = 9 - (x - 2) / 2;
                if (y < top || y > 13) return Clear;
                if (y >= 12 || x == 13) return Shade(186, 122, 52, n * 9);
                if (y <= top + 1) return Shade(212, 154, 76, n * 8);
                return (x + y) % 3 == 0 ? Shade(186, 66, 60, n * 8) : Shade(130, 62, 40, n * 12);
            }
            case BlockRegistry.TileCakeSlice:
            {
                if (x < 2 || x > 13) return Clear;
                int top = 8 - (x - 2) / 3;
                if (y < top || y > 13) return Clear;
                if (y <= top + 1) return Shade(176, 108, 44, n * 9);
                if (y >= 13 || x == 13) return Shade(196, 134, 60, n * 8);
                return (x, y) is (5, 10) or (9, 9) or (11, 11) or (8, 12) ? Shade(170, 36, 60, n * 6) : Shade(238, 200, 104, n * 7);
            }
            case BlockRegistry.TileYolk:
                return Shade(255, 190, 30, n * 8);
            case BlockRegistry.TileCrumb:
                // Schnittfläche: helle Krume mit Poren
                return Hashing.Unit(433, x, y, 5) < 0.13 ? Shade(216, 184, 126, n * 6) : Shade(245, 222, 170, n * 7);
            case BlockRegistry.TileSandwich:
            {
                // zwei Scheiben, dazwischen Braten, Käse und Grün
                if (x < 2 || x > 13 || y < 3 || y > 13 || (x is 2 or 13) && (y is 3 or 13)) return Clear;
                if (y <= 5) return y == 3 ? Shade(150, 88, 36, n * 8) : Shade(194, 126, 58, n * 9);
                if (y == 6) return Shade(245, 222, 170, n * 6);
                if (y == 7) return x % 5 == 2 ? Shade(245, 222, 170, n * 6) : Shade(104, 164, 62, n * 16);
                if (y == 8) return Shade(246, 204, 82, n * 8);
                if (y <= 10) return Shade(146, 72, 46, n * 14 + n2 * 8);
                return y <= 11 ? Shade(245, 222, 170, n * 6) : Shade(170, 104, 46, n * 9 - (y - 12) * 12);
            }
            case BlockRegistry.TileOpenBread:
            {
                // eine Scheibe schräg von oben, mit einem Stück Käse und Grün darauf
                if (x < 2 || x > 13 || y < 5 || y > 13 || (x is 2 or 13) && (y is 5 or 13)) return Clear;
                if (y >= 12 || x == 2 || x == 13 || y == 5) return Shade(166, 102, 44, n * 9);
                if (x is >= 4 and <= 10 && y is >= 7 and <= 10) return (x, y) is (5, 9) or (8, 8) ? Shade(190, 138, 36, 0) : Shade(246, 204, 82, n * 8);
                if (x is >= 10 and <= 12 && y is >= 6 and <= 9) return Shade(104, 164, 62, n * 16);
                return Shade(244, 220, 166, n * 7);
            }
            case BlockRegistry.TileBoardItem:
            {
                // Holzbrett mit Griff und Kerben
                bool handle = x is >= 6 and <= 9 && y is >= 1 and <= 4;
                if (!handle && (x < 2 || x > 13 || y < 4 || y > 13)) return Clear;
                if (handle && x is 7 or 8 && y is 2) return Clear;
                bool edge = y == 13 || !handle && (x is 2 or 13 || y == 4);
                return Shade(184, 138, 86, n * 8 + (edge ? -40 : 0) + ((x * 3 + y) % 11 == 0 ? -18 : 0));
            }
            case >= BlockRegistry.TileTopping0 and <= BlockRegistry.TileTopping0 + Sandwiches.ToppingCount:
                return ToppingPixel(tile - BlockRegistry.TileTopping0, x, y, n, n2);
            case BlockRegistry.TileBread:
            {
                double dx = (x + 0.5 - 8) / 6.4, dy = (y + 0.5 - 9.5) / 4.2;
                double d = dx * dx + dy * dy;
                if (d > 1) return Clear;
                bool cut = (x is 5 or 8 or 11) && y >= 6 && y <= 9;
                return cut ? Shade(236, 196, 130, 0) : Shade(176, 110, 50, n * 8 - dy * 20);
            }
            case BlockRegistry.TileCopperPlate:
            case BlockRegistry.TileIronPlate:
            case BlockRegistry.TileBronzePlate:
            case BlockRegistry.TileSteelPlate:
                return PlatePixel(MetalColor(tile switch
                {
                    BlockRegistry.TileCopperPlate => Metal.Copper,
                    BlockRegistry.TileBronzePlate => Metal.Bronze,
                    BlockRegistry.TileIronPlate => Metal.Iron,
                    _ => Metal.Steel,
                }), x, y, n);
            case BlockRegistry.TileCopperWire:
            {
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r > 6.5 || r < 2.5) return Clear;
                var c = MetalColor(Metal.Copper);
                return ((int)(r * 2)) % 2 == 0 ? Shade(c.R, c.G, c.B, n * 6 + 16) : Shade(c.R, c.G, c.B, n * 6 - 20);
            }
            case BlockRegistry.TileGear:
            {
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                double angle = System.Math.Atan2(dy, dx);
                bool tooth = System.Math.Cos(angle * 8) > 0.2;
                if (r > (tooth ? 7.4 : 5.6) || r < 1.6) return Clear;
                return Shade(150, 112, 66, n * 6 + (r > 5.6 ? 14 : 0));
            }
            case BlockRegistry.TileGrapeSkin:
            {
                // Trauben dicht an dicht: Beeren im Raster, jede zweite Spalte versetzt, mit Glanzpunkt
                int cx = x % 4, cy = (y + x / 4 * 2) % 4;
                bool edge = (cx is 0 or 3) && (cy is 0 or 3);
                if (edge) return Shade(80, 32, 100, n * 6);
                return Shade(138, 62, 160, n * 9 + (cx == 1 && cy == 1 ? 52 : cy == 3 ? -18 : 0));
            }
            case BlockRegistry.TileGrapes:
            {
                // eine Traube mit Stiel und Blatt
                if (x is 7 or 8 && y is >= 1 and <= 4) return Shade(110, 76, 44, n * 6);
                if (x is >= 9 and <= 13 && y is >= 1 and <= 4 && System.Math.Abs(x - 11) + System.Math.Abs(y - 3) <= 3) return Shade(86, 140, 52, n * 10);
                (double X, double Y)[] berries = [(4.5, 6), (8, 5.5), (11.5, 6), (6, 9), (10, 9), (8, 12)];
                foreach (var (bx, by) in berries)
                {
                    double dx = x + 0.5 - bx, dy = y + 0.5 - by, d = dx * dx + dy * dy;
                    if (d <= 5.3) return Shade(108, 46, 128, n * 8 + (dx < 0 && dy < 0 && d < 2 ? 56 : d > 3.6 ? -26 : 0));
                }
                return Clear;
            }
            case BlockRegistry.TileVineLeaf:
            {
                // Weinlaub: gelappte Blätter mit Lücken dazwischen
                (int X, int Y)[] leaves = [(4, 3), (11, 2), (7, 7), (13, 8), (2, 9), (10, 12), (4, 13), (14, 14)];
                for (int i = 0; i < leaves.Length; i++)
                {
                    double dx = x + 0.5 - leaves[i].X, dy = y + 0.5 - leaves[i].Y, d = System.Math.Sqrt(dx * dx + dy * dy);
                    if (d > 2.6 + 0.8 * System.Math.Cos(System.Math.Atan2(dy, dx) * 5 + i)) continue;
                    bool vein = System.Math.Abs(dx) < 0.6 && dy > -1.5;
                    return Shade(72, 128, 46, n * 9 + (vein ? 30 : i % 3 == 0 ? -16 : i % 3 == 1 ? 14 : 0));
                }
                return Clear;
            }
            case BlockRegistry.TileVineItem:
            {
                (double X, double Y, double R)[] blobs = [(5, 4.5, 2.8), (11, 5.5, 2.8), (5.5, 9.5, 2.4)];
                (double X, double Y)[] berries = [(10.5, 9.5), (12.5, 9.5), (11.5, 11.5)];
                foreach (var (bx, by) in berries)
                    if ((x + 0.5 - bx) * (x + 0.5 - bx) + (y + 0.5 - by) * (y + 0.5 - by) <= 1.7) return Shade(108, 46, 128, n * 10);
                foreach (var (bx, by, r) in blobs)
                    if ((x + 0.5 - bx) * (x + 0.5 - bx) + (y + 0.5 - by) * (y + 0.5 - by) <= r * r) return Shade(76, 132, 48, n * 14);
                return x is 7 or 8 && y >= 1 ? Shade(122, 88, 52, n * 8 + (x == 8 ? -14 : 0)) : Clear;
            }
            case BlockRegistry.TilePressItem:
            {
                // Obstpresse von vorn: Ständer, Balken, Spindel, Korb und Beine
                if (x is 7 or 8 && y is >= 1 and <= 7) return Shade(84, 60, 40, n * 6 + (y % 2 == 0 ? 18 : 0));
                if (y == 1 && x is >= 4 and <= 11) return Shade(84, 60, 40, n * 6);
                if (y is 3 or 4 && x is >= 2 and <= 13) return Shade(120, 88, 54, n * 8);
                if (x is 1 or 2 or 13 or 14 && y is >= 3 and <= 14) return Shade(104, 76, 48, n * 8);
                if (y is >= 8 and <= 12 && x is >= 3 and <= 12) return Shade(166, 124, 76, n * 10 + (y == 10 ? -40 : x % 3 == 0 ? -14 : 0));
                return y is 13 or 14 && x is 4 or 11 ? Shade(104, 76, 48, n * 8) : Clear;
            }
            default:
                return RealismPixel(tile, x, y, n, n2);
        }
    }

    /// <summary>Oberseite mit Pfeil in Richtung (0 = Norden, nach oben im Bild; 1 = Osten, rechts; 2 = Süden; 3 = Westen).</summary>
    /// <summary>Nummer in <see cref="Items.Drinks"/> zur Kachel: die Weine haben ihre Kacheln hinter denen der Säfte.</summary>
    private static int DrinkColor(int tile, int juice0, int wine0, int brew0) =>
        tile >= brew0 ? 6 + tile - brew0 : tile >= wine0 ? 3 + tile - wine0 : tile - juice0;

    /// <summary>Bierschaum.</summary>
    private static (byte R, byte G, byte B, byte A) Foam(double n) => Shade(240, 232, 208, n * 12);

    /// <summary>Getränke: Farbe (Reihenfolge wie in <see cref="Items.Drinks"/>: drei Säfte, ihre Weine, Würze, Bier, Wodka).</summary>
    private static (byte R, byte G, byte B, byte A) Juice(int drink, double shade) => drink switch
    {
        0 => Shade(98, 34, 116, shade),
        1 => Shade(166, 30, 62, shade),
        2 => Shade(234, 188, 52, shade),
        3 => Shade(112, 12, 36, shade),
        4 => Shade(122, 20, 92, shade),
        5 => Shade(226, 214, 140, shade),
        6 => Shade(128, 76, 34, shade),
        7 => Shade(212, 146, 28, shade),
        8 => Shade(164, 212, 236, shade),
        9 => Shade(206, 128, 12, shade), // Honig
        _ => Shade(232, 180, 62, shade), // Met
    };

    /// <summary>Getränke, Teil 5: Wabenmasse, Strohwulst, Flugloch, die Symbole der Körbe, Honigwabe und Wachs.</summary>
    private static (byte R, byte G, byte B, byte A) BeePixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case BlockRegistry.TileHive: // Wabenschichten, dazwischen dunkle Fugen
                if (y % 4 == 3) return Shade(128, 82, 30, n * 8);
                return (x + y / 4 * 2) % 4 == 0 ? Shade(172, 114, 40, n * 8) : Shade(210, 150, 56, n * 10 + n2 * 10);
            case BlockRegistry.TileSkepStraw: // Strohwülste, mit Weide gebunden
                if ((x + y / 4 * 3) % 6 == 0) return Shade(132, 100, 52, n * 8);
                return Shade(206, 168, 86, n * 12 + (y % 4 == 0 ? 20 : y % 4 == 3 ? -44 : 0));
            case BlockRegistry.TileSkepHole:
                return Shade(48, 32, 20, n * 6);
            case BlockRegistry.TileSkepHoleFull:
                return Shade(255, 206, 42, n * 8 + (y % 5 == 0 ? -30 : 0));
            case BlockRegistry.TileSkepItem:
            case BlockRegistry.TileSkepBeesItem:
            {
                if (tile == BlockRegistry.TileSkepBeesItem && ((x is 2 or 3 && y == 3) || (x is 13 or 14 && y == 6) || (x is 11 or 12 && y == 1)))
                    return x % 2 == 0 ? Shade(48, 36, 20, n * 6) : Shade(232, 188, 40, n * 6);
                double dx = (x + 0.5 - 8) / 6.2, dy = (y + 0.5 - 14.5) / 11.5;
                if (y > 14 || dx * dx + dy * dy > 1) return y == 3 && x is 7 or 8 ? Shade(160, 126, 60, n * 8) : Clear;
                if (y >= 12 && x >= 7 && x <= 8) return Shade(48, 32, 20, n * 6);
                return Shade(206, 168, 86, n * 10 + (y % 3 == 0 ? 18 : y % 3 == 2 ? -40 : 0) - (dx > 0.4 ? 22 : 0));
            }
            case BlockRegistry.TileHoneycomb: // Sechsecke, versetzt
            {
                if (x < 2 || x > 13 || y < 3 || y > 13 || (x is 2 or 13) && (y is 3 or 13)) return Clear;
                int ox = y / 4 % 2 * 2;
                if (y % 4 == 0 || (x + ox) % 4 == 0) return Shade(236, 186, 72, n * 8);
                return Shade(194, 120, 22, n * 14 + n2 * 10);
            }
            default: // Bienenwachs: ein runder, gelber Laib
            {
                double dx = (x + 0.5 - 8) / 5.5, dy = (y + 0.5 - 9.5) / 4;
                if (dx * dx + dy * dy > 1) return Clear;
                return Shade(232, 196, 96, n * 6 + (dy < -0.35 ? 22 : dy > 0.35 ? -30 : 0));
            }
        }
    }

    /// <summary>Symbol der Destille: Kupferkessel mit Helm, Rohr hinüber zum Kühlfass.</summary>
    private static (byte R, byte G, byte B, byte A) StillPixel(int x, int y, double n)
    {
        double dx = (x + 0.5 - 5.5) / 4.6, dy = (y + 0.5 - 10.5) / 3.8;
        if (dx * dx + dy * dy <= 1) return Shade(188, 112, 66, n * 8 + (dx < -0.3 ? 24 : dx > 0.4 ? -22 : 0)); // Kessel
        if (x is >= 4 and <= 6 && y is >= 4 and <= 6) return Shade(204, 128, 78, n * 7 + (x == 4 ? 14 : 0)); // Helm
        if (y == 3 && x is >= 5 and <= 12 || x == 12 && y is >= 3 and <= 7) return Shade(212, 138, 88, n * 6); // Rohr
        if (x is >= 10 and <= 15 && y is >= 8 and <= 14) // Kühlfass
            return y is 9 or 13 ? Shade(70, 66, 66, n * 6) : y == 8 ? Shade(64, 110, 200, n * 8) : Shade(150, 112, 70, n * 10 + (x % 2 == 0 ? -12 : 0));
        return y >= 14 && x is 1 or 9 ? Shade(58, 60, 66, n * 6) : Clear; // Füße
    }

    /// <summary>Tonbecher von schräg oben, roh grau, gebrannt rot; mit Getränk sieht man es im Becher stehen.</summary>
    private static (byte R, byte G, byte B, byte A) CupPixel(int x, int y, double n, int drink, bool raw)
    {
        var (r, g, b) = raw ? (146, 148, 164) : (176, 100, 62);
        double ex = (x + 0.5 - 8) / 4.2, ey = (y + 0.5 - 5) / 2.2, mouth = ex * ex + ey * ey;
        if (mouth <= 1) return mouth > 0.55 ? Shade(r, g, b, n * 6 + 22) : drink == 7 ? Foam(n) : drink >= 0 ? Juice(drink, n * 8) : Shade(r, g, b, n * 6 - 46);
        double half = 4.2 - System.Math.Max(0, y - 10) * 0.45;
        if (y < 5 || y > 14 || System.Math.Abs(x + 0.5 - 8) > half) return Clear;
        return Shade(r, g, b, n * 7 + (x + 0.5 - 8 < -2 ? 14 : x + 0.5 - 8 > 2 ? -20 : 0));
    }

    /// <summary>Koch-Plan, Schritt 3: die Beläge, wie sie auf dem Brot liegen (Reihenfolge wie in <see cref="Sandwiches"/>, dahinter Rührei).</summary>
    private static (byte R, byte G, byte B, byte A) ToppingPixel(int topping, int x, int y, double n, double n2)
    {
        // einzelne hellere Punkte, damit kleine Stücke nicht einfarbig wirken
        bool glint = Hashing.Unit(436, x, y, topping) < 0.16;
        return topping switch
        {
            0 => (x + 2 * y) % 7 == 0 ? Shade(188, 112, 78, n * 8) : Shade(128, 62, 40, n * 12 + n2 * 10), // Braten
            1 => (x + 2 * y) % 7 == 0 ? Shade(240, 214, 170, n * 6) : Shade(204, 158, 98, n * 10 + n2 * 10), // Geflügel
            2 => (x % 5, y % 6) is (1, 2) or (2, 2) or (3, 5) ? Shade(198, 146, 36, n * 4) : Shade(248, 208, 84, n * 6), // Käse
            3 => Shade(242, 240, 228, n * 6 + n2 * 9), // Quark
            4 => Shade(252, 246, 226, n * 5), // Spiegelei (der Dotter ist ein eigener Quader)
            5 => Shade(234, 218, 170, n * 10 + n2 * 12), // Schmalz
            6 => glint ? Shade(252, 176, 82, n * 6) : Shade(234, 122, 28, n * 8), // Möhre
            7 => (x + y) % 3 == 0 ? Shade(186, 128, 186, n * 6) : Shade(238, 232, 224, n * 6), // Zwiebel
            8 => glint ? Shade(160, 96, 164, n * 8) : Shade(232, 222, 228, n * 6), // Rübe
            9 => (x + y) % 7 == 0 ? Shade(172, 210, 126, n * 8) : Shade(112, 170, 74, n * 14 + n2 * 10), // Kohl
            10 => glint ? Shade(248, 238, 200, n * 6) : Shade(222, 200, 142, n * 8), // Pastinake
            11 => (x * 2 + y) % 6 == 0 ? Shade(246, 178, 84, n * 6) : Shade(226, 128, 36, n * 10 + n2 * 8), // Kürbis
            12 => x % 3 == 0 ? Shade(232, 238, 208, n * 6) : Shade(182, 208, 150, n * 9), // Fenchel
            13 => glint ? Shade(232, 190, 122, n * 8) : Shade(186, 134, 72, n * 10), // Erdnüsse
            14 => glint ? Shade(230, 110, 140, n * 8) : (x / 3 + y / 3) % 2 == 0 ? Shade(178, 34, 56, n * 14) : Shade(92, 40, 128, n * 14), // Beeren
            16 => (x + y / 2) % 5 == 0 ? Shade(168, 106, 50, n * 10) : Shade(224, 170, 92, n * 12 + n2 * 14), // Fisch, in Blättern
            15 => (x == y || x + y == 15 || x % 8 == 0) ? Shade(214, 168, 30, n * 6) : Shade(250, 218, 66, n * 9), // Ananas
            _ => Hashing.Unit(434, x / 2, y / 2, 6) is var lump && Hashing.Unit(435, x, y, 6) < 0.06 ? Shade(96, 152, 62, n * 10)
                : Shade(246, 198, 62, n * 10 + (lump - 0.5) * 56), // Rührei in Flocken, etwas Grün
        };
    }

    private static (byte R, byte G, byte B, byte A) ArrowTop(int facing,int x, int y, double n, (int R, int G, int B) bg, (int R, int G, int B) arrow)
    {
        // In Richtung Norden zeichnen, dann drehen.
        int ax = x, ay = y;
        switch (facing & 3)
        {
            case 1: ax = y; ay = 15 - x; break;
            case 2: ax = 15 - x; ay = 15 - y; break;
            case 3: ax = 15 - y; ay = x; break;
        }
        bool shaft = ay >= 6 && ay <= 13 && System.Math.Abs(ax - 7.5) <= 1;
        bool head = ay >= 2 && ay <= 7 && System.Math.Abs(ax - 7.5) <= ay - 1.5;
        if (shaft || head) return Shade(arrow.R, arrow.G, arrow.B, n * 6);
        bool rim = x is 0 or 15 || y is 0 or 15;
        return Shade(bg.R, bg.G, bg.B, n * 6 + (rim ? -18 : 0) + (ay % 4 == 1 ? -8 : 0));
    }
}
