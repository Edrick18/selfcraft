using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Ein Höhleneingang: Stelle und Höhe der Füße davor, die Richtung hinein (Länge 1), ob es ein Einsturztrichter ist, und wo sein Weg auf
/// das Netz der Gänge trifft. Für Tests und Vorschau; die Welt baut die Erzeugung selbst.
/// </summary>
public readonly record struct CaveEntrance(int X, int Y, int Z, double InX, double InZ, bool Sinkhole, BlockPos Joins);

/// <summary>
/// Höhleneingänge: an Hängen und Felswänden läuft man waagrecht hinein, im flachen Land bricht seltener ein Trichter ein, auf dessen einer
/// Seite man hinabgehen kann. Je Zelle von <see cref="EntranceCell"/> Blöcken höchstens einer, und nur dort, wo ein Weg ins Netz der
/// Gänge führt. Nie an Wasser, nie an Bauwerken, nie nah am Mittelpunkt der Welt (Startpunkt).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge einer Zelle; Anteil der Zellen, die an Hängen und im Flachen einen Eingang suchen.</summary>
    public const int EntranceCell = 128;
    public const double HillEntrances = 0.9, FlatEntrances = 0.4;

    /// <summary>Anteil der Zellen mit Hang, in denen trotzdem ein Trichter liegt; ab diesem Anstieg auf acht Blöcken zählt es als Hang.</summary>
    public const double SinkholeInHills = 0.15;
    public const int HillRise = 3;

    /// <summary>So weit vom Mittelpunkt der Welt (Startpunkt) und von Wasser bleibt jeder Eingang weg.</summary>
    public const int EntranceSpawnGap = 48, EntranceWaterGap = 4;

    /// <summary>So weit reichen Eingang samt Weg höchstens von der Öffnung, und so weit die Öffnung selbst.</summary>
    private const int EntranceReach = 88, MouthReach = 22;

    /// <summary>So lang muss der Gang mindestens tragen, in den ein Eingang führt.</summary>
    private const double NetworkLength = 120;

    /// <summary>
    /// Ein Einsturztrichter: unten eine Sohle, zur einen Seite eine Rampe hinauf (<see cref="RampX"/>, <see cref="RampZ"/>), gegenüber
    /// eine steile Felswand, in der der Gang beginnt.
    /// </summary>
    private sealed record Funnel(double X, double Z, double Base, double Deep, double Sole, double RampX, double RampZ)
    {
        public const double RampSlope = 0.72, WallSlope = 2.4;
    }

    /// <summary>Alles, was die Erzeugung über einen Eingang wissen muss. <see cref="Mouth"/>: Säulen, in denen die Oberfläche fehlen kann.</summary>
    private sealed record EntrancePlan(CaveEntrance Spot, CaveRoute Way, Funnel? Funnel, CaveBox Mouth, CaveBox Box);

    private readonly RecentCells<(int, int), EntrancePlan?> _entrances = new();

    private EntrancePlan? EntranceAt(int cx, int cz) =>
        _entrances.TryGet((cx, cz), out var entrance) ? entrance : _entrances.Keep((cx, cz), MakeEntrance((cx, cz)));

    /// <summary>Höhleneingänge, deren Öffnung höchstens <paramref name="range"/> Blöcke (in x und z) von hier liegt.</summary>
    public IReadOnlyList<CaveEntrance> EntrancesNear(int x, int z, int range)
    {
        var found = new List<CaveEntrance>();
        for (int cz = FloorDiv(z - range, EntranceCell); cz <= FloorDiv(z + range, EntranceCell); cz++)
        for (int cx = FloorDiv(x - range, EntranceCell); cx <= FloorDiv(x + range, EntranceCell); cx++)
            if (EntranceAt(cx, cz) is { } e && Abs(e.Spot.X - x) <= range && Abs(e.Spot.Z - z) <= range) found.Add(e.Spot);
        return found;
    }

    /// <summary>Fehlt an dieser Säule der oberste Bodenblock, weil dort ein Höhleneingang liegt? Dort wächst nichts, und niemand startet dort.</summary>
    public bool IsCaveMouth(int x, int z) =>
        !Distant && EntranceAt(FloorDiv(x, EntranceCell), FloorDiv(z, EntranceCell)) is { } e && e.Mouth.Holds(x, z) && OpensAt(e, x, z, GroundAt(x, z).Height);

    private bool OpensAt(EntrancePlan e, int x, int z, int h)
    {
        if (e.Funnel is { } f && FunnelFloor(f, x, z, h) <= h) return true;
        double wobble = CaveWobble(x, z);
        foreach (var b in e.Way.Bits)
            if (b.Open && b.Cut(x, z, wobble, 0, out int low, out int high) && low <= h && high > h - ThinRoof) return true;
        return false;
    }

    /// <summary>Bliebe über einem offenen Gangstück weniger Boden als so viele Blöcke stehen, bricht er ganz auf (kein Grasblock, der als Brücke in der Luft hängt).</summary>
    private const int ThinRoof = 2;

    /// <summary>Unebenheit der Wände von Wegen und Schächten in dieser Säule.</summary>
    private double CaveWobble(int x, int z) => Clamp(_cave1.Noise(x / 6.0 + 17.7, 4.4, z / 6.0) * 1.5, -1, 1);

    /// <summary>Unterster freier Block eines Trichters in dieser Säule; über dem Boden, wenn er hier nicht mehr hinreicht.</summary>
    private int FunnelFloor(Funnel f, int x, int z, int h)
    {
        double dx = x + 0.5 - f.X, dz = z + 0.5 - f.Z, d = Sqrt(dx * dx + dz * dz);
        double facing = d < 0.01 ? 1 : (dx * f.RampX + dz * f.RampZ) / d, ramp = SmoothStep(-0.35, 0.75, facing); // 1 zur Rampe hin, −1 zur Felswand
        // die Rampe bleibt glatter als die Wände, sonst wären ihre Stufen zu hoch zum Gehen
        double wall = _cave2.Noise(x / 7.0, 2.7, z / 7.0) * (1.7 - 0.7 * ramp) + _cave1.Noise(x / 3.0, 2.7, z / 3.0) * 0.6 * (1 - ramp);
        double slope = Funnel.WallSlope + (Funnel.RampSlope - Funnel.WallSlope) * ramp;
        double deep = f.Deep - Max(0, d + wall - f.Sole) * slope;
        if (deep < 0.6) return h + 1;
        double ground = h + (f.Base - h) * SmoothStep(0, f.Deep, deep); // zur Sohle hin eben, am Rand wie das Gelände ringsum
        return (int)Round(ground + 1 - deep);
    }

    private EntrancePlan? MakeEntrance((int Cx, int Cz) c)
    {
        var (cx, cz) = c;
        double U(int k) => Hashing.Unit(Seed + 2401, cx, k, cz);
        if (U(0) >= HillEntrances) return null;
        int x0 = cx * EntranceCell, z0 = cz * EntranceCell;

        // Höhen im Raster von acht Blöcken: wo steigt das Land am stärksten?
        const int step = 8, side = EntranceCell / step + 1;
        var heights = new Ground[side * side];
        for (int j = 0; j < side; j++)
        for (int i = 0; i < side; i++) heights[j * side + i] = GroundAt(x0 + i * step, z0 + j * step);
        var slopes = new List<(double Score, int X, int Z, double Dx, double Dz)>();
        for (int j = 3; j < side - 3; j++)
        for (int i = 3; i < side - 3; i++)
        {
            var g = heights[j * side + i];
            if (g.Flooded || g.Height < Sea + 4) continue;
            int best = 0, bx = 0, bz = 0;
            bool wet = false;
            for (int dj = -1; dj <= 1; dj++)
            for (int di = -1; di <= 1; di++)
            {
                if (di == 0 && dj == 0) continue;
                var n = heights[(j + dj) * side + i + di];
                wet |= n.Flooded;
                int rise = di != 0 && dj != 0 ? (n.Height - g.Height) * 5 / 7 : n.Height - g.Height;
                if (rise > best) (best, bx, bz) = (rise, di, dj);
            }
            if (wet || best < HillRise) continue;
            double n2 = Sqrt(bx * bx + bz * bz);
            slopes.Add((Min(best, 14) + 4 * Hashing.Unit(Seed + 2402, x0 + i, 0, z0 + j), x0 + i * step, z0 + j * step, bx / n2, bz / n2));
        }
        slopes.Sort((a, b) => b.Score != a.Score ? b.Score.CompareTo(a.Score) : (a.X, a.Z).CompareTo((b.X, b.Z)));

        bool hilly = slopes.Count >= 3;
        if (!hilly && U(0) >= FlatEntrances) return null;
        bool sinkFirst = !hilly || U(1) < SinkholeInHills;
        if (sinkFirst && Sinkhole(x0, z0, U) is { } sink) return sink;
        for (int i = 0, tried = 0; i < slopes.Count && tried < 5; i += 1 + i / 2, tried++)
        {
            var s = slopes[i];
            if (Hillside(s.X, s.Z, s.Dx, s.Dz, (int)(U(2) * 1e6) + tried * 131) is { } hill) return hill;
        }
        return null;
    }

    private int HeightAt(double x, double z) => GroundAt((int)Floor(x), (int)Floor(z)).Height;

    /// <summary>Ein Eingang am Hang: ein Portal im Anstieg, dann ein Weg ins Netz.</summary>
    private EntrancePlan? Hillside(int nearX, int nearZ, double dx, double dz, int salt)
    {
        double U(int k) => Hashing.Unit(Seed + 2403, nearX, salt + k, nearZ);
        // die steilste Stelle auf der Geraden den Hang hinauf
        double x = nearX + 0.5, z = nearZ + 0.5, bestRise = -99, bestAt = 0;
        for (int s = -5; s <= 9; s++)
        {
            double rise = HeightAt(x + dx * (s + 5), z + dz * (s + 5)) - HeightAt(x + dx * s, z + dz * s) + (HeightAt(x + dx * (s + 2), z + dz * (s + 2)) - HeightAt(x + dx * s, z + dz * s)) * 0.5;
            if (rise > bestRise) (bestRise, bestAt) = (rise, s);
        }
        x += dx * bestAt;
        z += dz * bestAt;
        int h0 = HeightAt(x, z);
        for (int i = 1; i <= 4; i++) // davor muss man heranlaufen können
            if (Abs(HeightAt(x - dx * i, z - dz * i) - HeightAt(x - dx * (i - 1), z - dz * (i - 1))) > 1) return null;

        // so sanft hinab wie möglich, bis genug Fels über dem Gang liegt
        double high = 3.6 + U(1) * 1.6, wide = 2.5 + U(2) * 1.7, fall = 0;
        int inside = 0;
        foreach (double slope in (ReadOnlySpan<double>)[0, 0.15, 0.3, 0.45, 0.58])
        {
            for (int s = 1; s <= 13 && inside == 0; s++)
            {
                bool roofed = true;
                for (int k = 0; k < 5 && roofed; k++)
                    roofed = HeightAt(x + dx * (s + k), z + dz * (s + k)) - (h0 + 1 - slope * (s + k) + high) >= 4;
                if (roofed) inside = s;
            }
            fall = slope;
            if (inside > 0) break;
        }
        if (inside == 0) return null;

        var bits = new List<RouteBit>();
        double sway = (U(3) - 0.5) * 2.4;
        int end = inside + 2, parts = 1 + end / 3;
        CaveSpot At(double s) => new(x + dx * s - dz * sway * Max(0, s) / end, h0 + 1 - fall * Max(0, s), z + dz * s + dx * sway * Max(0, s) / end);
        double R(double s) => wide + (2.1 - wide) * Clamp(s / end, 0, 1);
        double H(double s) => high + (3.4 - high) * Clamp(s / end, 0, 1);
        bits.Add(new RouteBit(At(-1.5), At(0), R(0) + 0.4, R(0), high, high, true));
        for (int i = 0; i < parts; i++)
        {
            double a = end * i / (double)parts, b = end * (i + 1) / (double)parts;
            bits.Add(new RouteBit(At(a), At(b), R(a), R(b), H(a), H(b), true));
        }
        int mx = (int)Floor(x), mz = (int)Floor(z);
        var mouth = MouthBox(bits);
        if (!IsFreeSite(mouth, mx, mz)) return null;
        var tail = At(end);
        if (WayIn(tail, dx, dz, 0.5, salt) is not { } way) return null;
        bits.AddRange(way);
        if (!IsWalkable(bits)) return null;
        var route = MakeRoute(bits);
        return new EntrancePlan(new CaveEntrance(mx, h0 + 1, mz, dx, dz, false, EndOf(bits)), route, null, mouth, route.Box);
    }

    private static BlockPos EndOf(List<RouteBit> way) => new((int)Floor(way[^1].To.X), (int)Round(way[^1].To.Y), (int)Floor(way[^1].To.Z));

    /// <summary>Säulen, in denen die offenen Stücke die Oberfläche erreichen können.</summary>
    private static CaveBox MouthBox(List<RouteBit> bits)
    {
        var b = MakeRoute(bits).Box;
        return b with { X0 = b.X0 - 1, Z0 = b.Z0 - 1, X1 = b.X1 + 1, Z1 = b.Z1 + 1 };
    }

    /// <summary>Ein Einsturztrichter in fast ebenem Land.</summary>
    private EntrancePlan? Sinkhole(int x0, int z0, Func<int, double> u)
    {
        for (int i = 0; i < 6; i++)
        {
            double x = x0 + MouthReach + 4 + u(10 + i) * (EntranceCell - 2 * MouthReach - 8), z = z0 + MouthReach + 4 + u(20 + i) * (EntranceCell - 2 * MouthReach - 8);
            int h = HeightAt(x, z);
            if (h < Sea + 4) continue;
            double deep = 9.5 + 3 * u(30 + i), sole = 2.4 + u(40 + i); // die Rampe läuft innerhalb von MouthReach aus
            int low = h, high = h;
            for (int j = -2; j <= 2; j++)
            for (int k = -2; k <= 2; k++)
            {
                int g = HeightAt(x + k * 7, z + j * 7);
                low = Min(low, g);
                high = Max(high, g);
            }
            if (high - low > 4) continue;
            int mx = (int)Floor(x), mz = (int)Floor(z), r = MouthReach;
            var mouth = new CaveBox(mx - r, 0, mz - r, mx + r, WorldConstants.WorldHeight, mz + r);
            if (!IsFreeSite(mouth, mx, mz)) continue;
            for (int t = 0; t < 4; t++)
            {
                double a = (u(50 + i) + t * 0.25) * Tau, rx = Cos(a), rz = Sin(a);
                var sill = new CaveSpot(x, h + 1 - deep, z);
                if (WayIn(sill, -rx, -rz, 0.55, i * 17 + t * 3 + (int)(u(3) * 1e6)) is not { } way) continue;
                var route = MakeRoute(way);
                var funnel = new Funnel(x, z, h, deep, sole, rx, rz);
                var b = route.Box;
                var box = new CaveBox(Min(b.X0, mouth.X0), Min(b.Y0, h - (int)deep - 2), Min(b.Z0, mouth.Z0), Max(b.X1, mouth.X1), Max(b.Y1, high + 3), Max(b.Z1, mouth.Z1));
                return new EntrancePlan(new CaveEntrance(mx, h + 1, mz, -rx, -rz, true, EndOf(way)), route, funnel, mouth, box);
            }
        }
        return null;
    }

    /// <summary>Liegt die Öffnung ganz in ihrer Zelle, trocken und mit Abstand zu Wasser, Bauwerken und Startpunkt?</summary>
    private bool IsFreeSite(in CaveBox mouth, int mx, int mz)
    {
        const int gap = EntranceWaterGap;
        int cx = FloorDiv(mx, EntranceCell) * EntranceCell, cz = FloorDiv(mz, EntranceCell) * EntranceCell;
        if (mouth.X0 < cx || mouth.Z0 < cz || mouth.X1 >= cx + EntranceCell || mouth.Z1 >= cz + EntranceCell) return false;
        if (Abs(mx - WorldConstants.WorldCenter) < EntranceSpawnGap && Abs(mz - WorldConstants.WorldCenter) < EntranceSpawnGap) return false;
        if (_structures.PlansIn(mouth.X0 - StructureGap, mouth.Z0 - StructureGap, mouth.X1 + StructureGap, mouth.Z1 + StructureGap).Count > 0) return false;
        for (int z = mouth.Z0 - gap; z <= mouth.Z1 + gap; z++)
        for (int x = mouth.X0 - gap; x <= mouth.X1 + gap; x++)
            if (GroundAt(x, z).Flooded) return false;
        return true;
    }

    /// <summary>
    /// Der Weg von einem Eingang ins Netz der Gänge: probiert Gänge vor und unter dem Eingang, bis einer weit genug trägt und ein
    /// begehbarer Weg dorthin führt.
    /// </summary>
    private List<RouteBit>? WayIn(CaveSpot start, double dx, double dz, double steep, int salt)
    {
        for (int i = 0; i < 16; i++)
        {
            double U(int k) => Hashing.Unit(Seed + 2404, (int)start.X, salt * 97 + i * 8 + k, (int)start.Z);
            double turn = (i % 2 == 0 ? 1 : -1) * (0.15 + 0.12 * i) * (0.6 + 0.8 * U(0)), c = Cos(turn), s = Sin(turn);
            double down = 9 + U(1) * 16, dist = Max(22, down / steep * (0.7 + 0.4 * U(2)));
            var guess = new CaveSpot(start.X + (dx * c - dz * s) * dist, start.Y - down, start.Z + (dx * s + dz * c) * dist);
            if (guess.Y < 14 || NearestTunnel(guess, 22) is not { } q) continue;
            if (q.Y < 12 || q.Y > start.Y - 4 || !Deep(q.X, q.Y, q.Z, 9)) continue;
            double hx = q.X - start.X, hz = q.Z - start.Z;
            if (hx * hx + hz * hz > (EntranceReach - 30) * (EntranceReach - 30) || hx * dx + hz * dz < 8) continue;
            if (TunnelLength(q, NetworkLength) < NetworkLength) continue;
            var to = q with { Y = Round(q.Y) - 1 };
            if (Winding(start, dx, dz, to, steep, salt + i) is not { } path || !IsSound(path, 3, 5, true)) continue;
            var bits = Bits(path, 1.5, 2.8, 3.2, 4.8);
            if (IsWalkable(bits)) return bits;
        }
        return null;
    }
}
