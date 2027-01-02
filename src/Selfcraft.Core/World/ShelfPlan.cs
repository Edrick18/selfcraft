using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Was der Rechtsklick an einem Regal genau meint; fährt als eine Zahl mit (<see cref="Net.UseBlockMsg"/>). Mit etwas in der Hand: die Stelle und die Drehung, dazu das Feld des Stücks
/// im Blick. Mit leerer Hand: die Lage des Stücks im Blick selbst. Steht dort inzwischen nichts mehr, geschieht nichts.
/// </summary>
public readonly record struct ShelfClick(ShelfSpot Spot, int Slot, ShelfDeed Deed)
{
    private const int Low = ShelfSpot.Bits;

    /// <summary>0 ist keine Angabe: Dann gilt der Platz, den der Punkt im Block meint (<see cref="PlaceSpot"/>).</summary>
    public int Pack() => Spot.Pack() | (int)Deed << Low | Slot + 1 << Low + 2;

    public static ShelfClick? Unpack(int bits) =>
        ShelfSpot.Unpack(bits) is { } spot && bits >> Low + 2 is >= 0 and <= Shelves.ShelfMost and var slot ? new(spot, slot - 1, (ShelfDeed)(bits >> Low & 3)) : null;
}

/// <summary>Stellen oder nehmen, das Stück weiterdrehen oder zurück.</summary>
public enum ShelfDeed { Use, Turn, TurnBack, None }

/// <summary>Was ein Klick mit einem Ding in der Hand bewirkt: wie viele in welches Feld kommen und wo danach alles steht, was sich bewegt hat.</summary>
/// <param name="Size">So groß ist das Stück oder der Stapel danach.</param>
public sealed record ShelfPlan(int Slot, int Count, bool Stacks, ShelfSize Size, ShelfSpot Spot, IReadOnlyList<ShelfPiece> Moved);

/// <summary>
/// Freies Einräumen: Wohin kommt ein Ding, und was steht wo? Der Server entscheidet damit, das Spiel zeigt mit denselben Regeln vorher, was geschehen wird.
/// </summary>
public static class ShelfRules
{
    /// <summary>So weit darf ein Stapel rücken, der breiter wird, und ein Stück, das sich dreht (Pixel).</summary>
    private const float Budge = 2;

    /// <summary>
    /// Die acht alten Plätze (Mitten in Achtelpixeln): Dort stehen die Dinge aus älteren Welten und alles, was ohne genaue Angabe hineinkommt. Die Abstände reichen für vier der größten Stücke.
    /// </summary>
    private static readonly int[] OldPlaces = [23, 50, 78, 105];

    public static ShelfSpot OldPlace(int slot, bool cabinet) => new(slot % Shelves.ShelfPlaces < Shelves.PlacesPerBoard ? 1 : 0, OldPlaces[slot % Shelves.PlacesPerBoard], cabinet ? 43 : 34, 0);

    public static List<ShelfPiece> Pieces(IReadOnlyList<ItemStack> slots, IReadOnlyList<int>? spots, Func<ItemStack, ShelfSize> size)
    {
        var list = new List<ShelfPiece>();
        for (int i = 0; spots is not null && i < slots.Count && i < spots.Count; i++)
            if (!slots[i].IsEmpty && ShelfSpot.Unpack(spots[i]) is { } spot) list.Add(new(i, spot, size(slots[i])));
        return list;
    }

    // ---------------- Hineinstellen ----------------

    /// <summary>
    /// Ein Ding hineinstellen. Auf einem gleichen Stück stapelt Kleines weiter; ist der Stapel voll, auf dem nächsten angefangenen. Sonst kommt es genau an die Stelle, passt es dort nicht, an
    /// die nächste freie, zuletzt auf den anderen Boden. Ist alles nur verstellt, rücken die anderen ein wenig zusammen. Null: Es geht nichts mehr hinein.
    /// </summary>
    /// <param name="aimed">Feld des Stücks im Blick, −1 ohne.</param>
    public static ShelfPlan? Put(ShelfFrame frame, IReadOnlyList<ItemStack> slots, IReadOnlyList<ShelfPiece> pieces, ItemStack held, int aimed, ShelfSpot want, bool many, bool cabinet, Func<ItemStack, ShelfSize> size)
    {
        int per = Shelves.PerPlace(ContainerKind.Shelf, held.Id);
        bool onto = aimed >= 0 && aimed < slots.Count && slots[aimed].SameKind(held) && per > 1;
        var open = per == 1 ? [] : pieces.Where(p => slots[p.Slot].SameKind(held) && slots[p.Slot].Count < per)
            .OrderBy(p => p.Slot == aimed ? 0 : 1).ThenBy(p => p.Spot.Board == want.Board ? 0 : 1).ThenBy(p => System.Math.Abs(p.Spot.X - want.X) + System.Math.Abs(p.Spot.Z - want.Z)).ThenBy(p => p.Slot).ToList();
        ShelfPlan? More()
        {
            foreach (var p in open)
                for (int n = many ? System.Math.Min(per - slots[p.Slot].Count, held.Count) : 1; n > 0; n--)
                {
                    var bigger = size(slots[p.Slot].WithCount(slots[p.Slot].Count + n));
                    if (frame.Nearest(bigger, p.Spot, pieces, p.Slot, Budge) is { } spot) return new(p.Slot, n, true, bigger, spot, [new(p.Slot, spot, bigger)]);
                    if (frame.Squeeze(p with { Size = bigger }, pieces) is { } moved) return new(p.Slot, n, true, bigger, moved[^1].Spot, moved);
                }
            return null;
        }
        if (onto && More() is { } more) return more;

        int free = FreeSlot(slots, want, cabinet);
        if (free >= 0)
        {
            int n = many ? System.Math.Min(per, held.Count) : 1;
            var (one, full) = (size(held.WithCount(n)), size(held.WithCount(per)));
            ShelfPlan At(ShelfSpot spot)
            {
                int slot = FreeSlot(slots, spot, cabinet);
                return new(slot, n, false, one, spot, [new(slot, spot, one)]);
            }
            if (frame.Nearest(one, want, pieces, within: 0) is { } exact) return At(exact);
            int[] boards = [want.Board, 1 - want.Board];
            foreach (var room in full == one ? [one] : (ShelfSize[])[full, one]) // gleich so weit weg, dass der Stapel hier voll werden kann; nur wenn das nirgends geht, in eine Lücke
            {
                foreach (int board in boards) if (frame.Nearest(room, want with { Board = board }, pieces) is { } near) return At(near);
                foreach (int board in boards) if (frame.Squeeze(new(free, want with { Board = board }, room), pieces) is { } moved) return new(free, n, false, one, moved[^1].Spot, [.. moved.SkipLast(1), moved[^1] with { Size = one }]);
            }
        }
        return onto ? null : More();
    }

    /// <summary>Das freie Feld zu einer Stelle: das des alten Platzes dort, sonst eines der neuen, sonst irgendeines; −1, wenn das Regal voll ist.</summary>
    private static int FreeSlot(IReadOnlyList<ItemStack> slots, ShelfSpot spot, bool cabinet)
    {
        for (int i = 0; i < Shelves.ShelfPlaces && i < slots.Count; i++)
            if (slots[i].IsEmpty && OldPlace(i, cabinet) is var old && old.Board == spot.Board && System.Math.Abs(old.X - spot.X) <= 13) return i;
        for (int i = Shelves.ShelfPlaces; i < slots.Count; i++) if (slots[i].IsEmpty) return i;
        for (int i = 0; i < slots.Count; i++) if (slots[i].IsEmpty) return i;
        return -1;
    }

    // ---------------- Drehen ----------------

    /// <summary>Die nächste Drehung, für die an dieser Stelle Platz ist; am Rand darf das Stück dafür ein wenig rücken. Null, wenn es sich nicht drehen lässt.</summary>
    public static ShelfSpot? Turn(ShelfFrame frame, IReadOnlyList<ShelfPiece> pieces, ShelfPiece piece, bool back)
    {
        for (int k = 1; k < ShelfSpot.Turns; k++)
            if (frame.Nearest(piece.Size, piece.Spot with { Turn = piece.Spot.Turn + (back ? -k : k) & ShelfSpot.Turns - 1 }, pieces, piece.Slot, Budge) is { } spot) return spot;
        return null;
    }

    // ---------------- Ordnung ----------------

    /// <summary>
    /// Jedem Stück seine gültige Lage geben: Was steht, bleibt stehen, solange es darf; was noch keine Lage hat (alte Welten) oder nicht mehr passt (ein Sack ist beimpft, eine Wange ist
    /// dazugekommen), rückt an die nächste freie Stelle. Zurück kommen die Felder, für die es gar keinen Platz mehr gibt.
    /// </summary>
    public static List<int> Settle(ShelfFrame frame, IReadOnlyList<ItemStack> slots, int[] spots, bool cabinet, Func<ItemStack, ShelfSize> size)
    {
        var (done, loose, lost) = (new List<ShelfPiece>(), new List<ShelfPiece>(), new List<int>());
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsEmpty)
            {
                spots[i] = 0;
                continue;
            }
            var own = ShelfSpot.Unpack(spots[i]);
            var piece = new ShelfPiece(i, own ?? OldPlace(i, cabinet), size(slots[i]));
            if (own is not null && frame.Free(piece.Size, piece.Spot, done)) done.Add(piece);
            else loose.Add(piece);
        }
        foreach (var piece in loose)
        {
            List<ShelfPiece>? row = null;
            foreach (int board in (int[])[piece.Spot.Board, 1 - piece.Spot.Board])
                if (row is null && frame.Nearest(piece.Size, piece.Spot with { Board = board }, done) is { } spot) row = [piece with { Spot = spot }];
            foreach (int board in (int[])[piece.Spot.Board, 1 - piece.Spot.Board]) row ??= frame.Squeeze(piece with { Spot = piece.Spot with { Board = board } }, done);
            if (row is null)
            {
                lost.Add(piece.Slot);
                continue;
            }
            done.RemoveAll(p => row.Any(r => r.Slot == p.Slot));
            done.AddRange(row);
        }
        foreach (var p in done) spots[p.Slot] = p.Spot.Pack();
        return lost;
    }

    // ---------------- Zielen ----------------

    /// <summary>
    /// Was der Blick im Regal trifft: das vorderste Stück (Feld, sonst −1) und die Stelle auf einem Boden. Der Blick geht an kleinen Stücken vorbei auf das, was dahinter steht. Schaut man
    /// von unten gegen einen Boden oder auf die Rückwand, gilt die Stelle darunter.
    /// </summary>
    /// <param name="near">So nah (Pixel) darf der Blick an einem Stück vorbeigehen und meint es doch.</param>
    public static (int Slot, ShelfSpot Spot) Look(ShelfFrame frame, IReadOnlyList<ShelfPiece> pieces, BlockPos at, int facing, Vec3d eye, Vec3d look, int turn = 0, float near = 0)
    {
        // in den Bauplan: Pixel, Rücken nach Norden
        var d = look.Normalized();
        var (ox, oz) = Shelves.In(facing, (eye.X - at.X) * 16, (eye.Z - at.Z) * 16);
        var (tx, tz) = Shelves.In(facing, (eye.X + d.X - at.X) * 16, (eye.Z + d.Z - at.Z) * 16);
        double oy = (eye.Y - at.Y) * 16, dx = tx - ox, dz = tz - oz, dy = d.Y * 16;

        // Eintritt in den Raum des Regals; von hinten schaut man durch die Rückwand
        double enter = 0, leave = double.MaxValue;
        void Span(double o, double v, double a, double b)
        {
            if (System.Math.Abs(v) < 1e-9) return;
            double p = (a - o) / v, q = (b - o) / v;
            enter = System.Math.Max(enter, System.Math.Min(p, q));
            leave = System.Math.Min(leave, System.Math.Max(p, q));
        }
        Span(ox, dx, 0, 16);
        Span(oy, dy, 0, 16);
        Span(oz, dz, dz < 0 ? frame.Z0 : 0, frame.Z1);
        if (leave < enter) leave = enter;

        const float thick = 1;
        double end = leave, y0 = oy + dy * enter;
        int board = -1;
        for (int b = 0; b < 2; b++)
        {
            double top = frame.Top(b), under = top - thick;
            if (y0 <= top && y0 > under) (end, board) = (enter, b); // auf die Vorderkante geschaut
            else if (dy < 0 && y0 > top && (top - oy) / dy is var down && down <= end) (end, board) = (down, b);
            else if (dy > 0 && y0 <= under && (under - oy) / dy is var up && up < end) (end, board) = (up, 0); // gegen die Unterseite
        }
        double hx = ox + dx * end, hy = oy + dy * end, hz = oz + dz * end;
        if (board < 0) board = hy > frame.Top(1) - thick ? 1 : 0;

        int slot = -1;
        double first = end + 1e-6;
        foreach (var p in pieces)
        {
            var (s, c) = ShelfSize.Turned(p.Spot.Turn);
            double rx = ox - p.Spot.Px, rz = oz - p.Spot.Pz, lx = rx * c - rz * s, lz = rx * s + rz * c, vx = dx * c - dz * s, vz = dx * s + dz * c, ly = oy - frame.Top(p.Spot.Board);
            double from = 0, to = first;
            bool Slab(double o, double v, double a, double b)
            {
                if (System.Math.Abs(v) < 1e-9) return o >= a && o <= b;
                double q = (a - o) / v, r = (b - o) / v;
                from = System.Math.Max(from, System.Math.Min(q, r));
                to = System.Math.Min(to, System.Math.Max(q, r));
                return from <= to;
            }
            if (!Slab(lx, vx, -p.Size.Wide / 2 - near, p.Size.Wide / 2 + near) || !Slab(lz, vz, -p.Size.Deep / 2 - near, p.Size.Deep / 2 + near) || !Slab(ly, dy, 0, p.Size.High + near) || from >= first) continue;
            (slot, first) = (p.Slot, from);
            (hx, hz, board) = (ox + dx * from, oz + dz * from, p.Spot.Board);
        }
        return (slot, ShelfSpot.At(board, hx, hz, turn));
    }
}
