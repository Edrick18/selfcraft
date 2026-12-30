using System;
using Godot;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

// Schmuck in der Hand
public partial class PlayerController
{
    /// <summary>
    /// Bilder, Behänge, Geweih und Kranz stehen über der Faust und zeigen dem Spieler ihre Vorderseite, alle etwa gleich groß, breite Bilder breiter.
    /// Teppichrolle, Topf, Schale und Kübel kippen mit der Oberseite zum Auge.
    /// </summary>
    private static Transform3D DecorHold(Transform3D wristRest, ushort id, float side)
    {
        var box = ItemMeshes.Get(id).GetAabb();
        bool wall = Decor.IsOnWall(id), rug = Decor.IsRug(id) || Selfcraft.Core.Content.HomeIds.IsRug(id);
        float size = wall ? MathF.Min(0.32f / box.Size.X, 0.22f / box.Size.Y)
            : (rug ? 0.27f : Clays.Base(id) == Decor.FlowerPot ? 0.15f : 0.2f) / box.Size.X;
        var facing = new Basis(Vector3.Right, Mathf.DegToRad(wall ? 5 : rug ? 26 : 16)) * new Basis(Vector3.Up, Mathf.DegToRad(-24 * side));
        // Daumen und Zeigefinger blieben sonst vor der Form stehen
        float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + (wall ? 0.082f : rug ? 0.11f : 0.095f);
        var center = box.GetCenter();
        var over = new Vector3(0.31f * side, bottom, -0.62f) - facing * (new Vector3(center.X, box.Position.Y, center.Z) * size);
        return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
    }
}
