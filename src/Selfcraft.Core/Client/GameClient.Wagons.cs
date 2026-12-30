using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Worauf man an einem Fahrzeug zeigt.</summary>
public enum WagonPart : byte { Body, Lever, CouplingFront, CouplingBack }

/// <summary>Lorenbahn auf der Seite des Spiels: wo die Fahrzeuge sind, wer darin sitzt, worauf man zeigt und wen man anschiebt.</summary>
public sealed partial class GameClient
{
    /// <summary>Alle bekannten Loren und Loks nach ihrer Kennung (dieselbe wie in <see cref="Entities"/>).</summary>
    public Dictionary<int, WagonView> Wagons { get; } = new();

    /// <summary>Das Fahrzeug, in dem dieser Spieler sitzt; sonst null.</summary>
    public WagonView? Riding => Wagons.GetValueOrDefault(_wagonSeat);

    /// <summary>So oft meldet das Spiel Schieben und Fahren, solange es andauert (Sekunden).</summary>
    private const double WagonSendEvery = 0.1;

    private int _wagonSeat;
    private double _pushWait, _driveWait;
    private int _wish;

    /// <summary>Alle Fahrzeuge ein Bild weiter.</summary>
    public void GlideWagons(double dt)
    {
        foreach (var w in Wagons.Values) w.Glide(World, dt);
        _pushWait -= dt;
        _driveWait -= dt;
    }

    /// <summary>Der Fahrer der Lok will vor (1), zurück (−1) oder nichts (0). Gemeldet wird jeder Wechsel und alle Weile, solange er will.</summary>
    public void DriveWagon(int wish)
    {
        if (Riding is not { Def.Kind: WagonKind.Loco } || wish == _wish && (wish == 0 || _driveWait > 0)) return;
        (_wish, _driveWait) = (wish, WagonSendEvery);
        _conn.Send(new WagonActMsg(WagonAct.Drive, _wagonSeat, (sbyte)wish));
    }

    public void LeaveWagon() => _conn.Send(new WagonActMsg(WagonAct.Leave, _wagonSeat));

    /// <summary>Fahrhebel: 1 vor, −1 zurück, 0 Halt, 2 umlegen, 3 in die andere Richtung umlegen.</summary>
    public void PullLever(int wagon, int value) => _conn.Send(new WagonActMsg(WagonAct.Lever, wagon, (sbyte)value));

    /// <summary>Kupplung vorn (1) oder hinten (−1) ein- oder aushängen.</summary>
    public void CoupleWagon(int wagon, int end) => _conn.Send(new WagonActMsg(WagonAct.Couple, wagon, (sbyte)end));

    /// <summary>
    /// Hält einen Spieler aus den Fahrzeugen heraus: <c>Out</c> ist der Weg, der ihn vor den Kasten stellt, null, wenn er keinem im Weg ist. Geht er
    /// dagegen (<paramref name="wish"/>, waagerecht), schiebt er es an.
    /// </summary>
    public Vec3d? KeepOffWagons(Vec3d feet, Vec3d wish)
    {
        foreach (var w in Wagons.Values)
        {
            if (w.Id == _wagonSeat || (w.Position - feet).Length > 4) continue;
            var local = w.ToWagon(feet);
            double wide = w.Def.HalfWidth + PlayerBody.HalfWidth, far = w.Def.HalfLength + PlayerBody.HalfWidth;
            if (System.Math.Abs(local.X) >= wide || System.Math.Abs(local.Z) >= far || local.Y >= w.Def.Height || local.Y <= -PlayerBody.Height) continue;
            double x = wide - System.Math.Abs(local.X), z = far - System.Math.Abs(local.Z);
            if (wish.X * wish.X + wish.Z * wish.Z > 0.01 && _pushWait <= 0)
            {
                _pushWait = WagonSendEvery;
                _conn.Send(new WagonActMsg(WagonAct.Push, w.Id, 0, (float)wish.X, (float)wish.Z));
            }
            // Auf dem kürzesten Weg hinaus; ist dort eine Wand, auf dem nächsten
            Vec3d side = new(local.X >= 0 ? x : -x, 0, 0), along = new(0, 0, local.Z >= 0 ? z : -z);
            Vec3d other = new(local.X >= 0 ? x - 2 * wide : 2 * wide - x, 0, 0);
            foreach (var step in x < z ? (Vec3d[])[side, along, other] : [along, side, other])
            {
                var way = Core.World.Wagons.ToWorld(default, w.Yaw, 0, step);
                if (!PlayerBody.Collides(World, feet + way)) return way;
            }
            return Vec3d.Zero;
        }
        return null;
    }

    private void HandleWagons(IMessage msg, Action<ClientEvent> onEvent)
    {
        switch (msg)
        {
            case WagonStateMsg m:
                if (Wagons.TryGetValue(m.WagonId, out var changed)) changed.Apply(m);
                break;
            case WagonMoveMsg m:
                foreach (var p in m.Cars)
                    if (Wagons.TryGetValue(p.Id, out var moved)) moved.Hear(World, p, _conn.Waited);
                break;
            case WagonSeatMsg m:
                (_wagonSeat, _wish) = (m.WagonId, 0);
                onEvent(new ClientEvent.SeatChanged());
                break;
        }
    }

    /// <summary>Ein Fahrzeug ist in Sicht gekommen.</summary>
    private void KnowWagon(ClientEntity e)
    {
        if (Creatures.IsWagon(e.Kind)) Wagons[e.Id] = new WagonView(e.Id, e.Kind == EntityKind.MineLoco ? WagonKind.Loco : WagonKind.Cart, e.Position, e.Yaw);
    }

    /// <summary>Trifft der Blick dieses Fahrzeug? Vom eigenen zählt nur der Fahrhebel, sonst stünde es einem überall im Weg.</summary>
    private double? HitWagon(WagonView w, Vec3d eye, Vec3d dir) => AimAt(w, eye, dir) is { } aim && (w.Id != _wagonSeat || aim.Part == WagonPart.Lever) ? aim.Distance : null;

    /// <summary>Was der Blickstrahl an diesem Fahrzeug zuerst trifft, oder null.</summary>
    public static (WagonPart Part, double Distance)? AimAt(WagonView w, Vec3d eye, Vec3d dir)
    {
        var o = w.ToWagon(eye);
        var d = Core.World.Wagons.ToWagon(default, w.Yaw, w.Pitch, dir);
        var def = w.Def;
        (WagonPart, double)? best = null;
        void Try(WagonPart part, Vec3d lo, Vec3d hi)
        {
            if (RayBox(o, d, lo, hi) is { } far && (best is null || far < best.Value.Item2)) best = (part, far);
        }
        double end = def.Reach, wide = Core.World.Wagons.CouplingWidth, high = Core.World.Wagons.CouplingHeight, box = def.HalfLength;
        Try(WagonPart.Body, new Vec3d(-def.HalfWidth, 0, -box), new Vec3d(def.HalfWidth, def.Height, box));
        Try(WagonPart.CouplingFront, new Vec3d(-wide, 0, -end), new Vec3d(wide, high, -box - 0.001));
        Try(WagonPart.CouplingBack, new Vec3d(-wide, 0, box + 0.001), new Vec3d(wide, high, end));
        // der Hebel steht im Kasten: Er gilt, solange ihn nicht der Kessel verdeckt
        if (def.Kind == WagonKind.Loco && RayBox(o, d, Core.World.Wagons.LeverFrom, Core.World.Wagons.LeverTo) is { } lever
            && !(RayBox(o, d, Core.World.Wagons.BoilerFrom, Core.World.Wagons.BoilerTo) < lever)) return (WagonPart.Lever, lever);
        return best;
    }
}
