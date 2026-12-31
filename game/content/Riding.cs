using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

// Die Spielseite von Fallen und Reiten (Content/Riding): die volle Falle abstellen oder leeren, Umschalt + Rechtsklick an eine abgestellte Falle; im Sattel
// W/S Trab und zurück, A/D lenken, Strg Galopp, Leertaste Sprung, Umschalt steigt ab, R öffnet die Taschen; die Knochenflöte ruft, hinten sitzt man nur mit.
public partial class PlayerController
{
    partial void RidingClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
    {
        if (creature is { } id && _client.Entities.TryGetValue(id, out var beast) && beast.Kind is EntityKind.Deer or EntityKind.Wapiti
            && (Tacks.Is(held.Id) || _client.MountStates.ContainsKey(id)
                && (held.IsEmpty || Core.Content.Animals.Holders.IsBedroll(held.Id) || KeyMap.Held(GameAction.Sneak) && Core.Content.Animals.Holders.Takes(held.Id))))
        {
            _client.UseMount(id, KeyMap.Held(GameAction.Sneak));
            _placeTimer = 1e9; // einmal je Klick
            done = true;
            return;
        }
        if (held.Id == Tacks.Flute && (creature is not { } other || _client.Entities.TryGetValue(other, out var aimed) && aimed.Kind is EntityKind.Deer or EntityKind.Wapiti)
            && (hit is not { } faced || KeyMap.Held(GameAction.Sneak) || !BlockRegistry.Get(_client.World.GetBlock(faced.Block)).Interactable))
        {
            _client.CallMount();
            _placeTimer = 1e9; // einmal je Klick
            done = true;
            return;
        }
        if (hit is not { } t) return;
        ushort block = _client.World.GetBlock(t.Block);
        bool sneak = KeyMap.Held(GameAction.Sneak);
        if (Traps.IsFull(held.Id))
        {
            if (BlockRegistry.Get(block).Interactable && !sneak) return; // Truhe öffnen und dergleichen wie immer
            var at = BlockRegistry.Get(block).Replaceable ? t.Block : t.Block.Offset(t.NormalX, t.NormalY, t.NormalZ);
            _client.SendContent(sneak ? new PlaceTrapMsg(at, FaceOf(t)) : new ReleaseTrapMsg(at));
            _placeTimer = 1e9; // einmal je Klick
            done = true;
        }
        else if (sneak && held.IsEmpty && Traps.Is(block))
        {
            _client.UseBlock(t.Block, sneak: true);
            _placeTimer = 1e9;
            done = true;
        }
    }

    /// <summary>Wo die Figur eines Spielers auf einem Tier sitzt (<c>EntityRenderer.RiderPlace</c>): für den eigenen Platz auf dem Sozius-Sitz.</summary>
    public Func<int, (Vec3d Feet, float Yaw)?>? RiderPlace { get; set; }

    /// <summary>So weit neben und über dem Sitz sind die Augen auf dem Sozius-Sitz (Blöcke).</summary>
    private const double PeekRight = 0.52, PeekUp = 0.18;

    private int _mountSeen;
    private double _mountYaw;
    private bool _mountSneak;
    private Vec3d _saddleEye; // Augen im letzten Bild im Sattel

    /// <summary>Im Sattel bestimmt das Tier, wo man ist; der Blick bleibt frei und dreht mit ihm. <c>false</c>: Er reitet nicht.</summary>
    private bool RideMount(MoveInput keys, double delta)
    {
        bool behind = _client.PillionId != 0;
        int id = behind ? _client.PillionId : _client.MountId;
        if (id == 0 || !_client.Entities.TryGetValue(id, out var e))
        {
            // Abgestiegen: Das hier läuft nach SitInBoat, deshalb selbst hinübergleiten; sonst stünde die Kamera ein Bild lang im Unendlichen
            if (_mountSeen != 0) { _mountSeen = 0; (_eyeBefore, _stepOver) = (_saddleEye, Vector3.Inf); GlideOver(delta); }
            return id != 0; // das Tier ist noch nicht im Bild: warten, nicht hineinfallen
        }
        var mount = _client.MountBody;
        // Hinten auf dem Sozius-Sitz: Das Tier lenkt ein anderer, man sitzt, wo es gerade gezeigt wird
        var seat = behind ? RiderPlace?.Invoke(_client.PlayerId) : null;
        if (behind && seat is null) return true;
        double yaw = seat?.Yaw ?? mount.Yaw;
        if (_mountSeen != id)
        {
            (_mountSeen, _mountYaw, _mountSneak) = (id, yaw, true); // was noch gedrückt ist, zählt erst nach dem Loslassen
            _stepOver = Vector3.Inf;
        }
        if (keys.Sneak && !_mountSneak) _client.LeaveMount();
        _mountSneak = keys.Sneak;
        if (!behind)
        {
            _client.Ride(new MountInput(keys.Forward, keys.Strafe, keys.Sprint, keys.Jump), Math.Min(delta, LongestFrame));
            yaw = mount.Yaw;
        }
        _body.Yaw += Math.IEEERemainder(yaw - _mountYaw, 2 * Math.PI);
        _mountYaw = yaw;
        _body.Position = seat?.Feet ?? Mounts.RiderFeet(mount.Position, mount.Yaw, e.Kind, Mounts.Shaped((byte)e.ItemId, e.Breed)) + new Vec3d(0, mount.Lag, 0); // eine Stufe nimmt der Blick weich
        // hinten sähe man nur den Rücken des Lenkers: Man lehnt sich nach rechts und oben an dessen Schulter vorbei
        if (behind) _body.Position += new Vec3d(Math.Cos(yaw) * PeekRight, PeekUp, -Math.Sin(yaw) * PeekRight);
        _body.Velocity = Vec3d.Zero;
        _body.EyeDrop = 0;
        GlideOver(delta);
        _saddleEye = _body.Eye;
        return true;
    }

    private bool MountKey(InputEvent e)
    {
        if (_client.MountId == 0 || !KeyMap.Pressed(GameAction.Hold, e)) return false;
        _client.UseMount(_client.MountId, sneak: true);
        return true;
    }

    /// <summary>Der eigene Körper im Sattel: die Beine neben dem Hals, und die Hände am Zügel, wenn sie nichts halten.</summary>
    private bool ShowOnMount()
    {
        if (_mountSeen == 0) return false;
        double yaw;
        Vec3d feet;
        if (_client.PillionId != 0)
        {
            if (RiderPlace?.Invoke(_client.PlayerId) is not { } seat) return false;
            (yaw, feet) = (seat.Yaw, seat.Feet);
        }
        else
        {
            if (_client.MountId == 0 || !_client.Entities.TryGetValue(_client.MountId, out var e)) return false;
            var mount = _client.MountBody;
            (yaw, feet) = (mount.Yaw, Mounts.RiderFeet(mount.Position, mount.Yaw, e.Kind, Mounts.Shaped((byte)e.ItemId, e.Breed)) + new Vec3d(0, mount.Lag, 0));
        }
        var own = OwnFigure();
        own.Visible = true;
        own.Transform = new Transform3D(new Basis(Vector3.Up, (float)yaw), _renderer.ToLocal(feet));
        own.Sunk = PaddleShoulders;
        own.PoseRide();
        own.SetBrightness(_heldBright);
        bool hands = !_rig.Visible && _client.Inventory.SelectedStack.IsEmpty;
        own.ShoulderRight.Visible = own.ShoulderLeft.Visible = hands;
        if (hands) _shoulder.Visible = _offShoulder.Visible = false;
        return true;
    }
}
