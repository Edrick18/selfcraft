using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Game.World;

// Halfter am Kopf: ein zweites Netz am selben Gerüst, es macht jede Bewegung des Kopfes mit
internal sealed partial class AnimalRig
{
    private readonly (EntityKind Kind, byte Variant, byte Breed) _who;
    private MeshInstance3D? _halter;
    private Vector3 _ring; // Ring unter dem Kinn, gemessen ab dem Kopfgelenk
    private int _headBone;

    /// <summary>Trägt es gerade ein Halfter?</summary>
    public bool Harnessed => _halter is { Visible: true };

    /// <summary>Legt das Halfter an oder nimmt es ab; Arten ohne Halfter bleiben, wie sie sind.</summary>
    public void Harness(bool on)
    {
        if (_halter is not null) _halter.Visible = on;
        if (!on || _halter is not null || AnimalMeshes.Halter(_who.Kind, _who.Variant, _who.Breed) is not { } entry || AnimalFigures.HalterFor(_who.Kind, _who.Variant, _who.Breed) is not { } fit) return;
        _halter = new MeshInstance3D { Mesh = entry.Mesh, Skin = entry.Skin, Skeleton = new NodePath("..") };
        _skeleton.AddChild(_halter);
        _halter.Put("item_light", _light);
        _headBone = _entry.Figure.IndexOf(Joint.Head);
        _ring = AnimalMeshes.ToGodot(fit.Ring - _entry.Figure.Joints[_headBone].Pivot) * _entry.Figure.Scale;
    }

    /// <summary>Wo das Seil am Halfter hängt, im Raum der Figur (<see cref="Node"/>, noch ohne deren Drehung und Lage); null ohne Halfter.</summary>
    public Vector3? HalterRing => Harnessed ? _skeleton.GetBoneGlobalPose(_headBone) * _ring : null;
}
