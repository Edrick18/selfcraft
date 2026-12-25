using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Fahrzeuge der Lorenbahn. Die Nummern gehen übers Netz und in den Spielstand.</summary>
public enum WagonKind : byte { Cart = 0, Loco = 1 }

/// <summary>
/// Ein Fahrzeug der Lorenbahn, Maße in Blöcken: <paramref name="Reach"/> von der Mitte bis zur Kupplung (zwei gekuppelte Fahrzeuge stehen um beide
/// Reichweiten auseinander), Kasten mit halber Länge, halber Breite und Höhe über dem Boden des Gleises, <paramref name="Axle"/> die Achsen vor und
/// hinter der Mitte. <paramref name="Seat"/>: Füße des Mitfahrers im Rahmen des Fahrzeugs (vorn ist −Z): In der Lore sitzt er auf einem Brett, auf der Lok steht er.
/// </summary>
public sealed record WagonDef(WagonKind Kind, ushort Item, string Name, double Reach, double HalfLength, double HalfWidth, double Height, double Axle,
    double WheelRadius, double Mass, Vec3d Seat);

/// <summary>
/// Lore und Grubenlok: Maße und Zahlen. Wie ein Zug fährt, rechnet <see cref="Railway"/>. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class Wagons
{
    public static readonly WagonDef Cart = new(WagonKind.Cart, ItemIds.MineCart, "Lore", 0.7, 0.44, 0.36, 0.94, 0.21, 2.3 / 16, 1, new Vec3d(0, 0.64, 0.2));
    public static readonly WagonDef Loco = new(WagonKind.Loco, ItemIds.MineLoco, "Grubenlok", 0.95, 0.68, 0.38, 0.98, 0.3, 2.7 / 16, 4, new Vec3d(0, 0.305, 0.45));

    public static WagonDef Get(WagonKind kind) => kind == WagonKind.Loco ? Loco : Cart;

    /// <summary>Das Fahrzeug, das dieser Gegenstand aufs Gleis setzt, oder null.</summary>
    public static WagonDef? OfItem(ushort item) => item == ItemIds.MineCart ? Cart : item == ItemIds.MineLoco ? Loco : null;

    // ---------------- Zug ----------------

    /// <summary>So viele Loren hängen höchstens zusammen; dazu höchstens eine Lok.</summary>
    public const int MaxCarts = 5;

    /// <summary>
    /// So nah müssen zwei Fahrzeuge beieinander stehen, damit man sie kuppeln kann (Lücke zwischen den Kupplungen, Blöcke). Eine Lore, die man zwei
    /// Gleise hinter der Lok aufsetzt, gehört dazu (Lücke 0,35).
    /// </summary>
    public const double CoupleGap = 0.45;

    // ---------------- Rollen ----------------

    /// <summary>Hangabtrieb (Blöcke je Sekunde²) und Rollwiderstand; auf dem Haltegleis bremst eine Lore ohne Lok stärker und bleibt meist darauf stehen.</summary>
    public const double Gravity = 4, Rolling = 0.6, HaltRolling = 2.6;

    /// <summary>Schneller rollt kein Zug (Blöcke je Sekunde).</summary>
    public const double MaxSpeed = 8;

    /// <summary>Eine volle Lore wiegt so viel mehr als eine leere (Lore leer: 1).</summary>
    public const double FullLoad = 2;

    /// <summary>So kräftig schiebt ein Spieler, und schneller als das wird es davon nicht (Blöcke je Sekunde).</summary>
    public const double PushForce = 5, PushSpeed = 2.4;

    // ---------------- Lok ----------------

    /// <summary>Reisetempo der Lok, Tempo in Bögen (Blöcke je Sekunde), und so stark bremst sie (Blöcke je Sekunde²).</summary>
    public const double TopSpeed = 6, CurveSpeed = 3.6, Brake = 3;

    /// <summary>Zugkraft beim Anfahren und Leistung (Kraft mal Tempo): Ein voller Zug kommt in der Ebene nur auf rund 4,8 Blöcke je Sekunde, bergauf auf knapp 1.</summary>
    public const double Pull = 68, Power = 55;

    /// <summary>Sanfter fährt sie an, als sie könnte (Blöcke je Sekunde²).</summary>
    public const double Start = 1.6;

    /// <summary>So rasch schiebt sie lose Loren an, die ihr im Weg stehen (Blöcke je Sekunde).</summary>
    public const double NudgeSpeed = 1.5;

    /// <summary>Darunter bewegt der Dampf den Zug nicht mehr (Anteil vom vollen Druck).</summary>
    public const double LeastSteam = 0.05;

    // ---------------- Kessel ----------------

    /// <summary>Wasser im Tank (Liter), so viel gibt ein Eimer, und so viel läuft aus einem Wasserrohr neben dem Gleis je Sekunde.</summary>
    public const double TankLitres = 60, BucketLitres = 10, PipeLitres = 2;

    /// <summary>Wasser je Minute unter voller Last.</summary>
    public const double LitresPerMinute = 6;

    /// <summary>Im Stand brennt und verdampft so viel von dem, was volle Last braucht.</summary>
    public const double IdleBurn = 0.15;

    /// <summary>Von kalt bis zum vollen Druck, ohne Feuer wieder auf null, und so lange glimmt die Glut ohne Brennstoff (Sekunden).</summary>
    public const double RaiseSeconds = 25, SinkSeconds = 60, EmberSeconds = 60;

    // ---------------- Selbst fahren ----------------

    /// <summary>So lange hält ein Zug mindestens am Haltegleis, gezählt ab dem letzten Stück, das hinein- oder herauskam (Sekunden).</summary>
    public const double HaltSeconds = 5;

    /// <summary>So lange steht er am Gleisende, bis er umkehrt; so lange wartet er auf einen anderen Zug, ehe er es aufgibt (Sekunden).</summary>
    public const double TurnSeconds = 1.5, WaitSeconds = 8;

    /// <summary>Kehrt er so bald nach einem Halt um (Blöcke), hält er auf dem Rückweg dort nicht noch einmal.</summary>
    public const double SameStop = 40;

    /// <summary>Be- und entladen wird nur, was höchstens so schnell ist (Blöcke je Sekunde).</summary>
    public const double LoadSpeed = 0.6;

    // ---------------- Lage ----------------

    /// <summary>
    /// Ort (Boden des Gleises unter der Mitte), Blickwinkel und Neigung eines Fahrzeugs aus seinen beiden Achsen. <c>Pitch</c> ist positiv, wenn es
    /// nach vorn ansteigt.
    /// </summary>
    public static (Vec3d At, double Yaw, double Pitch) Pose(Vec3d front, Vec3d back)
    {
        var way = front - back;
        return ((front + back) * 0.5, System.Math.Atan2(-way.X, -way.Z), System.Math.Atan2(way.Y, System.Math.Sqrt(way.X * way.X + way.Z * way.Z)));
    }

    /// <summary>Eine Stelle im Rahmen des Fahrzeugs (vorn ist −Z, der Boden des Gleises Y 0) in der Welt.</summary>
    public static Vec3d ToWorld(Vec3d at, double yaw, double pitch, Vec3d local)
    {
        double ps = System.Math.Sin(pitch), pc = System.Math.Cos(pitch);
        // erst neigen (um X), dann drehen (um Y)
        var p = new Vec3d(local.X, local.Y * pc - local.Z * ps, local.Z * pc + local.Y * ps);
        double s = System.Math.Sin(yaw), c = System.Math.Cos(yaw);
        return at + new Vec3d(p.X * c + p.Z * s, p.Y, p.Z * c - p.X * s);
    }

    /// <summary>Eine Stelle der Welt im Rahmen des Fahrzeugs; Gegenstück zu <see cref="ToWorld"/>.</summary>
    public static Vec3d ToWagon(Vec3d at, double yaw, double pitch, Vec3d world)
    {
        var d = world - at;
        double s = System.Math.Sin(yaw), c = System.Math.Cos(yaw);
        var p = new Vec3d(d.X * c - d.Z * s, d.Y, d.Z * c + d.X * s);
        double ps = System.Math.Sin(pitch), pc = System.Math.Cos(pitch);
        return new Vec3d(p.X, p.Y * pc + p.Z * ps, p.Z * pc - p.Y * ps);
    }

    /// <summary>Waagerechter Abstand eines Punkts vom Kasten (0 darin).</summary>
    public static double Gap(WagonDef def, Vec3d local)
    {
        double x = System.Math.Max(0, System.Math.Abs(local.X) - def.HalfWidth), z = System.Math.Max(0, System.Math.Abs(local.Z) - def.HalfLength);
        return System.Math.Sqrt(x * x + z * z);
    }

    /// <summary>
    /// Die Kupplung reicht vom Kasten bis zum Ende des Fahrzeugs, so weit zu beiden Seiten und so hoch (Blöcke): Wer dorthin zeigt, meint sie.
    /// </summary>
    public const double CouplingWidth = 0.3, CouplingHeight = 0.6;

    /// <summary>
    /// Weg auf dem Gleis von einer Stelle zur anderen, nach vorn gezählt, höchstens <paramref name="most"/> Blöcke in jede Richtung; null, wenn sie dort nicht
    /// liegt oder das Fahrzeug andersherum steht. Auf einem Kreis der kürzere Weg.
    /// </summary>
    public static double? Along(IBlockAccess world, TrackSpot from, TrackSpot to, double most)
    {
        ushort Id(BlockPos p) => world.GetBlock(p.X, p.Y, p.Z);
        static bool Same(TrackSpot a, TrackSpot b) => a.Pos == b.Pos && a.From == b.From && a.To == b.To;
        double? Ahead(TrackSpot a, TrackSpot b)
        {
            if (Same(a, b) && b.At >= a.At) return b.At - a.At;
            double way = -a.At;
            while (way < most)
            {
                ushort id = Id(a.Pos);
                way += Track.Length(id, a.From, a.To);
                if (Track.Next(world, a.Pos, id, a.To) is not { } n) return null;
                a = new TrackSpot(n.Pos, n.From, n.To, 0);
                if (Same(a, b)) return way + b.At;
            }
            return null;
        }
        double? ahead = Ahead(from, to), back = Ahead(Track.Turned(Id(from.Pos), from), Track.Turned(Id(to.Pos), to));
        return ahead is null ? -back : back is null || ahead <= back ? ahead : -back;
    }

    /// <summary>Wo der Fahrhebel der Lok steht (Rahmen der Lok): der Kasten, den man dafür anklickt.</summary>
    public static readonly Vec3d LeverFrom = new(0.2, 0.57, 0), LeverTo = new(0.4, 1.02, 0.42);

    /// <summary>Kessel und Wasserkästen, davor und darüber verdecken sie den Hebel (Rahmen der Lok).</summary>
    public static readonly Vec3d BoilerFrom = new(-0.37, 0, -0.68), BoilerTo = new(0.37, 0.84, 0.08);

    /// <summary>Feuertür und Esse der Lok (Rahmen der Lok): dort glüht und raucht es.</summary>
    public static readonly Vec3d FireDoor = new(0, 0.49, 0.31);
}
