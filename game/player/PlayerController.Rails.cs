using System;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

// Gleise verlegen und in der Hand
public partial class PlayerController
{
    private const double RailRepeat = 0.22;

    /// <summary>In welche Richtung die Strecke bei gehaltener Taste wächst (<see cref="Rails.Extend"/>); jeder neue Klick beginnt bei 0.</summary>
    private int _railRun;

    /// <summary>
    /// Mit Gleis, Weiche, Haltegleis oder Prellbock in der Hand auf ein liegendes Gleis: das nächste kommt an dessen freies Ende. Der Hebel einer Weiche
    /// lässt sich trotzdem umlegen. <c>true</c>, wenn der Klick damit erledigt ist.
    /// </summary>
    private bool ExtendRail(ushort held, in RayHit hit, ushort id)
    {
        if (!Rails.Is(held) || !Rails.Is(id)) return false;
        var spot = AimSpot(hit, id);
        if (Rails.AtLever(id, spot)) return false;
        _placeTimer = RailRepeat;
        if (Rails.Extend(_client.World, hit.Block, held, _body.Yaw, _railRun) is not { } next) return true;
        if (BlockRegistry.IsSolid(held) && PlayerBody.Intersects(_body.Position, next.At)) return true;
        _railRun = next.Run;
        _client.RequestPlace(next.At, spot: spot);
        return true;
    }

    /// <summary>Ein Stück Gleis liegt über der Faust, etwas schräg und mit der Oberseite zum Auge gekippt; so sieht man Schienen und Schwellen.</summary>
    private static Transform3D RailHold(Transform3D wristRest, ushort id, float side)
    {
        const float size = 0.21f;
        var box = ItemMeshes.Get(id).GetAabb();
        var facing = new Basis(Vector3.Right, Mathf.DegToRad(Rails.IsBuffer(id) ? 22 : 30)) * new Basis(Vector3.Up, Mathf.DegToRad(-28 * side));
        float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + 0.11f; // darunter bleiben Daumen und Zeigefinger frei
        var center = box.GetCenter();
        var over = new Vector3(0.305f * side, bottom, -0.63f) - facing * (new Vector3(center.X, box.Position.Y, center.Z) * size);
        return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
    }
}
