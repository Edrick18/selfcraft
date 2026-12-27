using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Orchard;

/// <summary>Ein Holzblock eines Baums, relativ zur Wurzel. <paramref name="Parent"/> ist die Stelle in derselben Liste, an der er hängt; −1: an der Wurzel oder (Edelreis) am Baum darunter.</summary>
public readonly record struct FruitWood(int Dx, int Dy, int Dz, FruitForm Form, int Parent);

/// <summary>
/// Die Gestalt eines Obstbaums, gerechnet nur aus seiner Zahl: Stamm von zwei bis drei Blöcken, darauf ein Ast nach oben und drei bis vier Äste zu den Seiten, je ein oder
/// zwei Blöcke lang. Das Laub hängt an den Spitzen. Höchstens sechs Blöcke hoch und fünf breit. Ein junger Baum ist der Anfang derselben Liste.
/// </summary>
public static class FruitShape
{
    /// <summary>So weit reicht ein Baum von der Wurzel zur Seite und nach oben.</summary>
    public const int Reach = 2, Height = 5;

    public static ulong Dice(long seed, BlockPos root) => Hashing.Hash(seed + 9021, root.X, root.Y, root.Z);

    private static double Roll(ulong dice, int k) => Hashing.Unit((long)dice, k, 17, 3);

    private static readonly (int X, int Z)[] Sides = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    /// <summary>Alle Holzblöcke des ausgewachsenen Baums, in der Reihenfolge, in der sie wachsen; jeder hängt an einem früheren.</summary>
    public static FruitWood[] Plan(ulong dice)
    {
        int trunk = Roll(dice, 0) < 0.5 ? 2 : 3;
        var list = new List<FruitWood>();
        for (int y = 0; y < trunk; y++) list.Add(new(0, y, 0, FruitForm.Trunk, y - 1));
        list.Add(new(0, trunk, 0, FruitForm.Up, trunk - 1));
        int count = Roll(dice, 1) < 0.5 ? 3 : 4, turn = (int)(Roll(dice, 2) * 4);
        var ends = new List<(int Index, int X, int Z, int Y)>();
        for (int i = 0; i < count; i++)
        {
            var (dx, dz) = Sides[(turn + i) % 4];
            int y = i % 2 == 0 ? trunk - 1 : trunk; // abwechselnd auf Höhe des obersten Stamms und darüber
            var form = dx != 0 ? FruitForm.AlongX : FruitForm.AlongZ;
            list.Add(new(dx, y, dz, form, y == trunk ? trunk : trunk - 1));
            ends.Add((list.Count - 1, dx, dz, y));
        }
        // einige Äste werden noch länger: hinaus, oder ein Stück hinauf
        for (int i = 0; i < ends.Count; i++)
        {
            if (Roll(dice, 10 + i) >= 0.6) continue;
            var (index, x, z, y) = ends[i];
            var (nx, ny, nz) = Roll(dice, 20 + i) < 0.7 ? (x * 2, y, z * 2) : (x, y + 1, z);
            if (list.Any(w => w.Dx == nx && w.Dy == ny && w.Dz == nz)) continue;
            list.Add(new(nx, ny, nz, ny != y ? FruitForm.Up : x != 0 ? FruitForm.AlongX : FruitForm.AlongZ, index));
        }
        return [.. list];
    }

    /// <summary>
    /// Wo das Laub dieser Holzblöcke hängt: über und seitlich jeder Spitze, über jedem Ast; ein junger Baum trägt es oben auf dem Stamm. <paramref name="taken"/>: was schon
    /// Holz oder Laub eines anderen Asts ist.
    /// </summary>
    public static List<(int X, int Y, int Z)> Leaves(IReadOnlyList<FruitWood> wood, ulong dice, Func<(int X, int Y, int Z), bool> taken)
    {
        var parent = new bool[wood.Count];
        foreach (var w in wood)
            if (w.Parent >= 0 && w.Parent < wood.Count) parent[w.Parent] = true;
        var seen = new HashSet<(int, int, int)>();
        var list = new List<(int, int, int)>();
        void Add(int x, int y, int z)
        {
            if (System.Math.Abs(x) > Reach || System.Math.Abs(z) > Reach || y < 1 || y > Height) return;
            if (wood.Any(w => w.Dx == x && w.Dy == y && w.Dz == z) || taken((x, y, z)) || !seen.Add((x, y, z))) return;
            list.Add((x, y, z));
        }
        bool onlyTrunk = wood.All(w => w.Form is FruitForm.Trunk or FruitForm.Cutting);
        for (int i = 0; i < wood.Count; i++)
        {
            var w = wood[i];
            bool tip = !parent[i];
            switch (w.Form)
            {
                case FruitForm.Trunk or FruitForm.Cutting:
                    if (onlyTrunk && tip) Add(w.Dx, w.Dy + 1, w.Dz);
                    break;
                case FruitForm.Up:
                    Add(w.Dx, w.Dy + 1, w.Dz);
                    foreach (var (sx, sz) in Sides) Add(w.Dx + sx, w.Dy, w.Dz + sz);
                    break;
                default:
                    Add(w.Dx, w.Dy + 1, w.Dz);
                    if (!tip) break;
                    bool alongX = w.Form is FruitForm.AlongX or FruitForm.GraftX;
                    int skip = Roll(dice, 40 + i) < 0.4 ? (Roll(dice, 60 + i) < 0.5 ? 1 : -1) : 0; // hier und da fehlt eine Seite
                    foreach (int side in (ReadOnlySpan<int>)[1, -1])
                        if (side != skip) Add(w.Dx + (alongX ? 0 : side), w.Dy, w.Dz + (alongX ? side : 0));
                    Add(w.Dx + System.Math.Sign(w.Dx) * (alongX ? 1 : 0), w.Dy, w.Dz + System.Math.Sign(w.Dz) * (alongX ? 0 : 1));
                    break;
            }
        }
        return list;
    }
}
