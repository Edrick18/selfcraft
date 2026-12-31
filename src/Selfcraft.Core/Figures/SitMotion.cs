using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Haltung auf einem Möbel, im selben Rahmen wie im Boot (<see cref="SeatPose"/>): die Füße im Ursprung, vorn ist −Z. Spiel und Figur fragen beide
/// hier, darum sind Augen und Kopf immer gleich hoch.
/// </summary>
public static class SitMotion
{
    /// <summary>Hüftgelenk der stehenden Figur, und so weit liegt es über der Sitzfläche.</summary>
    private const float StandingHip = 0.76f, AboveSeat = 0.095f;

    public static float HipHeight(SeatDef seat) => seat.Height / 16 + AboveSeat;

    /// <summary>So viel tiefer als im Stehen sind Kopf und Augen.</summary>
    public static float EyeDrop(SeatDef seat) => StandingHip - HipHeight(seat);

    /// <summary>Auf dem Boden sitzt die Hüfte so hoch wie über einem Sitz ohne Höhe.</summary>
    public const float FloorHip = AboveSeat;

    /// <summary>So viel tiefer als im Stehen sind die Augen, wenn man auf dem Boden sitzt.</summary>
    public const float FloorEyeDrop = StandingHip - FloorHip;

    /// <summary>Auf dem Boden: die Beine nach vorn, die Knie etwas angezogen, die Hände auf den Schenkeln.</summary>
    public static SeatPose Floor() =>
        new(FloorHip, -0.08f, 0, new(0.17f, FloorHip + 0.14f, -0.3f), new(-0.17f, FloorHip + 0.14f, -0.3f), new(0.14f, 0.02f, -0.62f), new(-0.14f, 0.02f, -0.6f), false);

    /// <summary>
    /// In der Lore auf dem Brett (<see cref="Meshing.Models.CartBench"/>): die Füße stehen vorn auf dem Boden der Wanne, tiefer als bei einem Stuhl. So
    /// ragen die Knie nicht über den Rand. Die Füße stehen eng beisammen, denn unten ist die Wanne schmal.
    /// </summary>
    public static SeatPose Tub(SeatDef seat) => Pose(seat) with { FootRight = new(0.1f, TubFoot, -0.375f), FootLeft = new(-0.1f, TubFoot, -0.36f), Splay = -0.1f };

    /// <summary>So hoch liegen die Füße gegen den Platz des Mitfahrers (<see cref="WagonDef.Seat"/>); etwas Luft, denn sie stehen schräg.</summary>
    public static readonly float TubFoot = Meshing.Models.CartFloor / 16 - (float)Wagons.Cart.Seat.Y + 0.07f;

    /// <summary>Beine angewinkelt, die Hände auf den Schenkeln oder auf den Armlehnen; im Sessel lehnt man sich zurück.</summary>
    public static SeatPose Pose(SeatDef seat)
    {
        float hip = HipHeight(seat);
        if (seat.Stretched) // zurückgelehnt, die Beine lang, die Hände auf dem Rand
            return new(hip, -0.35f, 0, new(0.38f, seat.Arms / 16 + 0.06f, -0.45f), new(-0.38f, seat.Arms / 16 + 0.06f, -0.45f), new(0.1f, hip - 0.06f, -0.9f), new(-0.1f, hip - 0.06f, -0.9f), false, 0);
        Vector3 Hand(int side) => seat.Arms > 0 ? new(side * 0.37f, seat.Arms / 16 + 0.05f, -0.24f) : new(side * 0.16f, hip + 0.1f, -0.27f);
        return new(hip, seat.Arms > 0 ? -0.1f : -0.03f, 0, Hand(1), Hand(-1), new(0.12f, 0.02f, -0.4f), new(-0.12f, 0.02f, -0.37f), false);
    }
}
