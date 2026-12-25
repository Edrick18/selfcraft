using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Geologenhammer: 2760–2763 aus Kupfer, Bronze, Eisen und Stahl, Rest bis 2769 frei
    public const ushort CopperGeoHammer = ProspectItemsFrom, BronzeGeoHammer = ProspectItemsFrom + 1, IronGeoHammer = ProspectItemsFrom + 2, SteelGeoHammer = ProspectItemsFrom + 3;
}

// Geologenhammer (Kupferzeit): 2760–2769, Rezepte 1740–1749
public static partial class ProspectItems
{
    /// <summary>
    /// Aus diesen Metallen gibt es den Geologenhammer, in der Reihenfolge der Kennungen (neue nur hinten anfügen). Erst beim ersten Zugriff
    /// angelegt: <see cref="Ids"/> steht in einer anderen Datei und könnte vorher drankommen.
    /// </summary>
    public static Metal[] HammerMetals => _hammerMetals ??= [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];
    private static Metal[]? _hammerMetals;

    public static ushort HammerOf(Metal metal) => (ushort)(ItemIds.CopperGeoHammer + System.Array.IndexOf(HammerMetals, metal));

    /// <summary>Aus welchem Metall dieser Geologenhammer ist, oder null, wenn es keiner ist.</summary>
    public static Metal? HammerMetal(ushort id) =>
        id >= ItemIds.CopperGeoHammer && id - ItemIds.CopperGeoHammer < HammerMetals.Length ? HammerMetals[id - ItemIds.CopperGeoHammer] : null;

    /// <summary>
    /// Werte: Er hält halb so viele Schläge wie die Spitzhacke aus demselben Metall. Eine Waffe ist er kaum, und Gestein löst er nicht: Dafür ist die
    /// Spitzhacke da.
    /// </summary>
    private static ToolInfo HammerTool(Metal metal)
    {
        var m = ToolMaterials.Get(metal);
        return new ToolInfo(ToolKind.GeoHammer, 1, ToolMaterials.DurabilityOf(m, MaterialPart.Pickaxe) / 2, m.Damage * 0.4f, Tier: m.Tier);
    }

    private static ushort[] HammerIds => [.. HammerMetals.Select(HammerOf)];

    private static IEnumerable<ItemDef> HammerDefs() => HammerMetals.Select(m => new ItemDef(HammerOf(m), $"{ToolMaterials.Get(m).Key}_geo_hammer",
        $"Geologenhammer aus {ToolMaterials.Get(m).Name}", Modern.IconTile(HammerOf(m)), Tool: HammerTool(m)));

    /// <summary>
    /// Der erste geht ohne Amboss, denn der braucht selbst viel Kupfer, und das will erst gefunden sein: ein Barren, mit dem Schlägel in Form
    /// getrieben und an den Stock gebunden. Am Amboss schmiedet man ihn aus allen vier Metallen (<see cref="HammerForgings"/>).
    /// </summary>
    private static IEnumerable<Recipe> HammerRecipes() =>
    [
        new(1740, new ItemStack(ItemIds.CopperGeoHammer, 1), [Metals.Ingot(Metal.Copper), ItemIds.Cordage, ItemIds.Stick], ToolKind.Hammer) { Shape = "T#/_#/_#" },
    ];

    /// <summary>
    /// Vorlagen am Amboss, je aus einem Barren: links die Schlagfläche, rechts die flache Schneide. Ihre Nummern sind die Kennungen der Gegenstände:
    /// Angefangene Stücke merken sie sich, und so kommen sie keiner anderen Vorlage in die Quere.
    /// </summary>
    public static IEnumerable<SmithRecipe> HammerForgings(Func<string[], byte[]> parse) => HammerMetals.Select(m => new SmithRecipe
    {
        Id = HammerOf(m), Metal = m, Output = new ItemStack(HammerOf(m), 1), Heights = parse(HammerShape),
    });

    private static readonly string[] HammerShape =
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "..2222......11..",
        "..222222111111..",
        "..2222......11..",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string? HammerHelp(ushort id)
    {
        if (HammerMetal(id) is not { } metal) return null;
        return $"Rechtsklick auf Fels oder Erz schlägt eine Probe ab, der Block bleibt stehen. {Prospecting.HammerSamples} Proben, je mindestens {Prospecting.SampleGap} Blöcke auseinander und "
            + $"höchstens {Prospecting.SampleSpread} von der ersten entfernt, sagen, welches Erz in der Gegend liegt und wie viel. "
            + $"Mit Umschalt klopfst du den Fels nur ab: Liegt höchstens {Prospecting.TapRange(metal)} Blöcke dahinter Erz, klingt er heller.";
    }
}
