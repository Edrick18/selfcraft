using Godot;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

// Holzrinne und Pochwerk in der Hand
public partial class PlayerController
{
    /// <summary>Beide stehen ganz über der Faust, sonst verdeckt der Arm sie; die flache Rinne kippt mit der Öffnung zum Auge.</summary>
    private static Transform3D WorksHold(Transform3D wristRest, ushort id, float side)
    {
        bool flume = Draft.IsFlume(id);
        float size = flume ? 0.19f : 0.21f;
        var facing = new Basis(Vector3.Right, Mathf.DegToRad(flume ? 30 : 8)) * new Basis(Vector3.Up, Mathf.DegToRad((flume ? -34 : -26) * side));
        float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + (flume ? 0.11f : 0.08f);
        var over = new Vector3(0.3f * side, bottom - ItemMeshes.Get(id).GetAabb().Position.Y * size, -0.63f);
        return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
    }
}
