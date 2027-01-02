using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bilder des Pakets Masonry. Die Steine zeigen das Gestein, aus dem sie sind: Jeder nimmt ein anderes Stück aus der Zeichnung seines Felsblocks
/// (Fliesen und alte Mauern aus polierter Platte und Quadermauer). Was über die Blockgrenze geht, ist in allen drei Abwandlungen gleich.
/// </summary>
public static partial class TextureAtlas
{
    internal static Texel StoneWallTexel(int k, int x, int y)
    {
        const int looks = StoneWalls.Looks;
        if (k < StoneWalls.TileCobble) return DrystoneTexel(StoneWalls.FenceRocks[k / looks], k % looks, x, y);
        if (k < StoneWalls.TileFan) return CobbleTexel(StoneWalls.CobbleRocks[(k - StoneWalls.TileCobble) / looks], k % looks, x, y);
        if (k < StoneWalls.TileDiamond) return FanTexel(StoneWalls.FanRocks[(k - StoneWalls.TileFan) / looks], (k - StoneWalls.TileFan) % looks, x, y);
        if (k < StoneWalls.TileCracked) return DiamondTexel((k - StoneWalls.TileDiamond) / looks, (k - StoneWalls.TileDiamond) % looks, x, y);
        if (k < StoneWalls.TileAged) return CrackedTexel((k - StoneWalls.TileCracked) / looks, (k - StoneWalls.TileCracked) % looks, x, y);
        if (k < StoneWalls.TileAgedPolished) return AgedTexel((k - StoneWalls.TileAged) / looks, (k - StoneWalls.TileAged) % looks, x, y);
        return AgedPolishedTexel((k - StoneWalls.TileAgedPolished) / looks, (k - StoneWalls.TileAgedPolished) % looks, x, y);
    }

    // ---------------- Fels als Vorlage ----------------

    private sealed record Quarried(Texel[] Pixels, double R, double G, double B)
    {
        /// <summary>
        /// Ein Bildpunkt aus dem Gestein, etwas zur mittleren Farbe hin (die Risse und Buckel des Blocks wären in einem kleinen Stein zu viel);
        /// <paramref name="keep"/> so viel bleibt von seiner Zeichnung.
        /// </summary>
        public (double R, double G, double B) At(int x, int y, double keep = 0.8)
        {
            var c = Pixels[(y & 31) * TileSize + (x & 31)];
            return (R + (c.R - R) * keep, G + (c.G - G) * keep, B + (c.B - B) * keep);
        }
    }

    private static readonly ConcurrentDictionary<int, Quarried> Quarries = new();

    private static Quarried Quarry(int tile) => Quarries.GetOrAdd(tile, t => Alone(() =>
    {
        var px = new Texel[TileSize * TileSize];
        double r = 0, g = 0, b = 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var c = px[y * TileSize + x] = PixelHi(t, x, y); // wie der Felsblock im Spiel aussieht
            (r, g, b) = (r + c.R, g + c.G, b + c.B);
        }
        return new Quarried(px, r / px.Length, g / px.Length, b / px.Length);
    }));

    /// <summary>Der rohe Fels eines Gesteins (Stelle in <see cref="StoneWalls.Kinds"/>).</summary>
    private static Quarried Raw(int rock) => Quarry(BlockRegistry.Get(StoneWalls.Kinds[rock]).TileSide);

    // ---------------- Trockenmauer ----------------

    /// <summary>Wie die Steine einer Trockenmauer liegen: Rechtecke (dürfen über den Rand gehen), Rundung, halbe Fuge und wie krumm die Kanten sind.</summary>
    private sealed class Laying
    {
        public readonly (int X, int Y, int W, int H)[] Stones;
        public readonly byte[] Map;
        public readonly int Wide, High;
        public readonly double Round, Gap, Wobble;

        public Laying(double round, double gap, double wobble, params (int X, int Y, int W, int H)[] stones) : this(round, gap, wobble, TileSize, TileSize, stones) { }

        /// <summary>Über eine größere Fläche, für die Bilder aus mehreren Kacheln (<see cref="WallPanels"/>).</summary>
        public Laying(double round, double gap, double wobble, int wide, int high, (int X, int Y, int W, int H)[] stones)
        {
            (Round, Gap, Wobble, Stones, Wide, High) = (round, gap, wobble, stones, wide, high);
            Map = new byte[wide * high];
            if (stones.Length > 256) throw new InvalidOperationException($"{stones.Length} Steine in einem Bild");
            for (int n = 0; n < stones.Length; n++)
            for (int y = 0; y < stones[n].H; y++)
            for (int x = 0; x < stones[n].W; x++)
                Map[Wrap(stones[n].Y + y, high) * wide + Wrap(stones[n].X + x, wide)] = (byte)n;
        }
    }

    /// <summary>Spaltendes Gestein (Schiefer, Phyllit, Tonstein, Gneis): flache, lange Platten.</summary>
    private static readonly Laying FlatStones = new(0.18, 0.45, 0.55,
        (3, 0, 15, 5), (18, 0, 12, 5), (30, 0, 5, 5),
        (9, 5, 10, 4), (19, 5, 16, 4), (35, 5, 6, 4),
        (0, 9, 13, 5), (13, 9, 9, 5), (22, 9, 10, 5),
        (6, 14, 14, 4), (20, 14, 11, 4), (31, 14, 7, 4),
        (2, 18, 9, 5), (11, 18, 16, 5), (27, 18, 7, 5),
        (8, 23, 13, 4), (21, 23, 9, 4), (30, 23, 10, 4),
        (0, 27, 11, 5), (11, 27, 13, 5), (24, 27, 8, 5));

    /// <summary>Geschichtetes Gestein (Kalkstein, Sandstein): grob behauene Lagen.</summary>
    private static readonly Laying BeddedStones = new(0.35, 0.55, 0.8,
        (2, 0, 14, 8), (16, 0, 11, 8), (27, 0, 7, 8),
        (9, 8, 12, 7), (21, 8, 15, 7), (36, 8, 5, 7),
        (0, 15, 10, 9), (10, 15, 13, 9), (23, 15, 9, 9),
        (5, 24, 15, 8), (20, 24, 8, 8), (28, 24, 9, 8));

    /// <summary>Hartes, massiges Gestein (Granit, Basalt, Andesit, Marmor …): große kantige Brocken mit Zwickelsteinen.</summary>
    private static readonly Laying BlockStones = new(0.28, 0.6, 1.1,
        (3, 0, 12, 11), (15, 0, 9, 6), (15, 6, 9, 5), (24, 0, 11, 11),
        (0, 11, 9, 10), (9, 11, 13, 10), (22, 11, 10, 10),
        (5, 21, 11, 11), (16, 21, 14, 11), (30, 21, 7, 11));

    /// <summary>Rundliche Knollen (Konglomerat, Kreide, Bauxit, Suevit, Hornstein).</summary>
    private static readonly Laying RoundStones = new(0.72, 0.5, 1.0,
        (2, 0, 9, 8), (11, 0, 8, 8), (19, 0, 10, 8), (29, 0, 5, 8),
        (6, 8, 12, 7), (18, 8, 9, 7), (27, 8, 11, 7),
        (0, 15, 9, 9), (9, 15, 10, 5), (9, 20, 10, 4), (19, 15, 6, 9), (25, 15, 7, 9),
        (4, 24, 8, 8), (12, 24, 12, 8), (24, 24, 12, 8));

    private static Laying LayingOf(int rock) => rock switch
    {
        4 or 6 or 11 or 15 or StoneWalls.Shale => FlatStones,
        2 or 3 or 12 or 13 => BeddedStones,
        9 or 10 or 14 or 17 or 19 => RoundStones,
        _ => BlockStones,
    };

    /// <summary>Die Steine der Trockenmauer-Kachel eines Gesteins als Rechtecke in 32 × 32 Punkten (ohne Fuge), für die vorstehenden Steine im Steinzaun.</summary>
    internal static (int X0, int Y0, int X1, int Y1)[] StoneRects(int rock) => [.. LayingOf(rock).Stones.Select(s => (s.X + 1, s.Y + 1, s.X + s.W - 1, s.Y + s.H - 1))];

    private static Texel DrystoneTexel(int rock, int look, int px, int py)
    {
        var lay = _moreX > 0 ? WideLayings.Value[LayingOf(rock)] : LayingOf(rock);
        var quarry = Raw(rock);
        int seed = 21000 + rock * 31;
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        double u = x + Value(seed + 1, x, y, 16) * 1.5 * lay.Wobble + Value(seed + 2, x, y, 8) * 0.9 * lay.Wobble;
        double v = y + Value(seed + 3, x, y, 16) * 1.3 * lay.Wobble + Value(seed + 4, x, y, 8) * 0.8 * lay.Wobble;
        int n = lay.Map[Wrap((int)System.Math.Floor(v), lay.High) * lay.Wide + Wrap((int)System.Math.Floor(u), lay.Wide)];
        var s = lay.Stones[n];
        double hx = s.W / 2.0, hy = s.H / 2.0, dx = u - s.X - hx, dy = v - s.Y - hy;
        dx -= lay.Wide * System.Math.Round(dx / lay.Wide);
        dy -= lay.High * System.Math.Round(dy / lay.High);
        double round = System.Math.Min(hx, hy) * (lay.Round + 0.2 * Hashing.Unit(seed, n, 0, 2));
        double qx = System.Math.Abs(dx) - (hx - lay.Gap - round), qy = System.Math.Abs(dy) - (hy - lay.Gap - round), ox = System.Math.Max(qx, 0), oy = System.Math.Max(qy, 0);
        double away = System.Math.Sqrt(ox * ox + oy * oy) + System.Math.Min(System.Math.Max(qx, qy), 0) - round; // unter 0: im Stein

        if (away > 0)
        {
            // Trocken gesetzt: in den Fugen Schatten, darin ab und zu ein kleiner Zwickelstein
            var bit = Cells(seed + 9, x, y, 4);
            if (bit.D1 < 1.5 && away > 0.35 && Hashing.Unit(seed, bit.Id, 0, 3) < 0.3)
            {
                double lit = (bit.Cx - x + bit.Cy - y) * 8;
                return Rgb(quarry.R * 0.66 + lit, quarry.G * 0.66 + lit, quarry.B * 0.66 + lit);
            }
            double deep = 0.36 + grit * 0.04 - System.Math.Min(away, 1.6) * 0.05;
            return Rgb(quarry.R * deep + 6, quarry.G * deep + 4, quarry.B * deep + 2);
        }

        // Steine auf der Blockgrenze sind in allen Abwandlungen gleich, die inneren wechseln
        int own = s.X < 1 || s.Y < 1 || s.X + s.W > TileSize - 1 || s.Y + s.H > TileSize - 1 ? 0 : look;
        int at = (int)(Hashing.Unit(seed, n, own, 3) * 1024);
        var (r, g, b) = quarry.At(px + at % 32, py + at / 32);
        double tone = (n * 5 % 7 - 3) * 5 + (Hashing.Unit(seed, n, own, 4) - 0.5) * 18, warm = (Hashing.Unit(seed, n, own, 5) - 0.5) * 7;
        double rim = System.Math.Clamp(1 + away / 2.6, 0, 1);
        double light = tone - (dx / hx * 0.55 + dy / hy) * 30 * rim + grit * 5 + Fbm(seed + 11 + n % 7, x, y, 8) * 9;
        if (away > -1.2) light += dy > 0 ? -15 : 9; // Kante: unten im Schatten, oben im Licht
        if (Hashing.Unit(seed, px, py, 6) < 0.04) light -= 20;
        double k = 1 + light / 125;
        return Rgb((r + warm) * k, g * k, (b - warm) * k);
    }

    // ---------------- Bruchstein ----------------

    /// <summary>
    /// Bruchsteine in Lehmmörtel: kantige Brocken jeder Größe, der Mörtel liegt tief im Schatten. Die drei Abwandlungen der einzelnen Kachel unterscheiden sich nur im Ton
    /// der inneren Steine; an Wänden liegt das große Bild (<see cref="WallPanels"/>).
    /// </summary>
    private static Texel CobbleTexel(int rock, int look, int px, int py)
    {
        var quarry = Raw(rock);
        int seed = 22000 + rock * 31;
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        double u = x + Value(seed + 1, x, y, 8) * 1.5 + Value(seed + 2, x, y, 4) * 0.7, v = y + Value(seed + 3, x, y, 8) * 1.3 + Value(seed + 4, x, y, 4) * 0.7;
        var (gap, id, dx, dy, size) = Rubble(seed + 5, u, v, 8);
        double wide = 1.0 + Value(seed + 6, x, y, 8) * 0.4;
        if (gap < wide)
        {
            var m = DeepJoint(quarry);
            double deep = 1 + grit * 0.1 + Fbm(seed + 7, x, y, 8) * 0.16 - (gap < wide * 0.55 ? 0.14 : 0);
            if (Hashing.Unit(seed, px, py, 8) < 0.06) deep += 0.32; // Kiesel im Mörtel
            return Rgb(m.R * deep, m.G * deep, m.B * deep);
        }
        int wx = id % 4, wy = id / 4;
        int own = _moreX > 0 || wx is 0 or 3 || wy is 0 or 3 ? 0 : look;
        int at = (int)(Hashing.Unit(seed, id, own, 3) * 1024);
        var (r, g, b) = quarry.At(px + at % 32, py + at / 32);
        double warm = (Hashing.Unit(seed, id, own, 5) - 0.5) * 9;
        double light = (id * 5 % 7 - 3) * 6 + (Hashing.Unit(seed, id, own, 4) - 0.5) * 22 + System.Math.Clamp(-(dx + dy) / (6 * size), -1, 1) * 15 + grit * 6 + Fbm(seed + 11 + id % 5, x, y, 8) * 10 + (quarry.G < 80 ? 26 : 9); // dunkler Fels etwas heller, sonst verschwimmt die Mauer
        if (gap < wide + 1.2) light += dx + dy < 0 ? 18 : -24; // gebrochene Kante
        // zweite Bruchfläche: ein Teil des Steins liegt schräg und fängt das Licht anders
        double cut = dx * System.Math.Cos(id * 2.4) + dy * System.Math.Sin(id * 2.4);
        if (cut > 0.8) light -= 12; else if (cut > 0.0) light += 8;
        if (Hashing.Unit(seed, px, py, 9) < 0.035) light -= 18;
        double k = 1 + light / 125;
        return Rgb((r + warm) * k, g * k, (b - warm) * k);
    }

    /// <summary>Lehmmörtel zu einem Gestein: immer deutlich dunkler als die Steine, bei sehr dunklem Fels heller, damit die Fugen zu sehen sind.</summary>
    private static (double R, double G, double B) Mortar(Quarried q)
    {
        var (r, g, b) = (q.R * 0.3 + 82, q.G * 0.3 + 68, q.B * 0.3 + 50);
        double stone = (q.R + q.G + q.B) / 3, aim = stone > 78 ? stone * 0.54 : stone + 26, k = aim * 3 / (r + g + b);
        return (r * k, g * k, b * k);
    }

    // ---------------- Fächerpflaster ----------------

    /// <summary>
    /// Kleine Steine in Bögen (Vintage Story: cobblestonefan): Fächer wie Fischschuppen, je 32 breit und 16 hoch versetzt, darin drei Ringe aus Steinen.
    /// Das Muster schließt ringsum an, gedreht oder gespiegelt wird es nicht.
    /// </summary>
    private static Texel FanTexel(int rock, int look, int px, int py)
    {
        const int radius = 16;
        const double ring = radius / 3.0;
        int seed = 23000 + (rock == StoneWalls.Mixed ? 0 : rock * 31);
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) * 2 - 1;

        // Die unterste Schuppe, die den Punkt deckt, liegt obenauf
        double cx = 0, cy = 0, far = 0;
        for (int row = SpanY / radius; row >= -1; row--)
        {
            double ry = row * radius, shift = (row & 1) * radius, rx = System.Math.Round((x - shift) / (2 * radius)) * 2 * radius + shift;
            double d = System.Math.Sqrt((x - rx) * (x - rx) + (y - ry) * (y - ry));
            if (d > radius) continue;
            (cx, cy, far) = (rx, ry, d);
            break;
        }
        double wobble = Value(seed + 2, x, y, 4) * 0.45;
        int band = (int)System.Math.Min(2, (far + wobble) / ring);
        double mid = band * ring + ring / 2.0, turn = System.Math.Atan2(y - cy, x - cx), step = band == 0 ? 2.1 : 6.3 / mid;
        double along = (turn + System.Math.PI + (band & 1) * step / 2) / step;
        int piece = (int)System.Math.Floor(along);
        double part = along - piece, inBand = far + wobble - band * ring;
        // Fugen zwischen den Ringen, zwischen den Steinen eines Rings und am Rand der Schuppe
        double sideGap = System.Math.Min(part, 1 - part) * step * System.Math.Max(far, 1.5);
        bool rim = far > radius - 1.1, joint = rim || inBand < 0.9 || band > 0 && sideGap < 0.55;

        var quarry = Raw(rock == StoneWalls.Mixed ? MixedRock(seed, (int)System.Math.Round(cx / 16), (int)System.Math.Round(cy / 16), band, piece) : rock);
        if (joint)
        {
            var mortared = rock == StoneWalls.Mixed ? Raw(1) : quarry; // bunt: überall derselbe Mörtel
            var (jr, jg, jb) = Mortar(mortared);
            // Der Rand jedes Fächers setzt sich ab, damit man die Bögen sieht: tiefer, bei dunklem Fels heller
            bool dark = mortared.R + mortared.G + mortared.B < 3 * 78;
            double shade = grit * 9 + Fbm(seed + 7, x, y, 8) * 8 + (dark ? rim ? 14 : -12 : rim ? rock == StoneWalls.Mixed ? -30 : -14 : 0);
            return Rgb(jr + shade, jg + shade, jb + shade * 0.9);
        }

        // Mitte des Steins auf der Kachel: Steine nahe am Rand sind in allen Abwandlungen gleich
        double mt = (piece + 0.5) * step - System.Math.PI - (band & 1) * step / 2;
        int sx = Wrap((int)System.Math.Floor(cx + System.Math.Cos(mt) * mid), TileSize), sy = Wrap((int)System.Math.Floor(cy + System.Math.Sin(mt) * mid), TileSize);
        int own = _moreX > 0 ? 0 : sx < 4 || sx > TileSize - 5 || sy < 4 || sy > TileSize - 5 ? 0 : look;
        int id = FanAt((int)System.Math.Round(cx / 16), (int)System.Math.Round(cy / 16)) * 256 + band * 64 + Wrap(piece, 64);
        int at = (int)(Hashing.Unit(seed, id, own, 3) * 1024);
        var (r, g, b) = quarry.At(px + at % 32, py + at / 32);
        double light = (Hashing.Unit(seed, id, own, 4) - 0.5) * 34 + grit * 7 + Fbm(seed + 11, x, y, 8) * 8 + (band == 1 ? -9 : band == 2 ? 8 : 0);
        double nx = System.Math.Cos(turn), ny = System.Math.Sin(turn), lit = -(nx + ny); // nach außen weisende Seite
        if (inBand < 1.9) light += -lit * 14; else if (inBand > ring - 1.2) light += lit * 14;
        if (band > 0 && sideGap < 1.4) light += (part < 0.5 ? 1 : -1) * (ny - nx) * 9;
        if (Hashing.Unit(seed, px, py, 6) < 0.03) light -= 18;
        double k = 1 + light / 125;
        return Rgb(r * k, g * k, b * k);
    }

    /// <summary>Gemischtes Pflaster: je Stein eines der sechs Gesteine aus Vintage Storys Mischung.</summary>
    private static int MixedRock(int seed, int cx, int cy, int band, int piece) =>
        new[] { 1, 8, 11, 10, 15, StoneWalls.Bauxite }[(int)(Hashing.Unit(seed, FanAt(cx, cy) * 4 + band, Wrap(piece, 64), 12) * 6)];

    /// <summary>Nummer eines Fächers nach seiner Mitte in Schritten von 16 Bildpunkten, über die ganze Fläche gezählt.</summary>
    private static int FanAt(int cx, int cy) => Wrap(cx, SpanX / 16) * (SpanY / 16) + Wrap(cy, SpanY / 16);

    // ---------------- Rautenfliesen ----------------

    private static Texel DiamondTexel(int which, int look, int px, int py)
    {
        int seed = 24000 + which * 31;
        double x = px + 0.5, y = py + 0.5;
        // gedrehtes Gitter: Rauten mit 16 Bildpunkten von Spitze zu Spitze, eine genau in der Blockmitte
        double u = x + y, v = x - y;
        int cu = (int)System.Math.Floor((u + 8) / 16), cv = (int)System.Math.Floor((v + 8) / 16);
        double lu = u + 8 - cu * 16, lv = v + 8 - cv * 16; // 0 bis 16 in der Raute
        int mx = Wrap((cu + cv) * 8, TileSize), my = Wrap((cu - cv) * 8, TileSize); // Mitte der Raute auf der Kachel
        int own = mx == 16 && my == 16 ? look : 0;
        int cell = Wrap(cu, 4) * 4 + Wrap(cv, 4);
        bool odd = Wrap(cu + cv, 2) != 0; // Wechsel im Schachbrett der Rauten: (cu+cv) gerade an den Ecken und Kanten

        // Welches Gestein an dieser Raute liegt: die Rauten an Ecken, Kantenmitten und in der Mitte (gerade) und die dazwischen (ungerade)
        var (rock, shade) = which switch
        {
            StoneWalls.DiamondClean => (1, odd ? 0.76 : 1.1),
            StoneWalls.DiamondDark => odd ? (1, 1.05) : (16, 0.85),
            StoneWalls.DiamondLight => odd ? (1, 0.9) : (9, 1.0),
            _ => odd ? (mx == my ? (1, 1.05) : (4, 1.0)) : mx == my ? (15, 1.05) : (19, 1.05),
        };
        if (lu < 1.5 || lv < 1.5)
        {
            var (jr, jg, jb) = which == StoneWalls.DiamondLight ? (104.0, 92.0, 76.0) : which == StoneWalls.DiamondClean ? (84.0, 74.0, 64.0) : (72.0, 66.0, 58.0);
            double g = (Hashing.Unit(seed, px, py, 2) - 0.5) * 12;
            return Rgb(jr + g, jg + g, jb + g);
        }

        // Geschliffene Platten: nur ein Hauch der Zeichnung des Gesteins
        var quarry = Raw(rock);
        int at = (int)(Hashing.Unit(seed, cell, own, 3) * 1024);
        var (r, gr, b) = quarry.At(px + at % 32, py + at / 32, 0.5);
        // Fase: oben links im Licht, unten rechts im Schatten. Die Kanten liegen schräg: lv und lu messen quer dazu
        double light = (Hashing.Unit(seed, cell, own, 4) - 0.5) * 16;
        if (lu < 3) light += 16; else if (lu > 13) light -= 18;
        if (lv < 3) light += 5; else if (lv > 13) light -= 7;
        light += (Hashing.Unit(seed, px, py, 5) - 0.5) * 8 + Fbm(seed + 6, x, y, 8) * 7;
        double k = shade * (1 + light / 135);
        return Rgb(r * k, gr * k, b * k);
    }

    // ---------------- Alte Mauern ----------------

    private static Texel CrackedTexel(int rock, int look, int px, int py)
    {
        var c = Drawn(VariantTile(Masonry.AshlarTile(rock), look), px, py);
        int seed = 25000 + look * 17 + rock * 3;
        double x = px + 0.5, y = py + 0.5;
        double r = c.R, g = c.G, b = c.B;
        double grime = System.Math.Max(0, Fbm(25900, x, y, 16)) * 0.22 + System.Math.Max(0, Fbm(25901 + look, x, y, 4)) * 0.05;
        (r, g, b) = (r * (1 - grime), g * (1 - grime), b * (1 - grime * 1.05));

        if (_moreX > 0) return WideCracks(rock, px, py, r, g, b);
        // Risse (je Bild der obere, der untere oder beide) und abgeplatzte Stücke; alles bleibt vom Rand weg, damit benachbarte Blöcke zusammenpassen
        double Crack(double u, double v) => System.Math.Min(look == 1 ? 99 : CrackAway(seed, 0, u, v), look == 0 ? 99 : CrackAway(seed, 1, u, v));
        if (Crack(x, y) < 0.55) return Rgb(r * 0.45, g * 0.43, b * 0.42);
        if (Crack(x - 0.9, y - 0.9) < 0.55) return Rgb(r * 1.17, g * 1.16, b * 1.15); // die untere Bruchkante fängt das Licht
        for (int i = 0; i < 2; i++)
        {
            double sx = 5 + Hashing.Unit(seed, i, 1, 40) * 22, sy = (i == 0 ? 0 : 16) + (Hashing.Unit(seed, i, 2, 40) < 0.5 ? 2.5 : 13.5);
            double size = 2.2 + Hashing.Unit(seed, i, 3, 40) * 2;
            double d = System.Math.Abs(x - sx) * 0.8 + System.Math.Abs(y - sy) * 1.4 + Value(25950 + i, x, y, 4) * 1.4;
            if (d < size) return Rgb(r * (y < sy ? 0.62 : 0.8), g * (y < sy ? 0.61 : 0.79), b * (y < sy ? 0.6 : 0.78));
            if (d < size + 0.9 && y > sy) return Rgb(r * 1.15, g * 1.14, b * 1.12);
        }
        if (Hashing.Unit(seed, px, py, 41) < 0.025) (r, g, b) = (r * 0.7, g * 0.7, b * 0.7);
        return Rgb(r, g, b);
    }

    /// <summary>Abstand zu einem Riss: ein Zug aus kurzen, abknickenden Stücken, mit einem Seitenast.</summary>
    private static double CrackAway(int seed, int which, double x, double y)
    {
        double px = 6 + Hashing.Unit(seed, which, 0, 50) * 20, py = which == 0 ? 3 + Hashing.Unit(seed, which, 1, 50) * 6 : 15 + Hashing.Unit(seed, which, 1, 50) * 8;
        double turn = System.Math.PI * (0.12 + Hashing.Unit(seed, which, 2, 50) * 0.76), best = 99;
        double bx = px, by = py;
        for (int i = 0; i < 6; i++)
        {
            double a = turn + (Hashing.Unit(seed, which, i, 51) - 0.5) * 1.5;
            double nx = System.Math.Clamp(px + System.Math.Cos(a) * 2.9, 2, 30), ny = System.Math.Clamp(py + System.Math.Sin(a) * 2.9, 2, 30);
            best = System.Math.Min(best, SegmentAway(x, y, px, py, nx, ny));
            (px, py) = (nx, ny);
            if (i == 1) (bx, by) = (px, py);
        }
        double side = turn + (Hashing.Unit(seed, which, 9, 52) < 0.5 ? 1.1 : -1.1);
        double ex = System.Math.Clamp(bx + System.Math.Cos(side) * 5, 2, 30), ey = System.Math.Clamp(by + System.Math.Sin(side) * 5, 2, 30);
        return System.Math.Min(best, SegmentAway(x, y, bx, by, ex, ey) + 0.12);
    }

    private static double SegmentAway(double x, double y, double ax, double ay, double bx, double by)
    {
        double vx = bx - ax, vy = by - ay, len = vx * vx + vy * vy;
        double t = len < 1e-9 ? 0 : System.Math.Clamp(((x - ax) * vx + (y - ay) * vy) / len, 0, 1);
        double dx = x - ax - vx * t, dy = y - ay - vy * t;
        return System.Math.Sqrt(dx * dx + dy * dy);
    }

    private static Texel AgedTexel(int rock, int look, int px, int py)
    {
        var c = Drawn(VariantTile(Masonry.AshlarTile(rock), look), px, py);
        int seed = 26000 + look * 17 + (_moreX > 0 ? rock * 131 : 0);
        double x = px + 0.5, y = py + 0.5;
        var (r, g, b) = Weathered(c.R, c.G, c.B, 0.3, 0.93);

        // Wasserflecken: große, weiche Schatten, die über die Blockgrenze weiterlaufen
        double wet = Fbm(26900, x, y, 16) + Fbm(26901, x, y, 4) * 0.3, dry = _moreX > 0 ? 0.24 : 0.12; // im großen Bild so wenig Flecken, dass es im Mittel so hell ist wie die Kachel
        if (wet > dry)
        {
            double t = System.Math.Min(1, (wet - dry) * 3);
            (r, g, b) = (r * (1 - 0.3 * t), g * (1 - 0.25 * t), b * (1 - 0.3 * t));
        }
        // Läufer unter den Lagerfugen
        int col = px / 2;
        if (Hashing.Unit(seed, col, py / 16, 60) < 0.2 && py % 16 < 3 + (int)(Hashing.Unit(seed, col, py / 16, 61) * 9))
            (r, g, b) = (r * 0.82, g * 0.82, b * 0.8);
        // Flechten in Polstern: blass ockergrün oder dunkles Moos, mit ausgefranstem Rand
        var spot = Cells(seed + 3, x, y, 8);
        double pick = Hashing.Unit(seed, spot.Id, 0, 62) * (_moreX > 0 ? LichenThin(seed, spot.Cx, spot.Cy) : 1);
        double size = 1.6 + Hashing.Unit(seed, spot.Id, 0, 63) * 2.4, edge = spot.D1 + Value(seed + 4, x, y, 2) * 1.3;
        double below = spot.Cy - System.Math.Floor(spot.Cy / TileSize) * TileSize; // im großen Bild wechseln nur die Blockreihen, seitlich geht es weiter
        bool inside = (_moreX > 0 || System.Math.Min(spot.Cx, TileSize - spot.Cx) > 3) && System.Math.Min(below, TileSize - below) > 3; // vom Rand weg
        if (pick < 0.42 && edge < size && inside)
        {
            var moss = pick < (_moreX > 0 ? 0.11 : 0.17) ? (R: 92.0, G: 106.0, B: 62.0) : pick < 0.3 ? (R: 164.0, G: 160.0, B: 118.0) : (R: 130.0, G: 128.0, B: 94.0);
            double mix = edge < size - 1 ? 0.88 : 0.55, grain = (Hashing.Unit(seed, px, py, 64) - 0.5) * 26;
            (r, g, b) = (r + (moss.R + grain - r) * mix, g + (moss.G + grain - g) * mix, b + (moss.B + grain * 0.7 - b) * mix);
        }
        if (Hashing.Unit(seed, px, py, 65) < 0.05) (r, g, b) = (r * 0.66, g * 0.66, b * 0.66); // Löcher und Poren
        return Rgb(r, g, b);
    }

    /// <summary>Verwittert: matter (<paramref name="grey"/> Anteil Grau) und dunkler.</summary>
    private static (double R, double G, double B) Weathered(double r, double g, double b, double grey, double dim)
    {
        double mean = (r + g + b) / 3;
        return ((r + (mean - r) * grey) * dim, (g + (mean - g) * grey) * dim, (b + (mean - b) * grey) * dim);
    }

    private static Texel AgedPolishedTexel(int rock, int look, int px, int py)
    {
        var c = Drawn(VariantTile(Masonry.PolishedTile(rock), look), px, py);
        int seed = 27000 + look * 17 + rock * 3;
        double x = px + 0.5, y = py + 0.5;
        var (r, g, b) = Weathered(c.R, c.G, c.B, 0.28, 0.93);

        // stumpf geworden: matte Flecken, dunkle Schmutzränder
        double wet = Fbm(27900, x, y, 16) + Fbm(27901 + look, x, y, 4) * 0.3;
        if (wet > 0.1) { double t = System.Math.Min(1, (wet - 0.1) * 3); (r, g, b) = (r * (1 - 0.24 * t), g * (1 - 0.22 * t), b * (1 - 0.27 * t)); }
        else if (wet < -0.2) (r, g, b) = (r * 1.07, g * 1.07, b * 1.07);
        // Schrammen: wenige feine, helle Striche mit Schatten darunter
        for (int i = 0; i < 3; i++)
        {
            double sx = 5 + Hashing.Unit(seed, i, 0, 70) * 20, sy = 5 + Hashing.Unit(seed, i, 1, 70) * 20, turn = Hashing.Unit(seed, i, 2, 70) * System.Math.PI;
            double len = 3 + Hashing.Unit(seed, i, 3, 70) * 7, ex = System.Math.Clamp(sx + System.Math.Cos(turn) * len, 2, 30), ey = System.Math.Clamp(sy + System.Math.Sin(turn) * len, 2, 30);
            if (SegmentAway(x, y, sx, sy, ex, ey) < 0.42) return Rgb(r * 1.14, g * 1.14, b * 1.13);
            if (SegmentAway(x - 0.8, y - 0.8, sx, sy, ex, ey) < 0.42) (r, g, b) = (r * 0.84, g * 0.84, b * 0.84);
        }
        if (look != 0 && CrackAway(seed, look - 1, x, y) < 0.45) return Rgb(r * 0.58, g * 0.57, b * 0.56); // zwei der drei Bilder haben einen Sprung
        // ausgebrochene Ecken
        double ex2 = System.Math.Min(x, TileSize - x), ey2 = System.Math.Min(y, TileSize - y);
        int corner = (px < 16 ? 0 : 1) + (py < 16 ? 0 : 2);
        if (Hashing.Unit(seed, corner, 0, 71) < 0.5 && ex2 + ey2 + Value(27950, x, y, 4) * 2 < 3.5 + Hashing.Unit(seed, corner, 1, 71) * 3)
            (r, g, b) = (r * 0.7, g * 0.69, b * 0.68);
        if (Hashing.Unit(seed, px, py, 73) < 0.015) (r, g, b) = (r * 0.72, g * 0.72, b * 0.72);
        return Rgb(r, g, b);
    }
}
