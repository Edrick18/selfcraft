using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Boote auf der Seite des Spiels: wo sie sind, wer darin sitzt, und die eigene Fahrt.</summary>
public sealed partial class GameClient
{
    /// <summary>Alle bekannten Boote nach ihrer Kennung (dieselbe wie in <see cref="Entities"/>).</summary>
    public Dictionary<int, BoatView> Boats { get; } = new();

    /// <summary>Das Boot, in dem dieser Spieler sitzt, und auf welchem Platz (0 fährt); sonst null.</summary>
    public (BoatView Boat, int Seat)? Aboard => _seat is { } s && Boats.TryGetValue(s.Boat, out var b) ? (b, s.Seat) : null;

    private (int Boat, int Seat)? _seat;
    private double _boatSend, _boatIdle;
    private BoatMoveMsg? _boatSent;

    /// <summary>Wind jetzt; dieselbe Rechnung wie beim Server (<see cref="Winds"/>).</summary>
    public Wind Wind => Winds.At(Calendar, Weather.Precipitation);

    /// <summary>So oft meldet der Fahrer sein Boot (Sekunden); steht es, genügt ein Lebenszeichen.</summary>
    private const double BoatSendEvery = 0.05, BoatIdleEvery = 0.5;

    /// <summary>Der Fahrer rechnet in höchstens so langen Schritten (Sekunden).</summary>
    private const double BoatStep = 1 / 60.0;

    /// <summary>Alle Boote ein Bild weiter, außer dem, das man selbst fährt (<see cref="Drive"/>).</summary>
    public void GlideBoats(double dt)
    {
        foreach (var b in Boats.Values)
            if (!(_seat is { Seat: 0 } s && s.Boat == b.Id && b.Finished)) b.Glide(dt);
    }

    /// <summary>Das eigene Boot fahren und melden. Tut nichts, wenn man nicht am Steuer eines fertigen Boots sitzt.</summary>
    public void Drive(in HelmWish wish, double dt)
    {
        if (Aboard is not { Seat: 0, Boat: { Finished: true } boat } || dt <= 0) return;
        var hull = boat.Hull;
        var input = BoatHelm.Input(boat.Def, boat.Flags, hull.Yaw, wish with { Paddle = BoatHelm.HasPaddle(Inventory.SelectedStack, OffHand) }, Wind, boat.Power, boat.Load);
        int steps = System.Math.Max(1, (int)System.Math.Ceiling(dt / BoatStep - 1e-6));
        for (int i = 0; i < steps; i++)
        {
            hull.Step(World, input, dt / steps);
            boat.ShowHull(input.Turn);
        }
        _boatSend -= dt;
        _boatIdle += dt;
        if (_boatSend > 0) return;
        _boatSend = System.Math.Max(0, _boatSend + BoatSendEvery);
        var now = new BoatMoveMsg(boat.Id, hull.Position, (float)hull.Yaw, (float)hull.Speed, (float)hull.Slide, (float)hull.Spin, (float)hull.Stroke, (float)input.Turn);
        if (now == _boatSent && _boatIdle < BoatIdleEvery) return;
        _boatIdle = 0;
        _boatSent = now;
        if (Entities.TryGetValue(boat.Id, out var e)) (e.Position, e.Yaw) = (now.Position, now.Yaw);
        Report(now);
    }

    /// <summary>Die Lage des eigenen Boots an den Server; er prüft sie.</summary>
    public void Report(BoatMoveMsg move) => _conn.Send(move);

    public void BoatAction(BoatAct act) => _conn.Send(new BoatActMsg(act));

    private void Handle(IMessage msg, Action<ClientEvent> onEvent)
    {
        switch (msg)
        {
            case BoatStateMsg m:
                if (Boats.TryGetValue(m.BoatId, out var changed)) changed.Apply(m);
                break;
            case BoatMoveMsg m:
                if (!Boats.TryGetValue(m.BoatId, out var moved)) break;
                if (Entities.TryGetValue(m.BoatId, out var e)) (e.Position, e.Yaw) = (m.Position, m.Yaw);
                if (_seat is not { Seat: 0 } mine || mine.Boat != m.BoatId) moved.Hear(m);
                break;
            case BoatSeatMsg m:
                _seat = m.BoatId == 0 ? null : (m.BoatId, m.Seat);
                _boatSent = null;
                if (m.Seat == 0 && Boats.TryGetValue(m.BoatId, out var taken)) taken.TakeHelm();
                onEvent(new ClientEvent.SeatChanged());
                break;
            case BoatPushMsg m:
                if (!Boats.TryGetValue(m.BoatId, out var pushed)) break;
                (pushed.Hull.Position, pushed.Hull.Yaw, pushed.Hull.Speed, pushed.Hull.Slide, pushed.Hull.Spin) = (m.Position, m.Yaw, m.Speed, 0, 0);
                pushed.ShowHull(0);
                break;
        }
    }

    /// <summary>Ein Boot ist in Sicht gekommen oder verschwunden.</summary>
    private void KnowBoat(ClientEntity e)
    {
        if (e.Kind == EntityKind.Boat && e.ItemId < Core.World.Boats.All.Length) Boats[e.Id] = new BoatView(e.Id, (BoatKind)e.ItemId, e.Position, e.Yaw);
    }

    /// <summary>Wo der Blickstrahl ein Boot trifft (gedrehter Quader), oder null.</summary>
    private double? HitBoat(BoatView boat, Vec3d eye, Vec3d dir)
    {
        var o = Core.World.Boats.ToBoat(boat.Position, boat.Yaw, eye);
        var d = Core.World.Boats.ToBoat(default, boat.Yaw, dir);
        var def = boat.Def;
        return RayBox(o, d, new Vec3d(-def.HalfWidth, 0, -def.HalfLength), new Vec3d(def.HalfWidth, def.Height, def.HalfLength));
    }

    /// <summary>
    /// Die Wasserfläche auf dem Blickstrahl innerhalb von <paramref name="reach"/>, wenn nichts Festes davor liegt: dort setzt man ein Boot.
    /// </summary>
    public BlockPos? AimAtWater(Vec3d eye, Vec3d dir, double reach) =>
        VoxelRaycast.Cast(World, eye, dir, reach, id => BlockRegistry.IsLiquid(id) || VoxelRaycast.IsSelectable(id)) is { } hit
        && BlockRegistry.IsLiquid(World.GetBlock(hit.Block)) ? hit.Block : null;
}
