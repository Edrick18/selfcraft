using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Brett je Holzart, in der Reihenfolge von <see cref="Trees.AllPlanks"/> (1900–1911).</summary>
    public const ushort Board0 = 1900;

    /// <summary>Altes und uraltes Brett (Vintage Story „plank-aged“, „plank-veryaged“), hinter der Waschpfanne.</summary>
    public const ushort OldBoard0 = MoreFrom + 8;

    /// <summary>Sägeblätter (1912–1915) und Handsägen (1916–1919) aus Kupfer, Bronze, Eisen und Stahl.</summary>
    public const ushort SawBlade0 = 1912, HandSaw0 = 1916;
}

/// <summary>
/// Bretter und Handsägen wie in Vintage Story: Ein Stamm gibt mit der Säge zwölf Bretter, vier Bretter sind ein Bretterblock, und aus dem Block (auch aus
/// Treppe und Halbblock) sägt man sie wieder heraus. Es geht nie etwas verloren, und es wird nie mehr. Fast alles aus Holz besteht aus einzelnen Brettern;
/// wer keine Säge hat, baut aus Stämmen, Stöcken, Erde und Gras. Das Sägeblatt kommt vom Amboss, den Griff steckt man im Raster daran.
/// Haltbarkeiten nach Vintage Story; das Tempo steht im selben Verhältnis zum Beil wie dort.
/// </summary>
public static class Boards
{
    /// <summary>So viele Bretter gibt ein Stamm, und so viele stecken in einem Bretterblock, einer Treppe und einem Halbblock.</summary>
    public const int PerLog = 12, PerBlock = 4, PerStair = 3, PerSlab = 2;

    /// <summary>Die Bretterblöcke in der Reihenfolge der Hölzer, dahinter alte und uralte (<see cref="WoodVariants.Aged"/>).</summary>
    private static readonly ushort[] Planks = [.. Trees.AllPlanks, .. MoreWoods.OldPlanks.Take(MoreWoods.FenceKinds).Select(p => p.Block)];

    /// <summary>Das Brett dieser Holzart.</summary>
    public static ushort Of(int wood) => (ushort)(wood < WoodVariants.Woods ? ItemIds.Board0 + wood : ItemIds.OldBoard0 + wood - WoodVariants.Woods);

    /// <summary>Die Bretter aller Holzarten, die alten zuletzt.</summary>
    public static IEnumerable<ushort> All => Enumerable.Range(0, Planks.Length).Select(Of);

    public static bool Is(ushort id) => WoodOf(id) >= 0;

    /// <summary>Altes oder uraltes Brett?</summary>
    public static bool IsOld(ushort id) => id is ItemIds.OldBoard0 or ItemIds.OldBoard0 + 1;

    /// <summary>Holzart eines Bretts (0 ist Eiche), −1 für alles andere.</summary>
    public static int WoodOf(ushort board) => board >= ItemIds.Board0 && board < ItemIds.Board0 + WoodVariants.Woods ? board - ItemIds.Board0
        : IsOld(board) ? board - ItemIds.OldBoard0 + WoodVariants.Woods : -1;

    /// <summary>Der Bretterblock aus diesem Holz, 0, wenn es kein Brett ist.</summary>
    public static ushort BlockOf(ushort board) => WoodOf(board) is >= 0 and var wood ? Planks[wood] : (ushort)0;

    /// <summary>Das Brett zu einem Bretterblock, 0 für alles andere.</summary>
    public static ushort OfPlanks(ushort planks) => System.Array.IndexOf(Planks, planks) is >= 0 and var i ? Of(i) : (ushort)0;

    /// <summary>Das Brett aus diesem Stamm (gewachsen oder gesetzt), 0, wenn er keine gibt.</summary>
    public static ushort OfLog(ushort log) => OfPlanks(Trees.PlanksOf(log));

    // ---------------- Sägen ----------------

    /// <summary>Aus diesen Metallen gibt es die Handsäge, in der Reihenfolge der Kennungen (neue nur hinten anfügen).</summary>
    public static readonly Metal[] SawMetals = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel, Metal.BismuthBronze, .. MetalItems.ArmorMetals];

    /// <summary>So viele der Metalle haben Blatt und Säge in der ersten Reihe; das fünfte meldet das Paket Erze, die übrigen die Gruppe Metall.</summary>
    private const int FirstRowSaws = 4, OresSaws = 5;

    /// <summary>Haltbarkeit und Tempo auf Holz je Metall wie in Vintage Story (saw.json): langsamer als das Beil, dafür fällt mit dem letzten Schnitt nur dieser eine Stamm.</summary>
    private static readonly (int Durability, float Speed)[] SawValues = [(250, 4f), (400, 4.6f), (900, 5f), (2250, 6f), (450, 4.4f), (500, 4.7f), (1200, 5.5f), (90, 4.6f), (70, 4.6f)];

    public static ushort SawOf(Metal metal) =>
        MetalItems.SawOf(metal) is var later and not 0 ? later : metal == Metal.BismuthBronze ? Content.OreIds.BismuthSaw : (ushort)(ItemIds.HandSaw0 + System.Array.IndexOf(SawMetals, metal));

    public static ushort BladeOf(Metal metal) =>
        MetalItems.BladeOf(metal) is var later and not 0 ? later : metal == Metal.BismuthBronze ? Content.OreIds.BismuthSawBlade : (ushort)(ItemIds.SawBlade0 + System.Array.IndexOf(SawMetals, metal));

    /// <summary>Aus welchem Metall diese Handsäge ist, oder null, wenn es keine ist.</summary>
    public static Metal? SawMetal(ushort id) => MetalItems.SawMetal(id) is { } later ? later : id == Content.OreIds.BismuthSaw ? Metal.BismuthBronze
        : id >= ItemIds.HandSaw0 && id - ItemIds.HandSaw0 < FirstRowSaws ? SawMetals[id - ItemIds.HandSaw0] : null;

    /// <summary>Aus welchem Metall dieses Sägeblatt ist, oder null, wenn es keines ist.</summary>
    public static Metal? BladeMetal(ushort id) => MetalItems.BladeMetal(id) is { } later ? later : id == Content.OreIds.BismuthSawBlade ? Metal.BismuthBronze
        : id >= ItemIds.SawBlade0 && id - ItemIds.SawBlade0 < FirstRowSaws ? SawMetals[id - ItemIds.SawBlade0] : null;

    /// <summary>Sägt dieses Werkzeug Holz zu Brettern? Handsäge, Kurbelsäge und Kettensäge.</summary>
    public static bool IsSaw(ToolInfo? tool) => tool is { Kind: ToolKind.Saw } or { Form: ToolForm.Saw or ToolForm.Chainsaw };

    /// <summary>Dasselbe für ein bestimmtes Stück: Eine Kettensäge mit leerem Akku sägt nicht.</summary>
    public static bool IsSaw(ItemStack s) => IsSaw(ItemRegistry.Tool(s));

    private static ToolInfo SawTool(int i)
    {
        var m = ToolMaterials.Get(SawMetals[i]);
        return new ToolInfo(ToolKind.Saw, SawValues[i].Speed, SawValues[i].Durability, m.Damage * 0.3f, Tier: m.Tier);
    }

    // ---------------- Gegenstände, Rezepte, Vorlagen ----------------

    /// <summary>„Eichenbretter“ wird zu „Eichenbrett“, „Alte Bretter“ zu „Altes Brett“.</summary>
    private static string NameOf(ushort planks) => planks == JoineryIds.AgedPlanks ? "Altes Brett" : planks == JoineryIds.VeryAgedPlanks ? "Uraltes Brett" : BlockRegistry.Get(planks).Name is var n && n.EndsWith("bretter", StringComparison.Ordinal) ? n[..^2] : n;

    internal static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < WoodVariants.Woods; i++)
        {
            var block = BlockRegistry.Get(Planks[i]);
            yield return new(Of(i), i == 0 ? "oak_board" : block.Key.Replace("_planks", "_board"), NameOf(Planks[i]), block.TileSide);
        }
        for (int i = 0; i < FirstRowSaws; i++) yield return BladeDef(i);
        for (int i = 0; i < FirstRowSaws; i++) yield return SawDef(i);
    }

    /// <summary>Altes und uraltes Brett; sie stehen bei den weiteren Baustoffen (<see cref="MoreBlocks.Items"/>).</summary>
    internal static IEnumerable<ItemDef> OldDefs() => Enumerable.Range(WoodVariants.Woods, Planks.Length - WoodVariants.Woods)
        .Select(i => new ItemDef(Of(i), i == WoodVariants.Aged ? "aged_board" : "very_aged_board", NameOf(Planks[i]), BlockRegistry.Get(Planks[i]).TileSide));

    private static ItemDef BladeDef(int i) => new(BladeOf(SawMetals[i]), $"{ToolMaterials.Get(SawMetals[i]).Key}_saw_blade",
        $"Sägeblatt aus {ToolMaterials.Get(SawMetals[i]).Name}", ToolMaterials.SurfaceTile(SawMetals[i]));

    private static ItemDef SawDef(int i) => new(SawOf(SawMetals[i]), $"{ToolMaterials.Get(SawMetals[i]).Key}_saw", $"{ToolMaterials.Get(SawMetals[i]).Name}säge",
        BlockRegistry.TileHandSaw0 + i, Tool: SawTool(i));

    /// <summary>Blätter und Sägen, die das Paket Erze meldet.</summary>
    internal static IEnumerable<ItemDef> LaterSawDefs() => SawDefs(FirstRowSaws, OresSaws);

    /// <summary>Blätter und Sägen der Gruppe Metall.</summary>
    internal static IEnumerable<ItemDef> MetalGroupDefs() => SawDefs(OresSaws, SawMetals.Length);

    private static IEnumerable<ItemDef> SawDefs(int from, int to)
    {
        for (int i = from; i < to; i++)
        {
            yield return BladeDef(i);
            yield return SawDef(i);
        }
    }

    /// <summary>Rezeptnummern: 3600 zusammennageln, 3612 zersägen, 3624 aus Treppen, 3636 aus Halbblöcken, 3648 die Sägen; dieselben vier für alte und uralte Bretter ab 40090.</summary>
    public const int JoinRecipe = 3600, SplitRecipe = 3612, StairRecipe = 3624, SlabRecipe = 3636, SawRecipe = 3648, OldRecipes = MoreBlocks.FirstRecipe + 90;

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe Sawn(int id, ushort board, int count, ushort from) => new(id, new ItemStack(board, count), [from], ToolKind.Saw) { Shape = "T/#", Exact = true };

        for (int i = 0; i < Planks.Length; i++)
        {
            ushort board = Of(i), block = Planks[i];
            int No(int first) => i < WoodVariants.Woods ? first + i : OldRecipes + (i - WoodVariants.Woods) * 4 + (first - JoinRecipe) / WoodVariants.Woods;
            int m = System.Array.FindIndex(Shapes.Materials, x => x.Block == block);
            yield return new(No(JoinRecipe), new ItemStack(block, 1), [board, board, board, board]) { Shape = "##/##", Exact = true };
            yield return Sawn(No(SplitRecipe), board, PerBlock, block);
            yield return Sawn(No(StairRecipe), board, PerStair, Shapes.Stair(m));
            yield return Sawn(No(SlabRecipe), board, PerSlab, Shapes.Slab(m));
        }
        for (int i = 0; i < FirstRowSaws; i++) yield return HandleSaw(SawRecipe + i, SawMetals[i]);
    }

    /// <summary>Blatt über Stock: die Säge. Die Rezepte der späteren Metalle nummeriert das Paket Erze.</summary>
    internal static Recipe HandleSaw(int id, Metal m) => new(id, new ItemStack(SawOf(m), 1), [BladeOf(m), ItemIds.Stick]) { Shape = "#/#" };

    /// <summary>Vorlagen am Amboss, je aus einem Barren. Ihre Nummern sind die Kennungen der Gegenstände (wie beim Geologenhammer).</summary>
    public static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse) => SawMetals.Select(m => new SmithRecipe
    {
        Id = BladeOf(m), Metal = m, Output = new ItemStack(BladeOf(m), 1), Heights = parse(BladeShape),
    });

    /// <summary>Ein langer Streifen, unten die Zähne.</summary>
    private static readonly string[] BladeShape =
    [
        "111111111111111",
        "11..11..11..11.",
    ];

    // ---------------- Texte ----------------

    /// <summary>Kurztext im Nachschlagewerk, null für alles andere.</summary>
    public static string? Use(ushort id)
    {
        if (Is(id)) return $"Daraus baut man fast alles aus Holz. {PerBlock} Bretter sind ein Bretterblock, mit der Säge werden daraus wieder {PerBlock}";
        if (BladeMetal(id) is not null) return "Kommt im Raster über einen Stock, das ist der Griff";
        if (SawMetal(id) is null) return null;
        return $"Sägt einen Stamm zu {PerLog} Brettern und zerlegt Bretterblöcke, Treppen und Halbblöcke wieder in Bretter. Am stehenden Baum nimmt sie nur einen Stamm heraus";
    }

    public static string? Source(ushort id) => IsOld(id) ? $"Mit einer Säge aus {MoreWoods.OldPlanks[WoodOf(id) - WoodVariants.Woods].Of}, die nur in Ruinen liegen: {PerBlock} aus einem Block" : Is(id) ? $"Mit einer Säge aus Stämmen: {PerLog} aus einem Stamm" : null;
}
