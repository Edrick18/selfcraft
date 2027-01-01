using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Eine Insel: Mitte, Halbmesser an der Wasserlinie, Höhe über dem Strand und die Seite, an der statt des Strands eine Felswand steht (Bogenmaß, NaN ohne).</summary>
public readonly record struct Island(double X, double Z, double Radius, double Rise, double Cliff);

/// <summary>Eine Inselkette: ihre Mitte, wie weit die äußerste Insel samt Flachwasser davon weg liegt, und die Inseln der Reihe nach, kleine Felsen im Wasser zuletzt.</summary>
public sealed record IslandChain(int X, int Z, double Reach, Island[] Islands);

/// <summary>
/// Inselketten im Meer (Vorbild: „shallowislands“ und „cliffislands“ aus Vintage Story): fünf bis neun Inseln in einem Bogen, dazwischen flaches Wasser, um sie her einzelne
/// Felsen. Jede hat Strand, manche an einer Seite eine Felswand. Sie heben nur den Meeresgrund; Boden, Bäume und Pflanzen kommen danach von selbst nach Klima und Höhe.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge der Felder, von denen jedes höchstens eine Kette trägt, und wie viele es versuchen; wo kein tiefes Meer liegt, entsteht keine.</summary>
    public const int ChainCell = 2400;
    public const double ChainShare = 0.7;

    /// <summary>Unter diesem Wert von <see cref="Continent"/> liegt offenes Meer: Dort steht jede Insel, damit keine mit der Küste zusammenwächst.</summary>
    private const double ChainSea = -0.42;

    /// <summary>So weit reicht das Flachwasser um eine Insel, und so weit bleibt eine Kette vom Rand ihres Felds.</summary>
    private const double IslandShelf = 46;
    private const int ChainMargin = 640;

    private readonly RecentCells<(int, int), IslandChain?> _chains = new();

    /// <summary>Die Inselkette dieses Felds (Weltkoordinaten durch <see cref="ChainCell"/>), null ohne.</summary>
    public IslandChain? ChainIn(int cx, int cz) => _chains.TryGet((cx, cz), out var known) ? known : _chains.Keep((cx, cz), FindChain(cx, cz));

    private IslandChain? FindChain(int cx, int cz)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9701, cx, k, cz);
        if (Roll(0) >= ChainShare) return null;
        for (int trial = 0; trial < 5; trial++)
        {
            int x = cx * ChainCell + ChainMargin + (int)(Roll(10 + trial * 3) * (ChainCell - 2 * ChainMargin)), z = cz * ChainCell + ChainMargin + (int)(Roll(11 + trial * 3) * (ChainCell - 2 * ChainMargin));
            if (Continent(x, z) >= ChainSea - 0.03) continue;
            if (Chain(x, z, Roll(12 + trial * 3) * System.Math.PI, k => Roll(100 + k)) is { } chain) return chain;
        }
        return null;
    }

    private IslandChain? Chain(int x, int z, double turn, Func<int, double> roll)
    {
        int count = 5 + (int)(roll(0) * 5);
        // erst die Größen, die mittleren am größten, dann aneinandergereiht mit Wasser dazwischen
        Span<double> radius = stackalloc double[count];
        double length = 0;
        for (int i = 0; i < count; i++)
        {
            double middle = 1 - System.Math.Abs(i - (count - 1) / 2.0) / count;
            radius[i] = 17 + 46 * middle * roll(10 + i);
            length += 2 * radius[i] + 16 + 30 * roll(30 + i);
        }
        double s = -length / 2, bend = (roll(1) - 0.5) * 0.0016, co = System.Math.Cos(turn), si = System.Math.Sin(turn);
        var found = new List<Island>();
        var rocks = new List<Island>();
        for (int i = 0; i < count; i++)
        {
            s += radius[i];
            double side = bend * s * s + (roll(50 + i) - 0.5) * 44, ix = x + s * co - side * si, iz = z + s * si + side * co;
            s += radius[i] + 16 + 30 * roll(30 + i);
            if (Continent((int)ix, (int)iz) >= ChainSea) continue;
            found.Add(new Island(ix, iz, radius[i], 4 + radius[i] * (0.2 + 0.22 * roll(70 + i)), roll(90 + i) < 0.45 && radius[i] > 24 ? roll(110 + i) * System.Math.Tau : double.NaN));
            for (int k = 0; k < 2; k++) // Felsen im Wasser davor
            {
                if (roll(130 + i * 2 + k) >= 0.5) continue;
                double a = roll(170 + i * 2 + k) * System.Math.Tau, far = radius[i] + 9 + 16 * roll(210 + i * 2 + k);
                rocks.Add(new Island(ix + far * System.Math.Cos(a), iz + far * System.Math.Sin(a), 2.5 + 3.5 * roll(250 + i * 2 + k), 4 + 9 * roll(290 + i * 2 + k), 0));
            }
        }
        if (found.Count < 4) return null;
        found.AddRange(rocks);
        double reach = found.Max(i => System.Math.Sqrt((i.X - x) * (i.X - x) + (i.Z - z) * (i.Z - z)) + i.Radius * 1.6) + IslandShelf;
        return new IslandChain(x, z, reach, [.. found]);
    }

    /// <summary>Kleiner als das ist eine Insel nur ein Fels, steil und ohne Strand.</summary>
    private const double RockIsland = 8;

    /// <summary>Hebt den Meeresgrund <paramref name="bed"/> dort, wo eine Insel liegt.</summary>
    private double WithIslands(int x, int z, double bed)
    {
        if (ChainIn(FloorDiv(x, ChainCell), FloorDiv(z, ChainCell)) is not { } chain) return bed;
        double away = (x - chain.X) * (double)(x - chain.X) + (z - chain.Z) * (double)(z - chain.Z);
        if (away > chain.Reach * chain.Reach) return bed;
        double height = bed, coarse = double.NaN, fine = 0;
        foreach (var isle in chain.Islands)
        {
            double dx = x - isle.X, dz = z - isle.Z, d = dx * dx + dz * dz, most = isle.Radius * 1.6 + (isle.Radius < RockIsland ? 8 : IslandShelf);
            if (d > most * most) continue;
            if (double.IsNaN(coarse)) (coarse, fine) = (_form.At(x, z, 74, 120) * 0.42 + _form.At(x, z, 36, 126) * 0.3, _form.At(x, z, 15, 121));
            d = System.Math.Sqrt(d);
            double s = isle.Radius * (1 + coarse) + fine * System.Math.Min(4, isle.Radius * 0.16) - d; // vom Ufer aus, innen positiv
            height = System.Math.Max(height, Sea + (isle.Radius < RockIsland ? CragIsland(isle, s) : IslandRise(x, z, isle, s, dx, dz, d)));
        }
        return height;
    }

    private static double CragIsland(in Island isle, double s) =>
        s <= 0 ? s * 1.6 : isle.Rise / 1.4 * System.Math.Pow(System.Math.Min(1, s / (isle.Radius * 0.8)), 0.6);

    /// <summary>
    /// Querschnitt einer Insel, <paramref name="s"/> Blöcke vom Ufer: im Wasser erst flach, dann steiler hinab; der Strand steigt auf ein paar Blöcken um einen, dahinter
    /// Hügel. An der Felsseite steht am Ufer eine Wand. Die ersten sechs Blöcke über dem Meer streckt <see cref="BareRelief"/> noch auf das 1,8-Fache.
    /// </summary>
    private double IslandRise(int x, int z, in Island isle, double s, double dx, double dz, double d)
    {
        double wall = 0;
        if (!double.IsNaN(isle.Cliff) && d > 1)
            wall = SmoothStep(0.35, 0.75, (dx * System.Math.Cos(isle.Cliff) + dz * System.Math.Sin(isle.Cliff)) / d + _form.At(x, z, 31, 122) * 0.12);
        if (s <= 0) return -0.4 + (s > -18 ? s * 0.17 : -3.06 + (s + 18) * 0.55) + wall * System.Math.Max(-7, s * 0.8);
        const double beach = 6;
        double t = System.Math.Clamp((s - beach) / (isle.Radius * 0.75), 0, 1), dome = t * (2 - t);
        double hills = isle.Rise * dome * (0.8 + 0.5 * _form.At(x, z, 40, 123) + 0.16 * _form.At(x, z, 13, 124));
        double soft = s < beach ? 0.1 + 0.1 * s : 0.7 + System.Math.Max(0, hills);
        if (wall <= 0) return soft;
        double cliff = (isle.Rise * 0.62 + 3) * Cliff(s + _form.At(x, z, 15, 125) * 0.5, Crag(x, z, 125) * 1.2, 1, 0.1, 0.66, 1.5, Block(x, z, 5, 126));
        return Mix(soft, System.Math.Max(soft, cliff), wall);
    }

    /// <summary>Liegt hier eine Insel über dem Wasser? Für Auswertungen und Tests.</summary>
    public bool IsIsland(int x, int z) => IsSeaCountry(x, z) && ChainIn(FloorDiv(x, ChainCell), FloorDiv(z, ChainCell)) is { } chain
        && chain.Islands.Any(i => (x - i.X) * (x - i.X) + (z - i.Z) * (z - i.Z) < i.Radius * i.Radius * 2) && GroundWithoutLakes(x, z) is { Flooded: false };
}
