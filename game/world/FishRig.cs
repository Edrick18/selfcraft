using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Ein Fisch im Spiel: das geteilte Netz seiner Art (<see cref="FishFigures"/>) an einem eigenen Gerüst, bewegt nach <see cref="FishMotion"/>.
/// Auch der Sprung ist nur ein Bild: Auf dem Server bleibt er im Wasser.
/// </summary>
internal sealed class FishRig
{
    /// <summary>So lange steigt er vor dem Sprung zur Fläche (<see cref="FishMotion.RiseSeconds"/>) und taucht danach wieder ab.</summary>
    private const double Dive = 0.45;

    /// <summary>So viel vom Licht, das ihm das Wasser nimmt, bekommt er zurück.</summary>
    private const float Shimmer = 0.35f;

    private readonly AnimalMeshes.Entry _entry;
    private readonly Skeleton3D _skeleton = new();
    private readonly MeshInstance3D _mesh;
    private readonly AnimalPose _pose = new();
    private readonly double _length;
    private readonly FishGait _gait;
    private double _phase, _speed, _rise, _turn, _dry, _waiting;
    private double _jump = double.PositiveInfinity;
    private Vector2 _light = new(-1, -1);
    private bool _wet;

    public FishRig(FishKind kind, float size)
    {
        var entry = _entry = AnimalMeshes.Get(kind);
        _length = Fishes.Get(kind).Length * size;
        _gait = FishWays.GaitOf(kind);
        var joints = entry.Figure.Joints;
        for (int i = 0; i < joints.Length; i++)
        {
            var (joint, parent, pivot) = joints[i];
            _skeleton.AddBone(joint.ToString());
            var from = System.Numerics.Vector3.Zero;
            if (parent is { } p)
            {
                int at = entry.Figure.IndexOf(p);
                _skeleton.SetBoneParent(i, at);
                from = joints[at].Pivot;
            }
            _skeleton.SetBoneRest(i, new Transform3D(Basis.Identity, AnimalMeshes.ToGodot(pivot - from)));
        }
        _skeleton.ResetBonePoses();
        _skeleton.Scale = Vector3.One * size;
        BlockMaterials.FishVeil.Put("coat", BlockMaterials.Animals.GetShaderParameter("coat"));
        _mesh = new MeshInstance3D { Mesh = entry.Mesh, Skin = entry.Skin, Skeleton = new NodePath(".."), MaterialOverlay = BlockMaterials.FishVeil };
        _skeleton.AddChild(_mesh);
        Node.AddChild(_skeleton);
    }

    /// <summary>Knoten in der Welt; der Ursprung ist die Mitte des Fischs.</summary>
    public Node3D Node { get; } = new();

    public bool Jumping => _jump < FishMotion.RiseSeconds + FishMotion.JumpSeconds + Dive;

    /// <summary>Er springt: erst hinauf zur Fläche, dann im Bogen durch die Luft und wieder hinunter.</summary>
    public void Jump() => _jump = 0;

    /// <summary>
    /// Einen Augenblick weiter. <paramref name="speed"/> waagerecht und <paramref name="rise"/> senkrecht in Blöcken je Sekunde,
    /// <paramref name="turn"/> in Bogenmaß je Sekunde nach links, <paramref name="depth"/>: so tief unter der Fläche (null: auf dem Trockenen),
    /// <paramref name="distance"/> zur Kamera: ferne Fische bewegen ihre Gelenke seltener. Liefert die Wucht, mit der er gerade die Fläche
    /// durchbricht, sonst 0.
    /// </summary>
    public float Animate(double speed, double rise, double turn, double? depth, double delta, double time, int seed, float distance)
    {
        double soft = Math.Min(1, delta * 7);
        _speed += (speed - _speed) * soft;
        _rise += (rise - _rise) * soft;
        _turn += (turn - _turn) * soft;
        _dry += ((depth is null ? 1 : 0) - _dry) * Math.Min(1, delta * 8);
        _wet = depth is not null;
        _mesh.Put("surface", depth is { } under ? Node.Position.Y + (float)under : -1e6f);
        float splash = Leap(depth ?? 0, delta, time, seed);
        _phase += FishMotion.Advance(_length, Jumping ? 6 * _length : _speed, delta) * (1 + 1.5 * _dry);
        _waiting += delta;
        if (_waiting < (distance < 20 ? 0 : distance < 40 ? 0.03 : 0.08)) return splash;
        _waiting = 0;
        FishMotion.Set(_pose, _phase, _speed / _length, _turn, time, seed, (float)_dry, _gait);
        var joints = _entry.Figure.Joints;
        for (int i = 0; i < joints.Length; i++)
        {
            var q = _pose.RotationOf(joints[i].Joint);
            _skeleton.SetBonePoseRotation(i, new Quaternion(q.X, q.Y, q.Z, q.W));
        }
        return splash;
    }

    /// <summary>Lage im Wasser, im Sprung und an Land.</summary>
    private float Leap(double depth, double delta, double time, int seed)
    {
        float pitch = (float)Math.Clamp(Math.Atan2(_rise, Math.Max(0.4, _speed)) * 0.8, -0.7, 0.7), up = 0, splash = 0;
        if (Jumping && depth > 0)
        {
            double before = _jump;
            _jump += delta;
            double air = FishMotion.RiseSeconds, land = air + FishMotion.JumpSeconds;
            if (_jump < air)
            {
                float k = Mathf.SmoothStep(0, 1, (float)(_jump / air));
                (up, pitch) = ((float)depth * k, 0.95f * k);
            }
            else if (_jump < land)
            {
                (up, pitch) = FishMotion.Jump((_jump - air) / FishMotion.JumpSeconds, _length);
                up += (float)depth;
            }
            else if (_jump < land + Dive)
            {
                float k = 1 - Mathf.SmoothStep(0, 1, (float)((_jump - land) / Dive));
                (up, pitch) = ((float)depth * k, -0.95f * k);
            }
            if (before < air && _jump >= air) splash = 0.12f;
            if (before < land && _jump >= land) splash = (float)Math.Clamp(0.2 + _length * 0.35, 0.2, 0.7);
        }
        // An Land liegt er auf der Seite und schlägt; ein Plattfisch liegt schon
        float roll = (float)_dry * ((_gait == FishGait.Flat ? 0 : 1.45f) + 0.18f * (float)Math.Sin(time * 11 + seed));
        _skeleton.Position = new Vector3(0, up, 0);
        _skeleton.Rotation = new Vector3(pitch * (1 - (float)_dry), 0, roll);
        return splash;
    }

    /// <summary>
    /// Licht an der Stelle (Himmel, Fackel 0..1), gleitet von Block zu Block über. Unter Wasser fällt das Tageslicht schnell ab; Fische schimmern
    /// dort heller als der Grund, sonst wären sie nur Schatten. <paramref name="hurt"/>: Treffer.
    /// </summary>
    public void SetLight(float sky, float block, bool hurt, double delta)
    {
        var target = new Vector2(_wet && sky > 0 ? Mathf.Lerp(sky, 1, Shimmer) : sky, block);
        _light = _light.X < 0 ? target : _light.Lerp(target, (float)Math.Min(1, delta * 6));
        _mesh.Put("item_light", _light);
        _mesh.Put("hurt", hurt ? 0.6f : 0f);
    }
}
