using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln der Gruppe „Ausführungen“ (gemalt in <c>TextureAtlas.Variants.cs</c>). Alles zeigt im Inventar seinen Körper, Symbole braucht es keine. Neues nur hinten anfügen.</summary>
public static class VariantTiles
{
    // Töpfe und Kannen
    public const int Copper = 0, Tinned = 1, CastIron = 2, Steel = 3, Bakelite = 4, Zinc = 5, Spray = 6, SprayTank = 7;

    // Lager
    public const int Terracotta = 8, TerraBand = 9, Pitch = 10, ChestWood = 11, IronBand = 12, DrawerFront = 13, CabinetWood = 14, Brass = 15, LockerPaint = 16, LockerVent = 17;

    // Wärme
    public const int HeaterShell = 18, HeaterCoil = 19, HeaterCoilLit = 20, Coals = 21, CoalsLit = 22;

    // Möbel
    public const int StoolHide = 23, RockerWood = 24, RockerCane = 25, BarVinyl = 26, BeanCloth = 27, BeanSeam = 28, GlassTop = 29, Bronze = 30;

    // Pumpe, Thermometer, Wetterfahne
    public const int PumpPaint = 31, ThermoScale = 32, ThermoRed = 33, Gilt = 34;

    // Ruten und Taschen
    public const int Glassfibre = 35, Carbon = 36, Duffel = 37, ToolCanvas = 38, CourierHide = 39, Willow = 40;

    public const int Count = 41;

    public static int Tile(int k) => BlockRegistry.TileVariants0 + k;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileVariants0 && tile < BlockRegistry.TileVariants0 + Count;

    /// <summary>Kacheln, die selbst leuchten.</summary>
    public static bool Glows(int tile) => tile - BlockRegistry.TileVariants0 is HeaterCoilLit or CoalsLit;
}
