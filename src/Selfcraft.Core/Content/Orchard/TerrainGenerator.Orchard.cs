using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Wilde Obstbäume (Paket Orchard), wie in Vintage Story selten in lichtem Wald und nur im Klima ihrer Sorte. Sie stehen nur auf Erde, nicht an Bauwerken, Höhlen und
/// großen Stämmen, und setzen Holz und Laub nur dorthin, wo Luft oder Kraut ist: Alles andere in der Welt bleibt Block für Block, wie es war
/// (<see cref="Orchards"/> aus ergibt dieselbe Welt ohne diese Bäume).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Ein wilder Obstbaum: seine Säule, die Höhe des Bodens darunter und die Sorte.</summary>
    public readonly record struct WildFruitTree(int X, int Ground, int Z, FruitKind Kind);

    /// <summary>Mit Obstbäumen; nur Tests stellen das ab, um die Welt ohne sie zu vergleichen.</summary>
    public bool Orchards { get; init; } = true;

    private const int OrchardCell = 32, OrchardSalt = 8700;

    /// <summary>So oft steht in einer Chunk-Säule ein Obstbaum gewürfelt (ob er dort wächst, sagt das Land), und so oft gleich ein zweiter.</summary>
    private const double OrchardChance = 0.1, SecondTree = 0.35;

    /// <summary>So weit vom Rand der Säule steht jeder Stamm mindestens: So berühren sich zwei Nachbarn nie.</summary>
    private const int OrchardEdge = 3;

    private readonly RecentCells<(int, int), WildFruitTree[]> _orchards = new();

    /// <summary>Die wilden Obstbäume, deren Stamm in dieser Chunk-Säule steht. Hängt nur von Startzahl und Koordinaten ab.</summary>
    public IReadOnlyList<WildFruitTree> FruitTreesIn(int cx, int cz) => _orchards.TryGet((cx, cz), out var trees) ? trees : _orchards.Keep((cx, cz), OrchardSpots(cx, cz));

    private WildFruitTree[] OrchardSpots(int cx, int cz)
    {
        double U(int roll) => Hashing.Unit(Seed + OrchardSalt, cx, roll, cz);
        if (U(0) >= OrchardChance) return MulberrySpot(cx, cz);
        var found = new List<WildFruitTree>(2);
        int count = U(1) < SecondTree ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            const int span = OrchardCell - 2 * OrchardEdge;
            int x = cx * OrchardCell + OrchardEdge + (int)(U(2 + 3 * i) * span), z = cz * OrchardCell + OrchardEdge + (int)(U(3 + 3 * i) * span);
            if (found.Any(t => System.Math.Abs(t.X - x) <= 5 && System.Math.Abs(t.Z - z) <= 5)) continue;
            if (FruitTreeSite(x, z, U(4 + 3 * i)) is { } tree) found.Add(tree);
        }
        return [.. found];
    }

    /// <summary>Ein wilder Maulbeerbaum (Paket Dyeing): eigener Wurf, damit die anderen Obstbäume stehen, wo sie standen. Nur in Säulen ohne sie.</summary>
    private WildFruitTree[] MulberrySpot(int cx, int cz)
    {
        double U(int roll) => Hashing.Unit(Seed + MulberrySalt, cx, roll, cz);
        if (U(0) >= MulberryChance) return [];
        const int span = OrchardCell - 2 * OrchardEdge;
        int x = cx * OrchardCell + OrchardEdge + (int)(U(1) * span), z = cz * OrchardCell + OrchardEdge + (int)(U(2) * span);
        return FruitTreeSite(x, z, 0, FruitTrees.Of(FruitKind.Mulberry)) is { } tree ? [tree] : [];
    }

    private const int MulberrySalt = 8740;

    /// <summary>So oft ist in einer Chunk-Säule ein Maulbeerbaum gewürfelt (vorläufig, Claude).</summary>
    private const double MulberryChance = 0.05;

    /// <summary>Kann auf dieser Säule ein Obstbaum stehen, und welcher (nach <paramref name="roll"/> unter denen, die das Klima mag; <paramref name="only"/>: nur diese Sorte)?</summary>
    private WildFruitTree? FruitTreeSite(int x, int z, double roll, FruitVariety? only = null)
    {
        var g = GroundAt(x, z);
        int h = g.Height;
        if (h < Sea + 3 || g.Flooded || g.Water > h || NearStart(x, z, StartClear)) return null;
        double forest = Forest01(x, z);
        if (forest < 0.3 || forest > 0.8) return null;
        double mean = MeanAt(x, z, h), rain = Rain(x, z, h) / 255;
        var likes = (only is null ? FruitTrees.Fruits : [only]).Where(v => mean >= v.MinTemperature && mean <= v.MaxTemperature && rain >= v.MinRain && rain <= v.MaxRain).ToList();
        if (likes.Count == 0) return null;
        int drop = DropAt(x, z, h);
        if (drop > 1 || IsBareRock(x, z, h, drop) || IsCaveMouth(x, z)) return null;
        var finished = FinishedGroundAt(x, z);
        if (finished.Height != h) return null;
        var (kind, top, _, _) = SurfaceOf(x, z, finished, drop);
        if (!Soil.CanPlant(top) || IsRedClay(x, z, finished, kind, top)) return null;
        if (_structures.PlansNear(x, z, 4).Count > 0 || TradeCampNear(x, z, 4) is not null || OverhangNear(x, z, 3) || DeadWoodAt(x, z)) return null;
        // nicht unter dem Dach eines großen Baums
        foreach (var (tx, tz, plan) in TreesIn(x - 7, z - 7, x + 7, z + 7))
        {
            double apart = System.Math.Max(3, RoomFor(plan) * 0.8);
            if ((tx - x) * (tx - x) + (tz - z) * (tz - z) <= apart * apart) return null;
        }
        foreach (var form in DetailsIn(x, z, x, z))
            if (form.Covers(x, z)) return null;
        return new WildFruitTree(x, h, z, likes[(int)(roll * likes.Count)].Kind);
    }

    /// <summary>Setzt, was von den Obstbäumen ringsum in diesen Chunk ragt.</summary>
    private bool ApplyOrchards(Chunk chunk)
    {
        if (!Orchards) return false;
        var o = chunk.Pos.Origin;
        bool placed = false;
        for (int cz = FloorDiv(o.Z - FruitShape.Reach, OrchardCell); cz <= FloorDiv(o.Z + S - 1 + FruitShape.Reach, OrchardCell); cz++)
        for (int cx = FloorDiv(o.X - FruitShape.Reach, OrchardCell); cx <= FloorDiv(o.X + S - 1 + FruitShape.Reach, OrchardCell); cx++)
            foreach (var tree in FruitTreesIn(cx, cz))
            {
                var root = new BlockPos(tree.X, tree.Ground + 1, tree.Z);
                if (root.Y + FruitShape.Height < o.Y || root.Y >= o.Y + S) continue;
                var dice = FruitShape.Dice(Seed, root);
                var wood = FruitShape.Plan(dice);
                var taken = new HashSet<(int, int, int)>(wood.Select(w => (w.Dx, w.Dy, w.Dz)));
                foreach (var w in wood)
                    placed |= Put(root.Offset(w.Dx, w.Dy, w.Dz), FruitTrees.Block(tree.Kind, w.Form), column: w.Dx == 0 && w.Dz == 0);
                foreach (var (dx, dy, dz) in FruitShape.Leaves(wood, dice, taken.Contains))
                    placed |= Put(root.Offset(dx, dy, dz), FruitTrees.Block(tree.Kind, FruitForm.Leaves), column: false);
            }
        return placed;

        // Der Stamm verdrängt auch Kraut an seiner Stelle, sonst hinge er in der Luft; alles andere braucht freien Platz
        bool Put(BlockPos at, ushort id, bool column)
        {
            int lx = at.X - o.X, ly = at.Y - o.Y, lz = at.Z - o.Z;
            if ((uint)lx >= S || (uint)ly >= S || (uint)lz >= S) return false;
            ushort old = chunk.Get(lx, ly, lz);
            if (old != BlockIds.Air && !(column && !BlockRegistry.IsSolid(old) && !BlockRegistry.IsLiquid(old) && !Trees.IsLeaves(old))) return false;
            chunk.Set(lx, ly, lz, id);
            return true;
        }
    }
}
