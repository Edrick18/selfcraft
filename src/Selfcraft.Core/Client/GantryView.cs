using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Ein Ernte-Portal, wie es das Spiel zeichnet. Zwischen zwei Meldungen des Servers rechnet es mit denselben Regeln weiter
/// (<see cref="Estate.Step"/>); was die nächste Meldung verschiebt, gleicht es sanft aus, statt zu springen.
/// </summary>
public sealed class GantryView
{
    /// <summary>So schnell verschwindet ein Versatz (Anteil je Sekunde, exponentiell), und ab so vielen Blöcken springt es doch.</summary>
    private const double Catch = 5, Jump = 4;

    private GantryPose _offset;

    public GantryMsg State { get; private set; }

    /// <summary>Stellung des Servers, von hier aus weitergerechnet.</summary>
    public GantryPose Pose { get; private set; }

    /// <summary>Stellung zum Zeichnen.</summary>
    public GantryPose Shown => new(Pose.Along + _offset.Along, Pose.Across + _offset.Across, System.Math.Clamp(Pose.Arm + _offset.Arm, 0, 1));

    public GantryView(GantryMsg state)
    {
        State = state;
        Pose = state.Pose;
    }

    public void Apply(GantryMsg state)
    {
        var shown = Shown;
        bool jump = state.Facing != State.Facing || System.Math.Abs(shown.Along - state.Pose.Along) > Jump;
        State = state;
        Pose = state.Pose;
        _offset = jump ? default : new GantryPose(shown.Along - Pose.Along, shown.Across - Pose.Across, shown.Arm - Pose.Arm);
    }

    public void Step(double dt)
    {
        if (State.Moving) Pose = Estate.Step(Pose, State.Target, dt);
        double keep = System.Math.Exp(-Catch * dt);
        _offset = new GantryPose(_offset.Along * keep, _offset.Across * keep, _offset.Arm * keep);
    }
}
