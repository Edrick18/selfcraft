using System;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;

namespace Selfcraft.Game.Player;

// Die Figur im Sattel (Content/Riding): bei Mitspielern und beim eigenen Körper dieselbe Haltung.
public partial class RemotePlayers
{
    /// <summary>Wo ein Reiter sitzt und wohin sein Tier schaut, oder null (<c>EntityRenderer.RiderPlace</c>).</summary>
    public Func<int, (Vec3d Feet, float Yaw)?>? RiderPlace { get; set; }

    private bool PlaceOnMount(int id, Figure f, double delta)
    {
        if (f.Lying || RiderPlace?.Invoke(id) is not { } at) return false;
        f.Aboard = true;
        f.Main.Rest = f.Off.Rest = true; // die Hände am Zügel
        f.Current = at.Feet;
        f.Node.Position = _renderer.ToLocal(at.Feet);
        f.Node.Rotation = Vector3.Zero;
        f.Body.Rotation = new Vector3(0, at.Yaw, 0);
        f.Label.Position = new Vector3(0, 2.16f, 0);
        f.Stride = Sounds.Stride * 0.6;
        f.Ride();
        return true;
    }

    private sealed partial class Figure
    {
        public void Ride() => _model.PoseRide();
    }
}

public sealed partial class PlayerModel
{
    /// <summary>
    /// Rittlings auf einem Tier: die Hüfte in gewohnter Höhe auf dem Sattel, die Schenkel nach vorn und außen, die Unterschenkel hängen, die Fäuste am Zügel.
    /// In jedem Bild aufrufen, statt <see cref="SetLegs"/>; <see cref="Unseat"/> stellt die Figur wieder hin.
    /// </summary>
    public void PoseRide()
    {
        _seated = true;
        _seatTicks = Time.GetTicksMsec();
        CarryBags(false);
        BendArms(true);
        HoldPaddle(false, 0);
        float hip = PlayerShapes.JointAt(Bone.HipRight, Look.Build).Y;
        _trunk.Transform = new Transform3D(Basis.Identity, new Vector3(0, -Sunk, 0));
        foreach (var (thigh, knee, skirt, side) in new[] { (Bone.HipRight, Bone.KneeRight, Bone.SkirtRight, 1f), (Bone.HipLeft, Bone.KneeLeft, Bone.SkirtLeft, -1f) })
        {
            var rest = PlayerShapes.JointAt(thigh, Look.Build);
            _bones[(int)thigh].Position = rest;
            _bones[(int)skirt].Position = PlayerShapes.JointAt(skirt, Look.Build) with { Y = hip };
            _bones[(int)thigh].Basis = new Basis(Vector3.Back, side * 0.5f) * new Basis(Vector3.Right, 1.15f);
            _bones[(int)knee].Rotation = new Vector3(-1.25f, 0, 0);
            _bones[(int)skirt].Basis = new Basis(Vector3.Back, side * 0.5f) * new Basis(Vector3.Right, 1.05f); // spreizt mit dem Schenkel
        }
        DrapeCloak(hip);
        Hand(ShoulderRight, 0, new System.Numerics.Vector3(0.14f, hip + 0.2f, -0.34f), 1, Selfcraft.Core.World.BoatDrive.Paddle);
        Hand(ShoulderLeft, 1, new System.Numerics.Vector3(-0.14f, hip + 0.2f, -0.34f), -1, Selfcraft.Core.World.BoatDrive.Paddle);
    }
}
