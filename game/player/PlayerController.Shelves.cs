using System;
using Godot;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

// Ablagen in der Hand
public partial class PlayerController
{
    /// <summary>Der Platz im Regal, auf den der Blick zeigt (<see cref="Shelves.PlaceAt"/>), sonst null.</summary>
    public int? AimedPlace => Target is { } hit && _client.World.GetBlock(hit.Block) is var id && Shelves.IsShelf(id) ? Shelves.PlaceAt(id, AimSpot(hit, id)) : null;

    /// <summary>
    /// Regale, Werkzeugwand, Schrank, Vitrine und Schild stehen über der Faust, die Vorderseite schräg zum Auge. Die Größe kommt aus der Hülle
    /// der Form, so wirken alle etwa gleich groß; in Regal und Vitrine schaut man ein wenig von oben hinein.
    /// </summary>
    private static Transform3D ShelvesHold(Transform3D wristRest, ushort id, float side)
    {
        var box = ItemMeshes.Get(id).GetAabb();
        bool flat = Shelves.IsToolWall(id) || Selfcraft.Core.Content.HouseIds.IsFlat(id) || Shelves.IsSign(id) || Selfcraft.Core.Content.FurnishIds.IsPlaque(id) || Selfcraft.Core.Content.SkyIds.IsStarMap(id) || Selfcraft.Core.Content.Hangings.Is(id) || Selfcraft.Core.Content.HomeIds.IsHeldHigh(id) || Selfcraft.Core.Content.GardenIds.IsHeldHigh(id);
        float size = flat ? MathF.Min(0.24f / box.Size.X, 0.2f / box.Size.Y) : 0.2f / MathF.Max(box.Size.X, box.Size.Y);
        var facing = new Basis(Vector3.Right, Mathf.DegToRad(flat ? 5 : Shelves.IsGlassCase(id) ? 20 : 12)) * new Basis(Vector3.Up, Mathf.DegToRad(-28 * side));
        // Daumen und Zeigefinger blieben sonst vor der Form stehen oder stächen durch ihren Boden
        float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + (flat ? 0.082f : 0.1f);
        var center = box.GetCenter();
        var over = new Vector3(0.305f * side, bottom, -0.63f) - facing * (new Vector3(center.X, box.Position.Y, center.Z) * size);
        return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
    }
}
