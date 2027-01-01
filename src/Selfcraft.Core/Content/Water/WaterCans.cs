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

    // Die späteren Kannen (Content/Variants): je eine leere und dahinter ihre gefüllte

    public static bool IsEmpty(ushort id) => id is Empty or VariantIds.CopperCan or VariantIds.TinCan or VariantIds.Sprayer;

    public static bool IsFull(ushort id) => id is Full or VariantIds.CopperCanFull or VariantIds.TinCanFull or VariantIds.SprayerFull;

    /// <summary>Eine gebrannte Kanne, leer oder voll.</summary>
    public static bool Holds(ushort id) => IsEmpty(id) || IsFull(id);

    public static ushort EmptyOf(ushort id) => IsFull(id) ? (ushort)(id - 1) : id;

    public static ushort FullOf(ushort id) => IsEmpty(id) ? (ushort)(id + 1) : id;

    /// <summary>So lange reicht die Füllung dieser Kanne (Zehntelsekunden).</summary>
    public static int Capacity(ushort id) => EmptyOf(id) switch { VariantIds.CopperCan => 480, VariantIds.TinCan => 640, VariantIds.Sprayer => 800, _ => FullTenths };

    /// <summary>So schnell werden die Felder neben dem gegossenen nass, als Anteil davon: die vier daneben und die vier an den Ecken.</summary>
    public static (double Beside, double Corner) Spread(ushort id) => EmptyOf(id) switch
    {
        VariantIds.CopperCan => (0.5, 0),
        VariantIds.TinCan => (0.5, 0.5), // breite Brause
        VariantIds.Sprayer => (1, 1),    // feiner Nebel über drei mal drei Felder
        _ => (1 / 3.0, 0),
    };

    /// <summary>Kann man hier noch Wasser nachfüllen?</summary>
    public static bool HasRoom(ItemStack can) => IsEmpty(can.Id) || IsFull(can.Id) && can.Data < Capacity(can.Id);

    /// <summary>Was selbst auf den Rechtsklick hört, geht dem Gießen vor (Vintage Story: erst der Block, dann das Ding in der Hand).</summary>
    public static bool Yields(ushort block) => BlockRegistry.Get(block).Interactable || GroundPiles.IsPlace(block)
        || block is BlockIds.BerryBushRipe or BlockIds.GrapeVineRipe;

    public static (int Spots, int PerSpot)? GroundLayout(ushort item) => Is(item) ? (1, 1) : null;

    public static ushort Fired(ushort item) => item == Raw ? Empty : (ushort)0;

    /// <summary>Gestalt aus dem Werkstück, wie anderes Tongeschirr.</summary>
    public static ushort RawWare(ushort item) => Is(item) ? Raw : (ushort)0;

    public static ItemStack Filled(ItemStack can = default) => can.Id == 0 || can.Id is Empty or Full ? Clays.Like(can, new ItemStack(Full, 1, FullTenths)) : new ItemStack(FullOf(can.Id), 1, Capacity(can.Id));

    /// <summary>Die Kanne nach so viel Gießen: mit Rest, sonst leer.</summary>
    public static ItemStack Poured(ItemStack can, int tenths) =>
        can.Data > tenths ? can with { Data = can.Data - tenths } : can.Id == Full ? Clays.Like(can, new ItemStack(Empty, 1)) : new ItemStack(EmptyOf(can.Id), 1);

    /// <summary>„Gießkanne mit Wasser (noch 12 s)“; null für alles andere.</summary>
    public static string? Describe(ItemStack s) => IsFull(s.Id) ? $"{ItemRegistry.Get(s.Id).Name} (noch {(s.Data + 9) / 10} s)" : null;
}
