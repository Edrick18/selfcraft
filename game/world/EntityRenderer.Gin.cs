using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>
/// Tier am Göpel: Der Zeichner des Göpels (<see cref="GinRenderer"/>) fragt hier, wo das Tier in diesem Bild steht, und legt ihm das Geschirr an
/// (<see cref="AnimalFigures.CollarFor"/>). Es ist ein zweites Netz am selben Gerüst und macht so jede Bewegung des Rumpfs mit.
/// </summary>
public partial class EntityRenderer
{
    private readonly Dictionary<int, (MeshInstance3D Mesh, Skeleton3D Of, int Bone, Vector3 Ring, float Wide)> _collars = new();

    private static readonly Dictionary<(EntityKind, byte, byte, bool), AnimalMeshes.Entry> CollarMeshes = new();

    /// <summary>Das Geschirr einer Art zu nähen dauert länger als ein Bild, deshalb geschieht es nebenher.</summary>
    private static readonly Dictionary<(EntityKind, byte, byte, bool), Task<CollarFit?>> CollarWork = new();

    /// <summary>Wo ein lebendes Tier in diesem Bild gezeichnet steht, in welche Richtung es schaut und in welchem Licht; null, wenn es nicht zu sehen ist.</summary>
    public (Vec3d At, float Yaw, int Sky, int Block)? DrawnAt(int id) =>
        _visuals.TryGetValue(id, out var v) && v is { IsAlive: true, Buried: false } ? (v.Current, v.Yaw, v.SkyLight, v.BlockLight) : null;

    /// <summary>
    /// Legt das Geschirr an, falls es noch fehlt, und liefert die Ringe rechts und links am Tier, an denen die Zugseile hängen, dazu die Breite seiner
    /// Riemen. null: Es ist nicht zu sehen, das Geschirr ist noch nicht fertig, oder es gibt keins für diese Art.
    /// </summary>
    public (Vec3d Right, Vec3d Left, float Wide)? WearCollar(int id)
    {
        if (!_visuals.TryGetValue(id, out var v) || v.Species is not { } kin || v.Animal?.Node is not Skeleton3D bones) return null;
        var who = (kin.Kind, kin.Variant, kin.Breed, v.Animal.Shorn);
        if (!_collars.TryGetValue(id, out var c) || c.Of != bones)
        {
            if (!CollarWork.TryGetValue(who, out var work)) CollarWork[who] = work = Task.Run(() => AnimalFigures.CollarFor(who.Kind, who.Variant, who.Breed, who.Shorn));
            if (!work.IsCompleted || work.Result is not { } fit) return null;
            if (!CollarMeshes.TryGetValue(who, out var entry)) CollarMeshes[who] = entry = AnimalMeshes.Build(fit.Figure);
            var mesh = new MeshInstance3D { Mesh = entry.Mesh, Skin = entry.Skin, Skeleton = new NodePath("..") };
            bones.AddChild(mesh);
            int bone = fit.Figure.IndexOf(Joint.Body);
            _collars[id] = c = (mesh, bones, bone, AnimalMeshes.ToGodot(fit.Ring - fit.Figure.Joints[bone].Pivot) * fit.Figure.Scale, fit.Wide * fit.Figure.Scale);
        }
        c.Mesh.SetInstanceShaderParameter("item_light", new Vector2(v.SkyLight / 15f, v.BlockLight / 15f));
        var pose = bones.GlobalTransform * bones.GetBoneGlobalPose(c.Bone);
        var foot = _renderer.ToLocal(v.Current);
        return (At(c.Ring), At(new Vector3(-c.Ring.X, c.Ring.Y, c.Ring.Z)), c.Wide);

        Vec3d At(Vector3 ring)
        {
            var p = pose * ring - foot;
            return v.Current + new Vec3d(p.X, p.Y, p.Z);
        }
    }

    /// <summary>Nimmt das Geschirr wieder ab.</summary>
    public void DropCollar(int id)
    {
        if (_collars.Remove(id, out var c) && IsInstanceValid(c.Mesh)) c.Mesh.QueueFree();
    }

    /// <summary>Für den Probelauf: der Ursprung der Figur im Bild, am Boden zwischen den Füßen.</summary>
    public Vector3? DrawnNode(int id) => _visuals.TryGetValue(id, out var v) ? v.Node.GlobalPosition : null;

    /// <summary>Für den Probelauf: so viele Tiere tragen gerade ein Geschirr.</summary>
    public int CollarCount => _collars.Count;
}
