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
    private const double Follow = 5;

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
    private double _heard, _behind, _age; // gemeldetes Tempo; so weit liegt das Bild hinter der Stelle (nach vorn gezählt)
    private Vec3d _looseAt;
    private double _looseYaw;

    public void Apply(WagonStateMsg m)
    {
        (Flags, Rider, Fill, Cargo, Lever) = (m.Flags, m.Rider, m.Fill / 255f, m.Cargo, m.Lever);
        (Steam, Fuel, Water, Work) = (m.Steam / 255f, m.Fuel / 255f, m.Water / 255f, m.Work / 255f);
        if (Derailed && _spot is not null) (_spot, _behind, _heard, _looseAt, _looseYaw) = (null, 0, 0, Position, Yaw);
    }

    /// <summary>Stelle und Tempo vom Server.</summary>
    public void Hear(IBlockAccess world, WagonPlace p)
    {
        _behind = _spot is { } was && Wagons.Along(world, was, p.Spot, JumpAbove) is { } ahead && System.Math.Abs(_behind + ahead) <= JumpAbove ? _behind + ahead : 0;
        (_spot, _heard, _age) = (p.Spot, p.Speed, 0);
    }

    /// <summary>Neben dem Gleis meldet der Server den Ort wie bei jedem Ding.</summary>
    public void HearLoose(Vec3d at, double yaw) => (_looseAt, _looseYaw) = (at, yaw);

    /// <summary>Ein Bild weiter.</summary>
    public void Glide(IBlockAccess world, double dt)
    {
        if (dt <= 0) return;
        double k = System.Math.Exp(-Follow * dt);
        if (_spot is not { } spot)
        {
            Position += (_looseAt - Position) * (1 - k);
            Yaw += System.Math.IEEERemainder(_looseYaw - Yaw, 2 * System.Math.PI) * (1 - k);
            Pitch *= k;
            Speed = 0;
            return;
        }
        _age += dt;
        double go = _age < Carry ? _heard * dt : 0, left;
        (spot, left) = Track.Move(world, spot, go);
        go -= left;
        _spot = spot;
        double rest = System.Math.Abs(_behind) < 1e-4 ? 0 : _behind * k, way = go + _behind - rest;
        _behind = rest;
        Rolled += way;
        Speed = way / dt;
        var seen = Track.Move(world, spot, -rest).Spot;
        (Position, Yaw, Pitch) = Wagons.Pose(Axle(world, seen, Def.Axle), Axle(world, seen, -Def.Axle));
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
