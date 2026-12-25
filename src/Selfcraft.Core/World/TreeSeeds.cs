using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Setzlinge und gesteckte Samen aller Baumarten außer der Eiche (<see cref="TreeSeeds"/>): 12450–12499.</summary>
    public const ushort TreeSproutFrom = 12450, TreeSproutEnd = TreeSproutFrom + 50;
}

/// <summary>
/// Samen und Setzlinge aller Baumarten (Wunsch des Nutzers: Jedes Holz soll sich nachpflanzen lassen), Vorbild Vintage Story: Samen fallen selten aus dem Laub
/// ihrer Art, in die Erde gesteckt keimen sie zum Setzling, und der wird ein Baum derselben Art. Der Bambus hat keine Samen, sein Laub gibt gleich den Setzling.
/// Die Eiche behält ihre alten Kennungen (<see cref="BlockIds.Sapling"/>, <see cref="BlockIds.TreeSeedling"/>, <see cref="ItemIds.OakSeed"/>). Zahlen aus den
/// Spieldaten 1.22 (<c>blocktypes/plant/leaves</c>, <c>plaintreesapling.json</c>), wo nichts anderes dabeisteht.
/// </summary>
public static class TreeSeeds
{
    /// <summary>Arten mit eigenen Kennungen, die Stelle hier ist ihre Nummer in den Bereichen. Zuerst alle mit Samen, dann der Bambus.</summary>
    public static readonly TreeKind[] Kinds =
    [
        TreeKind.Birch, TreeKind.Pine, TreeKind.Maple, TreeKind.Larch, TreeKind.Walnut, TreeKind.Acacia, TreeKind.BaldCypress, TreeKind.MedCypress, TreeKind.Redwood,
        TreeKind.Kapok, TreeKind.Ebony, TreeKind.Purpleheart, TreeKind.CrimsonKing, TreeKind.GreenBamboo, TreeKind.BrownBamboo,
    ];

    /// <summary>So viele Arten haben Samen; die Setzlinge stehen vor den gesteckten Samen.</summary>
    public const int Seeded = 13, SaplingKinds = 15;

    private const ushort SeedlingFrom = BlockIds.TreeSproutFrom + SaplingKinds;

    /// <summary>Kacheln ab <see cref="BlockRegistry.TileTreeSprout0"/>, gemalt in <c>TextureAtlas.TreeSeeds.cs</c>: Setzlinge, Keimlinge, Haut der Samen.</summary>
    public const int TileCount = SaplingKinds + 2 * Seeded;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileTreeSprout0 && tile < BlockRegistry.TileTreeSprout0 + TileCount;

    /// <summary>Kachel der Haut, aus der Zapfen, Schoten und Nüsse dieser Art bestehen.</summary>
    public static int SeedTile(TreeKind kind) => BlockRegistry.TileTreeSprout0 + SaplingKinds + Seeded + Index(kind);

    private static int Index(TreeKind kind) => System.Array.IndexOf(Kinds, kind);

    private static bool IsBamboo(TreeKind kind) => kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo;

    // ---------------- Kennungen ----------------

    public static ushort SaplingOf(TreeKind kind) => kind == TreeKind.Oak ? BlockIds.Sapling : (ushort)(BlockIds.TreeSproutFrom + Index(kind));

    /// <summary>Der gesteckte Samen als Block, 0 beim Bambus.</summary>
    public static ushort SeedlingOf(TreeKind kind) => kind == TreeKind.Oak ? BlockIds.TreeSeedling : IsBamboo(kind) ? (ushort)0 : (ushort)(SeedlingFrom + Index(kind));

    /// <summary>Was aus dem Laub fällt: der Samen, beim Bambus der Setzling.</summary>
    public static ushort SeedOf(TreeKind kind) => kind == TreeKind.Oak ? ItemIds.OakSeed : IsBamboo(kind) ? SaplingOf(kind) : (ushort)(ItemIds.TreeSeedsFrom + Index(kind));

    public static bool IsSapling(ushort id) => id == BlockIds.Sapling || id >= BlockIds.TreeSproutFrom && id < SeedlingFrom;

    public static bool IsSeedling(ushort id) => id == BlockIds.TreeSeedling || id >= SeedlingFrom && id < SeedlingFrom + Seeded;

    /// <summary>Samen als Gegenstand (die Bambussetzlinge sind Blöcke und keine Samen).</summary>
    public static bool IsSeed(ushort id) => id == ItemIds.OakSeed || id >= ItemIds.TreeSeedsFrom && id < ItemIds.TreeSeedsFrom + Seeded;

    /// <summary>Etwas aus diesem Bereich: Setzling, gesteckter Samen oder Samen.</summary>
    public static bool Is(ushort id) => IsSapling(id) || IsSeedling(id) || IsSeed(id);

    /// <summary>Zu welcher Baumart das gehört, sonst null.</summary>
    public static TreeKind? KindOf(ushort id) =>
        id is BlockIds.Sapling or BlockIds.TreeSeedling or ItemIds.OakSeed ? TreeKind.Oak
        : IsSapling(id) ? Kinds[id - BlockIds.TreeSproutFrom]
        : IsSeedling(id) ? Kinds[id - SeedlingFrom]
        : IsSeed(id) ? Kinds[id - ItemIds.TreeSeedsFrom] : null;

    // ---------------- Aus dem Laub ----------------

    /// <summary>
    /// Wie oft ein Block Laub einen Samen gibt. Vintage Story hat je Art gewöhnliches und verzweigtes Laub, das gut doppelt so viele gibt; hier hat nur die Eiche
    /// verzweigtes, bei den anderen steckt es wie bei den Stöcken (<see cref="BlockDrops"/>) zu einem Achtel im gewöhnlichen: 0,02 und 0,05 werden 0,024.
    /// <para>So gilt es für Kiefer, Ahorn, Akazie, Mittelmeerzypresse und Kapok. Die anderen Bäume sind hier viel kleiner als dort: Ein gepflanzter Mammutbaum gäbe
    /// mit den Zahlen der Vorlage in sieben Fällen einen einzigen Samen. Sie bekommen darum so viele, dass ein gepflanzter Baum im Mittel mehr als einen
    /// abwirft (vorläufig von Claude, an 400 Bäumen je Art gemessen); die Edelhölzer und der Mammutbaum bleiben die sparsamsten.</para>
    /// </summary>
    public static double PerLeaf(TreeKind kind) => kind switch
    {
        TreeKind.Pine or TreeKind.Acacia => 0.059,
        TreeKind.MedCypress => 0.16,
        TreeKind.Birch => 0.04,
        TreeKind.Larch => 0.03,
        TreeKind.Walnut => 0.028,
        TreeKind.BaldCypress => 0.033,
        TreeKind.Redwood => 0.018,
        TreeKind.Ebony => 0.024,
        TreeKind.Purpleheart => 0.02,
        TreeKind.CrimsonKing => 0.022,
        TreeKind.GreenBamboo or TreeKind.BrownBamboo => 0.09,
        _ => 0.024,
    };

    // ---------------- Wachsen ----------------

    /// <summary>Tage, bis aus dem Setzling ein Baum wird, und ihre Streuung.</summary>
    public static (double Days, double Spread) Growth(TreeKind kind) => kind switch
    {
        TreeKind.Ebony => (54, 4),
        TreeKind.Purpleheart => (48, 4),
        TreeKind.Walnut => (28, 4),
        TreeKind.Redwood => (70, 20),
        _ => (14, 4),
    };

    /// <summary>
    /// Kälter darf es zum Keimen und Wachsen gerade nicht sein: 5 °C; die Lärche lebt, wo es selten so warm wird, ihr reichen −3 °C (vorläufig von Claude).
    /// Sonst gibt es keine Bedingung: Wie in Vintage Story wächst jede Art auch weit weg von dem Klima, in dem sie wild steht.
    /// </summary>
    public static double LeastTemperature(TreeKind kind) => kind == TreeKind.Larch ? -3 : 5;

    /// <summary>Ganze Grad mit richtigem Minuszeichen.</summary>
    public static string Degrees(double t) => System.Math.Round(t) is var d && d < 0 ? $"−{-d:0}" : $"{System.Math.Abs(d):0}";
}

public static partial class BlockRegistry
{
    /// <summary>Setzlinge (alle Arten), dann gesteckte Samen (ohne Bambus), in der Reihenfolge von <see cref="TreeSeeds.Kinds"/>.</summary>
    private static IEnumerable<BlockDef> TreeSproutBlocks()
    {
        int tile = TileTreeSprout0;
        for (int i = 0; i < TreeSeeds.SaplingKinds; i++, tile++)
        {
            var kind = TreeSeeds.Kinds[i];
            ushort id = TreeSeeds.SaplingOf(kind);
            // Im Herbst färben sich dieselben wie als Baum
            yield return new(id, "sapling_" + TreeSeedItems.Key(kind), TreeSeedItems.SaplingName(kind), RenderKind.Plant, false, 0.05f, id, tile, tile, tile)
                { NeedsSupport = true, SeasonTinted = kind is TreeKind.Birch or TreeKind.Maple or TreeKind.Larch or TreeKind.Walnut or TreeKind.BaldCypress, Material = BlockMaterial.Plant };
        }
        for (int i = 0; i < TreeSeeds.Seeded; i++, tile++)
        {
            var kind = TreeSeeds.Kinds[i];
            yield return new(TreeSeeds.SeedlingOf(kind), "seedling_" + TreeSeedItems.Key(kind), $"{TreeSeedItems.SeedName(kind)} (gepflanzt)", RenderKind.Plant, false, 0.05f, TreeSeeds.SeedOf(kind),
                tile, tile, tile) { NeedsSupport = true, Material = BlockMaterial.Plant };
        }
    }
}
