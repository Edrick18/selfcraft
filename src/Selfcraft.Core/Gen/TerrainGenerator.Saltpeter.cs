using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>Salpeter an einer Höhlenwand: eine Kruste, höchstens <paramref name="Radius"/> Blöcke um eine Stelle in einem Gang.</summary>
public readonly record struct SaltpeterPatch(int X, int Y, int Z, int Radius, int Salt);

/// <summary>
/// Salpeter blüht als weiße Kruste aus Höhlenwänden aus, vor allem in Kalkstein, Kreide und Sandstein. Wer eine Höhle begeht, sieht ihn; im
/// vollen Gestein gibt es keinen. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge der Maschen, von denen jede höchstens einen Fleck hat, und wie weit ein Fleck von seiner Mitte reicht.</summary>
    public const int SaltpeterCell = 76, SaltpeterReach = 10;

    /// <summary>So viele Blöcke der Wand werden in der Mitte eines Flecks zu Salpetergestein (Anteil).</summary>
    private const double SaltpeterShare = 0.8;

    private readonly RecentCells<(int X, int Z), SaltpeterPatch?> _saltpeter = new();

    /// <summary>Gestein, aus dem Salpeter ausblüht.</summary>
    public static bool BearsSaltpeter(ushort rock) => rock is BlockIds.Limestone or BlockIds.Sandstone or Rocks.Chalk;

    private SaltpeterPatch? SaltpeterAt(int cx, int cz) => _saltpeter.TryGet((cx, cz), out var patch) ? patch : _saltpeter.Keep((cx, cz), PlanSaltpeter(cx, cz));

    /// <summary>
    /// Eine Stelle in einem Gang der Masche, deren Fels passt. Wo es keinen passenden gibt (Schild, Vulkanland), hat jede vierte Masche trotzdem
    /// einen Fleck, damit niemand kilometerweit dafür laufen muss.
    /// </summary>
    private SaltpeterPatch? PlanSaltpeter(int cx, int cz)
    {
        var dice = new Dice(Hashing.Hash(Seed + 4021, cx, 0, cz));
        SaltpeterPatch? other = null;
        for (int n = 0; n < 5; n++)
        {
            double x = (cx + dice.Next()) * SaltpeterCell, z = (cz + dice.Next()) * SaltpeterCell, down = 10 + dice.Next() * 40;
            int height = GroundWithoutLakes((int)Floor(x), (int)Floor(z)).Height, radius = dice.Within(6, SaltpeterReach + 1), salt = dice.Within(0, 1 << 16);
            if (height <= Sea || height - down < 12 || NearestTunnel(new CaveSpot(x, height - down, z), 26) is not { } p || p.Y < 10) continue;
            int px = (int)Floor(p.X), py = (int)Floor(p.Y), pz = (int)Floor(p.Z);
            if (!Deep(px, py, pz, TunnelRoof + 2)) continue;
            var patch = new SaltpeterPatch(px, py, pz, radius, salt);
            if (BearsSaltpeter(ColumnAt(px, pz, height).At(py, out _))) return patch;
            other ??= patch;
        }
        return (cx & 1) == 0 && (cz & 1) == 0 ? other : null;
    }

    /// <summary>Flecken Salpeter, die bis <paramref name="range"/> Blöcke an (x, z) heranreichen können.</summary>
    public IEnumerable<SaltpeterPatch> SaltpeterNear(int x, int z, int range)
    {
        int far = range + SaltpeterReach + 26; // so weit liegt der Gang höchstens neben der gewürfelten Stelle
        for (int cz = FloorDiv(z - far, SaltpeterCell); cz <= FloorDiv(z + far, SaltpeterCell); cz++)
        for (int cx = FloorDiv(x - far, SaltpeterCell); cx <= FloorDiv(x + far, SaltpeterCell); cx++)
            if (SaltpeterAt(cx, cz) is { } p && Abs(p.X - x) <= range + p.Radius && Abs(p.Z - z) <= range + p.Radius) yield return p;
    }

    /// <summary>Setzt die Krusten eines Chunks, nachdem die Höhlen fertig sind: nur Fels, der an Luft grenzt.</summary>
    private void PlaceSaltpeter(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, CaveFields caves)
    {
        foreach (var p in SaltpeterNear(x0 + S / 2, z0 + S / 2, S / 2))
        {
            if (p.Y + p.Radius < y0 || p.Y - p.Radius >= y0 + S) continue;
            bool any = BearsSaltpeter(HostAt(p));
            for (int lz = Max(0, p.Z - p.Radius - z0); lz <= Min(S - 1, p.Z + p.Radius - z0); lz++)
            for (int lx = Max(0, p.X - p.Radius - x0); lx <= Min(S - 1, p.X + p.Radius - x0); lx++)
            {
                double dx = x0 + lx - p.X, dz = z0 + lz - p.Z, flat = dx * dx + dz * dz;
                if (flat >= p.Radius * p.Radius) continue;
                for (int ly = Max(0, p.Y - p.Radius - y0); ly <= Min(S - 1, p.Y + p.Radius - y0); ly++)
                {
                    int y = y0 + ly, dy = y - p.Y;
                    double edge = Sqrt(flat + dy * dy) / p.Radius;
                    if (edge >= 1 || Hashing.Unit(Seed + p.Salt, x0 + lx, y, z0 + lz) >= SaltpeterShare * Min(1, 2.2 * (1 - edge))) continue;
                    ushort rock = chunk.Get(lx, ly, lz);
                    // Im passenden Fels bleiben andere Bänke frei; ein Fleck im falschen nimmt jeden
                    if (!(any ? BearsSaltpeter(rock) : BlockRegistry.IsRock(rock)) || !AtAir(ground, caves, lx, ly + CaveFields.Margin, lz)) continue;
                    chunk.Set(lx, ly, lz, BlockIds.SaltpeterOre);
                }
            }
        }
    }

    /// <summary>Grenzt dieser Block des Chunks (<paramref name="k"/> zählt in den Höhlenfeldern) seitlich oder nach unten an Höhlenluft?</summary>
    private static bool AtAir(in GroundPatch ground, CaveFields caves, int lx, int k, int lz)
    {
        return Air(ground, caves, lx, k - 1, lz) || Air(ground, caves, lx - 1, k, lz) || Air(ground, caves, lx + 1, k, lz)
            || Air(ground, caves, lx, k, lz - 1) || Air(ground, caves, lx, k, lz + 1); // nicht auf dem Boden: dort läge er im Weg

        static bool Air(in GroundPatch ground, CaveFields caves, int x, int k, int z)
        {
            if ((uint)x >= S || (uint)z >= S || caves.Kind[CaveFields.At(x, k, z)] != Hollow.Air) return false;
            int water = ground[x, z].Water;
            return water <= Sea || caves.Bottom + k <= water - LakeSeal; // darüber bleibt am See Fels stehen (GenerateTerrain)
        }
    }

    private ushort HostAt(in SaltpeterPatch p) => ColumnAt(p.X, p.Z, GroundWithoutLakes(p.X, p.Z).Height).At(p.Y, out _);
}
