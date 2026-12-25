using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Gleise verlegen: Ein neues Gleis richtet sich nach seinen Nachbarn (<see cref="Lay"/>) und dreht Nachbarn mit, die noch ein freies Ende
/// haben (<see cref="Turns"/>). Mit Gleisen in der Hand wächst ein liegendes an seinem freien Ende weiter (<see cref="Extend"/>). Reine Rechnung.
/// </summary>
public static partial class Rails
{
    /// <summary>So viele Gleise weit sucht ein Klick auf eine Strecke nach ihrem freien Ende (vorläufig, Claude; der Server prüft die Reichweite).</summary>
    public const int ExtendReach = 8;

    /// <summary>Der Gegenstand zum Block.</summary>
    public static ushort ItemOf(ushort id) => Modern.ItemOf(id);

    /// <summary>Hat das Gleis an dieser Seite ein Ende?</summary>
    public static bool Ends(ushort id, int side) => Track.Exit(id, side) is not null;

    /// <summary>Hat es dort ein Ende, und schließt daran ein anderes Gleis an?</summary>
    public static bool Joined(IBlockAccess world, BlockPos pos, ushort id, int side) => Ends(id, side) && Track.Next(world, pos, id, side) is not null;

    /// <summary>Gerades Gleis, das zu dieser Seite führt.</summary>
    public static ushort Straight(int side) => (ushort)(Rail + (side & 1));

    /// <summary>Steigung, die zu dieser Seite hinaufführt.</summary>
    public static ushort Slope(int side) => (ushort)(Rail + 2 + (side & 3));

    /// <summary>Ist es eine Steigung?</summary>
    public static bool IsSlope(ushort id) => id >= Rail + 2 && id < Rail + 6;

    /// <summary>Bogen zwischen zwei Seiten, die im rechten Winkel zueinander liegen.</summary>
    public static ushort Curve(int a, int b) => (ushort)(Rail + 6 + ((a + 1 & 3) == (b & 3) ? a : b));

    public static ushort Halting(int side) => (ushort)(Halt + (side & 1));

    /// <summary>Prellbock, in den man von dieser Seite hineinfährt.</summary>
    public static ushort Stop(int from) => (ushort)(Buffer + (from & 3));

    public static ushort Points(int tip, bool right, bool set = false) => (ushort)(Switch + (tip & 3) + (right ? 4 : 0) + (set ? 8 : 0));

    /// <summary>Dieselbe Weiche, umgestellt.</summary>
    public static ushort Thrown(ushort id) => (ushort)(Switch + ((id - Switch) ^ 8));

    // ---------------- Verlegen ----------------

    /// <summary>
    /// Kennung, mit der <paramref name="item"/> an dieser Stelle liegt. Ein Nachbar, der schon herzeigt, zählt am meisten, dann einer, der sich
    /// herdrehen lässt; steht einer fest, wird quer dazu nur in Blickrichtung gedreht, sonst knickten zwei Strecken nebeneinander zueinander ab.
    /// Gerade geht vor Bogen, eine Steigung gibt es nur zu einem Gleis eine Stufe höher. Ohne Nachbarn liegt es in Blickrichtung, die Spitze der
    /// Weiche und die offene Seite des Prellbocks zeigen zum Spieler; <paramref name="right"/>: auf diese Seite der Weiche hat er gezielt.
    /// </summary>
    public static ushort Lay(IBlockAccess world, BlockPos pos, int look, ushort item = Rail, bool right = true)
    {
        item = ItemOf(item);
        int count = item == Rail ? RailStates : item == Switch ? SwitchStates / 2 : item == Halt ? HaltStates : BufferStates;
        bool sure = false;
        for (int n = 0; n < count && !sure; n++)
            for (int side = 0; side < 4; side++) sure |= Meet(world, pos, (ushort)(item + n), side).Fit == Pointing;
        ushort best = item;
        int most = int.MinValue;
        for (int n = 0; n < count; n++)
        {
            var id = (ushort)(item + n);
            if (Score(world, pos, id, look & 3, sure, right) is not { } score || score <= most) continue;
            (best, most) = (id, score);
        }
        return best;
    }

    /// <summary>Was an einem Ende liegt: nichts, ein Gleis, das sich herdrehen lässt, eines, das schon herzeigt.</summary>
    private const int Nothing = 0, Turnable = 1, Pointing = 2;

    /// <summary>Wie gut die Form hierher passt; null: gar nicht.</summary>
    private static int? Score(IBlockAccess world, BlockPos pos, ushort id, int look, bool sure, bool right)
    {
        bool straight = IsRail(id) && id < Curve(0, 1), looked = false;
        int score = straight ? 2 : 0;
        for (int side = 0; side < 4; side++)
        {
            if (!Ends(id, side)) continue;
            looked |= side == look;
            int fit = Meet(world, pos, id, side).Fit;
            if (Track.HighAt(id, side) && (fit == Nothing || !Open(world, pos))) return null;
            score += fit switch { Pointing => 8, Turnable => !IsRail(id) || straight || !sure || side == look ? 4 : -1, _ => 0 };
        }
        if (IsSwitch(id))
        {
            var (tip, branch, _) = Track.SwitchOf(id);
            if (tip == (look ^ 2)) score += 5;
            if (branch == (look + (right ? 1 : 3) & 3)) score++;
        }
        else if (IsBuffer(id) ? Ends(id, look ^ 2) : looked) score++;
        return score;
    }

    /// <summary>Was an dieser Seite an das Gleis anschließt oder anschließen könnte, und wie es dann liegt.</summary>
    private static (int Fit, BlockPos At, ushort Id) Meet(IBlockAccess world, BlockPos pos, ushort id, int side)
    {
        if (!Ends(id, side)) return default;
        var (dx, dz) = Facings.Dir(side);
        bool high = Track.HighAt(id, side);
        var level = pos.Offset(dx, high ? 1 : 0, dz);
        // Zwei Steigungen mit der Spitze gegeneinander fahren zwar, von selbst entsteht so ein Buckel aber nicht
        if (Track.Next(world, pos, id, side) is { } n && !(high && n.Pos.Y == pos.Y)) return (Pointing, n.Pos, world.GetBlock(n.Pos.X, n.Pos.Y, n.Pos.Z));
        if (Turned(world, level, side ^ 2, high: false) is { } same) return (Turnable, level, same);
        var low = level.Offset(0, -1, 0);
        return !high && Turned(world, low, side ^ 2, high: true) is { } under ? (Turnable, low, under) : default;
    }

    /// <summary>
    /// Wie das Gleis bei <paramref name="at"/> liegen muss, damit es zu dieser Seite führt (<paramref name="high"/>: dort eine Stufe höher), ohne
    /// einen Anschluss zu verlieren. Null: Es hat schon zwei, die Form gibt es nicht, oder es ist kein einfaches Gleis.
    /// </summary>
    private static ushort? Turned(IBlockAccess world, BlockPos at, int side, bool high)
    {
        ushort id = world.GetBlock(at.X, at.Y, at.Z);
        if (!IsRail(id)) return null;
        int? link = null;
        for (int d = 0; d < 4; d++)
        {
            if (!Joined(world, at, id, d)) continue;
            if (link is not null || d == side) return null;
            link = d;
        }
        bool climbs = link is { } up && Track.HighAt(id, up);
        if (high) return !climbs && (link ?? side ^ 2) == (side ^ 2) && Open(world, at) ? Slope(side) : null;
        if (link is not { } other || other == (side ^ 2)) return climbs ? Slope(side ^ 2) : Straight(side);
        return climbs ? null : Curve(side, other);
    }

    /// <summary>Kommt ein Fahrzeug über dieser Stelle durch (Steigung)?</summary>
    private static bool Open(IBlockAccess world, BlockPos pos) => !BlockRegistry.IsSolid(world.GetBlock(pos.X, pos.Y + 1, pos.Z));

    /// <summary>Nachbarn, die sich zu einem neuen Gleis hindrehen: Ort und neue Kennung.</summary>
    public static List<(BlockPos At, ushort Id)> Turns(IBlockAccess world, BlockPos pos, ushort id)
    {
        var list = new List<(BlockPos, ushort)>();
        for (int side = 0; side < 4; side++)
            if (Meet(world, pos, id, side) is (Turnable, var at, var now)) list.Add((at, now));
        return list;
    }

    // ---------------- Verlängern ----------------

    /// <summary>
    /// Wo das nächste Gleis hinkommt, wenn man mit <paramref name="item"/> in der Hand auf ein liegendes klickt: an sein freies Ende, zuerst an das
    /// in Blickrichtung (<paramref name="yaw"/> wie beim Spieler), an einer Stufe hinauf oder hinab. Hat es keines, geht es am Ende der Strecke
    /// weiter, auf die man blickt. Null: Hier geht es nicht weiter.
    /// </summary>
    /// <param name="run">
    /// Bei gehaltener Taste geht es weiter wie angefangen: 1 vom Spieler weg, −1 auf ihn zu, 0 noch offen. Zurück kommt dieselbe Zahl.
    /// </param>
    public static (BlockPos At, int Run)? Extend(IBlockAccess world, BlockPos pos, ushort item, double yaw, int run = 0)
    {
        double lx = -System.Math.Sin(yaw), lz = -System.Math.Cos(yaw);
        double Ahead(int side)
        {
            var (x, z) = Facings.Dir(side);
            return x * lx + z * lz;
        }
        int Way(int side) => Ahead(side) >= 0 ? 1 : -1;
        ushort id = world.GetBlock(pos.X, pos.Y, pos.Z);
        int[] sides = [.. Enumerable.Range(0, 4).Where(d => Ends(id, d)).OrderByDescending(Ahead)];
        foreach (int side in sides)
            if (run * Way(side) >= 0 && !Joined(world, pos, id, side) && Beyond(world, pos, id, side, item) is { } next) return (next, Way(side));
        if (run < 0 || sides.Length == 0 || Way(sides[0]) < 0) return null;
        int to = sides[0];
        for (int i = 0; i < ExtendReach && to != Track.End; i++)
        {
            if (Track.Next(world, pos, id, to) is not { } n) return Beyond(world, pos, id, to, item) is { } end ? (end, 1) : null;
            (pos, to) = (n.Pos, n.To);
            id = world.GetBlock(pos.X, pos.Y, pos.Z);
        }
        return null;
    }

    /// <summary>Die Stelle hinter einem freien Ende, an der ein Gleis liegen und anschließen kann.</summary>
    private static BlockPos? Beyond(IBlockAccess world, BlockPos pos, ushort id, int side, ushort item)
    {
        var (dx, dz) = Facings.Dir(side);
        bool high = Track.HighAt(id, side);
        var level = pos.Offset(dx, high ? 1 : 0, dz);
        if (Free(world, level))
        {
            if (Carries(world, level.Offset(0, -1, 0))) return level;
            var low = level.Offset(0, -1, 0);
            return !high && IsRail(item) && Free(world, low) && Carries(world, low.Offset(0, -1, 0)) ? low : null;
        }
        var up = level.Offset(0, 1, 0);
        return !high && Free(world, up) && Chiseled.Supports(world, level) && Turned(world, pos, side, high: true) is not null ? up : null;
    }

    /// <summary>Hält ein Gleis auf diesem Block? Auf festem Boden, und auf einem Trichter: Der leert die Fahrzeuge darüber.</summary>
    public static bool Carries(IBlockAccess world, BlockPos below) => Chiseled.Supports(world, below) || world.GetBlock(below.X, below.Y, below.Z) == BlockIds.Hopper;

    private static bool Free(IBlockAccess world, BlockPos p) =>
        world.IsLoaded(p.X, p.Y, p.Z) && WorldConstants.IsInsideHeight(p.Y) && BlockRegistry.Get(world.GetBlock(p.X, p.Y, p.Z)).Replaceable;

    // ---------------- Körper und Blick ----------------

    /// <summary>Der Hebel der Weiche mit seiner Laterne: so breit (quer zum Gleis), so hoch und von hier bis hier längs, gezählt vom Ende an der Spitze (Pixel).</summary>
    public const int LeverWide = 2, LeverHigh = 12, LeverFrom = 1, LeverTo = 12;

    /// <summary>Signaltafel am Haltegleis: ebenso, in der Mitte des Gleises.</summary>
    public const int BoardWide = 2, BoardHigh = 13;

    private static readonly GateBox[] Bed = [new(0, 0, 0, 16, 3, 16)];

    /// <summary>Steigung nach Norden: der Blick trifft vier Stufen, damit man das Gleis darüber und den Boden daneben noch anklicken kann.</summary>
    private static readonly GateBox[] Climb = [new(0, 0, 12, 16, 5, 16), new(0, 0, 8, 16, 9, 12), new(0, 0, 4, 16, 13, 8), new(0, 0, 0, 16, 16, 4)];

    /// <summary>Weiche mit der Spitze nach Süden: der Hebel steht dem Abzweig gegenüber.</summary>
    private static GateBox[] SwitchBody(bool right) =>
        [Bed[0], new((byte)(right ? 0 : 16 - LeverWide), 3, 16 - LeverTo, (byte)(right ? LeverWide : 16), LeverHigh, 16 - LeverFrom)];

    /// <summary>Prellbock, in den man von Süden hineinfährt.</summary>
    private static readonly GateBox[] StopBody = [Bed[0], new(0, 3, 1, 16, 11, 8)];

    /// <summary>Eine viertel Drehung im Uhrzeigersinn je Schritt: Norden wird Osten.</summary>
    private static GateBox[] Quarter(int turns, GateBox[] boxes)
    {
        for (; (turns & 3) != 0; turns--)
            boxes = [.. boxes.Select(b => new GateBox((byte)(16 - b.Z1), b.Y0, b.X0, (byte)(16 - b.Z0), b.Y1, b.X1))];
        return boxes;
    }

    private static readonly GateBox[][] BoxesOf = [.. Enumerable.Range(0, Buffer + BufferStates - Rail).Select(n => (ushort)(Rail + n) switch
    {
        >= Rail + 2 and < Rail + 6 => Quarter(n - 2, Climb),
        var id when IsSwitch(id) => Track.SwitchOf(id) is var (tip, branch, _) ? Quarter(tip + 2, SwitchBody(branch == (tip + 3 & 3))) : Bed,
        var id when IsHalt(id) => [Bed[0], id == Halt ? new(0, 3, 7, BoardWide, BoardHigh, 9) : new(7, 3, 0, 9, BoardHigh, BoardWide)],
        var id when IsBuffer(id) => Quarter(id - Buffer + 2, StopBody),
        _ => Bed,
    })];

    /// <summary>Kästen für Körper und Blick (<see cref="Bodies.Boxes"/>); fest ist nur der Prellbock.</summary>
    public static IReadOnlyList<GateBox> Boxes(ushort id) => BoxesOf[id - Rail];

    /// <summary>Zeigt der Blick auf den Hebel der Weiche und nicht auf ihre Gleise?</summary>
    public static bool AtLever(ushort id, PlaceSpot spot)
    {
        if (!IsSwitch(id)) return false;
        var lever = Boxes(id)[1];
        return spot.X >= lever.X0 && spot.X < lever.X1 && spot.Z >= lever.Z0 && spot.Z < lever.Z1;
    }
}
