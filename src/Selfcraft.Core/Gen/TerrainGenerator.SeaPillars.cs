using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Ein Felspfeiler im Meer: Mitte, Halbmesser an der Wasserlinie und Höhe über dem Meer.</summary>
public readonly record struct SeaPillar(double X, double Z, double Radius, double Rise, int Steps);

/// <summary>Eine Gruppe von Felspfeilern: ihre Mitte, wie weit sie reicht, und die Pfeiler, der größte zuerst.</summary>
public sealed record PillarGroup(int X, int Z, double Reach, SeaPillar[] Pillars);

/// <summary>
/// Felspfeiler im Meer (Vorbild: „mediumseapillars“ aus Vintage Story): steile Felstürme mit ein paar Absätzen, oben eben und bewachsen, einzeln oder in Gruppen vor der Küste.
/// Wie die Inselketten heben sie nur den Meeresgrund; Gestein, Gras und Bäume kommen von selbst. Möwen kreisen über ihnen und sitzen darauf (<c>GameServer.ShoreBirds.cs</c>).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge der Felder, von denen jedes höchstens eine Gruppe trägt, und wie viele es versuchen.</summary>
    public const int PillarCell = 900;
    public const double PillarShare = 0.42;

    /// <summary>Zwischen diesen Werten von <see cref="Continent"/> stehen sie: im Meer, aber nicht weit draußen über der Tiefe.</summary>
    private const double PillarNearest = -0.42, PillarFarthest = -0.85;

    /// <summary>So weit vom Rand ihres Felds bleibt die Mitte einer Gruppe, und so weit reicht der Fuß eines Pfeilers unter Wasser hinaus.</summary>
    private const int PillarMargin = 130;
    private const double PillarFoot = 9;

    private readonly RecentCells<(int, int), PillarGroup?> _pillars = new();

    /// <summary>Die Gruppe dieses Felds (Weltkoordinaten durch <see cref="PillarCell"/>), null ohne.</summary>
    public PillarGroup? PillarsIn(int cx, int cz) => _pillars.TryGet((cx, cz), out var known) ? known : _pillars.Keep((cx, cz), FindPillars(cx, cz));

    private PillarGroup? FindPillars(int cx, int cz)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9761, cx, k, cz);
        if (Roll(0) >= PillarShare) return null;
        for (int trial = 0; trial < 4; trial++)
        {
            int x = cx * PillarCell + PillarMargin + (int)(Roll(10 + trial * 2) * (PillarCell - 2 * PillarMargin)), z = cz * PillarCell + PillarMargin + (int)(Roll(11 + trial * 2) * (PillarCell - 2 * PillarMargin));
            if (Continent(x, z) is not (< PillarNearest and > PillarFarthest)) continue;
            int count = Roll(1) < 0.35 ? 1 : 2 + (int)(Roll(2) * 7);
            var found = new List<SeaPillar>(count);
            for (int i = 0; i < count; i++)
            {
                double size = i == 0 ? 0.45 + 0.55 * Roll(30) : Roll(30 + i) * 0.8, radius = 4 + 8.5 * size;
                double a = Roll(50 + i) * System.Math.Tau, far = i == 0 ? 0 : 14 + 60 * System.Math.Sqrt(Roll(70 + i));
                double px = x + far * System.Math.Cos(a), pz = z + far * System.Math.Sin(a);
                // dazwischen bleibt immer Wasser
                if (Continent((int)px, (int)pz) >= PillarNearest || found.Exists(o => (o.X - px) * (o.X - px) + (o.Z - pz) * (o.Z - pz) < (o.Radius + radius + 5) * (o.Radius + radius + 5))) continue;
                double rise = 10 + 16 * size + 12 * Roll(90 + i);
                found.Add(new SeaPillar(px, pz, radius, rise, radius < 6 ? 1 : 1 + (int)(Roll(110 + i) * 2.99)));
            }
            double reach = found.Max(p => System.Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) + p.Radius * 1.3) + PillarFoot;
            return new PillarGroup(x, z, reach, [.. found]);
        }
        return null;
    }

    /// <summary>Hebt den Meeresgrund <paramref name="bed"/> dort, wo ein Felspfeiler steht.</summary>
    private double WithPillars(int x, int z, double bed)
    {
        if (PillarsIn(FloorDiv(x, PillarCell), FloorDiv(z, PillarCell)) is not { } group) return bed;
        double away = (x - group.X) * (double)(x - group.X) + (z - group.Z) * (double)(z - group.Z);
        if (away > group.Reach * group.Reach) return bed;
        double height = bed, rough = double.NaN;
        foreach (var p in group.Pillars)
        {
            double dx = x - p.X, dz = z - p.Z, d = dx * dx + dz * dz, most = p.Radius * 1.3 + PillarFoot;
            if (d > most * most) continue;
            if (double.IsNaN(rough)) rough = _form.At(x, z, 17, 173) * 0.2 + _form.At(x, z, 7, 174) * 0.1;
            double s = p.Radius * (1 + rough) - System.Math.Sqrt(d); // von der Wand aus, innen positiv
            height = System.Math.Max(height, Sea + (s <= 0 ? -1 + s * (s > -2 ? 0.8 : 2.2) : PillarRise(x, z, p, s)));
        }
        return height;
    }

    /// <summary>Wand mit ein bis drei Absätzen, oben eben mit einer Kuppe. Die ersten sechs Blöcke über dem Meer streckt <see cref="BareRelief"/> noch auf das 1,8-Fache.</summary>
    private double PillarRise(int x, int z, in SeaPillar p, double s)
    {
        double ledge = p.Steps == 1 ? 0 : p.Radius * 0.42 / (p.Steps - 1), at = s, rise = 0; // Breite der Absätze zusammen: knapp die Hälfte des Halbmessers
        for (int k = 0; k < p.Steps; k++, at -= 1.4 + ledge)
            rise += System.Math.Clamp(at / 1.4, 0, 1) * (k == 0 ? 0.5 : 0.5 / (p.Steps - 1));
        if (p.Steps == 1) rise *= 2;
        double inner = System.Math.Clamp((s - p.Radius * 0.55) / (p.Radius * 0.45), 0, 1);
        return p.Rise * rise + (inner * 1.4 + _form.At(x, z, 9, 175) * 0.8) * rise;
    }

    /// <summary>Der nächste Felspfeiler, der höchstens so weit entfernt ist, oder null. Für Möwen, Proben und Tests.</summary>
    public SeaPillar? PillarNear(double x, double z, double range)
    {
        SeaPillar? best = null;
        double least = range * range;
        int r = (int)System.Math.Ceiling(range), bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z);
        for (int cz = FloorDiv(bz - r, PillarCell); cz <= FloorDiv(bz + r, PillarCell); cz++)
        for (int cx = FloorDiv(bx - r, PillarCell); cx <= FloorDiv(bx + r, PillarCell); cx++)
            foreach (var p in PillarsIn(cx, cz)?.Pillars ?? [])
            {
                double d = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z);
                if (d <= least) (best, least) = (p, d);
            }
        return best;
    }
}
