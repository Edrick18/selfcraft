using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Brett je Holzart, in der Reihenfolge von <see cref="Trees.AllPlanks"/> (1900–1911).</summary>
    public const ushort Board0 = 1900;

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

    private static readonly ushort[] Planks = [.. Trees.AllPlanks];

    /// <summary>So viele Holzarten gibt es, Eiche zuerst.</summary>
    public static int WoodCount => Planks.Length;

    /// <summary>Die Bretter aller Holzarten.</summary>
    public static IEnumerable<ushort> All => Enumerable.Range(ItemIds.Board0, Planks.Length).Select(i => (ushort)i);

    public static bool Is(ushort id) => id >= ItemIds.Board0 && id < ItemIds.Board0 + Planks.Length;

    /// <summary>Holzart eines Bretts (0 ist Eiche), −1 für alles andere.</summary>
    public static int WoodOf(ushort board) => Is(board) ? board - ItemIds.Board0 : -1;

    /// <summary>Der Bretterblock aus diesem Holz, 0, wenn es kein Brett ist.</summary>
    public static ushort BlockOf(ushort board) => Is(board) ? Planks[board - ItemIds.Board0] : (ushort)0;

    /// <summary>Das Brett zu einem Bretterblock, 0 für alles andere.</summary>
    public static ushort OfPlanks(ushort planks) => System.Array.IndexOf(Planks, planks) is >= 0 and var i ? (ushort)(ItemIds.Board0 + i) : (ushort)0;

    /// <summary>Das Brett aus diesem Stamm (gewachsen oder gesetzt), 0, wenn er keine gibt.</summary>
    public static ushort OfLog(ushort log) => OfPlanks(Trees.PlanksOf(log));

    // ---------------- Sägen ----------------

    /// <summary>Aus diesen Metallen gibt es die Handsäge, in der Reihenfolge der Kennungen (neue nur hinten anfügen).</summary>
    public static readonly Metal[] SawMetals = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];

    /// <summary>Haltbarkeit (Vintage Story) und Tempo auf Holz je Metall: langsamer als das Beil, dafür fällt mit dem letzten Schnitt nur dieser eine Stamm.</summary>
    private static readonly (int Durability, float Speed)[] SawValues = [(250, 2.7f), (400, 3.1f), (900, 3.2f), (2250, 3.7f)];

    public static ushort SawOf(Metal metal) => (ushort)(ItemIds.HandSaw0 + System.Array.IndexOf(SawMetals, metal));

    public static ushort BladeOf(Metal metal) => (ushort)(ItemIds.SawBlade0 + System.Array.IndexOf(SawMetals, metal));

    /// <summary>Aus welchem Metall diese Handsäge ist, oder null, wenn es keine ist.</summary>
    public static Metal? SawMetal(ushort id) => id >= ItemIds.HandSaw0 && id - ItemIds.HandSaw0 < SawMetals.Length ? SawMetals[id - ItemIds.HandSaw0] : null;

    /// <summary>Aus welchem Metall dieses Sägeblatt ist, oder null, wenn es keines ist.</summary>
    public static Metal? BladeMetal(ushort id) => id >= ItemIds.SawBlade0 && id - ItemIds.SawBlade0 < SawMetals.Length ? SawMetals[id - ItemIds.SawBlade0] : null;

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

    /// <summary>„Eichenbretter“ wird zu „Eichenbrett“.</summary>
    private static string NameOf(ushort planks) => BlockRegistry.Get(planks).Name is var n && n.EndsWith("bretter", StringComparison.Ordinal) ? n[..^2] : n;

    internal static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < Planks.Length; i++)
        {
            var block = BlockRegistry.Get(Planks[i]);
            yield return new((ushort)(ItemIds.Board0 + i), i == 0 ? "oak_board" : block.Key.Replace("_planks", "_board"), NameOf(Planks[i]), block.TileSide);
        }
        foreach (var m in SawMetals)
            yield return new(BladeOf(m), $"{ToolMaterials.Get(m).Key}_saw_blade", $"Sägeblatt aus {ToolMaterials.Get(m).Name}", ToolMaterials.SurfaceTile(m), Stack: 16);
        for (int i = 0; i < SawMetals.Length; i++)
            yield return new(SawOf(SawMetals[i]), $"{ToolMaterials.Get(SawMetals[i]).Key}_saw", $"{ToolMaterials.Get(SawMetals[i]).Name}säge", BlockRegistry.TileHandSaw0 + i,
                Tool: SawTool(i));
    }

    /// <summary>Rezeptnummern: 3600 zusammennageln, 3612 zersägen, 3624 aus Treppen, 3636 aus Halbblöcken, 3648 die Sägen.</summary>
    public const int JoinRecipe = 3600, SplitRecipe = 3612, StairRecipe = 3624, SlabRecipe = 3636, SawRecipe = 3648;

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe Sawn(int id, ushort board, int count, ushort from) => new(id, new ItemStack(board, count), [from], ToolKind.Saw) { Shape = "T/#", Exact = true };

        for (int i = 0; i < Planks.Length; i++)
        {
            ushort board = (ushort)(ItemIds.Board0 + i), block = Planks[i];
            int m = System.Array.FindIndex(Shapes.Materials, x => x.Block == block);
            yield return new(JoinRecipe + i, new ItemStack(block, 1), [board, board, board, board]) { Shape = "##/##", Exact = true };
            yield return Sawn(SplitRecipe + i, board, PerBlock, block);
            yield return Sawn(StairRecipe + i, board, PerStair, Shapes.Stair(m));
            yield return Sawn(SlabRecipe + i, board, PerSlab, Shapes.Slab(m));
        }
        for (int i = 0; i < SawMetals.Length; i++)
            yield return new(SawRecipe + i, new ItemStack(SawOf(SawMetals[i]), 1), [BladeOf(SawMetals[i]), ItemIds.Stick]) { Shape = "#/#" };
    }

    /// <summary>Vorlagen am Amboss, je aus einem Barren. Ihre Nummern sind die Kennungen der Gegenstände (wie beim Geologenhammer).</summary>
    public static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse) => SawMetals.Select(m => new SmithRecipe
    {
        Id = BladeOf(m), Metal = m, Output = new ItemStack(BladeOf(m), 1), Heights = parse(BladeShape),
    });

    /// <summary>Links die Angel für den Griff, nach rechts schmaler, unten die Zähne.</summary>
    private static readonly string[] BladeShape =
    [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "...1111.........",
        ".11111111111....",
        ".11111111111111.",
        "...1.1.1.1.1.1..",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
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

    public static string? Source(ushort id) => Is(id) ? $"Mit einer Säge aus Stämmen: {PerLog} aus einem Stamm" : null;
}
