using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Ton: Mauern: Ziegel, Lehm, Feldstein, Öfen und Essen (Regeln in TextureAtlas.Style.cs). Quader, polierter Stein, Kalkputz und Fachwerk stehen in
/// TextureAtlas.Masonry.cs, der Schlackenstein in TextureAtlas.Works.cs.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Gebrannte Ziegel: rostig bis braun, erdige Fugen. Dieselben an der Mauer, an der Esse, unter der Dampfmaschine und an den Herden.</summary>
    private static readonly Coursing Bricks = new(BrickRows, BrickJoints, (178, 106, 82), (140, 90, 72), (146, 134, 118), Spread: 0.7);

    /// <summary>Dieselben Ziegel, zu nah am Feuer gebrannt: fast dunkelbraun. Einzelne davon sitzen in jeder Mauer.</summary>
    private static readonly Coursing BurntBricks = Bricks with { Body = (118, 82, 64), Other = (108, 78, 63), Spread = 0.2 };

    /// <summary>Klinker am Herd mit Bratenwender: schärfer gebrannt, dunkel rotbraun.</summary>
    private static readonly Coursing Klinker = new(BrickRows, BrickJoints, (136, 94, 76), (102, 80, 70), (126, 117, 103), Spread: 0.6);

    /// <summary>Feuerziegel: so groß wie die roten, aber fahl ocker bis graubraun.</summary>
    private static readonly Coursing FireBricks = new(BrickRows, [[3, 14, 24], [8, 19, 30]], (216, 188, 150), (184, 157, 129), (146, 133, 116), Spread: 0.45);

    /// <summary>Bogensteine: Ziegel hochkant, je Lage einer, vom Feuer dunkel gebrannt.</summary>
    private static readonly Coursing ArchBricks = new(BrickRows, [[0]], (158, 104, 82), (126, 88, 72), (106, 96, 84), Spread: 0.6);

    /// <summary>An der Luft getrocknete Lehmziegel: groß, rundlich abgewittert, die Fugen aus demselben Lehm.</summary>
    private static readonly Coursing MudBricks = new(BlockRows, BlockJoints, (190, 158, 118), (164, 136, 103), (144, 123, 97), Spread: 0.4, Wear: 0.5);
    private static readonly Coursing DarkMudBricks = new(BlockRows, BlockJoints, (134, 108, 87), (112, 92, 76), (142, 122, 99), Spread: 0.55, Wear: 0.5);

    /// <summary>Kleine Quader an Zementierkiste, Sims und Türsturz.</summary>
    private static readonly Coursing Squared = new(BlockRows, BlockJoints, (162, 158, 148), (136, 131, 123), (114, 108, 98), Spread: 0.45);

    private static readonly (int R, int G, int B)[] FieldColors = [(165, 161, 152), (145, 143, 138), (174, 165, 149), (134, 133, 131), (153, 142, 129)];

    private static Texel? WallStyle(int tile, int x, int y) => tile switch
    {
        BlockRegistry.TileBrickWall or BlockRegistry.TileOvBrick or BlockRegistry.TileStove0 + 2 => Course(8101, x, y, IsBurnt(x, y, Bricks) ? BurntBricks : Bricks),
        BlockRegistry.TileStove0 + 3 => Course(8103, x, y, Klinker),
        BlockRegistry.TileMudBrick => Adobe(8111, x, y, MudBricks),
        BlockRegistry.TileMudBrickDark => Adobe(8117, x, y, DarkMudBricks),
        BlockRegistry.TileDryStoneWall => FieldStone(8121, x, y, (92, 84, 75), 0.45),
        BlockRegistry.TileCob => RammedEarth(8131, x, y),
        BlockRegistry.TileWattleDaub => Wattled(8141, x, y, new((180, 150, 114), Straw: 0.2, Cracks: 0.6, Ribs: 10, Grit: 0.8), BareDone),
        BlockRegistry.TileDaubWattleRaw => Wattled(8147, x, y, new((130, 107, 86), Straw: 0.26, Cracks: 0, Ribs: 8, Strokes: 2, Grit: 0.9), BareRaw),
        BlockRegistry.TileDaubWattleCracked => Wattled(8153, x, y, new((166, 141, 114), Straw: 0.24, Cracks: 1, Ribs: 5, Grit: 0.7), BareCracked),

        BlockRegistry.TileOvFire => Course(8161, x, y, FireBricks),
        BlockRegistry.TileOvFireSoot => Sooty(Course(8161, x, y, FireBricks), 0.62 + Fbm(8162, x + 0.5, y + 0.5, 16) * 0.25),
        BlockRegistry.TileOvStreak => SootStreak(8163, x, y),
        BlockRegistry.TileOvArch => Sooty(Course(8165, x, y, ArchBricks), 0.26 + Fbm(8166, x + 0.5, y + 0.5, 8) * 0.35),
        BlockRegistry.TileOvStone => Course(8167, x, y, Squared),
        BlockRegistry.TileOvFoot => FieldStone(8171, x, y, (126, 117, 104), 0.35),
        BlockRegistry.TileStove0 + 6 => FieldStone(8173, x, y, (146, 137, 121), 0.35),
        BlockRegistry.TileOvClay => Daubed(8181, x, y, OvenLoam),
        BlockRegistry.TileOvClaySoot => Sooty(Daubed(8181, x, y, OvenLoam), 0.66 + Fbm(8182, x + 0.5, y + 0.5, 8) * 0.2),
        BlockRegistry.TileStove0 => Daubed(8187, x, y, new((196, 144, 112), Straw: 0.16, Cracks: 0.25, Strokes: 1.4)),
        BlockRegistry.TileOvSoot => Sooted(8191, x, y),
        BlockRegistry.TileOvTerra => FiredClay(8193, x, y, (176, 116, 90)),
        _ => null,
    };

    /// <summary>Gehört dieser Bildpunkt zu einem der wenigen fast dunkelbraunen Ziegel? Zählt die Steine wie <see cref="Course"/>.</summary>
    private static bool IsBurnt(int px, int py, Coursing m)
    {
        int row = m.Rows.Length - 1;
        while (m.Rows[row] > py) row--;
        var joints = m.Joints[row % m.Joints.Length];
        int n = joints.Length - 1;
        while (n >= 0 && joints[n] > px) n--;
        return (row, n < 0 ? joints.Length - 1 : n) is (1, 0) or (2, 2) or (5, 1);
    }

    /// <summary>Korn eines Baustoffs, etwa −30 bis 30: einzelne Körner, kleine Flecken und hier und da eine Pore oder ein Glitzern.</summary>
    private static double Grain(int seed, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5, u = Hashing.Unit(seed, px, py, 21);
        return (Hashing.Unit(seed, px, py, 20) - 0.5) * 26 + Value(seed + 71, x, y, 2) * 11 + Value(seed + 72, x, y, 4) * 11 + (u < 0.05 ? -17 : u > 0.95 ? 14 : 0);
    }

    // ---------------- Ruß ----------------

    private static Texel Sooty(Texel c, double soot)
    {
        soot = System.Math.Clamp(soot, 0, 0.92);
        return Rgb(c.R + (33 - c.R) * soot, c.G + (28 - c.G) * soot, c.B + (25 - c.B) * soot);
    }

    /// <summary>Dicker Ruß in Feuerraum und Schlot: braunschwarz, mit abgeblätterten, grauen Stellen.</summary>
    private static Texel Sooted(int seed, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5, light = (Hashing.Unit(seed, px, py, 1) - 0.5) * 9 + System.Math.Max(0, Fbm(seed, x, y, 8)) * 16;
        return Rgb(27 + light * 1.1, 23 + light, 21 + light * 0.9);
    }

    /// <summary>Rußfahne über einer Öffnung, dünn aufgelegt: braunschwarze Schwaden, zwischen denen die Mauer durchscheint (dort ist die Kachel durchsichtig).</summary>
    private static Texel SootStreak(int seed, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5, thin = Value(seed, x, y, 4) * 0.5 + Value(seed + 1, x, y, 8) * 0.4 + (Hashing.Unit(seed, px, py, 13) - 0.5) * 0.9;
        if (thin > 0.24) return Clear;
        double light = Grain(seed + 2, px, py) * 0.4 + System.Math.Max(0, thin + 0.35) * 26;
        return Rgb(84 + light, 72 + light * 0.95, 61 + light * 0.9);
    }

    // ---------------- Lehm ----------------

    /// <summary>Lehmbewurf: Farbe, Anteil Strohhalme, Risse (0 keine, 1 ein ganzes Netz), wie weit das Flechtwerk durchdrückt, wie kräftig die Fingerstriche sind und wie grob das Korn ist.</summary>
    private readonly record struct Loam((int R, int G, int B) Color, double Straw, double Cracks, double Ribs = 0, double Strokes = 1, double Grit = 1.45);

    private static readonly Loam OvenLoam = new((198, 160, 126), Straw: 0.14, Cracks: 0.25, Strokes: 1.4);

    private static Texel Daubed(int seed, int px, int py, Loam m)
    {
        double x = px + 0.5, y = py + 0.5;
        double light = Fbm(seed + 1, x, y, 16) * 16 + Fbm(seed + 4, x, y, 8) * 10 + Grain(seed, px, py) * m.Grit;
        // Fingerstriche: je Fleck ein Zug in eine Richtung, in flachen Bögen
        var pull = Cells(seed + 7, x, y, 16);
        double turn = Hashing.Unit(seed, pull.Id, 0, 6) * System.Math.PI * 2, dx = x - pull.Cx + System.Math.Cos(turn) * 17, dy = y - pull.Cy + System.Math.Sin(turn) * 17;
        double ring = System.Math.Sqrt(dx * dx + dy * dy) / 2.6, t = ring - System.Math.Floor(ring);
        light += (t < 0.4 ? 8 : t > 0.7 ? -9 : 0) * m.Strokes * System.Math.Clamp(Value(seed + 9, x, y, 8) + 0.35, 0, 1);
        if (m.Ribs > 0)
        {
            // die Ruten darunter: acht übereinander, jede geht abwechselnd vor und hinter einen Pfahl
            double bulge = System.Math.Max(0, System.Math.Cos((x / 8 + (py >> 2)) * System.Math.PI));
            light += ((py & 3) < 2 ? 1 : -1) * bulge * m.Ribs * System.Math.Clamp(Value(seed + 11, x, y, 16) + 0.7, 0, 1);
        }
        if (m.Cracks > 0)
        {
            double wx = x + Fbm(seed + 13, x, y, 8) * 2.4, wy = y + Fbm(seed + 14, x, y, 8) * 2.4;
            var field = Cells(seed + 15, wx, wy, m.Cracks < 1 ? 16 : 8);
            double open = Value(seed + 16, x, y, 8) + m.Cracks * 1.6 - 0.95, gap = field.D2 - field.D1;
            if (open > 0 && gap < 0.95) light -= 26 + m.Cracks * 14;
            else if (open > 0 && gap < 1.9) light += 5;
        }
        double straw = Straw(seed + 17, px, py, m.Straw);
        double k = 1 + light / 130;
        return Rgb(m.Color.R * k + straw * 26, m.Color.G * k + straw * 25, m.Color.B * k + straw * 15);
    }

    /// <summary>Kahle Stellen im Lehm auf dem Flechtwerk: Mitte und halbe Größe. Im frischen Bewurf viele, beim Trocknen zwei, am fertigen Block keine (an jeder Stelle der Wand säße dieselbe).</summary>
    private static readonly (double X, double Y, double Rx, double Ry)[]
        BareRaw = [(9, 7, 7, 5), (24, 19, 6.5, 6), (8, 27, 5, 4)], BareCracked = [(22, 10, 6, 4.5), (6.5, 24, 4, 3.5)], BareDone = [];

    /// <summary>
    /// Lehm auf Flechtwerk zwischen zwei Pfosten (an der Blockgrenze stehen sie zu zweit). Wo der Lehm abgeplatzt ist (<paramref name="bare"/>), schauen die Ruten durch:
    /// waagerecht, abwechselnd vor und hinter den Staken.
    /// </summary>
    private static Texel Wattled(int seed, int px, int py, Loam m, (double X, double Y, double Rx, double Ry)[] bare)
    {
        double x = px + 0.5, y = py + 0.5;
        if (px < 2 || px >= TileSize - 2)
        {
            double fiber = (Hashing.Unit(seed, px, py / 6, 41) - 0.5) * 26 + Value(seed + 42, x, y, 4) * 10 + Grain(seed + 43, px, py) * 0.5 + (px is 0 or 30 ? 7 : -7);
            double w = 1 + fiber / 130;
            return Rgb(112 * w, 88 * w, 64 * w);
        }
        double open = -1;
        foreach (var (cx, cy, rx, ry) in bare) open = System.Math.Max(open, 1 - System.Math.Sqrt((x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry)));
        if (open > -0.6) open += Value(seed + 45, x, y, 4) * 0.45 + (Hashing.Unit(seed, px, py, 46) - 0.5) * 0.12;
        if (open <= 0)
        {
            var clay = Daubed(seed, px, py, m);
            return open > -0.16 ? Rgb(clay.R * 1.12, clay.G * 1.12, clay.B * 1.1) : clay; // Bruchkante im Licht
        }
        int row = py >> 2, iy = py & 3;
        bool stake = (px & 15) is >= 7 and <= 9, front = (row + (px >> 4) & 1) == 0;
        double light = Grain(seed + 47, px, py) * 0.7 + (Hashing.Unit(seed, row, px >> 4, 48) - 0.5) * 22 - (open < 0.12 ? 18 : 0);
        if (stake && !front) light += ((px & 15) - 8) * -12 - 6;
        else light += iy switch { 0 => 18, 1 => 6, 2 => -12, _ => -44 };
        double k = 1 + light / 130;
        return Rgb(136 * k, 111 * k, 84 * k);
    }

    /// <summary>Strohhäcksel: 1 auf einem hellen Halm, −0,6 auf einem dunklen, sonst 0. <paramref name="share"/>: Anteil der Vierer-Felder, in denen einer liegt.</summary>
    private static double Straw(int seed, int px, int py, double share)
    {
        const int cell = 4;
        double x = px + 0.5, y = py + 0.5;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int cx = px / cell + dx, cy = py / cell + dy, wx = Wrap(cx, TileSize / cell), wy = Wrap(cy, TileSize / cell);
            if (Hashing.Unit(seed, wx, wy, 10) > share) continue;
            double sx = (cx + Hashing.Unit(seed, wx, wy, 11)) * cell, sy = (cy + Hashing.Unit(seed, wx, wy, 12)) * cell;
            double turn = Hashing.Unit(seed, wx, wy, 13) * System.Math.PI, vx = System.Math.Cos(turn), vy = System.Math.Sin(turn);
            double along = (x - sx) * vx + (y - sy) * vy, across = System.Math.Abs((x - sx) * vy - (y - sy) * vx);
            if (System.Math.Abs(along) < 1.2 + Hashing.Unit(seed, wx, wy, 14) * 1.5 && across < 0.45) return Hashing.Unit(seed, wx, wy, 15) < 0.7 ? 1 : -0.6;
        }
        return 0;
    }

    /// <summary>Lehmziegel mit Häcksel, der aus der Fläche steht.</summary>
    private static Texel Adobe(int seed, int px, int py, Coursing m)
    {
        var c = Course(seed, px, py, m);
        double straw = Straw(seed + 1, px, py, 0.26) * 0.8;
        return straw == 0 ? c : Rgb(c.R + straw * 26, c.G + straw * 25, c.B + straw * 15);
    }

    /// <summary>Oberkanten der gestampften Lagen und ihre Erde: Jede Schüttung war etwas anders.</summary>
    private static readonly (int Top, int R, int G, int B)[] RammedLayers =
        [(0, 180, 151, 117), (6, 168, 142, 112), (11, 184, 157, 124), (17, 172, 143, 110), (22, 178, 153, 121), (27, 166, 138, 109)];

    /// <summary>Stampflehm: waagerechte Lagen, unten in jeder dicht gestampft, darin kleine Steine und wenig Stroh.</summary>
    private static Texel RammedEarth(int seed, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5, v = y + Value(seed, x, 0.5, 16) * 1.5 + Value(seed + 1, x, 0.5, 8) * 0.7;
        v -= 32 * System.Math.Floor(v / 32);
        int n = RammedLayers.Length - 1;
        while (RammedLayers[n].Top > v) n--;
        var c = RammedLayers[n];
        double deep = (n + 1 < RammedLayers.Length ? RammedLayers[n + 1].Top : TileSize) - v, grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        double light = Grain(seed, px, py) * 1.35 + Fbm(seed + 2, x, y, 16) * 12 + (Hashing.Unit(seed, n, 0, 11) - 0.5) * 10;
        if (deep < 1) light -= Value(seed + 3, x, y, 8) > -0.2 ? 15 : 3;
        else if (v - c.Top < 1) light += 7;
        var stone = Cells(seed + 7, x, y, 8);
        if (stone.D1 < 0.6 + Hashing.Unit(seed, stone.Id, 0, 8) * 0.8 && Hashing.Unit(seed, stone.Id, 0, 9) < 0.5)
        {
            double lit = (stone.Cx - x + stone.Cy - y) * 7 + grit * 8;
            return Hashing.Unit(seed, stone.Id, 0, 10) < 0.5 ? Rgb(182 + lit, 170 + lit, 151 + lit) : Rgb(138 + lit, 127 + lit, 114 + lit);
        }
        double straw = Straw(seed + 9, px, py, 0.1), k = 1 + light / 130;
        return Rgb(c.R * k + straw * 24, c.G * k + straw * 23, c.B * k + straw * 14);
    }

    /// <summary>Gebrannter Ton ohne Fugen: wolkig vom Brand, mit Poren und Sandkörnern.</summary>
    private static Texel FiredClay(int seed, int px, int py, (int R, int G, int B) c)
    {
        double x = px + 0.5, y = py + 0.5;
        double light = Fbm(seed, x, y, 16) * 18 + Grain(seed, px, py) * 1.1;
        double k = 1 + light / 130;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    // ---------------- Feldstein ----------------

    /// <summary>
    /// Feldsteine, lagig versetzt: Ecke und Größe jedes Steins, lückenlos über die Kachel und über ihre Ränder hinweg. Flache und dicke Lagen wechseln, in schmalen Lücken
    /// liegen zwei kleine übereinander. Gerade Kanten sieht man nicht: <see cref="FieldStone"/> verbiegt sie und rundet jeden Stein.
    /// </summary>
    private static readonly (int X, int Y, int W, int H)[] FieldStones =
    [
        (2, 0, 9, 7), (11, 0, 7, 7), (18, 0, 10, 7), (28, 0, 6, 7),
        (6, 7, 13, 5), (19, 7, 8, 5), (27, 7, 11, 5),
        (0, 12, 8, 8), (8, 12, 10, 4), (8, 16, 10, 4), (18, 12, 5, 8), (23, 12, 9, 8),
        (4, 20, 8, 5), (12, 20, 13, 5), (25, 20, 11, 5),
        (1, 25, 10, 7), (11, 25, 6, 7), (17, 25, 8, 7), (25, 25, 8, 7),
    ];

    /// <summary>Welcher Stein an welcher Stelle der Kachel liegt.</summary>
    private static readonly byte[] FieldMap = LayFieldStones();

    private static byte[] LayFieldStones()
    {
        var map = new byte[TileSize * TileSize];
        for (int n = 0; n < FieldStones.Length; n++)
        for (int y = 0; y < FieldStones[n].H; y++)
        for (int x = 0; x < FieldStones[n].W; x++)
            map[Wrap(FieldStones[n].Y + y, TileSize) * TileSize + Wrap(FieldStones[n].X + x, TileSize)] = (byte)n;
        return map;
    }

    /// <summary>Mauer aus Feldsteinen: rundlich, jeder mit eigener Farbe, oben links im Licht; dazwischen Schatten (trocken gesetzt) oder erdiger Mörtel.</summary>
    /// <param name="joint">Farbe in der Fuge.</param>
    /// <param name="gap">Halbe Breite der Fuge in Bildpunkten.</param>
    private static Texel FieldStone(int seed, int px, int py, (int R, int G, int B) joint, double gap)
    {
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        double u = x + Value(seed + 1, x, y, 16) * 1.5 + Value(seed + 2, x, y, 8) * 0.9, v = y + Value(seed + 3, x, y, 16) * 1.4 + Value(seed + 4, x, y, 8) * 0.8;
        int n = FieldMap[Wrap((int)System.Math.Floor(v), TileSize) * TileSize + Wrap((int)System.Math.Floor(u), TileSize)];
        var s = FieldStones[n];
        double hx = s.W / 2.0, hy = s.H / 2.0, dx = u - s.X - hx, dy = v - s.Y - hy;
        dx -= TileSize * System.Math.Round(dx / TileSize);
        dy -= TileSize * System.Math.Round(dy / TileSize);
        double round = System.Math.Min(hx, hy) * (0.5 + 0.35 * Hashing.Unit(seed, n, 0, 2));
        double qx = System.Math.Abs(dx) - (hx - gap - round), qy = System.Math.Abs(dy) - (hy - gap - round), ox = System.Math.Max(qx, 0), oy = System.Math.Max(qy, 0);
        double away = System.Math.Sqrt(ox * ox + oy * oy) + System.Math.Min(System.Math.Max(qx, qy), 0) - round; // unter 0: im Stein
        if (away > 0) return Tone(joint, grit * 6 + Fbm(seed + 9, x, y, 8) * 8 - System.Math.Min(away, 2) * 7);
        var c = FieldColors[(int)(Hashing.Unit(seed, n, 0, 3) * FieldColors.Length)];
        double rim = System.Math.Clamp(1 + away / 2.4, 0, 1);
        double light = (Hashing.Unit(seed, n, 0, 4) - 0.5) * 24 - (dx / hx * 0.55 + dy / hy) * 22 * rim + grit * 8 + Fbm(seed + 11 + n, x, y, 8) * 13;
        if (Hashing.Unit(seed, px, py, 5) < 0.05) light -= 18;
        double k = 1 + light / 130;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }
}
