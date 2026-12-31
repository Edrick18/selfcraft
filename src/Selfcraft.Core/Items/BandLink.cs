using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Der Bandverbinder zieht ein Förderband zwischen zwei Bandrollen: Rechtsklick auf die erste Rolle merkt sie, Rechtsklick auf die zweite Rolle in
/// gerader Linie (gleiche Höhe, gleiche Achse, mit beiden Rollen höchstens <see cref="BeltKind.MaxLink"/> Blöcke) füllt alle freien Plätze dazwischen
/// mit Förderband und richtet Rollen und Bänder in Richtung Anfang → Ende aus. Liegen die Rollen um genau so viele Blöcke höher oder tiefer, wie sie
/// waagerecht auseinander sind, wird daraus eine Schräge von 45° (<see cref="Belt.Shape"/>); jede Schrägzelle liegt auf der Diagonalen, und über ihr (und
/// über der Rolle an ihrem Fuß, wo die Fläche ebenso hoch reicht) müssen so viele Blöcke frei sein, wie ein stehender Körper braucht (<see cref="Belt.HeadRows"/>:
/// drei, weil die Oberfläche am höheren Rand bis 23 Pixel reicht und der Körper 1,8 Blöcke hoch ist). Die Prüfung rechnet mit der Bahn, wie sie nach dem Ziehen
/// steht. Später dort gesetzte Blöcke weist der Server ab (<see cref="Belt.HeadroomOwner"/>). Hier steht nur die Planung, die nichts verändert und nur die Welt
/// liest; der Server prüft damit alles und setzt dann um (<c>GameServer.Band.cs</c>), das Spiel zeigt nur an.
/// </summary>
public static class BandLink
{
    /// <summary>Was der Bandverbinder tut, in einem Satz (Hinweis am Gegenstand).</summary>
    public const string Help = "Rechtsklick auf eine Bandrolle, dann auf eine zweite in gerader Linie: zieht das Band dazwischen";

    /// <summary>Warum eine Planung nicht geht (<see cref="Reason.None"/>: sie geht).</summary>
    public enum Reason : byte { None, NotRoller, SameRoller, Line, Height, TooFar, Blocked, Supply, Kinds }

    /// <summary>
    /// Ergebnis der Planung. <paramref name="Cells"/> sind alle Plätze von der ersten bis zur zweiten Rolle, <paramref name="Fill"/> die davon, auf
    /// die ein neues Band kommt (je eines aus dem Rucksack); <paramref name="Facing"/> ist die Richtung Anfang → Ende (0 bis 3).
    /// </summary>
    public sealed record Result(Reason Why, string Text, int Facing, IReadOnlyList<BlockPos> Cells, IReadOnlyList<BlockPos> Fill, int Slope = 0)
    {
        public bool Ok => Why == Reason.None;
    }

    private static Result Refuse(Reason why, string text) => new(why, text, 0, [], []);

    /// <summary>Welche Kennung der Platz im Band nach dem Ziehen hat: Rollen bleiben Rollen, alles andere wird das Band der Linie, alles in Richtung <paramref name="facing"/>.</summary>
    public static ushort IdFor(ushort now, int slope, int facing) => IdFor(BeltKind.Wood, now, slope, facing);

    /// <summary>Dasselbe für ein Band der Sorte <paramref name="kind"/>.</summary>
    public static ushort IdFor(BeltKind kind, ushort now, int slope, int facing) =>
        Facings.Make(Belt.IsRoller(now) ? kind.Roller : slope > 0 ? kind.Up : slope < 0 ? kind.Down : kind.Belt, facing);

    /// <summary>Die Welt, wie sie nach dem Ziehen aussähe: nur die Plätze des Bandes ersetzt (damit die Rollen ihre Form nach den neuen Nachbarn zeigen).</summary>
    private sealed class Planned(IBlockAccess inner, Dictionary<BlockPos, ushort> set) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => set.TryGetValue(new BlockPos(x, y, z), out ushort id) ? id : inner.GetBlock(x, y, z);
        public bool IsLoaded(int x, int y, int z) => inner.IsLoaded(x, y, z);
    }

    /// <summary>
    /// Plant das Band von der Rolle bei <paramref name="start"/> zur Rolle bei <paramref name="end"/>. <paramref name="bandsHeld"/> sind die
    /// Förderbänder im Rucksack; <paramref name="occupied"/> (falls gegeben) sagt, ob an einem Platz jemand steht, der dort nichts Festes duldet.
    /// </summary>
    public static Result Plan(IBlockAccess w, BlockPos start, BlockPos end, int bandsHeld, Func<BlockPos, bool>? occupied = null)
    {
        if (!Belt.IsRoller(w.GetBlock(start.X, start.Y, start.Z)) || !Belt.IsRoller(w.GetBlock(end.X, end.Y, end.Z)))
            return Refuse(Reason.NotRoller, "Das geht nur zwischen zwei Bandrollen.");
        if (start == end) return Refuse(Reason.SameRoller, "Das ist dieselbe Bandrolle.");
        var kind = Belt.KindOf(w.GetBlock(start.X, start.Y, start.Z))!;
        if (Belt.KindOf(w.GetBlock(end.X, end.Y, end.Z)) != kind) return Refuse(Reason.Kinds, "Holzrolle und Stahlrolle passen nicht zusammen: Beide Rollen müssen von derselben Sorte sein.");
        int dx = end.X - start.X, dy = end.Y - start.Y, dz = end.Z - start.Z;
        if (dx != 0 && dz != 0) return Refuse(Reason.Line, "Die beiden Rollen liegen nicht in einer geraden Linie.");
        int run = System.Math.Abs(dx + dz), slope = System.Math.Sign(dy);
        if (dy != 0 && System.Math.Abs(dy) != run)
            return Refuse(Reason.Height, "Die beiden Rollen liegen nicht auf gleicher Höhe und nicht in einer Schräge von 45 Grad.");
        if (dy != 0 && run < 2) return Refuse(Reason.Height, "Für eine Schräge liegen die Rollen zu nah beieinander.");
        int length = run + 1;
        if (length > kind.MaxLink)
            return Refuse(Reason.TooFar, $"Zu weit auseinander: höchstens {kind.MaxLink} Blöcke mit beiden Rollen (hier {length}).");

        int facing = dz < 0 ? 0 : dx > 0 ? 1 : dz > 0 ? 2 : 3;
        var (sx, sz) = Facings.Dir(facing);
        var cells = new List<BlockPos>(length);
        var fill = new List<BlockPos>();
        int towards = slope >= 0 ? facing : (facing + 2) & 3; // zu welcher Seite hin die Schräge ansteigt
        for (int i = 0; i < length; i++)
        {
            var p = new BlockPos(start.X + sx * i, start.Y + slope * i, start.Z + sz * i);
            cells.Add(p);
            if (i == 0 || i == length - 1) continue;
            if (!w.IsLoaded(p.X, p.Y, p.Z)) return Refuse(Reason.Blocked, "Der Weg dazwischen ist noch nicht geladen.");
            ushort id = w.GetBlock(p.X, p.Y, p.Z);
            // eigenes Band derselben Linie: bleibt, wird nur ausgerichtet (waagerecht: dieselbe Achse; Schräge: dieselbe Diagonale, ob hinauf oder hinab gerichtet)
            if (Belt.IsBand(id) && Belt.KindOf(id) == kind && (slope == 0 ? !Belt.IsSlope(id) && (Facings.Of(id) & 1) == (facing & 1)
                    : Belt.IsSlope(id) && (Belt.ShapeOf(id) == Belt.Shape.Up ? Facings.Of(id) : (Facings.Of(id) + 2) & 3) == towards)) continue;
            if (!BlockRegistry.Get(id).Replaceable)
                return Refuse(Reason.Blocked, $"Im Weg: {BlockRegistry.Get(id).Name} bei {p.X}, {p.Y}, {p.Z}.");
            if (occupied?.Invoke(p) == true) return Refuse(Reason.Blocked, $"Im Weg: jemand steht bei {p.X}, {p.Y}, {p.Z}.");
            fill.Add(p);
        }
        if (slope != 0 && Headroom(w, kind, cells, slope, facing) is { } blocked) return blocked;
        if (bandsHeld < fill.Count)
        {
            int missing = fill.Count - bandsHeld;
            return Refuse(Reason.Supply, $"{(kind == BeltKind.Rubber ? missing == 1 ? "Es fehlt 1 Gummiförderband" : $"Es fehlen {missing} Gummiförderbänder"
                : missing == 1 ? "Es fehlt 1 Förderband" : $"Es fehlen {missing} Förderbänder")} (gebraucht {fill.Count}, dabei {bandsHeld}).");
        }
        string used = fill.Count == 0 ? "keines gebraucht" : fill.Count == 1 ? "1 Förderband gebraucht" : $"{fill.Count} Förderbänder gebraucht";
        string what = slope == 0 ? "Band gezogen" : slope > 0 ? "Schrägband gezogen (steigend)" : "Schrägband gezogen (fallend)";
        return new Result(Reason.None, $"{what}: {length} Blöcke nach {Facings.Name(facing)}, {used}.", facing, cells, fill, slope);
    }

    /// <summary>
    /// Kopffreiheit: Über jeder Zelle, deren Oberfläche in den Block darüber reicht (jede Schrägzelle und die Rolle an ihrem Fuß, wie die Bahn nach dem Ziehen
    /// steht), müssen <see cref="Belt.HeadRows"/> Blöcke frei sein, sonst stieße der Fahrende an. Null, wenn alles frei ist.
    /// </summary>
    private static Result? Headroom(IBlockAccess w, BeltKind kind, List<BlockPos> cells, int slope, int facing)
    {
        var set = new Dictionary<BlockPos, ushort>();
        foreach (var c in cells) set[c] = IdFor(kind, w.GetBlock(c.X, c.Y, c.Z), slope, facing);
        var planned = new Planned(w, set);
        foreach (var cell in cells)
        {
            var prof = Belt.ProfileAt(planned, cell);
            if (prof.Top <= BandPath.Cell + 1e-9) continue;
            int rows = Belt.HeadRows(prof);
            for (int k = 1; k <= rows; k++)
            {
                var above = cell.Offset(0, k, 0);
                if (!w.IsLoaded(above.X, above.Y, above.Z)) return Refuse(Reason.Blocked, "Der Weg dazwischen ist noch nicht geladen.");
                ushort over = w.GetBlock(above.X, above.Y, above.Z);
                if (BlockRegistry.IsSolid(over))
                    return Refuse(Reason.Blocked, $"Kein Platz über der Schräge: {BlockRegistry.Get(over).Name} bei {above.X}, {above.Y}, {above.Z} (über dem Band bei {cell.X}, {cell.Y}, {cell.Z} müssen {rows} Blöcke frei sein).");
            }
        }
        return null;
    }
}
