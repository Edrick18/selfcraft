using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Nägel und Bänder aus Kupfer, Bronze, Eisen und Stahl (1920–1923).</summary>
    public const ushort Nails0 = 1920;
}

/// <summary>
/// Nägel und Bänder: Sie halten Truhen, Betten, Schränke und Fenster zusammen (Vintage Story „metal nails and strips“). Vier Satz kommen am Amboss aus
/// einem Barren. Wo Kupfer genügt, geht jedes Metall (<see cref="Recipes.AnyNails"/>).
/// </summary>
public static class Nails
{
    /// <summary>So viele Satz gibt ein Barren (Vintage Story ebenso).</summary>
    public const int PerIngot = 4;

    /// <summary>In der Reihenfolge der Kennungen (neue nur hinten anfügen).</summary>
    public static readonly Metal[] NailMetals = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];

    public static ushort Of(Metal metal) => (ushort)(ItemIds.Nails0 + System.Array.IndexOf(NailMetals, metal));

    public static IEnumerable<ushort> All => NailMetals.Select(Of);

    /// <summary>Aus welchem Metall dieser Satz ist, oder null, wenn es keiner ist.</summary>
    public static Metal? MetalOf(ushort id) => id >= ItemIds.Nails0 && id - ItemIds.Nails0 < NailMetals.Length ? NailMetals[id - ItemIds.Nails0] : null;

    public static bool Is(ushort id) => MetalOf(id) is not null;

    internal static IEnumerable<ItemDef> Defs() => NailMetals.Select(m =>
        new ItemDef(Of(m), $"{ToolMaterials.Get(m).Key}_nails", $"Nägel und Bänder aus {ToolMaterials.Get(m).Name}", ToolMaterials.SurfaceTile(m)));

    /// <summary>Vorlagen am Amboss. Ihre Nummern sind die Kennungen der Gegenstände (wie bei den Sägeblättern).</summary>
    public static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse) => NailMetals.Select(m => new SmithRecipe
    {
        Id = Of(m), Metal = m, Output = new ItemStack(Of(m), PerIngot), Heights = parse(Shape),
    });

    /// <summary>Oben und unten ein Band, dazwischen vier Nägel: 36 Würfel.</summary>
    private static readonly string[] Shape =
    [
        "................",
        "................",
        "................",
        "................",
        "..111111111111..",
        "................",
        "...1..1..1..1...",
        "...1..1..1..1...",
        "...1..1..1..1...",
        "................",
        "..111111111111..",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Kurztext im Nachschlagewerk, null für alles andere.</summary>
    public static string? Use(ushort id) => Is(id) ? "Hält zusammen, was aus Brettern gebaut wird: Truhe, Bett, Schrank, Fenster" : null;
}
