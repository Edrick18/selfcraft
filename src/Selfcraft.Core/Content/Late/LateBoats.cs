using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Das zweite Boot für Strom und Moderne: Das Schlauchboot trägt man im Gepäck, das Luftkissenboot fährt auch an Land. Werte vorläufig (Entwurf von Claude).
/// </summary>
public static class LateBoats
{
    public static BoatDef[] Defs() =>
    [
        new(BoatKind.Rubber, "Schlauchboot", Epoch.Electric, BoatDrive.Oars, 1.7, 0.8, 0.6, 0.15, 4.2, 1.6, 1.2)
        {
            FirstItem = LateIds.RubberBoat, Quiet = true,
            Seats = [new(0, 0.22, 0.15), new(0, 0.22, 1.0)],
        },
        new(BoatKind.Hover, "Luftkissenboot", Epoch.Modern, BoatDrive.Battery, 2.6, 1.15, 1.1, 0.12, 12, 1.3, 3.0)
        {
            FirstItem = LateIds.Hovercraft, Hovers = true, Lamp = true, Storage = 12,
            Seats = [new(-0.42, 0.5, 0.1), new(0.42, 0.5, 0.1), new(-0.42, 0.5, 1.05), new(0.42, 0.5, 1.05)],
            Steps = [new("Schürze", EpochIds.Rubber, 8), new("Rumpf", LateIds.TitanSheet, 6), new("Lager", LateIds.Bearing, 4), new("Motor", BlockIds.ElectricMotor, 2),
                new("Akku", BlockIds.Battery, 2), new("Scheibe", ItemIds.Glass, 2), new("Steuerung", ItemIds.ControlBoard, 1)],
        },
    ];
}
