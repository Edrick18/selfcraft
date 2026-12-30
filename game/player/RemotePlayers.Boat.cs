using System;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Mitspieler im Boot: Ihre Figur sitzt fest auf dem Platz des gezeigten Boots, statt den Meldungen des Servers nachzulaufen.</summary>
public partial class RemotePlayers
{
    /// <summary>Platz eines Spielers im Boot, oder null (<see cref="EntityRenderer.SeatOf"/>).</summary>
    public Func<int, BoatSeat?>? SeatOf { get; set; }

    /// <summary>So weit dreht ein Fahrgast den Körper höchstens aus der Fahrtrichtung, wenn er sich umsieht (Rad).</summary>
    private const float SeatTurn = 0.6f;

    /// <summary>Namensschild über dem Kopf eines Sitzenden.</summary>
    private static readonly Vector3 SeatLabel = new(0, 2.16f - BoatMotion.SeatDrop, 0);

    /// <summary>Sitzt die Figur in einem Boot? Dann steht sie jetzt auf ihrem Platz; sonst geht es weiter wie immer.</summary>
    private bool PlaceInBoat(int id, Figure f, double delta)
    {
        if (f.Lying || SeatOf?.Invoke(id) is not { } seat)
        {
            if (f.Aboard) (f.Aboard, f.Main.Rest, f.Off.Rest) = (false, f.Lying, f.Lying);
            return false;
        }
        bool driver = seat.Seat == 0 && !Angles(id, f, seat.Boat.Speed); // RemotePlayers.Angling.cs
        f.Aboard = true;
        if (f.Main.Rest != driver) f.Main.Rest = f.Off.Rest = driver; // wer steuert, hat die Hände am Riemen, am Paddel oder am Ruder
        f.Current = seat.Feet;
        f.Node.Position = seat.At.Origin;
        float turn = driver ? 0 : Math.Clamp(Mathf.AngleDifference((float)seat.Boat.Yaw, f.Yaw), -SeatTurn, SeatTurn);
        bool crow = seat.Boat.Def.IsCrow(seat.Seat);
        f.Body.Basis = crow ? seat.At.Basis : seat.At.Basis * new Basis(Vector3.Up, turn); // im Ausguck dreht sich nur der Rumpf, die Beine stehen um den Mast
        f.Label.Position = SeatLabel;
        f.Stride = Selfcraft.Core.Audio.Sounds.Stride * 0.6;
        if (crow) f.SitInCrow(turn);
        else f.Sit(seat.Boat.Def.Drive, driver, (float)seat.Boat.Stroke, (float)seat.Boat.Rudder);
        if (!driver)
        {
            f.Main.Lift(delta);
            f.Off.Lift(delta);
        }
        return true;
    }
}
