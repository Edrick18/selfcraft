using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Mitspieler mit einer Angel: dieselbe biegsame Rute wie in der eigenen Hand, vom gemeldeten Zug gebogen.</summary>
public partial class RemotePlayers
{
    /// <summary>Von hier kommen die Schnüre (<see cref="GameClient.Fishing"/>) und die Schwimmer.</summary>
    public GameClient? Lines { get; set; }

    /// <summary>Wo die Schnur die Rute dieses Spielers verlässt (Godot-Raum); null, wenn er keine hält.</summary>
    public Vector3? RodTipAt(int id) => _figures.TryGetValue(id, out var f) && f.Main.Rod is { Visible: true } rod ? rod.Tip : null;

    /// <summary>Für den Probelauf: Biegung der Rute dieses Spielers bis zur Spitze (Grad).</summary>
    public float RodBent(int id) => _figures.TryGetValue(id, out var f) && f.Main.Rod is { Visible: true } rod ? rod.BentDegrees : 0;

    /// <summary>Unter diesem Tempo (Blöcke je Sekunde) hat, wer steuert und eine Rute hält, die Riemen losgelassen.</summary>
    private const double OarsDown = 0.4;

    /// <summary>Hält, wer im Boot vorn sitzt, die Rute statt der Riemen?</summary>
    private bool Angles(int id, Figure f, double speed) =>
        Angling.RodOf(f.Main.Shown) is not null && (Math.Abs(speed) < OarsDown || Lines?.Fishing.ContainsKey(id) == true);

    public void OnFishing(FishingPhase before, FishingStateMsg now)
    {
        if (!_figures.TryGetValue(now.PlayerId, out var f) || f.Main.Rod is not { } rod) return;
        if (now.Phase == FishingPhase.Flying && before == FishingPhase.None) rod.Motion.Throw();
        if (now.Phase == FishingPhase.Fight) rod.Motion.Jerk();
        rod.Feel(before, now.Phase);
    }

    private void TickRods(double delta)
    {
        foreach (var (id, f) in _figures)
        {
            if (f.Main.Rod is not { Visible: true } rod) continue;
            FishingStateMsg? line = null;
            Vector3? end = Lines is not null && Lines.Fishing.TryGetValue(id, out line) && Lines.Entities.TryGetValue(line.BobberId, out var e) ? _renderer.ToLocal(e.Position) : null;
            double tension = line?.Tension ?? 0;
            // Ob er gerade einholt, meldet niemand: Viel Zug heißt, dass er die Rute oben hält
            var back = f.Body.GlobalBasis.Z;
            rod.Motion.Over = SeatOf?.Invoke(id) is { } seat ? PlayerController.AmongRiders(seat.Boat, seat.Seat, Math.Atan2(back.X, back.Z), RodMotion.InTheWay) : 0;
            rod.Motion.Step(delta, line?.Phase ?? FishingPhase.None, 0, tension > 0.3, end is null ? 0 : Math.Max(0.05, tension), end is { } at ? rod.PullToward(at) : (0, -0.4));
            f.Main.PlaceRod();
            rod.Follow(end, null, delta);
            rod.Pose(delta);
            rod.SetHeldLight(BlockMaterials.FigureLight(f.Sky, f.Block, f.Current.Y + 1.2, Daylight));
        }
    }

    private sealed partial class Arm
    {
        /// <summary>Die Rute, falls dieser Arm eine hält.</summary>
        public RodRig? Rod { get; private set; }

        /// <summary>Um so viel hebt sich der Arm mit der Rute.</summary>
        private float RodRaise => Rod is { Visible: true } ? Math.Clamp(RodMotion.Rest - Rod.Motion.Lean, -0.4f, 1.6f) * 0.55f : 0;

        private void ShowRod()
        {
            var def = Angling.RodOf(Shown);
            bool holds = def is not null;
            if (def is not null && Rod?.Def != def) // andere Rute, andere Form
            {
                Rod?.QueueFree();
                Shoulder.AddChild(Rod = new RodRig(def));
            }
            if (Rod is not null) Rod.Visible = holds && !_rest;
            if (holds) Item.Visible = false;
        }

        /// <summary>Die Rute steht im Rahmen des Körpers, nicht schief am Arm.</summary>
        public void PlaceRod() =>
            Rod!.Transform = Shoulder.Transform.AffineInverse() * new Transform3D(new Basis(Vector3.Right, -Rod.Motion.Lean), Shoulder.Transform * Hand);
    }
}
