using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Chemistry;

/// <summary>Die Blöcke des Pakets: Borax und Alaun im Gestein und ihre losen Brocken darüber.</summary>
public static class ChemistryBlocks
{
    public const ushort From = BlockIds.ContentFrom + (int)ContentId.Chemistry * ContentPacks.BlocksPerPack;

    public const ushort BoraxOre = From, AlumOre = From + 1, LooseBorax = From + 2, LooseAlum = From + 3;

    public static bool IsLoose(ushort id) => id is LooseBorax or LooseAlum;
}

/// <summary>
/// Kennungen, Flüssigkeiten, Fass- und Mühlenrezepte des Pakets Chemistry. Mengen und Zeiten sind die von Vintage Story 1.22.7
/// (<c>recipes/barrel</c>, <c>recipes/cooking</c>): Unser Rohfell entspricht dort der kleinen Haut, sie gibt ein Leder.
/// </summary>
public static class ChemistryItems
{
    public const ushort From = ItemIds.SecondRowFrom + (int)ContentId.Chemistry * ContentPacks.ItemsPerPack;

    public const ushort SturdyLeather = From, ChromeHide = From + 1, SaltedHide = From + 2, OiledHide = From + 3, Pelt = From + 4,
        SulfurPowder = From + 5, CrushedChromite = From + 6, Borax = From + 7, BoraxPowder = From + 8, Alum = From + 9, CrushedAlum = From + 10,
        SturdySaddlebags = From + 11;

    /// <summary>Flüssigkeiten in Litern (nur im Fass, Kochtopf und Eimer) und ihre Eimer, in derselben Reihenfolge.</summary>
    public const ushort AcidLiquid = From + 20, ChromiumLiquid = From + 21, BoraxLiquid = From + 22, AlumLiquid = From + 23;

    public const ushort BucketAcid = From + 30, BucketChromium = From + 31, BucketBorax = From + 32, BucketAlum = From + 33;

    private static readonly (ushort Liquid, ushort Bucket, string Key, string Name)[] Fluids =
    [
        (AcidLiquid, BucketAcid, "sulfuric_acid", "Schwefelsäure"),
        (ChromiumLiquid, BucketChromium, "chromium_sulfate", "Chromsulfat"),
        (BoraxLiquid, BucketBorax, "borax_solution", "Boraxlösung"),
        (AlumLiquid, BucketAlum, "alum_solution", "Alaunlösung"),
    ];

    public static int FluidCount => Fluids.Length;

    public static bool IsLiquid(ushort id) => id is >= AcidLiquid and < AcidLiquid + 4;

    public static bool IsBucket(ushort id) => id is >= BucketAcid and < BucketAcid + 4;

    /// <summary>Nummer der Flüssigkeit (0–3), zu der dieser Liter oder Eimer gehört, −1 für alles andere.</summary>
    public static int FluidOf(ushort id) => IsLiquid(id) ? id - AcidLiquid : IsBucket(id) ? id - BucketAcid : -1;

    /// <summary>Was in diesem Eimer ist (0 = kein Eimer dieses Pakets).</summary>
    public static ushort LiquidOf(ushort bucket) => IsBucket(bucket) ? (ushort)(AcidLiquid + (bucket - BucketAcid)) : (ushort)0;

    /// <summary>Der Eimer zu dieser Flüssigkeit (0 = keine Flüssigkeit dieses Pakets).</summary>
    public static ushort BucketOf(ushort liquid) => IsLiquid(liquid) ? (ushort)(BucketAcid + (liquid - AcidLiquid)) : (ushort)0;

    public static string? LiquidName(ushort liquid) => IsLiquid(liquid) ? Fluids[liquid - AcidLiquid].Name : null;

    public static IEnumerable<ItemDef> Defs(Func<int, int> tile) =>
    [
        new(SturdyLeather, "sturdy_leather", "Robustes Leder", tile(ChemistryTiles.SturdyLeather)),
        new(ChromeHide, "chrome_hide", "Chromgegerbte Haut", tile(ChemistryTiles.ChromeHide)),
        new(SaltedHide, "salted_hide", "Gesalzenes Rohfell", tile(ChemistryTiles.SaltedFur)),
        new(OiledHide, "oiled_hide", "Gefettetes Rohfell", tile(ChemistryTiles.OiledFur)),
        new(Pelt, "pelt", "Pelz", tile(ChemistryTiles.PeltFur)),
        new(SulfurPowder, "sulfur_powder", "Schwefelpulver", tile(ChemistryTiles.SulfurPowder)),
        new(CrushedChromite, "crushed_chromite", "Zerstoßenes Chromit", tile(ChemistryTiles.CrushedChromite)),
        new(Borax, "borax", "Boraxbrocken", tile(ChemistryTiles.BoraxLump)),
        new(BoraxPowder, "borax_powder", "Boraxpulver", tile(ChemistryTiles.BoraxPowder)),
        new(Alum, "alum", "Alaunbrocken", tile(ChemistryTiles.AlumLump)),
        new(CrushedAlum, "crushed_alum", "Zerstoßener Alaun", tile(ChemistryTiles.CrushedAlum)),
        new(SturdySaddlebags, "sturdy_saddlebags", "Feste Satteltaschen", tile(ChemistryTiles.SturdyLeather)),
        .. Fluids.Select((f, i) => new ItemDef(f.Liquid, f.Key, f.Name + " (Liter)", tile(ChemistryTiles.Surface0 + i))),
        .. Fluids.Select((f, i) => new ItemDef(f.Bucket, "bucket_" + f.Key, "Eimer mit " + f.Name, tile(ChemistryTiles.Surface0 + i))),
    ];

    // ---------------- Fass ----------------

    /// <summary>Je Haut so viele Liter in Kalk oder Borax; so lange weicht sie in der Boraxlösung.</summary>
    public const int SoakLitersPerHide = 2;

    public const double BoraxHours = 18;

    /// <summary>Für so viele Liter Lösung braucht es eine Handvoll: 2 Boraxpulver oder 1 zerstoßenen Alaun.</summary>
    public const int LitersPerBatch = 5, BoraxPerBatch = 2, AlumPerBatch = 1;

    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.WaterLiquid, BoraxPowder, BoraxPerBatch, BoraxLiquid, 0, 1, LitersPerBatch),
        new(ItemIds.WaterLiquid, CrushedAlum, AlumPerBatch, AlumLiquid, 0, 1, LitersPerBatch),
        // Borax löst die Haare wie Kalk, aus der Lösung kommt dieselbe geweichte Haut; gesalzene Häute gehen ebenso in beide Bäder
        new(BoraxLiquid, ItemIds.Hide, 1, 0, ItemIds.SoakedHide, 1, SoakLitersPerHide, BoraxHours),
        new(BoraxLiquid, SaltedHide, 1, 0, ItemIds.SoakedHide, 1, SoakLitersPerHide, BoraxHours),
        new(ItemIds.LimeWater, SaltedHide, 1, 0, ItemIds.SoakedHide, 1, Tanning.LitersPerHide, Tanning.LimeHours),
        // Alaun beizt Leinen wie die schwache Brühe (Vintage Story)
        new(AlumLiquid, ItemIds.Linen, 1, 0, ItemIds.MordantLinen, 1, DyeItems.LitersPerLinen, DyeItems.Hours),
    ];

    // ---------------- Mühle und Pochwerk ----------------

    public const int PowderPerLump = 2;

    /// <summary>
    /// Die Mühle mahlt Schwefel und Borax (das Pochwerk übernimmt das von selbst), Alaun und Chromit zerstößt nur das Pochwerk
    /// (dort der Brecher, der in Vintage Story ebenfalls Kraft braucht).
    /// </summary>
    public static IEnumerable<MachineRecipe> MachineRecipes() =>
    [
        new(ContainerKind.Mill, ItemIds.Sulfur, SulfurPowder, PowderPerLump, 4),
        new(ContainerKind.Mill, Borax, BoraxPowder, PowderPerLump, 4),
        new(ContainerKind.StampMill, Alum, CrushedAlum, 1, Draft.StampSeconds),
        new(ContainerKind.StampMill, ItemIds.Chromite, CrushedChromite, 1, Draft.StampSeconds),
    ];

    // ---------------- Kochtopf im Lexikon ----------------

    public static IEnumerable<ProcessRecipe> Processes()
    {
        string Pot(string what) => $"Kochtopf ins Feld „Garen“ stellen, {what}. Kocht ab {Cooking.PotMinTemperature:0} °C, der Topf bleibt.";
        yield return new ProcessRecipe(ContainerKind.Campfire, ItemIds.Saltpeter, BucketAcid, 1, 1, ItemIds.CookingPot,
            Pot("einen Eimer Wasser, Salpeter und Schwefelpulver dazu: je Liter ein Salpeter und zwei Schwefelpulver. Die Säure braucht ein Gefäß, "
                + "also einen zweiten, leeren Eimer, wenn im Wassereimer etwas übrig bleibt"), SulfurPowder, 2);
        yield return new ProcessRecipe(ContainerKind.Campfire, CrushedChromite, BucketChromium, 2, 1, ItemIds.CookingPot,
            Pot("Schwefelsäure und zerstoßenes Chromit dazu: aus 2 l Säure und zwei Chromit wird 1 l Chromsulfat"), BucketAcid, 1);
        yield return new ProcessRecipe(ContainerKind.Campfire, ItemIds.ScrapedHide, ChromeHide, 1, 1, ItemIds.CookingPot,
            Pot("geschabte Häute und einen Eimer Chromsulfat dazu: je Haut ein Liter"), BucketChromium, 1);
        yield return new ProcessRecipe(ContainerKind.Campfire, ChromeHide, SturdyLeather, 1, 1, ItemIds.CookingPot,
            Pot("chromgegerbte Häute und je Haut ein Bienenwachs dazu"), ItemIds.Beeswax, 1);
    }

    /// <summary>
    /// Flüssigkeiten und Eimer stehen nicht in der Liste; ihre Lexikonseite ist die des nächsten Dings, das man damit macht. 0 für alles andere.
    /// </summary>
    public static ushort Redirect(ushort id) => FluidOf(id) switch
    {
        0 or 1 => SturdyLeather,
        2 => BoraxPowder,
        3 => CrushedAlum,
        _ => 0,
    };
}
