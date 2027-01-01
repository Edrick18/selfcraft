using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Modes;

/// <summary>
/// Blöcke des Pakets Modes: Lava (Quelle und sieben Fließstufen), Wasser der heißen Quellen, Sinter und Bakterienmatte an ihrem Rand und der
/// Blitzableiter. Die Kennungen hängen nur an <see cref="ContentId.Modes"/> und stehen schon, während die Blockliste entsteht.
/// </summary>
public static class ModeBlocks
{
    private const ushort First = (ushort)(BlockIds.ContentFrom + (int)ContentId.Modes * ContentPacks.BlocksPerPack);

    public const ushort Lava = First;
    public const int LavaLevels = 7;
    public const ushort LavaFlow1 = (ushort)(First + 1); // Stufe 1 bis LavaLevels
    public const ushort HotWater = (ushort)(First + 8);
    public const ushort Sinter = (ushort)(First + 9);
    public const ushort Mat = (ushort)(First + 10);
    public const ushort Rod = (ushort)(First + 11);

    public const int TileCount = 8;
    private const int TileLava = 0, TileHot = 1, TileSinter = 2, TileMat = 3, TileCopper = 4;
    internal const int TilePoleRed = 5, TilePoleWhite = 6, TilePoleIcon = 7; // Fluchtstab (BuildTools/PoleItems.cs)

    private static readonly Lazy<byte[]> PoleIcon = new(() => TextureAtlas.ToolIconRgba(PoleItems.Pole, 0));

    public static bool IsLava(ushort id) => id >= Lava && id <= Lava + LavaLevels;

    /// <summary>0 = Quelle, 1 bis 7 = geflossen, -1 = keine Lava.</summary>
    public static int LavaLevel(ushort id) => IsLava(id) ? id - Lava : -1;

    public static ushort LavaOfLevel(int level) => (ushort)(Lava + System.Math.Clamp(level, 0, LavaLevels));

    /// <summary>Höhe der Oberfläche im Block, in Pixeln.</summary>
    public static int LavaHeight(ushort id) => 14 - LavaLevel(id) * 7 / 4;

    public static bool IsHotWater(ushort id) => id == HotWater;

    /// <summary>
    /// Die eine Stelle, an der Lava und heiße Quellen Wärme abgeben: Sie zählen wie ein Feuer in der Nähe (GameServer.Life.cs, <c>UpdateFelt</c>).
    /// </summary>
    public static bool IsGeothermalHeat(ushort id) => IsLava(id) || IsHotWater(id);

    /// <summary>Gibt es nicht als Gegenstand: Lava und das Wasser der Quellen stehen nur in der Welt.</summary>
    public static bool OnlyInWorld(ushort id) => IsLava(id) || IsHotWater(id);

    public static IEnumerable<BlockDef> Blocks(int firstTile)
    {
        for (int level = 0; level <= LavaLevels; level++)
        {
            ushort id = LavaOfLevel(level);
            yield return new BlockDef(id, level == 0 ? "lava" : "lava_flow_" + level, "Lava", RenderKind.Lava, false, -1, BlockIds.Air,
                firstTile + TileLava, firstTile + TileLava, firstTile + TileLava)
            { LightEmission = 13, Replaceable = true, Box = (0, 0, 0, 16, (byte)LavaHeight(id), 16) };
        }
        yield return new BlockDef(HotWater, "hot_spring_water", "Thermalwasser", RenderKind.Liquid, false, -1, BlockIds.Air,
            firstTile + TileHot, firstTile + TileHot, firstTile + TileHot)
        { LightOpacity = BlockDef.WaterOpacity };
        yield return new BlockDef(Sinter, "sinter", "Kieselsinter", RenderKind.Opaque, true, 1.4f, Sinter,
            firstTile + TileSinter, firstTile + TileSinter, firstTile + TileSinter)
        { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = BlockRegistry.RockTier };
        yield return new BlockDef(Mat, "bacterial_mat", "Bakterienmatte", RenderKind.Opaque, true, 0.6f, Mat,
            firstTile + TileMat, firstTile + TileMat, firstTile + TileMat)
        { Material = BlockMaterial.Soil };
        yield return new BlockDef(Rod, "lightning_rod", "Blitzableiter", RenderKind.Model, true, 1.2f, Rod,
            firstTile + TileCopper, firstTile + TileCopper, firstTile + TileCopper)
        { Material = BlockMaterial.Stone, NeedsSupport = true, Box = (6, 0, 6, 10, 16, 10) };
    }

    public static IReadOnlyList<ModelBox>? Model(ushort id, int firstTile)
    {
        if (id != Rod) return null;
        int copper = firstTile + TileCopper;
        return
        [
            new(5, 0, 5, 11, 2, 11, copper), // Fuß
            new(7, 2, 7, 9, 14, 9, copper),  // Stange
            new(6, 11, 6, 10, 12, 10, copper),
            new(7.5f, 14, 7.5f, 8.5f, 16, 8.5f, copper), // Spitze
        ];
    }

    // ---------------- Kacheln ----------------

    private static double Noise(int seed, int x, int y, int cell) => Hashing.Unit(9100 + seed, x / cell, 0, y / cell);

    /// <summary>Weiches Rauschen, das sich mit der Kachel wiederholt, damit zwischen zwei Blöcken keine Kante bleibt.</summary>
    private static double Soft(int seed, int x, int y, int cell)
    {
        int period = TextureAtlas.TileSize / cell, x0 = x / cell, y0 = y / cell;
        double tx = Ease(x % cell / (double)cell), ty = Ease(y % cell / (double)cell);
        double At(int i, int j) => Hashing.Unit(9100 + seed, i % period, 0, j % period);
        double top = At(x0, y0) + (At(x0 + 1, y0) - At(x0, y0)) * tx, bottom = At(x0, y0 + 1) + (At(x0 + 1, y0 + 1) - At(x0, y0 + 1)) * tx;
        return top + (bottom - top) * ty;

        static double Ease(double t) => t * t * (3 - 2 * t);
    }

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        double fine = Noise(index, x, y, 2), coarse = Noise(index + 20, x, y, 6);
        switch (index)
        {
            case TileLava: // dunkle Schollen, dazwischen glühende Risse
            {
                double crack = System.Math.Abs(0.65 * Soft(40, x, y, 8) + 0.35 * Soft(41, x, y, 4) - 0.5), heat = Soft(42, x, y, 16);
                if (crack < 0.03) return Rgb(255, 195 + fine * 40, 55 + fine * 40);
                if (crack < 0.075) return Rgb(225 + fine * 25, 95 + fine * 35, 12);
                return Rgb(105 + heat * 75 + fine * 16, 28 + heat * 22 + fine * 12, 8);
            }
            case TileHot:
                return Rgb(70 + fine * 12, 168 + coarse * 18, 174 + fine * 16);
            case TileSinter: // helle Krusten mit Ringen
            {
                double band = (y + coarse * 9) % 7 < 2 ? -18 : 0;
                return Rgb(206 + fine * 24 + band, 196 + fine * 22 + band, 172 + fine * 20 + band);
            }
            case TileMat: // orange, braun und oliv gefleckt
                return coarse < 0.35 ? Rgb(196 + fine * 30, 104 + fine * 26, 36)
                    : coarse < 0.7 ? Rgb(168 + fine * 28, 140 + fine * 22, 44)
                    : Rgb(96 + fine * 20, 108 + fine * 22, 50);
            case TilePoleRed: // Lack mit ein paar Kratzern
                return fine > 0.93 ? Rgb(172, 58, 48) : Rgb(188 + fine * 20, 38 + fine * 12, 30 + coarse * 10);
            case TilePoleWhite:
                return fine > 0.94 ? Rgb(210, 205, 192) : Rgb(226 + fine * 16, 224 + fine * 14, 214 + coarse * 14);
            case TilePoleIcon:
            {
                int at = (y * TextureAtlas.TileSize + x) * 4;
                var rgba = PoleIcon.Value;
                return (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]);
            }
            default: // Kupfer mit etwas Grünspan
                return coarse > 0.82 ? Rgb(92 + fine * 20, 150 + fine * 20, 130)
                    : Rgb(176 + fine * 34, 96 + fine * 24, 58 + fine * 16);
        }
    }

    private static (byte, byte, byte, byte) Rgb(double r, double g, double b) =>
        ((byte)System.Math.Clamp(r, 0, 255), (byte)System.Math.Clamp(g, 0, 255), (byte)System.Math.Clamp(b, 0, 255), 255);

    // ---------------- Rezept ----------------

    /// <summary>Vintage Story nimmt drei Kupferstäbe übereinander; hier sind es drei Kupferbarren (ein Stab ist dort ein Barren).</summary>
    public static IEnumerable<Recipe> Recipes(int first)
    {
        yield return new Recipe(first, new ItemStack(Rod, 1), [ItemIds.CopperIngot, ItemIds.CopperIngot, ItemIds.CopperIngot]) { Shape = "#/#/#" };
    }
}
