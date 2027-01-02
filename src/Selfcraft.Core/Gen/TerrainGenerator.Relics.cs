using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

// Paket Relics: Fundschichten mit Fossilien im Schichtgestein. Ein Skelett liegt Teil neben Teil im Fels, Muscheln und Abdrücke liegen in Nestern; über flachen
// Schichten schaut ein Felsbuckel mit einer Versteinerung aus dem Boden. Wracks und Tempel stehen in RelicSites.
public sealed partial class TerrainGenerator
{
    /// <summary>Für den Vergleich in Tests abschaltbar: Wracks, Tempel und Fossilien.</summary>
    public bool Relics { get; init; } = true;

    /// <summary>Kantenlänge der Zellen und Anteil der Zellen, in denen nach einer Fundschicht gesucht wird.</summary>
    public const int FossilCell = 48;
    public const double FossilShare = 0.72;

    /// <summary>So tief liegt eine Schicht höchstens unter dem Boden; ein Drittel liegt flacher als <see cref="FossilShallow"/> und verrät sich oben.</summary>
    public const int FossilDepth = 34, FossilShallow = 6;

    private const int FossilMargin = 7, FossilSalt = 0x4F55;

    /// <summary>Eine Fundschicht: die Stücke im Fels und der Felsbuckel darüber (leer, wenn nichts hinausschaut).</summary>
    public sealed record FossilBed(int X, int Y, int Z, FossilFamily Family, IReadOnlyList<(BlockPos Pos, ushort Piece)> Pieces, IReadOnlyList<(BlockPos Pos, ushort Block)> Outcrop);

    private readonly ConcurrentDictionary<(int, int), Lazy<FossilBed?>> _fossilBeds = new();

    public FossilBed? FossilBedOf(int cx, int cz) => _fossilBeds.GetOrAdd((cx, cz), k => new Lazy<FossilBed?>(() => ComputeFossils(k.Item1, k.Item2))).Value;

    /// <summary>Das Stück, das an dieser Stelle in einer Fundschicht liegt, oder null.</summary>
    public ushort? FossilAt(BlockPos pos)
    {
        if (!Relics || MeanTemperature is null || FossilBedOf(FloorDiv(pos.X, FossilCell), FloorDiv(pos.Z, FossilCell)) is not { } bed) return null;
        foreach (var (at, piece) in bed.Pieces)
            if (at == pos) return piece;
        return null;
    }

    /// <summary>Friert das Meer an dieser Stelle zu?</summary>
    public bool SeaFreezes(int x, int z) => GroundWithoutLakes(x, z) is { Flooded: true } g && Frozen(x, z, g.Height, g.Water);

    private FossilBed? ComputeFossils(int cx, int cz)
    {
        double U(int k) => Hashing.Unit(Seed + FossilSalt, cx, k, cz);
        if (U(0) >= FossilShare) return null;
        int room = FossilCell - 2 * FossilMargin, x = cx * FossilCell + FossilMargin + (int)(U(1) * room), z = cz * FossilCell + FossilMargin + (int)(U(2) * room);
        if (!InWorld(x, z)) return null;
        var g = GroundWithoutLakes(x, z);
        bool shallow = U(3) < 0.34;
        int y = g.Height - (shallow ? 3 + (int)(U(4) * (FossilShallow - 2)) : FossilShallow + (int)(U(4) * (FossilDepth - FossilShallow)));
        if (y < 12 || System.Array.IndexOf(RelicIds.Hosts, ColumnAt(x, z, g.Height).At(y, out _)) < 0) return null;
        var pieces = new List<(BlockPos, ushort)>();
        double kind = U(5);
        var family = kind < 0.45 ? FossilFamily.Bone : kind < 0.75 ? FossilFamily.Shell : FossilFamily.Print;
        if (family == FossilFamily.Bone)
        {
            var beast = Fossils.Beasts[(int)(U(6) * Fossils.Beasts.Length)];
            var (dx, dz) = Fossils.Step(beast, (int)(U(7) * 4));
            for (int i = 0; i < beast.Count; i++)
                if (U(20 + i) < 0.85) pieces.Add((new BlockPos(x + dx * (i - beast.Count / 2), y - (U(30 + i) < 0.25 ? 1 : 0), z + dz * (i - beast.Count / 2)), RelicIds.PartId(beast.First + i)));
        }
        else
            for (int i = 0; i < 3 + (int)(U(8) * 5); i++)
            {
                var at = new BlockPos(x + (int)(U(40 + i) * 7) - 3, y + (family == FossilFamily.Shell ? (int)(U(50 + i) * 3) - 1 : 0), z + (int)(U(60 + i) * 7) - 3);
                int from = family == FossilFamily.Shell ? 0 : Fossils.ShellKinds, many = family == FossilFamily.Shell ? Fossils.ShellKinds : RelicIds.WallKinds - Fossils.ShellKinds;
                if (!pieces.Any(p => p.Item1 == at)) pieces.Add((at, RelicIds.WallOf(from + (int)(U(70 + i) * many))));
            }
        if (pieces.Count == 0) return null;
        return new FossilBed(x, y, z, family, pieces, shallow ? Outcrop(x, y, z, g, U, pieces) : []);
    }

    /// <summary>Felsbuckel aus dem Gestein der Schicht, oben darauf eine Muschel: das Zeichen, hier zu graben. Nur auf trockenem, freiem Boden.</summary>
    private List<(BlockPos, ushort)> Outcrop(int x, int y, int z, Ground g, Func<int, double> u, List<(BlockPos, ushort)> pieces)
    {
        var hill = new List<(BlockPos, ushort)>();
        if (g.Flooded || g.Height <= Sea + 1 || IsRiver(x, z) || LakesNear(x, z, 6).Count > 0 || _structures.PlansNear(x, z, 6).Count > 0 || NearStart(x, z, 12)) return hill;
        ushort rock = ColumnAt(x, z, g.Height).At(y, out _);
        int host = System.Array.IndexOf(RelicIds.Hosts, rock);
        for (int i = 0; i < 5; i++)
        {
            var (dx, dz) = i switch { 0 => (0, 0), 1 => (1, 0), 2 => (0, 1), 3 => (-1, 0), _ => (0, -1) };
            if (i > 1 && u(80 + i) < 0.4) continue;
            int h = GroundWithoutLakes(x + dx, z + dz).Height;
            if (System.Math.Abs(h - g.Height) > 1) continue;
            hill.Add((new BlockPos(x + dx, h, z + dz), rock));
            if (i > 1 && u(90 + i) < 0.5) continue;
            var top = new BlockPos(x + dx, h + 1, z + dz);
            bool fossil = i == 0;
            hill.Add((top, fossil ? RelicIds.FossilId(host, FossilFamily.Shell, FossilStage.Buried) : rock));
            if (fossil) pieces.Add((top, RelicIds.WallOf((int)(u(99) * Fossils.ShellKinds))));
        }
        return hill;
    }

    /// <summary>
    /// Was man von einem Bauwerk von weitem sieht: Das Fernland kennt nur ganze Blöcke, darum fällt Schmales weg (Säulentrommeln, Rahen), ebenso alles unter dem
    /// Meeresspiegel.
    /// </summary>
    private static IReadOnlyDictionary<BlockPos, ushort> FarBlocksOf(StructurePlan plan)
    {
        var built = plan.RunFully();
        if (built.Shapes.Count == 0) return built.Blocks;
        bool ship = ShipWrecks.Is(plan.Def.Key);
        return built.Blocks.Where(b => (!ship || b.Key.Y > Sea) && (!built.Shapes.TryGetValue(b.Key, out var shape) || Chiseled.Count(shape.Bits) * 2 >= Chiseled.Cells)).ToDictionary(b => b.Key, b => b.Value);
    }

    private bool ApplyRelics(Chunk chunk)
    {
        if (!Relics || Distant || MeanTemperature is null) return false;
        var o = chunk.Pos.Origin;
        bool placed = false;
        for (int cz = FloorDiv(o.Z, FossilCell); cz <= FloorDiv(o.Z + S - 1, FossilCell); cz++)
        for (int cx = FloorDiv(o.X, FossilCell); cx <= FloorDiv(o.X + S - 1, FossilCell); cx++)
        {
            if (FossilBedOf(cx, cz) is not { } bed || bed.Y > o.Y + S + 2 && bed.Outcrop.Count == 0) continue;
            foreach (var (pos, piece) in bed.Pieces) // nur wo wirklich dieses Gestein ansteht: Höhlen, Erz und Bauten bleiben
            {
                int lx = pos.X - o.X, ly = pos.Y - o.Y, lz = pos.Z - o.Z;
                if ((uint)lx >= S || (uint)ly >= S || (uint)lz >= S) continue;
                int host = System.Array.IndexOf(RelicIds.Hosts, chunk.Get(lx, ly, lz));
                if (host < 0) continue;
                chunk.Set(lx, ly, lz, RelicIds.FossilId(host, Fossils.FamilyOf(piece), FossilStage.Buried));
                placed = true;
            }
            foreach (var (pos, id) in bed.Outcrop)
            {
                int lx = pos.X - o.X, ly = pos.Y - o.Y, lz = pos.Z - o.Z;
                if ((uint)lx >= S || (uint)ly >= S || (uint)lz >= S) continue;
                ushort there = chunk.Get(lx, ly, lz);
                if (there != BlockIds.Air && !BlockRegistry.Get(there).Replaceable && !Soil.IsGrass(there) && BlockRegistry.Get(there).Material is not (BlockMaterial.Soil or BlockMaterial.Plant)) continue;
                chunk.Set(lx, ly, lz, id);
                placed = true;
            }
        }
        return placed;
    }
}
