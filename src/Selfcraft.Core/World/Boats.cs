using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Fit = Selfcraft.Core.Content.Animals.BoatFittings;

namespace Selfcraft.Core.World;

/// <summary>Bootsarten, je Epoche eine. Nie umnummerieren, sie stehen im Spielstand und gehen übers Netz.</summary>
public enum BoatKind : byte
{
    Raft = 0,      // Floß (Steinzeit)
    RowBoat = 1,   // Ruderboot (Kupfer)
    Barge = 2,     // Lastkahn (Bronze)
    SailBoat = 3,  // Segelboot (Kupfer: die Säge für die Bretter)
    Trawler = 4,   // Fischkutter (Mechanik)
    Steamer = 5,   // Dampfboot (Industrie)
    Electric = 6,  // Elektroboot (Strom)
    Foil = 7,      // Tragflügelboot (Moderne)
    Rubber = 8,    // Schlauchboot (Strom), Content/Late
    Hover = 9,     // Luftkissenboot (Moderne), Content/Late
}

/// <summary>Was ein Boot antreibt.</summary>
public enum BoatDrive : byte
{
    Paddle,  // ein Paddel in der Hand des Fahrers
    Oars,    // Riemen am Boot, von Hand
    Sail,    // Wind; bei Flaute und mit gerefftem Segel langsam von Hand
    Steam,   // Kessel mit Brennstoff
    Battery, // Akku
}

/// <summary>Schalter eines Boots, die man sieht.</summary>
[Flags]
public enum BoatFlags : byte
{
    None = 0,
    Sail = 1,  // Segel gesetzt
    Lit = 2,   // Kessel brennt oder Antrieb hat Strom
    Lamp = 4,  // Licht am Bug an
    Net = 8,   // Schleppnetz ist im Wasser
    Sounder = 16, // Echolot ist angebaut
    NetGround = 32, // Schleppnetz schleift über den Grund
    Anchor = 64,  // Steinanker ist angebaut (Content/Thrown)
    Ratlines = 128, // Webleinen am Mast (Content/Thrown)
}

/// <summary>Ein Bauschritt: So viele Stücke von <paramref name="Item"/> (auch eine Gruppe wie <see cref="Recipes.AnyBoard"/>) kommen an das Boot.
/// Bretter zählen am Rumpf zu viert (<paramref name="Bundle"/>): So lang ist ein Plankenstück, das man daran sieht.</summary>
public readonly record struct BoatStep(string Name, ushort Item, int Count, int Bundle = 1);

/// <summary>
/// Maße und Werte eines Boots. Alles in Blöcken, Blöcken je Sekunde und Bogenmaß; vorne ist −Z, der Ursprung liegt in der Mitte des Bodens.
/// <paramref name="Draft"/>: so tief liegt der Rumpf im Wasser. <paramref name="Speed"/>: Reisetempo in ruhigem, tiefem Wasser.
/// <paramref name="Coast"/>: so viele Sekunden dauert es, bis es ohne Antrieb auf ein Drittel ausgelaufen ist. Alle Zahlen vorläufig.
/// </summary>
public sealed record BoatDef(BoatKind Kind, string Name, Epoch Epoch, BoatDrive Drive, double HalfLength, double HalfWidth, double Height, double Draft,
    double Speed, double Turn, double Coast)
{
    /// <summary>Plätze: Stelle der Füße im Boot (rechts, hoch, nach hinten). Der erste gehört dem, der fährt.</summary>
    public required Vec3d[] Seats { get; init; }

    /// <summary>So viele Leute trägt es, wenn es fertig gebaut ist; mehr Bänke stellt man selbst dazu.</summary>
    public int SeatsAtFirst => Kind == BoatKind.SailBoat ? 1 + Fit.FirstSeats.Length : Seats.Length;

    /// <summary>Platz oben im Mast, nur mit Webleinen (<see cref="BoatFlags.Ratlines"/>); er zählt nach den anderen.</summary>
    public Vec3d? Crow { get; init; }

    /// <summary>Wo die Laterne am Mast leuchtet (<see cref="Meshing.Models.LanternOnMast"/>); null: kein Platz für eine (Vintage Story: nur das Segelboot).</summary>
    public Vec3d? Lantern { get; init; }

    /// <summary>Weitere Sitze, wenn auf dem Stellplatz eine Bank steht (<see cref="Content.Animals.BoatFittings"/>); sie zählen nach dem Ausguck.</summary>
    public Vec3d[] MoreSeats { get; init; } = [];

    public int Places => Seats.Length + (Crow is null ? 0 : 1) + MoreSeats.Length;

    /// <summary>Ist dieser Platz der Ausguck?</summary>
    public bool IsCrow(int seat) => Crow is not null && seat == Seats.Length;

    public Vec3d Place(int seat)
    {
        int more = seat - Seats.Length - (Crow is null ? 0 : 1);
        return more >= 0 && more < MoreSeats.Length ? MoreSeats[more] : IsCrow(seat) ? Crow!.Value : Seats[System.Math.Clamp(seat, 0, Seats.Length - 1)];
    }

    /// <summary>Felder im Laderaum; 0: keiner.</summary>
    public int Storage { get; init; }

    /// <summary>Was nach dem Kiel noch ans Boot muss, der Reihe nach. Leer: Es ist mit dem Gegenstand fertig (Floß).</summary>
    public BoatStep[] Steps { get; init; } = [];

    // Was nur dieses Boot kann
    /// <summary>Hat einen Scheinwerfer (<see cref="BoatFlags.Lamp"/>).</summary>
    public bool Lamp { get; init; }

    /// <summary>Hat Winde und Schleppnetz (<see cref="BoatNet"/>).</summary>
    public bool Trawls { get; init; }

    /// <summary>Bricht mit Dampf im Kessel durch Eis (<see cref="IceFloes"/>).</summary>
    public bool BreaksIce { get; init; }

    /// <summary>Fährt so leise, dass Fische nicht davor fliehen.</summary>
    public bool Quiet { get; init; }

    /// <summary>Der Gegenstand, mit dem es anfängt: das Floß selbst oder der Kiel.</summary>
    public ushort Item => FirstItem != 0 ? FirstItem : (ushort)(ItemIds.Raft + (int)Kind);

    /// <summary>Nur für Boote, deren Gegenstand nicht in der Reihe von <see cref="BoatItems"/> steht.</summary>
    public ushort FirstItem { get; init; }

    /// <summary>Schwebt auf einem Luftkissen, auch über Land (<see cref="Physics.BoatBody.Cushion"/>).</summary>
    public bool Hovers { get; init; }
}

/// <summary>
/// Boote: Jede Epoche bringt eines, das etwas Neues kann. Kennungen der Blöcke ab <see cref="BlockIds.BoatsFrom"/>, Gegenstände in
/// <see cref="BoatItems"/>, Bewegung in <see cref="Physics.BoatBody"/>.
/// </summary>
public static class Boats
{
    public static readonly ModernKind[] Kinds = [];

    public static readonly BoatDef[] All =
    [
        new(BoatKind.Raft, "Floß", Epoch.Stone, BoatDrive.Paddle, 1.35, 0.95, 0.35, 0.18, 2.9, 1.0, 1.0)
        {
            Seats = [new(0, 0.32, 0.55), new(0, 0.32, -0.55)],
        },
        new(BoatKind.RowBoat, "Ruderboot", Epoch.Copper, BoatDrive.Oars, 1.75, 0.65, 0.65, 0.28, 4.6, 1.35, 1.9)
        {
            Seats = [new(0, 0.3, 0.1), new(0, 0.3, 1.0)],
            Steps = [new("Spanten", ItemIds.Stick, 12), new("Planken", Recipes.AnyBoard, 48, Boards.PerBlock), new("Abdichten", ItemIds.Tallow, 2), new("Riemen", ItemIds.Paddle, 2)],
        },
        new(BoatKind.Barge, "Lastkahn", Epoch.Bronze, BoatDrive.Oars, 2.6, 1.0, 0.8, 0.35, 3.4, 0.8, 2.8)
        {
            Seats = [new(0, 0.35, 1.7), new(-0.45, 0.35, -1.7), new(0.45, 0.35, -1.7)],
            Storage = 36,
            Steps = [new("Spanten", Recipes.AnyLog, 6), new("Planken", Recipes.AnyBoard, 96, Boards.PerBlock), new("Abdichten", ItemIds.Tallow, 4), new("Riemen", ItemIds.Paddle, 2)],
        },
        new(BoatKind.SailBoat, "Segelboot", Epoch.Copper, BoatDrive.Sail, 2.75, 0.95, 0.9, 0.42, 8.5, 1.0, 3.2) // ohne Metall, nur die Bretter brauchen die Säge
        {
            Seats = [new(0, 0.65, 1.75), Fit.SeatFeet(1), Fit.SeatFeet(5), Fit.SeatFeet(3)], // wer steuert, sieht über die anderen hinweg; die übrigen auf Bänken
            MoreSeats = [Fit.SeatFeet(0), Fit.SeatFeet(2), Fit.SeatFeet(4), Fit.SeatFeet(6), Fit.SeatFeet(7)], // Content/Animals/BoatFittings.cs
            Crow = new Vec3d(0, 5.45, -0.575), // hinter dem Mast, die Füße auf der Saling, darüber geht der Blick frei
            Lantern = new Vec3d(0, 5.2, -1.24), // vorn am Topp: Weiter unten schwingen Baum und Fock, dahinter steht der Ausguck
            Storage = 12,
            // Vintage Story (Segelboot): 298 Bretter, 45 Stützbalken (hier als 15 Stämme in Spanten und Mast), 27 Seile und 21 Leinen
            Steps = [new("Spanten", Recipes.AnyLog, 9), new("Planken", Recipes.AnyBoard, 298, 10), new("Abdichten", ItemIds.Tallow, 4), new("Mast", Recipes.AnyLog, 6),
                new("Tauwerk", ItemIds.Rope, 27, 3), new("Segel", ItemIds.Linen, 21, 3)],
        },
        new(BoatKind.Trawler, "Fischkutter", Epoch.Mechanics, BoatDrive.Sail, 3.25, 1.2, 1.1, 0.5, 7.0, 0.8, 3.6)
        {
            Seats = [new(0, 0.85, 2.2), new(-0.76, 0.45, 0.1), new(0.76, 0.45, 0.1), new(0, 0.45, -2.1)], // das Achterdeck liegt höher als das Deckshaus
            Storage = 16, Trawls = true,
            Steps = [new("Spanten", Recipes.AnyLog, 8), new("Planken", Recipes.AnyBoard, 128, Boards.PerBlock), new("Abdichten", ItemIds.Tallow, 6), new("Mast", Recipes.AnyLog, 6),
                new("Segel", ItemIds.Sailcloth, 6), new("Winde", Recipes.AnyGear, 2), new("Netz", ItemIds.TrawlNet, 1)],
        },
        new(BoatKind.Steamer, "Dampfboot", Epoch.Industry, BoatDrive.Steam, 3.5, 1.2, 1.2, 0.55, 8.5, 0.75, 4.0)
        {
            Seats = [new(0, 0.45, 1.9), new(-0.6, 0.45, -1.4), new(0.6, 0.45, -1.4), new(-0.6, 0.45, -2.3), new(0.6, 0.45, -2.3)],
            Storage = 36, Lamp = true, BreaksIce = true,
            Steps = [new("Spanten", Metals.Ingot(Metal.Iron), 8), new("Rumpf", ItemIds.SteelPlate, 12), new("Deck", Recipes.AnyBoard, 64, Boards.PerBlock),
                new("Dampfmaschine", BlockIds.SteamEngine, 1), new("Schornstein", ItemIds.CastIronPipe, 4), new("Schaufelräder", Recipes.AnyBoard, 32, Boards.PerBlock)],
        },
        new(BoatKind.Electric, "Elektroboot", Epoch.Electric, BoatDrive.Battery, 2.5, 0.95, 0.9, 0.35, 9.5, 1.3, 2.6)
        {
            Seats = [new(-0.38, 0.35, 0.3), new(0.38, 0.35, 0.3), new(-0.38, 0.35, 1.3), new(0.38, 0.35, 1.3)],
            Storage = 9, Lamp = true, Quiet = true,
            Steps = [new("Rumpf", ItemIds.SteelPlate, 8), new("Deck", Recipes.AnyBoard, 40, Boards.PerBlock), new("Motor", BlockIds.ElectricMotor, 1), new("Kabel", ItemIds.CopperWire, 8),
                new("Akku", BlockIds.Battery, 1), new("Schraube", ItemIds.Propeller, 1)],
        },
        new(BoatKind.Foil, "Tragflügelboot", Epoch.Modern, BoatDrive.Battery, 2.9, 0.95, 1.0, 0.4, 15.5, 1.1, 2.4)
        {
            Seats = [new(-0.38, 0.38, 0.2), new(0.38, 0.38, 0.2), new(-0.38, 0.38, 1.3), new(0.38, 0.38, 1.3)],
            Storage = 9, Lamp = true,
            Steps = [new("Rumpf", ItemIds.SteelPlate, 10), new("Tragflügel", ItemIds.SteelPlate, 6), new("Motor", BlockIds.ElectricMotor, 2), new("Akku", BlockIds.Battery, 2),
                new("Schraube", ItemIds.Propeller, 2), new("Scheibe", ItemIds.Glass, 4), new("Steuerung", ItemIds.ControlBoard, 1)],
        },
        .. Content.LateBoats.Defs(),
    ];

    public static BoatDef Get(BoatKind kind) => All[(int)kind];

    /// <summary>Das Boot, das mit diesem Gegenstand anfängt, oder null.</summary>
    public static BoatDef? OfItem(ushort item) => All.FirstOrDefault(d => d.Item == item);

    /// <summary>Eine Stelle im Boot (rechts, hoch, nach hinten) in die Welt übertragen.</summary>
    public static Vec3d ToWorld(Vec3d boat, double yaw, Vec3d inBoat)
    {
        double sin = System.Math.Sin(yaw), cos = System.Math.Cos(yaw);
        return boat + new Vec3d(cos * inBoat.X + sin * inBoat.Z, inBoat.Y, -sin * inBoat.X + cos * inBoat.Z);
    }

    /// <summary>Umgekehrt: eine Stelle der Welt im Rahmen des Boots.</summary>
    public static Vec3d ToBoat(Vec3d boat, double yaw, Vec3d world)
    {
        double sin = System.Math.Sin(yaw), cos = System.Math.Cos(yaw);
        var d = world - boat;
        return new Vec3d(cos * d.X - sin * d.Z, d.Y, sin * d.X + cos * d.Z);
    }

    /// <summary>Wo die Füße des Spielers auf Platz <paramref name="seat"/> sind.</summary>
    public static Vec3d SeatAt(BoatDef def, int seat, Vec3d boat, double yaw) => ToWorld(boat, yaw, def.Place(seat));

    // ---------------- Haken der Gruppe (Modern) ----------------

    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";
}
