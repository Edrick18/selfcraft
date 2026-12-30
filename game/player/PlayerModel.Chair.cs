using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Die Figur auf einem Möbel: Hüfte auf der Sitzfläche, Füße am Boden (<see cref="SitMotion"/>). Beine und Arme knicken wie im Boot.</summary>
public sealed partial class PlayerModel
{
    /// <summary>
    /// Auf einem Möbel, die Füße im Ursprung (wo sie auch im Stehen wären). <paramref name="handsFree"/>: Die Hände ruhen auf Schenkeln oder Armlehnen;
    /// sonst hält sie, wer die Arme führt. In jedem Bild aufrufen, statt <see cref="SetLegs"/>.
    /// </summary>
    public void PoseChair(SeatDef seat, bool handsFree) => PoseSitting(SitMotion.Pose(seat), handsFree, bags: false);

    /// <summary>In der Lore, wie <see cref="PoseChair"/>, die Füße auf dem Boden der Wanne.</summary>
    public void PoseTub(SeatDef seat, bool handsFree) => PoseSitting(SitMotion.Tub(seat), handsFree, bags: false);

    /// <summary>Auf dem Boden, wie <see cref="PoseChair"/>; dort steckt nichts in einer Lehne, die Taschen bleiben an.</summary>
    public void PoseFloor(bool handsFree) => PoseSitting(SitMotion.Floor(), handsFree, bags: true);

    private void PoseSitting(SeatPose pose, bool handsFree, bool bags)
    {
        (_seated, _seatTicks) = (true, Time.GetTicksMsec());
        CarryBags(bags);
        BendArms(handsFree);
        float hip = PlayerShapes.JointAt(Bone.HipRight, Look.Build).Y, drop = hip - pose.HipHeight;
        var turn = new Basis(Vector3.Right, -pose.Lean);
        _trunk.Transform = new Transform3D(turn, new Vector3(0, pose.HipHeight - Sunk, 0) - turn * new Vector3(0, hip, 0));
        TuckCloak();
        Leg(Bone.HipRight, Bone.KneeRight, Bone.SkirtRight, pose.FootRight, false, drop, pose.Splay);
        Leg(Bone.HipLeft, Bone.KneeLeft, Bone.SkirtLeft, pose.FootLeft, false, drop, pose.Splay);
        if (handsFree)
        {
            Hand(ShoulderRight, 0, pose.HandRight, 1, BoatDrive.Paddle);
            Hand(ShoulderLeft, 1, pose.HandLeft, -1, BoatDrive.Paddle);
        }
        HoldPaddle(false, 0);
    }
}
