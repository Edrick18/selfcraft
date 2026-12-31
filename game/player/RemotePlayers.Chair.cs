using System;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Mitspieler auf Möbeln: Ihre Figur sitzt auf der Sitzfläche, nach vorn gerichtet, und dreht sich nur ein Stück mit dem Blick.</summary>
public partial class RemotePlayers
{
    /// <summary>Das Möbel, auf dem ein Spieler sitzt, und wohin er dort schaut, oder null (<see cref="Core.Client.GameClient.Seated"/>).</summary>
    public Func<int, (BlockPos At, int Facing)?>? ChairOf { get; set; }

    /// <summary>Sitzt die Figur auf einem Möbel? Dann nimmt sie jetzt ihre Haltung ein; sonst geht es weiter wie immer.</summary>
    private bool PlaceOnChair(int id, Figure f, double delta)
    {
        if (f.Lying || ChairOf?.Invoke(id) is not { } on)
        {
            f.Chair = null;
            return false;
        }
        if (Furniture.SeatOf(_world.GetBlock(on.At.X, on.At.Y, on.At.Z)) is { } def) f.Chair = def;
        if (f.Chair is not { } seat) return false; // noch nicht geladen
        var feet = Furniture.SitFeet(on.At, seat, on.Facing);
        f.Current += (feet - f.Current) * Math.Min(1, delta * 9);
        f.Node.Position = _renderer.ToLocal(f.Current);
        f.Node.Rotation = Vector3.Zero;
        float ahead = -on.Facing * MathF.PI / 2;
        f.Body.Rotation = new Vector3(0, seat.Turns ? f.Yaw : seat.Stretched ? ahead : ahead + Math.Clamp(Mathf.AngleDifference(ahead, f.Yaw), -SeatTurn, SeatTurn), 0);
        f.Label.Position = new Vector3(0, 2.16f - SitMotion.EyeDrop(seat), 0);
        bool free = f.Main.Shown == 0 && f.Off.Shown == 0;
        f.Sit(seat, free);
        if (!free) RestArms(f, delta);
        return true;
    }

    /// <summary>Wer etwas hält, trägt es weiter vor sich; die leere Hand liegt auf dem Schenkel.</summary>
    private static void RestArms(Figure f, double delta)
    {
        foreach (var (arm, side) in new[] { (f.Main, 1), (f.Off, -1) })
        {
            arm.Lift(delta);
            if (arm.Shown == 0) arm.Shoulder.Rotation = new Vector3(0.62f, 0, -side * 0.2f);
        }
    }

    /// <summary>Sitzt ein Spieler auf dem Boden (<see cref="Core.Client.GameClient.FloorSitters"/>)?</summary>
    public Func<int, bool>? FloorOf { get; set; }

    private bool PlaceOnFloor(int id, Figure f, double delta)
    {
        if (f.Lying || FloorOf?.Invoke(id) != true) return false;
        f.Current += (f.Target - f.Current) * (Exact ? 1 : Math.Min(1, delta * 9));
        f.Node.Position = _renderer.ToLocal(f.Current);
        f.Node.Rotation = Vector3.Zero;
        f.Body.Rotation = new Vector3(0, f.Yaw, 0);
        f.Label.Position = new Vector3(0, 2.16f - SitMotion.FloorEyeDrop, 0);
        bool free = f.Main.Shown == 0 && f.Off.Shown == 0;
        f.SitOnGround(free);
        if (!free) RestArms(f, delta);
        return true;
    }
}
