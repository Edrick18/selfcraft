using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Eine Aufzugsplattform, wie das Spiel sie zeigt. Sie fährt hier in jedem Bild weiter; was der Server meldet, gleicht sie weich ab.</summary>
public sealed class ElevatorView
{
    internal ElevatorView(ElevatorMsg m)
    {
        (Id, Deck, Y, V, Target, Speed) = (m.Id, m.Deck, m.Y, m.V, m.Target, m.Speed);
        Body = new MovingDeck { X0 = m.Deck.X0, Z0 = m.Deck.Z0, X1 = m.Deck.X0 + 2, Z1 = m.Deck.Z0 + 2, Thick = Elevators.Thick, Top = m.Y + Elevators.Thick };
    }

    public int Id { get; }
    public ElevatorDeck Deck { get; }

    /// <summary>Unterkante und Tempo.</summary>
    public double Y { get; private set; }
    public double V { get; private set; }

    /// <summary>Die Platte, auf der der Spieler steht.</summary>
    public MovingDeck Body { get; }

    /// <summary>So lange (Sekunden) steht sie schon still.</summary>
    public double Still { get; private set; }

    private double Target { get; set; }
    private double Speed { get; set; }

    // So viel fehlt noch zu dem, was der Server zuletzt gemeldet hat; es verteilt sich auf einen Augenblick
    private double _owed;

    /// <summary>Größere Abstände (Blöcke) sind kein Verzug mehr: Dort springt sie.</summary>
    private const double Jump = 1.5;

    private const double CatchUp = 5;

    internal void Hear(ElevatorMsg m)
    {
        (Target, Speed) = (m.Target, m.Speed);
        double off = m.Y - Y;
        if (System.Math.Abs(off) > Jump) (Y, V, _owed) = (m.Y, m.V, 0);
        else
        {
            // Den gewöhnlichen Verzug lässt es stehen, sonst ruckte es bei jeder Nachricht; am Ende hält es von selbst an derselben Stelle
            _owed = m.V != 0 && System.Math.Abs(off) > 0.15 ? off : 0;
            if (System.Math.Abs(m.V - V) > 0.5) V = m.V;
        }
        Body.Top = Y + Elevators.Thick;
    }

    internal void Step(double dt)
    {
        double y = Y, v = V;
        if (_owed != 0)
        {
            double part = _owed * System.Math.Min(1, CatchUp * dt);
            if (System.Math.Abs(_owed) < 0.0005) part = _owed;
            y += part;
            _owed -= part;
        }
        Elevators.Step(ref y, ref v, Target, Speed, dt);
        (Y, V) = (y, v);
        Still = v == 0 ? Still + dt : 0;
        if (v == 0 && y == Target) _owed = 0;
        Body.Top = Y + Elevators.Thick;
    }
}

public sealed partial class GameClient
{
    private readonly Dictionary<int, ElevatorView> _elevators = new();

    /// <summary>Alle Aufzugsplattformen der Welt nach Nummer.</summary>
    public IReadOnlyDictionary<int, ElevatorView> Lifts => _elevators;

    internal void ApplyElevator(ContentMsg msg)
    {
        if (msg is ElevatorGoneMsg gone) _elevators.Remove(gone.Id);
        else if (msg is ElevatorMsg m)
        {
            if (_elevators.TryGetValue(m.Id, out var known) && known.Deck == m.Deck) known.Hear(m);
            else _elevators[m.Id] = new ElevatorView(m);
        }
    }

    /// <summary>Ein Bild weiter; vor der Bewegung des Spielers aufrufen.</summary>
    public void GlideElevators(double dt)
    {
        foreach (var e in _elevators.Values)
            for (double left = dt; left > 1e-9; left -= 1.0 / 60) e.Step(System.Math.Min(left, 1.0 / 60));
    }

    /// <summary>Die Plattformen nahe dieser Stelle.</summary>
    public IReadOnlyList<MovingDeck> DecksNear(Vec3d at) =>
        _elevators.Count == 0 ? [] : [.. _elevators.Values.Where(e => e.Deck.Over(at.X, at.Z, 4)).Select(e => e.Body)];

    /// <summary>
    /// Steht das, was hier gezeigt werden soll, auf einer fahrenden Plattform, gehört es genau auf ihre Oberkante: Seine Stelle kommt etwas später vom Server als
    /// ihre, sonst schwebte es darüber oder stäke darin.
    /// </summary>
    public Vec3d OnElevator(Vec3d at)
    {
        foreach (var e in _elevators.Values)
            if (e.Still < 0.6 && e.Deck.Over(at.X, at.Z) && System.Math.Abs(at.Y - e.Body.Top) < 0.7) return at with { Y = e.Body.Top };
        return at;
    }

    /// <summary>Die Plattform im Blick und was man an ihr trifft.</summary>
    public (ElevatorView View, ElevatorPart Part, double Distance)? AimElevator(Vec3d eye, Vec3d look, double reach)
    {
        (ElevatorView, ElevatorPart, double)? best = null;
        foreach (var e in _elevators.Values)
            if (e.Deck.Over(eye.X, eye.Z, reach) && Elevators.Aim(e.Deck, e.Y, eye, look, reach) is { } hit)
            {
                reach = hit.Distance;
                best = (e, hit.Part, hit.Distance);
            }
        return best;
    }

    public void PullElevator(int id, ElevatorPart part) => SendContent(new ElevatorUseMsg(id, part, false));

    public void TakeElevator(int id) => SendContent(new ElevatorUseMsg(id, ElevatorPart.Deck, true));
}
