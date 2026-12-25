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
/// Boot. Der Blick bleibt frei, die Hände arbeiten weiter. Loslaufen, Springen oder Umschalt steht auf.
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
    private double ChairDrop => _chair is not null && _chairDef is { } def ? SitMotion.EyeDrop(def) : RideDrop; // PlayerController.Wagon.cs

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
