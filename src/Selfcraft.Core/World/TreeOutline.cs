using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Ein Baum von oben: welche Säulen seine Krone deckt, wie hoch sie dort reicht und wo sie unten aufhört. Für Land in der Ferne: Dort steht je Säule nur das,
/// und nicht jeder Block. Noch weiter weg, wo kein Baum einzeln zählt, genügen Mittelwerte je Art und Größe (<see cref="Typical"/>).
/// </summary>
public sealed class TreeOutline
{
    /// <summary>
    /// Eine Säule: Lage zum Stammfuß, oberster Block über dem Boden (1 = gleich darauf) und seine Kennung. Das Laub füllt sie von <paramref name="Low"/> bis
    /// <paramref name="Top"/>.
    /// </summary>
    public readonly record struct Column(sbyte Dx, sbyte Dz, byte Top, byte Low, ushort Block);

    private const int Sizes = 16, Dices = 8, Side = 2 * Trees.MaxReach + 1;

    private static readonly ConcurrentDictionary<int, TreeOutline> Known = new();

    public required IReadOnlyList<Column> Columns { get; init; }

    private static TreeOutline Of(TreeKind kind, double size, int dice)
    {
        int step = System.Math.Clamp((int)(size * Sizes), 0, Sizes - 1), key = ((int)kind * Sizes + step) * Dices + dice;
        return Known.GetOrAdd(key, static k => Draw((TreeKind)(k / Dices / Sizes), (k / Dices % Sizes + 0.5) / Sizes, k));
    }

    /// <summary>So viele Säulen deckt eine Krone dieser Art und Größe im Mittel, so hoch reicht sie dort, und so viele Blöcke Luft liegen darunter.</summary>
    public static (double Area, double Height, double Under) Typical(TreeKind kind, double size)
    {
        double area = 0, heights = 0, under = 0;
        for (int i = 0; i < Dices; i++)
            foreach (var c in Of(kind, size, i).Columns)
                (area, heights, under) = (area + 1, heights + c.Top, under + c.Low - 1);
        return area == 0 ? default : (area / Dices, heights / area, under / area);
    }

    private static TreeOutline Draw(TreeKind kind, double size, int key)
    {
        ulong dice = Hashing.Hash(9181, key, 0, 0);
        var plan = new TreePlan(kind, (float)size, dice);
        return Of(Trees.Shape(plan, (x, y, z) => Hashing.Unit((long)dice, x, y, z)), Trees.TrunkWidth(plan));
    }

    /// <summary>Der Umriss eines fertigen Baums (<see cref="Trees.Shape(TreePlan, Func{int, int, int, double}, Func{int, int, int}?)"/>).</summary>
    public static TreeOutline Of(List<(int Dx, int Dy, int Dz, ushort Id)> tree, int width)
    {
        // Je Säule ein Bit je Höhe über dem Boden (Bit 1 = gleich darauf); höher als 63 Blöcke wird kein Baum
        Span<ulong> leaves = stackalloc ulong[Side * Side], wood = stackalloc ulong[Side * Side];
        Span<ushort> block = stackalloc ushort[Side * Side];
        Span<byte> top = stackalloc byte[Side * Side], low = stackalloc byte[Side * Side];
        Span<bool> trunk = stackalloc bool[Side * Side];
        leaves.Clear();
        wood.Clear();
        top.Clear();
        low.Clear();
        trunk.Clear();
        foreach (var (dx, dy, dz, id) in tree)
        {
            if (dy < 0) continue;
            int i = (dz + Trees.MaxReach) * Side + dx + Trees.MaxReach;
            if (Trees.IsLeaves(id)) leaves[i] |= 2UL << dy;
            else wood[i] |= 2UL << dy;
            if (dy >= top[i]) (top[i], block[i]) = ((byte)(dy + 1), id);
        }
        int count = 0;
        for (int i = 0; i < top.Length; i++)
        {
            if (top[i] <= 2) top[i] = 0; // Wurzeln liegen flach am Boden und machen aus der Ferne keine Krone
            if (top[i] == 0) continue;
            count++;
            var run = new CrownRun();
            for (int y = top[i]; y > 0; y--) run.Next(y, (leaves[i] >> y & 1) != 0, (wood[i] >> y & 1) != 0);
            trunk[i] = (uint)(i % Side - Trees.MaxReach) < width && (uint)(i / Side - Trees.MaxReach) < width;
            low[i] = (byte)run.Low(trunk[i], top[i]);
        }
        CrownRun.AroundTrunks(low, trunk, Side);
        var columns = new Column[count];
        for (int i = 0, n = 0; i < top.Length; i++)
            if (top[i] > 0) columns[n++] = new Column((sbyte)(i % Side - Trees.MaxReach), (sbyte)(i / Side - Trees.MaxReach), top[i], low[i], block[i]);
        return new TreeOutline { Columns = columns };
    }
}

/// <summary>
/// Wo die Krone in einer Säule unten aufhört, von ihrem obersten Block abwärts gelesen: dort, wo eine Füllung bis oben der wirklichen am nächsten kommt. Jedes
/// Blatt spricht dafür, jede Lücke dagegen. So zieht weder ein einzelnes tiefes Blatt noch ein niedriger Baum unter viel Luft die Krone hinunter. Äste zählen
/// nur in Säulen ohne Laub.
/// </summary>
internal struct CrownRun
{
    private int _sum, _best, _leaf, _wood;
    private bool _open;

    /// <summary>Unterster Block der Krone; in einer Säule des Stamms (<paramref name="trunk"/>) ist Holz keine Krone.</summary>
    public readonly int Low(bool trunk, int top) => _leaf > 0 ? _leaf : trunk ? top : _wood;

    /// <summary>Der nächste Block darunter: Laub, Holz oder etwas anderes (Luft).</summary>
    public void Next(int y, bool leaf, bool wood)
    {
        if (leaf)
        {
            if (++_sum > _best) (_best, _leaf) = (_sum, y);
        }
        else if (!wood) (_sum, _open) = (_sum - 1, true);
        else if (!_open) _wood = y;
    }

    /// <summary>
    /// Über einem Stamm sitzt das Laub oft erst an der Spitze, ringsum hängt es viel tiefer. Eine Stammsäule bekommt darum die Unterkante der tiefsten
    /// Nachbarsäule.
    /// </summary>
    public static void AroundTrunks(Span<byte> low, ReadOnlySpan<bool> trunk, int side)
    {
        for (int i = 0; i < trunk.Length; i++)
        {
            if (!trunk[i]) continue;
            int x = i % side, z = i / side;
            foreach (int k in (ReadOnlySpan<int>)[x > 0 ? i - 1 : i, x < side - 1 ? i + 1 : i, z > 0 ? i - side : i, z < side - 1 ? i + side : i])
                if (!trunk[k] && low[k] > 0 && low[k] < low[i]) low[i] = low[k];
        }
    }
}
