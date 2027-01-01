using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Klappe einer Zugbrücke an einer Reihe von Scharnierbalken. Flach liegt sie bündig mit dem Boden des Ufers, aufgezogen steht sie senkrecht im Tor. Die Ketten laufen
/// von den äußeren Ecken über zwei Kettenrollen zur Winde. Server und Spiel rechnen dieselbe Fahrt.
/// </summary>
public sealed class Drawbridge(int id, BlockPos hinge, int facing, int width)
{
    public const int MostWidth = 5, MostLength = 8;

    /// <summary>Dicke der Klappe (Blöcke).</summary>
    public const double Thick = 0.18;

    public const double Upright = System.Math.PI / 2;

    /// <summary>Tempo (Bogenmaß je Sekunde): von Hand, mit Welle bei vollem Lauf, und wenn die Kette fehlt und sie heruntersinkt. Vorläufig.</summary>
    public const double HandSpeed = Upright / 9, ShaftSpeed = Upright / 4, FreeSpeed = Upright / 3;

    /// <summary>So weit darf die Winde von den Rollen entfernt sein, so hoch wird über der Reihe nach Rollen gesucht.</summary>
    public const double ChainReach = 14;
    public const int PulleyReach = 12;

    public int Id { get; } = id;

    /// <summary>Der Scharnierbalken mit der kleinsten Querkoordinate; die Reihe geht von dort <see cref="Width"/> Blöcke weit.</summary>
    public BlockPos Hinge { get; } = hinge;

    /// <summary>Dorthin reicht die liegende Klappe (<see cref="Facings.Dir"/>).</summary>
    public int Facing { get; } = facing;

    public int Width { get; } = width;

    /// <summary>Holz je Feld (Holzart + 1), eine Reihe je Block Länge.</summary>
    public byte[] Planks { get; set; } = [];

    public int Length => Planks.Length / Width;

    /// <summary>Winde und Rollen, sobald die Kette hängt; bei einer schmalen Klappe kann es beide Male dieselbe Rolle sein.</summary>
    public (BlockPos Winch, BlockPos Left, BlockPos Right)? Chains { get; set; }

    /// <summary>Winkel (0 liegt, <see cref="Upright"/> steht) und Tempo, mit dem sie sich gerade bewegt (Bogenmaß je Sekunde, negativ hinab).</summary>
    public double Angle { get; set; }
    public double Speed { get; set; }

    public (int X, int Z) Dir => Facings.Dir(Facing);

    /// <summary>Quer zur Klappe, in Richtung wachsender Koordinate.</summary>
    public (int X, int Z) Aside => Dir.X != 0 ? (0, 1) : (1, 0);

    public BlockPos Cell(int across) => Hinge.Offset(Aside.X * across, 0, Aside.Z * across);

    public IEnumerable<BlockPos> Row() => Enumerable.Range(0, Width).Select(Cell);

    public bool Connected => Chains is not null;

    /// <summary>Ein Stück weiter, zwischen liegend und stehend.</summary>
    public void Glide(double dt)
    {
        if (Speed == 0) return;
        Angle = System.Math.Clamp(Angle + Speed * dt, 0, Upright);
    }

    /// <summary>Ein Punkt der Klappe in der Welt: <paramref name="along"/> vom Scharnier, <paramref name="up"/> über der Unterseite, <paramref name="across"/> quer ab der ersten Kante.</summary>
    public Vec3d Point(double along, double up, double across)
    {
        var (c, s) = (System.Math.Cos(Angle), System.Math.Sin(Angle));
        double u = along * c - up * s, y = along * s + up * c;
        return World(u, y, across);
    }

    private Vec3d World(double u, double y, double across)
    {
        var (dx, dz) = Dir;
        var (ax, az) = Aside;
        return new Vec3d(Hinge.X + 0.5 + dx * (0.5 + u) + ax * (across - 0.5), Hinge.Y + 1 - Thick + y, Hinge.Z + 0.5 + dz * (0.5 + u) + az * (across - 0.5));
    }

    /// <summary>Längs (ab dem Scharnier), hoch (ab der Unterseite der liegenden Klappe) und quer.</summary>
    public (double U, double Y, double V) Local(Vec3d p)
    {
        var (dx, dz) = Dir;
        var (ax, az) = Aside;
        double x = p.X - Hinge.X - 0.5, z = p.Z - Hinge.Z - 0.5;
        return (x * dx + z * dz - 0.5, p.Y - Hinge.Y - 1 + Thick, x * ax + z * az + 0.5);
    }

    /// <summary>Berührt der Quader die Klappe bei diesem Winkel?</summary>
    public bool Touches(double x0, double y0, double z0, double x1, double y1, double z1, double? angle = null)
    {
        if (Length == 0) return false;
        var p = Local(new Vec3d(x0, y0, z0));
        var q = Local(new Vec3d(x1, y1, z1));
        if (System.Math.Max(p.V, q.V) <= 0 || System.Math.Min(p.V, q.V) >= Width) return false;
        double u0 = System.Math.Min(p.U, q.U), u1 = System.Math.Max(p.U, q.U), h0 = p.Y, h1 = q.Y, length = Length;
        double a = angle ?? Angle;
        var (c, s) = a <= 0 ? (1.0, 0.0) : a >= Upright ? (0.0, 1.0) : (System.Math.Cos(a), System.Math.Sin(a));
        // Trennachsen: waagerecht, senkrecht, längs und quer zur Klappe
        if (length * c <= u0 || -Thick * s >= u1 || length * s + Thick * c <= h0 || 0 >= h1) return false;
        double lowA = u0 * c + h0 * s, highA = u1 * c + h1 * s, lowN = -u1 * s + h0 * c, highN = -u0 * s + h1 * c;
        return highA > 0 && lowA < length && highN > 0 && lowN < Thick;
    }

    /// <summary>Trifft der Blick die Klappe? Die Entfernung, sonst null.</summary>
    public (double At, int Cell)? Hit(Vec3d eye, Vec3d look, double reach)
    {
        if (Length == 0) return null;
        var e = Local(eye);
        var to = Local(eye + look);
        var (c, s) = (System.Math.Cos(Angle), System.Math.Sin(Angle));
        // in die Ebene der Klappe gedreht ist sie ein Quader
        Vec3d Turn((double U, double Y, double V) p) => new(p.U * c + p.Y * s, -p.U * s + p.Y * c, p.V);
        var from = Turn(e);
        var dir = Turn((to.U - e.U, to.Y - e.Y, to.V - e.V));
        if (new SpanBox(0, 0, 0, Length, Thick, Width).Hit(from, dir, reach) is not { } at) return null;
        var on = from + dir * at;
        int row = System.Math.Clamp((int)System.Math.Floor(on.X), 0, Length - 1), across = System.Math.Clamp((int)System.Math.Floor(on.Z), 0, Width - 1);
        return (at, row * Width + across);
    }

    /// <summary>Alle Blöcke, durch die sie beim Schwenken kommen kann.</summary>
    public IEnumerable<BlockPos> Swept()
    {
        var (dx, dz) = Dir;
        foreach (var cell in Row())
            for (int u = 0; u <= Length; u++)
                for (int y = 0; y <= Length + 1; y++)
                    if (u == 0 || (u - 1) * (u - 1) + (y - 1) * (y - 1) <= (Length + 0.3) * (Length + 0.3))
                        yield return cell.Offset(dx * u, y, dz * u);
    }

    /// <summary>Schneidet sie diesen Block irgendwo auf ihrem Weg, bei diesem Winkel?</summary>
    public bool In(BlockPos p, double? angle = null)
    {
        const double skin = 0.03; // an Nachbarn darf sie entlangstreichen
        return Touches(p.X + skin, p.Y + skin, p.Z + skin, p.X + 1 - skin, p.Y + 1 - skin, p.Z + 1 - skin, angle);
    }

    /// <summary>Wo die Ketten an der Klappe sitzen: an den äußeren Ecken.</summary>
    public Vec3d Corner(bool right) => Point(System.Math.Max(0.3, Length - 0.3), Thick + 0.02, right ? Width - 0.12 : 0.12);

    /// <summary>Über diese Stelle einer Kettenrolle läuft die Kette.</summary>
    public static Vec3d OverPulley(BlockPos pulley) => pulley.Center + new Vec3d(0, 0.28, 0);

    public static Vec3d AtWinch(BlockPos winch) => winch.Center + new Vec3d(0, 0.05, 0);

    /// <summary>So viele Blöcke über dem Scharnier sitzen die Rollen wenigstens: über der Spitze der aufrechten Klappe.</summary>
    public int PulleyHeight => System.Math.Max(2, Length + 1);

    /// <summary>Die Kettenrollen zu dieser Reihe: je eine über oder neben ihren Enden, hoch genug, damit sie ganz aufgeht.</summary>
    public (BlockPos Left, BlockPos Right)? FindPulleys(Func<BlockPos, ushort> block)
    {
        BlockPos? Search(int edge, int beside)
        {
            var (dx, dz) = Dir;
            for (int y = PulleyHeight; y <= PulleyHeight + PulleyReach; y++)
                foreach (int across in (int[])[edge, beside])
                    foreach (int back in (int[])[0, 1, -1])
                        if (Cell(across).Offset(-dx * back, y, -dz * back) is var p && SpanIds.IsPulley(block(p))) return p;
            return null;
        }
        return Search(0, -1) is { } left && Search(Width - 1, Width) is { } right ? (left, right) : null;
    }

    /// <summary>Kettenglieder (Gegenstände) für diese Ketten: von jeder Ecke zur Rolle und weiter zur Winde.</summary>
    public int ChainCost(BlockPos winch, BlockPos left, BlockPos right)
    {
        double length = (OverPulley(left) - Corner(false)).Length + (OverPulley(right) - Corner(true)).Length + (OverPulley(left) - OverPulley(right)).Length
                        + System.Math.Min((OverPulley(left) - AtWinch(winch)).Length, (OverPulley(right) - AtWinch(winch)).Length);
        return System.Math.Max(2, (int)System.Math.Ceiling(length / 3));
    }
}
