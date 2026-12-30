using System;
using Godot;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Mitspieler in der Lore und auf der Lok: Ihre Figur ist fest auf dem gezeigten Fahrzeug, statt den Meldungen des Servers nachzulaufen.</summary>
public partial class RemotePlayers
{
    /// <summary>Platz eines Spielers auf einem Fahrzeug, oder null (<see cref="EntityRenderer.RideOf"/>).</summary>
    public Func<int, WagonSeat?>? RideOf { get; set; }

    /// <summary>Wo die linke Hand des Fahrers liegt (Rahmen der Lok, Blöcke): an der Haltestange.</summary>
    private static readonly Vector3 Handrail = new(-0.35f, 0.8f, 0.3f);

    /// <summary>Wo der Mitfahrer in der Lore sich rechts am Rand festhält (von seinen Füßen aus); links ebenso.</summary>
    private static readonly Vector3 TubRim = new(0.36f, 0.32f, -0.24f);

    private bool PlaceInWagon(int id, Figure f, double delta)
    {
        if (f.Lying || RideOf?.Invoke(id) is not { } seat)
        {
            if (f.OnWagon) (f.OnWagon, f.Main.Rest, f.Off.Rest) = (false, f.Lying, f.Lying);
            return false;
        }
        bool driver = seat.Wagon.Def.Kind == WagonKind.Loco;
        f.OnWagon = true;
        if (f.Main.Rest != driver) f.Main.Rest = f.Off.Rest = driver;
        f.Current = seat.Feet;
        f.Node.Position = seat.At.Origin;
        f.Body.Basis = seat.At.Basis; // zum Umdrehen ist in Wanne und Führerstand kein Platz
        if (!driver)
        {
            f.Label.Position = new Vector3(0, 2.16f - Core.Figures.SitMotion.EyeDrop(PlayerController.TubSeat), 0);
            bool free = f.Main.Shown == 0 && f.Off.Shown == 0;
            f.SitInTub(PlayerController.TubSeat, free);
            if (free) f.Grasp(TubRim, TubRim with { X = -TubRim.X });
            else
                foreach (var (arm, side) in new[] { (f.Main, 1), (f.Off, -1) })
                {
                    arm.Lift(delta);
                    if (arm.Shown == 0) arm.Shoulder.Rotation = new Vector3(0.62f, 0, -side * 0.2f);
                }
            return true;
        }
        f.Label.Position = new Vector3(0, 2.16f, 0);
        f.Walk(0, 0);
        // rechts am Fahrhebel, links an der Haltestange
        var feet = new Vector3((float)seat.Wagon.Def.Seat.X, (float)seat.Wagon.Def.Seat.Y, (float)seat.Wagon.Def.Seat.Z);
        var pivot = Models.LocoPivot(LocoPart.Lever);
        var grip = new Vector3(pivot.X, pivot.Y, pivot.Z) / 16 + new Basis(Vector3.Right, -seat.Wagon.Lever * Models.LeverTilt) * new Vector3(0, 0.31f, 0);
        f.Grasp(grip - feet, Handrail - feet);
        return true;
    }
}
