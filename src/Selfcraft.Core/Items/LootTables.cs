using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Die Beutetabellen der alten Truhen (siehe <see cref="Loot"/>): je Epoche eine für die gewöhnliche und eine für die reiche Truhe.
/// Gewichte, Mengen und Abnutzung sind vorläufig, von Claude gesetzt. Wer hier etwas einträgt, muss es als Gegenstand geben; der Test
/// (LootTests) prüft alle Tabellen. Abnutzung wird als Anteil der Haltbarkeit angegeben und gilt nur für Dinge, die sich abnutzen.
/// Die Heilmittel-Zeilen sind abgeglichen (docs/Heilmittel-Zahlen.md, HealingBalanceTests): das sofort anwendbare Leben, das eine Truhe im Mittel
/// hergibt, wächst von Epoche zu Epoche (gewöhnlich etwa 2, 4, 6, 7, 8, 11, reich 5, 11, 14, 18, 22, 33; der Verbandskasten zählt mit seinen übrigen
/// Anwendungen), und die reiche Truhe gibt mehr als das Doppelte der gewöhnlichen.
/// </summary>
internal static class LootTables
{
    // Wie abgenutzt ein Fund sein kann (Anteil der Haltbarkeit, von bis)
    private static readonly (double Min, double Max) Ruined = (0.45, 0.9);   // gewöhnliche Werkzeuge der frühen Epochen: fast hin
    private static readonly (double Min, double Max) Worn = (0.3, 0.8);      // Bronzerüstung, Eisen- und Stahlwerkzeug
    private static readonly (double Min, double Max) Aged = (0.25, 0.75);    // Eisen- und Stahlrüstung
    private static readonly (double Min, double Max) Fair = (0.12, 0.45);    // reiche Truhe: noch brauchbar
    private static readonly (double Min, double Max) Good = (0.03, 0.3);     // reiche Truhe: kaum benutzt
    private static readonly (double Min, double Max) Mold = (0.1, 0.6);      // Gussformen: Anteil der 25 Güsse

    private static LootEntry E(ushort item, int min, int max, double weight, (double Min, double Max) wear = default, params ushort[] also) =>
        new(item, min, max, weight, wear.Min, wear.Max, also.Length == 0 ? null : also);

    // ---------------- Kurzformen für Gegenstände ----------------

    private static ushort Part(Metal m, MaterialPart part) => ToolMaterials.Id(m, part);

    private static ushort Tool(Metal m, MetalTool tool) => Metals.Tool(m, tool);

    private static ushort Ingot(Metal m) => Metals.Ingot(m);

    private static ushort Plate(Metal m) => Part(m, MaterialPart.Plate);

    /// <summary>Ein Bund sind zwei Barren, darum liegen nie mehr als zwei in einer Truhe.</summary>
    private static ushort Rings(Metal m) => ArmorParts.ChainRings(m);

    private static ushort Platelets(Metal m) => ArmorParts.Platelets(m);

    private static ushort Armor(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => ArmorParts.Id(spot, form, stuff);

    private static ushort Pad(ArmorSpot spot, ArmorStuff stuff = ArmorStuff.Linen) => Armor(spot, ArmorForm.Padding, stuff);

    private static ushort Chain(ArmorSpot spot, ArmorStuff metal) => Armor(spot, ArmorForm.Chain, metal);

    private static ushort Outer(ArmorSpot spot, ArmorForm form, ArmorStuff metal) => Armor(spot, form, metal);

    private static ushort Shield(Metal? m, ShieldSize size) => Shields.Of(m, size);

    private static ushort Flint(StoneAgePart part) => StoneAgeMaterials.Id(StoneAgeStuff.Flint, part);

    private static ushort Rock(StoneAgePart part) => StoneAgeMaterials.Id(StoneAgeStuff.Stone, part);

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
        E(ItemIds.Poultice, 1, 3, 7), E(ItemIds.HerbYarrow, 2, 5, 5),
        E(ItemIds.Flint, 2, 5, 14), E(ItemIds.Stick, 2, 6, 11), E(ItemIds.Cordage, 1, 3, 10), E(ItemIds.Bone, 1, 4, 9),
        E(ItemIds.Hide, 1, 2, 8), E(ItemIds.Feather, 2, 6, 8),
        E(ItemIds.FlintArrow, 2, 6, 7), E(ItemIds.StoneArrow, 2, 5, 5),
        E(ItemRegistry.Head(FlintHead.Blade), 1, 2, 4), E(ItemRegistry.Head(FlintHead.Axe), 1, 2, 4), E(ItemRegistry.Head(FlintHead.Spear), 1, 2, 3),
        E(ItemRegistry.StoneHead(FlintHead.Axe), 1, 2, 3), E(ItemRegistry.StoneHead(FlintHead.Spear), 1, 2, 2),
        E(ItemIds.Berries, 2, 5, 6), E(ItemIds.RoastedGrain, 2, 4, 5), E(ItemIds.CookedMeat, 1, 2, 3),
        E(ItemIds.FlintSpear, 1, 1, 4, Ruined), E(ItemIds.StoneSpear, 1, 1, 3, Ruined), E(ItemIds.FlintKnife, 1, 1, 3, Ruined),
        E(ItemIds.StoneAxe, 1, 1, 3, Ruined), E(ItemIds.FlintAxe, 1, 1, 3, Ruined), E(ItemIds.WoodClub, 1, 1, 2, Ruined),
        E(ItemIds.FireDrill, 1, 1, 2, Ruined),
    ];

    /// <summary>Reiche Steinzeit: gute Werkzeuge mit Knochengriff, ein Bogen mit Pfeilen, Fell zum Anziehen, Polster aus Fell, eine Zier aus Knochen.</summary>
    private static IReadOnlyList<LootEntry> StoneRich() =>
    [
        E(ItemIds.Poultice, 2, 5, 6), E(ItemIds.HerbYarrow, 3, 6, 3), E(ItemIds.HerbLavender, 2, 4, 2),
        E(ItemIds.Flint, 3, 6, 5), E(ItemIds.Cordage, 2, 5, 6), E(ItemIds.Bone, 3, 6, 5), E(ItemIds.Hide, 2, 4, 6), E(ItemIds.Feather, 4, 9, 5),
        E(ItemIds.FlintArrow, 4, 9, 6), E(ItemIds.StoneArrow, 3, 7, 4), E(ItemIds.SimpleBow, 1, 1, 4, Good),
        E(ItemRegistry.Head(FlintHead.Spear), 2, 3, 3), E(ItemRegistry.Head(FlintHead.Axe), 2, 3, 3),
        E(ItemIds.FlintAxe, 1, 1, 6, Good), E(ItemIds.StoneAxe, 1, 1, 5, Good), E(ItemIds.FlintSpear, 1, 1, 6, Good), E(ItemIds.StoneSpear, 1, 1, 4, Good),
        E(ItemIds.FlintKnifeBone, 1, 1, 4, Good), E(ItemIds.StoneKnifeBone, 1, 1, 3, Good), E(ItemIds.FlintAxeBone, 1, 1, 3, Good),
        E(ItemIds.StoneAxeBone, 1, 1, 3, Good), E(ItemIds.FlintSickle, 1, 1, 2, Good), E(ItemIds.BoneSickle, 1, 1, 2, Good),
        E(ItemIds.StoneClub, 1, 1, 2, Good), E(ItemIds.StoneMallet, 1, 1, 2, Good),
        E(ItemIds.FurVest, 1, 1, 3, Fair), E(ItemIds.FurHat, 1, 1, 3, Fair), E(ItemIds.FurCoat, 1, 1, 3, Fair), E(ItemIds.FurLeggings, 1, 1, 2, Fair),
        E(ItemIds.FurBoots, 1, 1, 2, Fair),
        E(Pad(ArmorSpot.Chest, ArmorStuff.Fur), 1, 1, 3, Fair), E(Pad(ArmorSpot.Helm, ArmorStuff.Fur), 1, 1, 3, Fair),
        E(Pad(ArmorSpot.Thighs, ArmorStuff.Fur), 1, 1, 2, Fair),
        E(Armor(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone), 1, 1, 1),
        E(ItemIds.Berries, 3, 7, 5), E(ItemIds.RoastedGrain, 3, 6, 4), E(ItemIds.CookedMeat, 2, 4, 4),
    ];

    /// <summary>Kupferzeit: Barren und Erz, Tonware, Kettenringe und Plättchen, Leinen, ein abgewetztes Kupferwerkzeug.</summary>
    private static IReadOnlyList<LootEntry> CopperPlain()
    {
        var cu = Metal.Copper;
        return
        [
            E(ItemIds.LinenBandage, 1, 3, 7), E(ItemIds.Poultice, 1, 2, 4), E(ItemIds.HerbTea, 1, 2, 3),
            E(Ingot(cu), 1, 2, 10), E(ItemIds.CopperNugget, 2, 5, 12), E(ItemIds.Charcoal, 2, 6, 7), E(ItemIds.Flint, 2, 4, 4),
            E(ItemIds.Cordage, 2, 4, 5), E(ItemIds.Linen, 2, 6, 6),
            E(Tool(cu, MetalTool.Pickaxe), 1, 1, 3.5, Ruined), E(Tool(cu, MetalTool.Axe), 1, 1, 3.5, Ruined), E(Tool(cu, MetalTool.Shovel), 1, 1, 3, Ruined),
            E(Tool(cu, MetalTool.Knife), 1, 1, 3.5, Ruined), E(Tool(cu, MetalTool.Hoe), 1, 1, 2, Ruined),
            E(Part(cu, MaterialPart.Spear), 1, 1, 3, Ruined), E(Part(cu, MaterialPart.Javelin), 1, 1, 2, Ruined),
            E(ItemIds.Bowl, 1, 2, 5), E(ItemIds.CookingPot, 1, 1, 3), E(ItemIds.Cup, 1, 2, 4), E(BlockIds.Vessel, 1, 1, 3), E(ItemIds.Crucible, 1, 1, 3),
            E(ItemIds.Brick, 2, 6, 4),
            E(Rings(cu), 1, 1, 7), E(Platelets(cu), 4, 12, 7), E(Plate(cu), 1, 2, 4),
            E(Part(cu, MaterialPart.Arrow), 3, 8, 6), E(Part(cu, MaterialPart.Arrowhead), 3, 8, 4), E(ItemIds.FlintArrow, 3, 8, 3),
            E(Pad(ArmorSpot.Chest), 1, 1, 2.5, Worn), E(Pad(ArmorSpot.Helm), 1, 1, 2, Worn), E(Pad(ArmorSpot.Thighs), 1, 1, 1.5, Worn),
        ];
    }

    /// <summary>Reiche Kupferzeit: gutes Kupferwerkzeug und ein Schwert, ein Kupferbogen, ein Schild, Kette mit Polster darunter.</summary>
    private static IReadOnlyList<LootEntry> CopperRich()
    {
        var cu = Metal.Copper;
        return
        [
            E(ItemIds.LinenBandage, 2, 5, 6), E(ItemIds.HerbTea, 2, 3, 4),
            E(Ingot(cu), 2, 5, 9), E(ItemIds.CopperNugget, 3, 7, 5), E(ItemIds.Linen, 4, 9, 5), E(Plate(cu), 2, 4, 5),
            E(Rings(cu), 1, 2, 6), E(Platelets(cu), 6, 16, 6),
            E(Tool(cu, MetalTool.Pickaxe), 1, 1, 5, Good), E(Tool(cu, MetalTool.Axe), 1, 1, 5, Good), E(Tool(cu, MetalTool.Shovel), 1, 1, 4, Good),
            E(Tool(cu, MetalTool.Knife), 1, 1, 4, Good), E(Tool(cu, MetalTool.Hoe), 1, 1, 2, Good), E(Tool(cu, MetalTool.Sword), 1, 1, 5, Good),
            E(Tool(cu, MetalTool.Hammer), 1, 1, 3, Good), E(Part(cu, MaterialPart.Spear), 1, 1, 4, Good), E(Part(cu, MaterialPart.Javelin), 1, 1, 3, Good),
            E(Part(cu, MaterialPart.Sickle), 1, 1, 2, Good),
            E(ItemIds.CopperBow, 1, 1, 4, Good), E(Part(cu, MaterialPart.Arrow), 4, 10, 6),
            E(Shield(cu, ShieldSize.Buckler), 1, 1, 3, Fair), E(Shield(cu, ShieldSize.Round), 1, 1, 2, Fair),
            E(Pad(ArmorSpot.Helm), 1, 1, 3, Fair, Chain(ArmorSpot.Helm, ArmorStuff.Copper)),
            E(Pad(ArmorSpot.Chest), 1, 1, 3, Fair, Chain(ArmorSpot.Chest, ArmorStuff.Copper)),
            E(Armor(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Copper), 1, 1, 1.5, Fair),
            E(ItemIds.CookingPot, 1, 1, 2), E(BlockIds.Vessel, 1, 2, 3),
        ];
    }

    /// <summary>Bronzezeit: Bronze, Zinn und Zinnerz, Leder und Nähzeug, abgenutzte Rüstungsteile aus Kupfer und Bronze, Bronzewaffen.</summary>
    private static IReadOnlyList<LootEntry> BronzePlain()
    {
        var cu = Metal.Copper;
        var bz = Metal.Bronze;
        var stuffBz = ArmorStuff.Bronze;
        var stuffCu = ArmorStuff.Copper;
        return
        [
            E(ItemIds.LinenBandage, 1, 3, 6), E(ItemIds.HoneyBandage, 1, 2, 5), E(ItemIds.WoundSalve, 1, 2, 5),
            E(Ingot(bz), 1, 3, 10), E(Ingot(Metal.Tin), 1, 2, 6), E(ItemIds.Cassiterite, 2, 5, 6), E(Ingot(cu), 1, 2, 4), E(ItemIds.Charcoal, 2, 6, 5),
            E(Tool(bz, MetalTool.Pickaxe), 1, 1, 3, Ruined), E(Tool(bz, MetalTool.Axe), 1, 1, 3, Ruined), E(Tool(bz, MetalTool.Shovel), 1, 1, 2.5, Ruined),
            E(Tool(bz, MetalTool.Knife), 1, 1, 3, Ruined), E(Tool(bz, MetalTool.Hoe), 1, 1, 2, Ruined), E(Tool(bz, MetalTool.Sword), 1, 1, 3, Ruined),
            E(Part(bz, MaterialPart.Spear), 1, 1, 3, Ruined), E(Part(bz, MaterialPart.Javelin), 1, 1, 2, Ruined),
            E(Rings(bz), 1, 1, 7), E(Rings(cu), 1, 1, 3), E(Platelets(bz), 4, 12, 7), E(Platelets(cu), 3, 8, 3),
            E(Pad(ArmorSpot.Chest), 1, 1, 2, Worn), E(Pad(ArmorSpot.Helm), 1, 1, 2, Worn),
            E(Chain(ArmorSpot.Chest, stuffCu), 1, 1, 2, Worn), E(Chain(ArmorSpot.Helm, stuffCu), 1, 1, 1.5, Worn),
            E(Chain(ArmorSpot.Chest, stuffBz), 1, 1, 2, Worn), E(Chain(ArmorSpot.Helm, stuffBz), 1, 1, 2, Worn), E(Chain(ArmorSpot.Thighs, stuffBz), 1, 1, 1.5, Worn),
            E(Outer(ArmorSpot.Chest, ArmorForm.Scale, stuffBz), 1, 1, 1.5, Worn), E(Outer(ArmorSpot.Chest, ArmorForm.Lamellar, stuffBz), 1, 1, 1.5, Worn),
            E(Outer(ArmorSpot.Chest, ArmorForm.Scale, stuffCu), 1, 1, 1, Worn), E(Outer(ArmorSpot.Helm, ArmorForm.Lamellar, stuffCu), 1, 1, 1, Worn),
            E(ItemIds.SewingKit, 1, 1, 4, (0.2, 0.7)), E(ItemIds.Leather, 2, 5, 7), E(ItemIds.Linen, 2, 6, 5), E(ItemIds.Cordage, 2, 5, 4),
            E(Part(bz, MaterialPart.Arrow), 3, 8, 5), E(Plate(bz), 1, 2, 3),
        ];
    }

    /// <summary>Reiche Bronzezeit: gute Bronzewaffen und -werkzeuge, ein Schild, ein ganzer Satz für eine Stelle (Polster, Kette, Schuppen oder Lamellen).</summary>
    private static IReadOnlyList<LootEntry> BronzeRich()
    {
        var bz = Metal.Bronze;
        var stuff = ArmorStuff.Bronze;
        return
        [
            E(ItemIds.HoneyBandage, 2, 4, 5), E(ItemIds.WoundSalve, 2, 3, 5), E(ItemIds.Tincture, 1, 2, 4),
            E(Ingot(bz), 2, 5, 9), E(Ingot(Metal.Tin), 2, 4, 5), E(ItemIds.Cassiterite, 3, 7, 4), E(ItemIds.Leather, 4, 8, 5),
            E(ItemIds.SewingKit, 1, 1, 3, Fair), E(Rings(bz), 1, 2, 5), E(Platelets(bz), 6, 16, 5), E(Plate(bz), 2, 4, 4),
            E(Tool(bz, MetalTool.Pickaxe), 1, 1, 5, Good), E(Tool(bz, MetalTool.Axe), 1, 1, 5, Good), E(Tool(bz, MetalTool.Shovel), 1, 1, 3, Good),
            E(Tool(bz, MetalTool.Knife), 1, 1, 4, Good), E(Tool(bz, MetalTool.Sword), 1, 1, 5, Good), E(Tool(bz, MetalTool.Hammer), 1, 1, 3, Good),
            E(Tool(bz, MetalTool.Hoe), 1, 1, 2, Good), E(Part(bz, MaterialPart.Spear), 1, 1, 4, Good), E(Part(bz, MaterialPart.Javelin), 1, 1, 3, Good),
            E(Part(bz, MaterialPart.Longsword), 1, 1, 3, Good), E(Part(bz, MaterialPart.Mace), 1, 1, 3, Good), E(Part(bz, MaterialPart.BattleAxe), 1, 1, 3, Good),
            E(Shield(bz, ShieldSize.Round), 1, 1, 3, Fair), E(Shield(bz, ShieldSize.Buckler), 1, 1, 2.5, Fair),
            E(Pad(ArmorSpot.Chest), 1, 1, 3, Fair, Chain(ArmorSpot.Chest, stuff), Outer(ArmorSpot.Chest, ArmorForm.Scale, stuff)),
            E(Pad(ArmorSpot.Helm), 1, 1, 2.5, Fair, Chain(ArmorSpot.Helm, stuff), Outer(ArmorSpot.Helm, ArmorForm.Lamellar, stuff)),
            E(Pad(ArmorSpot.Thighs), 1, 1, 2, Fair, Chain(ArmorSpot.Thighs, stuff), Outer(ArmorSpot.Thighs, ArmorForm.Lamellar, stuff)),
            E(Pad(ArmorSpot.Shoulders), 1, 1, 2, Fair, Chain(ArmorSpot.Shoulders, stuff), Outer(ArmorSpot.Shoulders, ArmorForm.Scale, stuff)),
            E(Armor(ArmorSpot.Visor, ArmorForm.Visor, stuff), 1, 1, 2, Good),
            E(Part(bz, MaterialPart.Arrow), 4, 10, 5),
        ];
    }

    /// <summary>Eisenzeit: Eisen und Erz, Waffen und Rüstungsteile aus Eisen (abgenutzt), Schilde, alte Fackelhalter, Eisenpfeile.</summary>
    private static IReadOnlyList<LootEntry> IronPlain()
    {
        var fe = Metal.Iron;
        var stuff = ArmorStuff.Iron;
        return
        [
            E(ItemIds.WaxedBandage, 2, 3, 7), E(ItemIds.Tincture, 1, 2, 4),
            E(Ingot(fe), 1, 3, 10), E(ItemIds.IronOreChunk, 2, 5, 6), E(ItemIds.Coal, 2, 5, 4), E(ItemIds.Charcoal, 3, 6, 3),
            E(Tool(fe, MetalTool.Pickaxe), 1, 1, 3, Worn), E(Tool(fe, MetalTool.Axe), 1, 1, 3, Worn), E(Tool(fe, MetalTool.Shovel), 1, 1, 2.5, Worn),
            E(Tool(fe, MetalTool.Knife), 1, 1, 3, Worn), E(Tool(fe, MetalTool.Hoe), 1, 1, 2, Worn), E(Tool(fe, MetalTool.Hammer), 1, 1, 2, Worn),
            E(Tool(fe, MetalTool.Sword), 1, 1, 3, Worn),
            E(Part(fe, MaterialPart.Spear), 1, 1, 2.5, Worn), E(Part(fe, MaterialPart.Javelin), 1, 1, 2, Worn), E(Part(fe, MaterialPart.Mace), 1, 1, 2, Worn),
            E(Part(fe, MaterialPart.BattleAxe), 1, 1, 2, Worn), E(Part(fe, MaterialPart.WarPick), 1, 1, 2, Worn), E(Part(fe, MaterialPart.Halberd), 1, 1, 1.5, Worn),
            E(Rings(fe), 1, 1, 6), E(Platelets(fe), 4, 12, 6), E(Plate(fe), 1, 2, 4),
            E(Chain(ArmorSpot.Helm, stuff), 1, 1, 2, Aged), E(Chain(ArmorSpot.Chest, stuff), 1, 1, 2, Aged), E(Chain(ArmorSpot.Thighs, stuff), 1, 1, 1.5, Aged),
            E(Chain(ArmorSpot.Shins, stuff), 1, 1, 1.5, Aged),
            E(Outer(ArmorSpot.Helm, ArmorForm.Plate, stuff), 1, 1, 1.5, Aged), E(Outer(ArmorSpot.Chest, ArmorForm.Plate, stuff), 1, 1, 1.5, Aged),
            E(Outer(ArmorSpot.Shins, ArmorForm.Plate, stuff), 1, 1, 1.5, Aged), E(Outer(ArmorSpot.Chest, ArmorForm.Brigandine, stuff), 1, 1, 1.5, Aged),
            E(Outer(ArmorSpot.Chest, ArmorForm.Scale, stuff), 1, 1, 1, Aged), E(Outer(ArmorSpot.Helm, ArmorForm.Lamellar, stuff), 1, 1, 1, Aged),
            E(Armor(ArmorSpot.Visor, ArmorForm.Visor, stuff), 1, 1, 1.5, Aged),
            E(Pad(ArmorSpot.Chest), 1, 1, 2, Aged), E(Pad(ArmorSpot.Helm, ArmorStuff.Fur), 1, 1, 1.5, Aged),
            E(Shield(null, ShieldSize.Round), 1, 1, 2.5, Worn), E(Shield(null, ShieldSize.Buckler), 1, 1, 2, Worn),
            E(Shield(fe, ShieldSize.Buckler), 1, 1, 2, Worn), E(Shield(fe, ShieldSize.Round), 1, 1, 1.5, Worn),
            E(TorchHolders.Old.First, 1, 2, 5),
            E(Part(fe, MaterialPart.Arrow), 3, 8, 5), E(ItemIds.IronBolt, 3, 6, 2),
            E(ItemIds.Leather, 2, 5, 4), E(ItemIds.SewingKit, 1, 1, 3, (0.2, 0.7)),
        ];
    }

    /// <summary>Reiche Eisenzeit: gute Waffen aller Arten, volle Rüstungssätze (Polster, Kette, Platte) für eine Stelle, ein Turmschild, mehr alte Fackelhalter.</summary>
    private static IReadOnlyList<LootEntry> IronRich()
    {
        var fe = Metal.Iron;
        var stuff = ArmorStuff.Iron;
        return
        [
            E(ItemIds.WaxedBandage, 3, 4, 6), E(ItemIds.HealingDraught, 1, 2, 5), E(ItemIds.Tincture, 2, 3, 3),
            E(Ingot(fe), 2, 5, 8), E(Plate(fe), 2, 4, 4), E(Rings(fe), 1, 2, 4), E(Platelets(fe), 6, 16, 4), E(ItemIds.Leather, 4, 8, 3),
            E(Tool(fe, MetalTool.Pickaxe), 1, 1, 4, Good), E(Tool(fe, MetalTool.Axe), 1, 1, 4, Good), E(Tool(fe, MetalTool.Shovel), 1, 1, 3, Good),
            E(Tool(fe, MetalTool.Knife), 1, 1, 3, Good), E(Tool(fe, MetalTool.Hammer), 1, 1, 3, Good), E(Tool(fe, MetalTool.Sword), 1, 1, 5, Good),
            E(Part(fe, MaterialPart.Longsword), 1, 1, 4, Good), E(Part(fe, MaterialPart.Spear), 1, 1, 3, Good),
            E(Part(fe, MaterialPart.Mace), 1, 1, 3, Good), E(Part(fe, MaterialPart.BattleAxe), 1, 1, 3, Good), E(Part(fe, MaterialPart.WarPick), 1, 1, 3, Good),
            E(Part(fe, MaterialPart.Halberd), 1, 1, 2.5, Good), E(Part(fe, MaterialPart.GreatAxe), 1, 1, 2.5, Good), E(Part(fe, MaterialPart.Pike), 1, 1, 2, Good),
            E(Pad(ArmorSpot.Chest), 1, 1, 3, Fair, Chain(ArmorSpot.Chest, stuff), Outer(ArmorSpot.Chest, ArmorForm.Plate, stuff)),
            E(Pad(ArmorSpot.Helm), 1, 1, 3, Fair, Chain(ArmorSpot.Helm, stuff), Outer(ArmorSpot.Helm, ArmorForm.Plate, stuff)),
            E(Pad(ArmorSpot.Helm), 1, 1, 2, Fair, Chain(ArmorSpot.Helm, stuff), Outer(ArmorSpot.Helm, ArmorForm.Plate, stuff),
                Armor(ArmorSpot.Visor, ArmorForm.Visor, stuff)),
            E(Pad(ArmorSpot.Thighs), 1, 1, 2, Fair, Chain(ArmorSpot.Thighs, stuff), Outer(ArmorSpot.Thighs, ArmorForm.Plate, stuff)),
            E(Pad(ArmorSpot.Chest), 1, 1, 2, Fair, Chain(ArmorSpot.Chest, stuff), Outer(ArmorSpot.Chest, ArmorForm.Brigandine, stuff)),
            E(Pad(ArmorSpot.Shins), 1, 1, 1.5, Fair, Chain(ArmorSpot.Shins, stuff), Outer(ArmorSpot.Shins, ArmorForm.Plate, stuff)),
            E(Shield(fe, ShieldSize.Tower), 1, 1, 2, Fair), E(Shield(fe, ShieldSize.Round), 1, 1, 3, Fair), E(Shield(fe, ShieldSize.Buckler), 1, 1, 2, Fair),
            E(TorchHolders.Old.First, 2, 4, 7),
            E(Part(fe, MaterialPart.Arrow), 4, 10, 4), E(ItemIds.IronBolt, 4, 8, 3),
        ];
    }

    /// <summary>Mechanik: Zahnräder, Achsen, Rohre, Gusseisen und erster Stahl, Gussformen, Kohle, Werkzeug aus Eisen und Stahl.</summary>
    private static IReadOnlyList<LootEntry> MechanicsPlain()
    {
        var fe = Metal.Iron;
        var st = Metal.Steel;
        return
        [
            E(ItemIds.WaxedBandage, 3, 4, 6), E(ItemIds.HealingDraught, 1, 2, 4),
            E(Ingot(fe), 2, 4, 8), E(ItemIds.PigIron, 1, 3, 5), E(ItemIds.BlisterSteel, 1, 2, 4), E(Ingot(st), 1, 2, 3), E(ItemIds.Coal, 3, 8, 8),
            E(ItemIds.CopperWire, 3, 8, 5), E(Plate(fe), 1, 3, 4),
            E(ItemIds.CastIronGear, 1, 2, 6), E(ItemIds.CastIronPipe, 2, 5, 6), E(ItemIds.Gear, 1, 3, 5), E(BlockIds.Axle, 2, 5, 6),
            E(BlockIds.AngledGear, 1, 2, 3), E(BlockIds.LargeGear, 1, 1, 2), E(BlockIds.Lever, 1, 2, 2), E(BlockIds.Hopper, 1, 1, 2), E(BlockIds.Chute, 2, 4, 2),
            E(Metals.Mold(MoldShape.Ingot), 1, 1, 2, Mold), E(Metals.Mold(MoldShape.Pickaxe), 1, 1, 1.5, Mold), E(Metals.Mold(MoldShape.Axe), 1, 1, 1.5, Mold),
            E(Metals.Mold(MoldShape.Sword), 1, 1, 1.5, Mold), E(Metals.Mold(MoldShape.Hammer), 1, 1, 1.5, Mold),
            E(Metals.Mold(MoldShape.Gear), 1, 1, 1.5, Mold), E(Metals.Mold(MoldShape.Pipe), 1, 1, 1.5, Mold), E(Metals.Mold(MoldShape.Pot), 1, 1, 1, Mold),
            E(Tool(fe, MetalTool.Pickaxe), 1, 1, 3, Worn), E(Tool(fe, MetalTool.Axe), 1, 1, 3, Worn), E(Tool(fe, MetalTool.Shovel), 1, 1, 2, Worn),
            E(Tool(fe, MetalTool.Hammer), 1, 1, 3, Worn), E(Tool(fe, MetalTool.Sword), 1, 1, 3, Worn),
            E(Tool(st, MetalTool.Pickaxe), 1, 1, 2.5, Worn), E(Tool(st, MetalTool.Axe), 1, 1, 2.5, Worn), E(Tool(st, MetalTool.Shovel), 1, 1, 2, Worn),
            E(Tool(st, MetalTool.Knife), 1, 1, 2, Worn), E(Tool(st, MetalTool.Hammer), 1, 1, 2.5, Worn), E(Tool(st, MetalTool.Sword), 1, 1, 2, Worn),
            E(Chain(ArmorSpot.Chest, ArmorStuff.Iron), 1, 1, 1.5, Aged), E(Outer(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron), 1, 1, 1.5, Aged),
            E(Outer(ArmorSpot.Chest, ArmorForm.Brigandine, ArmorStuff.Iron), 1, 1, 1, Aged),
            E(Rings(st), 1, 1, 3),
        ];
    }

    /// <summary>Reiche Mechanik: Stahl, gute Stahlwerkzeuge, Kupplung, Bremse, Übertragung, große Zahnräder, Greifer und Pumpe, ein Eisensatz Rüstung.</summary>
    private static IReadOnlyList<LootEntry> MechanicsRich()
    {
        var fe = Metal.Iron;
        var st = Metal.Steel;
        var stuff = ArmorStuff.Iron;
        return
        [
            E(ItemIds.FirstAidKit, 1, 1, 4, Good), E(ItemIds.HealingDraught, 1, 3, 4),
            E(Ingot(st), 2, 4, 6), E(ItemIds.BlisterSteel, 2, 4, 4), E(Ingot(fe), 3, 6, 6), E(ItemIds.Coal, 4, 10, 5), E(Plate(st), 2, 4, 3),
            E(Rings(st), 1, 2, 3), E(Platelets(st), 6, 16, 3),
            E(BlockIds.Transmission, 1, 2, 3), E(BlockIds.Clutch, 1, 2, 3), E(BlockIds.Brake, 1, 2, 3), E(BlockIds.LargeGear, 1, 2, 3),
            E(BlockIds.AngledGear, 2, 4, 3), E(BlockIds.Axle, 3, 8, 4), E(ItemIds.CastIronGear, 2, 4, 4), E(ItemIds.CastIronPipe, 3, 8, 4),
            E(BlockIds.Hopper, 1, 2, 2), E(BlockIds.Grabber, 1, 2, 2), E(BlockIds.Pump, 1, 1, 2),
            E(Tool(st, MetalTool.Pickaxe), 1, 1, 4, Good), E(Tool(st, MetalTool.Axe), 1, 1, 4, Good), E(Tool(st, MetalTool.Shovel), 1, 1, 3, Good),
            E(Tool(st, MetalTool.Knife), 1, 1, 3, Good), E(Tool(st, MetalTool.Hammer), 1, 1, 4, Good), E(Tool(st, MetalTool.Sword), 1, 1, 4, Good),
            E(Part(st, MaterialPart.Longsword), 1, 1, 2.5, Good), E(Part(fe, MaterialPart.Halberd), 1, 1, 2, Good), E(Part(fe, MaterialPart.GreatAxe), 1, 1, 2, Good),
            E(Metals.Mold(MoldShape.Ingot), 1, 1, 2, Good), E(Metals.Mold(MoldShape.Gear), 1, 1, 2, Good), E(Metals.Mold(MoldShape.Pipe), 1, 1, 2, Good),
            E(Pad(ArmorSpot.Chest), 1, 1, 3, Fair, Chain(ArmorSpot.Chest, stuff), Outer(ArmorSpot.Chest, ArmorForm.Plate, stuff)),
            E(Pad(ArmorSpot.Helm), 1, 1, 2, Fair, Chain(ArmorSpot.Helm, stuff), Outer(ArmorSpot.Helm, ArmorForm.Plate, stuff), Armor(ArmorSpot.Visor, ArmorForm.Visor, stuff)),
        ];
    }

    /// <summary>Industrie: Stahlbarren und -bleche, Koks, Rohre, Stahlwerkzeug, Stahlwaffen und -rüstungsteile, Bolzen und Maschinenteile.</summary>
    private static IReadOnlyList<LootEntry> IndustryPlain()
    {
        var st = Metal.Steel;
        var stuff = ArmorStuff.Steel;
        return
        [
            E(ItemIds.SterileBandage, 1, 3, 6), E(ItemIds.FirstAidKit, 1, 1, 3, Fair),
            E(Ingot(st), 1, 3, 8), E(Plate(st), 1, 3, 6), E(ItemIds.Coke, 3, 8, 8), E(ItemIds.Coal, 3, 6, 4), E(ItemIds.CopperWire, 3, 10, 4),
            E(ItemIds.CastIronPipe, 2, 6, 5), E(ItemIds.CastIronGear, 1, 3, 4), E(BlockIds.Axle, 2, 5, 4), E(BlockIds.AngledGear, 1, 2, 2),
            E(BlockIds.Brake, 1, 2, 2), E(BlockIds.Clutch, 1, 2, 2), E(BlockIds.Transmission, 1, 2, 2), E(BlockIds.Hopper, 1, 2, 2),
            E(BlockIds.Grabber, 1, 2, 2), E(BlockIds.Conveyor, 2, 4, 2),
            E(Tool(st, MetalTool.Pickaxe), 1, 1, 3, Worn), E(Tool(st, MetalTool.Axe), 1, 1, 3, Worn), E(Tool(st, MetalTool.Shovel), 1, 1, 2.5, Worn),
            E(Tool(st, MetalTool.Knife), 1, 1, 2.5, Worn), E(Tool(st, MetalTool.Hoe), 1, 1, 2, Worn), E(Tool(st, MetalTool.Hammer), 1, 1, 3, Worn),
            E(Tool(st, MetalTool.Sword), 1, 1, 3, Worn),
            E(Part(st, MaterialPart.Spear), 1, 1, 2, Worn), E(Part(st, MaterialPart.Mace), 1, 1, 2, Worn), E(Part(st, MaterialPart.BattleAxe), 1, 1, 2, Worn),
            E(Part(st, MaterialPart.Halberd), 1, 1, 1.5, Worn), E(Part(st, MaterialPart.Longsword), 1, 1, 2, Worn),
            E(Part(st, MaterialPart.Arrow), 3, 8, 4), E(ItemIds.SteelBolt, 3, 6, 3),
            E(Chain(ArmorSpot.Helm, stuff), 1, 1, 2, Aged), E(Chain(ArmorSpot.Chest, stuff), 1, 1, 2, Aged), E(Chain(ArmorSpot.Thighs, stuff), 1, 1, 1.5, Aged),
            E(Outer(ArmorSpot.Helm, ArmorForm.Plate, stuff), 1, 1, 1.5, Aged), E(Outer(ArmorSpot.Chest, ArmorForm.Plate, stuff), 1, 1, 1.5, Aged),
            E(Outer(ArmorSpot.Shins, ArmorForm.Plate, stuff), 1, 1, 1.5, Aged), E(Outer(ArmorSpot.Chest, ArmorForm.Brigandine, stuff), 1, 1, 1.5, Aged),
            E(Outer(ArmorSpot.Chest, ArmorForm.Scale, stuff), 1, 1, 1, Aged), E(Outer(ArmorSpot.Helm, ArmorForm.Lamellar, stuff), 1, 1, 1, Aged),
            E(Armor(ArmorSpot.Visor, ArmorForm.Visor, stuff), 1, 1, 1.5, Aged), E(Pad(ArmorSpot.Chest), 1, 1, 1.5, Aged),
            E(Rings(st), 1, 1, 5), E(Platelets(st), 4, 12, 5),
            E(Shield(st, ShieldSize.Buckler), 1, 1, 2, Worn), E(Shield(st, ShieldSize.Round), 1, 1, 1.5, Worn),
            E(ItemIds.Leather, 2, 5, 3),
        ];
    }

    /// <summary>Reiche Industrie: gute Stahlwaffen, eine Stahlarmbrust mit Bolzen, volle Stahlsätze, eine Pumpe, Maschinenteile.</summary>
    private static IReadOnlyList<LootEntry> IndustryRich()
    {
        var st = Metal.Steel;
        var stuff = ArmorStuff.Steel;
        return
        [
            E(ItemIds.SterileBandage, 2, 5, 6), E(ItemIds.FirstAidKit, 1, 1, 5, Good),
            E(Ingot(st), 2, 5, 7), E(Plate(st), 2, 4, 5), E(ItemIds.Coke, 4, 10, 5), E(Rings(st), 1, 2, 4), E(Platelets(st), 6, 16, 4),
            E(Tool(st, MetalTool.Pickaxe), 1, 1, 4, Good), E(Tool(st, MetalTool.Axe), 1, 1, 4, Good), E(Tool(st, MetalTool.Shovel), 1, 1, 3, Good),
            E(Tool(st, MetalTool.Knife), 1, 1, 3, Good), E(Tool(st, MetalTool.Hammer), 1, 1, 4, Good), E(Tool(st, MetalTool.Sword), 1, 1, 5, Good),
            E(Part(st, MaterialPart.Longsword), 1, 1, 4, Good), E(Part(st, MaterialPart.Mace), 1, 1, 3, Good), E(Part(st, MaterialPart.BattleAxe), 1, 1, 3, Good),
            E(Part(st, MaterialPart.WarPick), 1, 1, 3, Good), E(Part(st, MaterialPart.Halberd), 1, 1, 3, Good), E(Part(st, MaterialPart.GreatAxe), 1, 1, 3, Good),
            E(Part(st, MaterialPart.Pike), 1, 1, 2.5, Good), E(Part(st, MaterialPart.Spear), 1, 1, 3, Good),
            E(ItemIds.SteelCrossbow, 1, 1, 3, Good), E(ItemIds.SteelBolt, 4, 10, 4), E(Part(st, MaterialPart.Arrow), 4, 10, 3),
            E(Shield(st, ShieldSize.Tower), 1, 1, 2, Fair), E(Shield(st, ShieldSize.Round), 1, 1, 2.5, Fair),
            E(Pad(ArmorSpot.Chest), 1, 1, 3, Fair, Chain(ArmorSpot.Chest, stuff), Outer(ArmorSpot.Chest, ArmorForm.Plate, stuff)),
            E(Pad(ArmorSpot.Helm), 1, 1, 3, Fair, Chain(ArmorSpot.Helm, stuff), Outer(ArmorSpot.Helm, ArmorForm.Plate, stuff)),
            E(Pad(ArmorSpot.Helm), 1, 1, 2, Fair, Chain(ArmorSpot.Helm, stuff), Outer(ArmorSpot.Helm, ArmorForm.Plate, stuff), Armor(ArmorSpot.Visor, ArmorForm.Visor, stuff)),
            E(Pad(ArmorSpot.Thighs), 1, 1, 2, Fair, Chain(ArmorSpot.Thighs, stuff), Outer(ArmorSpot.Thighs, ArmorForm.Plate, stuff)),
            E(Pad(ArmorSpot.Chest), 1, 1, 2, Fair, Chain(ArmorSpot.Chest, stuff), Outer(ArmorSpot.Chest, ArmorForm.Brigandine, stuff)),
            E(Pad(ArmorSpot.Shoulders), 1, 1, 1.5, Fair, Chain(ArmorSpot.Shoulders, stuff), Outer(ArmorSpot.Shoulders, ArmorForm.Plate, stuff)),
            E(BlockIds.Pump, 1, 1, 2), E(BlockIds.Transmission, 1, 3, 2), E(BlockIds.Clutch, 1, 3, 2), E(BlockIds.Brake, 1, 3, 2),
            E(BlockIds.Grabber, 1, 3, 2), E(BlockIds.Conveyor, 3, 8, 2), E(ItemIds.CastIronPipe, 3, 8, 3),
        ];
    }
}
