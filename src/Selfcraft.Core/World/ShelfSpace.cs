using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Wo ein Stück auf einem Boden steht, im Bauplan des Regals (Rücken nach Norden): der Boden, die Mitte in Achtelpixeln ab links und ab der Wand und die
/// Drehung in Schritten von 22,5 Grad, 0 schaut nach vorn. Gezielt wird auf ganze Pixel; die Achtel braucht es, wo Stücke dicht an dicht stehen.
/// </summary>
public readonly record struct ShelfSpot(int Board, int X, int Z, int Turn)
{
    public const int Fine = 8, Turns = 16;

    public const float Step = 360f / Turns;

    private const int Set = 1 << 20;

    public float Px => X / (float)Fine;
    public float Pz => Z / (float)Fine;

    /// <summary>Der nächste ganze Pixel zu einer Stelle auf dem Boden.</summary>
    public static ShelfSpot At(int board, double x, double z, int turn) =>
        new(board & 1, System.Math.Clamp((int)System.Math.Round(x), 0, 16) * Fine, System.Math.Clamp((int)System.Math.Round(z), 0, 15) * Fine, turn & (Turns - 1));

    /// <summary>Gepackt für Nachricht und Spielstand; 0 heißt: keine Lage.</summary>
    public int Pack() => Set | Board & 1 | (X & 255) << 1 | (Z & 127) << 9 | (Turn & 15) << 16;

    public static ShelfSpot? Unpack(int bits)
    {
        if ((bits & Set) == 0) return null;
        var s = new ShelfSpot(bits & 1, bits >> 1 & 255, bits >> 9 & 127, bits >> 16 & 15);
        return s.X <= 16 * Fine ? s : null;
    }

    /// <summary>Alles über den Bits einer Lage ist frei für den, der sie verschickt (<see cref="ShelfClick"/>).</summary>
    public const int Bits = 21;
}

/// <summary>So viel Platz braucht ein Stück (Pixel), nach vorn gedreht und um seine Mitte gleich verteilt.</summary>
public readonly record struct ShelfSize(float Wide, float Deep, float High)
{
    /// <summary>Halbe Ausdehnung des gedrehten Rechtecks längs des Regals und in die Tiefe.</summary>
    public (float X, float Z) Reach(int turn)
    {
        var (s, c) = Turned(turn);
        return ((Wide * MathF.Abs(c) + Deep * MathF.Abs(s)) / 2, (Wide * MathF.Abs(s) + Deep * MathF.Abs(c)) / 2);
    }

    private static readonly (float Sin, float Cos)[] Circle = [.. Enumerable.Range(0, ShelfSpot.Turns).Select(t => (MathF.Sin(t * MathF.Tau / ShelfSpot.Turns), MathF.Cos(t * MathF.Tau / ShelfSpot.Turns)))];

    public static (float Sin, float Cos) Turned(int turn) => Circle[turn & (ShelfSpot.Turns - 1)];
}

/// <summary>Ein Stück an seiner Stelle.</summary>
public readonly record struct ShelfPiece(int Slot, ShelfSpot Spot, ShelfSize Size);

/// <summary>
/// Der freie Raum in einem Regal oder Schrankteil: zwei Böden und darüber je Fünftelpixel, wie hoch ein Stück dort sein darf. Die Höhen stammen aus dem
/// Modell (<see cref="Meshing.Models.ShelfFrame"/>); Wangen, Pfosten, Konsolen und der Boden darüber stehen so von selbst im Weg.
/// </summary>
public sealed class ShelfFrame(float x0, float x1, float z0, float z1, float low, float high, float[][] clear)
{
    /// <summary>Kantenlänge einer Zelle und Zellen je Seite.</summary>
    public const float Cell = 0.2f;
    public const int Cells = 80;

    /// <summary>So viel Luft bleibt zwischen zwei Stücken (Pixel).</summary>
    public const float Gap = 0.02f;

    public float X0 { get; } = x0;
    public float X1 { get; } = x1;
    public float Z0 { get; } = z0;
    public float Z1 { get; } = z1;

    /// <summary>Oberkante des Bodens: 0 unten, 1 oben.</summary>
    public float Top(int board) => board == 0 ? low : high;

    /// <summary>So hoch ist über dieser Zelle frei.</summary>
    public float ClearAt(int board, float x, float z) =>
        clear[board][System.Math.Clamp((int)(z / Cell), 0, Cells - 1) * Cells + System.Math.Clamp((int)(x / Cell), 0, Cells - 1)];

    // ---------------- Passt es? ----------------

    /// <summary>Steht das Stück ganz auf dem Boden und stößt nirgends an Holz?</summary>
    public bool Stands(ShelfSize size, ShelfSpot spot)
    {
        var (ex, ez) = size.Reach(spot.Turn);
        float x = spot.Px, z = spot.Pz;
        const float eps = 1e-3f;
        if (x - ex < X0 - eps || x + ex > X1 + eps || z - ez < Z0 - eps || z + ez > Z1 + eps) return false;
        var (s, c) = ShelfSize.Turned(spot.Turn);
        float half = Cell / 2 * (MathF.Abs(s) + MathF.Abs(c)) - 0.01f, hw = size.Wide / 2 + half, hd = size.Deep / 2 + half;
        var room = clear[spot.Board & 1];
        int i0 = System.Math.Max(0, (int)((x - ex) / Cell)), i1 = System.Math.Min(Cells - 1, (int)((x + ex) / Cell));
        int j0 = System.Math.Max(0, (int)((z - ez) / Cell)), j1 = System.Math.Min(Cells - 1, (int)((z + ez) / Cell));
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            if (room[j * Cells + i] >= size.High) continue;
            float dx = (i + 0.5f) * Cell - x, dz = (j + 0.5f) * Cell - z;
            if (MathF.Abs(dx * c - dz * s) < hw && MathF.Abs(dx * s + dz * c) < hd) return false;
        }
        return true;
    }

    /// <summary>Kommen sich zwei Stücke ins Gehege? Zwei gedrehte Rechtecke: Sie sind getrennt, wenn auf einer ihrer vier Achsen eine Lücke liegt.</summary>
    public static bool Touch(ShelfSize a, ShelfSpot at, ShelfSize b, ShelfSpot bt)
    {
        if (at.Board != bt.Board) return false;
        float dx = bt.Px - at.Px, dz = bt.Pz - at.Pz;
        var (s1, c1) = ShelfSize.Turned(at.Turn);
        var (s2, c2) = ShelfSize.Turned(bt.Turn);
        const float air = Gap - 1e-3f; // gerundet wird beim Schieben (Up, Down): Was dort gerade noch passt, stößt hier nicht an
        float cos = MathF.Abs(c1 * c2 + s1 * s2), sin = MathF.Abs(s1 * c2 - c1 * s2);
        return MathF.Abs(dx * c1 - dz * s1) < (a.Wide + b.Wide * cos + b.Deep * sin) / 2 + air && MathF.Abs(dx * s1 + dz * c1) < (a.Deep + b.Wide * sin + b.Deep * cos) / 2 + air
            && MathF.Abs(dx * c2 - dz * s2) < (b.Wide + a.Wide * cos + a.Deep * sin) / 2 + air && MathF.Abs(dx * s2 + dz * c2) < (b.Deep + a.Wide * sin + a.Deep * cos) / 2 + air;
    }

    public bool Free(ShelfSize size, ShelfSpot spot, IReadOnlyList<ShelfPiece> others, int self = -1)
    {
        foreach (var o in others)
            if (o.Slot != self && Touch(size, spot, o.Size, o.Spot)) return false;
        return Stands(size, spot);
    }

    // ---------------- Die nächste freie Stelle ----------------

    /// <summary>
    /// Wie ungern ein Stück ausweicht, als wäre es so viele Pixel weit weg: Ein kleiner Schritt nach vorn oder hinten (an einer Strebe vorbei) fällt kaum auf, weiter verlässt es die Reihe.
    /// </summary>
    private static float Away(int dx, int dz)
    {
        float z = System.Math.Abs(dz) / (float)ShelfSpot.Fine;
        return System.Math.Abs(dx) / (float)ShelfSpot.Fine + (z <= 1 ? z * 0.4f : 0.4f + (z - 1) * 2.5f);
    }

    private static int Up(float px) => (int)MathF.Ceiling(px * ShelfSpot.Fine - 2e-3f);
    private static int Down(float px) => (int)MathF.Floor(px * ShelfSpot.Fine + 2e-3f);

    /// <summary>Zwischen diesen Mitten (Achtelpixel) steht ein Stück ganz auf dem Boden.</summary>
    private (int X0, int X1, int Z0, int Z1) Range(ShelfSize size, int turn)
    {
        var (ex, ez) = size.Reach(turn);
        return (Up(X0 + ex), Down(X1 - ex), Up(Z0 + ez), Down(Z1 - ez));
    }

    /// <summary>
    /// Wo das Stück stehen kann, das an <paramref name="want"/> soll: genau dort, wenn es passt, sonst so nah wie möglich, zuerst in derselben Reihe; null, wenn auf
    /// diesem Boden nichts frei ist. <paramref name="self"/>: das Stück, das schon dasteht und sich selbst nicht im Weg ist.
    /// </summary>
    public ShelfSpot? Nearest(ShelfSize size, ShelfSpot want, IReadOnlyList<ShelfPiece> others, int self = -1, float within = float.MaxValue)
    {
        var (x0, x1, z0, z1) = Range(size, want.Turn);
        if (x0 > x1 || z0 > z1) return null;
        want = want with { X = System.Math.Clamp(want.X, x0, x1), Z = System.Math.Clamp(want.Z, z0, z1) };
        if (Free(size, want, others, self)) return want;
        var (ex, ez) = size.Reach(want.Turn);
        var xs = new SortedSet<int> { want.X, x0, x1 };
        var zs = new SortedSet<int> { want.Z, z0, z1, (z0 + z1) / 2 };
        for (int x = (x0 + ShelfSpot.Fine - 1) / ShelfSpot.Fine * ShelfSpot.Fine; x <= x1; x += ShelfSpot.Fine) xs.Add(x);
        for (int z = (z0 + ShelfSpot.Fine - 1) / ShelfSpot.Fine * ShelfSpot.Fine; z <= z1; z += ShelfSpot.Fine) zs.Add(z);
        foreach (var o in others) // dicht an dicht neben, vor und hinter jedem anderen
        {
            if (o.Slot == self || o.Spot.Board != want.Board) continue;
            var (ox, oz) = o.Size.Reach(o.Spot.Turn);
            foreach (int x in (int[])[Down(o.Spot.Px - ox - ex - Gap), Up(o.Spot.Px + ox + ex + Gap)]) if (x >= x0 && x <= x1) xs.Add(x);
            foreach (int z in (int[])[Down(o.Spot.Pz - oz - ez - Gap), Up(o.Spot.Pz + oz + ez + Gap)]) if (z >= z0 && z <= z1) zs.Add(z);
        }
        var tries = new List<(float Cost, ShelfSpot Spot)>(xs.Count * zs.Count);
        foreach (int x in xs)
        foreach (int z in zs)
        {
            float cost = Away(x - want.X, z - want.Z);
            if (cost <= within) tries.Add((cost, want with { X = x, Z = z }));
        }
        tries.Sort((a, b) => a.Cost != b.Cost ? a.Cost.CompareTo(b.Cost) : a.Spot.X != b.Spot.X ? a.Spot.X - b.Spot.X : a.Spot.Z - b.Spot.Z); // überall dieselbe Reihenfolge: Vorschau und Server müssen sich einig sein
        foreach (var (_, spot) in tries)
            if (Free(size, spot, others, self)) return spot;
        return null;
    }

    /// <summary>
    /// Auf dem Boden ist noch genug frei, nur nicht an einem Stück: Die anderen rücken längs des Bodens auf, so wenig wie nötig, jedes bleibt in seiner Reihenfolge, Tiefe und
    /// Drehung. Die neuen Lagen aller Stücke dieses Bodens, zuletzt das neue; null, wenn es auch so nicht passt.
    /// </summary>
    public List<ShelfPiece>? Squeeze(ShelfPiece add, IReadOnlyList<ShelfPiece> others)
    {
        var (_, _, z0, z1) = Range(add.Size, add.Spot.Turn);
        if (z0 > z1) return null;
        var row = others.Where(o => o.Slot != add.Slot && o.Spot.Board == add.Spot.Board).OrderBy(o => o.Spot.X).ThenBy(o => o.Slot).ToList();
        var ends = new List<(int, int)>(row.Count);
        foreach (var o in row)
        {
            if (Ends(o.Size, o.Spot) is not { } end) return null;
            ends.Add(end);
        }
        List<ShelfPiece>? best = null;
        int least = int.MaxValue;
        foreach (int z in new[] { System.Math.Clamp(add.Spot.Z, z0, z1), (z0 + z1) / 2, z0, z1 }.Distinct())
        {
            if (Ends(add.Size, add.Spot with { Z = z }) is not { } own) continue;
            for (int at = 0; at <= row.Count; at++)
            {
                var line = new List<ShelfPiece>(row);
                line.Insert(at, add with { Spot = add.Spot with { Z = z } });
                var span = new List<(int, int)>(ends);
                span.Insert(at, own);
                if (Slide(line, span) is not { } moved) continue;
                int cost = 0;
                for (int i = 0; i < line.Count; i++) cost += System.Math.Abs(moved[i].Spot.X - line[i].Spot.X) * (i == at ? 1 : 3);
                cost += System.Math.Abs(z - add.Spot.Z) * 2;
                if (cost >= least) continue;
                (best, least) = (moved, cost);
                best.Add(best[at]);
                best.RemoveAt(at);
            }
        }
        return best;
    }

    /// <summary>Eine Reihe zurechtschieben: Jedes Stück bleibt möglichst, wo es ist, und hält Abstand zu allen, die in der Tiefe neben ihm stehen.</summary>
    private List<ShelfPiece>? Slide(List<ShelfPiece> line, List<(int Least, int Most)> ends)
    {
        int n = line.Count;
        var reach = line.Select(p => p.Size.Reach(p.Spot.Turn)).ToArray();
        bool Beside(int a, int b) => MathF.Abs(line[a].Spot.Pz - line[b].Spot.Pz) < reach[a].Z + reach[b].Z + Gap;
        int Apart(int a, int b) => Up(reach[a].X + reach[b].X + Gap);
        var most = new int[n];
        for (int i = n - 1; i >= 0; i--)
        {
            most[i] = ends[i].Most;
            for (int j = i + 1; j < n; j++) if (Beside(i, j)) most[i] = System.Math.Min(most[i], most[j] - Apart(i, j));
        }
        var at = new int[n];
        for (int i = 0; i < n; i++)
        {
            int least = ends[i].Least;
            for (int j = 0; j < i; j++) if (Beside(i, j)) least = System.Math.Max(least, at[j] + Apart(j, i));
            if (least > most[i]) return null;
            at[i] = System.Math.Max(least, System.Math.Min(line[i].Spot.X, most[i]));
        }
        var moved = new List<ShelfPiece>(n);
        for (int i = 0; i < n; i++)
        {
            var spot = line[i].Spot with { X = at[i] };
            if (Steady(line[i].Size, spot) is not { } firm) return null;
            moved.Add(line[i] with { Spot = firm });
            for (int j = 0; j < i; j++) if (Touch(moved[j].Size, moved[j].Spot, line[i].Size, firm)) return null;
        }
        return moved;
    }

    /// <summary>So weit links und rechts kann das Stück in seiner Reihe stehen: In den Ecken ist oft ein Pfosten im Weg.</summary>
    private (int Least, int Most)? Ends(ShelfSize size, ShelfSpot spot)
    {
        var (x0, x1, _, _) = Range(size, spot.Turn);
        const int corner = 2 * ShelfSpot.Fine; // breiter ist kein Pfosten
        for (int i = 0; i < corner && x0 <= x1 && Steady(size, spot with { X = x0 }) is null; i++) x0++;
        for (int i = 0; i < corner && x0 <= x1 && Steady(size, spot with { X = x1 }) is null; i++) x1--;
        return x0 <= x1 ? (x0, x1) : null;
    }

    /// <summary>Dieselbe Stelle, höchstens zwei Pixel weiter vorn oder hinten: An der neuen kann hinten eine Konsole im Weg sein.</summary>
    private ShelfSpot? Steady(ShelfSize size, ShelfSpot spot)
    {
        for (int d = 0; d <= 2 * ShelfSpot.Fine; d++)
            foreach (int z in (int[])[spot.Z + d, spot.Z - d])
                if (Stands(size, spot with { Z = z })) return spot with { Z = z };
        return null;
    }
}
