using System;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Angeln: mit der Rute die rechte Maustaste halten (ausholen) und loslassen (werfen). Liegt der Schwimmer, holt Halten die Schnur ein und
/// Loslassen gibt nach; der Klick, wenn der Schwimmer abtaucht, ist der Anschlag. Linksklick holt die Schnur ganz ein. Was am anderen Ende
/// geschieht, rechnet der Server; die Rute in der Hand folgt der Maus sofort (<see cref="RodMotion"/>).
/// </summary>
public partial class PlayerController
{
    /// <summary>So groß ist die Rute im Bild (1 = wie in der Welt), und so weit zeigt sie zur Mitte.</summary>
    private const float RodScale = 0.62f, RodInward = 0.13f;

    /// <summary>
    /// Im Boot sitzt man tief und blickt hinunter: Ab dieser Neigung hebt die Hand die Rute beim Landen höher, höchstens um so viel (Bogenmaß), sonst hinge
    /// ein großer Fang halb im Wasser.
    /// </summary>
    private const double LiftFrom = 0.14, LiftMost = 0.3;

    /// <summary>So lange wartet das Spiel nach dem Wurf auf den Schwimmer, bevor man wieder ausholen kann.</summary>
    private const double CastAnswer = 0.5;

    private RodRig? _rod;
    private double _castHold = -1;             // so lange wird schon ausgeholt, −1: nicht
    private double _castWait;
    private bool _rodBlocked;                  // erst nach dem Loslassen wieder
    private ReelInput _reel = ReelInput.Rest;  // zuletzt gemeldet

    private FishingStateMsg? OwnLine => _client.Fishing.TryGetValue(_client.PlayerId, out var m) ? m : null;

    private RodDef? HeldRod => Angling.RodOf(_client.Inventory.SelectedStack.Id);

    private bool HoldsRod => HeldRod is not null;

    /// <summary>Braucht die Angel gerade beide Hände: ausgeholt, geworfen, die Schnur draußen?</summary>
    private bool RodBusy => HoldsRod && (OwnLine is not null || _castHold >= 0 || _castWait > 0);

    /// <summary>Wer im Boot angelt, hat keine Hand für Riemen, Paddel oder Segel; ein Steuer oder Ruder hält er nebenbei.</summary>
    private MoveInput KeysWithRod(BoatDrive drive, MoveInput keys) => !RodBusy ? keys : drive switch
    {
        BoatDrive.Paddle or BoatDrive.Oars => keys with { Forward = 0, Strafe = 0 },
        BoatDrive.Sail => keys with { Forward = 0 },
        _ => keys,
    };

    /// <summary>Wo die Schnur die eigene Rute verlässt (Godot-Raum); null, wenn keine zu sehen ist.</summary>
    public Vector3? RodTip => _rod is { Visible: true } ? _rod.Tip : null;

    /// <summary>Für den Probelauf: die Rute in der Hand.</summary>
    public RodRig? Rod => _rod;

    /// <summary>Für den Probelauf: Neigung der Rute vom Lot nach vorn, Biegung bis zur Spitze (Grad), und ob gerade ausgeholt wird.</summary>
    public (float Lean, float Bent, bool Drawing) RodShown => _rod is null ? default : (_rod.Motion.Lean, _rod.BentDegrees, _castHold >= 0);

    /// <summary>Holt der Klick mit der Rute aus, statt den Block dahinter zu benutzen?</summary>
    private bool RodTakesClick() => HoldsRod && (OwnLine is not null || !AimingAtUsable());

    /// <summary>Linksklick, während die Schnur draußen ist: einholen und fertig.</summary>
    private bool HaulLine()
    {
        if (!HoldsRod || OwnLine is null) return false;
        _client.Reel(_reel = ReelInput.Stop);
        _rodBlocked = true;
        return true;
    }

    /// <summary><c>true</c>, solange die Angel beide Hände braucht.</summary>
    private bool HandleAngling(double delta)
    {
        bool pressed = Input.IsMouseButtonPressed(MouseButton.Right);
        if (!pressed) _rodBlocked = false;
        _castWait = Math.Max(0, _castWait - delta);
        if (!HoldsRod)
        {
            StopAngling();
            return false;
        }
        if (OwnLine is { } line)
        {
            _castHold = -1;
            _castWait = 0;
            if (line.Phase is FishingPhase.Flying or FishingPhase.Landed) return true;
            var want = pressed && !_rodBlocked ? ReelInput.Pull : line.Phase == FishingPhase.Fight ? ReelInput.Slack : ReelInput.Rest;
            if (want == _reel || _reel == ReelInput.Stop && !pressed) return true;
            if (want == ReelInput.Pull && line.Phase != FishingPhase.Fight) _rod?.Motion.Jerk(); // der Anschlag, noch bevor der Server antwortet
            _client.Reel(_reel = want);
            return true;
        }
        _reel = ReelInput.Rest;
        if (_castHold >= 0)
        {
            if (pressed)
            {
                _castHold += delta;
                return true;
            }
            _client.Cast(_body.Yaw, _body.Pitch, Math.Min(1, _castHold / Angling.CastSeconds));
            _rod?.Motion.Throw();
            Audio?.PlayOwn(Sound.RodSwing);
            Audio?.PlayOwn(Sound.LineWhir);
            _castHold = -1;
            _castWait = CastAnswer;
            return true;
        }
        if (!pressed || _rodBlocked || _castWait > 0 || AimingAtUsable()) return false;
        _castHold = 0;
        _handsOn = 0; // im Boot: Riemen loslassen
        return true;
    }

    /// <summary>
    /// Sitzt im Boot jemand vor diesem Platz? <see cref="RodMotion.InTheWay"/> sagt, wie sehr er der Rute im Weg ist, <see cref="RodMotion.Past"/>, wo man
    /// an ihm vorbeisieht: der größte Wert über alle Mitfahrer.
    /// </summary>
    public static double AmongRiders(BoatView boat, int seat, double yaw, Func<Vec3d, double, Vec3d, double> ask)
    {
        double most = 0;
        for (int k = 0; k < boat.Riders.Length; k++)
            if (k != seat && boat.Riders[k] != 0 && ask(boat.SeatAt(seat), yaw, boat.SeatAt(k)) is var one && Math.Abs(one) > Math.Abs(most)) most = one;
        return most;
    }

    /// <summary>Hand weg von der Schnur (Fenster auf, Rute weggesteckt).</summary>
    private void StopAngling()
    {
        _castHold = -1;
        if (_reel == ReelInput.Pull && OwnLine is { } line) _client.Reel(_reel = line.Phase == FishingPhase.Fight ? ReelInput.Slack : ReelInput.Rest);
        _rodBlocked = true;
    }

    /// <summary>Die eigene Angel ist in einer neuen Phase: Die Spitze zuckt mit.</summary>
    public void OnFishing(FishingPhase before, FishingPhase now) => _rod?.Feel(before, now);

    /// <summary>Der Arm geht mit der Rute mit: beim Ausholen hoch und zurück, beim Wurf nach vorn.</summary>
    private (Vector3 Move, Vector3 Turn, float Wrist) RodPose()
    {
        if (_rod is null) return (Vector3.Zero, Vector3.Zero, 0);
        float up = Math.Clamp(RodMotion.Rest - _rod.Motion.Lean, -0.6f, 1.6f);
        float load = _rod.Motion.BendAmount;
        return (new Vector3(-0.03f * up, 0.075f * up - 0.02f * load, 0.05f * up), new Vector3(0.16f * up, 0.04f * up, 0), 0);
    }

    /// <summary>Die Rute in der Faust, nachdem der Arm steht.</summary>
    private void UpdateRod(double delta)
    {
        bool rows = _handsOn > 0 && !RodBusy && _client.Aboard is { Seat: 0 }; // die Hände sind am Riemen, die Rute liegt im Boot
        bool shown = HoldsRod && SleepBlend < 0.01 && !_client.IsDead && !rows;
        if (_rod is not null) _rod.Visible = shown;
        if (!shown)
        {
            if (!HoldsRod) return;
            _held.Visible = false;
            return;
        }
        if (HeldRod is { } held && _rod?.Def != held) // andere Rute, andere Form
        {
            _rod?.QueueFree();
            _hands.AddChild(_rod = new RodRig(held));
        }
        if (_rod is null) return;
        _held.Visible = false;

        var line = OwnLine;
        Vector3? end = line is not null && _client.Entities.TryGetValue(line.BobberId, out var e) ? _renderer.ToLocal(e.Position) : null;
        var pull = end is { } at ? _rod.PullToward(at) : (0, -0.4);
        bool pulling = _reel == ReelInput.Pull;
        double tension = line?.Tension ?? 0;
        // Die eigene Hand spürt man sofort, der Zug vom Server kommt etwas später
        if (line?.Phase == FishingPhase.Fight) tension = Math.Max(0.04, tension + (pulling ? 0.12 : -0.08));
        else if (end is not null) tension = Math.Max(tension, 0.05);
        _rod.Motion.Over = _client.Aboard is { } on ? AmongRiders(on.Boat, on.Seat, _body.Yaw, RodMotion.InTheWay) : 0;
        _rod.Motion.Lift = _client.Aboard is not null && _rod.Def.Rings ? Math.Clamp(-_body.Pitch - LiftFrom, 0, LiftMost) : 0;
        _rod.Motion.Step(delta, line?.Phase ?? FishingPhase.None, _castHold < 0 ? 0 : Math.Max(0.01, Math.Min(1, _castHold / Angling.CastSeconds)), pulling, tension, pull);

        var fist = _shoulder.Transform * _wrist.Transform * new Vector3(0, -0.005f, -0.04f);
        _rod.Transform = new Transform3D((new Basis(Vector3.Up, RodInward) * new Basis(Vector3.Right, -_rod.Motion.Lean)).Scaled(Vector3.One * RodScale), fist);
        _rod.Follow(end, pulling, delta);
        _rod.Pose(delta);
        _rod.SetHeldLight(_heldBright);
    }
}
