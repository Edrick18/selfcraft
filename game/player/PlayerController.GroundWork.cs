using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Mit dem Werkzeug in der Hand bearbeiten, was in der Welt liegt: rechte Taste halten, Schlag folgt auf Schlag, auch beim Schwenk zum nächsten Stück. Ein Schlag
/// zählt erst, wenn das Werkzeug trifft und die Taste dann noch gehalten ist; Klang und Späne kommen mit der Antwort des Servers.
/// </summary>
public partial class PlayerController
{
    /// <summary>Was unter dem Fadenkreuz zu bearbeiten ist: der Block, das Stück darin, wie lange ein Schlag dauert und wie die Hand sich dabei bewegt.</summary>
    private readonly record struct Job(BlockPos Pos, byte Slot, double Pause, SwingStyle Style);

    /// <summary>Die rechte Taste ist seit dem ersten Schlag gehalten.</summary>
    private bool _working;

    private (Job Job, ushort Tool, double In)? _stroke;

    /// <summary>Woran die gehaltene Taste gerade arbeitet.</summary>
    private BlockPos? _workAt;

    /// <summary>Bewegung des laufenden Schlags, wenn die Arbeit eine andere verlangt als das Werkzeug sonst (Schaben, Brot schneiden).</summary>
    private SwingStyle? _workStyle;
    private double _strokeRest;

    private void HandleWork(double delta)
    {
        _strokeRest -= delta;
        if (!KeyMap.Held(GameAction.Use)) (_working, _stroke, _workAt) = (false, null, null);
        if (!_working) return;
        var held = _client.Inventory.SelectedStack;
        if (_stroke is { } blow)
        {
            blow.In -= delta;
            if (blow.Tool != held.Id) _stroke = null; // weggesteckt, bevor er traf
            else if (blow.In > 0) _stroke = blow;
            else
            {
                _stroke = null;
                _client.Work(blow.Job.Pos, blow.Job.Slot);
            }
        }
        if (_stroke is not null || _strokeRest > 0 || !AimingAtJob(out var job)) return;
        var style = job.Style;
        (_strokeRest, _workAt) = (job.Pause, job.Pos);
        if (style == SwingStyle.Power) // die Kettensäge bleibt angesetzt, statt für jedes Brett neu auszuholen
        {
            bool pressed = _cycle >= Motion.PressFrom;
            if (_cycle <= 0) SwingHand();
            _workStyle = style;
            _stroke = (job, held.Id, pressed ? 0 : Motion.PressFrom * Motion.Duration(style));
            return;
        }
        SwingHand();
        _workStyle = style;
        _swingPace = System.Math.Max(1, Motion.Duration(style) / (job.Pause * 0.96));
        _stroke = (job, held.Id, Motion.HitSeconds(style) / _swingPace);
    }

    /// <summary>Ein angefangener Stamm bleibt das Ziel, solange die Taste gehalten ist (<see cref="LogWork.Keep"/>).</summary>
    private RayHit? KeepOnLog(RayHit? hit) => _working && _workAt is { } log && LaidLogs.IsWorked(_client.World.GetBlock(log))
        ? LogWork.Keep(_body.Eye, _body.LookDirection, log, Reach, hit) : hit;

    /// <summary>Läuft gerade eine Arbeit, bei der das Werkzeug angesetzt bleibt?</summary>
    private bool PressingOn => _working && _workStyle == SwingStyle.Power && _strokeRest > -0.2;

    /// <summary>Zeigt das Fadenkreuz auf etwas, das sich mit dem Stück in der Hand hier bearbeiten lässt? Mit Umschalt nicht: Dann legt man das Werkzeug hin (nur Eiche und Akazie kerbt das Messer damit).</summary>
    private bool AimingAtJob(out Job job)
    {
        job = default;
        if (Target is not { } hit || TargetCreature is not null) return false;
        var held = _client.Inventory.SelectedStack;
        var tool = ItemRegistry.Tool(held);
        bool shift = KeyMap.Held(GameAction.Sneak);
        if (tool is not null && ShroomLogs.Cuts(held, _client.World.GetBlock(hit.Block), _client.World.ShapeAt(hit.Block), shift) && LogWork.LogAt(_client.World, hit.Block) != 0)
        {
            job = new Job(hit.Block, HandworkMsg.Notch, ShroomLogs.Pause, SwingStyle.Drill); // Kerben für Pilzbrut
            return true;
        }
        if (shift) return false;
        if (tool is not null && LogWork.LogAt(_client.World, hit.Block) is > 0 and var log && LogWork.Of(held, log) is not null)
        {
            job = new Job(hit.Block, HandworkMsg.Block, LogWork.Pause(tool), Motion.StyleFor(tool));
            return true;
        }
        ushort block = _client.World.GetBlock(hit.Block);
        if (tool is not null && LogWork.LogAt(_client.World, hit.Block) != 0 && LogWork.Peels(held, block, _client.World.ShapeAt(hit.Block)))
        {
            job = new Job(hit.Block, HandworkMsg.Block, LogWork.PeelPause, SwingStyle.Drill);
            return true;
        }
        if (CombPress.Can(held, block, _client.Displays.TryGetValue(hit.Block, out var pail) ? pail : null))
        {
            job = new Job(hit.Block, HandworkMsg.Block, CombPress.Pause, SwingStyle.Drill);
            return true;
        }
        if (!GroundPiles.IsPlace(block) || !_client.Displays.TryGetValue(hit.Block, out var lying)) return false;
        var (x, z) = AimOnGround(hit);
        int slot = GroundWork.Aim(lying, held, x, z);
        if (slot < 0) return false;
        var task = GroundWork.Of(held, lying[slot])!;
        job = new Job(hit.Block, (byte)slot, task.Pause(tool), task.Style ?? Motion.StyleFor(tool));
        return true;
    }

    /// <summary>Wohin im Block (0 bis 1 in X und Z) der Blick auf dem Boden trifft: Dort liegen die Stücke in ihren Vierteln.</summary>
    private (double X, double Z) AimOnGround(RayHit hit)
    {
        const double Lying = 0.08; // so hoch liegt die Mitte der meisten Stücke
        var (eye, look) = (_body.Eye, _body.LookDirection);
        double far = look.Y < -0.01 ? (hit.Block.Y + Lying - eye.Y) / look.Y : hit.Distance;
        return (System.Math.Clamp(eye.X + look.X * far - hit.Block.X, 0, 1), System.Math.Clamp(eye.Z + look.Z * far - hit.Block.Z, 0, 1));
    }
}
