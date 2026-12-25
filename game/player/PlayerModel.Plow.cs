using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

public sealed partial class PlayerModel
{
    /// <summary>Im Stehen oder Gehen mit beiden Händen etwas vor sich festhalten (im Rahmen der Füße), die Ellbogen knicken dazu wie im Boot.</summary>
    public void Grasp(Vector3 right, Vector3 left)
    {
        BendArms(true);
        Hand(ShoulderRight, 0, new(right.X, right.Y, right.Z), 1, BoatDrive.Paddle);
        Hand(ShoulderLeft, 1, new(left.X, left.Y, left.Z), -1, BoatDrive.Paddle);
    }

    /// <summary>Wieder loslassen; die Arme hängen gerade.</summary>
    public void LetGo()
    {
        if (_seated) return;
        ShoulderRight.Basis = ShoulderLeft.Basis = Basis.Identity;
        BendArms(false);
    }
}
