using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Ein Quarzgang: eine steile, dünne Platte im Gestein. (<see cref="Nx"/>, <see cref="Nz"/>) zeigt quer zum Gang, <see cref="Lean"/> ist
/// seine Neigung (Blöcke zur Seite je Block Höhe), die Maße sind halbe Längen.
/// </summary>
public readonly record struct QuartzSeam(int X, int Y, int Z, double Nx, double Nz, double Lean, double HalfLength, double HalfHeight, double HalfWidth, int Salt)
{
    /// <summary>So weit reicht der Gang höchstens nach der Seite.</summary>
    public int Reach => (int)System.Math.Ceiling(HalfLength + HalfHeight * System.Math.Abs(Lean) + HalfWidth + 3);
}

/// <summary>
/// Moderne, Gruppe „Glas und Gold“: Quarzgänge mit Gold in der Tiefe. Sie kommen ganz zuletzt und ersetzen nur gewöhnliches Gestein, mit eigenen
/// Zufallszahlen: Höhlen, Erze und Oberfläche bleiben Block für Block, wie sie waren. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Je Feld dieser Kantenlänge höchstens ein Gang, und in so vielen Feldern gibt es einen (mal Erzmenge der Welt).</summary>
    private const int SeamCell = 144;
    private const double SeamShare = 0.6;

    /// <summary>Quarzgänge erzeugen? Nur Tests schalten sie aus, um zu vergleichen, was sie verändern.</summary>
    public bool Seams { get; init; } = true;

    /// <summary>Zwischen diesen Höhen liegt die Mitte eines Gangs: tief unter dem Meer (<see cref="Sea"/>).</summary>
    public const int SeamLowest = 20, SeamHighest = Sea - 52;

    /// <summary>Goldnester je Gang, ihr Halbmesser in Blöcken und ihr Anteil an Golderz.</summary>
    private const int NestsMin = 2, NestsMax = 4;
    private const double NestRadius = 1.7, NestShare = 0.7;

    /// <summary>Quarzgänge, deren Mitte höchstens <paramref name="radius"/> Blöcke (je Achse) entfernt ist.</summary>
    public IEnumerable<QuartzSeam> SeamsNear(int x, int z, int radius)
    {
        for (int cz = FloorDiv(z - radius); cz <= FloorDiv(z + radius); cz++)
        for (int cx = FloorDiv(x - radius); cx <= FloorDiv(x + radius); cx++)
            if (SeamIn(cx, cz) is { } s && System.Math.Abs(s.X - x) <= radius && System.Math.Abs(s.Z - z) <= radius) yield return s;

        static int FloorDiv(int v) => (int)System.Math.Floor(v / (double)SeamCell);
    }

    /// <summary>Ein zweites, eigenes Gitter von Gängen (Auftrag „mehr Fundstellen“): in so vielen seiner Felder liegt einer, im ersten ändert sich nichts.</summary>
    private const double ExtraSeamShare = 0.3;

    /// <summary>Die zusätzlichen Gänge, deren Mitte höchstens <paramref name="radius"/> Blöcke (je Achse) entfernt ist.</summary>
    public IEnumerable<QuartzSeam> ExtraSeamsNear(int x, int z, int radius)
    {
        for (int cz = FloorDiv(z - radius); cz <= FloorDiv(z + radius); cz++)
        for (int cx = FloorDiv(x - radius); cx <= FloorDiv(x + radius); cx++)
            if (ExtraOres && SeamIn(cx, cz, 10, ExtraSeamShare) is { } s && System.Math.Abs(s.X - x) <= radius && System.Math.Abs(s.Z - z) <= radius) yield return s;

        static int FloorDiv(int v) => (int)System.Math.Floor(v / (double)SeamCell);
    }

    private QuartzSeam? SeamIn(int cx, int cz, int grid = 0, double share = SeamShare)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9101 + grid, cx, k, cz);
        if (Roll(0) >= share * Options.OreRate) return null;
        double turn = Roll(4) * System.Math.PI;
        return new QuartzSeam(cx * SeamCell + (int)(Roll(1) * SeamCell), SeamLowest + (int)(Roll(2) * (SeamHighest - SeamLowest)), cz * SeamCell + (int)(Roll(3) * SeamCell),
            System.Math.Cos(turn), System.Math.Sin(turn), (Roll(5) - 0.5) * 0.7, 12 + Roll(6) * 12, 8 + Roll(7) * 6, 0.75 + Roll(8) * 0.6, (int)(Hashing.Hash(Seed + 9102 + grid, cx, 0, cz) & 0xFFFFFF));
    }

    /// <summary>Quarz oder Golderz des Gangs an dieser Stelle, 0 außerhalb. Welches Gestein dort liegt, prüft der Aufrufer.</summary>
    public ushort SeamAt(in QuartzSeam s, int x, int y, int z)
    {
        if (!InSeam(s, x, y, z, out double along)) return BlockIds.Air;
        double dy = y - s.Y;
        if (Hashing.Unit(Seed + s.Salt, x, y, z) >= NestShare) return Glazing.QuartzVein;
        int nests = NestsMin + (s.Salt >> 4) % (NestsMax - NestsMin + 1);
        for (int k = 0; k < nests; k++)
        {
            double a = (Hashing.Unit(Seed + s.Salt, k, 1, 0) * 2 - 1) * s.HalfLength * 0.6 - along, h = (Hashing.Unit(Seed + s.Salt, k, 2, 0) * 2 - 1) * s.HalfHeight * 0.6 - dy;
            if (a * a + h * h < NestRadius * NestRadius) return Glazing.GoldVein;
        }
        return Glazing.QuartzVein;
    }

    /// <summary>Liegt diese Stelle im Gang? <paramref name="along"/>: wie weit längs von seiner Mitte.</summary>
    private static bool InSeam(in QuartzSeam s, int x, int y, int z, out double along)
    {
        double dx = x - s.X, dy = y - s.Y, dz = z - s.Z;
        along = dz * s.Nx - dx * s.Nz;
        double r = along * along / (s.HalfLength * s.HalfLength) + dy * dy / (s.HalfHeight * s.HalfHeight);
        if (r >= 1) return false;
        double phase = s.Salt % 628 / 100.0;
        double bend = System.Math.Sin(along * 0.23 + phase) * 1.1 + System.Math.Sin(dy * 0.31 + phase * 2) * 0.7; // der Gang schlängelt sich
        return System.Math.Abs(dx * s.Nx + dz * s.Nz - s.Lean * dy - bend) <= s.HalfWidth * (1.15 - 0.6 * r);
    }

    /// <summary>Weiter reicht kein Gang zur Seite (<see cref="QuartzSeam.Reach"/>).</summary>
    private const int MostSeamReach = 40;

    private void PlaceQuartz(Chunk chunk, int x0, int y0, int z0)
    {
        if (!Seams || y0 > SeamHighest + 14) return; // höher reicht kein Gang
        PlaceSeams(chunk, x0, y0, z0, SeamsNear(x0 + S / 2, z0 + S / 2, S / 2 + MostSeamReach));
    }

    private void PlaceExtraSeams(Chunk chunk, int x0, int y0, int z0)
    {
        if (!Seams || !ExtraOres || y0 > SeamHighest + 14) return;
        PlaceSeams(chunk, x0, y0, z0, ExtraSeamsNear(x0 + S / 2, z0 + S / 2, S / 2 + MostSeamReach));
    }

    private void PlaceSeams(Chunk chunk, int x0, int y0, int z0, IEnumerable<QuartzSeam> seams)
    {
        foreach (var s in seams)
        {
            int reach = s.Reach, high = (int)s.HalfHeight + 1;
            for (int y = System.Math.Max(y0, s.Y - high); y <= System.Math.Min(y0 + S - 1, s.Y + high); y++)
            for (int z = System.Math.Max(z0, s.Z - reach); z <= System.Math.Min(z0 + S - 1, s.Z + reach); z++)
            for (int x = System.Math.Max(x0, s.X - reach); x <= System.Math.Min(x0 + S - 1, s.X + reach); x++)
                if (SeamAt(s, x, y, z) is var id and not BlockIds.Air && BlockRegistry.IsRock(chunk.Get(x - x0, y - y0, z - z0)))
                    chunk.Set(x - x0, y - y0, z - z0, id);
        }
    }
}
