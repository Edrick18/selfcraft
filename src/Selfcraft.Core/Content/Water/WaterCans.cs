using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Water (4): die Gießkanne (Eimerwasser und das Wild an den Feldern sind schon da). Aus Ton geformt und gebrannt; eine Füllung reicht wie in
/// Vintage Story 32 Sekunden.
/// </summary>
public static class WaterCans
{
    private const ushort First = (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Water * ContentPacks.ItemsPerPack);

    public const ushort Raw = First, Empty = First + 1, Full = First + 2;

    /// <summary>Inhalt in Zehntelsekunden Gießen; <see cref="ItemStack.Data"/> der gefüllten Kanne.</summary>
    public const int FullTenths = 320;

    public static bool Is(ushort id) => id is Raw or Empty or Full;

    /// <summary>Was selbst auf den Rechtsklick hört, geht dem Gießen vor (Vintage Story: erst der Block, dann das Ding in der Hand).</summary>
    public static bool Yields(ushort block) => BlockRegistry.Get(block).Interactable || GroundPiles.IsPlace(block)
        || block is BlockIds.BerryBushRipe or BlockIds.GrapeVineRipe;

    public static (int Spots, int PerSpot)? GroundLayout(ushort item) => Is(item) ? (1, 1) : null;

    public static ushort Fired(ushort item) => item == Raw ? Empty : (ushort)0;

    /// <summary>Gestalt aus dem Werkstück, wie anderes Tongeschirr.</summary>
    public static ushort RawWare(ushort item) => Is(item) ? Raw : (ushort)0;

    public static ItemStack Filled(ItemStack can = default) => Clays.Like(can, new ItemStack(Full, 1, FullTenths));

    /// <summary>Die Kanne nach so viel Gießen: mit Rest, sonst leer.</summary>
    public static ItemStack Poured(ItemStack can, int tenths) =>
        can.Data > tenths ? can with { Data = can.Data - tenths } : Clays.Like(can, new ItemStack(Empty, 1));

    /// <summary>„Gießkanne mit Wasser (noch 12 s)“; null für alles andere.</summary>
    public static string? Describe(ItemStack s) => s.Id == Full ? $"{ItemRegistry.Get(Full).Name} (noch {(s.Data + 9) / 10} s)" : null;
}
