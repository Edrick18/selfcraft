using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Ein Boot, wie das Spiel es kennt und zeigt. Fährt man selbst, rechnet <see cref="Hull"/> es in jedem Bild. Alle anderen Boote gleiten:
/// Zwischen den Meldungen fahren sie mit dem gemeldeten Tempo weiter, und der Rest zum gemeldeten Ort verschwindet weich. So zittert nichts,
/// auch wenn die Meldungen ungleichmäßig ankommen.
/// </summary>
public sealed class BoatView
{
    /// <summary>So rasch (je Sekunde) verschwindet der Abstand zur gemeldeten Lage.</summary>
    private const double Follow = 4.5;

    /// <summary>Weiter weg als das springt es dorthin (Blöcke).</summary>
    private const double JumpAbove = 6;

    /// <summary>Ohne neue Meldung fährt es so lange weiter und bleibt dann stehen (Sekunden).</summary>
    private const double Carry = 0.4;

    public BoatView(int id, BoatKind kind, Vec3d position, double yaw)
    {
        Id = id;
        Def = Boats.Get(kind);
        Hull = new BoatBody(Def) { Position = position, Yaw = yaw };
        (Position, Yaw, _heardAt, _heardYaw) = (position, yaw, position, yaw);
    }

    public int Id { get; }
    public BoatDef Def { get; }

    /// <summary>Die eigene Rechnung; nur wenn dieser Spieler fährt, sonst ohne Bedeutung.</summary>
    public BoatBody Hull { get; }

    // Zustand vom Server (BoatStateMsg)
    public int Step { get; private set; }
    public int Added { get; private set; }
    public BoatFlags Flags { get; private set; }
    public float Power { get; private set; } = 1;

    /// <summary>Vorrat des Antriebs und Fang im Schleppnetz, je 0 bis 1.</summary>
    public float Fuel { get; private set; }
    public float Load { get; private set; }
    public int[] Riders { get; private set; } = [];

    /// <summary>Ladesäule, an deren Kabel es hängt.</summary>
    public BlockPos? Cable { get; private set; }
    public bool Finished => Step >= Def.Steps.Length;

    /// <summary>Läuft das Gebläse eines Luftkissenboots? Es braucht Ladung und jemanden am Steuer.</summary>
    public bool Hovering => Def.Hovers && Finished && Power > 0 && Fuel > 0 && Riders is [not 0, ..];

    // Was man sieht
    public Vec3d Position { get; private set; }
    public double Yaw { get; private set; }

    /// <summary>Tempo nach vorn und zur Seite (Blöcke je Sekunde), Drehung (Bogenmaß je Sekunde, positiv nach links).</summary>
    public double Speed { get; private set; }
    public double Slide { get; private set; }
    public double Spin { get; private set; }

    /// <summary>Stelle im Ruderzug (0 bis 1, bis <see cref="BoatBody.StrokePull"/> ist das Blatt im Wasser) und Ausschlag des Ruders nach rechts (−1 bis 1).</summary>
    public double Stroke { get; private set; }
    public double Rudder { get; private set; }

    /// <summary>
    /// Der härteste Anstoß (Tempo) seit dem letzten <see cref="TakeBump"/>, für Klang und Ruck. Das eigene Boot meldet ihn genau, bei fremden
    /// folgt er aus dem plötzlichen Verlust an Fahrt.
    /// </summary>
    public double Bump { get; private set; }

    public double TakeBump()
    {
        double b = Bump;
        Bump = 0;
        return b;
    }

    /// <summary>So laut knackt und bricht gerade Eis am Bug (0 bis 1, 0 nichts Neues); das Bild meldet es, der Klang holt es ab.</summary>
    public float IceCrack { get; set; }
    public float IceCrush { get; set; }

    private Vec3d _heardAt;
    private double _heardYaw, _heardStroke, _age;

    public void Apply(BoatStateMsg m)
    {
        (Step, Added, Flags, Power, Fuel, Load, Riders, Cable) = (m.Step, m.Added, m.Flags, m.Power, m.Fuel, m.Load, m.Riders, m.Cable);
    }

    /// <summary>Meldung über ein Boot, das man nicht selbst fährt.</summary>
    public void Hear(BoatMoveMsg m)
    {
        if (System.Math.Abs(Speed) - System.Math.Abs(m.Speed) > 0.9) Bump = System.Math.Max(Bump, System.Math.Abs(Speed));
        (_heardAt, _heardYaw, _heardStroke, _age) = (m.Position, m.Yaw, m.Stroke, 0);
        (Speed, Slide, Spin, Rudder) = (m.Speed, m.Slide, m.Spin, m.Rudder);
        if ((_heardAt - Position).Length > JumpAbove) (Position, Yaw) = (_heardAt, _heardYaw);
    }

    /// <summary>Ein Bild weiter, ohne eigenen Fahrer.</summary>
    public void Glide(double dt)
    {
        if (dt <= 0) return;
        _age += dt;
        double go = _age < Carry ? dt : 0;
        if (go == 0) Speed = Slide = Spin = 0;
        double sin = System.Math.Sin(_heardYaw), cos = System.Math.Cos(_heardYaw);
        var way = new Vec3d(-sin * Speed + cos * Slide, 0, -cos * Speed - sin * Slide) * go;
        _heardAt += way;
        _heardYaw += Spin * go;
        double k = 1 - System.Math.Exp(-Follow * dt);
        Position += way;
        Position += (_heardAt - Position) * k;
        Yaw += Spin * go;
        Yaw += System.Math.IEEERemainder(_heardYaw - Yaw, 2 * System.Math.PI) * k;
        // Ruderzug: gleichmäßig weiter, dem gemeldeten nach; ruht er dort, wird er zu Ende geführt
        double behind = System.Math.IEEERemainder(_heardStroke - Stroke, 1);
        if (_heardStroke > 0) { _heardStroke = (_heardStroke + go / BoatBody.StrokeSeconds) % 1; Stroke = (Stroke + go / BoatBody.StrokeSeconds + behind * k + 1) % 1; }
        else if (Stroke > 0.02 && Stroke < 0.98) Stroke += dt / BoatBody.StrokeSeconds;
        else Stroke = 0;
    }

    /// <summary>Ab jetzt fährt dieser Spieler: von dort weiter, wo das Boot zu sehen ist.</summary>
    public void TakeHelm()
    {
        (Hull.Position, Hull.Yaw, Hull.Speed, Hull.Slide, Hull.Spin, Hull.Rise) = (Position, Yaw, Speed, Slide, Spin, 0);
    }

    /// <summary>Nach einem Schritt der eigenen Rechnung: Man sieht genau sie.</summary>
    internal void ShowHull(double rudder)
    {
        (Position, Yaw, Speed, Slide, Spin, Stroke) = (Hull.Position, Hull.Yaw, Hull.Speed, Hull.Slide, Hull.Spin, Hull.Stroke);
        Rudder = rudder;
        Bump = System.Math.Max(Bump, Hull.Bump);
        (_heardAt, _heardYaw, _heardStroke, _age) = (Position, Yaw, Stroke, 0);
    }

    public Vec3d SeatAt(int seat) => Boats.SeatAt(Def, seat, Position, Yaw);

    /// <summary>Auf welchem Platz sitzt dieser Spieler? −1: nicht hier.</summary>
    public int SeatOf(int playerId) => System.Array.IndexOf(Riders, playerId);
}
