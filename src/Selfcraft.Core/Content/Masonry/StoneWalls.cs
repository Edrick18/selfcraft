using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Masonry, „Mauern je Gestein“: Trockenmauern, Steinzäune, Bruchstein, Fächerpflaster, Rautenfliesen und die alten (rissigen, verwitterten)
/// Fassungen von Quadern und poliertem Stein. Nur Blöcke. Je Art und Gestein hat jeder Block einen festen Platz (nie umnummerieren).
/// </summary>
public static class StoneWalls
{
    private const int First = BlockIds.ContentFrom + (int)ContentId.Masonry * ContentPacks.BlocksPerPack;

    // ---------------- Gesteine ----------------

    /// <summary>Alle Gesteine in fester Reihenfolge: 0–13 wie <see cref="Rocks.All"/>, dahinter die Gesteine der Erze, Schlackegestein und Schieferton.</summary>
    public static readonly ushort[] Kinds =
    [
        BlockIds.Stone, BlockIds.Granite, BlockIds.Limestone, BlockIds.Sandstone, BlockIds.Slate, BlockIds.Basalt,
        Rocks.Gneiss, Rocks.Marble, Rocks.Andesite, Rocks.Chalk, Rocks.Conglomerate, Rocks.Claystone,
        StoneRocks.Travertine, StoneRocks.Tuff,
        OreIds.Chert, OreIds.Phyllite, OreIds.Peridotite, OreIds.BauxiteRock, OreIds.Kimberlite, OreIds.Suevite, OreIds.RedMarble, OreIds.GreenMarble, OreIds.ObsidianRock,
        MoreRocks.Scoria, MoreRocks.Shale, // der Platz 23 ist beim Pflaster das bunte (Mixed); aus Schlackegestein gibt es keine Mauern
    ];

    /// <summary>Kennwort, Name und Name nach „aus“ je Gestein, in der Reihenfolge von <see cref="Kinds"/>.</summary>
    public static readonly (string Key, string Name, string Of)[] Names =
    [
        ("stone", "Stein", "Stein"), ("granite", "Granit", "Granit"), ("limestone", "Kalkstein", "Kalkstein"), ("sandstone", "Sandstein", "Sandstein"),
        ("slate", "Schiefer", "Schiefer"), ("basalt", "Basalt", "Basalt"), ("gneiss", "Gneis", "Gneis"), ("marble", "Marmor", "Marmor"), ("andesite", "Andesit", "Andesit"),
        ("chalk", "Kreidefels", "Kreidefels"), ("conglomerate", "Konglomerat", "Konglomerat"), ("claystone", "Tonstein", "Tonstein"), ("travertine", "Travertin", "Travertin"),
        ("tuff", "Tuff", "Tuff"), ("chert", "Hornstein", "Hornstein"), ("phyllite", "Phyllit", "Phyllit"), ("peridotite", "Peridotit", "Peridotit"),
        ("bauxite", "Bauxit", "Bauxit"), ("kimberlite", "Kimberlit", "Kimberlit"), ("suevite", "Suevit", "Suevit"), ("red_marble", "Roter Marmor", "rotem Marmor"),
        ("green_marble", "Grüner Marmor", "grünem Marmor"), ("obsidian", "Obsidian", "Obsidian"),
        ("scoria", "Schlackegestein", "Schlackegestein"), ("shale", "Schieferton", "Schieferton"),
    ];

    /// <summary>Stelle in <see cref="Kinds"/> von Bauxitgestein: Es gibt beim Abbauen nur Bauxit, nie den ganzen Block.</summary>
    public const int Bauxite = 17;

    /// <summary>Stelle des Schiefertons in <see cref="Kinds"/>; seine Kacheln stehen bei <see cref="MoreRocks"/>.</summary>
    public const int Shale = 24;

    /// <summary>Alte Quader und alten polierten Stein gibt es von den ersten so vielen Gesteinen aus <see cref="Masonry.Rocks"/>: allen mit Quadern.</summary>
    public const int Worked = Masonry.Ashlars;

    /// <summary>Stelle in <see cref="Kinds"/> des Gesteins <paramref name="worked"/> aus <see cref="Masonry.Rocks"/>.</summary>
    public static int KindOf(int worked) => worked < Rocks.Count ? worked : System.Array.IndexOf(Kinds, Masonry.Rocks[worked]);

    /// <summary>Gesteine der Trockenmauer (Vintage Story: drystone, dazu Gneis). Aus Stein gibt es sie schon (<see cref="BlockIds.DryStoneWall"/>).</summary>
    public static readonly int[] DryRocks = [1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 14, 15, 16, Bauxite, 19, Shale];

    /// <summary>Gesteine des Steinzauns (Vintage Story: drystonefence, mit Marmor und Kimberlit). Aus Stein ist es <see cref="BlockIds.StoneFence"/>.</summary>
    public static readonly int[] FenceRocks = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15, 16, Bauxite, 18, 19, 20, 21, Shale];

    /// <summary>Gesteine des Bruchsteins (Vintage Story: cobblestone, dazu gewöhnlicher Stein).</summary>
    public static readonly int[] CobbleRocks = [0, .. FenceRocks];

    /// <summary>Platz des gemischten Fächerpflasters.</summary>
    public const int Mixed = 23;

    public static readonly int[] FanRocks = [.. CobbleRocks.Where(r => r != Shale), Mixed, Shale];

    /// <summary>Rautenfliesen: aus Granit oder Phyllit, mit dunklen Rauten, mit hellen und bunt.</summary>
    public const int Diamonds = 4;

    public const int DiamondClean = 0, DiamondDark = 1, DiamondLight = 2, DiamondMixed = 3;

    internal static readonly (string Key, string Name)[] DiamondNames =
        [("diamond_tiles", "Rautenfliesen"), ("diamond_tiles_dark", "Dunkle Rautenfliesen"), ("diamond_tiles_light", "Helle Rautenfliesen"), ("diamond_tiles_mixed", "Bunte Rautenfliesen")];

    // ---------------- Kennungen ----------------

    private const int DryFirst = First, FenceFirst = First + 30, CobbleFirst = First + 60, FanFirst = First + 90, DiamondFirst = First + 120,
        CrackedFirst = First + 130, AgedFirst = First + 150, AgedPolishedFirst = First + 170;

    public static ushort Dry(int rock) => (ushort)(DryFirst + rock);
    public static ushort Fence(int rock) => (ushort)(FenceFirst + rock);
    public static ushort Cobble(int rock) => (ushort)(CobbleFirst + rock);

    /// <summary>Bruchstein nach „aus“ (Treppe aus Granitbruchstein).</summary>
    public static string CobbleOf(int rock) => rock == 0 ? "Bruchstein" : (rock == 9 ? "Kreide" : Names[rock].Of) + "bruchstein";
    public static ushort Fan(int rock) => (ushort)(FanFirst + rock);
    public static ushort Diamond(int which) => (ushort)(DiamondFirst + which);
    public static ushort Cracked(int rock) => (ushort)(CrackedFirst + rock);
    public static ushort Aged(int rock) => (ushort)(AgedFirst + rock);
    public static ushort AgedPolished(int rock) => (ushort)(AgedPolishedFirst + rock);

    private static readonly bool[] FenceIds = Mask(FenceRocks);

    private static bool[] Mask(int[] rocks)
    {
        var mask = new bool[Kinds.Length];
        foreach (int r in rocks) mask[r] = true;
        return mask;
    }

    /// <summary>Alle Steinzäune dieses Pakets, in der Reihenfolge der Gesteine.</summary>
    public static readonly ushort[] Fences = [.. FenceRocks.Select(Fence)];

    public static bool IsFence(ushort id) => id >= FenceFirst && id < FenceFirst + Kinds.Length && FenceIds[id - FenceFirst];

    /// <summary>Gestein (Stelle in <see cref="Kinds"/>) eines Steinzauns, sonst −1.</summary>
    public static int FenceRock(ushort id) => IsFence(id) ? id - FenceFirst : -1;

    /// <summary>Trockenmauer oder Bruchstein dieses Pakets (taugt wie ein Felsblock für die Esse).</summary>
    public static bool IsWall(ushort id) => IsBlockOf(id, DryFirst, DryRocks) || IsBlockOf(id, CobbleFirst, CobbleRocks);

    private static bool IsBlockOf(ushort id, int first, int[] rocks) => id >= first && id < first + Kinds.Length && System.Array.IndexOf(rocks, id - first) >= 0;

    public static IEnumerable<ushort> Walls => DryRocks.Select(Dry).Concat(CobbleRocks.Select(Cobble));

    /// <summary>Alle Blöcke des Pakets in der Reihenfolge der Kennungen.</summary>
    public static IEnumerable<ushort> All =>
    [
        .. DryRocks.Select(Dry), .. Fences, .. CobbleRocks.Select(Cobble), .. FanRocks.Select(Fan), .. Enumerable.Range(0, Diamonds).Select(Diamond),
        .. Enumerable.Range(0, Worked).Select(Cracked), .. Enumerable.Range(0, Worked).Select(Aged), .. Enumerable.Range(0, Worked).Select(AgedPolished),
    ];

    // ---------------- Kacheln ----------------

    /// <summary>Jedes Bild hat drei Abwandlungen hintereinander; der Block trägt das erste.</summary>
    public const int Looks = 3;

    /// <summary>Gesetzte Steine gibt es für jeden Zaun, also auch dort, wo es keine Trockenmauer als Block gibt (<see cref="FenceRocks"/>).</summary>
    public const int TileDry = 0, TileCobble = TileDry + 19 * Looks, TileFan = TileCobble + 20 * Looks, TileDiamond = TileFan + 21 * Looks,
        TileCracked = TileDiamond + Diamonds * Looks, TileAged = TileCracked + Rocks.Count * Looks, TileAgedPolished = TileAged + Rocks.Count * Looks, TileCount = TileAgedPolished + Rocks.Count * Looks;

    public static int FirstTile => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Masonry);

    public static int DryTile(int rock) => rock == Shale ? MoreRocks.ShaleWallTile(0) : FirstTile + TileDry + System.Array.IndexOf(FenceRocks, rock) * Looks;
    public static int CobbleTile(int rock) => rock == Shale ? MoreRocks.ShaleWallTile(1) : FirstTile + TileCobble + System.Array.IndexOf(CobbleRocks, rock) * Looks;
    public static int FanTile(int rock) => rock == Shale ? MoreRocks.ShaleWallTile(2) : FirstTile + TileFan + System.Array.IndexOf(FanRocks, rock) * Looks;
    public static int DiamondTile(int which) => FirstTile + TileDiamond + which * Looks;
    public static int CrackedTile(int rock) => rock >= Rocks.Count ? MoreRocks.OldTile(0, rock - Rocks.Count) : FirstTile + TileCracked + rock * Looks;
    public static int AgedTile(int rock) => rock >= Rocks.Count ? MoreRocks.OldTile(1, rock - Rocks.Count) : FirstTile + TileAged + rock * Looks;
    public static int AgedPolishedTile(int rock) => rock >= Rocks.Count ? MoreRocks.OldTile(2, rock - Rocks.Count) : FirstTile + TileAgedPolished + rock * Looks;

    private static int Local(int tile) => tile - FirstTile;

    /// <summary>Abwandlung 1 oder 2 eines Grundbilds, für <see cref="Meshing.TextureAtlas.VariantTile"/>; fremde Kacheln null.</summary>
    public static int? Variant(int tile, int variant) => Local(tile) is >= 0 and < TileCount and var k && k % Looks == 0 ? tile + variant : null;

    /// <summary>
    /// Trockenmauer, Bruchstein, Pflaster und Fliesen nehmen ihre Farben aus Bildern, die schon gedämpft sind; die alten Mauern werden wie die Quader erst
    /// beim Zeigen gedämpft.
    /// </summary>
    public static bool KeepsColor(int tile) => Local(tile) is >= 0 and < TileCracked;

    /// <summary>
    /// Wie der Flächenbau die Kachel wenden darf (<see cref="Meshing.TextureAtlas.Orientation"/>): Mauern, Pflaster und Fliesen wechseln nur das Bild (4),
    /// der alte polierte Stein wie der neue.
    /// </summary>
    public static int? Turns(int tile) => Local(tile) switch
    {
        < 0 or >= TileCount => null,
        >= TileAgedPolished and var k => Meshing.TextureAtlas.Orientation(Masonry.PolishedTile((k - TileAgedPolished) / Looks)),
        _ => 4,
    };
}
