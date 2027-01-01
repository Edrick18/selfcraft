using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Was der Blick an Gespanntem trifft: die Art, seine Nummer, das Brett oder Feld dort und die Entfernung.</summary>
public readonly record struct SpanAim(SpanSort Sort, int Id, int Cell, double Distance);

/// <summary>Ein Wurfhaken in der Luft und seit wann (Sekunden).</summary>
public sealed class HookFlight(HookFlightMsg msg)
{
    /// <summary>So lange (Sekunden) braucht ein Haken, der nicht gefasst hat, zurück in die Hand.</summary>
    public const double Back = 0.9;

    public HookFlightMsg Msg { get; } = msg;
    public double Age { get; internal set; }

    /// <summary>Wo er jetzt ist und wohin seine Spitze zeigt; <paramref name="hand"/>: von dort kam er.</summary>
    public (Vec3d At, Vec3d Way) Spot(Vec3d hand)
    {
        double t = System.Math.Min(Age, Msg.Time);
        var at = HookRope.Flight(Msg.From, Msg.Look, t);
        if (Age <= Msg.Time || Msg.Holds) return (at, Msg.Look * HookRope.ThrowSpeed - new Vec3d(0, HookRope.Gravity * t, 0));
        double s = System.Math.Clamp((Age - Msg.Time) / Back, 0, 1);
        return (at + (hand - at) * (s * s), at - hand);
    }

    public bool Done => Age > Msg.Time + (Msg.Holds ? 0.3 : Back);
}

/// <summary>Hängebrücken, Zugbrücken, Seilbahnen und Wurfhaken auf der Seite des Spiels; sie selbst stehen in der Welt (<see cref="ChunkMap.Spans"/>).</summary>
public sealed partial class GameClient
{
    /// <summary>Rückstand eines Fahrzeugs oder einer Klappe auf die letzte Meldung und das gezeigte Tempo.</summary>
    private sealed class SpanGlide { public double Owed, V; }

    private readonly Dictionary<int, SpanGlide> _carGlides = new(), _flapGlides = new();
    private readonly Dictionary<int, BridgeSway> _sways = new();
    private readonly Dictionary<int, Vec3d> _walked = new();
    private readonly List<HookFlight> _hookFlights = [];

    /// <summary>Hier hat dieser Spieler das erste Ende von Seil, Kette oder Stahlseil angebunden.</summary>
    public BlockPos? SpanStart { get; private set; }

    public IReadOnlyList<HookFlight> HookFlights => _hookFlights;

    public bool IsThrowing(int player) => _hookFlights.Exists(f => f.Msg.Player == player);

    public void SpanDo(SpanAct act, int id = 0, BlockPos pos = default, int value = 0, Vec3d look = default) => SendContent(new SpanActMsg(act, id, pos, value, look));

    internal void ApplySpans(ContentMsg msg)
    {
        var spans = World.Spans;
        switch (msg)
        {
            case BridgeMsg m: spans.Put(m.Bridge); break;
            case CableMsg m: spans.Put(m.Cable); break;
            case HookMsg m:
                spans.Put(m.Hook);
                // der geworfene sitzt jetzt dort; sonst wären kurz zwei zu sehen
                if (_hookFlights.Find(f => f.Msg.Holds && (HookRope.Flight(f.Msg.From, f.Msg.Look, f.Msg.Time) - m.Hook.Line().From).Length < 8) is { } landed) _hookFlights.Remove(landed);
                break;
            case SpanStartMsg m: SpanStart = m.At; break;
            case HookFlightMsg m: _hookFlights.Add(new HookFlight(m)); break;
            case FlapMsg m: HearFlap(spans, m); break;
            case CarMsg m: HearCar(spans, m); break;
            case SpanGoneMsg m:
                switch (m.Sort)
                {
                    case SpanSort.Bridge: spans.RemoveBridge(m.Id); _sways.Remove(m.Id); break;
                    case SpanSort.Flap: spans.RemoveFlap(m.Id); _flapGlides.Remove(m.Id); break;
                    case SpanSort.Cable: spans.RemoveCable(m.Id); break;
                    case SpanSort.Car: spans.RemoveCar(m.Id); _carGlides.Remove(m.Id); break;
                    case SpanSort.Hook: spans.RemoveHook(m.Id); break;
                }
                break;
        }
    }

    /// <summary>Kleine Abstände zur Meldung holt die Klappe unmerklich auf; eine andere Form kommt neu in die Welt.</summary>
    private void HearFlap(SpanMap spans, FlapMsg m)
    {
        var told = m.Make();
        if (spans.Flap(m.Id) is not { } known || known.Hinge != told.Hinge || known.Width != told.Width || known.Facing != told.Facing || known.Length != told.Length)
        {
            spans.Put(told);
            _flapGlides[m.Id] = new SpanGlide();
            return;
        }
        if (!known.Planks.AsSpan().SequenceEqual(told.Planks)) known.Planks = told.Planks;
        if (known.Chains != told.Chains) known.Chains = told.Chains;
        double off = told.Angle - known.Angle;
        known.Speed = told.Speed;
        if (System.Math.Abs(off) > 0.3) (known.Angle, off) = (told.Angle, 0);
        _flapGlides[m.Id].Owed = off;
    }

    private void HearCar(SpanMap spans, CarMsg m)
    {
        if (spans.Car(m.Id) is not { } car || car.Home != m.Home || car.Kind != m.Car)
        {
            car = new CableCar(m.Id, m.Car, m.Home) { D = m.D };
            _carGlides[m.Id] = new SpanGlide { V = m.Speed };
            spans.Put(car);
        }
        var glide = _carGlides[m.Id];
        double off = m.D - car.D;
        if (System.Math.Abs(off) > 4) (car.D, glide.V, off) = (m.D, m.Speed, 0);
        glide.Owed = off;
        (car.Speed, car.Goal, car.Riders) = (m.Speed, m.Goal, m.Riders);
        if (!car.Cargo.AsSpan().SequenceEqual(m.Cargo)) car.Cargo = m.Cargo;
    }

    /// <summary>
    /// Alles Gespannte ein Bild weiter; vor der Bewegung des Spielers aufrufen. <paramref name="walkers"/>: wer gerade wo steht (Kennung, Füße, Gewicht in Menschen), für das
    /// Nachgeben der Hängebrücken.
    /// </summary>
    public void GlideSpans(double dt, IEnumerable<(int Who, Vec3d Feet, double Weight)> walkers)
    {
        var spans = World.Spans;
        foreach (var flap in spans.Flaps)
        {
            flap.Glide(dt);
            if (_flapGlides.TryGetValue(flap.Id, out var g) && g.Owed != 0)
            {
                double part = System.Math.Abs(g.Owed) < 1e-4 ? g.Owed : g.Owed * System.Math.Min(1, 6 * dt);
                flap.Angle = System.Math.Clamp(flap.Angle + part, 0, Drawbridge.Upright);
                g.Owed -= part;
                if (flap.Speed == 0 && g.Owed == 0) flap.Angle = flap.Angle < 1e-3 ? 0 : flap.Angle > Drawbridge.Upright - 1e-3 ? Drawbridge.Upright : flap.Angle;
            }
        }
        foreach (var car in spans.Cars)
        {
            if (spans.LineFrom(car.Home) is not { } line || !_carGlides.TryGetValue(car.Id, out var g)) continue;
            g.V += System.Math.Clamp(car.Speed - g.V, -3 * dt, 3 * dt);
            double part = System.Math.Abs(g.Owed) < 1e-4 ? g.Owed : g.Owed * System.Math.Min(1, 2.5 * dt);
            g.Owed -= part;
            car.D = System.Math.Clamp(car.D + g.V * dt + part, CableCar.Stop, line.Length - CableCar.Stop);
        }
        for (int i = _hookFlights.Count - 1; i >= 0; i--)
            if ((_hookFlights[i].Age += dt) > 0 && _hookFlights[i].Done) _hookFlights.RemoveAt(i);
        SwayBridges(spans, walkers, dt);
    }

    private void SwayBridges(SpanMap spans, IEnumerable<(int Who, Vec3d Feet, double Weight)> walkers, double dt)
    {
        if (spans.Bridges.Count == 0) return;
        var on = new Dictionary<int, List<(int, double, double, double)>>();
        var seen = new Dictionary<int, Vec3d>();
        foreach (var (who, feet, weight) in walkers)
        {
            if (spans.BridgeUnder(feet) is not var (bridge, at)) continue;
            double speed = _walked.TryGetValue(who, out var was) && dt > 0 ? System.Math.Min(8, ((feet - was) with { Y = 0 }).Length / dt) : 0;
            seen[who] = feet;
            if (!on.TryGetValue(bridge.Id, out var list)) on[bridge.Id] = list = [];
            list.Add((who, at, weight, speed));
        }
        _walked.Clear();
        foreach (var (who, feet) in seen) _walked[who] = feet;
        foreach (var bridge in spans.Bridges)
        {
            bool loaded = on.TryGetValue(bridge.Id, out var list);
            if (!_sways.TryGetValue(bridge.Id, out var sway))
            {
                if (!loaded) continue;
                _sways[bridge.Id] = sway = new BridgeSway();
            }
            sway.Update(bridge, list ?? [], dt);
            if (!sway.Moves) _sways.Remove(bridge.Id);
        }
    }

    /// <summary>Wie eine Brücke gerade schwankt; null, wenn sie ruhig hängt.</summary>
    public BridgeSway? SwayOf(int bridge) => _sways.GetValueOrDefault(bridge);

    /// <summary>Um so viel ist zu verschieben, was hier auf einer schwankenden Hängebrücke steht; sonst nichts.</summary>
    public Vec3d SwayAt(Vec3d feet)
    {
        if (_sways.Count == 0 || World.Spans.BridgeUnder(feet, 1.5) is not var (bridge, at) || SwayOf(bridge.Id) is not { } sway) return Vec3d.Zero;
        var (down, across) = sway.Offset(bridge, at);
        return bridge.World(0, -down, across);
    }

    /// <summary>Gondel und Platz eines Spielers, oder null.</summary>
    public (CableCar Car, CableLine Line, int Seat)? CarSeatOf(int player)
    {
        foreach (var car in World.Spans.Cars)
            if (car.Kind == CarKind.Gondola && System.Array.IndexOf(car.Riders, player) is var seat and >= 0 && World.Spans.LineFrom(car.Home) is { } line) return (car, line, seat);
        return null;
    }

    /// <summary>Das nächste Gespannte im Blick.</summary>
    public SpanAim? AimSpans(Vec3d eye, Vec3d look, double reach)
    {
        var spans = World.Spans;
        SpanAim? best = null;
        void Try(SpanSort sort, int id, int cell, double? at)
        {
            if (at is not { } d || d >= reach) return;
            (best, reach) = (new SpanAim(sort, id, cell, d), d);
        }
        foreach (var b in spans.Bridges) if (b.Hit(eye, look, reach) is var (at, board)) Try(SpanSort.Bridge, b.Id, board, at);
        foreach (var f in spans.Flaps)
            if ((f.Hinge.Center - eye).Length < reach + f.Length * 2 + f.Width + 2 && f.Hit(eye, look, reach) is var (at, cell)) Try(SpanSort.Flap, f.Id, cell, at);
        foreach (var h in spans.Hooks) Try(SpanSort.Hook, h.Id, 0, h.Hit(eye, look, reach));
        foreach (var c in spans.Cars)
            if (spans.LineFrom(c.Home) is { } line && (c.Floor(line) - eye).Length < reach + 4) Try(SpanSort.Car, c.Id, 0, c.Hit(line, c.D, eye, look, reach));
        foreach (var c in spans.Cables)
            if (c.Nearest(eye).Off < reach + 1) Try(SpanSort.Cable, c.Id, 0, c.Hit(eye, look, reach));
        return best;
    }
}
