using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Die Figur beim Spielen (<see cref="MusicMotion"/>): beide Hände am Instrument, der Rumpf neigt sich, der Kopf nickt mit. Liegt über der Haltung im Stehen oder Sitzen.</summary>
public sealed partial class PlayerModel
{
    private MeshInstance3D? _instrument;
    private Instrument _instrumentKind;
    private bool _plays;

    private static readonly Dictionary<Instrument, ArrayMesh> InstrumentMeshes = [];

    private static ArrayMesh InstrumentMesh(Instrument kind)
    {
        if (InstrumentMeshes.TryGetValue(kind, out var mesh)) return mesh;
        var data = new MeshData();
        Models.Emit(data, kind switch
        {
            Instrument.Ocarina => Models.OcarinaShape(false), Instrument.Recorder => Models.RecorderShape.Value, Instrument.FrameDrum => Models.FrameDrumShape.Value, Instrument.Lute => Models.LuteShape.Value,
            _ => Models.DrumMallet,
        }, 0, 0, 0, 1, 1);
        mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return InstrumentMeshes[kind] = mesh;
    }

    /// <summary>In jedem Bild nach Beinen und Sitz aufrufen, vor einer Geste; <see cref="EndMusic"/> beendet es.</summary>
    public void PoseMusic(in PlayingPose pose, Instrument kind, float brightness)
    {
        if (!_plays)
        {
            (_plays, _nods, _bent) = (true, true, true);
            Apply(Look);
        }
        var hip = new Vector3(0, PlayerShapes.JointAt(Bone.HipRight, Look.Build).Y, 0);
        var lean = new Basis(Vector3.Right, -pose.Lean);
        var stands = _seated ? _trunk.Transform : new Transform3D(Basis.Identity, new Vector3(0, -Sunk, 0));
        _trunk.Transform = stands * new Transform3D(lean, hip - lean * hip);
        _neck.Basis = new Basis(Vector3.Right, -pose.Nod);
        Hand(ShoulderRight, 0, pose.Right, 1, BoatDrive.Paddle);
        Hand(ShoulderLeft, 1, pose.Left, -1, BoatDrive.Paddle);
        if (!pose.Holds)
        {
            if (_instrument is not null) _instrument.Visible = false;
            return;
        }
        if (_instrument is null) AddChild(_instrument = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        if (_instrument.Mesh is null || _instrumentKind != kind) (_instrument.Mesh, _instrumentKind) = (InstrumentMesh(kind), kind);
        _instrument.Visible = true;
        float s = pose.Scale * 16;
        _instrument.Transform = new Transform3D(new Basis(V(pose.X) * s, V(pose.Y) * s, V(pose.Z) * s), V(pose.At));
        ItemMeshes.SetHeldLight(_instrument, brightness);

        static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    }

    /// <summary>Fertig gespielt: Arme, Rumpf und Kopf wieder wie sonst.</summary>
    public void EndMusic()
    {
        if (!_plays) return;
        _plays = false;
        if (_instrument is not null) _instrument.Visible = false;
        if (!_waves) (_nods, _bent) = (false, _seated && _bent);
        _neck.Basis = Basis.Identity;
        if (!_seated) _trunk.Transform = Transform3D.Identity;
        ShoulderRight.Basis = ShoulderLeft.Basis = Basis.Identity;
        foreach (var e in _elbows) e.Rotation = Vector3.Zero;
        _gripped[0] = _gripped[1] = false;
        Apply(Look);
    }
}
