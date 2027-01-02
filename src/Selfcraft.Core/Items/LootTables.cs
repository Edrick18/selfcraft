using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Die Beutetabellen der alten Truhen (siehe <see cref="Loot"/>): je Epoche eine für die gewöhnliche und eine für die reiche Truhe.
/// Maßstab sind die Tonkrüge und Ruinen aus Vintage Story (Entscheidung des Nutzers: nützlich, aber kein Sprung aus der Steinzeit ins
/// Spätspiel): überall Vorräte, Saat, Ton, Schnur und Steinwerkzeug, Kupferwerkzeug selten und abgewetzt, Bronze nur ausnahmsweise in
/// reichen Truhen ab der Bronzezeit. Eisen, Stahl, Barren daraus, Gussformen und Maschinenteile liegen in keiner Truhe, auch nicht in
/// der Fabrik. Der Test (LootTests) hält das fest. Gewichte, Mengen und Abnutzung sind vorläufig, von Claude gesetzt; Abnutzung ist ein
/// Anteil der Haltbarkeit und gilt nur für Dinge, die sich abnutzen.
/// </summary>
internal static class LootTables
{
    // Wie abgenutzt ein Fund sein kann (Anteil der Haltbarkeit, von bis)
    private static readonly (double Min, double Max) Ruined = (0.6, 0.95); // gewöhnliche Truhe: fast hin
    private static readonly (double Min, double Max) Worn = (0.4, 0.8);    // reiche Truhe: Metall und Rüstung, noch eine Weile brauchbar
    private static readonly (double Min, double Max) Fair = (0.12, 0.45);  // reiche Truhe: Kleidung und Steinzeug
    private static readonly (double Min, double Max) Good = (0.03, 0.3);   // reiche Steinzeit: kaum benutzt

    private static LootEntry E(ushort item, int min, int max, double weight, (double Min, double Max) wear = default, params ushort[] also) =>
        new(item, min, max, weight, wear.Min, wear.Max, also.Length == 0 ? null : also);

    // ---------------- Kurzformen für Gegenstände ----------------

    private static ushort Part(Metal m, MaterialPart part) => ToolMaterials.Id(m, part);

    private static ushort Tool(Metal m, MetalTool tool) => Metals.Tool(m, tool);

    /// <summary>Paket Furnish: Schrott und Metallteile aus verfallenen Werkstätten.</summary>
    private static LootEntry[] Junk(double weight) => [E(Content.FurnishIds.MetalScrap, 1, 3, weight), E(Content.FurnishIds.MetalParts, 1, 2, weight * 0.8)];

    /// <summary>Paket Furnish: Gemälde von einem Block, zusammen so häufig wie <paramref name="weight"/>.</summary>
    private static IEnumerable<LootEntry> Paintings(double weight)
    {
        var small = Content.Hangings.All.Where(h => !h.Cloth && h.Cells == 1).ToList();
        return small.Select(h => E(h.First, 1, 1, weight / small.Count));
    }

    private static ushort Armor(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => ArmorParts.Id(spot, form, stuff);

    private static ushort Pad(ArmorSpot spot, ArmorStuff stuff = ArmorStuff.Linen) => Armor(spot, ArmorForm.Padding, stuff);

    private static ushort CopperChain(ArmorSpot spot) => Armor(spot, ArmorForm.Chain, ArmorStuff.Copper);

    private static ushort WoodShield(ShieldSize size) => Shields.Of(null, size);

    private static ushort Candle => World.Lamps.ByKey("candle").First;

    // ---------------- was in jeder Zeit liegen blieb ----------------

    /// <summary>Glasierte Blumentöpfe und Blumenschalen (Vintage Story: in Ruinen und beim Händler, herstellen kann man sie nicht); zusammen wiegen sie wie ein Fund.</summary>
    private static LootEntry[] Glazed() => [.. World.Clays.Glazed(World.Decor.FlowerPot).Concat(World.Clays.Glazed(World.Decor.FlowerBowl)).Select(id => E(id, 1, 1, 0.12))];

    /// <summary>Paket Kiln: Gefäße von der Töpferscheibe und, aus späterer Zeit, geblasenes Glas.</summary>
    private static LootEntry[] Potted(double weight) => [.. Enum.GetValues<Content.WareForm>().Select(f => E(Content.KilnIds.Ware(f), 1, 1, weight / 5))];

    private static LootEntry[] Blown(double weight) =>
        [.. ((ushort[])[Content.KilnIds.Bottle, Content.KilnIds.Tumbler, Content.KilnIds.Jug, Content.KilnIds.Jar]).Select(id => E(id, 1, id == Content.KilnIds.Tumbler ? 3 : 1, weight / 4))];

    /// <summary>Paket Hearth: was von Öfen und Böden übrig blieb, Kacheln und Mosaiksteine aus Keramik, Glas und Marmor.</summary>
    private static LootEntry[] Tiled(double weight) =>
    [
        E(Content.HearthIds.Tile, 2, 6, weight / 4), E(Content.HearthIds.StoneItem(9), 2, 6, weight / 4), E(Content.HearthIds.StoneItem(Content.Mosaics.FirstGlass + 2), 2, 6, weight / 4),
        E(Content.HearthIds.StoneItem(Content.Mosaics.FirstRock), 2, 6, weight / 4),
    ];

    /// <summary>Paket Music: Schallplatten, zusammen so häufig wie <paramref name="weight"/>.</summary>
    private static LootEntry[] Discs(double weight) => [.. Enumerable.Range(0, Content.MusicIds.Tunes).Select(i => E((ushort)(Content.MusicIds.DiscFirst + i), 1, 1, weight / Content.MusicIds.Tunes))];

    /// <summary>Steinwerkzeug, das noch ein paar Schläge aushält: der häufigste Werkzeugfund, wie in Vintage Story.</summary>
    private static LootEntry[] OldStoneTools(double weight) =>
    [
        E(ItemIds.FlintAxe, 1, 1, weight, Ruined), E(ItemIds.FlintKnife, 1, 1, weight, Ruined), E(ItemIds.FlintShovel, 1, 1, weight, Ruined),
        E(ItemIds.FlintSpear, 1, 1, weight, Ruined),
    ];

    /// <summary>Das Kupferwerkzeug der Truhen, je Sorte mit diesem Gewicht; Spitzhacke und Hammer öffnen am meisten und sind darum am seltensten.</summary>
    private static LootEntry[] CopperTools(double weight, (double Min, double Max) wear) =>
    [
        E(Tool(Metal.Copper, MetalTool.Shovel), 1, 1, weight * 1.4, wear), E(Tool(Metal.Copper, MetalTool.Axe), 1, 1, weight, wear),
        E(Tool(Metal.Copper, MetalTool.Knife), 1, 1, weight, wear), E(Tool(Metal.Copper, MetalTool.Hoe), 1, 1, weight, wear),
        E(Part(Metal.Copper, MaterialPart.Spear), 1, 1, weight, wear), E(Tool(Metal.Copper, MetalTool.Hammer), 1, 1, weight * 0.5, wear),
        E(Tool(Metal.Copper, MetalTool.Pickaxe), 1, 1, weight * 0.5, wear),
    ];

    /// <summary>Bronze: nur in reichen Truhen, selten, ohne Spitzhacke und Hammer (die Bronzespitzhacke öffnet das Eisenerz).</summary>
    private static LootEntry[] BronzeTools(double weight) =>
    [
        E(Tool(Metal.Bronze, MetalTool.Knife), 1, 1, weight, Worn), E(Tool(Metal.Bronze, MetalTool.Shovel), 1, 1, weight, Worn),
        E(Tool(Metal.Bronze, MetalTool.Sword), 1, 1, weight, Worn), E(Part(Metal.Bronze, MaterialPart.Spear), 1, 1, weight, Worn),
    ];

    // ---------------- Tabellen ----------------

    private static readonly IReadOnlyList<LootEntry>[] All =
    [
        StonePlain(), StoneRich(), CopperPlain(), CopperRich(), BronzePlain(), BronzeRich(),
        IronPlain(), IronRich(), MechanicsPlain(), MechanicsRich(), IndustryPlain(), IndustryRich(),
    ];

    public static IReadOnlyList<LootEntry> Of(Epoch epoch, bool rich) => All[(int)epoch * 2 + (rich ? 1 : 0)];

    /// <summary>Steinzeit: was ein Lager hinterlässt. Feuerstein, Fell, Knochen, Pfeile, ein abgewetzter Speer; Vorrat, der sich hält.</summary>
    private static IReadOnlyList<LootEntry> StonePlain() =>
    [
        E(ItemIds.Poultice, 1, 2, 6), E(ItemIds.HerbYarrow, 2, 4, 5),
        E(ItemIds.Flint, 2, 5, 14), E(ItemIds.Stick, 3, 8, 12), E(ItemIds.DryGrass, 3, 10, 8), E(ItemIds.StoneChunk, 3, 9, 7), E(ItemIds.Cordage, 1, 3, 9),
        E(ItemIds.Bone, 1, 4, 8), E(ItemIds.Hide, 1, 1, 5), E(ItemIds.Feather, 2, 6, 7), E(ItemIds.ClayBall, 3, 8, 6),
        E(ItemIds.FlintArrow, 1, 4, 5), E(ItemIds.StoneArrow, 1, 4, 4),
        E(ItemRegistry.Head(FlintHead.Blade), 1, 2, 3), E(ItemRegistry.Head(FlintHead.Axe), 1, 1, 3), E(ItemRegistry.StoneHead(FlintHead.Spear), 1, 2, 3),
        E(ItemIds.Berries, 2, 5, 5), E(ItemIds.RoastedGrain, 2, 4, 5), E(ItemIds.WheatSeeds, 2, 5, 4), E(ItemIds.CarrotSeeds, 2, 4, 4),
        .. OldStoneTools(2.5), E(ItemIds.WoodClub, 1, 1, 2, Ruined), E(ItemIds.FireDrill, 1, 1, 2, Ruined),
    ];

    /// <summary>Reiche Steinzeit: gutes Werkzeug mit Knochengriff, ein Bogen, Fell zum Anziehen, eine Zier aus Knochen. Alles davon macht man zu dieser Zeit selbst.</summary>
    private static IReadOnlyList<LootEntry> StoneRich() =>
    [
        E(ItemIds.Poultice, 2, 4, 6), E(ItemIds.HerbYarrow, 3, 6, 3), E(ItemIds.HerbLavender, 2, 4, 2),
        E(ItemIds.Flint, 3, 8, 6), E(ItemIds.Cordage, 2, 5, 6), E(ItemIds.Bone, 3, 6, 5), E(ItemIds.Hide, 1, 3, 5), E(ItemIds.Feather, 4, 9, 5),
        E(ItemIds.ClayBall, 6, 14, 5), E(ItemIds.WheatSeeds, 4, 8, 4), E(ItemIds.CarrotSeeds, 4, 7, 4), E(ItemIds.FlaxSeeds, 3, 6, 4),
        E(ItemIds.FlintArrow, 3, 8, 5), E(ItemIds.StoneArrow, 3, 7, 4), E(ItemIds.SimpleBow, 1, 1, 3, Good),
        E(ItemIds.FlintAxe, 1, 1, 4, Good), E(ItemIds.StoneAxe, 1, 1, 3, Good), E(ItemIds.FlintSpear, 1, 1, 4, Good), E(ItemIds.StoneSpear, 1, 1, 3, Good),
        E(ItemIds.FlintKnifeBone, 1, 1, 3, Good), E(ItemIds.FlintAxeBone, 1, 1, 2, Good), E(ItemIds.StoneAxeBone, 1, 1, 2, Good),
        E(ItemIds.FlintSickle, 1, 1, 2, Good), E(ItemIds.BoneSickle, 1, 1, 2, Good), E(ItemIds.StoneClub, 1, 1, 2, Good), E(ItemIds.StoneMallet, 1, 1, 2, Good),
        E(ItemIds.FurVest, 1, 1, 2, Fair), E(ItemIds.FurHat, 1, 1, 2, Fair), E(ItemIds.FurCoat, 1, 1, 1.5, Fair), E(ItemIds.FurLeggings, 1, 1, 1.5, Fair),
        E(ItemIds.FurBoots, 1, 1, 2, Fair), E(Pad(ArmorSpot.Helm, ArmorStuff.Fur), 1, 1, 1.5, Fair),
        E(Armor(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone), 1, 1, 1),
        E(ItemIds.RoastedGrain, 3, 6, 4), E(ItemIds.CookedMeat, 1, 3, 3),
    ];

    /// <summary>Kupferzeit: Vorräte, Saat, Ton und Tonware, ein paar Kupferbrocken; Kupferwerkzeug in etwa jeder zwanzigsten Truhe.</summary>
    private static IReadOnlyList<LootEntry> CopperPlain() =>
    [
        E(ItemIds.Poultice, 1, 2, 5), E(ItemIds.LinenBandage, 1, 2, 3),
        E(ItemIds.Flint, 2, 5, 9), E(ItemIds.Stick, 3, 9, 9), E(ItemIds.DryGrass, 4, 12, 6), E(ItemIds.Cordage, 1, 3, 7), E(ItemIds.Charcoal, 2, 6, 6),
        E(ItemIds.Firewood, 3, 8, 6), E(ItemIds.ClayBall, 4, 12, 8), E(ItemIds.Bone, 1, 4, 4), E(ItemIds.FlaxFibers, 2, 8, 5), E(ItemIds.Linen, 1, 2, 3),
        E(ItemIds.WheatSeeds, 3, 6, 4), E(ItemIds.CarrotSeeds, 2, 5, 4), E(ItemIds.OnionSeeds, 2, 5, 4), E(ItemIds.FlaxSeeds, 2, 5, 3), E(ItemIds.Wheat, 4, 10, 4),
        E(ItemIds.Bowl, 1, 2, 4), E(ItemIds.Cup, 1, 2, 3), E(ItemIds.CookingPot, 1, 1, 2), E(ItemIds.Brick, 2, 5, 2),
        E(ItemIds.CopperNugget, 1, 4, 6), E(ItemIds.FlintArrow, 2, 6, 4), E(Part(Metal.Copper, MaterialPart.Arrow), 1, 3, 1),
        .. OldStoneTools(2.5), .. CopperTools(0.35, Ruined),
    ];

    /// <summary>Reiche Kupferzeit: mehr Brocken, manchmal ein Barren oder ein Kupferwerkzeug, das noch eine Weile hält.</summary>
    private static IReadOnlyList<LootEntry> CopperRich() =>
    [
        E(ItemIds.LinenBandage, 1, 3, 6), E(ItemIds.Poultice, 2, 3, 3),
        E(ItemIds.CopperNugget, 3, 8, 8), E(Metals.Ingot(Metal.Copper), 1, 2, 3), E(ItemIds.Charcoal, 4, 10, 6), E(ItemIds.ClayBall, 8, 18, 6),
        E(ItemIds.Cordage, 2, 5, 6), E(ItemIds.Linen, 2, 5, 5), E(ItemIds.FlaxFibers, 4, 12, 5), E(ItemIds.Hide, 1, 3, 4), E(ItemIds.Feather, 4, 9, 4),
        E(ItemIds.WheatSeeds, 5, 9, 4), E(ItemIds.OnionSeeds, 4, 7, 4), E(ItemIds.FlaxSeeds, 4, 7, 4), E(ItemIds.TurnipSeeds, 4, 7, 4),
        E(ItemIds.CookingPot, 1, 1, 3), E(ItemIds.Bowl, 1, 3, 3), E(ItemIds.Crucible, 1, 1, 2), E(BlockIds.Vessel, 1, 1, 3), E(ItemIds.Brick, 3, 8, 3),
        E(ItemIds.FlintArrow, 4, 9, 4), E(Part(Metal.Copper, MaterialPart.Arrow), 2, 6, 2), E(ItemIds.SimpleBow, 1, 1, 2, Fair),
        E(ItemIds.FurVest, 1, 1, 1.5, Fair), E(ItemIds.FurBoots, 1, 1, 1.5, Fair), .. CopperTools(0.8, Worn),
        .. Glazed(),
    ];

    /// <summary>Bronzezeit: Vorräte eines Hofs, Leder und Leinen, etwas Kupfer- und Zinnerz.</summary>
    private static IReadOnlyList<LootEntry> BronzePlain() =>
    [
        E(ItemIds.Poultice, 1, 2, 4), E(ItemIds.LinenBandage, 1, 2, 4),
        E(ItemIds.Flint, 2, 5, 6), E(ItemIds.Stick, 3, 9, 7), E(ItemIds.Cordage, 1, 4, 7), E(ItemIds.Charcoal, 2, 7, 7), E(ItemIds.Firewood, 3, 9, 6),
        E(ItemIds.ClayBall, 4, 12, 6), E(ItemIds.Bone, 2, 6, 5), E(ItemIds.Feather, 3, 9, 5), E(ItemIds.FlaxFibers, 2, 9, 5), E(ItemIds.Linen, 1, 3, 4),
        E(ItemIds.Leather, 1, 2, 2), E(ItemIds.Tallow, 1, 3, 4), E(ItemIds.Beeswax, 1, 2, 2),
        E(ItemIds.RyeSeeds, 3, 7, 4), E(ItemIds.TurnipSeeds, 2, 5, 4), E(ItemIds.CabbageSeeds, 2, 4, 4), E(ItemIds.FlaxSeeds, 2, 5, 3), E(ItemIds.Rye, 5, 12, 5),
        E(ItemIds.Bowl, 1, 2, 3), E(ItemIds.Cup, 1, 2, 3), E(ItemIds.CopperNugget, 1, 4, 5), E(ItemIds.Cassiterite, 1, 3, 3),
        E(ItemIds.FlintArrow, 2, 6, 3), E(Part(Metal.Copper, MaterialPart.Arrow), 1, 4, 1.5), .. OldStoneTools(1.8), .. CopperTools(0.4, Ruined),
    ];

    /// <summary>Reiche Bronzezeit: Nähzeug, Leder, einzelne Barren aus Kupfer und Zinn, abgenutzte Kupferrüstung; sehr selten ein Stück aus Bronze.</summary>
    private static IReadOnlyList<LootEntry> BronzeRich() =>
    [
        E(ItemIds.LinenBandage, 2, 3, 5), E(ItemIds.HoneyBandage, 1, 2, 3),
        E(Metals.Ingot(Metal.Copper), 1, 2, 3), E(Metals.Ingot(Metal.Tin), 1, 1, 2), E(ItemIds.CopperNugget, 3, 8, 6), E(ItemIds.Cassiterite, 2, 5, 4),
        E(ItemIds.Charcoal, 5, 12, 5), E(ItemIds.Leather, 1, 4, 4), E(ItemIds.Linen, 2, 6, 5), E(ItemIds.Cordage, 3, 6, 5), E(ItemIds.Beeswax, 1, 4, 4),
        E(ItemIds.SewingKit, 1, 1, 2, Worn), E(ItemIds.RyeSeeds, 5, 9, 4), E(ItemIds.CabbageSeeds, 3, 6, 4), E(ItemIds.TurnipSeeds, 4, 8, 4), E(ItemIds.Rye, 8, 18, 4),
        E(ItemIds.CookingPot, 1, 1, 2), E(BlockIds.Vessel, 1, 1, 3), E(Part(Metal.Copper, MaterialPart.Arrow), 3, 8, 3),
        E(ItemIds.FurCoat, 1, 1, 1.5, Fair), E(ItemIds.FurLeggings, 1, 1, 1.5, Fair), E(Pad(ArmorSpot.Chest), 1, 1, 1.2, Worn), E(WoodShield(ShieldSize.Buckler), 1, 1, 1.5, Worn),
        E(Pad(ArmorSpot.Helm), 1, 1, 0.8, Worn, CopperChain(ArmorSpot.Helm)), .. CopperTools(0.6, Worn), .. BronzeTools(0.3),
        .. Glazed(), .. Potted(1.5),
    ];

    /// <summary>Eisenzeit: Kerzen, alte Fackelhalter, Kohle, Holzschilde und Vorräte. Das Eisen selbst ist längst verrostet.</summary>
    private static IReadOnlyList<LootEntry> IronPlain() =>
    [
        E(ItemIds.LinenBandage, 1, 2, 6), E(ItemIds.Poultice, 1, 2, 3),
        E(TorchHolders.Old.First, 1, 2, 5), E(Candle, 1, 3, 5), E(ItemIds.Coal, 1, 4, 4), E(ItemIds.Charcoal, 3, 8, 6), E(ItemIds.Firewood, 4, 10, 5),
        E(ItemIds.Stick, 4, 10, 5), E(ItemIds.Cordage, 2, 4, 7), E(ItemIds.Bone, 2, 7, 6), E(ItemIds.Linen, 1, 3, 5), E(ItemIds.FlaxFibers, 3, 9, 4),
        E(ItemIds.Leather, 1, 2, 2.5), E(ItemIds.Tallow, 1, 4, 4), E(ItemIds.Feather, 3, 9, 4), E(ItemIds.StoneChunk, 5, 14, 5),
        E(ItemIds.WheatSeeds, 3, 7, 4), E(ItemIds.ParsnipSeeds, 2, 5, 4), E(ItemIds.CabbageSeeds, 2, 5, 3), E(ItemIds.Wheat, 5, 12, 5),
        E(ItemIds.Bowl, 1, 2, 3), E(ItemIds.Cup, 1, 3, 3), E(ItemIds.CopperNugget, 1, 4, 3), E(Part(Metal.Copper, MaterialPart.Arrow), 1, 5, 3),
        E(WoodShield(ShieldSize.Buckler), 1, 1, 1.2, Ruined), E(WoodShield(ShieldSize.Round), 1, 1, 1, Ruined), .. OldStoneTools(1.5), .. CopperTools(0.4, Ruined),
        .. Junk(2.5),
    ];

    /// <summary>Reiche Eisenzeit: mehr Fackelhalter und Kerzen, Leder und Nähzeug, abgenutzte Kupferrüstung, selten eine Waffe aus Bronze.</summary>
    private static IReadOnlyList<LootEntry> IronRich() =>
    [
        E(ItemIds.LinenBandage, 2, 3, 4), E(ItemIds.HoneyBandage, 1, 2, 3), E(ItemIds.WoundSalve, 1, 1, 1.5),
        E(TorchHolders.Old.First, 1, 3, 6), E(Candle, 2, 6, 5), E(ItemIds.Coal, 3, 8, 5), E(ItemIds.Leather, 2, 4, 5), E(ItemIds.SewingKit, 1, 1, 2, Worn),
        E(ItemIds.Linen, 3, 7, 5), E(ItemIds.Cordage, 3, 7, 5), E(ItemIds.Beeswax, 2, 5, 4), E(Metals.Ingot(Metal.Copper), 1, 2, 3), E(Metals.Ingot(Metal.Tin), 1, 1, 2),
        E(Content.PantryIds.BeetSeeds, 3, 6, 2), E(ItemIds.ParsnipSeeds, 4, 8, 4), E(ItemIds.WheatSeeds, 6, 10, 3), E(ItemIds.Wheat, 8, 18, 4), E(Part(Metal.Copper, MaterialPart.Arrow), 4, 10, 4),
        E(WoodShield(ShieldSize.Round), 1, 1, 2, Worn), E(WoodShield(ShieldSize.Buckler), 1, 1, 1.5, Worn), E(Pad(ArmorSpot.Thighs), 1, 1, 1.2, Worn),
        E(Pad(ArmorSpot.Helm), 1, 1, 0.8, Worn, CopperChain(ArmorSpot.Helm)), E(Pad(ArmorSpot.Chest), 1, 1, 0.6, Worn, CopperChain(ArmorSpot.Chest)),
        E(ItemIds.FurCoat, 1, 1, 1.5, Fair), .. CopperTools(0.55, Worn), .. BronzeTools(0.4), .. Junk(2), .. Paintings(2.5),
        .. Glazed(), .. Potted(1.5), .. Tiled(1.5),
    ];

    /// <summary>Mechanik: was in einer Mühle liegen bleibt. Korn, Mehl, Säcke, Schmierfett, Kerzen und ein Satz Kupfernägel.</summary>
    private static IReadOnlyList<LootEntry> MechanicsPlain() =>
    [
        E(ItemIds.LinenBandage, 1, 2, 7),
        E(ItemIds.Wheat, 6, 16, 8), E(ItemIds.Rye, 6, 16, 6), E(ItemIds.Flour, 3, 9, 6), E(ItemIds.Linen, 1, 4, 6), E(ItemIds.Cordage, 2, 5, 7), E(ItemIds.Tallow, 1, 4, 5),
        E(Candle, 1, 4, 5), E(ItemIds.Coal, 2, 5, 5), E(ItemIds.Charcoal, 3, 8, 5), E(ItemIds.Firewood, 4, 10, 5), E(ItemIds.StoneChunk, 5, 14, 5),
        E(ItemIds.Lime, 3, 8, 3), E(ItemIds.Leather, 1, 2, 2.5), E(ItemIds.Feather, 3, 9, 3), E(ItemIds.WheatSeeds, 4, 8, 5), E(ItemIds.RyeSeeds, 4, 8, 4),
        E(ItemIds.SunflowerSeeds, 2, 5, 3), E(ItemIds.Bowl, 1, 3, 3), E(ItemIds.Cup, 1, 3, 3), E(BlockIds.Vessel, 1, 1, 3), E(Nails.Of(Metal.Copper), 1, 1, 2),
        E(ItemIds.CopperNugget, 1, 5, 4), E(Content.PantryIds.BeetSeeds, 2, 5, 3), .. OldStoneTools(1.4), .. CopperTools(0.45, Ruined), .. Junk(4),
    ];

    /// <summary>Reiche Mechanik: mehr davon, dazu eine Öllampe, Nähzeug, einzelne Barren aus Kupfer und Zinn, selten ein Werkzeug aus Bronze.</summary>
    private static IReadOnlyList<LootEntry> MechanicsRich() =>
    [
        E(ItemIds.LinenBandage, 2, 4, 4), E(ItemIds.HoneyBandage, 1, 2, 4), E(ItemIds.WoundSalve, 1, 1, 1.5),
        E(ItemIds.Flour, 8, 18, 5), E(ItemIds.Linen, 3, 8, 6), E(ItemIds.Cordage, 4, 8, 5), E(ItemIds.Tallow, 3, 7, 5), E(ItemIds.Beeswax, 2, 5, 4), E(Candle, 3, 8, 4),
        E(ItemIds.OilLampEmpty, 1, 1, 3), E(ItemIds.Coal, 4, 10, 5), E(ItemIds.Leather, 2, 4, 4), E(ItemIds.SewingKit, 1, 1, 2, Worn), E(Nails.Of(Metal.Copper), 1, 2, 3),
        E(Metals.Ingot(Metal.Copper), 1, 2, 3.5), E(Metals.Ingot(Metal.Tin), 1, 1, 2), E(ItemIds.SunflowerSeeds, 4, 8, 4), E(ItemIds.SoybeanSeeds, 4, 8, 4),
        E(ItemIds.Crucible, 1, 1, 2), E(ItemIds.CookingPot, 1, 1, 2), E(Content.PantryIds.GreenCoffee, 4, 9, 2), E(Content.PantryIds.SugarLoaf, 1, 1, 1.5), .. CopperTools(0.75, Worn), .. BronzeTools(0.4), .. Junk(3), .. Paintings(2.5),
        E(Content.PreserveIds.Jar, 1, 3, 2), E(Content.PreserveIds.Cork, 2, 5, 1.5), // leere Einmachgläser vom Küchenbord
        E(Content.GameIds.Make(Content.GameBlock.Morris), 1, 1, 0.8), E(Content.GameIds.Make(Content.GameBlock.Draughts), 1, 1, 0.8), // Paket Games: Spiele der Müllerleute
        .. Glazed(), .. Blown(2), .. Tiled(2), .. Discs(2),
    ];

    /// <summary>Industrie: Kohle, Ziegel, Kalk, Salpeter und Kerzenstummel. Werkzeug und Maschinen sind durchgerostet.</summary>
    private static IReadOnlyList<LootEntry> IndustryPlain() =>
    [
        E(ItemIds.LinenBandage, 1, 2, 7),
        E(ItemIds.Coal, 2, 7, 9), E(ItemIds.Charcoal, 3, 8, 5), E(ItemIds.Brick, 3, 9, 7), E(ItemIds.Lime, 3, 9, 5), E(ItemIds.Saltpeter, 2, 6, 4), E(ItemIds.Sulfur, 1, 2, 1.5),
        E(Candle, 1, 4, 6), E(ItemIds.StoneChunk, 5, 14, 5), E(ItemIds.Stick, 4, 10, 4), E(ItemIds.Linen, 1, 4, 5), E(ItemIds.Cordage, 2, 5, 6), E(ItemIds.Leather, 1, 2, 3),
        E(ItemIds.Tallow, 1, 4, 4), E(ItemIds.Cup, 1, 3, 4), E(ItemIds.Bowl, 1, 2, 3), E(ItemIds.Bone, 1, 5, 3), E(ItemIds.Wheat, 4, 10, 3),
        E(Content.PreserveIds.CanUsed, 1, 4, 4), E(Content.PreserveIds.Jar, 1, 2, 2), // leere Dosen und Gläser der letzten Mahlzeit
        E(ItemIds.CopperNugget, 2, 5, 5), E(ItemIds.Cassiterite, 1, 3, 3), E(Nails.Of(Metal.Copper), 1, 1, 3), .. OldStoneTools(1.3), .. CopperTools(0.5, Ruined), .. Junk(6),
    ];

    /// <summary>Reiche Industrie: mehr Brennstoff, Barren aus Kupfer und Zinn, Leder, selten ein Werkzeug aus Bronze. Auch hier kein Eisen und kein Stahl.</summary>
    private static IReadOnlyList<LootEntry> IndustryRich() =>
    [
        E(ItemIds.LinenBandage, 2, 4, 4), E(ItemIds.HoneyBandage, 1, 2, 4), E(ItemIds.WoundSalve, 1, 2, 1.5),
        E(ItemIds.Coal, 5, 14, 7), E(ItemIds.Brick, 6, 16, 5), E(ItemIds.Lime, 6, 14, 4), E(ItemIds.Saltpeter, 4, 10, 4), E(ItemIds.Sulfur, 1, 4, 2), E(Candle, 3, 8, 5),
        E(ItemIds.OilLampEmpty, 1, 1, 3), E(Metals.Ingot(Metal.Copper), 1, 3, 4), E(Metals.Ingot(Metal.Tin), 1, 2, 2), E(Nails.Of(Metal.Copper), 1, 2, 4),
        E(ItemIds.Leather, 2, 5, 4), E(ItemIds.Linen, 3, 8, 5), E(ItemIds.Cordage, 4, 8, 4), E(ItemIds.SewingKit, 1, 1, 2, Worn), E(ItemIds.Cup, 2, 4, 2),
        E(ItemIds.Crucible, 1, 1, 3), E(Content.PantryIds.GreenCoffee, 4, 10, 2), E(Content.PantryIds.CocoaBeans, 4, 9, 1.5), E(Content.PantryIds.SugarLoaf, 1, 2, 2), .. CopperTools(0.7, Worn), .. BronzeTools(0.4), .. Junk(5), .. Paintings(1.5),
        E(Content.PreserveIds.Jar, 2, 4, 3), E(Content.PreserveIds.Cork, 3, 8, 1.5),
        E(Content.GameIds.Make(Content.GameBlock.Chess), 1, 1, 0.8), E(Content.GameIds.Make(Content.GameBlock.Backgammon), 1, 1, 0.6), E(Content.GameIds.Ball, 1, 1, 0.8), // Paket Games
        .. Glazed(), .. Blown(2), .. Tiled(2), .. Discs(2),
    ];
}
