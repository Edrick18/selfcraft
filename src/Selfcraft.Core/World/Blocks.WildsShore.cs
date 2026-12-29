namespace Selfcraft.Core.World;

// Wildnis, Gruppe Ufer: Blöcke an Ufern und auf dem Wasser
public static partial class BlockIds
{
    /// <summary>Zahl der Blöcke dieser Gruppe; Kennungen ab <see cref="ShoreFrom"/>.</summary>
    public const int ShoreCount = 7;

    /// <summary>
    /// Rohrkolben und Schilf, je am Ufer und im flachen Wasser. Die im Wasser stehen als Block über dem Wasserspiegel, ihr Modell reicht
    /// einen Block tiefer bis auf den Grund: so bleibt der Wasserblock darunter heil, und die Wasserregeln merken nichts davon.
    /// </summary>
    public const ushort Cattail = ShoreFrom, CattailInWater = ShoreFrom + 1, Reed = ShoreFrom + 2, ReedInWater = ShoreFrom + 3;

    /// <summary>Seerosenblätter, dieselben mit Blüte, und Laichkraut (schwimmende Blätter, darunter Stängel bis zum Grund).</summary>
    public const ushort WaterLily = ShoreFrom + 4, WaterLilyBloom = ShoreFrom + 5, Pondweed = ShoreFrom + 6;

    /// <summary>Rohrkolben oder Schilf, am Ufer oder im Wasser, auch die Stoppeln?</summary>
    public static bool IsReed(ushort id) => id >= Cattail && id <= ReedInWater || WildStuffs.IsCutCattail(id);

    /// <summary>Nur in der Welt, nicht als Gegenstand zu bekommen.</summary>
    private static bool ShoreOnly(ushort id) => true;
}

public static partial class BlockRegistry
{
    /// <summary>Zahl der Kacheln dieser Gruppe ab <see cref="TileShore0"/>, gemalt in <c>TextureAtlas.WildsShore.cs</c>.</summary>
    public const int ShoreTiles = 13;

    private static IEnumerable<BlockDef> ShoreBlocks()
    {
        // Wie in Vintage Story gibt jede Pflanze beim Schneiden einen Halm für Körbe, Matten und Seile (Items/BlockDrops.cs)
        (string Key, string Name)[] reeds = [("cattail", "Rohrkolben"), ("cattail_water", "Rohrkolben"), ("reed", "Schilf"), ("reed_water", "Schilf")];
        for (int i = 0; i < reeds.Length; i++)
        {
            int tile = TileShore0 + (i < 2 ? ShoreParts.CattailLeaf : ShoreParts.ReedLeaf);
            yield return new BlockDef((ushort)(BlockIds.Cattail + i), reeds[i].Key, reeds[i].Name, RenderKind.Model, false, 0.5f, BlockIds.Air, tile, tile, tile)
                { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        }
        (string Key, string Name, int Tile)[] floating = [("water_lily", "Seerose", ShoreParts.Pads0), ("water_lily_bloom", "Blühende Seerose", ShoreParts.Pads0),
            ("pondweed", "Laichkraut", ShoreParts.WeedPads)];
        for (int i = 0; i < floating.Length; i++)
        {
            int tile = TileShore0 + floating[i].Tile;
            yield return new BlockDef((ushort)(BlockIds.WaterLily + i), floating[i].Key, floating[i].Name, RenderKind.Model, false, 0.05f, (ushort)(BlockIds.WaterLily + i), tile, tile, tile)
                { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant, Box = (0, 0, 0, 16, 1, 16) };
        }
    }
}

/// <summary>Kacheln der Uferpflanzen, relativ zu <see cref="BlockRegistry.TileShore0"/>.</summary>
public static class ShoreParts
{
    public const int Stalk = 0, CattailLeaf = 1, Spike = 2, ReedLeaf = 3, Plume = 4, Pads0 = 5, PadLayouts = 3, PetalWhite = 8, PetalPink = 9, Stamen = 10,
        WeedPads = 11, WeedStems = 12;
}
