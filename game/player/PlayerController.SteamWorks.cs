using Godot;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

// Industrie, Dampf: Kessel und Dampfhammer in der Hand
public partial class PlayerController
{
    /// <summary>Beide sind zwei Blöcke groß und schmal: Sie stehen ganz über der Faust, die Vorderseite mit Manometer oder Bär schräg zum Auge.</summary>
    private static Transform3D SteamHold(Transform3D wristRest, ushort id, float side)
    {
        bool boiler = Steam.IsBoiler(id);
        float size = boiler ? 0.2f : 0.21f;
        var facing = new Basis(Vector3.Right, Mathf.DegToRad(boiler ? 14 : 8)) * new Basis(Vector3.Up, Mathf.DegToRad((boiler ? -52 : -32) * side));
        float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + 0.09f;
        var box = ItemMeshes.Get(id).GetAabb();
        var center = box.GetCenter();
        var over = new Vector3(0.3f * side, bottom, -0.63f) - facing * (new Vector3(center.X, box.Position.Y, center.Z) * size);
        return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
    }
}
