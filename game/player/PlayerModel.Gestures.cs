using System;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Players;

namespace Selfcraft.Game.Player;

/// <summary>
/// Gesten an der Figur (<see cref="GestureMotion"/>): Sie liegen über der Haltung, die die Figur ohnehin hat, ob sie steht oder sitzt. Solange eine läuft, haben
/// die Arme Ellbogen, und der Kopf hängt an einem Gelenk im Hals.
/// </summary>
public sealed partial class PlayerModel
{
    /// <summary>Das Gelenk im Hals. Was über <see cref="NeckFrom"/> sitzt oder bis über <see cref="HeadFrom"/> reicht (Haare, Bart, Hüte), dreht sich mit dem Kopf.</summary>
    private const float NeckAt = 1.47f, NeckFrom = 1.5f, HeadFrom = 1.62f;

    private readonly Node3D _neck = new();
    private readonly bool[] _gripped = new bool[2]; // hat die Haltung darunter diesen Ellbogen in diesem Bild selbst gebeugt?
    private bool _waves, _nods;

    /// <summary>Die Figur ist gerade in einer Geste (für den Probelauf).</summary>
    public bool Gesturing => _waves;

    /// <summary>Kopf und Arme beweglich machen und am Ende wieder in einem Stück bauen.</summary>
    private void Loosen(bool waves, bool nods)
    {
        nods |= _plays; // PlayerModel.Music.cs
        if (waves == _waves && nods == _nods) return;
        (_waves, _nods) = (waves, nods);
        if (waves) _bent = true;
        else if (!_seated && !_plays) _bent = false; // wer sitzt oder etwas mit beiden Händen hält, stellt es im nächsten Bild selbst wieder ein
        Apply(Look);
    }

    /// <summary>Gehört dieses Stück des Rumpfs zum Kopf?</summary>
    private bool OnHead(Cuboid part) => _nods && part.Bone == Bone.Body && ((part.Min.Y + part.Max.Y) / 2 > NeckFrom || part.Max.Y > HeadFrom);

    /// <summary>
    /// Die Geste über die Haltung dieses Bildes legen; in jedem Bild zuletzt aufrufen. <paramref name="weight"/>: wie weit die Figur darin ist (0 bis 1).
    /// <paramref name="heads"/>: Die Hände sind vergeben, nur Kopf und Rumpf machen mit. <paramref name="lowers"/>: Der freie Arm sinkt herab, was er mithielt, ist weg.
    /// </summary>
    public void PoseGesture(Gesture gesture, double t, float aim, float weight, bool heads, bool lowers)
    {
        Loosen(true, GestureMotion.MovesHead(gesture));
        var pose = GestureMotion.At(gesture, t, aim);
        _neck.Basis = new Basis(Vector3.Up, pose.HeadYaw * weight) * new Basis(Vector3.Right, pose.HeadPitch * weight) * new Basis(Vector3.Back, pose.HeadRoll * weight);

        var hip = new Vector3(0, PlayerShapes.JointAt(Bone.HipRight, Look.Build).Y, 0);
        var lean = new Basis(Vector3.Right, -pose.Lean * weight);
        var stands = _seated ? _trunk.Transform : Transform3D.Identity;
        _trunk.Transform = stands * new Transform3D(lean, hip - lean * hip);

        Arm(ShoulderRight, 0, 1, heads ? null : pose.Right, pose.Shoulders * weight, weight, lowers && !heads);
        Arm(ShoulderLeft, 1, -1, heads ? null : pose.Left, pose.Shoulders * weight, weight, lowers && !heads);
    }

    /// <summary>Die Geste ist vorbei: Kopf, Schultern und Rumpf wieder wie sonst.</summary>
    public void EndGesture()
    {
        if (!_waves) return;
        _neck.Basis = Basis.Identity;
        if (!_seated) _trunk.Transform = Transform3D.Identity;
        for (int i = 0; i < 2; i++)
        {
            if (!_gripped[i]) _elbows[i].Rotation = Vector3.Zero;
            _gripped[i] = false;
        }
        Loosen(false, false); // stellt auch die Schultern wieder an ihren Platz
    }

    /// <summary>Ein Arm auf dem Weg von seiner Haltung in die der Geste: Die Hand geht vor dem Körper herum, der Arm folgt ihr.</summary>
    private void Arm(Node3D shoulder, int elbow, int side, System.Numerics.Vector3? goal, float rise, float weight, bool lowers)
    {
        float bend = _gripped[elbow] ? _elbows[elbow].Rotation.X : 0;
        var joint = PlayerShapes.JointAt(elbow == 0 ? Bone.ShoulderRight : Bone.ShoulderLeft, Look.Build);
        shoulder.Position = joint + new Vector3(0, rise, 0);
        if (goal is null && lowers) goal = new(MathF.Abs(joint.X) + 0.04f, -0.66f, -0.06f);
        if (goal is { } g && weight > 0)
        {
            var from = shoulder.Basis.GetRotationQuaternion();
            var hand = joint + new Basis(from) * (new Vector3(0, -UpperArm, 0) + new Basis(Vector3.Right, bend) * new Vector3(0, -LowerArm, 0));
            var to = new Vector3(side * g.X, joint.Y + g.Y, g.Z);
            float round = MathF.Sin(MathF.PI * weight) * Math.Min(1, hand.DistanceTo(to));
            var at = _trunk.Transform * (hand.Lerp(to, weight) + new Vector3(side * 0.06f, 0, -0.22f) * round);
            Hand(shoulder, elbow, new(at.X, at.Y, at.Z), side, Core.World.BoatDrive.Paddle);
            // am Anfang und Ende noch in die Drehung der alten Haltung hinein
            float share = Mathf.SmoothStep(0, 1, Math.Min(1, weight * 3));
            shoulder.Basis = new Basis(from.Slerp(shoulder.Basis.GetRotationQuaternion(), share));
            _elbows[elbow].Rotation = new Vector3(Mathf.Lerp(bend, _elbows[elbow].Rotation.X, share), 0, 0);
        }
        else _elbows[elbow].Rotation = new Vector3(bend, 0, 0);
        _gripped[elbow] = false;
    }
}
