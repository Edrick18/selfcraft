using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Schere und Schraubenschlüssel aus je einem Barren am Amboss (Vintage Story: ebenso; die Formen sind eigene Entwürfe).</summary>
public static class ToolsForgings
{
    public static IEnumerable<SmithRecipe> All(Func<string[], byte[]> parse)
    {
        foreach (var m in ToolItems.ToolMetals)
        {
            yield return new SmithRecipe { Id = ToolItems.ShearsOf(m), Metal = m, Output = new ItemStack(ToolItems.ShearsOf(m), 1), Heights = parse(ShearShape) };
            yield return new SmithRecipe { Id = ToolItems.WrenchOf(m), Metal = m, Output = new ItemStack(ToolItems.WrenchOf(m), 1), Heights = parse(WrenchShape) };
        }
    }

    /// <summary>Zwei gekreuzte Blätter, in der Mitte dick für den Niet, unten zwei Griffösen: 38 Würfel.</summary>
    private static readonly string[] ShearShape =
    [
        "1......1",
        "11....11",
        ".11..11.",
        "..1111..",
        "...22...",
        "..1111..",
        "111..111",
        "1.1..1.1",
        "111..111",
    ];

    /// <summary>Ein Maul auf einem kurzen Stiel: 14 Würfel.</summary>
    private static readonly string[] WrenchShape =
    [
        "1..1",
        "1111",
        ".11.",
        ".11.",
        ".11.",
        ".11.",
    ];
}
