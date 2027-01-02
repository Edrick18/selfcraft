using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Ski und Kufen unter den Füßen, Stöcke in den Händen, und wie man damit steht (<see cref="TravelMotion"/>). Solange etwas davon an den Füßen sitzt, hat die Figur
/// Knöchel: So bleiben Schuh und Ski flach auf dem Schnee, auch wenn die Knie tief gebeugt sind.
/// </summary>
public sealed partial class PlayerModel
{
    private const float AnkleUp = 0.09f, LowShin = Shin - AnkleUp;

    /// <summary>Was unter dieser Höhe (im Rahmen des Knies) liegt, gehört zum Fuß.</summary>
    private const float FootBelow = -(Shin - 0.105f);

    /// <summary>Die Zehen von der Mitte der Sohle aus: Um sie hebt sich die Ferse.</summary>
    private static readonly Vector3 Toes = new(0, 0, -0.13f);

    private readonly Node3D[] _ankles = [new(), new()];
    private readonly MeshInstance3D[] _poles = [new() { Visible = false }, new() { Visible = false }];
    private readonly List<MeshInstance3D> _gear = [];
    private bool _jointed;

    private static readonly Dictionary<ushort, ArrayMesh> GearMeshes = new();

    private ushort GearOn => _worn.Length > TravelIds.FeetSlot && TravelIds.IsGear(_worn[TravelIds.FeetSlot]) ? _worn[TravelIds.FeetSlot] : (ushort)0;

    /// <summary>So viel höher steht die Figur mit dem, was sie an den Füßen hat.</summary>
    public float GearRise => GearOn is var g && TravelIds.IsSkis(g) ? TravelMotion.SkiRise : TravelIds.IsSkates(g) ? TravelMotion.SkateRise : 0;

    private static ArrayMesh GearMesh(ushort id)
    {
        if (GearMeshes.TryGetValue(id, out var mesh)) return mesh;
        var m = new MeshData();
        Models.Emit(m, id == TravelIds.Poles ? Models.SkiPole() : TravelIds.IsSkates(id) ? Models.Skate(id == TravelIds.IronSkates) : Models.Ski(TravelIds.IsSteel(id), TravelIds.HasSkins(id)), 0, 0, 0, 1, 0);
        mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return GearMeshes[id] = mesh;
    }

    /// <summary>Im Aufbau der Figur: Knöchel und Stöcke anlegen (Knoten ohne Eltern gäbe mit ihr niemand frei).</summary>
    private void HangAnkles()
    {
        for (int i = 0; i < 2; i++)
        {
            _bones[(int)(i == 0 ? Bone.KneeRight : Bone.KneeLeft)].AddChild(_ankles[i]);
            _ankles[i].Position = new Vector3(0, -LowShin, 0);
            AddChild(_poles[i]);
        }
    }

    /// <summary>Gehört das Stück zum Fuß? Dann hängt es am Knöchel, wenn es einen gibt.</summary>
    private bool OnFoot(Cuboid part)
    {
        if (!_jointed || part.Bone is not (Bone.KneeRight or Bone.KneeLeft) || (part.Min.Y + part.Max.Y) / 2 > FootBelow) return false;
        var up = new Vector3(0, LowShin, 0);
        Piece(part with { Min = part.Min + up, Max = part.Max + up }, _ankles[part.Bone == Bone.KneeRight ? 0 : 1]);
        return true;
    }

    /// <summary>Nach dem Umziehen: Ski oder Kufen unter die Sohlen.</summary>
    private void HangGear()
    {
        _gear.Clear(); // die Knoten selbst hat Apply schon mit allen anderen entfernt
        if (GearOn is not (> 0 and var id)) return;
        for (int i = 0; i < 2; i++)
        {
            var node = new MeshInstance3D { Mesh = GearMesh(id), Position = new Vector3(0, -AnkleUp, 0) };
            ItemMeshes.SetHeldLight(node, _brightness);
            _ankles[i].AddChild(node);
            _gear.Add(node);
            _meshes.Add(node);
        }
    }

    private void ShowGear(bool on)
    {
        foreach (var g in _gear) g.Visible = on;
        if (!on) _poles[0].Visible = _poles[1].Visible = false;
    }

    private void LightGear()
    {
        foreach (var g in _gear) ItemMeshes.SetHeldLight(g, _brightness);
        foreach (var p in _poles) if (p.Visible) ItemMeshes.SetHeldLight(p, _brightness);
    }

    /// <summary>Beim Gehen bleiben Ski und Kufen fast waagerecht.</summary>
    private void LevelFeet()
    {
        if (!_jointed) return;
        ShowGear(true);
        _poles[0].Visible = _poles[1].Visible = false;
        foreach (var g in _gear) g.Transform = new Transform3D(Basis.Identity, new Vector3(0, -AnkleUp, 0));
        for (int i = 0; i < 2; i++)
        {
            float lean = _bones[(int)(i == 0 ? Bone.HipRight : Bone.HipLeft)].Rotation.X + _bones[(int)(i == 0 ? Bone.KneeRight : Bone.KneeLeft)].Rotation.X;
            _ankles[i].Rotation = new Vector3(-lean * 0.88f, 0, 0);
        }
    }

    /// <summary>Auf Ski oder Kufen; in jedem Bild aufrufen, statt <see cref="SetLegs"/>. <paramref name="handsFree"/>: Die Hände halten nichts oder die Stöcke.</summary>
    public void PoseSkim(in SkimState s, bool handsFree)
    {
        var pose = TravelMotion.Pose(s);
        bool free = handsFree || s.Fallen > 0.35f;
        PoseAboard(BoatDrive.Sail, false, 0, 0, free ? pose : pose with { HandRight = null, HandLeft = null });
        CarryBags(true);
        ShowGear(true);
        float toe = TravelMotion.ToeIn(s);
        for (int i = 0; i < 2; i++)
        {
            int side = i == 0 ? 1 : -1;
            var foot = i == 0 ? pose.FootRight : pose.FootLeft;
            // gestürzt zeigen die Spitzen nach oben und auseinander
            var flat = new Basis(Vector3.Up, side * (toe - 0.5f * s.Fallen)) * new Basis(Vector3.Right, 0.85f * s.Fallen);
            var sole = new Vector3(foot.X, foot.Y, foot.Z);
            float heel = TravelMotion.Heel(s, i == 0 ? pose.FootRight.Z - pose.FootLeft.Z : pose.FootLeft.Z - pose.FootRight.Z);
            var up = new Basis(Vector3.Right, -heel);
            Stand(i, sole + flat * (Toes - up * Toes), flat * up);
            if (i < _gear.Count) // der Ski bleibt liegen, wenn sich die Ferse hebt
            {
                var back = up.Inverse();
                _gear[i].Transform = new Transform3D(back, Toes - back * Toes - new Vector3(0, AnkleUp, 0));
            }
            bool shown = s.Poles && free;
            _poles[i].Visible = shown;
            if (!shown || (i == 0 ? pose.HandRight : pose.HandLeft) is not { } hand) continue;
            _poles[i].Mesh ??= GearMesh(TravelIds.Poles);
            var way = TravelMotion.Pole(s, side, hand);
            var y = -new Vector3(way.X, way.Y, way.Z);
            var x = y.Cross(Vector3.Back);
            x = x.LengthSquared() > 1e-4f ? x.Normalized() : Vector3.Right;
            _poles[i].Transform = new Transform3D(new Basis(x, y, x.Cross(y)), new Vector3(hand.X, hand.Y, hand.Z));
            ItemMeshes.SetHeldLight(_poles[i], _brightness);
        }
    }

    /// <summary>Ein Bein so beugen, dass die Sohle an <paramref name="foot"/> steht, in der Lage <paramref name="flat"/>; anders als <see cref="Leg"/> auch zur Seite hin.</summary>
    private void Stand(int i, Vector3 foot, Basis flat)
    {
        int side = i == 0 ? 1 : -1;
        var hip = _bones[(int)(i == 0 ? Bone.HipRight : Bone.HipLeft)];
        var knee = _bones[(int)(i == 0 ? Bone.KneeRight : Bone.KneeLeft)];
        var way = foot + flat * new Vector3(0, AnkleUp, 0) - hip.Position;
        float far = Math.Clamp(way.Length(), 0.12f, (Thigh + LowShin) * 0.998f);
        var toward = way.Normalized();
        var hint = new Vector3(side * 0.12f, 0.1f, -1); // die Knie nach vorn und etwas nach außen
        var ahead = (hint - toward * hint.Dot(toward)).Normalized();
        float cos = Math.Clamp((Thigh * Thigh + far * far - LowShin * LowShin) / (2 * Thigh * far), -1, 1), sin = MathF.Sqrt(1 - cos * cos);
        var upper = toward * cos + ahead * sin;
        var lower = (toward * far - upper * Thigh).Normalized();
        var z = lower - upper * lower.Dot(upper); // der Unterschenkel weicht nach hinten aus
        if (z.LengthSquared() < 1e-5f) z = Vector3.Back - upper * Vector3.Back.Dot(upper);
        z = z.Normalized();
        var y = -upper;
        hip.Basis = new Basis(y.Cross(z), y, z);
        knee.Rotation = new Vector3(-MathF.Acos(Math.Clamp(upper.Dot(lower), -1, 1)), 0, 0);
        _ankles[i].Basis = (hip.Basis * knee.Basis).Inverse() * flat;
        _bones[(int)(i == 0 ? Bone.SkirtRight : Bone.SkirtLeft)].Basis = hip.Basis;
    }

    /// <summary>Im Korb des Ballons (<see cref="TravelMotion.Aloft"/>).</summary>
    public void PoseAloft(SeatPose pose)
    {
        PoseAboard(BoatDrive.Sail, false, 0, 0, pose);
        CarryBags(true);
    }
}
