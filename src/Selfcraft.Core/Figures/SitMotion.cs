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

    /// <summary>Beine angewinkelt, die Hände auf den Schenkeln oder auf den Armlehnen; im Sessel lehnt man sich zurück.</summary>
    public static SeatPose Pose(SeatDef seat)
    {
        float hip = HipHeight(seat);
        Vector3 Hand(int side) => seat.Arms > 0 ? new(side * 0.37f, seat.Arms / 16 + 0.05f, -0.24f) : new(side * 0.16f, hip + 0.1f, -0.27f);
        return new(hip, seat.Arms > 0 ? -0.1f : -0.03f, 0, Hand(1), Hand(-1), new(0.12f, 0.02f, -0.4f), new(-0.12f, 0.02f, -0.37f), false);
    }
}
