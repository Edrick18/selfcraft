using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Ein See oder Teich im Land: Mitte, mittlerer Halbmesser, Höhe des obersten Wasserblocks, größte Tiefe, Bergsee mit steinigem Ufer?</summary>
public readonly record struct LakeSite(int X, int Z, double Radius, int Level, double Depth, bool Rocky);

/// <summary>Wo Seen und Teiche im Land liegen: Suche nach Mulden, Umriss und Wasserspiegel.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// Kantenlänge der Gitterfelder, von denen jedes höchstens einen See oder einen Teich trägt. Ein Seefeld besteht aus genau vier
    /// Teichfeldern, darum muss ein Teich nur den einen See seines Feldes kennen.
    /// </summary>
    public const int LakeCell = 320, PondCell = 160;

    /// <summary>Anteil der Felder, in denen nach einem See (Teich) gesucht wird; nicht jede Suche findet einen Platz, in trockenem Land weniger.</summary>
    private const double LakeChance = 0.9, PondChance = 0.62, DryLakes = 0.3;

    /// <summary>Mittlerer Halbmesser von Seen und Teichen in Blöcken; kleine sind häufiger als große.</summary>
    private const double LakeMinRadius = 16, LakeMaxRadius = 54, PondMinRadius = 3.4, PondMaxRadius = 11;

    /// <summary>
    /// So viele Stellen je Feld werden abgetastet; die beste gewinnt. Von Versuch zu Versuch wird der See kleiner (<see cref="LakeShrink"/>), und die
    /// Stelle gilt als etwas teurer (<see cref="LakeHaste"/>): so gewinnt eine brauchbare große Mulde gegen eine vollkommene kleine.
    /// </summary>
    private const int LakeTries = 14, PondTries = 6;
    private const double LakeShrink = 0.94, LakeHaste = 0.05;

    /// <summary>Wie weit Buchten, kleinere Winkel und Zacken den Umriss verbiegen, als Anteil des Halbmessers.</summary>
    private const double BayDepth = 0.5, NookDepth = 0.24, NickDepth = 0.08;

    /// <summary>Niedrigster Spiegel über dem Meer: Seen halten Abstand von Strand, Flusstal und Sumpf.</summary>
    public const int LakeLowest = 5;

    /// <summary>So hoch darf ein Wall das Wasser auf der Talseite höchstens halten.</summary>
    private const int LakeDam = 3;

    /// <summary>Ab dieser Höhe des Spiegels über dem Meer ist es ein Bergsee mit steinigem Ufer.</summary>
    public const int TarnHeight = 42;

    /// <summary>Tiefster Seegrund unter dem Spiegel.</summary>
    public const int LakeDeepest = 14;

    /// <summary>Breite des Streifens am Ufer, der nie unter dem Spiegel liegt; breiter als jeder Sprung des Umrisses von Säule zu Säule.</summary>
    private const double LakeRim = 7;

    /// <summary>Eine Ellipse des Umrisses: Mitte, Richtung der langen Achse, beide Halbachsen.</summary>
    private readonly record struct LakeLobe(double X, double Z, double Cos, double Sin, double Long, double Short);

    /// <summary>Ein See im Land. Alles hängt nur von Startzahl und Gitterfeld ab.</summary>
    private sealed class Lake
    {
        public required LakeLobe[] Lobes { get; init; }
        public required double Radius { get; init; }

        /// <summary>Mitte und Halbmesser des Kreises, außerhalb dessen das Land unberührt bleibt.</summary>
        public required double X { get; init; }
        public required double Z { get; init; }
        public required double Reach { get; init; }

        /// <summary>So weit vom Ufer reichen Böschung und Wall höchstens.</summary>
        public required double Skirt { get; init; }

        /// <summary>Schicht des Rauschens, damit jeder See seinen eigenen Umriss hat.</summary>
        public required double Slice { get; init; }

        /// <summary>Insel: Mitte und Halbmesser (0 = keine).</summary>
        public double IslandX, IslandZ, IslandRadius;

        /// <summary>Höhe des obersten Wasserblocks und größte Tiefe darunter.</summary>
        public int Level;
        public double Depth;

        public bool Rocky => Level >= Sea + TarnHeight;

        // Das Land vor dem See, grob abgetastet und geglättet: Hügel schieben das Ufer zurück, so folgt der Umriss dem Gelände
        public int LandX, LandZ, LandStep, LandSide;
        public float[] Land = [];

        public double LandAt(int x, int z)
        {
            double fx = System.Math.Clamp((x - LandX) / (double)LandStep, 0, LandSide - 1.001);
            double fz = System.Math.Clamp((z - LandZ) / (double)LandStep, 0, LandSide - 1.001);
            int ix = (int)fx, iz = (int)fz;
            fx -= ix;
            fz -= iz;
            int k = iz * LandSide + ix;
            double a = Land[k] + (Land[k + 1] - Land[k]) * fx, b = Land[k + LandSide] + (Land[k + LandSide + 1] - Land[k + LandSide]) * fx;
            return a + (b - a) * fz;
        }
    }

    /// <summary>So viele Gitterfelder merkt sich der jüngere der beiden Speicher (wie bei den Höhen, <see cref="GroundTiles"/>).</summary>
    private const int LakeCells = 1024;

    private ConcurrentDictionary<(int X, int Z, bool Pond), Lake?> _youngLakes = new(), _oldLakes = new();

    /// <summary>Der See, dessen Wasser, Ufer oder Böschung diese Säule berührt, oder null.</summary>
    private Lake? LakeAt(int x, int z, bool ponds = true)
    {
        if (LakeOfCell(FloorDiv(x, LakeCell), FloorDiv(z, LakeCell), pond: false) is { } lake && Within(lake, x, z)) return lake;
        return ponds && LakeOfCell(FloorDiv(x, PondCell), FloorDiv(z, PondCell), pond: true) is { } pool && Within(pool, x, z) ? pool : null;
    }

    private static bool Within(Lake lake, double x, double z, double range = 0)
    {
        double dx = x - lake.X, dz = z - lake.Z, r = lake.Reach + range;
        return dx * dx + dz * dz < r * r;
    }

    /// <summary>Die Seen und Teiche, die samt Ufer näher als <paramref name="range"/> Blöcke an (x, z) heranreichen.</summary>
    public IReadOnlyList<LakeSite> LakesNear(int x, int z, int range)
    {
        var found = new List<LakeSite>();
        foreach (bool pond in new[] { false, true })
        {
            int cell = pond ? PondCell : LakeCell;
            for (int cz = FloorDiv(z - range, cell); cz <= FloorDiv(z + range, cell); cz++)
            for (int cx = FloorDiv(x - range, cell); cx <= FloorDiv(x + range, cell); cx++)
                if (LakeOfCell(cx, cz, pond) is { } k && Within(k, x, z, range))
                    found.Add(new LakeSite((int)System.Math.Floor(k.X), (int)System.Math.Floor(k.Z), k.Radius, k.Level, k.Depth, k.Rocky));
        }
        return found;
    }

    private Lake? LakeOfCell(int cx, int cz, bool pond)
    {
        var key = (cx, cz, pond);
        if (_youngLakes.TryGetValue(key, out var lake)) return lake;
        if (!_oldLakes.TryGetValue(key, out lake)) lake = FindLake(cx, cz, pond);
        if (_youngLakes.Count >= LakeCells)
        {
            _oldLakes = _youngLakes;
            _youngLakes = new();
        }
        _youngLakes[key] = lake;
        return lake;
    }

    /// <summary>
    /// Sucht in einem Gitterfeld den besten Platz: wo am wenigsten Erde weichen und am wenigsten Wall stehen muss. Rechnet nur mit
    /// <see cref="DryHeight"/>, Flussrauschen und Feuchte, nie mit anderen Seen als dem des eigenen Feldes.
    /// </summary>
    private Lake? FindLake(int cx, int cz, bool pond)
    {
        long seed = Seed + (pond ? 5209 : 5101);
        double Roll(int k) => Hashing.Unit(seed, cx, k, cz);
        double chance = Roll(0);
        if (chance >= (pond ? PondChance : LakeChance)) return null;

        int cell = pond ? PondCell : LakeCell, x0 = cx * cell, z0 = cz * cell;
        double size = Roll(1);
        double radius = pond ? PondMinRadius + (PondMaxRadius - PondMinRadius) * size * size
            : LakeMinRadius + (LakeMaxRadius - LakeMinRadius) * size;
        var big = pond ? LakeOfCell(FloorDiv(cx, 2), FloorDiv(cz, 2), pond: false) : null;
        Lake? best = null;
        double bestCost = double.MaxValue;
        for (int t = 0; t < (pond ? PondTries : LakeTries); t++, radius *= pond ? 1 : LakeShrink)
        {
            var lake = Outline(seed, cx, cz, t, radius, x0, z0, cell);
            // das Billige zuerst: Meer, Fluss, trockenes Land, ein großer See daneben
            int mx = (int)lake.X, mz = (int)lake.Z;
            if (big is not null && Within(big, mx, mz, lake.Reach)) continue;
            if (RiverValue(mx, mz) < RiverClear || DryHeight(mx, mz) < Sea + LakeLowest || SinkholeNear(mx, mz, (int)lake.Reach + 4) || PoolNear(mx, mz, (int)lake.Reach + 4)) continue;
            double wet = SmoothStep(-0.55, 0.1, BaseMoisture(mx, mz));
            if (chance >= (pond ? PondChance : LakeChance) * (DryLakes + (1 - DryLakes) * wet)) continue;
            if (Settle(lake) is { } cost && cost + t * LakeHaste < bestCost) (best, bestCost) = (lake, cost + t * LakeHaste);
        }
        if (best is null) return null;

        double depth = (1.4 + 0.42 * System.Math.Pow(best.Radius, 0.8)) * (0.85 + 0.35 * Roll(2)) * (best.Rocky ? 1.25 : 1);
        best.Depth = System.Math.Clamp(depth, 3, LakeDeepest - 0.5);
        if (best.Radius > 17 && Roll(3) < 0.45)
        {
            double angle = Roll(4) * System.Math.Tau, away = best.Radius * (0.15 + 0.3 * Roll(5));
            best.IslandX = best.Lobes[0].X + System.Math.Cos(angle) * away;
            best.IslandZ = best.Lobes[0].Z + System.Math.Sin(angle) * away;
            best.IslandRadius = 3.5 + best.Radius * (0.06 + 0.14 * Roll(6));
        }
        return best;
    }

    /// <summary>Abstand zum Rand eines Flusses (Blöcke); deckt auch die Lücken zwischen den Abtastpunkten.</summary>
    private const double RiverClear = 34;

    /// <summary>Umriss aus ein bis vier Ellipsen, die ineinanderlaufen, an einer zufälligen Stelle des Feldes.</summary>
    private static Lake Outline(long seed, int cx, int cz, int attempt, double radius, int x0, int z0, int cell)
    {
        double Roll(int k) => Hashing.Unit(seed, cx, 100 + attempt * 32 + k, cz);
        double stretch = 1 + 0.45 * Roll(0), turn = Roll(1) * System.Math.PI;
        var lobes = new LakeLobe[radius < 6 ? 1 : (radius < 22 ? 1 : 2) + (int)(Roll(2) * 3)];
        double main = radius * (lobes.Length == 1 ? 1 : 0.85);
        lobes[0] = new(0, 0, System.Math.Cos(turn), System.Math.Sin(turn), main * stretch, main / stretch);
        for (int i = 1; i < lobes.Length; i++)
        {
            double a = turn + (i - 1) * 2.1 + (Roll(3 + i) - 0.5) * 1.6, off = radius * (0.65 + 0.3 * Roll(7 + i)), own = radius * (0.48 + 0.2 * Roll(11 + i));
            double s = 1 + 0.35 * Roll(15 + i), b = a + Roll(19 + i);
            lobes[i] = new(System.Math.Cos(a) * off, System.Math.Sin(a) * off, System.Math.Cos(b), System.Math.Sin(b), own * s, own / s);
        }
        // Kreis um alles: Mitte des Rechtecks um die Ellipsen
        double minX = lobes.Min(l => l.X - l.Long), maxX = lobes.Max(l => l.X + l.Long), minZ = lobes.Min(l => l.Z - l.Long), maxZ = lobes.Max(l => l.Z + l.Long);
        double ox = (minX + maxX) / 2, oz = (minZ + maxZ) / 2, wet = 0, skirt = 12 + 0.3 * radius, reach = 0;
        foreach (var l in lobes)
        {
            double off = System.Math.Sqrt((l.X - ox) * (l.X - ox) + (l.Z - oz) * (l.Z - oz)), most = 1.05 + (BayDepth + NookDepth + NickDepth) * NoisePeak;
            wet = System.Math.Max(wet, off + l.Long * most);
            reach = System.Math.Max(reach, off + l.Long * (most + skirt / radius));
        }
        // Wasser bleibt dem Rand des Feldes fern (dort läuft die Böschung aus, LakeSeam)
        double room = cell / 2.0 - wet - LakeSeam - LakeRim;
        double px = x0 + cell / 2.0 + (Roll(24) * 2 - 1) * System.Math.Max(0, room), pz = z0 + cell / 2.0 + (Roll(25) * 2 - 1) * System.Math.Max(0, room);
        for (int i = 0; i < lobes.Length; i++) lobes[i] = lobes[i] with { X = lobes[i].X - ox + px, Z = lobes[i].Z - oz + pz };
        return new Lake
        {
            Lobes = lobes, Radius = radius, X = px, Z = pz, Reach = System.Math.Min(reach, cell * 0.71), Skirt = skirt,
            Slice = 40.5 + (int)(Hashing.Hash(seed, cx, 90 + attempt, cz) % 200),
        };
    }

    /// <summary>Größter Ausschlag des Perlin-Rauschens, mit dem der Umriss rechnet, und Breite der Naht am Rand eines Gitterfeldes.</summary>
    private const double NoisePeak = 0.7, LakeSeam = 12;

    /// <summary>
    /// Abstand vom Umriss in Blöcken (innen negativ), ohne Rücksicht auf das Gelände. Von Säule zu Säule ändert er sich um weniger als
    /// <see cref="LakeRim"/>.
    /// </summary>
    private double Outside(Lake lake, double x, double z)
    {
        double d = double.MaxValue;
        foreach (var l in lake.Lobes)
        {
            double dx = x - l.X, dz = z - l.Z, u = (dx * l.Cos + dz * l.Sin) / l.Long, v = (dz * l.Cos - dx * l.Sin) / l.Short;
            double e = System.Math.Sqrt(u * u + v * v);
            if (d == double.MaxValue) { d = e; continue; }
            double near = System.Math.Max(0, 0.35 - System.Math.Abs(d - e)); // weicher Übergang, keine Kerbe zwischen zwei Ellipsen
            d = System.Math.Min(d, e) - near * near / 1.4;
        }
        double bay = lake.Radius * 0.95, nook = lake.Radius * 0.48, nick = lake.Radius * 0.2;
        d += _detail.Noise(x / bay, lake.Slice, z / bay) * BayDepth + _detail.Noise(x / nook, lake.Slice + 0.37, z / nook) * NookDepth;
        if (lake.Radius > PondMaxRadius) d += _detail.Noise(x / nick, lake.Slice + 0.59, z / nick) * NickDepth;
        return (d - 1) * lake.Radius;
    }

    /// <summary>
    /// Wie weit Hügel das Ufer zurückschieben (Blöcke): was deutlich über dem Spiegel liegt, bleibt eher Land.
    /// </summary>
    private static double Pushed(Lake lake, int x, int z) =>
        System.Math.Max(0, lake.LandAt(x, z) - lake.Level - 2) * System.Math.Clamp(lake.Radius * 0.045, 0.3, 1.8);

    /// <summary>Blöcke bis zum Ufer der Insel (innen positiv), weit weg von ihr sehr klein.</summary>
    private double OnIsland(Lake lake, int x, int z)
    {
        if (lake.IslandRadius <= 0) return double.MinValue;
        double dx = x - lake.IslandX, dz = z - lake.IslandZ, r = System.Math.Sqrt(dx * dx + dz * dz);
        if (r > lake.IslandRadius * 2) return double.MinValue;
        double wide = lake.IslandRadius * 0.8;
        return lake.IslandRadius * (1 + 0.7 * _detail.Noise(x / wide, lake.Slice + 0.83, z / wide)) - r;
    }

    /// <summary>
    /// Tastet die Umgebung ab, legt den Spiegel fest und prüft den Platz. Liefert die Kosten (Aushub und Wall je Säule, 1 ist das Höchste, was der
    /// See wert ist) oder null, wenn hier kein See hingehört: am Fluss, am Meer, im Sumpf, am steilen Hang.
    /// </summary>
    private double? Settle(Lake lake)
    {
        int step = System.Math.Clamp((int)(lake.Radius / 4), 2, 7), side = (int)(2 * lake.Reach / step) + 3;
        lake.LandStep = step;
        lake.LandSide = side;
        lake.LandX = (int)lake.X - side / 2 * step;
        lake.LandZ = (int)lake.Z - side / 2 * step;
        var land = new float[side * side];
        var edge = new float[side * side];
        var rim = new List<float>();
        for (int k = 0; k < land.Length; k++)
        {
            int x = lake.LandX + k % side * step, z = lake.LandZ + k / side * step;
            double s = Outside(lake, x, z);
            edge[k] = (float)s;
            land[k] = float.NaN;
            if (s > lake.Skirt + step) continue;
            if (RiverValue(x, z) < RiverClear) return null;
            double h = DryHeight(x, z);
            if (h < Sea + LakeLowest - LakeDam || h < Sea + 8 && Swampiness(x, z) > 0) return null;
            land[k] = (float)h;
            if (s > -step && s < LakeRim + step) rim.Add((float)h);
        }
        if (rim.Count < 6) return null;
        rim.Sort();
        // Der Spiegel liegt tief im Rand: ein Viertel des Ufers darf einen niedrigen Wall brauchen, der tiefste Punkt höchstens LakeDam Blöcke
        int level = (int)System.Math.Floor(System.Math.Min(rim[rim.Count / 4] + 0.5, rim[0] + LakeDam));
        if (level < Sea + LakeLowest || level > WorldConstants.WorldHeight - 48) return null;
        lake.Level = level;
        double bank = rim[rim.Count * 9 / 10] - level;
        if (bank > (lake.Rocky ? 16 + lake.Radius * 0.25 : 6 + lake.Radius * 0.18)) return null; // Hang statt Mulde
        lake.Land = Smoothed(land, side, level);

        double dug = 0, dam = 0;
        int inside = 0, water = 0;
        for (int k = 0; k < land.Length; k++)
        {
            if (float.IsNaN(land[k])) continue;
            double s = edge[k], over = land[k] - level;
            if (s > LakeRim && over < -LakeDam - (s - LakeRim) * 0.5) return null; // gleich hinter dem Wall bricht das Land ab
            if (s >= LakeRim) continue;
            dam += System.Math.Max(0, -over) * (s > 0 ? 1 : 0);
            if (s >= 0) continue;
            inside++;
            if (s + Pushed(lake, lake.LandX + k % side * step, lake.LandZ + k / side * step) >= 0) continue;
            water++;
            dug += System.Math.Max(0, over);
        }
        if (inside == 0 || water < inside * 0.5) return null; // von Hügeln zerschnitten
        double cost = dug / water + 1.5 * dam / rim.Count + 2.0 * (inside - water) / inside;
        cost /= lake.Rocky ? 9 : 2.5 + lake.Radius * 0.12;
        return cost <= 1 ? cost : null;
    }

    /// <summary>Mittel über neun Punkte (fehlende zählen nicht): einzelne Zacken der Berge sollen keine Klippen im See werden.</summary>
    private static float[] Smoothed(float[] land, int side, int level)
    {
        var smooth = new float[land.Length];
        for (int z = 0; z < side; z++)
        for (int x = 0; x < side; x++)
        {
            float sum = 0;
            int n = 0;
            for (int j = System.Math.Max(0, z - 1); j <= System.Math.Min(side - 1, z + 1); j++)
            for (int i = System.Math.Max(0, x - 1); i <= System.Math.Min(side - 1, x + 1); i++)
            {
                float h = land[j * side + i];
                if (float.IsNaN(h)) continue;
                sum += h;
                n++;
            }
            smooth[z * side + x] = n > 0 ? sum / n : level;
        }
        return smooth;
    }
}
