namespace Selfcraft.Core.Gen;

/// <summary>
/// Felsnadeln (<see cref="LandformKind.Needles"/>, Vorbild: „needledflatlands“ und „mediumlandpillars“ aus Vintage Story): Gruppen hoher, schmaler Türme auf flachem Land,
/// zwischen denen man hindurchgeht. Anders als die Karsttürme (<see cref="KarstHeight"/>) sind sie nur drei bis elf Blöcke breit, oben kahl und stehen dicht beisammen.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Höhe des Landes um die Nadeln über dem Meer, Höhe der Nadeln (mindestens, dazu bis) und das Raster, in dem sie stehen.</summary>
    public const double NeedleFloor = 13, NeedleRise = 20, NeedleSpread = 42;
    public const int NeedleCell = 19;

    private double NeedlesHeight(int x, int z, double common, double w)
    {
        var (fx, fz) = Tousled(x, z);
        double floor = Mix(common, Sea + NeedleFloor + _form.At(fx, fz, 210, 130) * 4 + _form.At(fx, fz, 60, 131) * 1.2, w);
        double group = SmoothStep(0.02, 0.3, _form.At(x, z, 150, 132) + 0.1) * SmoothStep(0.25, 0.9, w); // dazwischen offenes Land
        if (group <= 0) return floor;
        double wx = x + _form.At(x, z, 13, 133) * 1.7 + _form.At(x, z, 5.5, 134) * 0.6, wz = z + _form.At(x, z, 13, 135) * 1.7 + _form.At(x, z, 5.5, 136) * 0.6;
        int cx = (int)System.Math.Floor(wx / NeedleCell), cz = (int)System.Math.Floor(wz / NeedleCell);
        double best = 0;
        for (int i = 0; i < 9; i++)
        {
            int ix = cx + i % 3 - 1, iz = cz + i / 3 - 1;
            ulong h = Hashing.Hash(Seed + 2005, ix, 0, iz);
            if ((h & 0xFFF) / 4096.0 >= 0.66) continue;
            double R(int shift) => ((h >> shift) & 0xFFF) / 4096.0;
            double dx = wx - (ix + 0.22 + R(12) * 0.56) * NeedleCell, dz = wz - (iz + 0.22 + R(24) * 0.56) * NeedleCell;
            double size = R(36), r = 1.7 + size * size * 3.6, q = (dx * dx + dz * dz) / (r * r);
            if (q >= 4) continue;
            q = System.Math.Sqrt(q);
            // die dicken sind im Mittel höher; oben laufen sie schmal zu, unten liegt ein Kragen aus Schutt
            double top = (NeedleRise + (0.35 * size + 0.65 * R(48)) * NeedleSpread) * (0.35 + 0.65 * group);
            double part = q < 1 ? 0.13 + 0.87 * System.Math.Pow(1 - q * q * q * q, 0.75) : 0.13 * (2 - q) * (2 - q);
            best = System.Math.Max(best, part * top);
        }
        return floor + best;
    }

    /// <summary>Steht im Umkreis eine Felsnadel oder ihre Gruppe? Bauwerke und der Startplatz halten sich fern.</summary>
    public bool NeedlesAt(int x, int z) => LandformAt(x, z) is { Kind: LandformKind.Needles, Weight: > 0.3 };
}
