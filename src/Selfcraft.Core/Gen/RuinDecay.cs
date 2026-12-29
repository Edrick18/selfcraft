using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was die Zeit an einer Ruine tut, nachdem ihr Plan gebaut ist (deterministisch aus der Startzahl und der Stelle): Ein Teil der Bretter ist alt oder uralt
/// geworden (Vintage Story: alte Bretter gibt es nur in Ruinen), in den Winkeln hängen ein paar Spinnennetze, und ab der Kupferzeit stecken in den
/// Mauern verrostete Metallplatten (<see cref="Corroded"/>).
/// </summary>
internal static class RuinDecay
{
    private const double Aged = 0.65, VeryAged = 0.35;

    /// <summary>Höchstens so viele Netze und Metallplatten in einer Ruine.</summary>
    private const int MaxWebs = 6, MaxMetal = 4;

    internal static (BlockPos Pos, ushort Id)[] Of(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks, IReadOnlyList<StructureChest> chests,
        IReadOnlyList<StructureMarker> markers)
    {
        var changes = new List<(BlockPos, ushort)>();
        foreach (var (p, id) in blocks)
        {
            var (x, z) = plan.Local(p.X, p.Z); // gewürfelt wird im Plan: gedreht altert dasselbe Brett
            if (Trees.IsPlanks(id) && Hashing.Unit(plan.Seed + 977, x, p.Y, z) < Aged)
                changes.Add((p, Hashing.Unit(plan.Seed + 978, x, p.Y, z) < VeryAged ? JoineryIds.VeryAgedPlanks : JoineryIds.AgedPlanks));
        }
        changes.AddRange(Metal(plan, blocks, chests));
        changes.AddRange(Webs(plan, blocks, chests, markers));
        return [.. changes];
    }

    /// <summary>
    /// Ein bis vier Mauersteine sind Reste alter Metallverkleidung: ein voller Block mit einem vollen darunter und einer freien Seite, aber nie neben
    /// einer Truhe. Bis zur Bronzezeit ist es Kupferblech mit Grünspan, danach rostiges Eisen.
    /// </summary>
    private static IEnumerable<(BlockPos, ushort)> Metal(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks, IReadOnlyList<StructureChest> chests)
    {
        if (plan.Def.Epoch == Items.Epoch.Stone) return [];
        bool Wall(BlockPos p) => blocks.TryGetValue(p, out ushort id) && BlockRegistry.IsOpaque(id) && !Trees.IsLog(id)
            && id is not (BlockIds.Grass or BlockIds.Dirt or BlockIds.Sand or BlockIds.Gravel) && !Soil.IsDirt(id);
        bool Free(int x, int y, int z) => blocks.TryGetValue(new BlockPos(x, y, z), out ushort id) && id == BlockIds.Air;
        var spots = new List<(double Roll, BlockPos Pos)>();
        foreach (var (p, _) in blocks)
        {
            if (p.Y <= plan.GroundY || !Wall(p) || !Wall(new BlockPos(p.X, p.Y - 1, p.Z))) continue;
            if (!Free(p.X - 1, p.Y, p.Z) && !Free(p.X + 1, p.Y, p.Z) && !Free(p.X, p.Y, p.Z - 1) && !Free(p.X, p.Y, p.Z + 1)) continue;
            if (chests.Any(c => System.Math.Abs(c.Pos.X - p.X) + System.Math.Abs(c.Pos.Y - p.Y) + System.Math.Abs(c.Pos.Z - p.Z) <= 1)) continue;
            var (x, z) = plan.Local(p.X, p.Z);
            spots.Add((Hashing.Unit(plan.Seed + 981, x, p.Y, z), p));
        }
        int count = 1 + (int)(Hashing.Unit(plan.Seed + 982, 0, 0, 0) * MaxMetal);
        bool copper = plan.Def.Epoch <= Items.Epoch.Bronze;
        return spots.OrderBy(s => s.Roll).Take(count).Select((s, i) =>
            (s.Pos, Corroded.Block(copper ? Corroded.Copper : i % 2 == 0 ? Corroded.Plain : Corroded.Riveted)));
    }

    /// <summary>
    /// Netze in freie Winkel: Luft mit einer Decke darüber und einer Wand daneben, nicht am Boden. Die Stellen für Bewohner und neben Truhen bleiben frei.
    /// </summary>
    private static IEnumerable<(BlockPos, ushort)> Webs(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks, IReadOnlyList<StructureChest> chests,
        IReadOnlyList<StructureMarker> markers)
    {
        bool Full(int x, int y, int z) => blocks.TryGetValue(new BlockPos(x, y, z), out ushort id) && BlockRegistry.IsOpaque(id);
        bool Kept(BlockPos p) => markers.Any(m => m.Pos.X == p.X && m.Pos.Z == p.Z && p.Y >= m.Pos.Y && p.Y <= m.Pos.Y + 1)
            || chests.Any(c => System.Math.Abs(c.Pos.X - p.X) + System.Math.Abs(c.Pos.Y - p.Y) + System.Math.Abs(c.Pos.Z - p.Z) <= 1);
        var spots = new List<(double Roll, BlockPos Pos)>();
        foreach (var (p, id) in blocks)
        {
            if (id != BlockIds.Air || !Full(p.X, p.Y + 1, p.Z) || Full(p.X, p.Y - 1, p.Z)) continue;
            if (!Full(p.X - 1, p.Y, p.Z) && !Full(p.X + 1, p.Y, p.Z) && !Full(p.X, p.Y, p.Z - 1) && !Full(p.X, p.Y, p.Z + 1)) continue;
            var (x, z) = plan.Local(p.X, p.Z);
            if (!Kept(p)) spots.Add((Hashing.Unit(plan.Seed + 979, x, p.Y, z), p));
        }
        return spots.OrderBy(s => s.Roll).Take(System.Math.Min(MaxWebs, (spots.Count + 1) / 2)).Select(s => (s.Pos, JoineryIds.Cobweb));
    }
}
