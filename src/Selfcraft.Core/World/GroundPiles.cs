using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Dinge auf den Boden legen (Umschalt und Rechtsklick, Vorbild Vintage Story): bis zu vier kleine je Block, Barren und Kohle als Haufen, der mit der
/// Menge wächst. Es ist derselbe Behälter wie bei abgestellter Töpferware (<see cref="BlockIds.GroundStorage"/>): Was da liegt, verfällt nicht. Ein
/// Haufen hat je Achtel seiner Höhe eine eigene Kennung, damit man darauf steht; was darauf liegt, zeichnet das Spiel nach dem Inhalt
/// (<c>Models.EmitGoods</c>). Alle Zahlen vorläufig.
/// </summary>
public static class GroundPiles
{
    public const int Stages = 8;

    /// <summary>Hinter den Taschen in ihrer Gruppe.</summary>
    public const ushort From = BlockIds.BagsFrom + 64;

    public const int Bars = 64, Coals = 32;

    public static readonly ModernKind[] Kinds =
    [
        new(From, "goods_pile", "Haufen")
        {
            Extra = Stages, Container = ContainerKind.GroundStorage, Hardness = 0.6f, Tile = BagBlocks.TileTube, Box = n => (0, 0, 0, 16, (byte)(2 * (n + 1)), 16),
            Tune = (def, _) => def with { NeedsSupport = true, Drop = BlockIds.Air }, // heraus fällt, was darauf liegt
        },
    ];

    public static bool Is(ushort block) => block >= From && block < From + Stages;

    /// <summary>So viele Stück hat ein voller Haufen davon; 0, wenn es keine Haufen bildet.</summary>
    public static int PileSize(ushort item) => Metals.IngotMetal(item) is not null ? Bars : FireRules.IsCoal(item) ? Coals : 0;

    /// <summary>In wie vielen der vier Viertel es liegen darf und wie viele je Viertel; (0, 0): lässt sich nicht hinlegen.</summary>
    public static (int Spots, int PerSpot) Layout(ushort item) =>
        FireRules.GroundLayout(item) is { Spots: > 0 } ware ? ware : PileSize(item) is > 0 and var size ? (1, size) : IsSmall(item) ? (4, 1) : (0, 0);

    /// <summary>Kein Geschirr aus <see cref="FireRules"/>, sondern eins der Dinge, die dieser Weg hinlegt und aufnimmt.</summary>
    public static bool IsGoods(ushort item) => FireRules.GroundLayout(item).Spots == 0 && Layout(item).Spots > 0;

    /// <summary>Liegt es als sein Körper am Boden (<c>Models.EmitGoods</c>)? Volle Becher stehen dagegen wie die leeren (<c>Models.Shown</c>).</summary>
    public static bool LiesDown(ushort item) => IsGoods(item) && Drinks.ByCup(item) is null && HealingTinctures.ByCup(item) is null && item != ItemIds.HerbTea;

    /// <summary>
    /// Alles, was kein Block ist. Ausgenommen ist, was mit Umschalt und Rechtsklick schon etwas anderes tut: Taschen und Eimer stehen für sich, Trockengras
    /// und Feuerholz beginnen eine Feuerstelle und einen Stapel, Fahrzeuge fahren.
    /// </summary>
    private static bool IsSmall(ushort item) => item != 0 && ItemRegistry.Exists(item) && !BlockRegistry.Exists(item) && !Bags.Is(item) && !Barrels.IsBucket(item) && !IceVessels.IsBucket(item)
        && !Barrels.IsLiquid(item) && item is not (ItemIds.DryGrass or ItemIds.Firewood or ItemIds.Cart) && Wagons.OfItem(item) is null && !Array.Exists(Boats.All, b => b.Item == item);

    /// <summary>Der Block, der zu diesem Inhalt gehört: ein Haufen in seiner Höhe oder die flache Ablage.</summary>
    public static ushort BlockFor(IReadOnlyList<ItemStack> slots)
    {
        var first = slots[0];
        if (first.IsEmpty || PileSize(first.Id) is not (> 0 and var size)) return BlockIds.GroundStorage;
        int per = size / Stages;
        return (ushort)(From + System.Math.Clamp((first.Count + per - 1) / per, 1, Stages) - 1);
    }
}
