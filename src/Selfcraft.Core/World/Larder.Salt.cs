using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

// Salz und Pökeln: Regeln und Zahlen (vorläufig, Entwurf von Claude)
public static partial class Larder
{
    // ---------------- Blöcke ----------------

    /// <summary>Steinsalz, dann die Siedepfannen (je zwei Zustände: kalt, siedend).</summary>
    public const ushort RockSalt = SaltBlocks, CopperPan = SaltBlocks + 2, BronzePan = SaltBlocks + 4;

    // Oberflächen (0–19)
    public const int TileRockSalt = SaltTiles, TileSalt = SaltTiles + 1, TileSaltLump = SaltTiles + 2, TileBrine = SaltTiles + 3, TileSeaWater = SaltTiles + 4,
        TilePanCopper = SaltTiles + 5, TilePanBronze = SaltTiles + 6, TilePanSoot = SaltTiles + 7, TileCrust = SaltTiles + 8,
        TileCuredMeat = SaltTiles + 9, TileCuredFat = SaltTiles + 10, TileCuredFish = SaltTiles + 11, TilePickles = SaltTiles + 12, TileKraut = SaltTiles + 13,
        TileBarrelInside = SaltTiles + 14, TileMeatTopping = SaltTiles + 15, TileRawInTub = SaltTiles + 16;

    /// <summary>Steinsalz von oben: eine Schicht in der Fläche, ohne die Bänder der Seiten.</summary>
    public const int TileRockSaltTop = SaltTiles + 17;

    /// <summary>Steinsalz hat wie anderes Gestein zwei Abwandlungen, sonst sähe man im Lager das Muster.</summary>
    public const int TileRockSaltVariants = SaltTiles + 18;

    public static bool IsRockSaltTile(int tile) => tile == TileOf(TileRockSalt);

    /// <summary>Wie Steinsalz gewendet werden darf (<see cref="Meshing.TextureAtlas.Orientation"/>): an den Seiten geschichtet, oben beliebig.</summary>
    public static int? RockSaltTurns(int tile) => IsRockSaltTile(tile) ? 3 : tile == TileOf(TileRockSaltTop) ? 2 : null;

    public static int RockSaltVariant(int variant) => TileOf(TileRockSaltVariants + variant - 1);

    /// <summary>Spitzhacke für Steinsalz (Kupfer wie das Gestein ringsum); es ist weicher als jeder Fels.</summary>
    public const int RockSaltTier = 2;

    /// <summary>Brocken je Block (im Mittel, mit Streuung) und Salz je Brocken in der Mühle, dort so viele Sekunden je Brocken.</summary>
    public const double LumpsPerBlock = 2.5, LumpsSpread = 0.5;
    public const int SaltPerLump = 2, GrindSeconds = 4;

    // ---------------- Siedepfanne ----------------

    /// <summary>Felder der Siedepfanne: Meerwasser (Liter) und das Salz am Boden; ein Fenster hat sie nicht.</summary>
    public const int PanWaterSlot = 0, PanSaltSlot = 1, PanSlots = 2;

    /// <summary>Liter in der Pfanne aus Kupfer und aus Bronze, Salz je Liter Meerwasser: Ein Eimer gibt so viel wie ein Block Steinsalz.</summary>
    public const int CopperPanLiters = 20, BronzePanLiters = 30;
    public const double SaltPerLiter = 0.5;

    /// <summary>So viele Sekunden braucht ein Liter über dem Feuer; mit so viel Salz am Boden siedet sie nicht weiter.</summary>
    public const double BoilSeconds = 5;
    public const int PanSaltMost = 30;

    /// <summary>Höhe der Pfanne in Pixeln.</summary>
    public const int PanHeight = 5;

    public static bool IsSaltPan(ushort id) => Modern.ItemOf(id) is CopperPan or BronzePan;

    public static int PanLiters(ushort pan) => Modern.ItemOf(pan) == BronzePan ? BronzePanLiters : CopperPanLiters;

    /// <summary>
    /// Ein Eimer Wasser aus dem Meer trägt eine 1 in <see cref="ItemStack.Extra"/>. Überall sonst ist es Wasser wie jedes andere; nur die Siedepfanne
    /// sieht nach.
    /// </summary>
    public static bool IsSeaWater(ItemStack bucket) => bucket.Id == ItemIds.BucketWater && bucket.Extra == 1;

    /// <summary>Eimer mit so vielen Litern Meerwasser (0: leerer Eimer).</summary>
    public static ItemStack SeaBucket(int liters) => liters <= 0 ? Barrels.Bucket(0, 0) : Barrels.Bucket(ItemIds.WaterLiquid, liters) with { Extra = 1 };

    private static ModernKind[] SaltKinds =>
    [
        new(RockSalt, "rock_salt", "Steinsalz")
        {
            Render = RenderKind.Opaque, Hardness = 1.4f, Interactable = false, Tile = TileRockSalt,
            Tune = (d, _) => d with { NeedsTool = true, MinTier = RockSaltTier, Drop = BlockIds.Air, TileTop = TileOf(TileRockSaltTop), TileBottom = TileOf(TileRockSaltTop) }, // was es gibt, steht in BlockDrops
        },
        Pan(CopperPan, "copper_salt_pan", "Siedepfanne aus Kupfer", TilePanCopper),
        Pan(BronzePan, "bronze_salt_pan", "Siedepfanne aus Bronze", TilePanBronze),
    ];

    private static ModernKind Pan(ushort first, string key, string name, int tile) => new(first, key, name)
    {
        HasOn = true, OnName = name + " (siedet)", Container = ContainerKind.SaltPan, Hardness = 1.2f, Tile = tile, Box = _ => (0, 0, 0, 16, PanHeight, 16),
    };

    private static string? SaltInfo(IBlockAccess world, BlockPos pos, ushort id) => null;

    /// <summary>
    /// Was beim Anschauen von Siedepfanne, Fass, Tank und Gefriertruhe unter dem Namen steht: „12 l Meerwasser, 3 Salz“, „Pökelfleisch, noch 2 Tage“, „Lake 20 l“.
    /// <paramref name="shown"/> ist, was der Server von ihrem Inhalt meldet; ohne Meldung sind sie leer.
    /// </summary>
    public static string? ContentText(ushort block, IReadOnlyList<ItemStack>? shown) =>
        IsSaltPan(block) ? PanLine(shown) : block == BlockIds.Barrel ? BarrelLine(shown) : Icebox.ContentText(block, shown) ?? Hives.ContentText(block, shown) ?? Stainless.ContentText(block, shown);

    private static string PanLine(IReadOnlyList<ItemStack>? shown)
    {
        int water = shown is { Count: PanSlots } ? shown[PanWaterSlot].Count : 0, salt = shown is { Count: PanSlots } ? shown[PanSaltSlot].Count : 0;
        string left = salt > 0 ? $"{salt} Salz" : "";
        return water == 0 ? salt > 0 ? left : "Leer" : $"{water} l Meerwasser{(salt > 0 ? ", " + left : "")}";
    }
}
