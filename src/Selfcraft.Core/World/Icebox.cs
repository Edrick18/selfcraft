using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Eistruhe (vier Richtungen).</summary>
    public const ushort IceChest = IceFrom;

    /// <summary>Eisschrank, zwei Blöcke hoch: unten die Tür für die Vorräte (vier Richtungen), oben (+4) das Eisfach. Der Inhalt gehört zur unteren Hälfte.</summary>
    public const ushort IceCabinet = IceFrom + 8, IceCabinetTop = IceCabinet + 4, IceCabinetEnd = IceCabinet + 8;
}

/// <summary>
/// Was alle von einem Möbel mit Eis sehen: ob es offen steht, wie warm es darin ist (ganze Grad), welches Eis darin liegt, wie hoch, und wie lange es noch
/// reicht.
/// </summary>
/// <param name="Kind"><see cref="Icebox.HasLumps"/> und <see cref="Icebox.HasSnow"/>, 0: kein Eis.</param>
/// <param name="Fill">Füllstand von 0 bis <see cref="Icebox.FillSteps"/>.</param>
/// <param name="Hours">Spielstunden, wie <see cref="Icebox.Shown"/> sie rundet.</param>
public readonly record struct IceView(bool Open, int Degrees, int Kind, int Fill, int Hours)
{
    private const int Shift = 100; // damit auch Kälte eine positive Zahl ist

    public int Pack() => (Open ? 1 : 0) | (Kind & 3) << 2 | System.Math.Clamp(Fill, 0, 15) << 4 | System.Math.Clamp(Degrees + Shift, 0, 255) << 8
                         | System.Math.Clamp(Hours, 0, Icebox.Forever) << 16;

    public static IceView Unpack(int v) => new((v & 1) != 0, (v >> 8 & 255) - Shift, v >> 2 & 3, v >> 4 & 15, v >> 16 & Icebox.Forever);
}

/// <summary>
/// Gruppe „Kühlen ohne Strom“ (Wunsch des Nutzers): Eistruhe und Eisschrank, dazu der Eimer am Boden (<see cref="IceVessels"/>). Eis und Schnee
/// (<see cref="IceItems"/>) schmelzen darin langsam; solange welches da ist, bleibt der Inhalt von Truhe und Schrank kühl. Kennungen ab <see cref="BlockIds.IceFrom"/>. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class Icebox
{
    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.IceChest, "ice_chest", "Eistruhe")
        {
            Faced = true, Container = ContainerKind.IceChest, Material = BlockMaterial.Wood, Hardness = 1.5f, Tile = TileStave,
            Box = n => (n & 1) == 0 ? ((byte)0, (byte)0, (byte)1, (byte)16, (byte)ChestHeight, (byte)15) : ((byte)1, (byte)0, (byte)0, (byte)15, (byte)ChestHeight, (byte)16),
        },
        new(BlockIds.IceCabinet, "ice_cabinet", "Eisschrank")
        {
            Faced = true, Extra = BlockIds.IceCabinetEnd - BlockIds.IceCabinet, Container = ContainerKind.IceCabinet, Material = BlockMaterial.Wood, Hardness = 2, Tile = TileStave,
            Box = n => (n & 1) == 0 ? ((byte)0, (byte)0, (byte)1, (byte)16, (byte)16, (byte)16) : ((byte)0, (byte)0, (byte)0, (byte)16, (byte)16, (byte)16),
        },
        new(BlockIds.StandingBucket, "standing_bucket", "Holzeimer")
        {
            Container = ContainerKind.Bucket, Material = BlockMaterial.Wood, Hardness = 0.3f, Tile = TileStave, Box = _ => (3, 0, 3, 13, 8, 13),
            Tune = (def, _) => def with { NeedsSupport = true, Drop = BlockIds.Air }, // was herausfällt, ist der Eimer mit seinem Inhalt (GameServer.Bucket.cs)
        },
    ];

    /// <summary>
    /// Kacheln der Gruppe: Daube mit senkrechter Maserung, ihr Stirnholz, nasses Holz innen, Reifen aus geflochtener Rute, Eis, gebrochenes Eis, Schnee,
    /// Schmelzwasser, Stroh der Dämmung, verzinntes Blech, dessen Kante.
    /// </summary>
    public const int TileStave = 0, TileStaveEnd = 1, TileWet = 2, TileHoop = 3, TileIce = 4, TileIceBroken = 5, TileSnow = 6, TileWater = 7, TileStraw = 8, TileSheet = 9,
        TileSheetEdge = 10;

    internal static int Tile(int k) => Modern.Tile(ModernGroup.Ice, k);

    // ---------------- Eistruhe und Eisschrank ----------------

    /// <summary>Höhe der geschlossenen Eistruhe in Pixeln.</summary>
    public const int ChestHeight = 13;

    /// <summary>So viele Felder haben sie für Vorräte: die Eistruhe wie die Truhe, der Eisschrank über zwei Blöcke wie die Gefriertruhe. Das Eisfach ist das Feld dahinter.</summary>
    public const int ChestSlots = ContainerRules.ChestSlots, CabinetSlots = 36;

    /// <summary>
    /// So kühl ist es darin, solange Eis im Fach liegt (ist es draußen kälter, gilt das), und um so viel langsamer als an der Luft derselben Temperatur
    /// verdirbt dann das Essen. Der Kühlschrank mit Strom schafft <see cref="Farming.FridgeTemperature"/> und <see cref="Farming.FridgeFactor"/>.
    /// </summary>
    public const double ChestTemperature = 5, ChestFactor = 0.6, CabinetTemperature = 4, CabinetFactor = 0.4;

    /// <summary>
    /// So viele Spielstunden hält im Eisfach der Truhe bei <see cref="Heat.Ambient"/> ringsum ein Eisklumpen, so viele ein Schnee; im Schrank mit seinem
    /// Blech <see cref="CabinetKeeps"/>-mal so lange.
    /// </summary>
    public const double ChestIceHours = 6, ChestSnowHours = 2, CabinetKeeps = 2;

    public static bool IsChest(ushort id) => id >= BlockIds.IceChest && id < BlockIds.IceChest + 4;

    public static bool IsCabinet(ushort id) => id >= BlockIds.IceCabinet && id < BlockIds.IceCabinetEnd;

    public static bool IsCabinetTop(ushort id) => id >= BlockIds.IceCabinetTop && id < BlockIds.IceCabinetEnd;

    /// <summary>Eistruhe oder Eisschrank (jede Hälfte): ein Möbel mit Eisfach.</summary>
    public static bool Is(ushort id) => IsChest(id) || IsCabinet(id);

    public static bool Is(ContainerKind kind) => kind is ContainerKind.IceChest or ContainerKind.IceCabinet;

    /// <summary>Der Block, zu dem der Inhalt gehört: beim Eisschrank die untere Hälfte.</summary>
    public static BlockPos Foot(BlockPos pos, ushort id) => IsCabinetTop(id) ? pos.Offset(0, -1, 0) : pos;

    /// <summary>Gehören die beiden Hälften eines Eisschranks zusammen?</summary>
    public static bool IsPair(ushort lower, ushort upper) =>
        IsCabinet(lower) && !IsCabinetTop(lower) && IsCabinetTop(upper) && Modern.FacingOf(lower) == Modern.FacingOf(upper);

    /// <summary>Das Eisfach, −1 bei allem ohne eines.</summary>
    public static int IceSlot(ContainerKind kind) => kind switch
    {
        ContainerKind.IceChest => ChestSlots,
        ContainerKind.IceCabinet => CabinetSlots,
        _ => -1,
    };

    /// <summary>Liegt Eis oder Schnee im Eisfach?</summary>
    public static bool HasIce(BlockContainer c) => IceSlot(c.Kind) is >= 0 and var slot && Melting.Is(c.Slots[slot].Id) && !c.Slots[slot].IsEmpty;

    /// <summary>Temperatur darin, wenn es ringsum <paramref name="around"/> Grad hat.</summary>
    public static double Inside(ContainerKind kind, double around, bool ice) =>
        ice ? System.Math.Min(around, kind == ContainerKind.IceCabinet ? CabinetTemperature : ChestTemperature) : around;

    /// <summary>So schnell verdirbt Essen darin (1 = im Rucksack); ohne Eis wie in jeder Truhe.</summary>
    public static double Rate(ContainerKind kind, double around, bool ice) =>
        Farming.PerishRate(Inside(kind, around, ice)) * (!ice ? 1 : kind == ContainerKind.IceCabinet ? CabinetFactor : ChestFactor);

    /// <summary>So viele Spielstunden hält ein Eisklumpen oder ein Schnee im Eisfach, wenn es ringsum <paramref name="around"/> Grad hat.</summary>
    public static double IceHours(ContainerKind kind, ushort item, double around) =>
        Melting.HoursAt((item == ItemIds.Snow || item == Content.Thrown.ThrownItems.Snowball ? ChestSnowHours : ChestIceHours) * (kind == ContainerKind.IceCabinet ? CabinetKeeps : 1), around);

    /// <summary>So viele Stapel sieht man, wenn es offen steht.</summary>
    public static int SeenSlots(ContainerKind kind) => kind == ContainerKind.IceChest ? 6 : 9;

    // ---------------- Anzeige ----------------

    /// <summary>Was darin liegt (<see cref="IceView.Kind"/>).</summary>
    public const int HasLumps = 1, HasSnow = 2;

    /// <summary>So viele Füllstände sieht man; einen Klumpen sieht man immer.</summary>
    public const int FillSteps = 8;

    /// <summary>Restzeit, die für „schmilzt nicht“ steht.</summary>
    public const int Forever = 16383;

    /// <summary>Restzeit, wie sie angezeigt und gemeldet wird: bis zwei Tage in vollen Stunden, darüber in vollen Tagen.</summary>
    public static int Shown(double hours) =>
        double.IsInfinity(hours) ? Forever : (int)System.Math.Min(Forever - 1, hours < 47.5 ? System.Math.Round(hours) : System.Math.Round(hours / 24) * 24);

    /// <summary>„Eis reicht noch 3 Tage“, „Schnee reicht noch 5 Stunden“, „Eis schmilzt nicht“ oder „Kein Eis“.</summary>
    public static string IceLine(IceView v)
    {
        if (v.Kind == 0) return "Kein Eis";
        return $"{(v.Kind == HasSnow ? "Schnee" : "Eis")} {LastsText(v.Hours)}";
    }

    /// <summary>„reicht noch 3 Tage“ oder „schmilzt nicht“, nach <see cref="Shown"/>.</summary>
    public static string LastsText(int hours) => hours >= Forever ? "schmilzt nicht"
        : $"reicht noch {(hours >= 48 ? $"{hours / 24} Tage" : hours == 1 ? "1 Stunde" : hours == 0 ? "keine halbe Stunde" : $"{hours} Stunden")}";

    /// <summary>Welches Eis in diesen Feldern liegt.</summary>
    public static int KindOf(ItemStack[] slots, int first, int count)
    {
        int kind = 0;
        for (int i = first; i < first + count; i++)
            if (!slots[i].IsEmpty) kind |= slots[i].Id == ItemIds.Snow ? HasSnow : HasLumps;
        return kind;
    }

    /// <summary>Füllstand dieser Felder: 0 nur, wenn sie leer sind.</summary>
    public static int FillOf(ItemStack[] slots, int first, int count)
    {
        int pieces = 0;
        for (int i = first; i < first + count; i++) pieces += slots[i].IsEmpty ? 0 : slots[i].Count;
        return (pieces * FillSteps + count * IceItems.Stack - 1) / (count * IceItems.Stack);
    }

    /// <summary>Der erste gezeigte Stapel: das Möbel selbst mit seinem Stand.</summary>
    public static ItemStack Marker(ushort item, IceView view) => new(item, 1, 0, view.Pack());

    /// <summary>Was der Server von diesem Möbel meldet; ohne Meldung steht es zu und leer da.</summary>
    public static IceView View(IReadOnlyList<ItemStack>? shown) =>
        shown is { Count: > 0 } && Modern.GroupOf(shown[0].Id) == ModernGroup.Ice ? IceView.Unpack(shown[0].Extra) : new(false, (int)Heat.Ambient, 0, 0, 0);

    /// <summary>Was beim Anschauen unter dem Namen steht; <paramref name="shown"/> ist, was der Server meldet. Null für alles andere.</summary>
    public static string? ContentText(ushort block, IReadOnlyList<ItemStack>? shown) =>
        block == BlockIds.StandingBucket ? IceVessels.BucketLine(shown) : Is(block) ? BoxLine(View(shown)) : null;

    /// <summary>Zeile von Eistruhe und Eisschrank: „5 °C · Eis reicht noch 3 Tage“ oder „Kein Eis“.</summary>
    public static string BoxLine(IceView v) => v.Kind == 0 ? IceLine(v) : $"{Stainless.Degrees(v.Degrees)} · {IceLine(v)}";
}
