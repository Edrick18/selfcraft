using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Weiteres aus Holz (Vintage Story: planks, planks-burned, plankfence, log-carved, log-withresin, log-narrow): alte Bretter aus Akazie und Ebenholz, Zaun
/// und Zauntor aus alten Brettern, Bretter mit gedrehter Maserung, geschnitzte Säulen aus Akazie, der Akazienstamm mit Harz und der dünne Zypressenstamm.
/// </summary>
public static class MoreWoods
{
    private const ushort First = BlockIds.MoreFrom + 600;

    // ---------------- Alte Bretter ----------------

    public const ushort OldAcacia = First, OldEbony = First + 1, RottenEbony = First + 2;

    public static bool IsOldPlanks(ushort id) => id is >= OldAcacia and <= RottenEbony;

    /// <summary>Alle alten und verbrannten Bretter samt Name nach „aus“; daraus gibt es Treppen und Halbblöcke (<see cref="Shapes"/>). Nur anhängen.</summary>
    public static readonly (ushort Block, string Of)[] OldPlanks =
    [
        (JoineryIds.AgedPlanks, "alten Brettern"), (JoineryIds.VeryAgedPlanks, "uralten Brettern"), (JoineryIds.ScorchedNarrowPlanks, "angesengten schmalen Brettern"),
        (JoineryIds.CharredNarrowPlanks, "verkohlten schmalen Brettern"), (JoineryIds.BlackenedPlanks, "geschwärzten Brettern"), (JoineryIds.CharredPlanks, "verkohlten Brettern"),
        (OldAcacia, "alten Akazienbrettern"), (OldEbony, "alten Ebenholzbrettern"), (RottenEbony, "morschen Ebenholzbrettern"),
    ];

    // ---------------- Zaun und Tor aus alten Brettern ----------------

    private const ushort Fence0 = First + 4, Gate0 = First + 80;

    /// <summary>Alt und uralt. In <see cref="Fences.WoodOf"/> stehen sie hinter den zwölf Hölzern.</summary>
    public const int FenceKinds = 2;

    public static ushort Fence(int age) => (ushort)(Fence0 + age);
    public static ushort Gate(int age) => (ushort)(Gate0 + age * Gates.FenceGateStates);

    public static bool IsFence(ushort id) => id >= Fence0 && id < Fence0 + FenceKinds;
    public static bool IsGate(ushort id) => id >= Gate0 && id < Gate0 + FenceKinds * Gates.FenceGateStates;

    /// <summary>Alle Kennungen der Tore, für die Kästen in <see cref="Gates"/>.</summary>
    public static IEnumerable<int> GateIds => Enumerable.Range(Gate0, FenceKinds * Gates.FenceGateStates);

    public static int GateIndex(ushort id) => id - Gate0;

    /// <summary>Alt (0) oder uralt (1) bei einem Zaun oder Tor.</summary>
    public static int AgeOf(ushort id) => IsGate(id) ? (id - Gate0) / Gates.FenceGateStates : id - Fence0;

    /// <summary>Die Bretter, aus denen Zaun oder Tor ist.</summary>
    public static ushort PlanksOf(int age) => age == 0 ? JoineryIds.AgedPlanks : JoineryIds.VeryAgedPlanks;

    // ---------------- Bretter mit gedrehter Maserung ----------------

    private const ushort Grain0 = First + 10;

    /// <summary>Quer: oben und unten um eine Vierteldrehung; stehend: die Bretter stehen senkrecht.</summary>
    public const int Across = 1, Upright = 2;

    private static int PlankIndex(ushort planks) => planks == BlockIds.Planks ? 0 : Trees.IsPlanks(planks) ? planks - BlockIds.BirchPlanks + 1 : -1;

    private static ushort PlanksAt(int i) => i == 0 ? BlockIds.Planks : (ushort)(BlockIds.BirchPlanks + i - 1);

    public static bool IsTurnedPlanks(ushort id) => id >= Grain0 && id < Grain0 + 24;

    /// <summary>Lassen sich diese Bretter mit dem Schraubenschlüssel drehen (längs, quer, stehend)?</summary>
    public static bool HasGrain(ushort id) => Trees.IsPlanks(id) || IsTurnedPlanks(id);

    /// <summary>Die gewöhnlichen Bretter hinter gedrehten.</summary>
    public static ushort PlainPlanks(ushort id) => IsTurnedPlanks(id) ? PlanksAt((id - Grain0) / 2) : id;

    /// <summary>0 längs, sonst <see cref="Across"/> oder <see cref="Upright"/>.</summary>
    public static int GrainOf(ushort id) => IsTurnedPlanks(id) ? (id - Grain0) % 2 + 1 : 0;

    public static ushort WithGrain(ushort id, int grain) => grain == 0 ? PlainPlanks(id) : (ushort)(Grain0 + PlankIndex(PlainPlanks(id)) * 2 + grain - 1);

    // ---------------- Geschnitzte Säulen ----------------

    private const ushort Column0 = First + 40;

    public const int Foot = 0, Shaft = 1, Head = 2, ColumnCount = 18;

    /// <param name="axis">Wie bei <see cref="LaidLogs"/>: 0 aufrecht, sonst liegend.</param>
    public static ushort Column(int part, bool fancy, int axis = 0) => (ushort)(Column0 + (part * 2 + (fancy ? 1 : 0)) * 3 + axis);

    public static bool IsColumn(ushort id) => id >= Column0 && id < Column0 + ColumnCount;

    // ---------------- Akazie mit Harz, dünner Zypressenstamm ----------------

    public const ushort AcaciaResin = First + 60, AcaciaResinPicked = First + 61;

    /// <summary>Aufrecht, dahinter die beiden liegenden.</summary>
    public const ushort ThinCypress = First + 64;

    public static bool IsThinCypress(ushort id) => id is >= ThinCypress and < ThinCypress + 3;

    /// <summary>So viele Scheite gibt ein dünner Stamm.</summary>
    public const int ThinFirewood = 3;

    // ---------------- Setzen ----------------

    private static ushort Base(ushort id) => IsColumn(id) ? (ushort)(id - (id - Column0) % 3) : IsThinCypress(id) ? ThinCypress : (ushort)0;

    private static int AxisOf(ushort id) => id - Base(id);

    /// <summary>Säulen und dünne Stämme setzt man wie Stämme: an eine Seite liegen sie, mit Umschalt längs zum Blick. Alles andere bleibt.</summary>
    public static ushort Placed(ushort id, int axis) => Base(id) is not 0 and var first ? (ushort)(first + axis) : id;

    /// <summary>Lässt sich dieser Gegenstand hinlegen?</summary>
    public static bool CanLay(ushort id) => Base(id) != 0;

    // ---------------- Zeichnen ----------------

    /// <summary>Zeigt der Block eine gedrehte Kachel?</summary>
    public static bool IsTurned(ushort id) => IsTurnedPlanks(id) || IsColumn(id) && AxisOf(id) != 0;

    /// <summary>Kachel und Vierteldrehung der Fläche (0 oben, 1 unten, 2 und 3 längs X, 4 und 5 längs Z).</summary>
    public static (int Tile, int Turn) Face(BlockDef def, int f)
    {
        if (IsTurnedPlanks(def.Id)) return (def.TileSide, GrainOf(def.Id) == Across == f < 2 ? 1 : 0);
        bool x = AxisOf(def.Id) == LaidLogs.AlongX;
        return f >= 2 && f < 4 == x ? (def.TileTop, 0) : (def.TileSide, f >= 2 || x ? 1 : 0);
    }

    /// <summary>Drei alte Bretter, sechs Seiten der Säulen, ihr Stirnholz, zwei alte Latten.</summary>
    public const int TileCount = 12;

    /// <summary>Senkrecht gemaserte Latte aus altem Holz, ohne Fugen und Nägel: Zaun und Tor.</summary>
    public static int LathTile(int age) => Tile(10 + age);

    private static int Tile(int k) => MoreBlocks.Tile(MoreBlocks.TileWoods + k);

    // ---------------- Blöcke ----------------

    private static readonly (string Key, string Name)[] ColumnNames = [("foot", "Säulenfuß"), ("shaft", "Säulenschaft"), ("head", "Säulenkopf")];

    /// <summary>Halbe Breite des dünnen Stamms (Pixel).</summary>
    public const byte ThinHalf = 4;

    internal static IEnumerable<BlockDef> Defs()
    {
        static BlockDef Wood(ushort id, string key, string name, ushort drop, int end, int side, float hardness = 1.2f) =>
            new(id, key, name, RenderKind.Opaque, true, hardness, drop, end, side, end) { Material = BlockMaterial.Wood };

        yield return Wood(OldAcacia, "planks_old_acacia", "Alte Akazienbretter", OldAcacia, Tile(0), Tile(0));
        yield return Wood(OldEbony, "planks_old_ebony", "Alte Ebenholzbretter", OldEbony, Tile(1), Tile(1));
        yield return Wood(RottenEbony, "planks_rotten_ebony", "Morsche Ebenholzbretter", RottenEbony, Tile(2), Tile(2));

        for (int i = 0; i < 12; i++)
        for (int g = Across; g <= Upright; g++)
        {
            int tile = i == 0 ? BlockRegistry.TilePlanks : BlockRegistry.TilePlanks1 + i - 1;
            var (key, name) = BlockRegistry.PlankNames[i];
            yield return Wood((ushort)(Grain0 + i * 2 + g - 1), key + (g == Across ? "_across" : "_upright"), name + (g == Across ? " (quer)" : " (stehend)"), PlanksAt(i), tile, tile);
        }

        for (int part = 0; part < 3; part++)
        for (int fancy = 0; fancy < 2; fancy++)
        for (int axis = 0; axis < 3; axis++)
            yield return Wood(Column(part, fancy == 1, axis), $"carved_acacia_{ColumnNames[part].Key}{(fancy == 1 ? "_fancy" : "")}{(axis == 0 ? "" : axis == LaidLogs.AlongX ? "_x" : "_z")}",
                $"{(fancy == 1 ? "Verzierter" : "Schlichter")} {ColumnNames[part].Name} aus Akazie", Column(part, fancy == 1), Tile(9), Tile(3 + part * 2 + fancy), 2f) with { NeedsTool = true };

        yield return Wood(AcaciaResin, "acacia_log_resin", "Akazienstamm mit Harz", BlockIds.AcaciaLog, BlockRegistry.TileAcaciaTop, BlockRegistry.TileAcaciaSide, 2f) with { NeedsTool = true, Interactable = true };
        yield return Wood(AcaciaResinPicked, "acacia_log_resin_picked", "Akazienstamm, Harz abgesammelt", BlockIds.AcaciaLog, BlockRegistry.TileAcaciaTop, BlockRegistry.TileAcaciaSide, 2f) with { NeedsTool = true };

        for (int axis = 0; axis < 3; axis++)
        {
            const byte a = 8 - ThinHalf, b = 8 + ThinHalf;
            yield return new BlockDef((ushort)(ThinCypress + axis), "thin_cypress_log" + (axis == 0 ? "" : axis == LaidLogs.AlongX ? "_x" : "_z"), "Dünner Zypressenstamm", RenderKind.Model, true, 1.2f, ThinCypress,
                BlockRegistry.TileMedCypressTop, BlockRegistry.TileMedCypressSide, BlockRegistry.TileMedCypressTop)
            {
                Material = BlockMaterial.Wood, NeedsTool = true, ItemTile = BlockRegistry.TileMedCypressSide,
                Box = axis == 0 ? (a, (byte)0, a, b, (byte)16, b) : axis == LaidLogs.AlongX ? ((byte)0, a, a, (byte)16, b, b) : (a, a, (byte)0, b, b, (byte)16),
            };
        }

        for (int age = 0; age < FenceKinds; age++)
        {
            int tile = LathTile(age);
            string key = age == 0 ? "aged" : "very_aged", of = OldPlanks[age].Of;
            yield return new BlockDef(Fence(age), "board_fence_" + key, "Bretterzaun aus " + of, RenderKind.Pipe, true, 1, Fence(age), tile, tile, tile) { Material = BlockMaterial.Wood, Box = (1, 0, 1, 15, 16, 15) };
            foreach (var d in BlockRegistry.FenceGateStates(Gate(age), Gates.FenceGateStates, 0, "board_gate_" + key, "Zauntor aus " + of, tile, BlockMaterial.Wood, 1)) yield return d;
        }
    }

    // ---------------- Rezepte und Texte ----------------

    /// <summary>
    /// Rezepte 40080–40089, wie bei den anderen Hölzern (FenceItems, Holzweg). Alte Bretter selbst gibt es nur zu finden; was in Vintage Story gleich als Zaun und Tor in den Ruinen steht, zimmert man hier aus ihnen.
    /// </summary>
    internal static IEnumerable<Recipe> Recipes()
    {
        const int no = MoreBlocks.FirstRecipe + 80;
        for (int age = 0; age < FenceKinds; age++)
        {
            ushort old = Boards.Of(WoodVariants.Aged + age), stick = ItemIds.Stick;
            yield return new(no + age * 2, new ItemStack(Fence(age), 8), [old, stick, old, old, stick, old]) { Shape = "###/###", Exact = true };
            yield return new(no + age * 2 + 1, new ItemStack(Gate(age), 1), [stick, old, stick, stick, old, stick]) { Shape = "###/###", Exact = true };
        }
        yield return new(no + 4, new ItemStack(ItemIds.Firewood, ThinFirewood), [ThinCypress], ToolKind.Axe) { Shape = "T/#", Exact = true };
        yield return new(no + 5, new ItemStack(Paths.Aged, 1), [Boards.Of(WoodVariants.Aged)], ToolKind.Saw) { Shape = "T#", Amounts = [2], Exact = true };
    }

    internal static string? Source(ushort id) => id switch
    {
        OldAcacia or OldEbony => "In alten Ruinen abbauen (nur dort zu finden, seltener als gewöhnliche alte Bretter)",
        RottenEbony => "In alten Ruinen abbauen (nur dort zu finden, am seltensten von allen alten Brettern)",
        ThinCypress => "Eine Mittelmeerzypresse mit dem Beil fällen. Setzen wie einen Stamm: an die Seite legt er sich hin, mit dem Beil gespalten gibt er Brennholz",
        Paths.Aged => WeatherPack.WoodPathText,
        _ when IsColumn(id) => "In den alten Anlagen tief unter der Erde abbauen, dort tragen Säulen die Decke der Schatzkammer. Setzen wie einen Stamm: an die Seite legen sie sich hin",
        _ when IsFence(id) => "Aus alten Brettern und Stöcken. Niemand springt hinüber, weder Mensch noch Tier",
        _ when IsGate(id) => "Gatter zum Bretterzaun aus alten Brettern: Rechtsklick öffnet und schließt es",
        _ => null,
    };
}
