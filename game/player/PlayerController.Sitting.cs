using System;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Auf einem Möbel sitzen: Der Server sagt, auf welchem (<see cref="Core.Client.GameClient.OwnSeat"/>), von da an bestimmt es, wo der Spieler ist, wie im
/// Boot. Der Blick bleibt frei, die Hände arbeiten weiter. Loslaufen, Springen oder Umschalt steht auf. Ohne Möbel setzt man sich mit G auf den Boden.
/// </summary>
public partial class PlayerController
{
    /// <summary>So rasch wendet sich der Blick beim Hinsetzen nach vorn (Anteil je Sekunde).</summary>
    private const double TurnToSeat = 7;

    /// <summary>So viel tiefer sitzt der eigene Rumpf, sonst verdeckte der Bauch beim Blick nach unten die Beine.</summary>
    private const float OwnTrunk = 0.24f;

    private (BlockPos At, int Facing)? _chair;
    private SeatDef? _chairDef;
    private bool _chairKeys;
    private double _chairTurn;

    /// <summary>Sitzt der Spieler gerade auf einem Möbel?</summary>
    public bool OnChair => _chair is not null;

    /// <summary>So viel tiefer sind die Augen im Sitzen.</summary>
    private double ChairDrop => _chair is not null && _chairDef is { } def ? SitMotion.EyeDrop(def) : _client.OnFloor ? SitMotion.FloorEyeDrop : RideDrop; // PlayerController.Wagon.cs

    // ---------------- Auf dem Boden ----------------

    private bool _floorKeys, _carried;

    /// <summary>Hinsetzen (auf festem Boden, nicht im Wasser und nicht auf einem Sitz) oder wieder aufstehen.</summary>
    public void ToggleFloorSit()
    {
        if (_client.OnFloor) _client.StandUp(SitMsg.Anywhere);
        else if (_body.OnGround && !_body.InWater && !_carried && _client.Sleeping is null && !_client.IsDead) _client.SitDown();
    }

    /// <summary>Wer sitzt, rührt sich nicht; Loslaufen, Springen und Umschalt stehen auf, ebenso Wasser und ein Sturz.</summary>
    private MoveInput OnTheFloor(in MoveInput keys)
    {
        if (!_client.OnFloor)
        {
            _floorKeys = true; // was beim Hinsetzen noch gedrückt ist, zählt erst nach dem Loslassen
            return keys;
        }
        bool pressed = keys.Forward != 0 || keys.Strafe != 0 || keys.Jump || keys.Sneak;
        if (pressed && !_floorKeys || _body.InWater || !_body.OnGround && _body.Velocity.Y < -1)
        {
            _client.StandUp(SitMsg.Anywhere);
            _floorKeys = true;
            return keys;
        }
        _floorKeys = pressed;
        return keys with { Forward = 0, Strafe = 0, Jump = false, Sprint = false, Sneak = false };
    }

    /// <summary>Der eigene Körper auf dem Boden: Beine und Schoß wie auf einem Möbel.</summary>
    private bool ShowOnFloor()
    {
        if (!_client.OnFloor) return false;
        var own = OwnFigure();
        own.Visible = true;
        own.Transform = new Transform3D(new Basis(Vector3.Up, (float)_body.Yaw), _renderer.ToLocal(_body.Position));
        own.Sunk = OwnTrunk;
        own.PoseFloor(handsFree: false);
        own.SetBrightness(_heldBright);
        own.ShoulderRight.Visible = own.ShoulderLeft.Visible = false;
        return true;
    }

    /// <summary><c>true</c>: Das Möbel bestimmt, wo der Spieler ist. Vor <see cref="SitInBoat"/> aufrufen, dort gleitet der Blick hinüber.</summary>
    private bool SitOnChair(in MoveInput keys, double delta)
    {
        if (_client.OwnSeat is not { } on)
        {
            if (_chair is not null) (_chair, _stepOver) = (null, Vector3.Inf);
            return false;
        }
        _chairDef = Furniture.SeatOf(_client.World.GetBlock(on.At)) ?? _chairDef;
        if (_chairDef is not { } def) return false;
        if (_chair != on)
        {
            // eben hingesetzt: Was noch gedrückt ist, zählt erst nach dem Loslassen; auf Stuhl und Bank wendet man sich nach vorn
            (_chair, _stepOver, _chairKeys) = (on, Vector3.Inf, true);
            _chairTurn = def.Turns ? 0 : Math.IEEERemainder(-on.Facing * Math.PI / 2 - _body.Yaw, 2 * Math.PI);
        }
        bool pressed = keys.Forward != 0 || keys.Strafe != 0 || keys.Jump || keys.Sneak;
        if (pressed && !_chairKeys) _client.StandUp(WishedWay(keys));
        _chairKeys = pressed;
        double turn = _chairTurn * (1 - Math.Exp(-delta * TurnToSeat));
        _body.Yaw += turn;
        _chairTurn -= turn;
        _body.Position = Furniture.SitFeet(on.At, def, on.Facing);
        _body.Velocity = Vec3d.Zero;
        return true;
    }

    /// <summary>Wohin man loslaufen will (0–3), <see cref="SitMsg.Anywhere"/> beim Springen und Ducken.</summary>
    private int WishedWay(in MoveInput keys)
    {
        if (keys.Forward == 0 && keys.Strafe == 0) return SitMsg.Anywhere;
        double way = Math.Atan2(keys.Strafe, keys.Forward) - _body.Yaw; // im Uhrzeigersinn ab Norden
        return (int)Math.Round(way / (Math.PI / 2)) & 3;
    }

    /// <summary>Der eigene Körper auf dem Möbel: Beine und Schoß, die Arme zeigt das Bild wie immer.</summary>
    private bool ShowOnChair()
    {
        if (_chair is not { } on || _chairDef is not { } def) return false;
        var own = OwnFigure();
        own.Visible = true;
        own.Transform = new Transform3D(new Basis(Vector3.Up, def.Turns ? (float)_body.Yaw : -on.Facing * MathF.PI / 2), _renderer.ToLocal(_body.Position));
        own.Sunk = OwnTrunk;
        own.PoseChair(def, handsFree: false);
        own.SetBrightness(_heldBright);
        own.ShoulderRight.Visible = own.ShoulderLeft.Visible = false;
        return true;
    }
}
