using System;
using Godot;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Player;

/// <summary>Der rechte Stick des Gamepads dreht den Blick; was Knöpfe tun, läuft über die Tasten (<see cref="KeyMap"/>).</summary>
public partial class PlayerController
{
    /// <summary>So schnell dreht sich der Blick bei vollem Ausschlag und 100 % (Bogenmaß je Sekunde), waagerecht und senkrecht.</summary>
    private const double PadTurn = 3.3, PadNod = 2.3;

    /// <summary>Steht man selbst (auch im Wasser)? Im Boot, im Wagen und im Sattel heißt Schleichen aussteigen, beim Fliegen sinken: Dort bleibt es nicht an.</summary>
    public bool OnFoot => _client.Aboard is null && _client.Riding is null && _client.MountId == 0 && !InBalloon && _body.Fly == FlyMode.Off;

    private void PadLook(double delta)
    {
        if (PadDriver.Turn == Vector2.Zero || !ControlsActive || _client.Sleeping is not null || !MouseCapture.Captured) return;
        double fine = HoldsGun ? 1 - _zoom / BaseFov : 1; // im Anschlag feiner, wie mit der Maus
        _body.Yaw -= PadDriver.Turn.X * PadTurn * fine * delta;
        _body.Pitch = Math.Clamp(_body.Pitch - PadDriver.Turn.Y * PadNod * fine * delta, -PitchMost, PitchMost);
    }
}
