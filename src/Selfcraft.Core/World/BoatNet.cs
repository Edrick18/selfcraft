using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using static System.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Schleppnetz des Fischkutters: was hineingeht, wie es bremst und wie lange die Winde dreht. Reine Rechnung für Spiel und Server; gefischt wird in
/// <c>GameServer.Boats.Net.cs</c>. Maße im Rahmen des Boots, in Blöcken. Alle Zahlen vorläufig.
/// </summary>
public static class BoatNet
{
    /// <summary>
    /// Widerstand des leeren und des vollen Netzes als Vielfaches des Rumpfs, und was dazukommt, wenn es über Grund schleift. Unter vollem Schub
    /// fährt der Kutter damit etwa 5,5 und 3,5 statt 7 Blöcke je Sekunde.
    /// </summary>
    public const double EmptyDrag = 0.48, FullDrag = 1.96, GroundDrag = 1.5;

    /// <summary>So viele Wasserblöcke braucht das Netz unter sich; in flacherem Wasser schleift es und fängt nichts.</summary>
    public const int LeastDepth = 3;

    /// <summary>So viel Fisch macht es voll (<see cref="Weight"/>).</summary>
    public const double Capacity = 40;

    /// <summary>Strecke von Schwarm zu Schwarm in einem Gewässer mit vollem Bestand (Blöcke, im Mittel).</summary>
    public const double ShoalEvery = 17;

    /// <summary>So lange dreht die Winde beim Auslegen, und beim Einholen mit leerem und mit vollem Netz (Sekunden).</summary>
    public const double SetSeconds = 2, HaulEmpty = 2, HaulFull = 6;

    /// <summary>Wo die Öffnung und das Ende des Netzes hinter der Mitte des Boots sind, halbe Breite der Öffnung und wie tief sie reicht.</summary>
    public const double Mouth = 5.1, End = 9, MouthHalf = 1.0, MouthDeep = 1.5;

    /// <summary>So weit vor und hinter der Öffnung gerät ein Fisch noch hinein; mehr, als das Boot in einem Takt fährt.</summary>
    private const double MouthBefore = 0.3, MouthBehind = 1.0;

    /// <summary>
    /// Zusätzlicher Widerstand des Boots (Vielfaches des Rumpfs, 0: keiner) mit diesem Fang im Netz (0 bis 1). Fahrer und Server rechnen damit.
    /// </summary>
    public static double Drag(BoatFlags flags, double load)
    {
        if ((flags & BoatFlags.Net) == 0) return 0;
        double drag = EmptyDrag + (FullDrag - EmptyDrag) * Clamp(load, 0, 1);
        return (flags & BoatFlags.NetGround) != 0 ? drag + GroundDrag : drag;
    }

    /// <summary>Reisetempo mit dem Netz im Wasser: So schnell ist das Boot, wenn sich voller Schub und Widerstand (BoatBody.Step) die Waage halten.</summary>
    public static double Pace(BoatDef def, double load) =>
        def.Speed * (Sqrt(0.35 * 0.35 + 4 * 0.65 / (1 + Drag(BoatFlags.Net, load))) - 0.35) / (2 * 0.65);

    /// <summary>Wie lange die Winde für dieses Umschalten dreht (Sekunden); je voller das Netz, desto länger beim Einholen.</summary>
    public static double WinchSeconds(bool setting, double load) => setting ? SetSeconds : HaulEmpty + (HaulFull - HaulEmpty) * Clamp(load, 0, 1);

    // ---------------- Fang ----------------

    /// <summary>So oft hängen nach einem Schwarm auch ein, zwei Krebse im Netz, wo welche leben.</summary>
    public const double CrabChance = 0.2;

    /// <summary>Was ein Fisch im Netz ausmacht: 1 ist ein mittlerer Hering, ein Kabeljau zählt zweieinhalb.</summary>
    public static double Weight(FishDef def, double size) => (1 + def.Fillets) / 2.0 * size;

    /// <summary>Wie voll das Netz mit diesem Fang ist (0 bis 1). Was am Galgen verdorben ist, zählt je Stück wie ein Hering.</summary>
    public static double Load(IEnumerable<ItemStack> caught)
    {
        double sum = 0;
        foreach (var c in caught)
            sum += (Fishes.OfItem(c.Id) is { } def ? Weight(def, FishItems.SizeOf(c.Extra)) : 1) * c.Count;
        return Min(1, sum / Capacity);
    }

    /// <summary>Strecke bis zum nächsten Schwarm bei vollem Bestand; <paramref name="roll"/>: Zufall von 0 bis 1.</summary>
    public static double NextShoal(double roll) => ShoalEvery * (0.6 + 0.8 * roll);

    /// <summary>So viele Fische bleiben hängen, wenn das Netz durch einen Schwarm dieser Art zieht: ein Teil, wenigstens einer.</summary>
    public static int Netted(FishDef def, double roll) => Max(1, (int)Round(def.Shoal * (0.4 + 0.4 * roll)));

    /// <summary>Ist diese Stelle (im Rahmen des Boots, <paramref name="draft"/>: Wasserlinie) in der Öffnung des Netzes?</summary>
    public static bool InMouth(Vec3d local, double draft) =>
        Abs(local.X) <= MouthHalf && local.Z >= Mouth - MouthBefore && local.Z <= Mouth + MouthBehind && local.Y <= draft && local.Y >= draft - MouthDeep;
}
