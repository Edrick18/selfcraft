using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Forage;

/// <summary>Die Regeln des Pakets: Schimmel in der Höhle, Ertrag der morschen Stämme und Termitenhügel, Nachwachsen der Hügel.</summary>
public static class ForageRules
{
    /// <summary>Wärmer als so reift kein Blauschimmel (°C).</summary>
    public const double CaveWarmest = 8;

    /// <summary>So viel Tageslicht, und es wird kein Blauschimmel. Vintage Story (ItemCheese): nur das Sonnenlicht zählt, unter 2; Lampen stören nicht.</summary>
    public const int CaveDaylight = 2;

    /// <summary>
    /// Vintage Story (termitemound-harvested): nach 2592 Spielstunden ist der Hügel wieder ganz; unter 8 °C ruht der Bau, unter −1 °C beginnt er von vorn.
    /// </summary>
    public const double MoundRegrowHours = 2592, MoundRests = 8, MoundResets = -1;

    /// <summary>Wie weit der Schimmel ist, 0–1 (<see cref="ItemStack.Extra"/>: Minuten in der Höhle).</summary>
    public static double Mold(ItemStack s) => System.Math.Clamp(s.Extra / (double)Dairy.RipenMinutes, 0, 1);

    /// <summary>
    /// Verfallszeitpunkt dessen, was aus einem angebrochenen Essen wird (Spielminuten, 0 = frisch), wie Vintage Storys CarryOverFreshness: Ist das Alte noch
    /// gut, ist das Neue zu vier Fünfteln so alt wie dieses; verdirbt es schon, verdirbt auch das Neue weiter, um zwei Fünftel und zwei Stunden zurückgesetzt.
    /// So wird ein alter gewachster Laib beim Aufschneiden nicht wieder frisch.
    /// </summary>
    public static int CarriedStamp(ItemStack from, ushort to, double nowMinutes, float speed)
    {
        if (speed <= 0 || !Farming.IsStamped(from)) return 0;
        var (fresh, transition, _) = Farming.Perish(from.Id);
        var (newFresh, newTransition, _) = Farming.Perish(to);
        double age = System.Math.Clamp(1 - (from.Data - nowMinutes) * speed / ((fresh + transition) * 60), 0, 1);
        double spoiling = (age * (fresh + transition) - fresh) / transition; // 0 bis 1: wie weit am Verderben
        double gone = spoiling > 0 ? newFresh + System.Math.Max(0, newTransition * spoiling * 0.6 - 2) : 0.8 * age * (newFresh + newTransition);
        return (int)System.Math.Clamp(nowMinutes + (newFresh + newTransition - gone) * 60 / speed, 1, int.MaxValue);
    }

    /// <summary>Was ein Block des Pakets hergibt, mit Werkzeug oder ohne; null = wie jeder andere Block.</summary>
    public static List<ItemStack>? Drops(ushort block, Random rng)
    {
        if (ForageIds.IsRotten(block)) return Stacks(ForageIds.Grubs, BlockDrops.Amount(rng, 3, 1)); // Vintage Story (rotten-log): Larven 3
        if (!ForageIds.IsMound(block)) return null;
        if (ForageIds.IsHarvested(block)) return [];
        // Vintage Story (termitemound): mittel 3 ± 2, groß 8 ± 3
        return Stacks(ForageIds.Termites, ForageIds.IsLarge(block) ? BlockDrops.Amount(rng, 8, 3) : BlockDrops.Amount(rng, 3, 2));
    }

    private static List<ItemStack> Stacks(ushort id, int count) => count > 0 ? [new ItemStack(id, count)] : [];
}
