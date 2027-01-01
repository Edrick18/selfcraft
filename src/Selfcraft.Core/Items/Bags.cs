using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Was in eine Tasche passt.</summary>
public enum BagUse : byte
{
    Any,
    Ore,   // Gestein, Erz, Mineralien, Metall
    Ammo,  // Pfeile und Bolzen
    Tools, // Werkzeug
    Herbs, // Saatgut und Kräuter
}

/// <summary>Wo man die Tasche am Körper trägt.</summary>
public enum BagSpot : byte
{
    Back,     // auf dem Rücken
    Side,     // links an der Hüfte
    Shoulder, // am Riemen über der Schulter, rechts an der Hüfte
    Belt,     // um die Hüfte
    Quiver,   // schräg über der Schulter
}

/// <summary>Eine Tasche: so viele Plätze hat sie. Am Verderben, Schmelzen und Abkühlen ändert sie nichts (Vintage Story).</summary>
public sealed record BagDef(ushort Id, string Key, string Name, int Slots, BagSpot Spot)
{
    public BagUse Use { get; init; }

    /// <summary>Der Block, wenn sie am Boden steht (vier Richtungen).</summary>
    public ushort Block => Content.VariantIds.IsBag(Id) ? (ushort)(Content.VariantIds.StandingBags + 4 * (Id - Content.VariantIds.PackBasket)) : (ushort)(BlockIds.BagsFrom + 4 * (Id - ItemIds.BagItemsFrom));

    public ContainerKind Container => Use switch
    {
        BagUse.Ore => ContainerKind.OreBag,
        BagUse.Ammo => ContainerKind.Quiver,
        BagUse.Tools => ContainerKind.ToolBelt,
        BagUse.Herbs => ContainerKind.HerbBag,
        _ => ContainerKind.Bag,
    };
}

/// <summary>
/// Taschen und Rucksäcke (Wunsch des Nutzers, Vorbild Vintage Story): Ohne sie hat man nur die Schnellleiste; jede Tasche in einem der vier Taschenplätze
/// (<see cref="Inventory"/>) bringt ihre Plätze mit. Der Inhalt gehört zur Tasche, nicht zum Spieler. Alle Zahlen vorläufig (Claude).
///
/// <para>Eine Tasche außerhalb der Taschenplätze ist ein Stapel mit einem Stück: <see cref="ItemStack.Extra"/> ist die Nummer ihres Inhalts in
/// <see cref="BagStore"/> (0 = leer), <see cref="ItemStack.Data"/> die Zahl der belegten Plätze. Eine gefüllte passt nur in einen Taschenplatz, an den
/// Mauszeiger und auf den Boden; jeder andere Weg fragt <see cref="IsFilled"/> und lehnt sie ab.</para>
/// </summary>
public static class Bags
{
    /// <summary>In der Reihenfolge ihrer Kennungen ab <see cref="ItemIds.BagItemsFrom"/>. Nur hinten anfügen (die Blöcke zählen mit).</summary>
    public static readonly BagDef[] Old =
    [
        new(ItemIds.Basket, "basket", "Handkorb", 3, BagSpot.Side),
        new(ItemIds.HidePouch, "hide_pouch", "Fellbeutel", 4, BagSpot.Shoulder),
        new(ItemIds.LinenBag, "linen_satchel", "Leinentasche", 5, BagSpot.Shoulder),
        new(ItemIds.Backpack, "backpack", "Lederrucksack", 6, BagSpot.Back),
        new(ItemIds.SturdyBackpack, "sturdy_backpack", "Fester Lederrucksack", 8, BagSpot.Back),
        new(ItemIds.OreBag, "ore_bag", "Erztasche", 12, BagSpot.Side) { Use = BagUse.Ore },
        new(ItemIds.Quiver, "quiver", "Köcher", 10, BagSpot.Quiver) { Use = BagUse.Ammo },
        new(ItemIds.ToolBelt, "tool_belt", "Werkzeuggürtel", 6, BagSpot.Belt) { Use = BagUse.Tools },
        new(ItemIds.HerbBag, "herb_bag", "Saatguttasche", 8, BagSpot.Shoulder) { Use = BagUse.Herbs },
        new(ItemIds.PackFrame, "pack_frame", "Tragegestell", 10, BagSpot.Back),
        new(ItemIds.SyntheticPack, "synthetic_pack", "Kunstfaserrucksack", 12, BagSpot.Back),
        new(ItemIds.SturdyOreBag, "sturdy_ore_bag", "Feste Erztasche", 14, BagSpot.Side) { Use = BagUse.Ore },
    ];

    /// <summary>Spätere Ausführungen (Content/Variants), in der Reihenfolge ihrer Kennungen ab <see cref="Content.VariantIds.PackBasket"/>.</summary>
    public static readonly BagDef[] More =
    [
        new(Content.VariantIds.PackBasket, "pack_basket", "Tragekiepe", 7, BagSpot.Back),
        new(Content.VariantIds.CourierBag, "courier_bag", "Botentasche", 7, BagSpot.Shoulder),
        new(Content.VariantIds.TravelBag, "travel_bag", "Reisetasche", 11, BagSpot.Shoulder),
        new(Content.VariantIds.ToolBag, "tool_bag", "Werkzeugtasche", 10, BagSpot.Side) { Use = BagUse.Tools },
    ];

    public static readonly BagDef[] All = [.. Old, .. More];

    /// <summary>So viele Plätze hat die größte.</summary>
    public static readonly int MostSlots = All.Max(b => b.Slots);

    public static BagDef? Of(ushort id) => id >= ItemIds.BagItemsFrom && id < ItemIds.BagItemsFrom + Old.Length ? Old[id - ItemIds.BagItemsFrom]
        : Content.VariantIds.IsBag(id) ? More[id - Content.VariantIds.PackBasket] : null;

    public static bool Is(ushort id) => Of(id) is not null;

    /// <summary>Eine Tasche, in der etwas steckt?</summary>
    public static bool IsFilled(ItemStack s) => !s.IsEmpty && s.Data > 0 && Is(s.Id);

    /// <summary>Die Tasche, die als dieser Block am Boden steht, sonst null.</summary>
    public static BagDef? OfBlock(ushort block) =>
        block >= BlockIds.BagsFrom && block < BlockIds.BagsFrom + 4 * Old.Length ? Old[(block - BlockIds.BagsFrom) / 4]
        : Content.VariantIds.IsStandingBag(block) ? More[(block - Content.VariantIds.StandingBags) / 4] : null;

    public static bool Is(ContainerKind kind) => kind is ContainerKind.Bag or ContainerKind.OreBag or ContainerKind.Quiver or ContainerKind.ToolBelt or ContainerKind.HerbBag;

    /// <summary>Passt so etwas in eine Tasche dieser Art? Ob es eine gefüllte Tasche ist, fragt man mit <see cref="IsFilled"/>.</summary>
    public static bool Fits(BagUse use, ushort id) => use switch
    {
        BagUse.Ore => IsOre(id),
        BagUse.Ammo => Hunting.IsArrow(id) || Hunting.IsBolt(id),
        BagUse.Tools => ItemRegistry.Tool(id) is { Kind: not (ToolKind.None or ToolKind.Mold) } || id == ItemIds.Smoker,
        BagUse.Herbs => MeadowItems.InHerbBag(id) || Farming.PlantedBy(id) is not null || HealingHerbs.IsHerb(id) || TreeSeeds.IsSeed(id) || TreeSeeds.IsSapling(id) || id == ItemIds.FlaxGrain,
        _ => true,
    };

    /// <summary>Gestein, Erz, Mineralien und Metall, wie es aus dem Berg oder dem Ofen kommt; keine Bauteile und keine Kohle aus dem Meiler.</summary>
    public static bool IsOre(ushort id) =>
        OreLumps.Is(id) || CrystalOres.KindOf(id) is not null || Raw.Contains(id)
        || ItemRegistry.IsBlockId(id) && (BlockRegistry.IsRock(id) || Ores.Of(id) is not null);

    private static readonly HashSet<ushort> Raw =
    [
        ItemIds.StoneChunk, ItemIds.Flint, ItemIds.CalcinedFlint, ItemIds.CopperNugget, ItemIds.MalachiteChunk, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.LimoniteChunk,
        ItemIds.MagnetiteChunk, ItemIds.Sphalerite, ItemIds.Bismuthinite, ItemIds.Chromite, ItemIds.Saltpeter, ItemIds.Phosphorite, ItemIds.Coal, ItemIds.Lignite, ItemIds.Anthracite,
        ItemIds.Coke, ItemIds.Quartz, ItemIds.GoldNugget, ItemIds.GoldOre, ItemIds.Salt, ItemIds.Lime, ItemIds.Quicklime, ItemIds.Bloom, ItemIds.PigIron, ItemIds.Slag, ItemIds.BlisterSteel,
        ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.IronPlate, ItemIds.SteelPlate, Forging.Plate(Metal.BismuthBronze),
        ItemIds.Pyrite, ItemIds.Galena, ItemIds.Cerussite, ItemIds.Sulfur, ItemIds.LeadIngot, ItemIds.BrassIngot, .. MachiningItems.Swarfs.Select(x => x.Swarf), .. MetalItems.BitMetals.Select(MetalItems.Bits),
        Content.Chemistry.ChemistryItems.Borax, Content.Chemistry.ChemistryItems.Alum, // die Brocken aus dem Schichtgestein
        .. new[] { Metal.Copper, Metal.Tin, Metal.Bronze, Metal.Iron, Metal.Steel, Metal.Gold, Metal.Stainless, Metal.BismuthBronze }.Select(Metals.Ingot),
    ];

    /// <summary>Text am Gegenstand: „3 von 6 Plätzen belegt“.</summary>
    public static string Describe(ItemStack s) => Of(s.Id) is not { } b ? "" : s.Data > 0 ? $"{System.Math.Min(s.Data, b.Slots)} von {b.Slots} Plätzen belegt" : $"{b.Slots} Plätze, leer";
}

/// <summary>
/// Der Inhalt aller gefüllten Taschen, die gerade in keinem Taschenplatz stecken und nicht am Boden stehen: am Mauszeiger oder als Gegenstand in der Welt.
/// Je Welt eine. Die Nummern gelten nur, solange die Welt läuft: Gespeichert wird der Inhalt selbst, beim Laden bekommt er eine neue. Eine Nummer ist frei,
/// sobald ihre Tasche wieder in einem Platz steckt oder verschwindet, und wird nicht gleich wieder vergeben.
/// </summary>
public sealed class BagStore
{
    private readonly Dictionary<int, ItemStack[]> _inside = [];
    private int _last;

    /// <summary>So viele gefüllte Taschen sind gerade lose.</summary>
    public int Count => _inside.Count;

    /// <summary>Alle Nummern mit ihrem Inhalt.</summary>
    public IReadOnlyDictionary<int, ItemStack[]> All => _inside;

    /// <summary>Wechselte seit dem letzten Speichern Inhalt zwischen Spieler und Welt?</summary>
    public bool Changed { get; set; }

    /// <summary>Verpackt eine Tasche mit diesem Inhalt (je Platz ein Feld) zu einem Gegenstand; eine leere bekommt keine Nummer.</summary>
    public ItemStack Pack(ushort bag, ItemStack[] inside)
    {
        if (inside.Length != Bags.Of(bag)?.Slots) throw new ArgumentException($"{inside.Length} Felder passen nicht zu {bag}");
        int used = inside.Count(s => !s.IsEmpty);
        if (used == 0) return new ItemStack(bag, 1);
        do _last = _last == int.MaxValue ? 1 : _last + 1;
        while (_inside.ContainsKey(_last));
        _inside[_last] = inside;
        Changed = true;
        return new ItemStack(bag, 1, used, _last);
    }

    /// <summary>Packt sie aus: Der Inhalt gehört jetzt dem, der fragt, die Nummer ist frei. Immer so viele Felder, wie die Tasche hat.</summary>
    public ItemStack[] Unpack(ItemStack bag)
    {
        if (bag.Extra == 0 || !_inside.Remove(bag.Extra, out var inside)) return new ItemStack[Bags.Of(bag.Id)?.Slots ?? 0];
        Changed = true;
        return inside;
    }

    /// <summary>Was darin steckt, ohne sie auszupacken; null bei einer leeren oder unbekannten.</summary>
    public ItemStack[]? Inside(ItemStack bag) => Bags.Is(bag.Id) && bag.Extra != 0 ? _inside.GetValueOrDefault(bag.Extra) : null;

    /// <summary>Gibt alle Nummern frei, zu denen es keine Tasche mehr gibt.</summary>
    public void KeepOnly(IReadOnlySet<int> used)
    {
        foreach (int n in _inside.Keys.Where(n => !used.Contains(n)).ToList()) _inside.Remove(n);
    }

    /// <summary>Die Tasche ist samt Inhalt verschwunden: Nummer freigeben.</summary>
    public void Forget(ItemStack bag)
    {
        if (Bags.Is(bag.Id) && bag.Extra != 0) _inside.Remove(bag.Extra);
    }

    /// <summary>Die Tasche mit der Zahl der Plätze, die noch belegt sind (Eis schmilzt darin weg); ist nichts mehr darin, eine leere.</summary>
    public ItemStack Counted(ItemStack bag)
    {
        if (Inside(bag) is not { } inside) return bag;
        int used = inside.Count(s => !s.IsEmpty);
        if (used == bag.Data) return bag;
        if (used > 0) return bag with { Data = used };
        _inside.Remove(bag.Extra);
        return bag with { Data = 0, Extra = 0 };
    }
}
