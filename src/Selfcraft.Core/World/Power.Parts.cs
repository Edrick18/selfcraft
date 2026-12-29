using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Vintage-Treue 6, Teil 2: großes Zahnrad (Übersetzung 5,5), Bremse, Übertragung mit Kupplung und Widerstand je Teil wie in Vintage
/// Story. Widerstand rechnet sich in Kraft um mit 40 je Vintage-Story-Einheit, so dass die Handmühle (VS 0,1) wie bisher 4 braucht.
/// </summary>
public static partial class PowerNet
{
    // ---------------- Großes Zahnrad ----------------

    /// <summary>Vintage Story: Welle hinein, Rand hinaus dreht 5,5-mal so schnell (mit 1/5,5 Drehmoment), umgekehrt langsamer.</summary>
    public const float LargeGearRatio = 5.5f;

    /// <summary>Liegt waagerecht: Welle oben und unten, Rand an den vier Seiten.</summary>
    public static bool IsRim(ushort id, int dir) => id == BlockIds.LargeGear && AxisOf(dir) != 1;

    // ---------------- Bremse ----------------

    public static bool IsBrake(ushort id) => id is >= BlockIds.Brake and < BlockIds.Brake + 4;

    /// <summary>Achsrichtung der Bremse (0 = X, 2 = Z).</summary>
    public static int BrakeAxis(ushort id) => (id - BlockIds.Brake) % 2 == 0 ? 0 : 2;

    public static bool BrakeEngaged(ushort id) => IsBrake(id) && id - BlockIds.Brake >= 2;

    public static ushort Brake(int axis, bool engaged) => (ushort)(BlockIds.Brake + (axis == 2 ? 1 : 0) + (engaged ? 2 : 0));

    // ---------------- Übertragung und Kupplung ----------------

    public static bool IsTransmission(ushort id) => id is >= BlockIds.Transmission and < BlockIds.Transmission + 4;

    public static int TransmissionAxis(ushort id) => (id - BlockIds.Transmission) % 2 == 0 ? 0 : 2;

    public static bool TransmissionLinked(ushort id) => IsTransmission(id) && id - BlockIds.Transmission >= 2;

    public static ushort Transmission(int axis, bool linked) => (ushort)(BlockIds.Transmission + (axis == 2 ? 1 : 0) + (linked ? 2 : 0));

    public static bool IsClutch(ushort id) => id is BlockIds.Clutch or BlockIds.ClutchEngaged;

    /// <summary>Die Übertragung verbindet, solange eine eingerückte Kupplung neben ihr steht.</summary>
    public static ushort TransmissionFor(IBlockAccess w, BlockPos pos, ushort id)
    {
        bool linked = false;
        for (int d = 0; d < 6 && !linked; d++) linked = Neighbor(w, pos, d) == BlockIds.ClutchEngaged;
        return Transmission(TransmissionAxis(id), linked);
    }

    /// <summary>Bremse und Übertragung liegen in Blickrichtung, nur waagerecht.</summary>
    public static int FlatAxis(double yaw) => AxisOf(LookDir(yaw, 0));

    // ---------------- Widerstand ----------------

    /// <summary>Kraft je Vintage-Story-Widerstandseinheit.</summary>
    public const double ResistanceScale = 40;

    /// <summary>
    /// Widerstand der Teile im Strang, der immer anfällt (Vintage Story: Achse, Winkelgetriebe, Übertragung 0,0005, großes Zahnrad
    /// 0,004); Maschinen brauchen ihre Kraft nur, während sie arbeiten (<see cref="Mechanics.Demand"/>).
    /// </summary>
    public static double Resistance(ushort id)
    {
        if (IsAxle(id) || IsGear(id) || IsSpur(id) || IsTransmission(id) || IsBrake(id)) return 0.0005 * ResistanceScale;
        if (id == BlockIds.Distributor) return 0.001 * ResistanceScale;
        if (id == BlockIds.LargeGear) return 0.004 * ResistanceScale;
        return 0;
    }

    // ---------------- Übersetzung ----------------

    /// <summary>
    /// Wie schnell jeder Teil im Netz relativ dreht: 1 am Anfang, hinter dem Rand eines großen Zahnrads 5,5-mal so schnell, hinter
    /// seiner Welle entsprechend langsamer. Beim großen Zahnrad selbst gilt die Welle. Schließt sich ein Kreis mit anderer Übersetzung,
    /// gilt die zuerst gefundene (Vintage Story: der Strang klemmt).
    /// </summary>
    public static Dictionary<BlockPos, float> Factors(IBlockAccess w, IReadOnlyList<BlockPos> net)
    {
        var inNet = new HashSet<BlockPos>(net);
        var result = new Dictionary<BlockPos, float>();
        foreach (var start in net)
        {
            if (result.ContainsKey(start)) continue;
            result[start] = 1;
            var queue = new Queue<BlockPos>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                ushort id = w.GetBlock(p.X, p.Y, p.Z);
                float f = result[p];
                for (int d = 0; d < 6; d++)
                {
                    var n = Step(p, d);
                    if (!inNet.Contains(n) || result.ContainsKey(n) || !Joined(id, d, w.GetBlock(n.X, n.Y, n.Z))) continue;
                    float g = f;
                    if (IsRim(id, d)) g = f * LargeGearRatio;                                     // aus dem Rand hinaus
                    if (IsRim(w.GetBlock(n.X, n.Y, n.Z), Opposite(d))) g /= LargeGearRatio;       // in den Rand hinein
                    result[n] = g;
                    queue.Enqueue(n);
                }
            }
        }
        return result;
    }
}
