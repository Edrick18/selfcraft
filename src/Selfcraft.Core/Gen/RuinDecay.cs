using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was die Zeit an einer Ruine tut, nachdem ihr Plan gebaut ist (deterministisch aus der Startzahl und der Stelle): Ein Teil der Bretter ist alt oder uralt, ab der Bronzezeit sind es auch
/// die Leitern (Vintage Story: alte Bretter gibt es nur in Ruinen), von den Mauern ab der Bronzezeit sind Quader übrig, verwittert oder
/// gerissen, der Boden ist zertrampelt und der Kies voll Erde, in den Winkeln hängen ein paar Spinnennetze, und ab der Kupferzeit stecken in den
/// Mauern verrostete Metallplatten (<see cref="Corroded"/>).
/// </summary>
internal static class RuinDecay
{
    private const double Aged = 0.65, VeryAged = 0.35;

    /// <summary>Anteil des Mauersteins, der noch ein behauener Quader ist, davon gerissene; und der Boden daraus, der einmal poliert war.</summary>
    private const double Dressed = 0.34, Broken = 0.16, Floor = 0.45;

    /// <summary>Anteil des Kieses, der voll Erde ist, der offenen Erde, die zertrampelt ist, und der Erde darunter und in Grabhügeln, in der Knochen liegen.</summary>
    private const double Dirty = 0.7, Trampled = 0.55, Bony = 0.3;

    /// <summary>In diesem Anteil der gemauerten Ruinen sitzen ein bis so viele Schädelsteine in den Wänden.</summary>
    private const double SkullShare = 0.35;

    private const int MaxSkulls = 3;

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
                changes.Add((p, OldPlank(plan, x, p.Y, z)));
            else if (plan.Def.Epoch >= Items.Epoch.Bronze && Ladders.Is(id) && Ladders.KindOf(id) == LadderKind.Stick
                     && OldWood(Ladders.Make(LadderKind.Wood, Ladders.Facing(id)), plan.Seed, x, z) is var ladder && WoodVariants.Of(ladder) > 0)
                changes.Add((p, ladder));
        }
        changes.AddRange(Ground(plan, blocks));
        changes.AddRange(Stones(plan, blocks));
        if (!plan.Def.Calm)
        {
            changes.AddRange(Skulls(plan, blocks));
            changes.AddRange(Metal(plan, blocks, chests));
        }
        changes.AddRange(Webs(plan, blocks, chests, markers));
        return [.. changes];
    }

    /// <summary>Eine Leiter aus Holz, wie sie nach langer Zeit aussieht: meistens alt oder uralt, übereinander immer gleich.</summary>
    internal static ushort OldWood(ushort id, long seed, int x, int z)
    {
        double age = Hashing.Unit(seed + 995, x, 0, z);
        return age < Aged ? WoodVariants.In(id, age < VeryAged * Aged ? WoodVariants.VeryAged : WoodVariants.Aged) : id;
    }

    /// <summary>
    /// Alte Bretter, meistens gewöhnliche; in jeder sechsten Ruine war es Akazie, in jeder achten Ebenholz (davon ist ein Teil morsch), dort ist dann jedes
    /// dritte Brett daraus.
    /// </summary>
    private static ushort OldPlank(StructurePlan plan, int x, int y, int z)
    {
        double kind = Hashing.Unit(plan.Seed + 991, 0, 0, 0), age = Hashing.Unit(plan.Seed + 978, x, y, z);
        if (kind < 1 / 6.0 + 1 / 8.0 && Hashing.Unit(plan.Seed + 992, x, y, z) < 0.34)
            return kind < 1 / 6.0 ? MoreWoods.OldAcacia : age < 0.4 ? MoreWoods.RottenEbony : MoreWoods.OldEbony;
        return age < VeryAged ? JoineryIds.VeryAgedPlanks : JoineryIds.AgedPlanks;
    }

    /// <summary>
    /// Der Boden: Kies ist schmutzig, in Senken und Kellern schlammig; auf offener Erde sind Generationen gelaufen, darunter und in aufgeschütteten Hügeln
    /// liegen Knochen. Die Sorte des Kieses wechselt in Flecken von vier Blöcken, nicht von Stein zu Stein.
    /// </summary>
    private static IEnumerable<(BlockPos, ushort)> Ground(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks)
    {
        foreach (var (p, id) in blocks)
        {
            if (id != BlockIds.Gravel && id != BlockIds.Dirt) continue;
            var (x, z) = plan.Local(p.X, p.Z);
            double roll = Hashing.Unit(plan.Seed + 983, x, p.Y, z);
            bool open = !blocks.TryGetValue(new BlockPos(p.X, p.Y + 1, p.Z), out ushort above) || !BlockRegistry.IsOpaque(above);
            if (id == BlockIds.Gravel)
            {
                if (roll >= Dirty) continue;
                double wet = Hashing.Unit(plan.Seed + 984, x >> 2, 0, z >> 2), type = Hashing.Unit(plan.Seed + 985, x >> 1, p.Y, z >> 1);
                yield return (p, p.Y < plan.GroundY && open ? MoreEarth.SludgyGravel
                    : MoreEarth.Dirty(wet < 0.4 ? 0 : wet < 0.75 ? 1 : wet < 0.93 ? 2 : 3, type < 0.3 ? MoreEarth.Cracked : type < 0.7 ? MoreEarth.Plain : MoreEarth.Stony));
            }
            else if (!plan.Def.Calm && (p.Y > plan.GroundY ? roll < Bony * 2 : !open && roll < Bony)) yield return (p, MoreEarth.BonySoil);
            else if (open && p.Y <= plan.GroundY && roll < Trampled) yield return (p, MoreEarth.TrampledEarth);
        }
    }

    /// <summary>
    /// Vintage Story baut seine Ruinen vor allem aus alten Quadern: Ab der Bronzezeit ist ein Teil des Mauersteins behauen, je Fleck von zwei Blöcken dieselbe
    /// Sorte; wo man darauf läuft, liegt manchmal stumpf gewordener polierter Stein.
    /// </summary>
    private static IEnumerable<(BlockPos, ushort)> Stones(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks)
    {
        if (plan.Def.Epoch < Items.Epoch.Bronze) yield break;
        foreach (var (p, id) in blocks)
        {
            int rock = System.Array.IndexOf(Masonry.Rocks, id);
            if (rock < 0 || rock >= StoneWalls.Worked) continue;
            var (x, z) = plan.Local(p.X, p.Z);
            bool walked = blocks.TryGetValue(new BlockPos(p.X, p.Y + 1, p.Z), out ushort above) && above == BlockIds.Air
                && blocks.TryGetValue(new BlockPos(p.X, p.Y + 2, p.Z), out ushort over) && over == BlockIds.Air && p.Y <= plan.GroundY;
            double roll = Hashing.Unit(plan.Seed + 986, x >> 1, p.Y, z >> 1), kind = Hashing.Unit(plan.Seed + 987, x, p.Y, z);
            if (walked && roll < Floor) yield return (p, StoneWalls.AgedPolished(rock));
            else if (!walked && roll < Dressed) yield return (p, kind < Broken ? StoneWalls.Cracked(rock) : StoneWalls.Aged(rock));
        }
    }

    /// <summary>In manche Mauern hat jemand Schädel gesetzt: in Augenhöhe, mit einer freien Seite, aus dem Gestein der Wand, sonst aus Granit.</summary>
    private static IEnumerable<(BlockPos, ushort)> Skulls(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks)
    {
        if (Hashing.Unit(plan.Seed + 988, 0, 0, 0) >= SkullShare) return [];
        bool Free(int x, int y, int z) => blocks.TryGetValue(new BlockPos(x, y, z), out ushort id) && id == BlockIds.Air;
        var spots = new List<(double Roll, BlockPos Pos, ushort Skull)>();
        foreach (var (p, id) in blocks)
        {
            bool wall = id == BlockIds.DryStoneWall || BlockRegistry.IsRock(id);
            if (!wall || !blocks.TryGetValue(new BlockPos(p.X, p.Y - 1, p.Z), out ushort below) || !BlockRegistry.IsOpaque(below)) continue;
            if (!Free(p.X - 1, p.Y, p.Z) && !Free(p.X + 1, p.Y, p.Z) && !Free(p.X, p.Y, p.Z - 1) && !Free(p.X, p.Y, p.Z + 1)) continue;
            var (x, z) = plan.Local(p.X, p.Z);
            int k = System.Array.FindIndex(MoreEarth.SkullRocks, r => StoneWalls.Kinds[r] == id);
            spots.Add((Hashing.Unit(plan.Seed + 989, x, p.Y, z), p, MoreEarth.Skull(System.Math.Max(0, k))));
        }
        int count = 1 + (int)(Hashing.Unit(plan.Seed + 990, 0, 0, 0) * MaxSkulls);
        return spots.OrderBy(s => s.Roll).Take(count).Select(s => (s.Pos, s.Skull));
    }

    /// <summary>
    /// Ein bis vier Mauersteine sind Reste alter Metallverkleidung: ein voller Block mit einem vollen darunter und einer freien Seite, aber nie neben
    /// einer Truhe. Bis zur Bronzezeit ist es Kupferblech mit Grünspan, danach rostiges Eisen.
    /// </summary>
    private static IEnumerable<(BlockPos, ushort)> Metal(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks, IReadOnlyList<StructureChest> chests)
    {
        if (plan.Def.Epoch == Items.Epoch.Stone) return [];
        bool Wall(BlockPos p) => blocks.TryGetValue(p, out ushort id) && BlockRegistry.IsOpaque(id) && !Trees.IsLog(id)
            && id is not (BlockIds.Grass or BlockIds.Dirt) && !Falling.IsLoose(id) && !Soil.IsDirt(id);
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
