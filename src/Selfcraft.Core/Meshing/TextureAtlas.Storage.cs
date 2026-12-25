using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Lagerblöcke (Truhen, Fass, Vorratsgefäß, Legenest, Futtertrog, Schränke, Lagerbrett, Lagerleitung, Lagerzugang,
/// Lagermelder), gleich in 32 × 32 gezeichnet. Die Modelle legen die Textur nach der Lage im Block an (Spalte = 2 × x oder z, Zeile =
/// 2 × (16 − y)); was nur an einer Stelle sitzen soll (Pfeilschild, Zifferblatt, Schranktüren, Fächer), steht deshalb genau dort.
/// Die Modelle stehen in Models.Storage.cs.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Fein gezeichnete Kachel eines Lagerblocks, oder null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? StorageTexel(int tile, int x, int y)
    {
        if (tile >= BlockRegistry.TileStoreIcon0 && tile < BlockRegistry.TileStoreEnd || tile == BlockRegistry.TileVesselItem)
            return StorageIcons.GetOrAdd(tile, DrawStorageIcon)[y * TileSize + x];
        if (tile >= BlockRegistry.TileCupboard0 && tile < BlockRegistry.TileCupboard0 + 4) return CupboardFront(tile - BlockRegistry.TileCupboard0 + 1, x, y);
        if (tile >= BlockRegistry.TileTerminal0 && tile < BlockRegistry.TileTerminal0 + 6)
        {
            int k = tile - BlockRegistry.TileTerminal0;
            return k % 2 == 0 ? BoardFrame(k / 2 + 1, x, y) : StockBoard(k / 2 + 1, x, y);
        }
        double n = Hashing.Unit(tile * 7919, x, y, 1) * 2 - 1;
        switch (tile)
        {
            case BlockRegistry.TileTerminal4: return StockBoard(4, x, y);
            case BlockRegistry.TileTerminal4Top: return BoardFrame(4, x, y);
            case BlockRegistry.TileChestSide: return ChestBoards(x, y, n);
            case BlockRegistry.TileChestTop: return LidBoards(x, y, n);
            case BlockRegistry.TileInputChest: return ArrowPlate(down: true, x, y, n);
            case BlockRegistry.TileOutputChest: return ArrowPlate(down: false, x, y, n);
            case BlockRegistry.TileStoreIron: return StoreIronPixel(x, y, n);
            case BlockRegistry.TileStoreFrame:
                return Shade(116, 80, 48, System.Math.Sin((x + Fbm(61, x, y * 0.3, 16) * 5) * 1.3) * 7 + n * 6);
            case BlockRegistry.TileBrass: return StoreBrassPixel(x, y, n);
            case BlockRegistry.TilePipe:
                // Holzleitung: gemasert, mit feinen Ringen
                return Shade(158, 114, 66, System.Math.Sin((x + y + Fbm(62, x, y, 8) * 6) * 0.79) * 8 + n * 7);
            case BlockRegistry.TileRope: return HempRope(6055, x, y, (164, 144, 109));
            case BlockRegistry.TileHenboxSide: return Willow(x, y);
            case BlockRegistry.TileWickerRim: return WillowRim(x, y);
            case BlockRegistry.TileStraw:
            case BlockRegistry.TileHenboxTop: return Stalks(6031, x, y, StrawColor, lying: false);
            case BlockRegistry.TileTroughSide: return TroughBoards(x, y, n);
            case BlockRegistry.TileTroughTop:
                return Shade(104, 76, 48, (x % 6 == 2 ? -20 : 0) + Fbm(63, x, y, 8) * 16 + n * 5);
            case BlockRegistry.TileBarrelSide: return Staves(x, y, n);
            case BlockRegistry.TileBarrelTop: return BarrelHead(x, y, n);
            case BlockRegistry.TileVesselSide: return StorageJar(x, y);
            case BlockRegistry.TileVesselTop: return JarShoulder(x, y);
            case BlockRegistry.TileLedger: return Ledger(x, y, n);
            case BlockRegistry.TileGauge: return Gauge(x, y, n);
            case BlockRegistry.TilePortMouth: return PortMouth(x, y, n);
            case BlockRegistry.TileStoragePort: return PortCrate(x, y, n);
            case BlockRegistry.TileAlarm: return BellMetal(on: false, x, y, n);
            case BlockRegistry.TileAlarmOn: return BellMetal(on: true, x, y, n);
            default: return null;
        }
    }

    /// <summary>Für das 16er-Raster (<see cref="Pixel"/>): jeder zweite Bildpunkt der feinen Zeichnung.</summary>
    private static (byte R, byte G, byte B, byte A)? StorageCoarse(int tile, int x, int y) => StorageTexel(tile, x * 2, y * 2);

    // ---------------- Truhen ----------------

    /// <summary>Waagerechte Eichenbohlen, drei Pixel hoch, mit dunklen Fugen, heller Ober- und dunkler Unterkante.</summary>
    private static (byte, byte, byte, byte) ChestBoards(int x, int y, double n)
    {
        int board = (y + 4) / 6, row = (y + 4) % 6;
        if (row == 5) return Shade(52, 34, 20, n * 5);
        double tone = (Hashing.Unit(71, board, 0, 0) - 0.5) * 20;
        double grain = System.Math.Sin((y + Fbm(72 + board, x * 0.25, y, 16) * 4) * 2.3) * 6;
        double kx = 3 + Hashing.Unit(73, board, 1, 0) * 26, ky = board * 6 - 2;
        double knot = board % 2 == 0 && (x - kx) * (x - kx) / 5 + (y - ky) * (y - ky) < 2.4 ? -24 : 0;
        return Shade(170, 120, 68, tone + grain + knot + (row == 0 ? 20 : row == 4 ? -18 : 0) + n * 5);
    }

    /// <summary>Deckelbretter quer (von oben gesehen), an den Enden genagelt.</summary>
    private static (byte, byte, byte, byte) LidBoards(int x, int y, double n)
    {
        int board = (y + 4) / 8, row = (y + 4) % 8;
        if (row == 7) return Shade(54, 36, 22, n * 5);
        if (row is 3 or 4 && x is 1 or 2 or 29 or 30) return Shade(74, 70, 72, row == 3 ? 30 : -10);
        double tone = (Hashing.Unit(74, board, 0, 0) - 0.5) * 18;
        double grain = System.Math.Sin((y + Fbm(75 + board, x * 0.25, y, 16) * 5) * 1.9) * 6;
        return Shade(178, 128, 74, tone + grain + (row == 0 ? 18 : row == 6 ? -14 : 0) + n * 5);
    }

    /// <summary>Annahme- und Ausgabetruhe: Bohlen mit Messingschild (Spalten 10–21, Zeilen 21–29), darauf der Pfeil.</summary>
    private static (byte, byte, byte, byte) ArrowPlate(bool down, int x, int y, double n)
    {
        if (x < 10 || x > 21 || y < 21 || y > 29) return ChestBoards(x, y, n);
        if (x is 10 or 21 || y is 21 or 29) return Shade(128, 98, 40, n * 8);
        int ay = down ? y - 22 : 28 - y; // 0 am Ende des Schafts, 6 an der Spitze
        double half = ay switch { 0 or 1 => 2, 2 => 5, 3 => 4, 4 => 3, 5 => 2, _ => 1 };
        if (System.Math.Abs(x + 0.5 - 16) <= half) return down ? Shade(36, 134, 46, n * 8) : Shade(206, 80, 20, n * 8);
        return Shade(238, 214, 142, n * 6 - (y - 21) * 2);
    }

    /// <summary>Geschmiedetes Eisen, gehämmert, mit kleinen Nietköpfen dort, wo Bänder und Winkel der Truhen liegen.</summary>
    private static (byte, byte, byte, byte) StoreIronPixel(int x, int y, double n)
    {
        if (x is 3 or 8 or 24 or 28)
        {
            if (y % 8 == 3) return Shade(128, 130, 142, 0);
            if (y % 8 == 4) return Shade(40, 40, 46, 0);
        }
        return Shade(70, 72, 82, Value(76, x, y, 4) * 9 + Value(77, x, y, 2) * 4 + n * 4);
    }

    private static (byte, byte, byte, byte) StoreBrassPixel(int x, int y, double n)
    {
        int k = (x + y) % 16;
        double sheen = k < 3 ? 34 : k < 5 ? 16 : k is >= 9 and < 12 ? -20 : 0;
        double speck = Hashing.Unit(78, x, y, 3) < 0.04 ? -26 : 0;
        return Shade(204, 162, 72, sheen + speck + n * 6);
    }

    // ---------------- Fass, Gefäß, Nest, Trog ----------------

    /// <summary>Fassdauben: senkrecht, zwei Pixel breit, jede mit eigenem Ton und heller Kante.</summary>
    private static (byte, byte, byte, byte) Staves(int x, int y, double n)
    {
        int stave = x / 4, col = x % 4;
        if (col == 3) return Shade(54, 34, 20, n * 6);
        double tone = (Hashing.Unit(81, stave, 0, 0) - 0.5) * 24;
        double grain = System.Math.Sin((x * 2.6 + Fbm(82 + stave, x, y * 0.25, 16) * 6)) * 7;
        return Shade(164, 110, 62, tone + grain + (col == 0 ? 18 : col == 2 ? -10 : 0) + n * 6);
    }

    /// <summary>Fassboden: Bretter mit Fugen, zum Rand hin der Schatten der Kimme, in der Mitte ein Brandzeichen.</summary>
    private static (byte, byte, byte, byte) BarrelHead(int x, int y, double n)
    {
        int row = (y + 1) % 7;
        if (row == 0) return Shade(62, 40, 24, n * 5);
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16, r = System.Math.Sqrt(dx * dx + dy * dy);
        double mark = System.Math.Abs(r - 3.6) < 0.8 ? -40 : 0;
        double rim = r > 9.4 ? -26 : r > 8.4 ? 14 : 0;
        double tone = (Hashing.Unit(83, (y + 1) / 7, 0, 0) - 0.5) * 16;
        return Shade(176, 126, 74, tone + rim + mark + (row == 1 ? 14 : 0) + System.Math.Sin((y + Fbm(84, x * 0.3, y, 8) * 4) * 2.1) * 5 + n * 5);
    }

    /// <summary>Raue Trogbretter mit Fugen und abgewetzten Stellen.</summary>
    private static (byte, byte, byte, byte) TroughBoards(int x, int y, double n)
    {
        int row = (y + 2) % 5;
        if (row == 4) return Shade(56, 38, 24, n * 5);
        double tone = (Hashing.Unit(88, (y + 2) / 5, 0, 0) - 0.5) * 18;
        return Shade(156, 112, 66, tone + Fbm(89, x, y * 2, 8) * 16 + (row == 0 ? 14 : 0) + n * 7);
    }

    // ---------------- Schränke und Lagerbrett ----------------

    /// <summary>
    /// Schrankfront (Stufe 1–4): oben (Zeilen 4–11) das offene Fach mit Vorräten, unten (Zeilen 14–29) zwei Rahmentüren mit
    /// erhabener Füllung. Die Seiten sehen genauso aus.
    /// </summary>
    private static (byte, byte, byte, byte) CupboardFront(int tier, int x, int y)
    {
        double n = Hashing.Unit(4321 + tier, x, y, 2) * 2 - 1;
        var (frame, panel) = tier switch
        {
            1 => ((162, 116, 68), (182, 136, 82)),
            2 => ((112, 62, 40), (140, 76, 46)),
            3 => ((126, 88, 54), (148, 106, 66)),
            _ => ((100, 106, 120), (124, 132, 148)),
        };
        if (y is >= 4 and <= 12)
        {
            if (y >= 11) return Shade(frame.Item1, frame.Item2, frame.Item3, n * 5 + (y == 11 ? 20 : -14));
            if (x < 5 || x > 26) return Shade(30, 21, 15, n * 4);
            // vier Dinge im Fach, je fünf Spalten breit
            int slot = (x - 5) / 6, lx = (x - 5) % 6, ly = y - 5;
            if (lx < 5 && ShelfGood((slot + tier - 1) % 4, lx, ly) is { } good) return Shade(good.Item1, good.Item2, good.Item3, n * 7 - ly * 2);
            return Shade(40, 28, 20, n * 4 + (y == 4 ? -14 : 0));
        }
        if (y is >= 14 and <= 29)
        {
            if (x is 15 or 16) return Shade(36, 24, 16, n * 4); // Fuge zwischen den Türen
            int lx = x < 16 ? x - 3 : x - 17; // Türblatt 3..14 und 17..28
            if (lx < 0 || lx >= 12) return Shade(frame.Item1, frame.Item2, frame.Item3, n * 5 - 30);
            int ly = y - 14;
            if (tier == 3 && ly is 3 or 4 or 11 or 12) return StoreIronPixel(x, ly is 3 or 11 ? 2 : 4, n);
            if (tier == 4 && lx is 1 or 10 && ly is 1 or 8 or 14) return Shade(214, 176, 90, n * 6);
            if (lx == 0 || ly == 0) return Shade(frame.Item1, frame.Item2, frame.Item3, 30 + n * 5);
            if (lx == 11 || ly == 15) return Shade(frame.Item1, frame.Item2, frame.Item3, -34 + n * 5);
            if (lx is >= 3 and <= 8 && ly is >= 3 and <= 12)
            {
                if (lx == 3 || ly == 3) return Shade(panel.Item1, panel.Item2, panel.Item3, -44 + n * 5);
                if (lx == 8 || ly == 12) return Shade(panel.Item1, panel.Item2, panel.Item3, 34 + n * 5);
                if (tier == 2 && System.Math.Abs(lx - 5.5) + System.Math.Abs(ly - 7.5) * 0.7 < 2.2) return Shade(204, 164, 72, n * 8);
                return Shade(panel.Item1, panel.Item2, panel.Item3, (lx % 3 == 0 && tier < 4 ? -10 : 0) + n * 6);
            }
            return Shade(frame.Item1, frame.Item2, frame.Item3, (tier < 4 ? System.Math.Sin((x + Fbm(91, x, y * 0.3, 16) * 4) * 1.7) * 7 : 0) + n * 5);
        }
        return Shade(frame.Item1, frame.Item2, frame.Item3, n * 6 - 12);
    }

    /// <summary>Kleines Ding im Schrankfach (5 × 6): Krug, Sack, Barren, Käse; null = leer.</summary>
    private static (int R, int G, int B)? ShelfGood(int kind, int x, int y) => kind switch
    {
        0 => y == 0 ? (x == 2 ? (120, 84, 50) : null) : y == 1 ? (x is >= 1 and <= 3 ? (196, 112, 70) : null)
            : y >= 5 && x is 0 or 4 ? null : (x == 1 && y is 2 or 3 ? (222, 148, 100) : (178, 96, 58)),
        1 => y == 0 ? (x is 1 or 3 ? (206, 182, 136) : null) : y == 1 ? (x == 2 ? (120, 80, 44) : null)
            : y == 2 && x is 0 or 4 ? null : (x == 1 ? (222, 200, 154) : (190, 166, 118)),
        2 => y < 2 ? null : y is 2 or 4 ? (x is >= 1 and <= 3 ? (232, 150, 100) : null) : y == 3 ? (x is >= 1 and <= 3 ? (170, 90, 56) : null)
            : (192, 108, 68),
        _ => y < 2 ? null : y == 2 && x is 0 or 4 ? null : y == 2 ? (252, 214, 108) : x == 1 && y == 4 ? (196, 146, 52) : (232, 184, 70),
    };

    /// <summary>Rahmen und Rückwand des Lagerbretts je Stufe: Eiche, Mahagoni, Nussbaum, genietetes Stahlblech.</summary>
    private static (byte, byte, byte, byte) BoardFrame(int tier, int x, int y)
    {
        double n = Hashing.Unit(4400 + tier, x, y, 2) * 2 - 1;
        if (tier == 4)
        {
            if (x % 8 is 3 or 4 && y % 8 is 3 or 4) return Shade(186, 190, 204, x % 8 == 3 && y % 8 == 3 ? 30 : -30);
            return Shade(108, 114, 130, Value(92, x, y, 4) * 8 + n * 4);
        }
        var (r, g, b) = tier switch { 1 => (172, 124, 72), 2 => (128, 66, 42), _ => (96, 66, 44) };
        double grain = System.Math.Sin((y + x * 0.12 + Fbm(93 + tier, x * 0.3, y, 16) * 5) * 1.6) * 9;
        return Shade(r, g, b, grain + n * 6);
    }

    /// <summary>
    /// Vorderseite des Lagerbretts (Spalten und Zeilen 4–27): oben ein Messingstreifen fürs Zifferblatt, darunter zwei Reihen zu je
    /// drei Fächern mit den Vorräten und je ein Messingschild mit Zählstrichen.
    /// </summary>
    private static (byte, byte, byte, byte) StockBoard(int tier, int x, int y)
    {
        double n = Hashing.Unit(4500 + tier, x, y, 2) * 2 - 1;
        var back = tier switch { 1 => (84, 58, 36), 2 => (52, 84, 60), 3 => (66, 46, 34), _ => (56, 68, 90) };
        if (y is >= 4 and <= 9)
        {
            if (y is 4 or 9) return Shade(120, 92, 40, n * 6);
            if (x is 6 or 25 && y is 6 or 7) return Shade(90, 66, 30, y == 6 ? 34 : -10); // Schrauben
            return StoreBrassPixel(x, y, n);
        }
        bool row1 = y is >= 10 and <= 16, row2 = y is >= 19 and <= 25;
        int col = x is >= 5 and <= 11 ? 0 : x is >= 13 and <= 19 ? 1 : x is >= 21 and <= 27 ? 2 : -1;
        if ((row1 || row2) && col >= 0)
        {
            int lx = x - (5 + col * 8), ly = y - (row1 ? 10 : 19);
            int cell = col + (row1 ? 0 : 3);
            if (StockGood(tier, cell, lx, ly, n) is { } good) return good;
            // Nische: oben und links im Schatten, unten eine helle Kante
            return Shade(back.Item1, back.Item2, back.Item3, ly == 0 ? -34 : lx == 0 ? -24 : ly == 6 ? 8 : -12 + n * 3);
        }
        if (y is 17 or 18 or 26 or 27 && col >= 0)
        {
            int lx = x - (5 + col * 8);
            if (lx is 0 or 6) return Shade(back.Item1, back.Item2, back.Item3, n * 4);
            bool tick = y is 17 or 26 && lx % 2 == 1 && lx <= 1 + (int)(Hashing.Unit(95, tier, col, y) * 3) * 2;
            return tick ? Shade(60, 40, 20, 0) : Shade(214, 176, 88, y is 17 or 26 ? 18 : -18);
        }
        return Shade(back.Item1, back.Item2, back.Item3, n * 5 + 6);
    }

    // Die Vorräte in den Fächern, 7 × 7: '.' leer, 'h' hell, 'm' mittel, 'd' dunkel
    private static readonly string[][] GoodShapes =
    [
        [".......", ".......", "..hhh..", "..mmd..", "hhhhhhh", "mmddmmd", "dd.d.dd"],   // 0 Barren
        [".......", ".h...h.", "..hdh..", ".hmmmd.", "hmmmmmd", "hmmmmmd", ".ddddd."],   // 1 Sack
        ["..ddd..", "..hmd..", ".hmmmd.", "hhmmmmd", "hhmmmmd", ".hmmmd.", "..ddd.."],   // 2 Krug
        [".......", "..ddd..", ".dhhhd.", "dddmddd", "dhhdhhd", "dhmdhmd", ".dd.dd."],   // 3 Stammholz
        [".......", "...d...", "..hmd..", ".hmdmm.", "hmmhmmd", "mmdmmdm", ".dd.dd."],   // 4 Beeren
        [".......", ".......", "..hhm..", ".hmmmm.", "hmmdhmd", "mmmmmmd", ".ddddd."],   // 5 Erz und Stein
        [".......", ".......", "..hhh..", ".hmdmh.", "hmmmmmd", "mmmmmdd", ".ddddd."],   // 6 Brot
        ["..d.d..", ".dhdhd.", "dhm.mhd", ".h...m.", "dmd.dmd", ".dmdmd.", "..d.d.."],   // 7 Zahnrad
    ];

    /// <summary>Was in Fach <paramref name="cell"/> (0–5) eines Lagerbretts der Stufe <paramref name="tier"/> liegt.</summary>
    private static (byte, byte, byte, byte)? StockGood(int tier, int cell, int x, int y, double n)
    {
        // je Stufe sechs Dinge: (Form, Farbe)
        (int Shape, (int R, int G, int B) Color)[] goods = tier switch
        {
            1 => [(0, (214, 122, 76)), (1, (206, 180, 128)), (3, (190, 138, 82)), (2, (190, 104, 64)), (4, (206, 48, 60)), (5, (150, 148, 150))],
            2 => [(6, (210, 146, 70)), (0, (198, 150, 80)), (4, (146, 70, 160)), (1, (178, 190, 112)), (2, (190, 104, 64)), (3, (170, 120, 70))],
            3 => [(0, (172, 178, 190)), (5, (188, 110, 70)), (2, (110, 140, 170)), (4, (232, 170, 52)), (1, (206, 180, 128)), (6, (210, 146, 70))],
            _ => [(7, (206, 168, 82)), (0, (196, 208, 226)), (5, (232, 196, 74)), (2, (190, 104, 64)), (7, (170, 178, 192)), (0, (214, 122, 76))],
        };
        var (shape, c) = goods[cell];
        char ch = GoodShapes[shape][y][x];
        return ch switch
        {
            'h' => Shade(c.R, c.G, c.B, 36 + n * 6),
            'm' => Shade(c.R, c.G, c.B, n * 8),
            'd' => Shade(c.R, c.G, c.B, -48 + n * 6),
            _ => null,
        };
    }

    /// <summary>Lagerbuch: oben an den Seiten (Zeilen 0–3) Seitenschnitt, sonst Leder mit Goldrand (Deckel von oben).</summary>
    private static (byte, byte, byte, byte) Ledger(int x, int y, double n)
    {
        if (y < 4) return Shade(232, 218, 180, (y % 2 == 1 ? -30 : 0) + n * 5);
        bool gilt = (x is 9 or 22 && y is >= 11 and <= 20) || (y is 11 or 20 && x is >= 9 and <= 22);
        if (gilt) return Shade(212, 170, 74, n * 8);
        if (y is 15 or 16 && x is >= 13 and <= 18) return Shade(228, 212, 170, n * 6); // Schildchen
        return Shade(122, 52, 34, Value(96, x, y, 4) * 10 + n * 5);
    }

    /// <summary>
    /// Messingstreifen des Lagerbretts: in der Mitte (Spalte 16, Zeile 7) ein kleines Zifferblatt mit rotem Zeiger, links und rechts
    /// je ein Drehknopf.
    /// </summary>
    private static (byte, byte, byte, byte) Gauge(int x, int y, double n)
    {
        double dx = x + 0.5 - 16, dy = y + 0.5 - 7, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r <= 3.6)
        {
            if (r > 2.7) return Shade(104, 78, 34, -(dx + dy) * 8);
            if (Seg(x, y, 16, 7.5, 17.5, 5.5) <= 0.45) return Shade(150, 36, 28, 0);
            if (r > 1.8 && (x + y) % 2 == 0) return Shade(112, 96, 66, 0);
            return Shade(216, 204, 166, n * 4 - r * 4);
        }
        foreach (int cx in new[] { 8, 23 })
        {
            double kx = x - cx, ky = y - 6.5;
            if (kx is >= 0 and <= 1 && ky is >= -0.5 and <= 0.5) return Shade(232, 196, 108, kx * -20);
            if (kx is >= 0 and <= 1 && ky is > 0.5 and <= 1.5) return Shade(110, 82, 34, 0);
        }
        return StoreBrassPixel(x, y, n);
    }

    /// <summary>Öffnung des Lagerzugangs: Eisenplatte mit Nieten, Messingwulst und dunklem Loch in der Mitte.</summary>
    private static (byte, byte, byte, byte) PortMouth(int x, int y, double n)
    {
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r < 3.6) return Shade(24, 18, 14, n * 4 + (dy > 0 ? r * 4 : 0));
        if (r < 5.4) return Shade(206, 164, 76, -(dx + dy) * 8 + n * 5);
        if (x is 11 or 20 && y is 11 or 20) return Shade(150, 152, 164, 0);
        return Shade(78, 80, 92, -(dx + dy) * 1.5 + n * 5);
    }

    /// <summary>
    /// Kiste des Lagerzugangs: Bohlen mit zwei Schildern (Spalten 9–22); oben ein grüner Pfeil nach rechts (hinein), unten ein
    /// orangefarbener nach links (heraus).
    /// </summary>
    private static (byte, byte, byte, byte) PortCrate(int x, int y, double n)
    {
        bool into = y <= 15;
        int ly = into ? y - 3 : y - 22; // 0..7 im Schild
        if (x < 9 || x > 22 || ly < 0 || ly > 7) return ChestBoards(x, y, n);
        if (x is 9 or 22 || ly is 0 or 7) return Shade(128, 98, 40, n * 8);
        int ax = into ? x - 10 : 21 - x, row = ly - 1; // längs des Pfeils 0..11, quer 0..5
        int head = row is 2 or 3 ? 11 : row is 1 or 4 ? 9 : 7;
        if (ax is >= 6 && ax <= head || ax < 6 && row is 2 or 3) return into ? Shade(36, 134, 46, n * 8) : Shade(206, 80, 20, n * 8);
        return Shade(238, 222, 170, n * 6 - ly * 2);
    }

    /// <summary>Glockenmetall: Messing mit zwei Schmuckringen am Rand; meldet die Glocke, glüht sie rot.</summary>
    private static (byte, byte, byte, byte) BellMetal(bool on, int x, int y, double n)
    {
        double sheen = (x % 9) is 2 or 3 ? 30 : (x % 9) == 7 ? -22 : 0;
        double ring = y % 8 == 6 ? -40 : y % 8 == 7 ? 22 : 0;
        return on ? Shade(246, 92, 40, sheen + ring * 0.6 + n * 10) : Shade(190, 144, 62, sheen + ring + n * 6);
    }

    // ---------------- Symbole aus den Modellen ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> StorageIcons = new();

    /// <summary>Welcher Block in welchem Symbol steht.</summary>
    private static ushort StorageIconBlock(int tile) => tile switch
    {
        BlockRegistry.TileVesselItem => BlockIds.Vessel,
        BlockRegistry.TileChestIcon => BlockIds.Chest,
        BlockRegistry.TileInputChestIcon => BlockIds.InputChest,
        BlockRegistry.TileOutputChestIcon => BlockIds.OutputChest,
        BlockRegistry.TileBarrelIcon => BlockIds.Barrel,
        BlockRegistry.TileHenboxIcon => BlockIds.Henbox,
        BlockRegistry.TileTroughIcon => BlockIds.Trough,
        BlockRegistry.TileStoragePortIcon => BlockIds.StoragePort,
        BlockRegistry.TileAlarmIcon => BlockIds.StorageAlarm,
        BlockRegistry.TileStoragePipeIcon => BlockIds.StoragePipe,
        _ when tile == BlockRegistry.TileReedBasket => BlockIds.ReedBasket,
        _ => StorageParts.Terminals[tile - BlockRegistry.TileTerminalIcon0],
    };

    /// <summary>
    /// Zeichnet das Symbol eines Lagerblocks aus seinem Modell: schräg von vorn oben, ohne Fluchtpunkt, je Bildpunkt neun Proben,
    /// mit dunklem Rand unten rechts. So sieht das Symbol aus wie der Block.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] DrawStorageIcon(int tile) => DrawBlockIcon(StorageIconBlock(tile));

    /// <summary>Das Symbol dieses Blocks aus seinem Modell (auch für die alten Truhen, TextureAtlas.RuinChests.cs).</summary>
    private static (byte R, byte G, byte B, byte A)[] DrawBlockIcon(ushort id)
    {
        bool part = StorageParts.Attachable(id); // Teile an der Leitung: von vorn, wie man sie in der Hand hält
        var boxes = part ? Models.PartModel(id, 4, -6) : id == BlockIds.StoragePipe ? Models.Connected(id, 0b11) : Models.Block(id)!;
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, 1, 0);

        double yaw = (part ? 24 : id == BlockIds.StoragePipe ? 30 : 32) * System.Math.PI / 180;
        double pitch = (part ? 18 : id == BlockIds.Henbox ? 40 : id == BlockIds.Trough ? 24 : 28) * System.Math.PI / 180;
        double sy = System.Math.Sin(yaw), cy = System.Math.Cos(yaw), sp = System.Math.Sin(pitch), cp = System.Math.Cos(pitch);
        var at = new (double X, double Y, double Z)[m.VertexCount];
        double left = 1e9, right = -1e9, low = 1e9, high = -1e9;
        for (int i = 0; i < m.VertexCount; i++)
        {
            double px = m.Positions[i * 3], py = m.Positions[i * 3 + 1], pz = m.Positions[i * 3 + 2];
            double u = px * cy - pz * sy, d = px * sy + pz * cy; // um die Senkrechte gedreht; d wächst zum Betrachter
            double v = py * cp - d * sp, depth = d * cp + py * sp;
            at[i] = (u, v, depth);
            left = System.Math.Min(left, u); right = System.Math.Max(right, u);
            low = System.Math.Min(low, v); high = System.Math.Max(high, v);
        }

        const int sub = 3, big = TileSize * sub;
        double scale = (TileSize - 2) * sub / System.Math.Max(right - left, high - low);
        double mx = (left + right) / 2, my = (low + high) / 2;
        var colors = new (byte R, byte G, byte B, byte A)[big * big];
        var front = new double[big * big];
        System.Array.Fill(front, double.MinValue);
        for (int i = 0; i + 2 < m.Indices.Count; i += 3)
        {
            int a = m.Indices[i], b = m.Indices[i + 1], c = m.Indices[i + 2];
            double ax = (at[a].X - mx) * scale + big / 2.0, ay = (my - at[a].Y) * scale + big / 2.0;
            double bx = (at[b].X - mx) * scale + big / 2.0, by = (my - at[b].Y) * scale + big / 2.0;
            double qx = (at[c].X - mx) * scale + big / 2.0, qy = (my - at[c].Y) * scale + big / 2.0;
            double area = (bx - ax) * (qy - ay) - (qx - ax) * (by - ay);
            if (System.Math.Abs(area) < 1e-9) continue;
            int layer = (int)m.Layers[a];
            double light = 0.3 + 0.82 * m.Shades[a];
            int x0 = System.Math.Max(0, (int)System.Math.Min(ax, System.Math.Min(bx, qx))), x1 = System.Math.Min(big - 1, (int)System.Math.Max(ax, System.Math.Max(bx, qx)) + 1);
            int y0 = System.Math.Max(0, (int)System.Math.Min(ay, System.Math.Min(by, qy))), y1 = System.Math.Min(big - 1, (int)System.Math.Max(ay, System.Math.Max(by, qy)) + 1);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                double px = x + 0.5, py = y + 0.5;
                double wa = ((bx - px) * (qy - py) - (qx - px) * (by - py)) / area;
                double wb = ((qx - px) * (ay - py) - (ax - px) * (qy - py)) / area;
                double wc = 1 - wa - wb;
                if (wa < -1e-6 || wb < -1e-6 || wc < -1e-6) continue;
                double depth = wa * at[a].Z + wb * at[b].Z + wc * at[c].Z;
                if (depth <= front[y * big + x]) continue;
                double u = wa * m.Uvs[a * 2] + wb * m.Uvs[b * 2] + wc * m.Uvs[c * 2];
                double v = wa * m.Uvs[a * 2 + 1] + wb * m.Uvs[b * 2 + 1] + wc * m.Uvs[c * 2 + 1];
                var t = Drawn(layer, Wrap((int)System.Math.Floor(u * TileSize), TileSize), Wrap((int)System.Math.Floor(v * TileSize), TileSize));
                if (t.A < 128) continue;
                front[y * big + x] = depth;
                colors[y * big + x] = (Clamp(t.R * light), Clamp(t.G * light), Clamp(t.B * light), 255);
            }
        }

        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            int count = 0, r = 0, g = 0, bl = 0;
            for (int j = 0; j < sub; j++)
            for (int i = 0; i < sub; i++)
            {
                var s = colors[(y * sub + j) * big + x * sub + i];
                if (s.A == 0) continue;
                count++; r += s.R; g += s.G; bl += s.B;
            }
            icon[y * TileSize + x] = count * 2 < sub * sub ? Clear : ((byte)(r / count), (byte)(g / count), (byte)(bl / count), (byte)255);
        }

        var edged = ((byte R, byte G, byte B, byte A)[])icon.Clone();
        bool Empty(int x, int y) => x < 0 || y < 0 || x >= TileSize || y >= TileSize || icon[y * TileSize + x].A == 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var c = icon[y * TileSize + x];
            if (c.A == 0) continue;
            double light = Empty(x + 1, y) || Empty(x, y + 1) ? 0.55 : Empty(x - 1, y) || Empty(x, y - 1) ? 0.75 : 1.08;
            edged[y * TileSize + x] = (Clamp(c.R * light), Clamp(c.G * light), Clamp(c.B * light), 255);
        }
        return edged;
    }
}
