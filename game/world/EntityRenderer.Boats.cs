using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Ein Platz im Boot, wie er gerade im Bild steht. <paramref name="At"/>: Füße dessen, der dort sitzt, im Raum von Godot, mit allem Wiegen;
/// <paramref name="Feet"/>: dieselbe Stelle in der Welt.
/// </summary>
public readonly record struct BoatSeat(BoatView Boat, int Seat, Transform3D At, Vec3d Feet);

/// <summary>
/// Boote im Bild. Sie werden vor allen Figuren gestellt (<see cref="ShowBoats"/>, aufgerufen von GameSession), damit Kamera und Mitspieler im selben
/// Bild an derselben Stelle sitzen und nichts nachläuft.
/// </summary>
public partial class EntityRenderer
{
    private static Visual ForBoat(ClientEntity e)
    {
        var rig = new BoatRig((BoatKind)e.ItemId);
        return new Visual(rig.Node, false) { Boat = rig };
    }

    /// <summary>Worüber ein Luftkissenboot schwebt: der erste Block unter ihm, höchstens drei tief.</summary>
    private ushort Under(Vec3d at)
    {
        for (int k = 0; k < 4; k++)
            if (_client.World.GetBlock((at - new Vec3d(0, 0.2 + k, 0)).ToBlockPos()) is var id && id != BlockIds.Air) return id;
        return BlockIds.Air;
    }

    /// <summary>In jedem Bild, nachdem die Boote gefahren sind.</summary>
    public void ShowBoats(double delta)
    {
        var wind = _client.Wind;
        _hulls.Clear();
        foreach (var b in _client.Boats.Values)
        {
            if (!_visuals.TryGetValue(b.Id, out var v) || v.Boat is not { } rig) continue;
            v.Current = b.Position;
            v.Yaw = (float)b.Yaw;
            PlaceBoat(v);
            rig.Afloat = b.Hull.WaterAt(_client.World, b.Position, b.Yaw) is { } top && b.Position.Y < top;
            rig.Hovering = b.Hovering;
            if (b.Hovering) rig.Beneath = Under(b.Position);
            rig.Lookout = b.Def.Crow is not null && b.Riders.Length > b.Def.Seats.Length && b.Riders[b.Def.Seats.Length] != 0;
            if (b.Def.BreaksIce) ShowIce(b, rig);
            rig.Apply(new BoatLook(b.Step, b.Added, b.Flags, (float)b.Speed, (float)b.Stroke, (float)b.Rudder, b.Power, (float)wind.From(b.Yaw), (float)wind.Strength,
                b.Fuel, b.Load), delta);
            rig.ShowFigurehead(_client.Figureheads.TryGetValue(b.Id, out ushort figure) ? figure : (ushort)0); // Paket Deko
            rig.ShowLantern(_client.BoatLanterns.GetValueOrDefault(b.Id)); // BoatRig.Lantern.cs
            KeepFloesOut(b, rig);
            ShowSounder(b, rig, delta);
        }
        ShowFits(); // game/content/Animals.Boats.cs
        ShowBoatCables(); // EntityRenderer.BoatCable.cs
        ShowWagons(delta); // EntityRenderer.Wagons.cs
        ShowBoatLamps(); // EntityRenderer.BoatLamps.cs
        BlockMaterials.SetHulls(_hulls);
    }

    private void PlaceBoat(Visual v) => v.Node.Transform = new Transform3D(new Basis(Vector3.Up, v.Yaw), _renderer.ToLocal(v.Current));

    /// <summary>Der Nullpunkt von Godot ist gewandert: die Boote gleich mit, sonst sprängen sie ein Bild lang.</summary>
    private void ShiftBoats()
    {
        foreach (var (id, v) in _visuals)
            if (v.Boat is not null) PlaceBoat(v);
            else if (v.Wagon is not null && _client.Wagons.TryGetValue(id, out var wagon)) PlaceWagon(v, wagon); // EntityRenderer.Wagons.cs
    }

    public override void _EnterTree() => _renderer.OriginShifted += ShiftBoats;

    public override void _ExitTree()
    {
        _renderer.OriginShifted -= ShiftBoats;
        BlockMaterials.SetMountLamp(Vector3.Zero, 0); // Content/Riding
    }

    /// <summary>Auf welchem Platz sitzt dieser Spieler, und wo ist der gerade? Null, wenn er in keinem Boot sitzt, das man sieht.</summary>
    public BoatSeat? SeatOf(int playerId)
    {
        if (playerId == _client.PlayerId) return _client.Aboard is { } on ? SeatIn(on.Boat, on.Seat) : null;
        foreach (var b in _client.Boats.Values)
            if (b.SeatOf(playerId) is >= 0 and var seat) return SeatIn(b, seat);
        return null;
    }

    private BoatSeat? SeatIn(BoatView b, int seat)
    {
        if (!_visuals.TryGetValue(b.Id, out var v) || v.Boat is not { } rig) return null;
        var at = rig.Node.Transform * rig.Seat(seat);
        var off = at.Origin - rig.Node.Transform.Origin;
        return new BoatSeat(b, seat, at, v.Current + new Vec3d(off.X, off.Y, off.Z));
    }
}
