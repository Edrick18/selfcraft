using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Regeln der Rohrpost: wer sich mit wem verbindet, wie sich ein Rohr beim Setzen biegt, wie viel eine Büchse trägt und wie weit ein Gebläse reicht.
/// Alle Zahlen sind eigene.
/// </summary>
public static class Tubes
{
    /// <summary>So schnell fliegt eine Büchse bei vollem Druck (Blöcke je Sekunde).</summary>
    public const double Speed = 10;

    /// <summary>So viele Rohrblöcke versorgt ein Gebläse bei voller Kraft; mehrere am selben Netz zählen zusammen.</summary>
    public const int Reach = 128;

    /// <summary>Unter diesem Anteil des vollen Drucks bleiben die Büchsen stehen.</summary>
    public const double LeastPressure = 0.25;

    /// <summary>Kraft an der Welle und Watt des elektrischen Gebläses; so viel hat der Motor Kraft mehr als die Welle.</summary>
    public const int ShaftDemand = 4;
    public const double Watts = 90, ElectricStrength = 2;

    /// <summary>Sekunden zwischen zwei Büchsen aus derselben Sendestation.</summary>
    public const double Interval = 1;

    public const int MostPieces = 16;

    /// <summary>So viel trägt eine Büchse: einen Viertelstapel, mindestens ein Stück, höchstens <see cref="MostPieces"/>.</summary>
    public static int LoadOf(ushort item) => System.Math.Clamp(ItemRegistry.MaxStack(item) / 4, 1, MostPieces);

    /// <summary>Anschlüsse dieses Blocks als Maske der sechs Seiten: das Rohr an seinen Enden, die Weiche überall, die Geräte überall außer vorn (Gebläse auch nicht an der Welle).</summary>
    public static int PortsOf(ushort id)
    {
        if (PipeIds.IsTube(id))
        {
            var (a, b) = PipeIds.WayOf(id);
            return 1 << a | 1 << b;
        }
        if (PipeIds.IsSwitch(id)) return 63;
        if (!PipeIds.IsMachine(id)) return 0;
        int front = PipeIds.FrontOf(id);
        return 63 & ~(1 << front) & ~(PipeIds.IsBlower(id) ? 1 << (front ^ 1) : 0);
    }

    /// <summary>Geht es von <paramref name="from"/> auf der Seite <paramref name="dir"/> in den Nachbarn?</summary>
    public static bool Joined(ushort from, ushort to, int dir) => (PortsOf(from) >> dir & 1) != 0 && (PortsOf(to) >> (dir ^ 1) & 1) != 0;

    private static bool IsLoose(IBlockAccess w, BlockPos pos, ushort tube, int end) => PowerNet.Step(pos, end) is var n && !Joined(tube, w.GetBlock(n.X, n.Y, n.Z), end);

    /// <summary>
    /// Das Rohr an dieser Stelle: Es nimmt die Anschlüsse, die schon auf es zeigen, und das lose Ende des angeklickten Rohrs. Fehlt eines, läuft es gerade weiter; ganz allein
    /// steht es von der angeklickten Fläche ab oder liegt in Blickrichtung. <paramref name="face"/> zählt wie <see cref="StorageParts.FaceOf"/>, 255 heißt unbekannt.
    /// </summary>
    public static ushort TubeFor(IBlockAccess w, BlockPos pos, TubeStuff stuff, int look, int face)
    {
        int clicked = face is >= 0 and < 6 ? face ^ 1 : -1; // dort liegt der Block, auf den geklickt wurde
        Span<int> rank = stackalloc int[6];
        for (int d = 0; d < 6; d++)
        {
            var n = PowerNet.Step(pos, d);
            ushort id = w.GetBlock(n.X, n.Y, n.Z);
            if ((PortsOf(id) >> (d ^ 1) & 1) != 0) rank[d] = PipeIds.IsTube(id) ? 4 : 2; // ein Rohrende, das hierher zeigt, geht vor Geräten und Weichen
            else if (d == clicked && PipeIds.IsTube(id) && LooseEnd(w, n, id, d ^ 1) >= 0) rank[d] = 1;
            if (d == clicked && rank[d] > 0) rank[d] += 4;
        }
        int a = -1, b = -1;
        for (int d = 0; d < 6; d++)
            if (rank[d] > 0 && (a < 0 || rank[d] > rank[a])) a = d;
        if (a < 0) a = face is >= 0 and < 6 && face is not (2 or 3) ? face : PowerNet.FacingDir(look);
        for (int d = 0; d < 6; d++)
            if (d != a && rank[d] > 0 && (b < 0 || rank[d] > rank[b] || rank[d] == rank[b] && d == (a ^ 1))) b = d;
        return PipeIds.Tube(stuff, a, b < 0 ? a ^ 1 : b);
    }

    /// <summary>Welches Ende dieses Rohrs noch ins Leere zeigt und sich nach <paramref name="toward"/> biegen ließe, −1: keines. Das gerade gegenüber bleibt am liebsten, wo es ist.</summary>
    public static int LooseEnd(IBlockAccess w, BlockPos pos, ushort tube, int toward)
    {
        var (a, b) = PipeIds.WayOf(tube);
        if (a == toward || b == toward) return -1; // zeigt schon dorthin
        bool la = IsLoose(w, pos, tube, a), lb = IsLoose(w, pos, tube, b);
        return la && (!lb || b == (toward ^ 1)) ? a : lb ? b : -1;
    }

    /// <summary>Das Rohr bei <paramref name="pos"/> mit seinem losen Ende nach <paramref name="toward"/> gebogen; unverändert, wenn es keines hat.</summary>
    public static ushort Bent(IBlockAccess w, BlockPos pos, ushort tube, int toward)
    {
        int loose = PipeIds.IsTube(tube) ? LooseEnd(w, pos, tube, toward) : -1;
        if (loose < 0) return tube;
        var (a, b) = PipeIds.WayOf(tube);
        return PipeIds.Tube(PipeIds.StuffOf(tube), loose == a ? b : a, toward);
    }

    /// <summary>Was eine Weiche im Bild verbindet.</summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> neighbor)
    {
        int mask = 0;
        for (int d = 0; d < 6; d++)
        {
            var (dx, dy, dz) = PowerNet.Dirs[d];
            if (Joined(id, neighbor(dx, dy, dz), d)) mask |= 1 << d;
        }
        return mask;
    }

    /// <summary>So viel vom vollen Druck hat ein Netz aus <paramref name="cells"/> Rohrblöcken mit Gebläsen dieser Stärke.</summary>
    public static double Pressure(int cells, double strength) => strength <= 0 ? 0 : System.Math.Min(1, strength * Reach / System.Math.Max(1, cells));

    /// <summary>Wie weit eine Büchse auf ihrem Weg durch die Blöcke ist: die Stelle in Pixeln im Block und die Richtung, in die sie fliegt.</summary>
    public static (Vec3d At, Vec3d Way) Place(BlockPos start, IReadOnlyList<byte> way, double progress)
    {
        progress = System.Math.Clamp(progress, 0, way.Count);
        int cell = System.Math.Min((int)progress, System.Math.Max(0, way.Count - 1));
        var at = start.Center;
        for (int i = 0; i < cell; i++) at += Step(way[i]);
        if (way.Count == 0) return (at, new Vec3d(0, 1, 0));
        // je halber Block: von der Mitte zur Grenze, dann von der Grenze zur Mitte; an einer Ecke rundet ein Viertelkreis ab
        double t = progress - cell;
        var ahead = Step(way[cell]);
        if (t < 0.5)
        {
            var before = cell > 0 ? Step(way[cell - 1]) : ahead;
            return Corner(at, before, ahead, t + 0.5);
        }
        var after = cell + 1 < way.Count ? Step(way[cell + 1]) : ahead;
        return Corner(at + ahead, ahead, after, t - 0.5);
    }

    private static Vec3d Step(int dir) => PowerNet.Dirs[dir] is var d ? new Vec3d(d.Item1, d.Item2, d.Item3) : default;

    /// <summary>Weg durch einen Block mit der Mitte <paramref name="mid"/>: herein längs <paramref name="into"/>, hinaus längs <paramref name="off"/>; <paramref name="t"/> von 0 bis 1.</summary>
    private static (Vec3d, Vec3d) Corner(Vec3d mid, Vec3d into, Vec3d off, double t)
    {
        if (into == off || into == off * -1) return (mid + into * (t < 0.5 || into == off ? t - 0.5 : 0.5 - t), into);
        double a = t * System.Math.PI / 2, s = System.Math.Sin(a) * 0.5, c = System.Math.Cos(a) * 0.5;
        // Viertelkreis um die Ecke zwischen beiden Seiten
        return (mid - into * 0.5 + off * 0.5 + into * s - off * c, into * System.Math.Cos(a) + off * System.Math.Sin(a));
    }
}
