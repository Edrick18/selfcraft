using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was die Zeit an einer Ruine tut, nachdem ihr Plan gebaut ist (deterministisch aus der Startzahl und der Stelle): Ein Teil der Bretter ist alt oder uralt
/// geworden (Vintage Story: alte Bretter gibt es nur in Ruinen), und in den Winkeln hängen ein paar Spinnennetze.
/// </summary>
internal static class RuinDecay
{
    private const double Aged = 0.65, VeryAged = 0.35;

    /// <summary>Höchstens so viele Netze in einer Ruine.</summary>
    private const int MaxWebs = 6;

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
        changes.AddRange(Webs(plan, blocks, chests, markers));
        return [.. changes];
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
