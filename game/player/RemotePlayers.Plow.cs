using System;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Mitspieler hinter dem Pflug: Beide Hände liegen am Quergriff, solange er in Reichweite ist.</summary>
public partial class RemotePlayers
{
    /// <summary>Der Pflug, den ein Spieler führt (<see cref="EntityRenderer.GripOf"/>).</summary>
    public Func<int, PlowGrip?>? GripOf { get; set; }

    /// <summary>Für den Probelauf: Hat dieser Mitspieler die Hände am Pflug?</summary>
    public bool Plowing(int id) => _figures.TryGetValue(id, out var f) && f.Plowing;

    /// <summary>Die Arme zum Griff führen, nachdem sie sich mit dem Gang bewegt haben.</summary>
    private void HoldPlow(int id, Figure f)
    {
        var grip = f.Lying || f.Aboard ? null : GripOf?.Invoke(id);
        if (grip is { } g)
        {
            var way = g.Middle - f.Current;
            if (way.X * way.X + way.Z * way.Z > 1.15 * 1.15 || Math.Abs(way.Y - 1) > 0.8) grip = null;
        }
        if (grip is null && !f.Plowing) return;
        if (f.Plowing != grip is not null)
        {
            f.Plowing = grip is not null;
            f.Main.Rest = f.Off.Rest = f.Plowing || f.Lying;
        }
        if (grip is not { } at) { f.LetGo(); return; }
        var feet = f.Body.GlobalTransform.AffineInverse();
        f.Grasp(feet * _renderer.ToLocal(at.Right), feet * _renderer.ToLocal(at.Left));
    }
}
