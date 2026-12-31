using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

// Metallbruch: mit dem Meißel aus Barren, Blech und Teilen, wieder einzuschmelzen (Vintage Story: metalbit.json)
public static partial class MetalItems
{
    public const ushort Bits0 = First + 170;

    private const int ScrapRecipe = FirstRecipe + 200, AnvilScrapRecipe = FirstRecipe + 400;

    /// <summary>Alle Metalle mit einem Barren, in der Reihenfolge der Kennungen (neue nur hinten anfügen).</summary>
    public static readonly Metal[] BitMetals =
    [
        Metal.Copper, Metal.Tin, Metal.Bronze, Metal.BismuthBronze, Metal.BlackBronze, Metal.Iron, Metal.MeteoricIron, Metal.Steel, Metal.Silver, Metal.Gold, Metal.Lead, Metal.Zinc,
        Metal.Bismuth, Metal.Nickel, Metal.Brass, Metal.Electrum, Metal.Cupronickel, Metal.Molybdochalkos, Metal.SilverSolder, Metal.LeadSolder, Metal.Stainless,
    ];

    /// <summary>So viele Stück Metallbruch gibt ein Barren, jedes so viel wert wie ein Erzbrocken (Vintage Story ebenso).</summary>
    public const int BitsPerIngot = Casting.UnitsPerIngot / Casting.UnitsPerNugget;

    /// <summary>
    /// Ein Blech ist beim Einschmelzen einen Barren wert, nicht zwei wie in Vintage Story: Das Walzwerk macht es aus einem, und Einschmelzen darf nie Metall vermehren.
    /// </summary>
    public const int UnitsPerPlate = Casting.UnitsPerIngot;

    /// <summary>
    /// Das Walzwerk macht drei Stangen aus einem Barren. Am sparsamsten ist aber das Fertigungszentrum: Zwei Stangen kosten es 60 Einheiten, und zwei Späne bleiben noch übrig.
    /// </summary>
    public const int UnitsPerRod = Casting.UnitsPerIngot / 4;

    /// <summary>So viele Barren holt der Meißel aus einem Amboss (Vintage Story), gegossen aus neun, geschmiedet aus mindestens so vielen.</summary>
    public const int IngotsPerAnvil = 8;

    /// <summary>Metallbruch aus diesem Metall, 0 für Glas und Gusseisen.</summary>
    public static ushort Bits(Metal m) => Array.IndexOf(BitMetals, m) is var i and >= 0 ? (ushort)(Bits0 + i) : (ushort)0;

    public static bool IsBits(ushort id) => id >= Bits0 && id < Bits0 + BitMetals.Length;

    public static Metal? BitsMetal(ushort id) => IsBits(id) ? BitMetals[id - Bits0] : null;

    /// <summary>
    /// Schmilzt das Metall im Tiegel? Eisen und Stahl nicht, kein Tiegelfeuer ist heiß genug: Eisen- und Meteoreisenbruch kommt wie in Vintage Story in den Rennofen,
    /// Stahlbruch wird im Raster zu Blasenstahl gebündelt, und der Elektroofen nimmt alle.
    /// </summary>
    public static bool MeltsInCrucible(Metal m) => m is not (Metal.Iron or Metal.MeteoricIron or Metal.Steel or Metal.Stainless);

    /// <summary>
    /// Der Bruch für den Rennofen, je Brennstück <see cref="BitsPerIngot"/>: Eisen kommt als Luppe heraus (in Vintage Story gleich als Barren), Meteoreisen wie seine
    /// Brocken als Barren.
    /// </summary>
    public static readonly ushort[] BloomeryScrap = [Bits(Metal.Iron), Bits(Metal.MeteoricIron)];

    /// <summary>Metall und Einheiten eines Teils, das sich wieder einschmelzen oder zerkleinern lässt; 0 Einheiten, wenn nicht. Barren zählen hier nicht mit.</summary>
    public static int ScrapUnits(ushort id, out Metal metal)
    {
        metal = Metal.Copper;
        int Of(Metal m, int units, out Metal result)
        {
            result = m;
            return units;
        }
        if (BitsMetal(id) is { } bits) return Of(bits, Casting.UnitsPerNugget, out metal);
        if (Forging.PieceMetal(id) is { } piece) return Of(piece, Casting.UnitsPerIngot, out metal); // angefangen aus mindestens einem Barren (Vintage Story: workitem)
        if (ToolMaterials.Of(id) is (var sheet, MaterialPart.Plate)) return Of(sheet, UnitsPerPlate, out metal);
        if (Nails.MetalOf(id) is { } nails) return Of(nails, Casting.UnitsPerIngot / Nails.PerIngot, out metal);
        if (ArmorParts.IsChainRings(id))
            return Of(ArmorParts.AllMetals.First(m => ArmorParts.ChainRings(m) == id), Forging.IngotsPerChainRings * Casting.UnitsPerIngot, out metal);
        if (ArmorParts.IsPlatelets(id))
            return Of(ArmorParts.PlateletMetals.First(m => ArmorParts.Platelets(m) == id), Casting.UnitsPerIngot / Forging.PlateletsPerIngot, out metal);
        return id switch
        {
            ItemIds.StainlessSheet => Of(Metal.Stainless, UnitsPerPlate, out metal),
            ItemIds.BrassSheet => Of(Metal.Brass, UnitsPerPlate, out metal),
            ItemIds.SteelRod => Of(Metal.Steel, UnitsPerRod, out metal),
            _ => 0,
        };
    }

    /// <summary>Was ein solches Teil im Tiegel hergibt.</summary>
    internal static int MeltUnits(ushort id, out Metal metal) => ScrapUnits(id, out metal) is var units && MeltsInCrucible(metal) ? units : 0;

    /// <summary>Alles, was der Meißel zu Bruch schlägt, mit der Stückzahl.</summary>
    public static IEnumerable<(ushort Item, Metal Metal, int Bits)> Scrappable()
    {
        foreach (var m in BitMetals) yield return (Metals.Ingot(m), m, BitsPerIngot);
        IEnumerable<ushort> parts =
        [
            .. ToolMaterials.All.Select(m => Forging.Plate(m.Metal)), ItemIds.StainlessSheet, ItemIds.BrassSheet, .. ArmorParts.AllMetals.Select(ArmorParts.ChainRings),
            .. ArmorParts.PlateletMetals.Select(ArmorParts.Platelets), .. Nails.All, .. ProtectionItems.ExtraNails, ItemIds.SteelRod, .. ToolMaterials.All.Select(m => Forging.PieceItem(m.Metal)),
        ];
        foreach (ushort id in parts)
            if (ScrapUnits(id, out var metal) is var units and > 0) yield return (id, metal, units / Casting.UnitsPerNugget);
    }

    /// <summary>Die Ambosse und ihr Metall.</summary>
    public static readonly (ushort Anvil, Metal Metal)[] AnvilsOf =
    [
        (BlockIds.CopperAnvil, Metal.Copper), (BlockIds.BronzeAnvil, Metal.Bronze), (OreIds.BismuthAnvil, Metal.BismuthBronze), (OreIds.BlackAnvil, Metal.BlackBronze),
        (BlockIds.Anvil, Metal.Iron), (OreIds.MeteorAnvil, Metal.MeteoricIron), (OreIds.SteelAnvil, Metal.Steel),
    ];

    private static IEnumerable<ItemDef> ScrapDefs() => BitMetals.Select(m =>
        new ItemDef(Bits(m), $"{Metals.Key(m)}_bits", $"{Metals.Name(m)}bruch", ToolMaterials.Find(m) is null ? IngotTile(m) : ToolMaterials.SurfaceTile(m)));

    /// <summary>Die Kachel der Metalle ohne Werkzeug. Ihre Form malt <c>Models.BuildBits</c> mit den Flächen des Barrens.</summary>
    internal static int IngotTile(Metal m) => m == Metal.Tin ? TorchHolders.TileTin
        : Array.FindIndex(OreMetals.Plain, p => p.Metal == m) is var plain and >= 0 ? ContentPacks.Of(ContentId.Ores).FirstTile + OreTiles.Ingot0 + plain
        : Modern.IconTile(Metals.Ingot(m));

    /// <summary>Gehört das Rezept zum Zerkleinern? Das denkende Lager plant damit nicht, sonst zerlegte es für einen Barren einen Amboss.</summary>
    public static bool IsScrapRecipe(int recipe) => recipe is >= ScrapRecipe and < FirstRecipe + 1000;

    private static IEnumerable<Recipe> ScrapRecipes()
    {
        int no = ScrapRecipe;
        // genau dieses Metall: Wismutbronze zählt sonst im Raster als Bronze
        foreach (var (item, metal, bits) in Scrappable())
            yield return new Recipe(no++, new ItemStack(Bits(metal), bits), [item], ToolKind.Chisel) { Shape = "T/#", Exact = true };
        no = AnvilScrapRecipe;
        foreach (var (anvil, metal) in AnvilsOf)
            yield return new Recipe(no++, new ItemStack(Metals.Ingot(metal), IngotsPerAnvil), [anvil], ToolKind.Chisel) { Shape = "T/#", Exact = true };
        // Stahl schmilzt in keinem Feuer vor dem Elektroofen; gebündelt wie die Stahlspäne schweißt ihn der Amboss
        yield return new Recipe(no, new ItemStack(ItemIds.BlisterSteel, 1), [Bits(Metal.Steel)]) { Shape = "#", Amounts = [BitsPerIngot], Exact = true };
    }

    /// <summary>Elektroofen: Bruch aus Eisen, Meteoreisen, Stahl und Edelstahl wird wieder zum Barren.</summary>
    internal static IEnumerable<MachineRecipe> FurnaceRecipes() => BitMetals.Where(m => !MeltsInCrucible(m)).Select(m =>
        new MachineRecipe(ContainerKind.ElectricFurnace, Bits(m), Metals.Ingot(m), 1, 15, BitsPerIngot));
}
