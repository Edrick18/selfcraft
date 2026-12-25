using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Ton: Holz: Stämme, Bretter, Kisten, Türen und das Holz an den Maschinen (Regeln in TextureAtlas.Style.cs). Bretterflächen kommen aus
/// <see cref="Board"/>, einzelne Balken und Leisten aus <see cref="Beam"/>, Hirnholz aus <see cref="Butt"/>, Rinden aus <see cref="BarkHi"/>.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? WoodStyle(int tile, int x, int y) => WoodLooks.Value.TryGetValue(tile, out var draw) ? draw(x, y) : null;

    // Holztöne, die an vielen Teilen vorkommen
    private static readonly (int R, int G, int B) ChestOak = (150, 118, 84), FrameOak = (158, 125, 90), DarkOak = (122, 95, 70), WetOak = (96, 77, 61);

    /// <summary>Bemalung der Lagertruhen, abgenutzt: Annahme ein grünes Brett, Ausgabe zwei rote Streifen.</summary>
    private static readonly (int R, int G, int B) IntakePaint = (88, 118, 62), OutletPaint = (164, 72, 52);

    /// <summary>Welche Kachel wie gezeichnet wird; einmal aufgebaut, dann je Bildpunkt nur nachgeschlagen.</summary>
    private static readonly System.Lazy<Dictionary<int, System.Func<int, int, Texel>>> WoodLooks = new(PaintWood);

    private static Dictionary<int, System.Func<int, int, Texel>> PaintWood()
    {
        var m = new Dictionary<int, System.Func<int, int, Texel>>();
        void Along(int tile, (int, int, int) c, double figure = 1, bool knots = true) => m[tile] = (x, y) => Beam(tile * 101, x, y, c, figure, knots);
        void Upright(int tile, (int, int, int) c, double figure = 1, bool knots = true) => m[tile] = (x, y) => Beam(tile * 101, y, x, c, figure, knots);
        void Planks(int tile, (int, int, int) c, int board = 8, bool ends = true) => m[tile] = (x, y) => Board(tile * 101, x, y, c, board, ends);
        void Ends(int tile, (int, int, int) c, double cx = 16, double cy = 16) => m[tile] = (x, y) => Butt(tile * 101, x, y, c, cx, cy);
        void Same(int tile, int other) => m[tile] = (x, y) => Drawn(other, x, y);

        // ---------------- Stämme ----------------
        foreach (var (side, top, bark, wood, heart) in Trunks)
        {
            if (side == BlockRegistry.TileBirchSide) m[side] = BirchHi;
            else m[side] = (x, y) => BarkHi(side * 101, x, y, bark);
            m[top] = (x, y) => StumpHi(top * 101, x, y, wood, heart, bark);
        }

        // ---------------- Bretter ----------------
        for (int i = 0; i < PlankTones.Length; i++) Planks(BlockRegistry.TilePlanks1 + i, PlankTones[i]);
        m[BlockRegistry.TilePlanks1 + PlankTones.Length] = StackedBamboo;
        m[BlockRegistry.TileGreenBambooSide] = (x, y) => BambooCane(5501, x, y, (143, 154, 84));
        m[BlockRegistry.TileBrownBambooSide] = (x, y) => BambooCane(5502, x, y, (166, 138, 91));
        m[BlockRegistry.TileGreenBambooTop] = (x, y) => BambooEnd(5503, x, y, (143, 154, 84));
        m[BlockRegistry.TileBrownBambooTop] = (x, y) => BambooEnd(5504, x, y, (166, 138, 91));

        // ---------------- Lager ----------------
        m[BlockRegistry.TileChestSide] = ChestSide;
        m[BlockRegistry.TileInputChest] = (x, y) => PaintedChest(x, y, IntakePaint, false);
        m[BlockRegistry.TileOutputChest] = (x, y) => PaintedChest(x, y, OutletPaint, true);
        m[BlockRegistry.TileChestTop] = (x, y) => Board(7411, x, y + 4, ChestOak, 8, false);
        Upright(BlockRegistry.TileStoreFrame, (130, 98, 68));
        Along(BlockRegistry.TilePipe, (147, 113, 78));
        for (int tier = 1; tier <= 3; tier++)
        {
            int t = tier;
            Along(BlockRegistry.TileTerminal0 + (tier - 1) * 2, CabinetWood(tier), 1, false);
            m[BlockRegistry.TileTerminal0 + (tier - 1) * 2 + 1] = (x, y) => Pigeonholes(t, x, y);
            m[BlockRegistry.TileCupboard0 + tier - 1] = (x, y) => CabinetFront(t, x, y);
        }
        m[BlockRegistry.TileGauge] = DialRail;
        m[BlockRegistry.TileLedger] = (x, y) => Drab(Ledger(x, y, Hashing.Unit(7421, x, y, 1) * 2 - 1), 0.72, 0.86);
        m[BlockRegistry.TileAlarm] = (x, y) => BellHi(false, x, y);
        m[BlockRegistry.TileAlarmOn] = (x, y) => BellHi(true, x, y);
        m[BlockRegistry.TileBarrelSide] = (x, y) => Board(7431, y, x + 4, (136, 98, 66), 5, false);
        m[BlockRegistry.TileBarrelTop] = BarrelLid;
        m[BlockRegistry.TileTroughSide] = (x, y) => Board(7441, x, y + 2, (150, 115, 80), 6, false);
        Along(BlockRegistry.TileTroughTop, (115, 89, 63));

        // ---------------- Türen und Zaun ----------------
        m[BlockRegistry.TileWoodDoor] = PlankDoor;
        m[BlockRegistry.TileCrudeDoor] = PoleDoor;
        m[BlockRegistry.TileWattleFence] = Wattle;

        // ---------------- Räder, Wellen und Getriebe ----------------
        Along(BlockRegistry.TileAxle, (138, 102, 68));
        Along(BlockRegistry.TileRotorTimber, FrameOak);
        Upright(BlockRegistry.TileRotorTimberUp, (145, 109, 73));
        Ends(BlockRegistry.TileRotorTimberEnd, (152, 115, 76), 0, 0);
        Along(BlockRegistry.TileRotorWet, WetOak);
        Upright(BlockRegistry.TileRotorWetUp, WetOak);
        Along(BlockRegistry.TileTransShaft, (136, 99, 66));
        Upright(BlockRegistry.TileTransShaftUp, (136, 99, 66));
        m[BlockRegistry.TileTransCap] = ShaftCap;
        Along(BlockRegistry.TileTransOak, (159, 122, 83));
        Upright(BlockRegistry.TileTransOakUp, (159, 122, 83));
        Ends(BlockRegistry.TileTransOakEnd, (154, 117, 80), 0, 0);
        Upright(BlockRegistry.TileTransHard, (115, 81, 55));
        m[BlockRegistry.TileSteamLeather] = BellowsFolds;
        m[BlockRegistry.TileTransLeather] = (x, y) => Drab(TransLeather(x, y), 0.85, 1);

        // ---------------- Rutsche, Trichter, Säge, Mühle ----------------
        Along(BlockRegistry.TileHandBeam, DarkOak);
        Upright(BlockRegistry.TileHandBeamUp, DarkOak);
        Along(BlockRegistry.TileHandPine, (176, 140, 96));
        m[BlockRegistry.TileHandFloor] = (x, y) => ChuteFloor(y, x);
        m[BlockRegistry.TileHandFloorX] = (x, y) => ChuteFloor(x, y);
        m[BlockRegistry.TileHandStaves] = (x, y) => Board(7451, y, x, (152, 115, 77), 8, false);
        m[BlockRegistry.TileHandFunnelIn] = (x, y) => Beam(7452, x, y, (66, 50, 37), 0.9, false);
        m[BlockRegistry.TileProcFresh] = (x, y) => Board(7453, x, y, (186, 160, 122), 8, false);
        m[BlockRegistry.TileProcSawdust] = Shavings;
        m[BlockRegistry.TileProcWire] = CopperTurns;
        m[BlockRegistry.TileQuernStone] = Quern;
        m[BlockRegistry.TileProcRunnerTop] = (x, y) => Dressed(ProcRunnerTop(x, y), x, y);
        m[BlockRegistry.TileProcStoneEdge] = (x, y) => Dressed(ProcStoneEdge(x, y), x, y);
        m[BlockRegistry.TileQuernGrain] = Kernels;

        // ---------------- Förderband ----------------
        m[BlockRegistry.TileBandBelt] = (x, y) => BeltHi(y, x, false);
        m[BlockRegistry.TileBandBeltX] = (x, y) => BeltHi(x, y, false);
        m[BlockRegistry.TileBandSlope] = (x, y) => BeltHi(y, x, true);
        m[BlockRegistry.TileBandSlopeX] = (x, y) => BeltHi(x, y, true);
        m[BlockRegistry.TileBandEdge] = (x, y) => Hide(7461, x, y, (103, 75, 51));
        m[BlockRegistry.TileBandInner] = (x, y) => Hide(7462, x, y, (63, 49, 37));
        m[BlockRegistry.TileBandCleat] = CleatHi;
        m[BlockRegistry.TileBandHub] = (x, y) => Drab(BandHub((x + 16) % 32, (y + 16) % 32), 0.2, 0.86);
        m[BlockRegistry.TileBandWrap] = (x, y) => Drab(BandWrap(x, y), 0.2, 0.86);

        // Seiten der Maschinen, die nur Splitter und die Karte zeigen: derselbe Werkstoff wie am Körper, ohne Pfeile und Zeichen
        foreach (int t in (int[])[BlockRegistry.TileBellowsTop, BlockRegistry.TileWindmill, BlockRegistry.TileWindmillTop, BlockRegistry.TileSawTop, BlockRegistry.TileSawSide,
                     BlockRegistry.TileHammerTop, BlockRegistry.TileHammerSide, BlockRegistry.TileHopperSide, BlockRegistry.TileWireTop, BlockRegistry.TileConveyorSide]) Planks(t, FrameOak, 8, false);
        for (int k = 0; k < 4; k++)
        {
            Same(BlockRegistry.TileChute0 + k, BlockRegistry.TileHandFloor);
            Same(BlockRegistry.TileConveyor0 + k, BlockRegistry.TileBandInner);
        }
        Planks(BlockRegistry.TileWaterWheel, WetOak, 8, false);
        Same(BlockRegistry.TileMillTop, BlockRegistry.TileQuernStone);
        Same(BlockRegistry.TileMillSide, BlockRegistry.TileQuernStone);
        Same(BlockRegistry.TileHopperTop, BlockRegistry.TileHandFunnelIn);
        Same(BlockRegistry.TileBellowsSide, BlockRegistry.TileSteamLeather);
        Same(BlockRegistry.TileWireSide, BlockRegistry.TileTransIron);
        foreach (int t in (int[])[BlockRegistry.TileBlastTop, BlockRegistry.TileBlastSide, BlockRegistry.TileBlastLit]) Same(t, BlockRegistry.TileBrickWall);
        Upright(BlockRegistry.TileLever, DarkOak);
        Upright(BlockRegistry.TileLeverOn, FrameOak);

        // ---------------- Möbel und Ablagen ----------------
        void Fine(int tile, (int, int, int) c) => Along(tile, c, 0.9, false); // gehobelt: dieselbe Faser, ohne Risse und Äste
        Fine(Furniture.Tile(Furniture.TileOak), (166, 126, 83));
        Fine(Furniture.Tile(Furniture.TileWalnut), (105, 78, 58));
        Along(Furniture.Tile(Furniture.TileBeech), (180, 148, 110), 0.7, false);
        Fine(Furniture.Tile(Furniture.TileOldOak), (150, 112, 74));
        Ends(Furniture.Tile(Furniture.TileOakEnd), (147, 111, 73), 16, 46);
        Ends(Furniture.Tile(Furniture.TileWalnutEnd), (89, 66, 49), 16, 46);
        Ends(Furniture.Tile(Furniture.TileBeechEnd), (166, 133, 95), 16, 46);
        Ends(Furniture.Tile(Furniture.TileOldOakEnd), (131, 97, 63), 16, 46);
        m[Furniture.Tile(Furniture.TileBrass)] = (x, y) => AgedBronze(7471, x, y, (156, 128, 86));
        m[Furniture.Tile(Furniture.TileBronze)] = (x, y) => AgedBronze(7472, x, y, (138, 106, 72));
        m[Furniture.Tile(Furniture.TileCopper)] = (x, y) => AgedBronze(7473, x, y, (154, 102, 80));
        Fine(Shelves.Tile(Shelves.TilePlank), (166, 128, 85));
        Fine(Shelves.Tile(Shelves.TileDark), (124, 91, 62));
        Fine(Shelves.Tile(Shelves.TilePanel), (147, 110, 73));
        Fine(Shelves.Tile(Shelves.TileInside), (101, 75, 53));
        Along(Shelves.Tile(Shelves.TileSign), (190, 161, 122), 0.55, false); // ruhig, darauf steht Schrift
        Fine(Shelves.Tile(Shelves.TilePeg), (183, 149, 104));
        Ends(Shelves.Tile(Shelves.TileEnd), (143, 108, 71));
        Ends(Shelves.Tile(Shelves.TileRoughEnd), (176, 143, 103));
        Ends(Shelves.Tile(Shelves.TileBranchEnd), (183, 152, 111));
        m[Shelves.Tile(Shelves.TileBrass)] = (x, y) => AgedBronze(7474, x, y, (152, 124, 84));
        Fine(Draft.TileOf(Draft.GinTiles + Draft.GinPeg), (178, 143, 98));
        m[Draft.TileOf(Draft.GinTiles + Draft.GinBronze)] = (x, y) => AgedBronze(7475, x, y, (144, 113, 76));

        // ---------------- Göpel, Schöpfrad, Pochwerk, Bohrer, Räuchergestell ----------------
        Along(Draft.TileOf(Draft.GinTiles + Draft.GinWood), (140, 107, 74));
        Ends(Draft.TileOf(Draft.GinTiles + Draft.GinWoodEnd), (150, 118, 82));
        Along(Draft.TileOf(Draft.WorksTiles + Draft.WorksWetWood), (112, 88, 68));
        Upright(Draft.TileOf(Draft.WorksTiles + Draft.WorksPost), (128, 96, 68));
        Upright(Draft.TileOf(Draft.WorksTiles + Draft.WorksBeech), (178, 146, 110));
        Ends(Draft.TileOf(Draft.WorksTiles + Draft.WorksButt), (158, 126, 90));
        m[Draft.TileOf(Draft.WorksTiles + Draft.WorksBronze)] = (x, y) => AgedBronze(7479, x, y, (146, 112, 76));
        Upright(Prospecting.TileOf(Prospecting.DrillTiles + Prospecting.DrillWood), (158, 128, 94));
        Ends(Prospecting.TileOf(Prospecting.DrillTiles + Prospecting.DrillWoodEnd), (166, 136, 98));
        Along(Prospecting.TileOf(Prospecting.DrillTiles + Prospecting.DrillTray), (176, 146, 104));
        Along(Prospecting.TileOf(Prospecting.DrillTiles + Prospecting.DrillGrip), (116, 84, 60), 0.9, false);
        Along(Larder.TileOf(Larder.SmokeTiles + Larder.SmokeWood), (112, 85, 66));

        // ---------------- Tore, Fensterrahmen, Dachholz ----------------
        int gate = BlockRegistry.TileGate0;
        Along(gate, (146, 112, 76));
        Upright(gate + 1, (146, 112, 76));
        Ends(gate + 2, (142, 110, 76));
        Along(gate + 5, (108, 81, 59));
        Upright(gate + 6, (108, 81, 59));
        Along(gate + 7, (168, 142, 106));
        Upright(gate + 8, (168, 142, 106));
        Upright(Glazing.Tile(Glazing.TileFrame), (156, 120, 82));
        Along(Glazing.Tile(Glazing.TileFrameLong), (156, 120, 82));
        Ends(Glazing.Tile(Glazing.TileFrameEnd), (146, 112, 76));
        Upright(Glazing.Tile(Glazing.TileBatten), (138, 118, 98));
        Along(Glazing.Tile(Glazing.TileBattenLong), (138, 118, 98));
        int roof = Modern.Tile(ModernGroup.Roofing, 0);
        m[roof + 1] = (x, y) => Sunned(ShingleBand(x, y));
        Upright(roof + 6, (134, 103, 72));
        Ends(roof + 7, (132, 103, 73));
        Along(roof + 8, (144, 112, 78));
        m[roof + 9] = (x, y) => Board(7491, y, x, (136, 104, 72), 8, false);
        m[roof + 15] = (x, y) => Board(7492, y, x, (98, 76, 58), 8, false);
        m[roof + 25] = (x, y) => Board(7493, x, y, (154, 124, 90), 8, false);
        m[roof + 26] = (x, y) => Board(7494, y, x, (118, 88, 68), 8, false);
        Along(Shelves.Tile(Shelves.TileRough), (170, 138, 98));
        Along(Decor.Tile(Decor.TileTub), (142, 109, 75));
        return m;
    }

    // ---------------- Werkzeuge ----------------

    /// <summary>Rauschen in langen Zellen (längs und quer verschieden groß, beides Teiler von 32), nahtlos, −1..1: Schlieren längs der Faser.</summary>
    private static double Streak(int seed, double along, double across, int cellAlong, int cellAcross)
    {
        double fx = along / cellAlong, fy = across / cellAcross;
        int ix = (int)System.Math.Floor(fx), iy = (int)System.Math.Floor(fy), px = TileSize / cellAlong, py = TileSize / cellAcross;
        double tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double at(int i, int j) => Hashing.Unit(seed, Wrap(i, px), Wrap(j, py), 31) * 2 - 1;
        double a = at(ix, iy), b = at(ix + 1, iy), c = at(ix, iy + 1), d = at(ix + 1, iy + 1);
        return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
    }

    /// <summary>Zieht eine Farbe zum Grau hin (<paramref name="keep"/> bleibt von der Buntheit) und dunkelt sie ab.</summary>
    private static Texel Drab(Texel c, double keep, double dim)
    {
        double grey = c.R * 0.299 + c.G * 0.587 + c.B * 0.114;
        return c.A == 0 ? c : Rgb((grey + (c.R - grey) * keep) * dim, (grey + (c.G - grey) * keep) * dim, (grey + (c.B - grey) * keep) * dim);
    }

    /// <summary>Helligkeit im Verhältnis, damit dunkles Holz nicht grau wird; im Schatten wird es wärmer.</summary>
    private static Texel Lit((int R, int G, int B) c, double light)
    {
        double k = System.Math.Max(0.2, 1 + light / 125);
        return Rgb(c.R * k, c.G * k, c.B * (k * 0.85 + 0.15 * System.Math.Min(k, 1)));
    }

    // ---------------- Bauholz ----------------

    /// <summary>
    /// Ein einzelner Balken oder eine Leiste ohne Fugen, <paramref name="along"/> läuft mit der Faser: dieselben abreißenden Fasern wie bei
    /// <see cref="Board"/>, damit Gestelle und Bretterflächen zusammengehören. <paramref name="figure"/> dämpft die Zeichnung, ohne
    /// <paramref name="knots"/> ist das Holz ausgesucht: kein Ast, keine Risse.
    /// </summary>
    private static Texel Beam(int seed, int along, int across, (int R, int G, int B) c, double figure = 1, bool knots = true)
    {
        double x = along + 0.5, y = across + 0.5, knot = 99, bend = 0;
        if (knots)
        {
            double dx = x - Hashing.Unit(seed, 0, 7, 1) * 32, dy = y - Hashing.Unit(seed, 0, 7, 2) * 32;
            dx -= 32 * System.Math.Round(dx / 32);
            dy -= 32 * System.Math.Round(dy / 32);
            knot = System.Math.Sqrt(dx * dx * 0.5 + dy * dy * 1.8);
            bend = dy / (1 + knot * knot * 0.35) * 1.3;
        }
        int fibre = Wrap((int)System.Math.Floor((y + Value(seed + 1, x, y, 16) * 1.1 + bend) * 1.5), 48);
        double run = Hashing.Unit(seed, Wrap(along + (int)(Hashing.Unit(seed, fibre, 3, 8) * 32), 32) / 11, fibre, 9) - 0.5; // Fasern reißen ab
        double light = (Hashing.Unit(seed, fibre, 0, 4) - 0.5) * 42 + run * 42 + Streak(seed + 2, x, y, 16, 4) * 11 + (Hashing.Unit(seed, along / 2, across, 5) - 0.5) * 20;
        if (Hashing.Unit(seed, along / 6, fibre, 6) < (knots ? 0.03 : 0.012)) light -= 20; // Trockenriss
        if (knot < 1.4) light -= 30; else if (knot < 2.3) light -= 13;
        return Lit(c, light * figure);
    }

    /// <summary>Hirnholz um einen Kern bei (<paramref name="cx"/>, <paramref name="cy"/>): ungleich breite Jahresringe, Markstrahlen, ein Kernriss. Kern (0, 0) heißt Kachelecke.</summary>
    private static Texel Butt(int seed, int x, int y, (int R, int G, int B) c, double cx, double cy)
    {
        double px = x + 0.5, py = y + 0.5, dx = px - cx, dy = py - cy;
        if (cx == 0) { dx -= 32 * System.Math.Round(dx / 32); dy -= 32 * System.Math.Round(dy / 32); }
        double r = System.Math.Sqrt(dx * dx + dy * dy) + Value(seed, px, py, 8) * 1.1;
        double light = Ring(seed, r) * 0.9 + (Hashing.Unit(seed + 1, x, y, 1) - 0.5) * 16 + Value(seed + 2, px, py, 16) * 6;
        if (System.Math.Abs(dx - dy * 0.4) < 0.6 && r is > 1.5 and < 9) light -= 26;
        if (r < 1.1) light -= 38;
        return Lit(c, light);
    }

    /// <summary>Licht eines Jahresrings im Abstand <paramref name="r"/> vom Mark: weiches Frühholz, dunkle schmale Kante, jeder Ring ein wenig anders.</summary>
    private static double Ring(int seed, double r)
    {
        double t = r / 2.7;
        int ring = (int)System.Math.Floor(t);
        double f = t - ring;
        return (Hashing.Unit(seed, ring, 0, 14) - 0.5) * 12 + (f < 0.38 ? -20 : f < 0.6 ? 2 : 7);
    }

    // ---------------- Stämme ----------------

    /// <summary>
    /// Borke einer Holzart: <paramref name="Ribs"/> Rippen nebeneinander, je <paramref name="Plates"/> Stücke übereinander, Furchen
    /// <paramref name="Furrow"/> Bildpunkte breit, <paramref name="Sway"/> wie krumm die Rippen laufen, <paramref name="Grown"/> der Anteil
    /// zusammengewachsener Stücke und <paramref name="Fibre"/> wie faserig die Borke ist. <paramref name="Scaly"/>: statt Rippen längliche, ungleich große
    /// Schuppen ohne durchlaufende Risse.
    /// </summary>
    private sealed record BarkLook((int R, int G, int B) Ridge, (int R, int G, int B) Deep, int Ribs, int Plates, double Furrow, double Sway = 2, double Grown = 0.4, double Fibre = 18, bool Scaly = false);

    /// <summary>Rinde und Schnittfläche je Holzart: Seitenkachel, Stirnkachel, Borke, Splintholz, Kernholz.</summary>
    private static readonly (int Side, int Top, BarkLook Bark, (int R, int G, int B) Wood, (int R, int G, int B) Heart)[] Trunks =
    [
        (BlockRegistry.TileLogSide, BlockRegistry.TileLogTop, new((124, 103, 77), (69, 54, 41), 6, 2, 0.9), (179, 143, 99), (153, 114, 74)),
        (BlockRegistry.TileBirchSide, BlockRegistry.TileBirchTop, new((210, 204, 192), (137, 129, 119), 4, 1, 0.3), (208, 186, 146), (190, 160, 118)),
        (BlockRegistry.TilePineSide, BlockRegistry.TilePineTop, new((150, 124, 98), (88, 68, 54), 5, 2, 0.5, 1.6, 0, 22, true), (195, 159, 110), (172, 123, 81)),
        (BlockRegistry.TileMapleSide, BlockRegistry.TileMapleTop, new((150, 139, 124), (108, 96, 84), 7, 2, 0.4, 1.6, 0.6, 14), (204, 175, 141), (183, 146, 111)),
        (BlockRegistry.TileLarchSide, BlockRegistry.TileLarchTop, new((140, 115, 95), (86, 65, 54), 7, 2, 0.4, 1.6, 0, 26, true), (186, 146, 103), (155, 102, 72)),
        (BlockRegistry.TileWalnutSide, BlockRegistry.TileWalnutTop, new((108, 94, 81), (53, 44, 37), 6, 2, 1.0, 1.7), (155, 125, 94), (95, 70, 52)),
        (BlockRegistry.TileAcaciaSide, BlockRegistry.TileAcaciaTop, new((157, 135, 110), (98, 77, 59), 6, 2, 0.9, 1.9), (190, 157, 110), (144, 88, 63)),
        (BlockRegistry.TileBaldCypressSide, BlockRegistry.TileBaldCypressTop, new((145, 119, 96), (100, 75, 58), 10, 1, 0.4, 1.4, 0.8, 30), (186, 157, 114), (151, 118, 84)),
        (BlockRegistry.TileMedCypressSide, BlockRegistry.TileMedCypressTop, new((136, 121, 103), (95, 79, 66), 9, 2, 0.5, 1.6, 0.7, 24), (190, 159, 116), (160, 123, 86)),
        (BlockRegistry.TileRedwoodSide, BlockRegistry.TileRedwoodTop, new((144, 107, 86), (92, 65, 53), 7, 1, 0.8, 1.3, 0.5, 36), (170, 125, 94), (135, 79, 63)),
        (BlockRegistry.TileKapokSide, BlockRegistry.TileKapokTop, new((176, 169, 151), (140, 131, 114), 5, 2, 0.2, 2.4, 0.7, 22), (214, 202, 170), (204, 183, 146)),
        (BlockRegistry.TileEbonySide, BlockRegistry.TileEbonyTop, new((80, 74, 70), (42, 37, 36), 8, 3, 0.3, 1.4, 0, 22, true), (164, 137, 103), (58, 49, 45)),
        (BlockRegistry.TilePurpleheartSide, BlockRegistry.TilePurpleheartTop, new((148, 133, 120), (104, 90, 82), 8, 3, 0.4, 1.6, 0.6, 26), (184, 161, 137), (116, 77, 97)),
    ];

    /// <summary>Ein Bildpunkt Borke: Stücke mit eigenem Ton, links und oben im Licht, dazwischen Furchen, die sich verzweigen.</summary>
    private static Texel BarkHi(int seed, int px, int py, BarkLook b)
    {
        double x = px + 0.5, y = py + 0.5, wide = 32.0 / b.Ribs, high = 32.0 / b.Plates;
        double bx = x + Value(seed, x, y, 16) * b.Sway + Value(seed + 1, x, y, 8) * b.Sway * 0.5;
        double fx, fy, edge, tone;
        if (b.Scaly) (edge, tone, fx, fy) = Scale(seed, bx, y + Value(seed + 2, x, y, 8) * 1.4, b.Ribs, b.Plates);
        else
        {
            double u = (bx + Value(seed + 6, x, 0.5, 8) * wide * 0.35) / wide; // die Rippen sind verschieden breit
            int rib = (int)System.Math.Floor(u), c = Wrap(rib, b.Ribs);
            fx = u - rib;
            // jede Rippe reißt für sich: anderer Versatz, ungleich lange Stücke, schräge Risse
            double v = (y + Hashing.Unit(seed, c, 0, 2) * 32 + Value(seed + 20 + c, 0.5, y, 16) * high * 0.3) / high + (fx - 0.5) * (Hashing.Unit(seed, c, 1, 2) - 0.5) * 4 / high;
            int plate = (int)System.Math.Floor(v);
            fy = v - plate;
            bool grown = Hashing.Unit(seed, c, Wrap(fy < 0.5 ? plate : plate + 1, b.Plates), 3) < b.Grown;
            edge = System.Math.Min(System.Math.Min(fx, 1 - fx) * wide, grown ? 99 : System.Math.Min(fy, 1 - fy) * high * 1.3);
            tone = Hashing.Unit(seed, c, Wrap(plate, b.Plates), 5);
        }
        double rough = (Hashing.Unit(seed, px, py / 2, 4) - 0.5) * 1.5 + Value(seed + 3, x, y, 4) * 0.6;
        double deep = System.Math.Clamp(1 - (edge - b.Furrow + rough) / 1.5, 0, 1);
        double strand = Hashing.Unit(seed, px, Wrap(py + (int)(Hashing.Unit(seed, px, 9, 6) * 32), 32) / 7, 7) - 0.5;
        double light = (tone - 0.5) * 22 + (0.45 - fx) * 24 + (0.5 - fy) * (b.Scaly ? 18 : 6) + strand * b.Fibre + (Hashing.Unit(seed, px, py, 8) - 0.5) * 10 + Value(seed + 5, x, y, 8) * 7;
        light *= 1 - deep * 0.6;
        return Lit(((int)(b.Ridge.R + (b.Deep.R - b.Ridge.R) * deep), (int)(b.Ridge.G + (b.Deep.G - b.Ridge.G) * deep), (int)(b.Ridge.B + (b.Deep.B - b.Ridge.B) * deep)), light);
    }

    /// <summary>
    /// Längliche Schuppen: <paramref name="cols"/> × <paramref name="rows"/> verstreute Punkte je Kachel, jeder Bildpunkt gehört zum nächsten. Liefert den
    /// Abstand zum Rand der Schuppe in Bildpunkten, ihren Ton (0..1) und die Lage darin (etwa 0..1).
    /// </summary>
    private static (double Edge, double Tone, double Fx, double Fy) Scale(int seed, double x, double y, int cols, int rows)
    {
        double wide = 32.0 / cols, high = 32.0 / rows, u = x / wide, v = y / high, d1 = 99, d2 = 99, ax = 0, ay = 0, bx = 0, by = 0, tone = 0;
        int cu = (int)System.Math.Floor(u), cv = (int)System.Math.Floor(v);
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int c = Wrap(cu + i, cols), r = Wrap(cv + j, rows);
                double qx = cu + i + 0.1 + Hashing.Unit(seed, c, r, 21) * 0.8 - u, qy = cv + j + Hashing.Unit(seed, c, r, 22) - v, d = qx * qx + qy * qy;
                if (d < d1) { d2 = d1; bx = ax; by = ay; d1 = d; ax = qx; ay = qy; tone = Hashing.Unit(seed, c, r, 23); }
                else if (d < d2) { d2 = d; bx = qx; by = qy; }
            }
        double nx = (bx - ax) / wide, ny = (by - ay) / high;
        return ((d2 - d1) / (2 * System.Math.Sqrt(nx * nx + ny * ny) + 1e-6), tone, 0.5 - ax, 0.5 - ay);
    }

    /// <summary>
    /// Birke: papierne, grauweiße Rinde in waagerechten Bahnen, dazu Korkstriche verschiedener Länge. Keine einzelnen dunklen Astnarben: Jede zweite
    /// Kachel liegt gespiegelt, zwei Narben über einem Strich sähen aus wie ein Gesicht.
    /// </summary>
    private static Texel BirchHi(int px, int py)
    {
        const int seed = 7301;
        double x = px + 0.5, y = py + 0.5;
        double light = Streak(seed, x, y, 16, 2) * 11 + Streak(seed + 1, x, y, 16, 8) * 12 + Fbm(seed + 2, x, y, 16) * 12 + (Hashing.Unit(seed, px, py, 1) - 0.5) * 10;
        int start = (int)(Hashing.Unit(seed, py, 0, 3) * 32), at = Wrap(px + start, 32), size = 4 + (int)(Hashing.Unit(seed, py, 0, 4) * 4) * 4;
        if (Hashing.Unit(seed, at / size, py, 5) < 0.2 && Hashing.Unit(seed, px, py, 6) > 0.12) light -= 16 + Hashing.Unit(seed, at / size, py, 7) * 44;
        if (Hashing.Unit(seed, Wrap(at + 1, 32) / 9, py + 1, 8) < 0.12) light -= 10; // eingerollte Kante der Bahn
        return Lit((212, 205, 191), light);
    }

    /// <summary>
    /// Schnittfläche eines Stamms: Jahresringe, innen rund, zum Rand dem Stamm angeglichen, dunkleres Kernholz, Trockenrisse vom Mark aus und
    /// ringsum ein schmaler Kranz Borke.
    /// </summary>
    private static Texel StumpHi(int seed, int px, int py, (int R, int G, int B) wood, (int R, int G, int B) heart, BarkLook bark)
    {
        double x = px + 0.5, y = py + 0.5, ox = x - 16, oy = y - 16, dx = ox - 1.2, dy = oy + 0.8;
        double round = System.Math.Sqrt(dx * dx + dy * dy), square = System.Math.Sqrt(System.Math.Sqrt(ox * ox * ox * ox + oy * oy * oy * oy));
        double t = System.Math.Clamp((square - 4) / 9, 0, 1), wobble = Value(seed, x, y, 8);
        double r = round + (square - round) * t + wobble * 0.8, grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        if (r > 14.4 + Value(seed + 1, x, y, 4) * 0.5)
        {
            double shade = Fbm(seed + 2, x, y, 8) * 22 + grit * 16 + (r > 15.6 ? -6 : 4);
            return Lit(((bark.Ridge.R + bark.Deep.R) / 2, (bark.Ridge.G + bark.Deep.G) / 2, (bark.Ridge.B + bark.Deep.B) / 2), shade);
        }
        double light = Ring(seed, r) + grit * 10 + Streak(seed + 3, x, y, 32, 2) * 4; // auch die Säge hat Spuren hinterlassen
        if (r > 13.4) light -= 16; // Bast
        for (int k = 0; k < 3; k++)
        {
            double a = Hashing.Unit(seed, k, 0, 2) * 2.1 + k * 2.1, reach = 6 + Hashing.Unit(seed, k, 1, 2) * 6;
            double on = dx * System.Math.Cos(a) + dy * System.Math.Sin(a), off = System.Math.Abs(dy * System.Math.Cos(a) - dx * System.Math.Sin(a));
            if (on > 0.5 && on < reach && off < 0.75 * (1 - on / reach) + 0.15) light -= 34;
        }
        if (round < 1) light -= 30;
        double core = System.Math.Clamp((9.5 + wobble * 1.5 - r) / 1.6, 0, 1); // Kern und Splint
        return Lit(((int)(wood.R + (heart.R - wood.R) * core), (int)(wood.G + (heart.G - wood.G) * core), (int)(wood.B + (heart.B - wood.B) * core)), light);
    }

    // ---------------- Bretter ----------------

    /// <summary>
    /// Bretter ab <see cref="BlockRegistry.TilePlanks1"/>, abgelagert und so weit auseinander, dass man sie nebeneinander erkennt: Birke, Kiefer, Ahorn,
    /// Lärche, Walnuss, Akazie, Sumpfzypresse, Mammutbaum, Kapok, Ebenholz, Purpurherz (dahinter der Bambus).
    /// </summary>
    private static readonly (int R, int G, int B)[] PlankTones =
    [
        (184, 172, 148), (192, 153, 102), (178, 146, 116), (164, 121, 94), (102, 85, 72), (136, 90, 74),
        (150, 142, 120), (108, 77, 71), (208, 201, 182), (68, 62, 60), (114, 92, 105),
    ];

    /// <summary>Gestapelter Bambus: liegende Rohre, jedes mit eigenem Ton, rund im Licht, mit Knoten in ungleichem Abstand.</summary>
    private static Texel StackedBamboo(int px, int py)
    {
        const int seed = 5511;
        int row = BrickRows.Length - 1;
        while (BrickRows[row] > py) row--;
        int top = BrickRows[row], high = (row + 1 < BrickRows.Length ? BrickRows[row + 1] : TileSize) - top, iy = py - top;
        if (iy == high - 1) return Lit((77, 68, 42), (Hashing.Unit(seed, px, py, 1) - 0.5) * 24); // Schatten zwischen den Rohren
        double x = px + 0.5, y = py + 0.5, ripe = Hashing.Unit(seed, row, 0, 2);
        int node = Wrap(px - (int)(Hashing.Unit(seed, row, 0, 3) * 32), 32) % 16;
        double light = iy == 0 ? 6 : iy == 1 ? 20 : iy == high - 2 ? -24 : -2;
        light += (Hashing.Unit(seed, row, 0, 4) - 0.5) * 22 + Streak(seed + row, x, y, 16, 1) * 8 + (Hashing.Unit(seed, px, py, 5) - 0.5) * 9;
        if (node == 0) light -= 40; else if (node == 1) light += 14; else if (node == 15) light -= 10;
        if (Fbm(seed + 9, x, y, 8) > 0.45) light -= 14; // Flecken vom Liegen
        return Lit(((int)(128 + ripe * 24), (int)(122 + ripe * 2), 76), light);
    }

    /// <summary>Stehendes Rohr (das Modell zeigt die Spalten 10–21): Licht links, Knoten mit heller Lippe.</summary>
    private static Texel BambooCane(int seed, int px, int py, (int R, int G, int B) c)
    {
        double x = px + 0.5, y = py + 0.5;
        double light = (15 - x) * 2.2 + Streak(seed, y, x, 16, 2) * 10 + (Hashing.Unit(seed, px, py, 1) - 0.5) * 9 + Value(seed + 1, x, y, 16) * 6;
        int node = py % 16;
        if (node == 3) light -= 42; else if (node == 4) light += 16; else if (node is 2 or 5) light -= 8;
        return Lit(c, light);
    }

    private static Texel BambooEnd(int seed, int px, int py, (int R, int G, int B) c)
    {
        double dx = px + 0.5 - 16, dy = py + 0.5 - 16, r = System.Math.Sqrt(dx * dx + dy * dy), n = (Hashing.Unit(seed, px, py, 1) - 0.5) * 14;
        return r < 2.6 ? Lit((73, 63, 44), n) : r < 4.4 ? Lit((194, 178, 126), n) : Lit(c, n + (r > 5.4 ? -14 : 4));
    }

    // ---------------- Truhen, Fass, Trog ----------------

    /// <summary>Kasten der Truhen: Bohlen von sechs Bildpunkten, am Korpus genau drei übereinander.</summary>
    private static Texel ChestSide(int x, int y) => Board(7401, x, y + 4, ChestOak, 6, false);

    /// <summary>
    /// Annahme- und Ausgabetruhe: dieselbe Truhe, am mittleren Brett des Korpus und an der untersten Stufe des Deckels bemalt; ganz (Annahme) oder in zwei
    /// schmalen Streifen (Ausgabe), damit man sie auch ohne Farbe auseinanderhält.
    /// </summary>
    private static Texel PaintedChest(int x, int y, (int R, int G, int B) paint, bool stripes)
    {
        var wood = ChestSide(x, y);
        int row = y is >= 20 and <= 24 ? y - 20 : y is >= 7 and <= 11 ? y - 7 : -1;
        return row < 0 || stripes && row == 2 ? wood : Painted(wood, paint, 7402, x, y);
    }

    /// <summary>Alte Farbe auf Holz: die Maserung scheint durch, an Kanten und Druckstellen ist sie ab.</summary>
    private static Texel Painted(Texel wood, (int R, int G, int B) paint, int seed, int x, int y)
    {
        double grain = 0.5 + 0.5 * (wood.R * 0.299 + wood.G * 0.587 + wood.B * 0.114) / 122;
        double cover = System.Math.Clamp(0.95 - System.Math.Max(0, Fbm(seed, x + 0.5, y + 0.5, 8) - 0.25) * 1.6 - (Hashing.Unit(seed, x / 2, y, 1) < 0.08 ? 0.45 : 0), 0.25, 0.95);
        return Rgb(wood.R + (paint.R * grain - wood.R) * cover, wood.G + (paint.G * grain - wood.G) * cover, wood.B + (paint.B * grain - wood.B) * cover);
    }

    /// <summary>Fassboden: Bretter, zum Rand hin der Schatten der Kimme.</summary>
    private static Texel BarrelLid(int x, int y)
    {
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16, r = System.Math.Sqrt(dx * dx + dy * dy);
        var c = Board(7432, x, y + 3, (147, 110, 74), 7, false);
        double k = r > 9.6 ? 0.72 : r > 8.8 ? 1.08 : 1;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    // ---------------- Lagerbretter ----------------

    /// <summary>Holz der Lagerbretter: Eiche, rötliches Mahagoni, dunkler Nussbaum.</summary>
    private static (int R, int G, int B) CabinetWood(int tier) => tier switch { 1 => (157, 118, 78), 2 => (126, 77, 60), _ => (94, 71, 55) };

    /// <summary>
    /// Vorderseite des Lagerbretts (Spalten und Zeilen 4–27, die Zeilen 4–9 deckt die Leiste mit dem Zifferblatt): zwei Reihen zu je drei Fächern mit
    /// Vorräten in Naturfarben, unter jedem Fach ein Zettel mit Strichen.
    /// </summary>
    private static Texel Pigeonholes(int tier, int x, int y)
    {
        var c = CabinetWood(tier);
        (int R, int G, int B) back = (c.R * 5 / 10, c.G * 5 / 10, c.B * 5 / 10), lip = (c.R * 9 / 10, c.G * 9 / 10, c.B * 9 / 10);
        double n = Hashing.Unit(4500 + tier, x, y, 2) * 2 - 1;
        bool row1 = y is >= 10 and <= 16, row2 = y is >= 19 and <= 25;
        int col = x is >= 5 and <= 11 ? 0 : x is >= 13 and <= 19 ? 1 : x is >= 21 and <= 27 ? 2 : -1;
        if ((row1 || row2) && col >= 0)
        {
            int lx = x - (5 + col * 8), ly = y - (row1 ? 10 : 19);
            if (StockGood(tier, col + (row1 ? 0 : 3), lx, ly, n) is { } good) return Drab(good, 0.62, 0.8);
            return Lit(back, ly == 0 ? -46 : lx == 0 ? -34 : ly == 6 ? 16 : -14 + n * 6); // Nische, oben und links im Schatten
        }
        if (y is 17 or 18 or 26 or 27 && col >= 0)
        {
            int lx = x - (5 + col * 8);
            if (lx is >= 2 and <= 4)
                return y is 17 or 26 && lx != 3 && Hashing.Unit(95, tier, col, y) < 0.7 ? Lit((91, 75, 56), n * 8) : Lit((176, 159, 124), n * 9 - (y is 18 or 27 ? 18 : 0)); // Zettel
        }
        return Beam(4520 + tier, col < 0 ? y : x, col < 0 ? x : y, lip, 0.9, false);
    }

    /// <summary>
    /// Leiste über den Fächern: dunkles Hartholz, in der Mitte (Spalte 16, Zeile 7) ein kleines Zifferblatt aus angelaufener Bronze mit rotem Zeiger,
    /// links und rechts je ein gedrechselter Knopf.
    /// </summary>
    private static Texel DialRail(int x, int y)
    {
        double dx = x + 0.5 - 16, dy = y + 0.5 - 7, r = System.Math.Sqrt(dx * dx + dy * dy), n = Hashing.Unit(7422, x, y, 1) * 2 - 1;
        if (r <= 3.6)
        {
            if (r > 2.7) return Lit((122, 101, 66), -(dx + dy) * 6 + n * 5);
            if (Seg(x, y, 16, 7.5, 17.5, 5.5) <= 0.45) return Lit((136, 56, 44), 0);
            return Lit((185, 171, 136), (r > 1.8 && (x + y) % 2 == 0 ? -40 : 0) + n * 6 - r * 4);
        }
        foreach (int cx in (int[])[8, 23])
            if (x - cx is 0 or 1 && y is 6 or 7) return Lit((143, 112, 77), (y == 6 ? 22 : -14) - (x - cx) * 10);
        return Beam(7423, x, y, (91, 69, 51), 0.8, false);
    }

    /// <summary>Schrankfront der Stufen 1–3 in der alten Aufteilung (oben das Fach, unten zwei Rahmentüren), Holz und Vorräte in Naturtönen.</summary>
    private static Texel CabinetFront(int tier, int x, int y)
    {
        Texel old = CupboardFront(tier, x, y);
        var c = CabinetWood(tier);
        // das alte Bild gibt nur Licht und Schatten vor, wo es Holz zeigt; im Fach bleiben die Dinge
        if (y is >= 5 and <= 10 && x is >= 5 and <= 26) return Drab(old, 0.62, 0.8);
        var wood = Beam(4540 + tier, y >= 14 ? y : x, y >= 14 ? x : y, c, 0.7, false);
        double mean = tier switch { 1 => 118, 2 => 80, _ => 96 }, k = System.Math.Clamp((old.R * 0.299 + old.G * 0.587 + old.B * 0.114) / mean, 0.35, 1.25);
        return Rgb(wood.R * k, wood.G * k, wood.B * k);
    }

    /// <summary>Glocke des Lagermelders: matte Bronze mit zwei gedrehten Ringen; meldet sie, glüht sie dunkelrot wie Eisen aus der Esse.</summary>
    private static Texel BellHi(bool on, int x, int y)
    {
        double ring = y % 8 == 6 ? -30 : y % 8 == 7 ? 14 : 0;
        if (!on)
        {
            var c = AgedBronze(7425, x, y, (152, 122, 82));
            return Rgb(c.R + ring, c.G + ring, c.B + ring * 0.8);
        }
        double heat = Fbm(7426, x + 0.5, y + 0.5, 8) * 26 + (Hashing.Unit(7427, x, y, 1) - 0.5) * 10 + ring * 0.6;
        return Rgb(180 + heat, 84 + heat * 0.8, 58 + heat * 0.5);
    }

    /// <summary>Angelaufene Bronze für kleine Beschläge: olivbraun, wolkig, mit dunklen Druckstellen und einem Hauch Grünspan.</summary>
    private static Texel AgedBronze(int seed, int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5, cloud = Fbm(seed, px, py, 8);
        double light = cloud * 20 + Value(seed + 9, px, py, 4) * 8 + (Hashing.Unit(seed, x, y, 1) - 0.5) * 12;
        if (Hashing.Unit(seed, x / 2, y, 2) < 0.05) light -= 22;
        var t = Lit(c, light);
        double green = System.Math.Clamp((Fbm(seed + 20, px, py, 8) - 0.4) * 1.4, 0, 0.35);
        return Rgb(t.R + (84 - t.R) * green, t.G + (100 - t.G) * green, t.B + (82 - t.B) * green);
    }

    // ---------------- Türen und Zaun ----------------

    /// <summary>Türblatt aus vier stehenden Brettern; wo innen die Bänder sitzen, je zwei Nagelköpfe.</summary>
    private static Texel PlankDoor(int x, int y)
    {
        var c = Board(7481, y, x, (147, 111, 75), 8, false);
        if (y is 9 or 25 && x % 8 is 2 or 5) return Lit((68, 64, 62), (Hashing.Unit(7482, x, y, 1) - 0.5) * 20);
        return y is 10 or 26 && x % 8 is 2 or 5 ? Rgb(c.R * 0.72, c.G * 0.72, c.B * 0.72) : c;
    }

    /// <summary>Einfache Tür: sechs geschälte Stangen nebeneinander, dort, wo die Querstange sitzt, mit Bast gebunden.</summary>
    private static Texel PoleDoor(int x, int y)
    {
        const int seed = 7485;
        int pole = 0;
        while (pole < BrickRows.Length - 1 && BrickRows[pole + 1] <= x) pole++;
        int left = BrickRows[pole], wide = (pole + 1 < BrickRows.Length ? BrickRows[pole + 1] : TileSize) - left, ix = x - left;
        double n = Hashing.Unit(seed, x, y, 1) - 0.5;
        double round = ix == 0 ? 6 : ix == 1 ? 14 : ix == wide - 2 ? -18 : 0;
        bool bound = y is >= 6 and <= 10 or >= 22 and <= 26;
        if (ix == wide - 1) return Lit(bound ? (84, 68, 47) : (54, 41, 30), n * 24);
        if (bound) return Lit((148, 120, 86), round * 1.2 + n * 14 + ((y + ix + pole) % 3 == 0 ? -34 : 0)); // Bastwicklung, schräg gelegt
        var c = Beam(seed + pole, y, x, (126, 96, 67), 1.1, pole % 2 == 0);
        double k = 1 + (round + (Hashing.Unit(seed, pole, 0, 2) - 0.5) * 30) / 125;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>
    /// Flechtzaun: Ruten von vier Bildpunkten laufen abwechselnd vor und hinter den Staken (alle acht Bildpunkte), jede mit eigenem Ton; zwischen ihnen hier
    /// und da eine Lücke.
    /// </summary>
    private static Texel Wattle(int x, int y)
    {
        const int seed = 7491;
        double px = x + 0.5, py = y + 0.5;
        int stake = x / 8, lx = x % 8;
        double sag = System.Math.Cos((px - 4) * System.Math.PI / 8); // die Rute biegt sich um die Staken
        int line = Wrap((int)System.Math.Floor(py + sag * 0.7), 32), rod = line / 4, iy = line % 4;
        bool front = (rod + stake) % 2 == 0;
        double n = Hashing.Unit(seed, x, y, 1) - 0.5;
        if (lx is >= 3 and <= 5 && !front) return Lit((115, 91, 66), (lx == 3 ? 16 : lx == 5 ? -20 : 0) + n * 18 + Streak(seed, py, px, 16, 2) * 10); // Stake vor der Rute
        if (iy == 3)
            return lx is 0 or 7 && Hashing.Unit(seed, stake, rod, 2) < 0.55 ? Clear : Lit((56, 44, 33), n * 22);
        double tone = (Hashing.Unit(seed, rod, 0, 3) - 0.5) * 34 + (iy == 0 ? 16 : iy == 2 ? -20 : 2) + (front ? 6 : -14) + Streak(seed + 4, px, py, 8, 1) * 12 + n * 14;
        return Lit(Hashing.Unit(seed, rod, 0, 5) < 0.4 ? (131, 103, 73) : (157, 126, 88), tone);
    }

    // ---------------- Maschinen ----------------

    /// <summary>Stirn der Welle um die Kachelecke: außen der schmale Eisenreif, darin das Hirnholz.</summary>
    private static Texel ShaftCap(int x, int y)
    {
        double dx = System.Math.Min(x + 0.5, 31.5 - x), dy = System.Math.Min(y + 0.5, 31.5 - y);
        return System.Math.Max(dx, dy) > 3.1 ? Drawn(BlockRegistry.TileTransIron, x, y) : Butt(7455, x, y, (143, 108, 73), 0, 0);
    }

    /// <summary>Boden der Rinne: drei Bretter längs, das mittlere blankgerutscht.</summary>
    private static Texel ChuteFloor(int along, int across)
    {
        if (across is 12 or 20) return Lit((63, 48, 35), (Hashing.Unit(7456, along, across, 1) - 0.5) * 26);
        double worn = System.Math.Exp(-System.Math.Pow((across - 16) / 5.5, 2)), edge = across is 13 or 21 ? 12 : across is 11 or 19 ? -12 : 0;
        var c = Beam(7457 + (across > 20 ? 2 : across > 12 ? 1 : 0), along, across, (161, 124, 83), 1 - worn * 0.35);
        double k = 1 + (worn * 16 + edge) / 125;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Sägemehl: feines, fahles Mehl mit kurzen Spänen.</summary>
    private static Texel Shavings(int x, int y)
    {
        double light = Fbm(7458, x + 0.5, y + 0.5, 8) * 18 + (Hashing.Unit(7459, x, y, 1) - 0.5) * 26;
        double chip = Hashing.Unit(7460, (x + y) / 3, y, 2);
        return Lit((174, 148, 111), light + (chip < 0.1 ? -30 : chip > 0.93 ? 18 : 0));
    }

    /// <summary>Kupferdraht in Windungen von je drei Zeilen: rotbraun, stellenweise dunkel angelaufen.</summary>
    private static Texel CopperTurns(int x, int y)
    {
        double light = (y % 3) switch { 0 => 16, 1 => 0, _ => -42 } + (Hashing.Unit(5331, x, y, 1) - 0.5) * 12 + Fbm(5332, x + 0.5, y + 0.5, 8) * 24 + ((x + y / 3 * 5) % 16 == 0 ? -12 : 0);
        return Lit((150, 101, 78), light);
    }

    /// <summary>Mühlstein: körniger, graubrauner Sandstein mit Löchern und schrägen Schärfhieben.</summary>
    private static Texel Quern(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double light = Fbm(7465, px, py, 16) * 24 + Value(7466, px, py, 2) * 16 + (Hashing.Unit(7467, x, y, 1) - 0.5) * 30;
        if (Hashing.Unit(7468, x / 2, y, 2) < 0.06) light -= 30;
        if ((x + y * 2) % 8 == 0 && Hashing.Unit(7469, x / 4, y / 4, 3) < 0.6) light -= 16;
        return Lit((150, 143, 130), light);
    }

    /// <summary>Behauene Mühlsteine: die Rillen und Kanten der alten Zeichnung, dazu das Korn von <see cref="Quern"/>.</summary>
    private static Texel Dressed(Texel old, int x, int y)
    {
        var stone = Quern(x, y);
        double k = System.Math.Clamp((old.R * 0.299 + old.G * 0.587 + old.B * 0.114) / 196, 0.6, 1.1);
        return Rgb(stone.R * k, stone.G * k, stone.B * k);
    }

    /// <summary>Balgleder in Falten von vier Zeilen: unten in der Falte dunkel, darüber ein Wulst, speckig und fleckig.</summary>
    private static Texel BellowsFolds(int x, int y)
    {
        var c = Hide(7466, x, y, (122, 90, 66));
        double k = (y & 3) switch { 0 => 0.62, 1 => 0.98, 2 => 1.14, _ => 0.92 };
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Schindeln in Wind und Sonne: silbrig, aber braun im Grund statt violett.</summary>
    private static Texel Sunned(Texel c) => (c.R, Clamp(c.G * 0.97), Clamp(c.B * 0.87), c.A);

    /// <summary>Korn im Auge der Mühle: einzelne Körner, jedes mit Licht oben und Schatten darunter.</summary>
    private static Texel Kernels(int x, int y)
    {
        int row = y / 2, sx = Wrap(x + row * 5 % 3, 32), kernel = sx / 3, ix = sx % 3;
        double tone = (Hashing.Unit(7476, kernel, row, 1) - 0.5) * 44 + Value(7478, x + 0.5, y + 0.5, 8) * 10;
        return Lit((172, 142, 98), tone + (y % 2 == 0 ? 9 : -11) + (ix == 2 ? -20 : 0) + (Hashing.Unit(7477, x, y, 2) - 0.5) * 12);
    }

    /// <summary>Riemen des Förderbands in der alten Aufteilung, das Leder matter und rissig, Kante und Naht ohne Gelb.</summary>
    private static Texel BeltHi(int along, int across, bool grip)
    {
        var c = BandLeather(along, across, grip);
        if (across is < 2 or > 29) return c;
        double x = along + 0.5, y = across + 0.5, light = Fbm(7463, x, y, 8) * 16 + (Hashing.Unit(7464, along, across, 1) - 0.5) * 20;
        if (across is < 6 or > 25)
        {
            c = Drab(c, 0.6, 0.72);
            if (across is 4 or 27 && along % 4 == 3) light -= 46; // Stiche statt einer durchgehenden hellen Linie
        }
        double k = 1 + light / 125;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Rohes Leder: Narben, feine Falten, Flecken.</summary>
    private static Texel Hide(int seed, int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, _, _) = Cells(seed, px, py, 4);
        double light = Fbm(seed + 1, px, py, 16) * 26 + (Hashing.Unit(seed, id, 0, 1) - 0.5) * 22 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 18 - (d2 - d1 < 0.5 ? 20 : 0);
        return Lit(c, light);
    }

    /// <summary>Querleiste des Förderbands: sie wandert über die Kachel, deshalb hängt die Farbe nur von der Spalte ab.</summary>
    private static Texel CleatHi(int x, int y) =>
        Lit((185, 150, 105), (Hashing.Unit(5241, x, 0, 1) - 0.5) * 26 + Value(5242, x + 0.5, 0.5, 8) * 9 + (x is <= 4 or >= 27 ? -24 : x is 5 or 26 ? -9 : 0));
}
