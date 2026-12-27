using System.Collections.Concurrent;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Items;

/// <summary>
/// Schleifen (Paket Tools), wie in Vintage Story (BEGrindingWheel, CollectibleBehaviorBuffable): Jeder Schliff gibt 1 % dazu, höchstens 10 %. Beim ersten
/// Schliff steht fest, wie lange die Schärfe hält, ein Viertel der Haltbarkeit in Abnutzungen; weiteres Schleifen füllt das nicht auf. Dort wächst die Chance
/// auf einen kritischen Treffer, die es hier nicht gibt, darum der Schaden; schneller arbeitet nichts. Der Stand steht in den oberen acht Bit von
/// <see cref="ItemStack.Extra"/>, die kein anderes Werkzeug braucht: vier für die Stufe, vier für den Rest in Fünfzehnteln der Haltedauer.
/// </summary>
public static class Sharpening
{
    private const int Shift = 24, Mask = 0xFF;

    /// <summary>Höchste Stufe (so viele Prozent mehr) und in so vielen Teilen wird die Haltedauer gezählt.</summary>
    public const int MaxLevel = 10, Parts = 15;

    private static readonly ConcurrentDictionary<(ToolInfo, int), ToolInfo> Sharp = new();

    /// <summary>Lässt sich das schleifen: Werkzeug und Waffen aus Metall, die hauen oder stechen.</summary>
    public static bool Can(ushort id) => ItemRegistry.Tool(id) is { } tool && Hardening.HoldsHeat(id)
        && DamageTypes.Of(tool) is DamageType.Slash or DamageType.Pierce;

    /// <summary>Stufe 1 bis <see cref="MaxLevel"/>, 0: stumpf.</summary>
    public static int Level(ItemStack s) => s.IsEmpty || (s.Extra >> Shift & Mask) == 0 || !Can(s.Id) ? 0 : s.Extra >> Shift & 0xF; // erst die Bits, dann nachsehen

    /// <summary>So viele Fünfzehntel der Haltedauer sind noch übrig.</summary>
    public static int Left(ItemStack s) => Level(s) == 0 ? 0 : s.Extra >> (Shift + 4) & 0xF;

    private static ItemStack With(ItemStack s, int level, int left) =>
        s with { Extra = s.Extra & ~(Mask << Shift) | (left > 0 ? left << 4 | level : 0) << Shift };

    /// <summary>Ein Schliff mehr.</summary>
    public static ItemStack Step(ItemStack s) =>
        !Can(s.Id) || Level(s) >= MaxLevel ? s : With(s, Level(s) + 1, Level(s) == 0 ? Parts : Left(s));

    /// <summary>So viele Abnutzungen sind ein Teil: ein Viertel der Haltbarkeit durch <see cref="Parts"/>.</summary>
    public static int PartPoints(ItemStack s) => System.Math.Max(1, (int)System.Math.Round(ItemRegistry.Durability(s) / 4.0 / Parts));

    /// <summary>Nach der Abnutzung von <paramref name="before"/> auf <see cref="ItemStack.Data"/> ist entsprechend weniger übrig.</summary>
    public static ItemStack Dulled(ItemStack s, int before)
    {
        if (Level(s) == 0) return s;
        int part = PartPoints(s), spent = s.Data / part - before / part;
        return spent <= 0 ? s : With(s, Level(s), Left(s) - spent);
    }

    /// <summary>Die Werte des geschliffenen Stücks.</summary>
    internal static ToolInfo Adjust(ToolInfo tool, ItemStack s) => Level(s) is > 0 and var level
        ? Sharp.GetOrAdd((tool, level), k => k.Item1 with { Damage = k.Item1.Damage * (1 + k.Item2 / 100f) }) : tool;

    public static float Factor(ItemStack s) => 1 + Level(s) / 100f;
}
