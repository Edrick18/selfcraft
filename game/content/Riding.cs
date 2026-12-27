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
// W/S Trab und zurück, A/D lenken, Strg Galopp, Leertaste Sprung, Umschalt steigt ab, R öffnet die Taschen.
public partial class PlayerController
{
    partial void RidingClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
    {
        if (creature is { } id && _client.Entities.TryGetValue(id, out var beast) && beast.Kind is EntityKind.Deer or EntityKind.Wapiti
            && (Tacks.Is(held.Id) || held.IsEmpty && _client.MountStates.ContainsKey(id)))
        {
            _client.UseMount(id, KeyMap.Held(GameAction.Sneak));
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

    private int _mountSeen;
    private double _mountYaw;
    private bool _mountSneak;
    private Vec3d _saddleEye; // Augen im letzten Bild im Sattel

    /// <summary>Im Sattel bestimmt das Tier, wo man ist; der Blick bleibt frei und dreht mit ihm. <c>false</c>: Er reitet nicht.</summary>
    private bool RideMount(MoveInput keys, double delta)
    {
        int id = _client.MountId;
        if (id == 0 || !_client.Entities.TryGetValue(id, out var e))
        {
            // Abgestiegen: Das hier läuft nach SitInBoat, deshalb selbst hinübergleiten; sonst stünde die Kamera ein Bild lang im Unendlichen
            if (_mountSeen != 0) { _mountSeen = 0; (_eyeBefore, _stepOver) = (_saddleEye, Vector3.Inf); GlideOver(delta); }
            return id != 0; // das Tier ist noch nicht im Bild: warten, nicht hineinfallen
        }
        var mount = _client.MountBody;
        if (_mountSeen != id)
        {
            (_mountSeen, _mountYaw, _mountSneak) = (id, mount.Yaw, true); // was noch gedrückt ist, zählt erst nach dem Loslassen
            _stepOver = Vector3.Inf;
        }
        if (keys.Sneak && !_mountSneak) _client.LeaveMount();
        _mountSneak = keys.Sneak;
        _client.Ride(new MountInput(keys.Forward, keys.Strafe, keys.Sprint, keys.Jump), Math.Min(delta, LongestFrame));
        _body.Yaw += Math.IEEERemainder(mount.Yaw - _mountYaw, 2 * Math.PI);
        _mountYaw = mount.Yaw;
        _body.Position = Mounts.RiderFeet(mount.Position, mount.Yaw, e.Kind, (byte)e.ItemId) + new Vec3d(0, mount.Lag, 0); // eine Stufe nimmt der Blick weich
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
        if (_mountSeen == 0 || _client.MountId == 0 || !_client.Entities.TryGetValue(_client.MountId, out var e)) return false;
        var mount = _client.MountBody;
        var own = OwnFigure();
        own.Visible = true;
        own.Transform = new Transform3D(new Basis(Vector3.Up, (float)mount.Yaw), _renderer.ToLocal(Mounts.RiderFeet(mount.Position, mount.Yaw, e.Kind, (byte)e.ItemId) + new Vec3d(0, mount.Lag, 0)));
        own.Sunk = PaddleShoulders;
        own.PoseRide();
        own.SetBrightness(_heldBright);
        bool hands = !_rig.Visible && _client.Inventory.SelectedStack.IsEmpty;
        own.ShoulderRight.Visible = own.ShoulderLeft.Visible = hands;
        if (hands) _shoulder.Visible = _offShoulder.Visible = false;
        return true;
    }
}
