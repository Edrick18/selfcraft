using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Lore oder Grubenlok, wie das Spiel sie zeigt. Zwischen den Meldungen des Servers rollt sie mit dem gemeldeten Tempo auf dem Gleis weiter; was
/// zur gemeldeten Stelle fehlt, holt sie entlang des Gleises weich auf. So verlässt sie die Schienen nie, auch nicht in Bögen und auf Steigungen.
/// </summary>
public sealed class WagonView
{
    /// <summary>So rasch (je Sekunde) verschwindet der Abstand zur gemeldeten Stelle.</summary>
    private const double Follow = 4;

    /// <summary>
    /// Aufgeholt wird höchstens mit so viel Tempo mehr oder weniger, im Stand und dazu je Block Fahrt, und dieses Tempo ändert sich höchstens so schnell
    /// (Blöcke je Sekunde und je Sekunde²): Kommt eine Meldung zu spät, wird der Zug sanft langsamer, statt zurückzuspringen.
    /// </summary>
    private const double CatchStanding = 1.2, CatchRolling = 0.25, CatchGain = 10;

    /// <summary>Wird der Zug so viel langsamer auf einmal, ist er angestoßen (Blöcke je Sekunde): Er steht dann sofort, statt durch das Hindernis zu gleiten.</summary>
    private const double Bumped = 1.5;

    /// <summary>Weiter weg als das springt sie dorthin (Blöcke).</summary>
    private const double JumpAbove = 5;

    /// <summary>Ohne neue Meldung rollt sie so lange weiter und bleibt dann stehen (Sekunden).</summary>
    private const double Carry = 2.5;

    public WagonView(int id, WagonKind kind, Vec3d position, double yaw)
    {
        (Id, Def) = (id, Wagons.Get(kind));
        (Position, Yaw, _looseAt, _looseYaw) = (position, yaw, position, yaw);
    }

    public int Id { get; }
    public WagonDef Def { get; }

    // Zustand vom Server (WagonStateMsg)
    public WagonFlags Flags { get; private set; }

    /// <summary>Spieler darin, 0 ist frei.</summary>
    public int Rider { get; private set; }

    /// <summary>Lore: wie voll (0 bis 1) und wovon am meisten.</summary>
    public float Fill { get; private set; }
    public ushort Cargo { get; private set; }

    /// <summary>Lok: Fahrhebel (−1, 0, 1), Dampf, Vorrat, Wasser und Leistung der Maschine (je 0 bis 1).</summary>
    public int Lever { get; private set; }
    public float Steam { get; private set; }
    public float Fuel { get; private set; }
    public float Water { get; private set; }
    public float Work { get; private set; }
    public bool Lit => (Flags & WagonFlags.Lit) != 0;
    public bool Derailed => (Flags & WagonFlags.Derailed) != 0;

    // Was man sieht
    /// <summary>Ort (Boden des Gleises unter der Mitte), Blickwinkel und Neigung (positiv nach vorn ansteigend).</summary>
    public Vec3d Position { get; private set; }
    public double Yaw { get; private set; }
    public double Pitch { get; private set; }

    /// <summary>Tempo nach vorn (Blöcke je Sekunde), so wie man es sieht, und die Strecke, die es im Bild gerollt ist (nach vorn gezählt).</summary>
    public double Speed { get; private set; }
    public double Rolled { get; private set; }

    private TrackSpot? _spot; // gemeldete Stelle, mit dem gemeldeten Tempo fortgeschrieben
    private double _heard, _behind, _age, _catch, _rolling; // gemeldetes Tempo; so weit liegt das Bild hinter der Stelle (nach vorn gezählt), so rasch holt es gerade auf, und so rollt es von selbst
    private double? _waited; // so alt ist die Meldung, die seit dem letzten Bild gelesen wurde
    private Vec3d _looseAt;
    private double _looseYaw;

    public void Apply(WagonStateMsg m)
    {
        (Flags, Rider, Fill, Cargo, Lever) = (m.Flags, m.Rider, m.Fill / 255f, m.Cargo, m.Lever);
        (Steam, Fuel, Water, Work) = (m.Steam / 255f, m.Fuel / 255f, m.Water / 255f, m.Work / 255f);
        if (Derailed && _spot is not null) (_spot, _behind, _catch, _rolling, _heard, _waited, _looseAt, _looseYaw) = (null, 0, 0, 0, 0, null, Position, Yaw);
    }

    /// <summary>
    /// Stelle und Tempo vom Server. <paramref name="waited"/>: so lange ist die Meldung schon da; der Zug ist seitdem weitergerollt. Ohne Angabe kam sie
    /// zum vorigen Bild.
    /// </summary>
    public void Hear(IBlockAccess world, WagonPlace p, double? waited = null)
    {
        _behind = _spot is { } was && Wagons.Along(world, was, p.Spot, JumpAbove) is { } ahead && System.Math.Abs(_behind + ahead) <= JumpAbove ? _behind + ahead : 0;
        (_spot, _heard, _age, _waited) = (p.Spot, p.Speed, 0, waited);
    }

    /// <summary>Neben dem Gleis meldet der Server den Ort wie bei jedem Ding.</summary>
    public void HearLoose(Vec3d at, double yaw) => (_looseAt, _looseYaw) = (at, yaw);

    /// <summary>Ein Bild weiter.</summary>
    public void Glide(IBlockAccess world, double dt)
    {
        if (dt <= 0) return;
        double k = System.Math.Exp(-5 * dt);
        if (_spot is not { } spot)
        {
            Position += (_looseAt - Position) * (1 - k);
            Yaw += System.Math.IEEERemainder(_looseYaw - Yaw, 2 * System.Math.PI) * (1 - k);
            Pitch *= k;
            Speed = 0;
            return;
        }
        double since = _waited ?? dt; // von der Meldung bis zu diesem Bild, sonst vom vorigen Bild an
        _waited = null;
        _age += since;
        double go = _age < Carry ? _heard * since : 0, left;
        (spot, left) = Track.Move(world, spot, go);
        go -= left;
        _spot = spot;
        double speed = _age < Carry && left == 0 ? _heard : 0;
        _rolling = System.Math.Abs(_rolling) - System.Math.Abs(speed) > Bumped ? speed : _rolling + System.Math.Clamp(speed - _rolling, -CatchGain * dt, CatchGain * dt);
        double own = _rolling * dt; // so weit rollt es in diesem Bild von selbst, der Rest ist aufzuholen
        double was = _behind;
        _behind = CatchUp(was + go - own, dt);
        double way = go + was - _behind;
        Rolled += way;
        Speed = way / dt;
        var seen = Track.Move(world, spot, -_behind).Spot;
        (Position, Yaw, Pitch) = Wagons.Pose(Axle(world, seen, Def.Axle), Axle(world, seen, -Def.Axle));
    }

    /// <summary>Was vom Abstand <paramref name="behind"/> zur gemeldeten Stelle nach diesem Bild noch bleibt.</summary>
    private double CatchUp(double behind, double dt)
    {
        double most = CatchStanding + CatchRolling * System.Math.Abs(_heard);
        double want = System.Math.Clamp(behind * Follow, -most, most);
        _catch += System.Math.Clamp(want - _catch, -CatchGain * dt, CatchGain * dt);
        double rest = behind - _catch * dt;
        if (System.Math.Abs(rest) >= 1e-4 && rest > 0 == behind > 0) return rest;
        _catch = 0;
        return 0;
    }

    /// <summary>Wo die Achse steht; hört das bekannte Gleis vorher auf, geht es geradeaus weiter.</summary>
    private static Vec3d Axle(IBlockAccess world, TrackSpot from, double way)
    {
        var (s, left) = Track.Move(world, from, way);
        var (at, ahead) = Track.Place(world.GetBlock(s.Pos.X, s.Pos.Y, s.Pos.Z), s);
        return left == 0 ? at : at + ahead * left;
    }

    public Vec3d ToWorld(Vec3d local) => Wagons.ToWorld(Position, Yaw, Pitch, local);
    public Vec3d ToWagon(Vec3d world) => Wagons.ToWagon(Position, Yaw, Pitch, world);

    /// <summary>Wo die Füße dessen sind, der darin sitzt oder steht.</summary>
    public Vec3d Seat => ToWorld(Def.Seat);
}
