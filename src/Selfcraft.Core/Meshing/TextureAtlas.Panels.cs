using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Große Bilder für Wände und Böden (<see cref="WallPanels"/>): dieselbe Zeichnung wie die einzelne Kachel, nur über mehrere Kacheln hinweg. Dazu weiß jede
/// Zeichnung, wie groß ihre Fläche gerade ist (<see cref="SpanX"/>, <see cref="SpanY"/>); Rauschen und Muster schließen erst dort wieder an. Hier stehen auch die
/// Zeichnungen, die es vorher nicht gab: gebeilte Balken, Verblendziegel und frei gesetzte Trockenmauern.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>So viele Kacheln kommen zur einen hinzu, nach rechts und nach unten; null für gewöhnliche Kacheln.</summary>
    [System.ThreadStatic] private static int _moreX, _moreY;

    /// <summary>Größe der Fläche, die gerade gezeichnet wird, in Bildpunkten.</summary>
    private static int SpanX => TileSize * (1 + _moreX);
    private static int SpanY => TileSize * (1 + _moreY);

    /// <summary>Dasselbe für die Zeichnungen der Inhaltspakete, die ihr eigenes Rauschen haben.</summary>
    internal static int DrawnWide => SpanX;
    internal static int DrawnHigh => SpanY;

    private static readonly ConcurrentDictionary<(int Tile, int Kind), (int R, int G, int B)> Means = new();

    /// <summary>
    /// Mittlere Farbe einer anderen Kachel, nach der sich eine Zeichnung richtet: einmal gerechnet statt für jeden Bildpunkt neu, und immer an der einzelnen Kachel, auch
    /// wenn gerade ein großes Bild entsteht. <paramref name="kind"/> unterscheidet die Rechenwege.
    /// </summary>
    internal static (int R, int G, int B) MeanOnce(int tile, int kind, Func<int, (int R, int G, int B)> mean) =>
        Means.TryGetValue((tile, kind), out var known) ? known : Means.GetOrAdd((tile, kind), _ => Alone(() => mean(tile)));

    /// <summary>Etwas rechnen, als ob kein großes Bild in Arbeit wäre.</summary>
    private static T Alone<T>(Func<T> what)
    {
        var (x, y) = (_moreX, _moreY);
        (_moreX, _moreY) = (0, 0);
        try { return what(); }
        finally { (_moreX, _moreY) = (x, y); }
    }

    /// <summary>Rinden mit Rippen, die in der Länge mehrere Blöcke weit zeichnen; die Birke hat waagerechte Bahnen und wird gespiegelt.</summary>
    internal static IEnumerable<int> RibbedBarks => Trunks.Select(t => t.Side).Where(t => t != BlockRegistry.TileBirchSide);

    /// <summary>
    /// Kacheln, die der Flächenbau von Block zu Block dreht (2, 5) oder spiegelt (1), weil sonst überall derselbe Fleck oder Riss säße, und für die ein großes Bild zu viel
    /// wäre: Hirnholz von Balken und geschälten Stämmen, Gestein und Erz des Erzpakets, frischer Beton, Asphalt und einzelne Böden.
    /// </summary>
    private static readonly System.Lazy<Dictionary<int, int>> AlsoTurned = new(() =>
    {
        var turns = new Dictionary<int, int>();
        void Side(ushort id, int turn) => turns[BlockRegistry.Get(id).TileSide] = turn;
        for (int w = 0; w < TimberworkPack.Woods.Length; w++) for (int bare = 0; bare < 2; bare++) turns[BuildBlocks.EndTile(w, bare)] = 2;
        for (int p = 0; p < LaidLogs.WoodCount; p++) turns[LaidLogs.PeeledEnd(p)] = 2;
        for (int hue = 0; hue < GardenIds.Hues; hue++) Side((ushort)(GardenIds.Fresh + hue), 2);
        foreach (var (tile, turn) in OreTiles.Turns()) turns[tile] = turn;
        foreach (ushort id in (ushort[])[ChemistryBlocks.BoraxOre, ChemistryBlocks.AlumOre]) Side(id, 5);
        foreach (ushort id in (ushort[])[GardenIds.Asphalt, ExploreIds.BrittleFloor, ModeBlocks.Mat, MonsterLoot.BoundSand, BlockIds.PlantingSoil]) Side(id, 2);
        foreach (ushort id in (ushort[])[ModeBlocks.Sinter]) Side(id, 1);
        return turns;
    });

    private static Texel PanelTexel(int part, int x, int y)
    {
        var p = WallPanels.Owner(part);
        int at = part - p.First;
        (_moreX, _moreY) = (p.Wide - 1, p.High - 1);
        try { return Drawn(p.Tile, x + at % p.Wide * TileSize, y + at / p.Wide * TileSize); }
        finally { (_moreX, _moreY) = (0, 0); }
    }

    // ---------------- Bretter ----------------

    /// <summary>
    /// Wo ein Brett anfängt und aufhört. Auf der einzelnen Kachel ist es einen Block lang (<see cref="BoardJoint"/>), im großen Bild liegen zwei verschieden lange
    /// hintereinander. <paramref name="At"/>: Abstand vom linken Ende, <paramref name="Piece"/>: das wievielte.
    /// </summary>
    private static (int At, int Length, int Piece) Butts(int seed, int row, double first, int along)
    {
        int at = Wrap(along - (int)(first * TileSize) - (_moreX > 0 ? row * 37 : 0), SpanX);
        if (_moreX == 0) return (at, TileSize, 0);
        int cut = (int)(SpanX * (0.34 + 0.32 * Hashing.Unit(seed, row, 1, 88)));
        return at < cut ? (at, cut, 0) : (at - cut, SpanX - cut, 1);
    }

    /// <summary>Ton eines Bretts, etwa −1 bis 1: reihum hell und dunkel statt ganz zufällig, damit Nachbarn sich unterscheiden und jede Kachel im Mittel gleich hell ist.</summary>
    private static double BoardTone(int seed, int row, int piece) => ((row * 3 + 1 + piece * 5) % 8 - 3.5) / 4.5 + (Hashing.Unit(seed, row, piece, 89) - 0.5) * 0.45;

    // ---------------- Balken ----------------

    /// <summary>
    /// Zwei gebeilte Balken nebeneinander, senkrecht gemasert: lange Fasern, ein Trockenriss, flache Hiebe des Breitbeils, gebrochene Kanten und dazwischen eine tiefe Fuge.
    /// </summary>
    internal static (int R, int G, int B) HewnSide(int wood, (int R, int G, int B) c, int px, int py)
    {
        var f = WoodFigures[wood];
        int beam = px / 16, ix = px % 16, own = 30100 + wood * 97 + beam * 1013;
        (_moreX, _moreY) = (_moreY, _moreX); // die Faser läuft hier nach unten
        try
        {
            double along = py + 0.5, across = px + 0.5;
            double kx = Hashing.Unit(own, 1, 0, 1) * SpanX, ky = beam * 16 + 5 + Hashing.Unit(own, 2, 0, 1) * 6, dx = along - kx, dy = across - ky;
            dx -= SpanX * System.Math.Round(dx / SpanX);
            double knot = f.Knots > 0 ? System.Math.Sqrt(dx * dx * 0.45 + dy * dy * 1.6) : 99, bend = f.Knots > 0 ? dy / (1 + knot * knot * 0.3) * 1.5 : 0;
            var (light, vein) = FigureAt(f, own, py, px, bend);
            light += (Streak(own + 2, along, across + bend, 16, 1) * 11 + Streak(own + 3, along, across + bend, 4, 1) * 7 + (Hashing.Unit(own, py / 2, px, 5) - 0.5) * 11) * (0.5 + f.Fibre * 0.6);
            light += Streak(own + 4, along, across, 8, 8) * 9 + (Hashing.Unit(30100, beam, wood, 6) - 0.5) * 12;
            // ein langer Trockenriss, leicht geschlängelt, mit heller Unterkante
            double split = beam * 16 + 4 + Hashing.Unit(own, 3, 0, 1) * 8 + Value(own + 7, along, 0.5, 16) * 1.6, run = Value(own + 8, along, 3.5, 16) + 0.25;
            if (run > 0 && System.Math.Abs(across - split) < 0.55) light -= 42;
            else if (run > 0 && across - split is > 0.5 and < 1.5) light += 9;
            if (knot < 1.5) (light, vein) = (light - 30, 1); else if (knot < 2.6) (light, vein) = (light - 12, System.Math.Max(vein, 0.6));
            bool nick = Value(own + 9, along, 0.5, 4) > 0.5;
            if (ix == 15 || ix == 14 && nick) light = -78 + (Hashing.Unit(own, py, ix, 7) - 0.5) * 14;
            else if (ix == 14) light -= 20;
            else if (ix == 0) light += nick ? 2 : 13;
            else if (ix == 1) light += 5;
            var v = Veined(c, f.Vein, vein * 0.8);
            double k = System.Math.Max(0.2, 1.05 + light / 125);
            return ((int)System.Math.Min(255, v.R * k), (int)System.Math.Min(255, v.G * k), (int)System.Math.Min(255, v.B * k));
        }
        finally { (_moreX, _moreY) = (_moreY, _moreX); }
    }

    // ---------------- Verblendziegel ----------------

    /// <summary>
    /// Sauber gesetzte Verblendziegel in allen Verbänden: schmale, tief liegende Fugen, jeder Ziegel mit eigenem Brand, oben und links eine helle, unten und rechts eine
    /// dunkle Kante, hier und da eine abgeplatzte Ecke. <paramref name="shift"/>: so weit ist die Schicht verschoben.
    /// </summary>
    private static Texel Veneer(int colour, int seed, int wide, int high, int shift, int x, int y)
    {
        bool small = wide * high < 64;
        int row = y / high, shifted = Wrap(x + shift, SpanX), col = shifted / wide, bx = shifted % wide, by = y % high;
        double grit = Hashing.Unit(seed, x, y, 1) - 0.5;
        bool chip = !small && by is 0 or 6 && bx == 1 && Hashing.Unit(seed, col, row * 2 + (by > 0 ? 1 : 0), 7) < 0.16;
        if (bx == 0 || by == high - 1 || chip)
        {
            double m = (by == high - 1 ? 0.5 : chip ? 0.66 : 0.58) + grit * 0.1 + Fbm(9855, x + 0.5, y + 0.5, 8) * 0.07;
            return colour == 3 ? Rgb(126 * m, 118 * m, 108 * m) : Rgb(160 * m, 148 * m, 130 * m);
        }
        var c = CourseColours[colour];
        double edge = small ? 0.6 : 1;
        // fast gleichmäßig verteilte Töne, damit jede Kachel gleich hell ist; einzelne Ziegel lagen näher am Feuer
        double tone = ((col * 5 + row * 3) % 8 - 3.5) / 4 + (Hashing.Unit(seed, col, row, 2) - 0.5) * 0.9;
        // helle Steine streuen weniger: Auf ihnen stünden dieselben dunklen Ziegel sonst sichtbar alle zwei Blöcke wieder da
        double even = System.Math.Clamp(1.5 - (c.R + c.G + c.B) / 570.0, 0.5, 1);
        double light = tone * 17 * even + grit * 14 + Fbm(seed + 1, x + 0.5, y + 0.5, 8) * 13 * even + (small ? 22 : 13);
        if (Hashing.Unit(seed, col, row, 6) < 0.1) light -= 20 * even;
        if (by == 0) light += 20 * edge;
        else if (by == high - 2) light -= 20 * edge;
        if (bx == 1) light += 9 * edge;
        else if (bx == wide - 1) light -= 14 * edge;
        if (Hashing.Unit(seed, x, y, 3) < 0.03) light -= 24;
        double k = 1 + light / 130, warm = (Hashing.Unit(seed, col, row, 5) - 0.5) * 0.05; // jeder Stein einen Hauch anders gebrannt
        double r = c.R * k * (1 + warm), g = c.G * k, b = c.B * k * (1 - warm);
        if (colour == BrickCourses.Clinker && Value(9856, x + 0.5, y + 0.5, 4) > 0.55) (r, g, b) = (r * 0.82, g * 0.96, b * 1.24); // Sinterhaut
        return Rgb(r, g, b);
    }

    // ---------------- Quader ----------------

    private const int AshlarLays = 5;

    /// <summary>
    /// Die Stoßfugen der Quadermauer im großen Bild: je Lage sechs oder sieben Steine, kurze Binder neben langen Läufern, dabei möglichst weit weg von den Fugen der Lage darüber.
    /// Die Gesteine teilen sich <see cref="AshlarLays"/> Anordnungen.
    /// </summary>
    private static readonly System.Lazy<(int Start, int End, int Stone)[][][]> AshlarWide = new(() => [.. Enumerable.Range(0, AshlarLays).Select(SetAshlar)]);

    private static (int Start, int End, int Stone) WideAshlar(int rock, int course, int px)
    {
        foreach (var s in AshlarWide.Value[rock % AshlarLays][course])
            if (px >= s.Start && px < s.End || px + TileSize * 4 < s.End) return s;
        throw new System.InvalidOperationException($"Lücke in Lage {course} bei {px}");
    }

    /// <summary>Ton eines Quaders, −0,5 bis 0,5: reihum statt ganz zufällig, damit jede Kachel gleich hell ist und gleiche Steine nicht nebeneinander liegen.</summary>
    private static double WideTone(int seed, int stone, int course) => ((stone * 3 + course * 2) % 7 - 3) / 6.0 * 0.62 + (Hashing.Unit(seed, stone, 0, 2) - 0.5) * 0.38;

    private static (int Start, int End, int Stone)[][] SetAshlar(int lay)
    {
        const int wide = TileSize * 4;
        var courses = new (int Start, int End, int Stone)[4][];
        for (int c = 0; c < 4; c++)
        {
            double U(int a, int b) => Hashing.Unit(30600 + lay, c, a, b);
            int n = 6 + (int)(U(0, 1) * 2);
            double[] shares = [.. Enumerable.Range(0, n).Select(i => 0.55 + U(i, 2))];
            double sum = shares.Sum(), at = 0;
            int[] joints = [.. shares.Select(s => { int j = (int)System.Math.Round(at / sum * wide); at += s; return j; })];
            int Apart(int shift) => c == 0 ? 0 : joints.Min(j => courses[c - 1].Min(s => { int d = Wrap(j + shift - s.Start, wide); return System.Math.Min(d, wide - d); }));
            int best = Enumerable.Range(0, wide).MaxBy(s => System.Math.Min(Apart(s), 7) * wide + (int)(U(s, 3) * wide));
            courses[c] = [.. Enumerable.Range(0, n).Select(i => { int s = Wrap(joints[i] + best, wide); return (s, s + Wrap(joints[(i + 1) % n] - joints[i], wide), c * 7 + i); })];
        }
        return courses;
    }

    // ---------------- Risse und Flechten ----------------

    /// <summary>Ein Riss: Stücke mit ihrer halben Breite. Ein abgeplatztes Stück: Mitte und Größe.</summary>
    private sealed record Damage((double Ax, double Ay, double Bx, double By, double Half)[] Cracks, (double X, double Y, double Size)[] Chips);

    private static readonly ConcurrentDictionary<int, Damage> Damages = new();

    /// <summary>
    /// Schäden einer Blockreihe im großen Bild: lange Risse, kurze Sprünge und heile Stellen wechseln. Nach oben und unten bleibt alles vom Rand weg, weil dort irgendeine andere
    /// Reihe anschließt; seitlich gehen die Risse über die Blöcke hinweg.
    /// </summary>
    private static Damage DamageOf(int rock, int row) => Damages.GetOrAdd(rock * 2 + row, static key =>
    {
        int seed = 25400 + key * 19;
        double U(int a, int b) => Hashing.Unit(seed, a, b, 53);
        var cracks = new List<(double, double, double, double, double)>();
        for (int i = 0; i < 5; i++)
        {
            double x = (i + 0.15 + U(i, 0) * 0.7) * TileSize * 4 / 5, y = 3 + U(i, 1) * 10 + (i & 1) * 13, turn = (U(i, 2) - 0.5) * 2.4 + (U(i, 3) < 0.5 ? 0 : System.Math.PI);
            int steps = (i * 3 + key % 2) % 5 switch { 0 => 11, 1 => 4, 2 => 7, 3 => 3, _ => 6 }, fork = 1 + (int)(U(i, 4) * 2);
            for (int k = 0; k < steps; k++)
            {
                double a = turn + (U(i, 10 + k) - 0.5) * 1.7, nx = x + System.Math.Cos(a) * 2.9, ny = y + System.Math.Sin(a) * 2.9;
                if (ny is < 2 or > 30) (turn, ny) = (-turn, System.Math.Clamp(ny, 2, 30)); // prallt von der Lagerfuge ab
                double half = 0.62 - 0.22 * k / steps;
                cracks.Add((x, y, nx, ny, half));
                if (k == fork && steps > 4)
                {
                    double side = a + (U(i, 30) < 0.5 ? 1.1 : -1.1);
                    cracks.Add((nx, ny, nx + System.Math.Cos(side) * 5, System.Math.Clamp(ny + System.Math.Sin(side) * 5, 2, 30), 0.43));
                }
                (x, y) = (nx, ny);
            }
        }
        var chips = Enumerable.Range(0, 7).Select(i => ((i + U(i, 40)) * TileSize * 4 / 7, (U(i, 41) < 0.5 ? 0 : 16) + (U(i, 42) < 0.5 ? 2.5 : 13.5), 2 + U(i, 43) * 2.3));
        return new([.. cracks], [.. chips]);
    });

    private static Texel WideCracks(int rock, int px, int py, double r, double g, double b)
    {
        int row = py / TileSize;
        var damage = DamageOf(rock, row);
        double x = px + 0.5, y = py - row * TileSize + 0.5;
        double Around(double d) => d - SpanX * System.Math.Round(d / SpanX);
        bool Crack(double u, double v)
        {
            foreach (var c in damage.Cracks)
            {
                double near = Around(u - c.Ax);
                if (System.Math.Abs(near) < 8 && System.Math.Abs(v - c.Ay) < 8 && SegmentAway(near, v, 0, c.Ay, c.Bx - c.Ax, c.By) < c.Half) return true;
            }
            return false;
        }
        if (Crack(x, y)) return Rgb(r * 0.45, g * 0.43, b * 0.42);
        if (Crack(x - 0.9, y - 0.9)) return Rgb(r * 1.17, g * 1.16, b * 1.15); // die untere Bruchkante fängt das Licht
        for (int i = 0; i < damage.Chips.Length; i++)
        {
            var (sx, sy, size) = damage.Chips[i];
            double d = System.Math.Abs(Around(x - sx)) * 0.8 + System.Math.Abs(y - sy) * 1.4 + Value(25950, x, py + 0.5, 4) * 1.4;
            if (d < size) return Rgb(r * (y < sy ? 0.62 : 0.8), g * (y < sy ? 0.61 : 0.79), b * (y < sy ? 0.6 : 0.78));
            if (d < size + 0.9 && y > sy) return Rgb(r * 1.15, g * 1.14, b * 1.12);
        }
        return Hashing.Unit(25000 + rock * 3, px, py, 41) < 0.025 ? Rgb(r * 0.7, g * 0.7, b * 0.7) : Rgb(r, g, b);
    }

    /// <summary>Flechten sitzen im großen Bild in Gruppen: Wo dieser Wert hoch ist, wächst keine, wo er klein ist, stehen sie dicht.</summary>
    private static double LichenThin(int seed, double x, double y) => System.Math.Clamp(1.08 + Value(seed + 8, x, y, 16) * 0.75, 0.5, 2);

    // ---------------- Schädel ----------------

    /// <summary>Schädel im großen Bild des Schädelbruchsteins (4 × 3 Blöcke): in jedem Block liegt die Mitte von höchstens zweien, auf versetzten Plätzen, damit sich keine zwei überdecken.</summary>
    private static readonly (double X, double Y, double Size, double Turn)[] WideSkulls =
    [
        .. (from i in Enumerable.Range(0, 35)
           orderby Hashing.Unit(28821, i, 0, 5)
           let row = i / 7
           select (X: (i % 7 + 0.25 + (row & 1) * 0.5) * TileSize * 4 / 7 + (Hashing.Unit(28820, i, 0, 1) - 0.5) * 5, Y: (row + 0.5) * TileSize * 3 / 5 + (Hashing.Unit(28820, i, 0, 2) - 0.5) * 5,
               0.88 + Hashing.Unit(28820, i, 0, 3) * 0.22, (Hashing.Unit(28820, i, 0, 4) - 0.5) * 0.9))
           .GroupBy(s => ((int)s.X / TileSize, (int)s.Y / TileSize)).SelectMany(g => g.Take(2)),
    ];

    // ---------------- Bruchstein und Trockenmauer ----------------

    /// <summary>
    /// Wie <see cref="Cells"/>, aber mit verschieden großen und breiten Zellen: Bruchsteine aller Größen. <paramref name="cell"/>: mittlere Höhe.
    /// </summary>
    private static (double Gap, int Id, double Dx, double Dy, double Size) Rubble(int seed, double x, double y, int cell)
    {
        int p = TileSize / cell * (1 + _moreX), q = TileSize / cell * (1 + _moreY);
        int ix = (int)System.Math.Floor(x / cell), iy = (int)System.Math.Floor(y / cell), id = 0;
        double d1 = 1e9, d2 = 1e9, ax = 0, ay = 0, size = 0;
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -2; dx <= 2; dx++)
        {
            int cx = ix + dx, cy = iy + dy, wx = Wrap(cx, p), wy = Wrap(cy, q);
            double sx = x - (cx + (wy & 1) * 0.5 + 0.1 + Hashing.Unit(seed, wx, wy, 11) * 0.5) * cell, sy = y - (cy + 0.2 + Hashing.Unit(seed, wx, wy, 12) * 0.6) * cell;
            double grow = 0.7 + Hashing.Unit(seed, wx, wy, 13) * 0.75, d = System.Math.Sqrt(sx * sx * 0.72 + sy * sy * 1.3) / grow;
            if (d < d1) (d2, d1, id, ax, ay, size) = (d1, d, wy * p + wx, sx, sy, grow);
            else if (d < d2) d2 = d;
        }
        return ((d2 - d1) * 0.95, id, ax, ay, size);
    }

    /// <summary>Tiefe Fuge zwischen Steinen: so dunkel wie Schatten auf erdigem Mörtel, nie schwarz.</summary>
    private static (double R, double G, double B) DeepJoint(Quarried q)
    {
        var (r, g, b) = (q.R * 0.45 + 52, q.G * 0.45 + 42, q.B * 0.45 + 30);
        double aim = System.Math.Max(32, (q.R + q.G + q.B) / 3 * 0.5), k = aim * 3 / (r + g + b);
        return (r * k, g * k, b * k);
    }

    /// <summary>Frei gesetzte Lagen für die großen Bilder, je eine für jede Art zu brechen; die vier auf der einzelnen Kachel bleiben, wie sie sind.</summary>
    private static readonly System.Lazy<Dictionary<Laying, Laying>> WideLayings = new(() => new()
    {
        [FlatStones] = SetStones(FlatStones, 1, 4, 5, 8, 17, 0),
        [BeddedStones] = SetStones(BeddedStones, 2, 6, 9, 7, 16, 0.1),
        [BlockStones] = SetStones(BlockStones, 3, 8, 12, 8, 16, 0.3),
        [RoundStones] = SetStones(RoundStones, 4, 7, 9, 7, 13, 0.22),
    });

    /// <summary>Feldsteine für das große Bild der Trockenmauer: flache und dicke Lagen wechseln.</summary>
    private static readonly System.Lazy<Laying> WideField = new(() => SetStones(new Laying(0, 0, 0), 9, 5, 9, 6, 14, 0.25));

    /// <summary>Lagen zwischen <paramref name="low"/> und <paramref name="high"/> Bildpunkten hoch, darin Steine verschiedener Breite; manche sind zwei kleine übereinander.</summary>
    private static Laying SetStones(Laying like, int seed, int low, int high, int narrow, int wide, double split)
    {
        const int w = TileSize * 4, h = TileSize * 2;
        var stones = new List<(int, int, int, int)>();
        for (int y = 0, lay = 0; y < h; lay++)
        {
            int high1 = low + (int)(Hashing.Unit(30300 + seed, lay, 0, 1) * (high - low + 1));
            if (h - y - high1 < low) high1 = h - y; // der Rest gehört noch dazu
            int from = (int)(Hashing.Unit(30300 + seed, lay, 0, 2) * wide), to = from + w;
            for (int x = from, n = 0; x < to; n++)
            {
                int wide1 = narrow + (int)(Hashing.Unit(30300 + seed, lay, n, 3) * (wide - narrow + 1));
                if (to - x - wide1 < narrow) wide1 = to - x;
                int cut = high1 >= 7 && Hashing.Unit(30300 + seed, lay, n, 4) < split ? high1 / 2 : 0;
                if (cut > 0) stones.Add((x, y, wide1, cut));
                stones.Add((x, y + cut, wide1, high1 - cut));
                x += wide1;
            }
            y += high1;
        }
        return new Laying(like.Round, like.Gap, like.Wobble, w, h, [.. stones]);
    }
}
