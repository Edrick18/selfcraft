using System.Numerics;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Arten von Fels über dem Boden: eine vorspringende Felswand, ein freistehender Bogen, ein ausgehöhlter Felsen mit Dach.</summary>
public enum OverhangKind : byte { Ledge, Arch, Roof }

/// <summary>
/// Ein Felskörper über dem Höhenfeld: je Säule ein Bit je Höhe ab <paramref name="Y0"/>, wo über dem Boden Fels steht. <paramref name="Level"/> ist die Höhe, von der
/// seine Schichten zählen, <paramref name="Turf"/> das Gras oder der Firn oben auf ihm (0: nackter Fels).
/// </summary>
public sealed record Overhang(OverhangKind Kind, int X, int Z, int Level, ushort Turf, int X0, int Y0, int Z0, int Side, ulong[] Rock)
{
    /// <summary>Fels dieser Säule als Bits ab <see cref="Y0"/>, 0 außerhalb.</summary>
    public ulong At(int x, int z) => (uint)(x - X0) < Side && (uint)(z - Z0) < Side ? Rock[(z - Z0) * Side + x - X0] : 0;

    public bool Solid(int x, int y, int z) => (uint)(y - Y0) < 64 && (At(x, z) >> y - Y0 & 1) != 0;
}

/// <summary>
/// Überhänge (Vorbild: die überhängenden Klippen, Bögen und Felsdächer aus Vintage Story): Fels, der über die Kante der Höhe hinausragt, sodass man darunter stehen
/// kann. Das Höhenfeld selbst kennt nur einen Boden je Säule, deshalb kommt der Körper als Ganzes dazu, wie ein Findling, nur größer. Er bleibt in seinem Feld und hängt
/// immer am Boden oder an der Wand. Bauwerken, Lagern, Höhleneingängen, Bächen und Seen weicht er aus; Bäume weichen ihm.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge der Felder, von denen jedes höchstens einen Körper trägt, und wie weit er von der Mitte reicht.</summary>
    public const int OverhangCell = 192, OverhangReach = 24;

    /// <summary>
    /// Anteil der Felder, die nach einer Felswand suchen, und wie hoch sie mindestens sein muss; Anteil der übrigen mit einem Bogen oder einem Felsdach auf offenem Land.
    /// </summary>
    public const double LedgeShare = 0.5, ArchShare = 0.04, RoofShare = 0.034;
    public const int LedgeWall = 10;

    /// <summary>So viel Luft bleibt mindestens unter einem Vorsprung, damit man darunter stehen kann.</summary>
    public const int OverhangRoom = 3;

    private readonly RecentCells<(int, int), Overhang?> _overhangs = new();

    /// <summary>Der Felskörper dieses Felds, null ohne.</summary>
    public Overhang? OverhangIn(int cx, int cz) => _overhangs.TryGet((cx, cz), out var known) ? known : _overhangs.Keep((cx, cz), FindOverhang(cx, cz));

    /// <summary>Alle Felskörper, deren Grundriss das Rechteck berühren kann.</summary>
    public IEnumerable<Overhang> OverhangsIn(int x0, int z0, int x1, int z1)
    {
        for (int cz = FloorDiv(z0, OverhangCell); cz <= FloorDiv(z1, OverhangCell); cz++)
        for (int cx = FloorDiv(x0, OverhangCell); cx <= FloorDiv(x1, OverhangCell); cx++)
            if (OverhangIn(cx, cz) is { } body && body.X0 <= x1 && body.Z0 <= z1 && body.X0 + body.Side > x0 && body.Z0 + body.Side > z0) yield return body;
    }

    /// <summary>Steht höchstens <paramref name="range"/> Säulen von hier (waagrecht oder senkrecht gemessen) Fels über dem Boden?</summary>
    public bool OverhangNear(int x, int z, int range)
    {
        foreach (var body in OverhangsIn(x - range, z - range, x + range, z + range))
            for (int dz = -range; dz <= range; dz++)
            for (int dx = -range; dx <= range; dx++)
                if (body.At(x + dx, z + dz) != 0) return true;
        return false;
    }

    // ---------------- Wo ----------------

    private Overhang? FindOverhang(int cx, int cz)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9801, cx, k, cz);
        const int room = OverhangCell - 2 * OverhangReach;
        (int X, int Z) Spot(int k) => (cx * OverhangCell + OverhangReach + (int)(Roll(k) * room), cz * OverhangCell + OverhangReach + (int)(Roll(k + 1) * room));
        double what = Roll(0);
        if (what < LedgeShare)
        {
            for (int k = 0; k < 9; k++)
            {
                var (x, z) = Spot(10 + 2 * k);
                if (WallNear(x, z, cx, cz) is { } wall && Clear(wall.X, wall.Z) && Ledge(wall.X, wall.Z, wall.Nx, wall.Nz, n => Roll(100 + n)) is { } ledge) return ledge;
            }
            return null;
        }
        bool arch = what < LedgeShare + ArchShare;
        if (!arch && what >= LedgeShare + ArchShare + RoofShare) return null;
        for (int k = 0; k < 6; k++)
        {
            var (x, z) = Spot(10 + 2 * k);
            if (OpenPlace(x, z, arch ? 14 : 11, arch ? 5 : 3) is not { } level || !Clear(x, z)) continue;
            if ((arch ? Arch(x, z, level, n => Roll(100 + n)) : RockRoof(x, z, level, n => Roll(100 + n))) is { } body) return body;
        }
        return null;
    }

    /// <summary>Kein Bauwerk, kein Lager, kein Höhleneingang und kein Süßwasser im Weg.</summary>
    private bool Clear(int x, int z) => InWorld(x - OverhangReach, z - OverhangReach) && InWorld(x + OverhangReach, z + OverhangReach)
        && RiverAt(x, z).Edge >= OverhangReach && LakesNear(x, z, OverhangReach).Count == 0 && !SinkholeNear(x, z, OverhangReach)
        && _structures.PlansNear(x, z, OverhangReach + 2).Count == 0 && TradeCampNear(x, z, OverhangReach + 2) is null
        && EntrancesNear(x, z, OverhangReach + MouthReach).Count == 0 && !NearHotSpring(x, z);

    /// <summary>Höhe des Bodens, wenn das Land hier trocken und eben genug ist.</summary>
    private int? OpenPlace(int x, int z, int reach, int slope)
    {
        int low = int.MaxValue, high = 0, middle = GroundWithoutLakes(x, z).Height;
        if (middle < Sea + 4 || IsSwamp(x, z, middle)) return null;
        for (int j = -1; j <= 1; j++)
        for (int i = -1; i <= 1; i++)
        {
            var g = GroundWithoutLakes(x + i * reach, z + j * reach);
            if (g.Flooded) return null;
            (low, high) = (System.Math.Min(low, g.Height), System.Math.Max(high, g.Height));
            if (high - low > slope) return null;
        }
        return middle;
    }

    /// <summary>
    /// Sucht um eine Stelle eine Felskante: die obere Säule und wohin die Wand abfällt. Gemessen wird erst grob in acht Richtungen, dann Block für Block.
    /// </summary>
    private (int X, int Z, double Nx, double Nz)? WallNear(int x, int z, int cx, int cz)
    {
        const int far = 14;
        int here = GroundWithoutLakes(x, z).Height, most = LedgeWall - 2, dir = -1;
        for (int k = 0; k < 8; k++)
        {
            double a = k * System.Math.PI / 4;
            int drop = System.Math.Abs(here - GroundWithoutLakes(x + (int)(System.Math.Cos(a) * far), z + (int)(System.Math.Sin(a) * far)).Height);
            if (drop > most) (most, dir) = (drop, k);
        }
        if (dir < 0) return null;
        double ux = System.Math.Cos(dir * System.Math.PI / 4), uz = System.Math.Sin(dir * System.Math.PI / 4);
        // Block für Block: Wo fällt der Boden auf drei Säulen am meisten? In beide Richtungen, denn die Wand kann hinauf oder hinunter führen
        int best = 0, at = 0;
        Span<int> h = stackalloc int[far + 5];
        for (int k = 0; k < h.Length; k++) h[k] = GroundWithoutLakes(x + (int)System.Math.Round(ux * (k - 2)), z + (int)System.Math.Round(uz * (k - 2))).Height;
        for (int k = 0; k + 3 < h.Length; k++)
            if (System.Math.Abs(h[k] - h[k + 3]) > System.Math.Abs(best)) (best, at) = (h[k] - h[k + 3], k);
        if (System.Math.Abs(best) < LedgeWall) return null;
        int from = best > 0 ? at : at + 3; // die obere der beiden Säulen
        int px = x + (int)System.Math.Round(ux * (from - 2)), pz = z + (int)System.Math.Round(uz * (from - 2)), top = GroundWithoutLakes(px, pz).Height;
        if (best < 0) (ux, uz) = (-ux, -uz);
        for (int k = 0; k < 4; k++) // vor bis an die Kante
        {
            int qx = px + (int)System.Math.Round(ux), qz = pz + (int)System.Math.Round(uz);
            if (top - GroundWithoutLakes(qx, qz).Height > 1) break;
            (px, pz) = (qx, qz);
        }
        // Die wahre Richtung der Wand: der Schwerpunkt des tieferen Lands ringsum
        double nx = 0, nz = 0;
        top = GroundWithoutLakes(px, pz).Height;
        for (int k = 0; k < 16; k++)
        {
            double a = k * System.Math.PI / 8, cos = System.Math.Cos(a), sin = System.Math.Sin(a);
            double drop = System.Math.Clamp(top - GroundWithoutLakes(px + (int)System.Math.Round(cos * 6), pz + (int)System.Math.Round(sin * 6)).Height, -4, 12);
            (nx, nz) = (nx + cos * drop, nz + sin * drop);
        }
        double len = System.Math.Sqrt(nx * nx + nz * nz);
        if (len < 14) return null; // eine Nadel oder ein Grat: nach allen Seiten gleich tief
        (nx, nz) = (nx / len, nz / len);
        if (NeedlesAt(px, pz) || FloorDiv(px - OverhangReach, OverhangCell) != cx || FloorDiv(px + OverhangReach, OverhangCell) != cx
            || FloorDiv(pz - OverhangReach, OverhangCell) != cz || FloorDiv(pz + OverhangReach, OverhangCell) != cz) return null;
        return (px, pz, nx, nz);
    }

    // ---------------- Formen ----------------

    /// <summary>
    /// Ein Stück der oberen Kante ragt hinaus: oben eben mit dem Land dahinter, unten gewölbt, an der Wand am dicksten und außen dünn, im Grundriss ein Bogen.
    /// </summary>
    private Overhang? Ledge(int x, int z, double nx, double nz, Func<int, double> roll)
    {
        int top = GroundAt(x, z).Height, foot = top;
        for (int k = 5; k <= 11; k += 3)
            foot = System.Math.Min(foot, GroundAt(x + (int)System.Math.Round(nx * k), z + (int)System.Math.Round(nz * k)) is var g && g.Flooded ? g.Water : g.Height);
        int wall = top - foot;
        if (wall < LedgeWall - 1) return null;
        double most = System.Math.Min(5 + 6 * roll(0), wall * 0.62), half = 7 + 9 * roll(1), skew = (roll(2) - 0.5) * 0.8;
        double thick = System.Math.Min(wall * 0.5, 4 + 4 * roll(3));
        return Body(OverhangKind.Ledge, x, z, top, top - 24, (px, py, pz) =>
        {
            double u = px * nx + pz * nz, v = -px * nz + pz * nx, s = v / half + skew * u / 20;
            if (System.Math.Abs(s) >= 1 || u < -7) return false;
            double reach = most * System.Math.Pow(1 - s * s, 0.45) + _form.At(x + px, z + pz, 7, 160) * 1.3 + _form.At(x + px, z + pz, 3.4, 161) * 0.5;
            if (u >= reach) return false;
            double t = System.Math.Max(0, u) / System.Math.Max(reach, 1);
            double high = -0.6 * t + _form.At(x + px, z + pz, 6, 162) * 0.7, low = high - 1.6 - thick * System.Math.Pow(1 - t, 1.5) * (0.7 + 0.3 * (1 - s * s)) - _detail.Noise((x + px) / 3.1, py / 2.3, (z + pz) / 3.1) * 1.1;
            double y = py - top;
            return y <= high + 0.4 && y > low;
        });
    }

    /// <summary>Ein Bogen: zwei Füße, dazwischen gewölbter Fels. Er ist quer breiter als hoch und in der Mitte am dünnsten.</summary>
    private Overhang? Arch(int x, int z, int level, Func<int, double> roll)
    {
        double half = 11 + 6 * roll(0), rise = 9 + 7 * roll(1), thin = 1.8 + 0.8 * roll(2), turn = roll(3) * System.Math.PI, lean = (roll(4) - 0.5) * 6;
        double co = System.Math.Cos(turn), si = System.Math.Sin(turn);
        const int steps = 40;
        var line = new (double A, double Y, double B, double R)[steps + 1];
        for (int k = 0; k <= steps; k++)
        {
            double t = k / (steps / 2.0) - 1, foot = System.Math.Abs(t);
            line[k] = (t * half * 1.08, rise * (1 - System.Math.Pow(foot, 2.6)) - 2 * foot, lean * (1 - t * t), thin * (1 + 0.5 * foot * foot * foot) + 0.5 * _form.At(x + k * 3, z - k * 2, 9, 163));
        }
        return Body(OverhangKind.Arch, x, z, level, level - 12, (px, py, pz) =>
        {
            double a = px * co + pz * si, b = pz * co - px * si, y = py - level;
            if (y > rise + 6) return false;
            double rough = _detail.Noise((x + px) / 3.3, py / 3.3, (z + pz) / 3.3) * 0.32, near = double.MaxValue;
            foreach (var (la, ly, lb, r) in line)
            {
                double da = a - la, dy = y - ly, db = (b - lb) / 1.35;
                near = System.Math.Min(near, (da * da + dy * dy + db * db) / (r * r));
            }
            return System.Math.Sqrt(near) + rough < 1;
        });
    }

    /// <summary>Ein einzelner großer Felsen, der sich vorbeugt und an dieser Seite ausgehöhlt ist: darunter ist Platz für ein Lager.</summary>
    private Overhang? RockRoof(int x, int z, int level, Func<int, double> roll)
    {
        double wide = 9 + 5 * roll(0), deep = 7 + 3 * roll(1), high = 7.5 + 4.5 * roll(2), turn = roll(3) * System.Math.Tau, lean = 0.28 + 0.2 * roll(4);
        double co = System.Math.Cos(turn), si = System.Math.Sin(turn), hollow = high * (0.47 + 0.08 * roll(5));
        return Body(OverhangKind.Roof, x, z, level, level - 12, (px, py, pz) =>
        {
            double u = px * co + pz * si, v = pz * co - px * si, y = py - level;
            double rough = _detail.Noise((x + px) / 4.1, py / 3.2, (z + pz) / 4.1) * 0.24 + _form.At(x + px, z + pz, 13, 164) * 0.1;
            double mu = (u - lean * y) / deep, mv = v / wide, my = y / high;
            if (mu * mu + mv * mv + my * my * my * my + rough >= 1) return false; // oben flach
            double hu = (u - deep * 1.02) / (deep * 1.15), hv = v / (wide * 0.72), hy = y / hollow;
            return hu * hu + hv * hv + hy * hy + rough * 0.7 >= 1;
        });
    }

    /// <summary>
    /// Baut aus einer Form den Körper: nur was über dem Boden steht, ohne einzelne Zacken, und nur, was am Boden hängt. Zu klein oder ohne Platz darunter ist es keiner.
    /// </summary>
    private Overhang? Body(OverhangKind kind, int x, int z, int level, int y0, Func<int, int, int, bool> shape)
    {
        const int side = 2 * OverhangReach + 1;
        y0 = System.Math.Max(1, y0);
        var rock = new ulong[side * side];
        var ground = new int[side * side];
        Array.Fill(ground, -1);
        for (int j = 0; j < side; j++)
        for (int i = 0; i < side; i++)
        {
            int px = i - OverhangReach, pz = j - OverhangReach;
            if (px * px + pz * pz > OverhangReach * OverhangReach) continue;
            ulong bits = 0;
            for (int y = y0; y < y0 + 60; y++)
                if (shape(px, y, pz)) bits |= 1UL << y - y0;
            if (bits == 0) continue;
            var g = GroundAt(x + px, z + pz);
            if (g.Flooded && g.Water != Sea) return null; // nicht in Bäche und Seen
            int h = ground[j * side + i] = g.Height;
            rock[j * side + i] = h < y0 ? bits : h - y0 >= 63 ? 0 : bits & ~0UL << h - y0 + 1;
        }
        ulong Earth(int i, int j)
        {
            if ((uint)i >= side || (uint)j >= side) return 0;
            int h = ground[j * side + i];
            if (h < 0) ground[j * side + i] = h = GroundAt(x + i - OverhangReach, z + j - OverhangReach).Height;
            return h < y0 ? 0 : h - y0 >= 63 ? ~0UL : (1UL << h - y0 + 1) - 1;
        }
        // Zacken weg: Was an weniger als zwei Seiten Fels hat, fällt ab
        for (int pass = 0; pass < 2; pass++)
        {
            var before = (ulong[])rock.Clone();
            for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                ulong own = before[j * side + i];
                if (own == 0) continue;
                ulong one = 0, two = 0;
                ulong all = own | Earth(i, j);
                foreach (ulong n in (ReadOnlySpan<ulong>)[all << 1, all >> 1, Old(i - 1, j), Old(i + 1, j), Old(i, j - 1), Old(i, j + 1)])
                {
                    two |= one & n;
                    one |= n;
                }
                rock[j * side + i] = own & two;
            }
            ulong Old(int i, int j) => ((uint)i < side && (uint)j < side ? before[j * side + i] : 0) | Earth(i, j);
        }
        // Von dort, wo Fels auf dem Boden oder an der Wand sitzt, alles, was zusammenhängt
        var held = new ulong[side * side];
        bool grew = true;
        for (int j = 0; j < side; j++)
        for (int i = 0; i < side; i++)
        {
            ulong own = rock[j * side + i];
            if (own != 0) held[j * side + i] = own & (Earth(i, j) << 1 | Earth(i - 1, j) | Earth(i + 1, j) | Earth(i, j - 1) | Earth(i, j + 1));
        }
        while (grew)
        {
            grew = false;
            for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                ulong own = rock[j * side + i], now = held[j * side + i];
                if (own == now) continue;
                ulong next = now | own & (Held(i - 1, j) | Held(i + 1, j) | Held(i, j - 1) | Held(i, j + 1) | now << 1 | now >> 1);
                if (next == now) continue;
                (held[j * side + i], grew) = (next, true);
            }
        }
        ulong Held(int i, int j) => (uint)i < side && (uint)j < side ? held[j * side + i] : 0;

        int shelter = 0, solid = 0, wet = 0;
        for (int k = 0; k < held.Length; k++)
        {
            if (held[k] == 0) continue;
            solid += BitOperations.PopCount(held[k]);
            int room = y0 + BitOperations.TrailingZeroCount(held[k]) - ground[k] - 1;
            if (room >= OverhangRoom) shelter++;
            if (ground[k] < Sea) wet++;
        }
        if (shelter < (kind == OverhangKind.Ledge ? 24 : 16) || solid < 60) return null;
        ushort top = TopAt(x, z);
        return new Overhang(kind, x, z, level, Soil.IsGrass(top) || top == BlockIds.Firn ? top : (ushort)0, x - OverhangReach, y0, z - OverhangReach, side, held);
    }

    // ---------------- In die Welt ----------------

    /// <summary>
    /// Alle Blöcke eines Körpers in einem Rechteck: Fels in seinen Schichten, oben Gras, wo daneben welches wächst und der Fels dick genug ist. Darunter kein Bewuchs,
    /// nur loses Gestein.
    /// </summary>
    private void OverhangBlocks(Overhang body, int x0, int z0, int x1, int z1, Action<int, int, int, ushort> set)
    {
        (x0, z0) = (System.Math.Max(x0, body.X0), System.Math.Max(z0, body.Z0));
        (x1, z1) = (System.Math.Min(x1, body.X0 + body.Side - 1), System.Math.Min(z1, body.Z0 + body.Side - 1));
        if (x0 > x1 || z0 > z1) return;
        RockColumns? rocks = null;
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            ulong bits = body.At(x, z);
            if (bits == 0) continue;
            rocks ??= new RockColumns(this, x0, z0, x1, z1);
            rocks.Enter(x, z, body.Level);
            int h = FinishedGroundAt(x, z).Height, highest = body.Y0 + 63 - BitOperations.LeadingZeroCount(bits), lowest = body.Y0 + BitOperations.TrailingZeroCount(bits);
            for (int y = lowest; y <= highest; y++)
            {
                if ((bits >> y - body.Y0 & 1) == 0) continue;
                bool open = y == highest || (bits >> y - body.Y0 + 1 & 1) == 0;
                // Auf dem Vorsprung geht die Wiese weiter, auf Bogen und Felsdach hält sie sich in flachen Mulden
                bool turf = open && y == highest && body.Turf != 0 && Grown(body, x, y, z);
                bool earth = !open && y == highest - 1 && Soil.IsGrass(body.Turf) && y > lowest && Grown(body, x, highest, z);
                set(x, y, z, turf ? body.Turf : earth ? Soil.Dirt(Soil.Tier(body.Turf)) : rocks.At(y, out _));
            }
            for (int y = System.Math.Max(h, 0) + 1; y < lowest && y <= h + 3; y++)
                set(x, y, z, y == h + 1 && y + 1 < lowest && Hashing.Unit(Seed + 9802, x, 0, z) < 0.07 && FinishedGroundAt(x, z) is { Flooded: false } ? LooseFrom(ref rocks, x, z, h, h - UnderSoil) : (ushort)0); // wie überall das Gestein unter dem Boden, nicht das des Dachs
        }
    }

    private bool Grown(Overhang body, int x, int y, int z)
    {
        int thick = 0;
        for (int k = 1; k <= 3 && body.Solid(x, y - k, z); k++) thick++;
        if (thick < 2) return false;
        int level = 0;
        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            if (body.Solid(x + dx, y, z + dz) || GroundAt(x + dx, z + dz).Height >= y) level++;
        return level >= (body.Kind == OverhangKind.Ledge ? 3 : 4) && Hashing.Unit(Seed + 9803, x, 0, z) < (body.Kind == OverhangKind.Ledge ? 0.92 : 0.7);
    }

    /// <summary>Setzt die Felskörper, die diesen Chunk berühren. Kommt nach allem Bewuchs: Unter Fels wächst nichts.</summary>
    private void PlaceOverhangs(Chunk chunk, int x0, int y0, int z0)
    {
        foreach (var body in OverhangsIn(x0, z0, x0 + S - 1, z0 + S - 1))
        {
            if (body.Y0 + 63 < y0 || body.Y0 - 40 >= y0 + S) continue;
            OverhangBlocks(body, x0, z0, x0 + S - 1, z0 + S - 1, (x, y, z, id) =>
            {
                int ly = y - y0;
                if ((uint)ly >= S) return;
                ushort old = chunk.Get(x - x0, ly, z - z0);
                if (id == BlockIds.Air && (BlockRegistry.IsLiquid(old) || BlockIds.IsIce(old))) return;
                chunk.Set(x - x0, ly, z - z0, id);
            });
        }
    }

    /// <summary>Der Körper als fertige Blöcke, für die Ansicht aus der Ferne.</summary>
    private Dictionary<BlockPos, ushort> OverhangBlocks(Overhang body)
    {
        var blocks = new Dictionary<BlockPos, ushort>();
        OverhangBlocks(body, body.X0, body.Z0, body.X0 + body.Side - 1, body.Z0 + body.Side - 1, (x, y, z, id) =>
        {
            if (id != BlockIds.Air && MapGround.SeenAs(id) == MapGround.Seen.Solid) blocks[new BlockPos(x, y, z)] = id;
        });
        return blocks;
    }
}
