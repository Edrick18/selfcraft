using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Protection (15): Vorhängeschlösser, Nägel und Bänder aus Gold, Silber, Schwarzbronze und Meteoreisen und was beim Verstärken wie viel aushält
/// (Vintage Story). Die Kennungen: Schlösser ab 23000, Nägel ab 23010.
/// </summary>
public static class ProtectionItems
{
    private const ushort First = ItemIds.SecondRowFrom + (int)ContentId.Protection * ContentPacks.ItemsPerPack;

    public const ushort Padlock0 = First, Nails0 = First + 10;

    /// <summary>Am Amboss aus je einem Barren, wie in Vintage Story. Neue nur hinten anfügen.</summary>
    public static readonly Metal[] PadlockMetals = [Metal.Bronze, Metal.BlackBronze, Metal.Iron, Metal.MeteoricIron, Metal.Steel, Metal.BismuthBronze];

    /// <summary>Die Sätze, die es außer den vier aus <see cref="Nails"/> gibt. Neue nur hinten anfügen.</summary>
    public static readonly Metal[] NailMetals = [Metal.Gold, Metal.Silver, Metal.BlackBronze, Metal.MeteoricIron, Metal.BismuthBronze];

    public static IEnumerable<ushort> Padlocks => PadlockMetals.Select((_, i) => (ushort)(Padlock0 + i));

    public static IEnumerable<ushort> ExtraNails => NailMetals.Select((_, i) => (ushort)(Nails0 + i));

    public static ushort PadlockOf(Metal metal) => (ushort)(Padlock0 + System.Array.IndexOf(PadlockMetals, metal));

    public static ushort NailsOf(Metal metal) => (ushort)(Nails0 + System.Array.IndexOf(NailMetals, metal));

    public static bool IsPadlock(ushort id) => id >= Padlock0 && id - Padlock0 < PadlockMetals.Length;

    public static Metal? PadlockMetalOf(ushort id) => IsPadlock(id) ? PadlockMetals[id - Padlock0] : null;

    public static Metal? NailMetalOf(ushort id) => id >= Nails0 && id - Nails0 < NailMetals.Length ? NailMetals[id - Nails0] : null;

    // ---------------- Verstärken ----------------

    /// <summary>Steinbrocken (Vintage Story „stone-*“).</summary>
    public const int StoneStrength = 50;

    /// <summary>So viel hält ein Block, den Nägel und Bänder verstärken (Vintage Story, reinforcementStrength).</summary>
    public static int NailStrength(Metal metal) => metal switch
    {
        Metal.Gold => 25,
        Metal.Silver => 100,
        Metal.Copper => 150,
        Metal.Bronze or Metal.BismuthBronze => 300,
        Metal.BlackBronze => 400,
        Metal.Iron => 800,
        Metal.MeteoricIron => 1000,
        Metal.Steel => 1200,
        _ => 0,
    };

    /// <summary>Barren wirken wie die Nägel desselben Metalls und kosten viermal so viel; Gold und Silber wirken als Barren nicht (Vintage Story).</summary>
    public static int IngotStrength(Metal metal) => metal is Metal.Gold or Metal.Silver ? 0 : NailStrength(metal);

    /// <summary>Wie stark dieses Material verstärkt, 0: gar nicht.</summary>
    public static int StrengthOf(ushort id) =>
        id == ItemIds.StoneChunk ? StoneStrength
        : Nails.MetalOf(id) is { } nails ? NailStrength(nails)
        : Metals.IngotMetal(id) is { } ingot ? IngotStrength(ingot) : 0;

    /// <summary>
    /// Alles Feste, was man abbauen kann. Nicht: Pflanzen, Laub, Wasser, Schnee und was rieselt (Sand, Kies) (Vintage Story, BehaviorReinforcable).
    /// </summary>
    public static bool Reinforceable(ushort block)
    {
        if (block == BlockIds.Air || block == BlockIds.SnowLayer || block == BlockIds.Firn || BlockRegistry.IsLiquid(block) || Falling.IsLoose(block) || Blazes.Is(block)) return false;
        var def = BlockRegistry.Get(block);
        return def.Breakable && !def.Replaceable && def.Material is not (BlockMaterial.Plant or BlockMaterial.Leaves);
    }

    /// <summary>Darauf hält ein Vorhängeschloss: Türen, Klappen und Tore, alles mit einem Inhalt und der Amboss (Vintage Story „Lockable“).</summary>
    public static bool Lockable(ushort block) =>
        Doors.IsDoor(block) || Gates.Is(block) || BigGates.Is(block) || Anvils.Is(block) || ContainerRules.KindOf(block) != ContainerKind.None;

    // ---------------- Am Amboss ----------------

    public static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse)
    {
        foreach (var m in PadlockMetals)
            yield return new SmithRecipe { Id = PadlockOf(m), Metal = m, Output = new ItemStack(PadlockOf(m), 1), Heights = parse(PadlockShape) };
        foreach (var m in NailMetals)
            yield return new SmithRecipe { Id = NailsOf(m), Metal = m, Output = new ItemStack(NailsOf(m), Nails.PerIngot), Heights = parse(Nails.Shape) };
    }

    /// <summary>Oben der Bügel, unten das Gehäuse, in seiner Mitte dick um das Schloss: 28 Würfel.</summary>
    private static readonly string[] PadlockShape =
    [
        ".1111.",
        ".1..1.",
        ".1..1.",
        "111111",
        "112211",
        "111111",
    ];
}
