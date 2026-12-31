using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Hinter dem Pflug: Das Tier gibt den Schritt vor, beide Hände liegen am Griff, und ein Klick auf ein Tier im Halfter wirkt einmal, auch wenn die
/// Taste liegen bleibt.
/// </summary>
public partial class PlayerController
{
    /// <summary>Der Pflug, den ein Spieler führt (<see cref="EntityRenderer.GripOf"/>).</summary>
    public Func<int, PlowGrip?>? GripOf { get; set; }

    private float _gripping; // 0: die Hände sind frei, 1: beide liegen am Griff

    /// <summary>Für den Probelauf: wie fest die Hände am Pflug liegen (0 bis 1).</summary>
    public float Gripping => _gripping;

    /// <summary>
    /// Wer vorwärts geht und dabei einen Pflug führt, geht so schnell wie das Tier und wartet nach dem Wenden, bis es wieder vor ihm ist
    /// (<see cref="Draft.PlowmanSpeed"/>). Der Griff zieht ihn sacht auf die Bahn, solange er nicht selbst zur Seite geht. Mit Umschalt ist die Schar
    /// angehoben, dann geht es zügig über Land.
    /// </summary>
    private MoveInput BehindPlow(MoveInput input)
    {
        if (input.Forward <= 0) return input;
        foreach (var e in _client.Entities.Values)
        {
            if (e.Harness is not { } h || !FieldMachines.HasGrip(h.Work) || h.LedBy != _client.PlayerId) continue;
            double pace = Draft.PlowmanSpeed(e.Kind, (byte)e.ItemId, e.Position - _body.Position, _body.Yaw, input.Sneak);
            if (input.Strafe == 0 && GripOf?.Invoke(_client.PlayerId) is { } grip)
            {
                var way = grip.Middle - _body.Position;
                double ahead = -way.X * Math.Sin(_body.Yaw) - way.Z * Math.Cos(_body.Yaw), aside = way.X * Math.Cos(_body.Yaw) - way.Z * Math.Sin(_body.Yaw);
                var across = grip.Right - grip.Left;
                bool straight = across.X * Math.Cos(_body.Yaw) - across.Z * Math.Sin(_body.Yaw) > 0.94 * across.Length; // steht das Gespann noch schräg, führte er in die Irre
                if (straight && ahead > 0.2 && Math.Abs(aside) is > 0.03 and < 1.2) input = input with { Strafe = Math.Clamp(aside, -0.3, 0.3) };
            }
            if (input.Sneak) return input with { Guard = pace / (PlayerBody.SneakSpeed * _body.Pace) };
            double own = PlayerBody.WalkSpeed * _body.Pace * (1 - input.Load);
            return input with { Sprint = false, Forward = input.Forward * Math.Min(1, pace / own) };
        }
        return input;
    }

    /// <summary>Rechtsklick auf ein Nutztier: mit Umschalt, wenn sie gedrückt ist. Halfter und Pflug wechseln nur einmal je Klick.</summary>
    private void UseAnimal(ClientEntity animal)
    {
        _client.UseEntity(animal.Id, KeyMap.Held(GameAction.Sneak));
        _placeTimer = animal.Harness is not null || _client.Inventory.SelectedStack.Id is ItemIds.Halter || FieldMachines.IsImplement(_client.Inventory.SelectedStack.Id) ? 1e9 : 0.5;
    }

    /// <summary>Das Tier zum Pflug, auf den man mit leerer Hand blickt (<see cref="EntityRenderer.PlowOnRay"/>).</summary>
    public Func<Vec3d, Vec3d, double, int?>? PlowOnRay { get; set; }

    /// <summary>Rechtsklick mit leerer Hand auf den Pflug: dasselbe wie auf das Tier davor, das vom Griff aus fast außer Reichweite steht.</summary>
    private bool UseHitchedPlow()
    {
        if (!_client.Inventory.SelectedStack.IsEmpty || PlowOnRay?.Invoke(AimEye, AimLook, AttackReach) is not { } id || !_client.Entities.TryGetValue(id, out var animal)) return false;
        UseAnimal(animal);
        return true;
    }

    /// <summary>
    /// Beide Arme greifen zum Quergriff und halten ihn, wohin man auch sieht. Wer etwas in der Hand hält, lässt den Pflug los, sobald er steht.
    /// Nach allem anderen aufrufen, was die Arme bewegt.
    /// </summary>
    private void HoldPlow(double delta)
    {
        var v = _body.Velocity;
        bool free = _client.Inventory.SelectedStack.IsEmpty || v.X * v.X + v.Z * v.Z > 0.3;
        var grip = free && _cycle <= 0 && !InBoat && !_client.IsDead ? GripOf?.Invoke(_client.PlayerId) : null;
        if (grip is { } g)
        {
            var way = g.Middle - _body.Position;
            if (way.X * way.X + way.Z * way.Z > 1.3 * 1.3 || Math.Abs(way.Y - 1) > 0.8) grip = null;
        }
        float before = _gripping;
        _gripping = Mathf.MoveToward(_gripping, grip is null ? 0 : 1, (float)delta * 4);
        if (_gripping <= 0 && before <= 0) return;
        if (grip is { } at) _lastGrip = at;
        bool holds = _gripping > 0;
        _held.Visible = !holds && _heldId != 0 && ItemRegistry.Exists(_heldId);
        _offHeld.Visible = !holds;
        _offShoulder.Visible = holds || ShowsOffHand;
        if (!holds) return;
        float k = Mathf.SmoothStep(0, 1, _gripping);
        Reach(_shoulder, _lastGrip.Right, 1);
        Reach(_offShoulder, _lastGrip.Left, -1);
        _wrist.Rotation = new Vector3(_wrist.Rotation.X * (1 - k), 0, 0);

        void Reach(Node3D arm, Vec3d to, int side)
        {
            var from = arm.Transform;
            // ein freier linker Arm kommt von unten ins Bild
            if (side < 0 && _offId == 0) from = OffShoulderRest.Translated(new Vector3(0, -0.45f, 0));
            var goal = _hands.GlobalTransform.AffineInverse() * _renderer.ToLocal(to) + new Vector3(0, 0.035f, 0);
            var shoulder = new Vector3(side * 0.34f, -0.45f, 0.08f);
            var look = Basis.LookingAt(goal - shoulder, Vector3.Up);
            var there = new Transform3D(look, goal - look * (WristAt + new Vector3(0, -0.005f, -0.04f)));
            arm.Transform = new Transform3D(new Basis(from.Basis.GetRotationQuaternion().Slerp(look.GetRotationQuaternion(), k)), from.Origin.Lerp(there.Origin, k));
        }
    }

    private PlowGrip _lastGrip;

    /// <summary>Sämaschine und Mähmaschine in der Faust: am Quergriff gepackt, der Rahmen schräg vor dem Körper, damit man Räder und Haspel sieht.</summary>
    private static Transform3D FieldGearHold(Transform3D wristRest, float side)
    {
        const float size = 0.62f;
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(38 * side)) * new Basis(Vector3.Right, Mathf.DegToRad(16));
        var fist = wristRest * new Vector3(0, -0.005f, -0.04f) + new Vector3(0, 0.02f, 0);
        return wristRest.AffineInverse() * new Transform3D(turn.Scaled(new Vector3(size, size, size)), fist) * new Transform3D(Basis.Identity, -AnimalMeshes.ToGodot(Core.Meshing.Models.FieldCarried));
    }

    /// <summary>
    /// Der Pflug in der Faust: unten am Sterz gepackt, die Nase gehoben und quer vor dem Körper. So verdeckt der Arm weder Baum noch Schar.
    /// </summary>
    private static Transform3D PlowHold(Transform3D wristRest, float side)
    {
        const float size = 0.5f;
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(66 * side)) * new Basis(Vector3.Right, Mathf.DegToRad(44));
        var fist = wristRest * new Vector3(0, -0.005f, -0.04f) + new Vector3(0, 0.01f, 0);
        return wristRest.AffineInverse() * new Transform3D(turn.Scaled(new Vector3(size, size, size)), fist) * new Transform3D(Basis.Identity, -AnimalMeshes.ToGodot(Core.Meshing.Models.PlowCarried));
    }
}
