using System.Collections.Concurrent;
using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Ein Baum von oben: welche Säulen seine Krone deckt und wie hoch sie dort reicht. Für Land in der Ferne, wo nicht jeder Baum einzeln gebaut wird: Aus jeder
/// Art und Größe gibt es einige Umrisse, je Baum einen davon.
/// </summary>
public sealed class TreeOutline
{
    /// <summary>Eine Säule: Lage zum Stammfuß, oberster Block über dem Boden (1 = gleich darauf) und seine Kennung.</summary>
    public readonly record struct Column(sbyte Dx, sbyte Dz, byte Top, ushort Block);

    private const int Sizes = 16, Dices = 8;

    private static readonly ConcurrentDictionary<int, TreeOutline> Known = new();

    public required IReadOnlyList<Column> Columns { get; init; }

    /// <summary>Summe der Höhen aller Säulen, für Mittelwerte.</summary>
    public required int Heights { get; init; }

    /// <summary>Der Umriss, der diesen Baum vertritt.</summary>
    public static TreeOutline Of(TreePlan plan) => Of(plan.Kind, plan.Size, (int)(plan.Dice >> 61));

    private static TreeOutline Of(TreeKind kind, double size, int dice)
    {
        int step = System.Math.Clamp((int)(size * Sizes), 0, Sizes - 1), key = ((int)kind * Sizes + step) * Dices + dice;
        return Known.GetOrAdd(key, static k => Draw((TreeKind)(k / Dices / Sizes), (k / Dices % Sizes + 0.5) / Sizes, k));
    }

    /// <summary>So viele Säulen deckt eine Krone dieser Art und Größe im Mittel, und so hoch reicht sie dort im Mittel.</summary>
    public static (double Area, double Height) Typical(TreeKind kind, double size)
    {
        double area = 0, heights = 0;
        for (int i = 0; i < Dices; i++)
        {
            var o = Of(kind, size, i);
            area += o.Columns.Count;
            heights += o.Heights;
        }
        return (area / Dices, area == 0 ? 0 : heights / area);
    }

    private static TreeOutline Draw(TreeKind kind, double size, int key)
    {
        ulong dice = Hashing.Hash(9181, key, 0, 0);
        var highest = new Dictionary<(int, int), (int Y, ushort Id)>();
        foreach (var (dx, dy, dz, id) in Trees.Shape(new TreePlan(kind, (float)size, dice), (x, y, z) => Hashing.Unit((long)dice, x, y, z)))
            if (dy >= 0 && (!highest.TryGetValue((dx, dz), out var h) || dy > h.Y)) highest[(dx, dz)] = (dy, id);
        // Wurzeln liegen flach am Boden und machen aus der Ferne keine Krone
        var columns = highest.Where(c => c.Value.Y > 1).Select(c => new Column((sbyte)c.Key.Item1, (sbyte)c.Key.Item2, (byte)(c.Value.Y + 1), c.Value.Id)).ToArray();
        return new TreeOutline { Columns = columns, Heights = columns.Sum(c => c.Top) };
    }
}
