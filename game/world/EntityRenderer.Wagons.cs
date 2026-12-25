using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Ein Platz auf einem Fahrzeug der Lorenbahn, wie er gerade im Bild steht: Füße des Mitfahrers im Raum von Godot und in der Welt.</summary>
public readonly record struct WagonSeat(WagonView Wagon, Transform3D At, Vec3d Feet);

/// <summary>
/// Loren und Grubenloks im Bild. Sie werden wie Boote vor allen Figuren gestellt (<see cref="ShowWagons"/>), damit Kamera und Mitfahrer im selben Bild an
/// derselben Stelle sind.
/// </summary>
public partial class EntityRenderer
{
    /// <summary>Weiter als das liegen die Gelenke zweier gekuppelter Fahrzeuge nie auseinander (Blöcke).</summary>
    private const float CoupledReach = 1.1f;

    private static Visual ForWagon(ClientEntity e)
    {
        var rig = new WagonRig(e.Kind == EntityKind.MineLoco ? WagonKind.Loco : WagonKind.Cart);
        return new Visual(rig.Node, false) { Wagon = rig };
    }

    /// <summary>In jedem Bild, nachdem die Fahrzeuge weitergerollt sind.</summary>
    public void ShowWagons(double delta)
    {
        foreach (var w in _client.Wagons.Values)
        {
            if (!_visuals.TryGetValue(w.Id, out var v) || v.Wagon is not { } rig) continue;
            v.Current = w.Position;
            v.Yaw = (float)w.Yaw;
            PlaceWagon(v, w);
            rig.Apply(w, rig.Def.Kind == WagonKind.Loco && Overhung(w), delta);
        }
        foreach (var w in _client.Wagons.Values)
        {
            if (!_visuals.TryGetValue(w.Id, out var v) || v.Wagon is not { } rig) continue;
            Join(w, rig, 1);
            Join(w, rig, -1);
        }
    }

    private void PlaceWagon(Visual v, WagonView w) =>
        v.Node.Transform = new Transform3D(new Basis(Vector3.Up, (float)w.Yaw) * new Basis(Vector3.Right, (float)w.Pitch), _renderer.ToLocal(w.Position));

    /// <summary>Kupplung an diesem Ende (1 vorn, −1 hinten): auf das Fahrzeug gerichtet, das daran hängt.</summary>
    private void Join(WagonView w, WagonRig rig, int end)
    {
        Vector3? best = null;
        float reach = 1, near = CoupledReach;
        if (Coupled(w, end))
        {
            var here = rig.Node.Transform * rig.Pivot(end);
            foreach (var other in _client.Wagons.Values)
            {
                if (other.Id == w.Id || !_visuals.TryGetValue(other.Id, out var v) || v.Wagon is not { } mate) continue;
                for (int at = -1; at <= 1; at += 2)
                {
                    if (!Coupled(other, at)) continue;
                    var there = mate.Node.Transform * mate.Pivot(at);
                    float far = there.DistanceTo(here);
                    if (far >= near) continue;
                    (best, near) = (there, far);
                    reach = (float)(rig.Def.Reach + mate.Def.Reach) + rig.Pivot(1).Z + mate.Pivot(1).Z;
                }
            }
        }
        rig.Couple(end, best, reach);

        static bool Coupled(WagonView w, int end) => (w.Flags & (end > 0 ? WagonFlags.CoupledFront : WagonFlags.CoupledBack)) != 0;
    }

    /// <summary>Stünde der Schornstein hier oder gleich voraus an? Dann klappt er um (Trichter über dem Gleis, niedriger Stollen).</summary>
    private bool Overhung(WagonView w)
    {
        double ahead = w.Speed * 0.55, from = System.Math.Min(0, -ahead) - 0.75, to = System.Math.Max(0, -ahead) - 0.05;
        for (double z = from; z <= to + 0.01; z += 0.35)
        {
            var p = w.ToWorld(new Vec3d(0, 1.15, z)).ToBlockPos();
            if (BlockRegistry.IsSolid(_client.World.GetBlock(p))) return true;
        }
        return false;
    }

    /// <summary>In welchem Fahrzeug fährt dieser Spieler mit, und wo ist sein Platz gerade? Null, wenn in keinem, das man sieht.</summary>
    public WagonSeat? RideOf(int playerId)
    {
        if (playerId == _client.PlayerId) return _client.Riding is { } own ? SeatOn(own) : null;
        foreach (var w in _client.Wagons.Values)
            if (w.Rider == playerId) return SeatOn(w);
        return null;
    }

    private WagonSeat? SeatOn(WagonView w)
    {
        if (!_visuals.TryGetValue(w.Id, out var v) || v.Wagon is not { } rig) return null;
        var s = w.Def.Seat;
        return new WagonSeat(w, rig.Node.Transform.TranslatedLocal(new Vector3((float)s.X, (float)s.Y, (float)s.Z)), w.Seat);
    }

    /// <summary>Die Figur eines Fahrzeugs, für den Probelauf.</summary>
    public WagonRig? WagonRigOf(int id) => _visuals.TryGetValue(id, out var v) ? v.Wagon : null;
}
