using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

/// <summary>Ballone und Stürze auf der Seite des Spiels. Ein Ballon fährt zwischen den Meldungen mit seinem Tempo weiter und holt den Rest weich auf.</summary>
public sealed partial class GameClient
{
    /// <summary>Rückstand eines Ballons auf die letzte Meldung, das gezeigte Tempo und die gezeigte Füllung.</summary>
    private sealed class BalloonGlide { public Vec3d Owed, V; public double Fill; }

    private readonly Dictionary<int, Balloon> _balloons = new();
    private readonly Dictionary<int, BalloonGlide> _balloonGlides = new();
    private readonly Dictionary<int, double> _tumbles = new();

    public IReadOnlyCollection<Balloon> Balloons => _balloons.Values;

    public Balloon? BalloonOf(int id) => _balloons.GetValueOrDefault(id);

    public void BalloonDo(BalloonAct act, int id = 0, Vec3d at = default, int value = 0) => SendContent(new BalloonActMsg(act, id, at, value));

    internal void ApplyTravel(ContentMsg msg)
    {
        switch (msg)
        {
            case BalloonMsg m: HearBalloon(m); break;
            case BalloonGoneMsg m:
                _balloons.Remove(m.Id);
                _balloonGlides.Remove(m.Id);
                break;
            case SpillMsg m: _tumbles[m.Player] = Skimming.SpillSeconds; break;
        }
    }

    private void HearBalloon(BalloonMsg m)
    {
        if (!_balloons.TryGetValue(m.Id, out var b))
        {
            _balloons[m.Id] = b = new Balloon(m.Id, m.At, m.Yaw);
            _balloonGlides[m.Id] = new BalloonGlide { V = m.Velocity, Fill = m.Fill };
        }
        var glide = _balloonGlides[m.Id];
        double shown = b.Fill;
        m.Into(b);
        glide.Fill = m.Fill;
        if (System.Math.Abs(shown - m.Fill) < 0.2) b.Fill = shown;
        glide.Owed = m.At - b.Position;
        if (glide.Owed.Length > 8) (b.Position, glide.V, glide.Owed) = (m.At, m.Velocity, Vec3d.Zero);
    }

    /// <summary>So schnell (Blöcke je Sekunde) gleicht die Anzeige eine Abweichung vom Server höchstens aus (vorläufig).</summary>
    private const double CatchUp = 5;

    /// <summary>Alle Ballone ein Bild weiter; vor der Bewegung des Spielers aufrufen.</summary>
    public void GlideBalloons(double dt)
    {
        foreach (var b in _balloons.Values)
        {
            var g = _balloonGlides[b.Id];
            g.V += (b.Velocity - g.V) * System.Math.Min(1, 4 * dt);
            if (b.Velocity == Vec3d.Zero && g.V.Length < 0.02) g.V = Vec3d.Zero;
            double owed = g.Owed.Length; // nach einer Stockung des Servers sanft aufholen, nie schneller als CatchUp
            var part = owed < 1e-4 ? g.Owed : g.Owed * System.Math.Min(1, System.Math.Min(2.5, CatchUp / owed) * dt);
            g.Owed -= part;
            b.Position += g.V * dt + part;
            b.Fill += System.Math.Clamp(g.Fill - b.Fill, -0.12 * dt, 0.12 * dt);
        }
        if (_tumbles.Count > 0)
            foreach (int id in _tumbles.Keys.ToList())
                if ((_tumbles[id] -= dt) <= 0) _tumbles.Remove(id);
    }

    /// <summary>So lange (Sekunden) liegt dieser Mitspieler noch nach einem Sturz; 0: Er steht.</summary>
    public double TumbleOf(int player) => _tumbles.GetValueOrDefault(player);

    /// <summary>Ballon und Platz eines Spielers, oder null.</summary>
    public (Balloon Balloon, int Seat)? BalloonSeatOf(int player)
    {
        foreach (var b in _balloons.Values)
            if (System.Array.IndexOf(b.Riders, player) is var seat and >= 0) return (b, seat);
        return null;
    }

    /// <summary>Der nächste Korb im Blick und seine Entfernung.</summary>
    public (Balloon Balloon, double Distance)? AimBalloon(Vec3d eye, Vec3d look, double reach)
    {
        (Balloon, double)? best = null;
        foreach (var b in _balloons.Values)
            if ((b.Position - eye).Length < reach + 3 && b.Hit(eye, look, reach) is { } d) (best, reach) = ((b, d), d);
        return best;
    }
}
