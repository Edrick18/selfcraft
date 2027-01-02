using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Haufen am Boden: 12050–12249, zwischen den Gruppen der Moderne und den Bauteilen (<see cref="Shapes"/>). Neues nur hinten anfügen.</summary>
    public const ushort GroundGoodsFrom = 12050, GroundGoodsEnd = GroundGoodsFrom + 200;
}

/// <summary>
/// Dinge auf den Boden legen (Umschalt und Rechtsklick, Vorbild Vintage Story). Was sich stapelt, bildet einen Haufen, der mit der Menge wächst
/// (<see cref="GroundHeaps"/>); Kleines liegt zu viert im Block, je Viertel eins; lange Werkzeuge, Waffen und Schilde liegen zu zweit oder lehnen an der
/// Wand, auf die man zielt; Großes liegt allein. Lampen brennen auch so. Es ist derselbe Behälter wie bei abgestellter Töpferware
/// (<see cref="BlockIds.GroundStorage"/>): Was da liegt, verfällt nicht. Ein Haufen hat je Achtel seiner Höhe eine eigene Kennung, damit man darauf
/// steht; was darauf liegt, zeichnet das Spiel nach dem Inhalt (<c>Models.EmitGoods</c>). Alle Zahlen vorläufig.
/// </summary>
public static class GroundPiles
{
    public const int Stages = 8;

    /// <summary>Haufen in acht Höhen: hinter den Taschen in ihrer Gruppe.</summary>
    public const ushort From = BlockIds.BagsFrom + 64;

    /// <summary>An die Wand gelehnt, je Richtung zur Wand (0 = Norden −Z, 1 = Osten +X, 2 = Süden +Z, 3 = Westen −X).</summary>
    public const ushort Leaning = BlockIds.GroundGoodsFrom;

    /// <summary>Abgestelltes, das leuchtet: je Helligkeit eine Kennung, ab <see cref="DimmestLamp"/>.</summary>
    public const ushort Shining = Leaning + 4;

    public const int DimmestLamp = 6, BrightestLamp = 15;

    public const int Bars = 64, Coals = 16;

    // ---------------- Haufen (Tabelle in GroundHeaps) ----------------

    /// <summary>Der Haufen, den dieser Gegenstand bildet; null, wenn er einzeln liegt.</summary>
    public static PileKind? HeapOf(ushort item) => GroundHeaps.Of(item);

    /// <summary>Der Haufen, der hier liegt: eine Sorte, allein im ersten Feld. Null: Es liegt Einzelnes da.</summary>
    public static PileKind? HeapAt(IReadOnlyList<ItemStack> slots) => slots.Count > 0 && GroundHeaps.Of(slots[0].Id, slots[0].Count) is { } heap && Only(slots, 0) ? heap : null;

    /// <summary>So viele Stück hat ein voller Haufen davon; 0, wenn es keine Haufen bildet.</summary>
    public static int PileSize(ushort item) => HeapOf(item)?.Size ?? 0;

    /// <summary>So viele Stück legt oder nimmt ein Klick, mit Strg mehr.</summary>
    public static int PerClick(ushort item, bool many) => HeapOf(item) is { } heap ? many ? heap.Many : heap.Click : 1;

    // ---------------- Einzelnes ----------------

    /// <summary>Lange Werkzeuge, Waffen, Schilde, Angeln und Paddel: zwei je Block; an der Wand lehnen sie.</summary>
    public static bool IsLong(ushort item) => Shelves.Fits(ContainerKind.ToolWall, item) || item is ItemIds.Paddle or ItemIds.Harpoon or ItemIds.ButterflyNet;

    /// <summary>Bogenholz und die Stäbe daraus.</summary>
    internal static readonly ushort[] Staves = [ItemIds.BowStave, ItemIds.ShapedStave, ItemIds.SeasonedStave, ItemIds.GreenFlatStave, ItemIds.FlatStave, ItemIds.GreenLongStave, ItemIds.LongStave];

    internal static bool IsStave(ushort item) => Array.IndexOf(Staves, item) >= 0;

    /// <summary>Liegt allein im Block.</summary>
    private static bool IsBulky(ushort item) => item is FieldItems.Drill or FieldItems.Reaper or ItemIds.Plow or ItemIds.TrawlNet or ItemIds.Propeller or ItemIds.Hide or ItemIds.SoakedHide or ItemIds.ScrapedHide or ItemIds.TannedHide or ItemIds.Compost || IsStave(item);

    /// <summary>Lampen und Kerzen aus dem Rucksack: Sie stehen zu viert und brennen dabei.</summary>
    public static bool IsLamp(ushort item) => Clays.Base(item) == BlockIds.OilLamp || Lamps.Of(item) is { Floor: true, Tall: false } k && item == k.First;

    /// <summary>In wie vielen der vier Viertel es liegen darf und wie viele je Viertel; (0, 0): lässt sich nicht hinlegen.</summary>
    public static (int Spots, int PerSpot) Layout(ushort item) =>
        FireRules.GroundLayout(item) is { Spots: > 0 } ware ? ware
        : PileSize(item) is > 0 and var size && ItemRegistry.Exists(item) ? (1, size)
        : IsLamp(item) ? (4, 1)
        : Content.PreserveIds.IsStacked(item) ? (4, 3) // Dosen als Turm
        : !IsSmall(item) ? (0, 0)
        : IsBulky(item) ? (1, 1) : IsLong(item) ? (2, 1) : (4, 1);

    /// <summary>Kein Geschirr aus <see cref="FireRules"/>, sondern eins der Dinge, die dieser Weg hinlegt und aufnimmt.</summary>
    public static bool IsGoods(ushort item) => FireRules.GroundLayout(item).Spots == 0 && Layout(item).Spots > 0;

    /// <summary>Liegt es als sein Körper am Boden (<c>Models.EmitGoods</c>)? Volle Becher stehen dagegen wie die leeren (<c>Models.Shown</c>).</summary>
    public static bool LiesDown(ushort item) => IsGoods(item) && Drinks.ByCup(item) is null && HealingTinctures.ByCup(item) is null && item != ItemIds.HerbTea && !MeadowItems.IsTeaCup(item);

    /// <summary>
    /// Alles, was kein Block ist. Ausgenommen ist, was mit Umschalt und Rechtsklick schon etwas anderes tut: Taschen und Eimer stehen für sich, Trockengras
    /// und Feuerholz beginnen eine Feuerstelle und einen Stapel, Fahrzeuge fahren.
    /// </summary>
    private static bool IsSmall(ushort item) => item != 0 && ItemRegistry.Exists(item) && !BlockRegistry.Exists(item) && !Bags.Is(item) && !Barrels.IsBucket(item) && !IceVessels.IsBucket(item)
        && !Barrels.IsLiquid(item) && item is not (ItemIds.DryGrass or ItemIds.Firewood or DeadWoodItems.DryFirewood or ItemIds.Cart) && Wagons.OfItem(item) is null && !Array.Exists(Boats.All, b => b.Item == item);

    // ---------------- Inhalt und Block ----------------

    /// <summary>Ist das ein Haufen: eine Sorte, allein im ersten Feld?</summary>
    public static bool IsHeap(IReadOnlyList<ItemStack> slots) => HeapAt(slots) is not null;

    /// <summary>Liegen hier lange Dinge zu zweit, je Hälfte eins? In alten Welten liegen auch vier, dann bleibt jedes in seinem Viertel.</summary>
    public static bool InPairs(IReadOnlyList<ItemStack> slots)
    {
        bool any = false;
        for (int i = 0; i < slots.Count && i < ContainerRules.GroundSlots; i++)
        {
            if (slots[i].IsEmpty) continue;
            if (i > 1 || !IsLong(slots[i].Id)) return false;
            any = true;
        }
        return any;
    }

    /// <summary>Außer diesem Feld ist hier nichts belegt.</summary>
    internal static bool Only(IReadOnlyList<ItemStack> slots, int field)
    {
        for (int i = 0; i < slots.Count && i < ContainerRules.GroundSlots; i++)
            if (i != field && !slots[i].IsEmpty) return false;
        return true;
    }

    /// <summary>Füllt das Stück in diesem Feld den Block allein? In alten Welten liegt manches davon noch zu viert, dann jedes in seinem Viertel.</summary>
    internal static bool FillsBlock(IReadOnlyList<ItemStack> slots, int field) => Layout(slots[field].Id).Spots == 1 && HeapOf(slots[field].Id) is null && Only(slots, field);

    /// <summary>
    /// Der Block, der zu diesem Inhalt gehört: ein Haufen in seiner Höhe, die flache Ablage oder eine, die leuchtet. Was an der Wand lehnt, bleibt dort
    /// (<paramref name="now"/> ist der Block, der jetzt da ist).
    /// </summary>
    public static ushort BlockFor(IReadOnlyList<ItemStack> slots, ushort now = 0)
    {
        if (IsLeaning(now)) return now;
        if (HeapAt(slots) is { Shape: not PileShape.Loose } heap) // lose Verstreutes ist flach
            return (ushort)(From + System.Math.Clamp((slots[0].Count * heap.Tall + heap.Size - 1) / heap.Size, 1, heap.Tall) - 1);
        int light = 0;
        for (int i = 0; i < slots.Count && i < ContainerRules.GroundSlots; i++)
            if (IsLamp(slots[i].Id)) light = System.Math.Max(light, BlockRegistry.Get(slots[i].Id).LightEmission);
        return light == 0 ? BlockIds.GroundStorage : (ushort)(Shining + System.Math.Clamp(light, DimmestLamp, BrightestLamp) - DimmestLamp);
    }

    /// <summary>Der Haufen ist voll und oben eben: Darauf passt noch etwas. Auf Steine und lose Stücke stellt man nichts.</summary>
    public static bool CarriesMore(IReadOnlyList<ItemStack> slots) => IsHeap(slots) && HeapOf(slots[0].Id) is { Shape: not PileShape.Loose, Tall: Stages } heap && slots[0].Count >= heap.Size;

    /// <summary>Ein Haufen, auf dem man steht.</summary>
    public static bool Is(ushort block) => block >= From && block < From + Stages;

    public static bool IsLeaning(ushort block) => block is >= Leaning and < Leaning + 4;

    /// <summary>Zu welcher Wand es lehnt (0–3), sonst 0.</summary>
    public static int WallOf(ushort block) => IsLeaning(block) ? block - Leaning : 0;

    /// <summary>Einer der Blöcke für Abgestelltes, die kein eigenes Bild haben: Das Spiel zeichnet, was darin liegt.</summary>
    public static bool IsPlace(ushort block) => block == BlockIds.GroundStorage || Is(block) || block is >= Leaning and < Shining + BrightestLamp - DimmestLamp + 1;

    /// <summary>
    /// Mit Umschalt baut man einen Block, den man nicht hinlegen kann, an oder auf das Liegende, statt es anzufassen. Eine Fackel am Feuerholz gilt dagegen dem Meiler.
    /// </summary>
    public static bool BuildsOn(ushort block, ushort held) =>
        held != 0 && BlockRegistry.Exists(held) && Layout(held).Spots == 0 && (IsPlace(block) || Piles.Is(block) && held is not (BlockIds.Torch or BlockIds.TorchUnlit));

    // ---------------- Blöcke ----------------

    public static readonly ModernKind[] Kinds =
    [
        new(From, "goods_pile", "Haufen")
        {
            Extra = Stages, Container = ContainerKind.GroundStorage, Hardness = 0.6f, Tile = BagBlocks.TileTube, Box = n => (0, 0, 0, 16, (byte)(2 * (n + 1)), 16),
            Tune = (def, _) => def with { NeedsSupport = true, Drop = BlockIds.Air }, // heraus fällt, was darauf liegt
        },
    ];

    /// <summary>Die Blöcke ab <see cref="BlockIds.GroundGoodsFrom"/>: wie <paramref name="ground"/>, das gewöhnliche Abgestellte.</summary>
    internal static IEnumerable<BlockDef> Blocks(BlockDef ground)
    {
        for (int f = 0; f < 4; f++) // so tief, wie die Dinge schräg stehen
            yield return ground with
            {
                Id = (ushort)(Leaning + f), Key = $"leaning_goods_{f}", Name = "Angelehntes",
                Box = f switch { 0 => (0, 0, 0, 16, 15, 6), 1 => (10, 0, 0, 16, 15, 16), 2 => (0, 0, 10, 16, 15, 16), _ => (0, 0, 0, 6, 15, 16) },
            };
        for (int light = DimmestLamp; light <= BrightestLamp; light++)
            yield return ground with { Id = (ushort)(Shining + light - DimmestLamp), Key = $"shining_goods_{light}", LightEmission = (byte)light };
    }
}
