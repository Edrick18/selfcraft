using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Hallen, unterirdische Seen, Schächte und Kriechgänge. Die Tiefe ist in Zellen geteilt (<see cref="HallCell"/> weit,
/// <see cref="HallLayer"/> hoch); jede hat höchstens eine Halle samt ihren Verbindungen, alles aus Startzahl und Lage.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Raster der Hallen: Kantenlänge und Höhe einer Zelle, unterste Höhe.</summary>
    public const int HallCell = 96, HallLayer = 40, HallBottom = 8;

    /// <summary>Anteil der Zellen mit Halle, und davon mit See (nur unter dem Meeresspiegel).</summary>
    public const double HallShare = 0.75, LakeShare = 0.42;

    /// <summary>Halbe Weite einer Halle höchstens, so weit reichen ihre Verbindungen (Blöcke, waagrecht ab der Mitte).</summary>
    private const int HallReach = 20, LinkReach = 58;

    /// <summary>
    /// So viele Blöcke Gestein bleiben um einen unterirdischen See stehen (gemessen am Umriss der Halle): auch Gänge werden dort nicht
    /// ausgehöhlt, sonst stünde das Wasser neben Luft. Mehr als der Umriss von Block zu Block springt (Rauheit samt Krümmung).
    /// </summary>
    private const double LakeShell = 4.6;

    /// <summary>Rauheit der Hallenwände (Blöcke).</summary>
    private const double HallRough = 2.4;

    /// <summary>Stehen gebliebene Felspfeiler: ab diesem Rauschwert, und wie schnell sie zur Mitte dicker werden.</summary>
    private const double PillarFrom = 0.4, PillarGrow = 48;

    /// <summary>Eine Ausbuchtung der Halle: liegendes Ellipsoid, nach oben höher als nach unten.</summary>
    private readonly record struct HallLobe(double X, double Y, double Z, double Rx, double Up, double Down, double Rz)
    {
        /// <summary>Ungefährer Abstand zur Wand in Blöcken, innen negativ.</summary>
        public double Shape(double x, double y, double z)
        {
            double dx = (x - X) / Rx, dz = (z - Z) / Rz, dy = (y - Y) / (y > Y ? Up : Down);
            return (Sqrt(dx * dx + dy * dy + dz * dz) - 1) * Min(Min(Rx, Rz), Up);
        }
    }

    /// <summary>Eine Halle. <see cref="Water"/> ist der Spiegel ihres Sees (−1 = trocken); im ersten Ausläufer liegt das Seebecken.</summary>
    private sealed record Hall(double X, double Z, double Floor, HallLobe[] Lobes, int Water, double Basin, HallMound Mound, bool Shimmers, CaveBox Box)
    {
        public double Shape(double x, double y, double z)
        {
            double best = double.MaxValue;
            foreach (var l in Lobes) best = Min(best, l.Shape(x, y, z));
            return best;
        }

        /// <summary>So hoch reicht die Halle in dieser Säule, oder −∞ neben ihr.</summary>
        public double Ceiling(double x, double z)
        {
            double top = double.NegativeInfinity;
            foreach (var l in Lobes)
            {
                double dx = (x - l.X) / l.Rx, dz = (z - l.Z) / l.Rz, d = 1 - dx * dx - dz * dz;
                if (d > 0) top = Max(top, l.Y + l.Up * Sqrt(d));
            }
            return top;
        }

        /// <summary>Schutt unter den Öffnungen hoch in der Decke, gerechnet beim ersten Aushöhlen (<see cref="RubbleIn"/>).</summary>
        public HallRubble[]? Rubble { get; set; }
    }

    /// <summary>Schuttkegel unter einer eingestürzten Stelle der Decke.</summary>
    private readonly record struct HallMound(double X, double Z, double R, double High);

    /// <summary>
    /// Ein Schacht von oben nach unten, leicht gewunden. Alle <see cref="ShaftLedge"/> Blöcke ragt abwechselnd ein Felsabsatz hinein:
    /// wer hineingerät, fällt nie tief, und wer aufpasst, springt von Absatz zu Absatz.
    /// </summary>
    private readonly record struct CaveShaft(double X0, double Z0, int Top, double X1, double Z1, int Bottom, double R, double Turn)
    {
        /// <summary>Quader um den Schacht, nach unten samt den Absätzen im Gang unter ihm.</summary>
        public CaveBox Box => new((int)Floor(Min(X0, X1) - R - 3), Bottom - 2 * ShaftLedge, (int)Floor(Min(Z0, Z1) - R - 3), (int)Ceiling(Max(X0, X1) + R + 3), Top, (int)Ceiling(Max(Z0, Z1) + R + 3));

        public (double X, double Z) Middle(int y)
        {
            double t = (Top - y) / (double)Max(1, Top - Bottom), a = y * 0.3 + Turn;
            return (X0 + (X1 - X0) * t + Cos(a) * 0.4, Z0 + (Z1 - Z0) * t + Sin(a) * 0.4);
        }

        /// <summary>
        /// Was der Schacht an dieser Stelle ist: 0 nichts (außerhalb), 1 Luft, 2 Felsabsatz (reicht ein Stück in die Wand), 3 am unteren
        /// Ende und noch zwei Absätze darunter ein Absatz, falls der Gang dort steil weiter hinabführt.
        /// </summary>
        public int At(int x, int y, int z, double wobble)
        {
            var (cx, cz) = Middle(y);
            double dx = x + 0.5 - cx, dz = z + 0.5 - cz, r = R * (1 + 0.2 * wobble), d2 = dx * dx + dz * dz;
            if (d2 >= (r + 1.6) * (r + 1.6)) return 0;
            int down = Top - y, inside = d2 < r * r && y >= Bottom ? 1 : 0;
            if (down % ShaftLedge != ShaftLedge - 1) return inside;
            // Jeder Absatz liegt dem vorigen gegenüber und reicht über die Mitte hinaus, quer zur Neigung des Schachts: so fällt man nie an
            // zweien vorbei
            double a = Atan2(Z1 - Z0, X1 - X0) + PI / 2 + down / ShaftLedge * PI;
            return dx * Cos(a) + dz * Sin(a) < -0.7 ? inside : y - Bottom < ShaftLedge - 1 ? 3 : 2;
        }
    }

    /// <summary>Abstand der Felsabsätze in Schächten: ein Sturz bis zum nächsten kostet kaum Leben (<c>Vitals.SafeFallDistance</c> ist 3,5).</summary>
    public const int ShaftLedge = 4;

    /// <summary>Die Verbindungen einer Zelle: Wege und Schächte.</summary>
    private sealed record CaveLinks(CaveRoute[] Routes, CaveShaft[] Shafts);

    private readonly RecentCells<(int, int, int), Hall?> _halls = new();
    private readonly RecentCells<(int, int, int), CaveLinks> _links = new();

    /// <summary>
    /// Zwischenspeicher für Zellen, der alte vergisst (wie der Höhenspeicher): ist der jüngere Teil voll, wird er zum älteren. Was fehlt,
    /// wird neu gerechnet und ist wieder dasselbe.
    /// </summary>
    private sealed class RecentCells<TKey, TCell>(int most = 1024) where TKey : notnull
    {
        private System.Collections.Concurrent.ConcurrentDictionary<TKey, TCell> _young = new(), _old = new();
        private int _kept; // selbst gezählt: Count hielte dafür jedes Mal das ganze Verzeichnis an

        public bool TryGet(TKey key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out TCell cell)
        {
            if (_young.TryGetValue(key, out cell)) return true;
            if (!_old.TryGetValue(key, out cell)) return false;
            Keep(key, cell);
            return true;
        }

        public TCell Keep(TKey key, TCell cell)
        {
            if (Volatile.Read(ref _kept) >= most) (_old, _young, _kept) = (_young, new(), 0);
            if (_young.TryAdd(key, cell)) Interlocked.Increment(ref _kept);
            return cell;
        }
    }

    private Hall? HallAt(int cx, int layer, int cz) =>
        _halls.TryGet((cx, layer, cz), out var hall) ? hall : _halls.Keep((cx, layer, cz), MakeHall((cx, layer, cz)));

    private CaveLinks LinksAt(int cx, int layer, int cz) =>
        _links.TryGet((cx, layer, cz), out var links) ? links : _links.Keep((cx, layer, cz), MakeLinks((cx, layer, cz)));

    /// <summary>Alle Hallen, deren Quader diesen berührt.</summary>
    private List<Hall> HallsIn(int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var found = new List<Hall>();
        int l0 = Max(0, FloorDiv(y0 - HallBottom, HallLayer) - 1), l1 = FloorDiv(y1 - HallBottom, HallLayer) + 1; // Hallen ragen in die Schicht darüber und rutschen unter Tälern in die darunter
        for (int l = l0; l <= l1; l++)
        for (int cz = FloorDiv(z0 - HallReach, HallCell); cz <= FloorDiv(z1 + HallReach, HallCell); cz++)
        for (int cx = FloorDiv(x0 - HallReach, HallCell); cx <= FloorDiv(x1 + HallReach, HallCell); cx++)
            if (HallAt(cx, l, cz) is { } h && h.Box.Touches(x0, y0, z0, x1, y1, z1)) found.Add(h);
        return found;
    }

    private Hall? MakeHall((int Cx, int Layer, int Cz) c)
    {
        var (cx, layer, cz) = c;
        double U(int k) => Hashing.Unit(Seed + 2101 + layer * 7919L, cx, k, cz);
        if (U(0) >= HallShare) return null;
        double x = cx * HallCell + 20 + U(1) * (HallCell - 40), z = cz * HallCell + 20 + U(2) * (HallCell - 40);
        double floor = HallBottom + layer * HallLayer + 6 + U(3) * 24;
        if (!Deep(x, floor, z, 18)) return null; // billigste Prüfung zuerst: hier ist schon Himmel oder Meer

        double size = Pow(U(4), 1.2); // etwas mehr Kammern als große Hallen
        double wide = 6.5 + 7.5 * size, high = 6 + 12 * size * (0.55 + 0.45 * U(5));
        bool lake = floor + 4 < Sea && U(6) < LakeShare;
        double basin = lake ? 3.5 + 2.5 * U(7) : 0, down = 3 + basin;
        if (floor - down < 7) floor = 7 + down;
        var lobes = new HallLobe[3 + (int)(U(8) * 3)];
        double reach = 0;
        for (int i = 0; i < lobes.Length; i++)
        {
            double a = (i + U(20 + i) * 0.8) * 2.4 + U(9) * Tau, off = i == 0 ? 0 : wide * (0.6 + 0.5 * U(30 + i));
            double r = i == 0 ? wide : wide * (0.5 + 0.35 * U(40 + i));
            double rx = r * (0.85 + 0.3 * U(50 + i)), rz = r * (0.85 + 0.3 * U(60 + i));
            double most = Max(rx, rz), room = HallReach - 1 - most;
            off = Min(off, room);
            reach = Max(reach, off + most);
            lobes[i] = new HallLobe(x + Cos(a) * off, floor + 1.5, z + Sin(a) * off, rx, i == 0 ? high : high * (0.45 + 0.6 * U(70 + i)), down, rz);
        }
        // Unter Tälern und Wasser rückt die Halle tiefer, bis ringsum genug Fels über ihr liegt; geht das nicht, gibt es hier keine
        double top = lobes.Max(l => l.Up) + 4;
        for (int tries = 0; ; tries++)
        {
            bool sound = true;
            for (double pz = z - reach; sound && pz <= z + reach; pz += 5)
            for (double px = x - reach; sound && px <= x + reach; px += 5) sound = Deep(px, floor + top, pz, 7);
            if (sound) break;
            if (tries == 4 || floor - down - 5 < 7) return null;
            floor -= 5;
        }
        for (int i = 0; i < lobes.Length; i++) lobes[i] = lobes[i] with { Y = floor + 1.5 };

        int m = 6; // so weit reichen Rauheit, Verbiegung und Seewand über den Umriss
        var box = new CaveBox((int)(x - reach) - m, (int)(floor - down) - m, (int)(z - reach) - m, (int)(x + reach) + m, (int)(floor + top) + 2, (int)(z + reach) + m);
        foreach (var plan in _structures.PlansIn(box.X0 - StructureGap, box.Z0 - StructureGap, box.X1 + StructureGap, box.Z1 + StructureGap))
            if (box.Y1 + StructureGap >= plan.MinY) return null;

        double ma = U(10) * Tau, mr = 5 + 3 * U(11);
        var mound = !lake && U(12) < 0.6 ? new HallMound(x + Cos(ma) * wide * 0.5, z + Sin(ma) * wide * 0.5, mr, 2.5 + 3 * U(13) * Min(1, high / 10)) : default;
        return new Hall(x, z, floor, lobes, lake ? (int)floor : -1, basin, mound, U(14) < (lake ? LakeShimmer : HallShimmer), box);
    }

    /// <summary>Anteil der Hallen, in denen Glühwürmchen und Leuchtpilze wachsen, ohne und mit See.</summary>
    public const double HallShimmer = 0.25, LakeShimmer = 0.6;

    /// <summary>
    /// Boden einer Halle in dieser Säule: Absätze von zwei Blöcken, Buckel, vielleicht ein Schuttkegel oder ein Seebecken. Blöcke darunter
    /// bleiben Fels.
    /// </summary>
    private double HallFloor(Hall h, double x, double z)
    {
        double rough = h.Water >= 0 ? 0.6 : 1;
        double v = 1.7 * _cave2.Noise(x / 13, h.Floor * 0.37, z / 13), step = Floor(v);
        double y = h.Floor + (step + SmoothStep(0.3, 0.7, v - step)) * 2 * rough + 0.9 * _cave1.Noise(x / 5, h.Floor * 0.37, z / 5);
        if (h.Mound.High > 0)
        {
            double d = Sqrt((x - h.Mound.X) * (x - h.Mound.X) + (z - h.Mound.Z) * (z - h.Mound.Z)) / h.Mound.R;
            if (d < 1) y += h.Mound.High * (1 - d);
        }
        if (h.Basin > 0)
        {
            var l = h.Lobes[0];
            double dx = (x - l.X) / l.Rx, dz = (z - l.Z) / l.Rz, d = dx * dx + dz * dz;
            if (d < 0.9) y -= h.Basin * (1 - d / 0.9);
        }
        return Max(7, y);
    }

    /// <summary>Verbiegt den Umriss einer Halle in dieser Säule, damit keine glatten Bögen bleiben.</summary>
    private (double X, double Z) HallWarp(Hall h, double x, double z) =>
        (x + 3 * _cave1.Noise(x / 12, h.Floor * 0.21 + 5, z / 12), z + 3 * _cave2.Noise(x / 12, h.Floor * 0.21 + 9, z / 12));

    /// <summary>Liegt die Stelle in einer Halle oder näher als <paramref name="gap"/> an ihr, bei einem See an dessen dickerer Felswand?</summary>
    private bool NearHall(in CaveSpot p, double gap) => NearHall(p, gap, lakesOnly: false);

    /// <summary>Liegt die Stelle unter dem Spiegel eines unterirdischen Sees und näher als <paramref name="gap"/> an seiner Felswand?</summary>
    private bool NearLake(in CaveSpot p, double gap) => NearHall(p, gap, lakesOnly: true);

    private bool NearHall(in CaveSpot p, double gap, bool lakesOnly)
    {
        int x = (int)Floor(p.X), y = (int)Floor(p.Y), z = (int)Floor(p.Z), g = (int)Ceiling(gap);
        foreach (var h in HallsIn(x - g, y - g, z - g, x + g, y + g, z + g))
        {
            bool lake = y - 1 <= h.Water;
            if (lakesOnly && !lake) continue;
            var (wx, wz) = HallWarp(h, p.X, p.Z);
            if (h.Shape(wx, p.Y, wz) < (lake ? LakeShell : 0) + gap) return true;
        }
        return false;
    }

    // ---------------- Verbindungen ----------------

    /// <summary>Anteil der trockenen Hallen und der Zellen ohne Halle, in denen ein Schacht gesucht wird; Anteil der Kriechgänge.</summary>
    public const double ShaftShare = 0.75, CrawlShare = 0.6;

    /// <summary>
    /// Verbindet eine Halle mit dem Netz der Gänge (zwei Wege, der zweite manchmal ein enger Kriechgang) und mit einem Schacht nach unten.
    /// Zellen ohne Halle bekommen öfter einen Schacht oder einen Kriechgang zwischen zwei Gängen.
    /// </summary>
    private CaveLinks MakeLinks((int Cx, int Layer, int Cz) c)
    {
        var (cx, layer, cz) = c;
        var routes = new List<CaveRoute>();
        var shafts = new List<CaveShaft>();
        double U(int k) => Hashing.Unit(Seed + 2301 + layer * 7919L, cx, k, cz);
        long salt = (long)(U(0) * (1L << 30));
        if (HallAt(cx, layer, cz) is { } hall) LinkHall(hall, U, salt, routes, shafts);
        else
        {
            var from = new CaveSpot(cx * HallCell + U(1) * HallCell, HallBottom + (layer + U(2)) * HallLayer, cz * HallCell + U(3) * HallCell);
            if (Deep(from.X, from.Y, from.Z, 14) && NearestTunnel(from, 30) is { } a && a.Y > 10 && Deep(a.X, a.Y, a.Z, 12))
            {
                if (U(4) < ShaftShare) AddShaft(a, U(5), shafts);
                if (U(6) < CrawlShare) AddCrawl(a, U, salt, routes);
            }
        }
        return new CaveLinks([.. routes], [.. shafts]);
    }

    private void LinkHall(Hall hall, Func<int, double> u, long salt, List<CaveRoute> routes, List<CaveShaft> shafts)
    {
        int joined = 0;
        double level = Max(hall.Water + 1, Round(hall.Floor + 1.5));
        for (int i = 0; i < 18 && joined < 2; i++)
        {
            double a = (i * 0.382 + u(1)) * Tau, dist = HallReach * (0.6 + u(100 + i) * 0.9);
            var from = new CaveSpot(hall.X + Cos(a) * dist, hall.Floor + (u(120 + i) - 0.35) * 18, hall.Z + Sin(a) * dist);
            if (from.Y < 10 || NearestTunnel(from, 24) is not { } q || q.Y < 10 || !Deep(q.X, q.Y, q.Z, 10)) continue;
            var (wx, wz) = HallWarp(hall, q.X, q.Z);
            if (hall.Shape(wx, q.Y, wz) < -1.5 && q.Y > hall.Water + 1)
            {
                // der Gang läuft schon durch die Halle
                if (TunnelLength(q, 80) >= 80) joined++;
                continue;
            }
            if (NearLake(q, 3) || TunnelLength(q, 90) < 90) continue;
            // waagrecht aus der Halle hinaus, bis hinter die Felswand eines Sees, dann erst hinauf oder hinunter
            double dx = q.X - hall.X, dz = q.Z - hall.Z, h = Sqrt(dx * dx + dz * dz), e = 2;
            if (h > LinkReach - 6) continue;
            dx /= h; dz /= h;
            while (e < h)
            {
                var (ex, ez) = HallWarp(hall, hall.X + dx * e, hall.Z + dz * e);
                if (hall.Shape(ex, level, ez) > LakeShell + 1.5) break;
                e++;
            }
            if (e + 3 > h) continue;
            var edge = new CaveSpot(hall.X + dx * e, level, hall.Z + dz * e);
            if (Winding(edge, dx, dz, q with { Y = Round(q.Y) - 1 }, 0.7, salt + i) is not { } way) continue;
            bool crawl = joined > 0 && u(3) < CrawlShare;
            if (!IsSound(way, crawl ? 1.5 : 3, 5, false)) continue;
            way.Insert(0, new CaveSpot(hall.X + dx * Max(1, e - 12), level, hall.Z + dz * Max(1, e - 12)));
            var bits = crawl ? Bits(way, CrawlR0, CrawlR1, CrawlH0, CrawlH1) : Bits(way, 1.4, 2.7, 3, 4.8);
            if (!IsWalkable(bits)) continue;
            routes.Add(MakeRoute(bits));
            joined++;
        }
        // Schacht vom Rand einer trockenen Halle in die Tiefe
        if (hall.Water >= 0 || u(4) >= ShaftShare) return;
        for (int i = 0; i < 8; i++)
        {
            double a = (i * 0.382 + u(5)) * Tau, e = 2;
            while (e < HallReach && hall.Shape(hall.X + Cos(a) * e, hall.Floor + 2, hall.Z + Sin(a) * e) < -2) e++;
            var top = new CaveSpot(hall.X + Cos(a) * e, hall.Floor + 3, hall.Z + Sin(a) * e);
            if (!TunnelAbove(top) && AddShaft(top, u(150 + i), shafts, hall)) return;
        }
    }

    /// <summary>Kriechgänge: halbe Breite und Höhe (zwei Blöcke hoch, an Stufen drei).</summary>
    public const double CrawlR0 = 0.95, CrawlR1 = 1.3, CrawlH0 = 1.9, CrawlH1 = 2.4;

    /// <summary>Ein Schacht von hier zu einem Gang, der 12 bis 34 Blöcke tiefer liegt.</summary>
    private bool AddShaft(CaveSpot start, double u, List<CaveShaft> shafts, Hall? from = null)
    {
        if (start.Y < 26) return false;
        var below = start with { Y = Max(12, start.Y - 16 - u * 14) };
        if (NearestTunnel(below, 13) is not { } to || to.Y < 9 || to.Y > start.Y - 12) return false;
        double dx = to.X - start.X, dz = to.Z - start.Z;
        if (dx * dx + dz * dz > 100 || TunnelLength(to, 90) < 90) return false;
        for (double t = 0; t <= 1; t += 0.2)
        {
            var p = new CaveSpot(start.X + dx * t, start.Y + (to.Y - start.Y) * t, start.Z + dz * t);
            // nicht durch eine andere Halle: in ihr hingen keine Absätze, und vom Rand oben fiele man bis auf ihren Boden
            if (NearLake(p, 5) || CrossesHall(p, from)) return false;
        }
        shafts.Add(new CaveShaft(start.X, start.Z, (int)start.Y, to.X, to.Z, (int)Round(to.Y) - 1, 2.7 + 0.8 * u, u * 40));
        return true;
    }

    /// <summary>Ein Kriechgang von einem Gang zu einem zweiten in der Nähe.</summary>
    private void AddCrawl(CaveSpot start, Func<int, double> u, long salt, List<CaveRoute> routes)
    {
        for (int i = 0; i < 6; i++)
        {
            double a = (i * 0.382 + u(200)) * Tau, dist = 18 + u(210 + i) * 12;
            if (NearestTunnel(new CaveSpot(start.X + Cos(a) * dist, start.Y + (u(220 + i) - 0.5) * 14, start.Z + Sin(a) * dist), 16) is not { } to) continue;
            if (to.Y < 10 || Distance(start, to) < 14 || !Deep(to.X, to.Y, to.Z, 12) || TunnelLength(to, 60) < 60) continue;
            if (Winding(start with { Y = Round(start.Y) - 1 }, 0, 0, to with { Y = Round(to.Y) - 1 }, 0.7, salt + i) is not { } way || !IsSound(way, 1.5, 3, false)) continue;
            var bits = Bits(way, CrawlR0, CrawlR1, CrawlH0, CrawlH1);
            if (!IsWalkable(bits)) continue;
            routes.Add(MakeRoute(bits));
            return;
        }
    }
}
